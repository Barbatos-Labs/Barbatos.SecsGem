// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using Barbatos.SecsGem.Gem;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Simulation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGemStudio.SecsGem.Links;

/// <summary>A node that answers a remote command.</summary>
/// <param name="Command">The command.</param>
/// <param name="Code">The HCACK it gives.</param>
/// <param name="Begin">Told of the command.</param>
internal sealed record CommandListener(string Command, byte Code, Action<Arrival?> Begin);

/// <summary>A link during a run: a host and a machine of the library, each in a container of its own, and the cable.</summary>
internal sealed class LinkSession : IAsyncDisposable
{
    private readonly RunSetup _setup;
    private readonly CancellationTokenSource _stop = new();
    private readonly ServiceProvider _hostServices;
    private readonly ServiceProvider _machineServices;
    private readonly Signal _machineChanged = new();
    private readonly Task[] _running;
    private readonly Lock _gate = new();
    private CommandListener[] _commands = [];
    private MachineState _machineState = MachineState.NotCommunicating;

    public LinkSession(RunSetup setup, Link link, Endpoint machine, ILoggerFactory? loggers)
    {
        _setup = setup;
        Link = link;
        MachineEndpoint = machine;
        HostSide = new LinkSide(EndpointRole.Host, setup.Clock);
        MachineSide = new LinkSide(EndpointRole.Equipment, setup.Clock);
        Tap = new FrameTap(link.Id, setup.Trace, setup.Clock, frame => Side(frame.From, isFar: true).Expect(frame));
        Cable = new Cable(link, setup.Clock, Tap);
        Memory = new MachineMemory(machine.Definition);

        _hostServices = Build(link.Host, HostSide, loggers, builder => builder.AddGemHost());
        _machineServices = Build(link.Equipment, MachineSide, loggers, builder => builder
            .AddGemEquipment(
                model => Memory.Describe(model, OnCommand),
                configure: options => Identify(options, machine.Definition),
                runAsHostedService: false)
            .AddGemTraces());

        Host = _hostServices.GetRequiredService<GemHost>();
        Machine = _machineServices.GetRequiredService<GemEquipment>();
        HostSide.Attach(_hostServices.GetRequiredService<HsmsConnection>());
        MachineSide.Attach(_machineServices.GetRequiredService<HsmsConnection>());

        HostSide.Connection.StateChanged += (_, e) => NoteLink(EndpointRole.Host, e.Current);
        MachineSide.Connection.StateChanged += (_, e) => NoteLink(EndpointRole.Equipment, e.Current);
        Machine.CommunicationStateChanged += (_, _) => NoteMachine();
        Machine.ControlStateChanged += (_, _) => NoteMachine();

        // What a link does by itself is no node's doing, not even that of the one that needed it first.
        using (ExecutionContext.SuppressFlow())
        {
            _running =
            [
                Task.Run(() => MachineSide.Connection.RunAsync(_stop.Token)),
                Task.Run(() => Machine.RunAsync(_stop.Token)),
                Task.Run(() => HostSide.Connection.RunAsync(_stop.Token)),
            ];
        }
    }

    public Link Link { get; }

    public Endpoint MachineEndpoint { get; }

    public LinkSide HostSide { get; }

    public LinkSide MachineSide { get; }

    public GemHost Host { get; }

    public GemEquipment Machine { get; }

    public MachineMemory Memory { get; }

    public FrameTap Tap { get; }

    public Cable Cable { get; }

    /// <summary>Gets the end that somebody is at.</summary>
    /// <param name="role">Who.</param>
    /// <param name="isFar">Whether it is the other one that is wanted.</param>
    public LinkSide Side(EndpointRole role, bool isFar = false) => (role == EndpointRole.Host) != isFar ? HostSide : MachineSide;

    /// <summary>Plugs the cable in and waits until both ends can send.</summary>
    /// <remarks>
    /// The machine opens the conversation as soon as it can, and what a host defines before that is over is
    /// gone when it is. A host that is a program is slow enough. A scenario is not, so this waits for it.
    /// </remarks>
    /// <param name="limit">How long it may take.</param>
    /// <param name="waiting">Called when the time has begun.</param>
    /// <param name="cancellationToken">Ends it.</param>
    /// <returns>Whether they can.</returns>
    public async Task<bool> ConnectAsync(TimeSpan limit, Action waiting, CancellationToken cancellationToken)
    {
        // Even if both ends think that they are connected: the cable may be out, and nobody has noticed.
        Cable.Plug();

        if (!HostSide.Connection.IsSelected || !MachineSide.Connection.IsSelected)
        {
            using var over = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            try
            {
                var both = Task.WhenAll(
                    HostSide.Changed.UntilAsync(() => HostSide.Connection.IsSelected, over.Token),
                    MachineSide.Changed.UntilAsync(() => MachineSide.Connection.IsSelected, over.Token)).WaitAsync(limit, _setup.Clock, cancellationToken);

                waiting();
                await both.ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                Cable.Unplug(EndpointRole.Host, separate: false);
                return false;
            }
            finally
            {
                await over.CancelAsync().ConfigureAwait(false);
            }
        }

        await MachineSettledAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>Waits until the machine has done with opening the conversation, however that went.</summary>
    public async Task MachineSettledAsync(CancellationToken cancellationToken)
    {
        using var over = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        try
        {
            await _machineChanged.UntilAsync(IsSettled, over.Token).WaitAsync(Link.Timers.T3, _setup.Clock, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // Then it goes on without.
        }
        finally
        {
            await over.CancelAsync().ConfigureAwait(false);
        }

        bool IsSettled() => Machine.IsCommunicating || !MachineSide.Connection.IsSelected || HasGivenUp;
    }

    /// <summary>Ends the connection and waits until both ends know.</summary>
    public Task DisconnectAsync(EndpointRole by, bool separate, CancellationToken cancellationToken)
    {
        Cable.Unplug(by, separate);
        return BothGoneAsync(cancellationToken);
    }

    /// <summary>Waits until neither end has a connection any more.</summary>
    public async Task BothGoneAsync(CancellationToken cancellationToken)
    {
        await Task.WhenAll(
            HostSide.Changed.UntilAsync(() => HostSide.Connection.State == HsmsConnectionState.NotConnected, cancellationToken),
            MachineSide.Changed.UntilAsync(() => MachineSide.Connection.State == HsmsConnectionState.NotConnected, cancellationToken)).ConfigureAwait(false);
    }

    /// <summary>Has a node answer a remote command.</summary>
    public IDisposable Listen(CommandListener listener)
    {
        lock (_gate)
        {
            _commands = [.. _commands, listener];
        }

        return new Ending(() =>
        {
            lock (_gate)
            {
                _commands = [.. _commands.Where(other => other != listener)];
            }
        });
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        // What the two ends say about it from here on is nobody's business: the run is over.
        await _stop.CancelAsync().ConfigureAwait(false);
        Cable.Dispose();
        await Task.WhenAll(_running).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

        HostSide.Dispose();
        MachineSide.Dispose();
        await _hostServices.DisposeAsync().ConfigureAwait(false);
        await _machineServices.DisposeAsync().ConfigureAwait(false);
        _stop.Dispose();
    }

    /// <summary>Gets a value indicating whether the host said no to the machine, or nothing.</summary>
    private bool HasGivenUp { get; set; }

    private static void Identify(GemOptions options, EquipmentDefinition definition)
    {
        // GEM has both in twenty letters, and a name in a project may be longer.
        options.ModelName = definition.Model.Trim() is { Length: > 0 } model ? Cut(model) : "STUDIO";
        options.SoftwareRevision = Cut(definition.Revision.Trim());

        static string Cut(string text) => text.Length <= GemOptions.MaxIdentityLength ? text : text[..GemOptions.MaxIdentityLength];
    }

    private ServiceProvider Build(LinkEnd end, LinkSide side, ILoggerFactory? loggers, Action<ISecsGemBuilder> addGem)
    {
        var services = new ServiceCollection();

        // First, because the library only adds the system clock and a router of its own where there is none.
        services.AddSingleton(_setup.Clock);
        services.AddSingleton<ISecsMessageRouter>(provider => side.Wrap(provider.GetRequiredService<SecsMessageRouterBuilder>().Build(provider)));

        if (loggers is not null)
        {
            services.AddSingleton(loggers);
            services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
        }

        var isActive = end.Mode == ConnectionMode.Active;
        var timers = Link.Timers;

        var builder = services.AddSecsGem(configure: options =>
        {
            options.DeviceId = end.DeviceId;
            options.Mode = isActive ? HsmsConnectionMode.Active : HsmsConnectionMode.Passive;
            options.T3 = timers.T3;
            options.T5 = timers.T5;
            options.T6 = timers.T6;
            options.T7 = timers.T7;
            options.T8 = timers.T8;
            options.LinkTestInterval = timers.LinkTest;
        });

        builder.Services.Replace(ServiceDescriptor.Singleton(Cable.End(side.Role, isActive)));
        addGem(builder);
        return services.BuildServiceProvider();
    }

    private byte OnCommand(string command)
    {
        var listeners = Volatile.Read(ref _commands).Where(listener => listener.Command == command).ToArray();

        foreach (var listener in listeners)
        {
            listener.Begin(MachineSide.Current);
        }

        // A machine that nobody gave anything to do for it takes the command and does nothing.
        return listeners.Length == 0 ? (byte)0 : listeners[0].Code;
    }

    private void NoteLink(EndpointRole end, HsmsConnectionState state)
    {
        if (_stop.IsCancellationRequested)
        {
            return;
        }

        if (end == EndpointRole.Equipment && state != HsmsConnectionState.Selected)
        {
            HasGivenUp = false;
        }

        _setup.Trace.Add(stamp => new LinkChanged(stamp, Link.Id, end, state switch
        {
            HsmsConnectionState.Selected => LinkState.Selected,
            HsmsConnectionState.Connected => LinkState.Connected,
            _ => LinkState.NotConnected,
        }));

        _machineChanged.Pulse();
    }

    private void NoteMachine()
    {
        var state = !Machine.IsCommunicating ? MachineState.NotCommunicating : Machine.ControlState switch
        {
            GemControlState.OnlineRemote => MachineState.OnlineRemote,
            GemControlState.OnlineLocal => MachineState.OnlineLocal,
            _ => MachineState.Offline,
        };

        if (Machine.CommunicationState == GemCommunicationState.WaitingToRetry && MachineSide.Connection.IsSelected)
        {
            HasGivenUp = true;
        }

        if (state != _machineState && !_stop.IsCancellationRequested)
        {
            _machineState = state;
            _setup.Trace.Add(stamp => new MachineChanged(stamp, MachineEndpoint.Id, state));
        }

        _machineChanged.Pulse();
    }

    private sealed class Ending(Action end) : IDisposable
    {
        public void Dispose() => end();
    }
}
