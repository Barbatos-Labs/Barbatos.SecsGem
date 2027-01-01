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
using Microsoft.Extensions.Options;

namespace Barbatos.SecsGemStudio.SecsGem.Links;

/// <summary>A node that answers a remote command.</summary>
/// <param name="Command">The command.</param>
/// <param name="Code">The HCACK it gives.</param>
/// <param name="Begin">Told of the command.</param>
internal sealed record CommandListener(string Command, byte Code, Action<Arrival?> Begin);

/// <summary>A link during a run: a host and a machine of the library, each in a container of its own, and the cable.</summary>
/// <remarks>One of the two may be outside Studio. Then only the other is made here.</remarks>
internal sealed class LinkSession : IAsyncDisposable
{
    /// <summary>What a machine outside is given to open the conversation, if it is one that does.</summary>
    /// <remarks>GEM leaves it to either end. Whether a machine waits for its host is known only to the machine.</remarks>
    private static readonly TimeSpan OpeningTime = TimeSpan.FromSeconds(2);

    private readonly RunSetup _setup;
    private readonly ILoggerFactory? _loggers;
    private readonly CancellationTokenSource _stop = new();
    private readonly List<ServiceProvider> _services = [];
    private readonly GemHost? _host;
    private readonly GemEquipment? _machine;
    private readonly Signal _machineChanged = new();
    private readonly Task[] _running = [];
    private readonly Lock _gate = new();
    private CommandListener[] _commands = [];
    private MachineState _machineState = MachineState.NotCommunicating;
    private volatile bool _isOver;

    public LinkSession(RunSetup setup, Link link, Endpoint machine, ILoggerFactory? loggers)
    {
        _setup = setup;
        _loggers = loggers;
        Link = link;
        MachineEndpoint = machine;
        HostSide = new LinkSide(EndpointRole.Host, setup.Clock);
        MachineSide = new LinkSide(EndpointRole.Equipment, setup.Clock);
        Tap = new FrameTap(link, setup, frame => Side(frame.From, isFar: true).Expect(frame));
        Memory = new MachineMemory(machine.Definition);

        var isHostOurs = setup.Project.FindEndpoint(link.Host.Endpoint) is not { Drive: EndpointDrive.External };
        var isMachineOurs = machine.Drive == EndpointDrive.Simulated;
        Ours = [.. new[] { isHostOurs ? HostSide : null, isMachineOurs ? MachineSide : null }.OfType<LinkSide>()];
        Cable = link.IsOutside ? new SocketCable([.. Ours.Select(side => side.Role)], setup.Clock, Tap, loggers) : new Cable(link, setup, Tap);

        if (isHostOurs)
        {
            _host = Build(link.Host, HostSide, builder => builder.AddGemHost()).GetRequiredService<GemHost>();
        }

        if (isMachineOurs)
        {
            _machine = Build(link.Equipment, MachineSide, builder => builder
                .AddGemEquipment(
                    model => Memory.Describe(model, OnCommand),
                    configure: options => Identify(options, machine.Definition),
                    runAsHostedService: false)
                .AddGemTraces()).GetRequiredService<GemEquipment>();
            _machine.CommunicationStateChanged += (_, _) => NoteMachine(_machine);
            _machine.ControlStateChanged += (_, _) => NoteMachine(_machine);
        }

        // What a link does by itself is no node's doing, not even that of the one that needed it first.
        using (ExecutionContext.SuppressFlow())
        {
            _running = [.. Ours.Select(side => Task.Run(() => side.Connection.RunAsync(_stop.Token)))];

            if (_machine is not null)
            {
                _running = [.. _running, Task.Run(() => _machine.RunAsync(_stop.Token))];
            }
        }
    }

    public Link Link { get; }

    public Endpoint MachineEndpoint { get; }

    public LinkSide HostSide { get; }

    public LinkSide MachineSide { get; }

    /// <summary>Gets the ends that are in Studio, of which there is at least one.</summary>
    public LinkSide[] Ours { get; }

    public GemHost Host => _host ?? throw new InvalidOperationException("The host is outside Studio.");

    public GemEquipment Machine => _machine ?? throw new InvalidOperationException("The machine is outside Studio.");

    public MachineMemory Memory { get; }

    public FrameTap Tap { get; }

    public ICable Cable { get; }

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
        // Two ends find each other in many small steps, and nobody but this sees that they are at it.
        using var care = _setup.Pace?.Careful(limit + Link.Timers.T3);

        // Even if both ends think that they are connected: the cable may be out, and nobody has noticed.
        Cable.Plug();

        var isNew = !IsUp;

        if (isNew)
        {
            var before = Tap.Connection;
            using var over = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            try
            {
                var both = Task
                    .WhenAll(Ours.Select(side => side.Changed.UntilAsync(() => side.Connection.IsSelected, over.Token)))
                    .WaitAsync(limit, _setup.Clock, cancellationToken);

                waiting();
                await both.ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                // One that calls may still be waiting for an answer: a firewall gives none, not even a refusal.
                WhyNotConnected = Tap.Connection > before ? "somebody is there, and it came to no Select."
                    : Cable.Trouble ?? (Ours.Any(side => (side == HostSide ? Link.Host : Link.Equipment).Mode == ConnectionMode.Active) ? "nobody answered." : "nobody came.");
                Cable.Unplug(Ours[0].Role, separate: false);
                return false;
            }
            finally
            {
                await over.CancelAsync().ConfigureAwait(false);
            }
        }

        if (_machine is not null)
        {
            await SettledAsync(_machine, cancellationToken).ConfigureAwait(false);
        }
        else if (isNew)
        {
            // What a machine outside is about is not to be seen, but the end of S1F13 is.
            await Tap.Messages.FindAsync(
                since: 0,
                frame => frame is { From: EndpointRole.Host, Stream: 1, Function: 14 } && frame.Connection == Tap.Connection,
                OpeningTime,
                () => { },
                cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    /// <summary>Gets a value indicating whether the ends that are ours think that they are connected.</summary>
    public bool IsUp => Array.TrueForAll(Ours, side => side.Connection.IsSelected);

    /// <summary>Gets why there was no connection the last time, for one over TCP.</summary>
    public string WhyNotConnected { get; private set; } = string.Empty;

    /// <summary>Waits until the machine has done with opening the conversation, however that went.</summary>
    private async Task SettledAsync(GemEquipment machine, CancellationToken cancellationToken)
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

        bool IsSettled() => machine.IsCommunicating || !MachineSide.Connection.IsSelected || HasGivenUp;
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
        using var care = _setup.Pace?.Careful(Link.Timers.T3);
        await Task.WhenAll(Ours.Select(side => side.Changed.UntilAsync(() => side.Connection.State == HsmsConnectionState.NotConnected, cancellationToken))).ConfigureAwait(false);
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
        _isOver = true;

        if (Link.IsOutside && Ours.FirstOrDefault(side => side.Connection.IsSelected) is { } polite)
        {
            // But somebody outside goes on, and is not left to find out.
            Cable.Unplug(polite.Role, separate: true);
        }

        await _stop.CancelAsync().ConfigureAwait(false);
        await Cable.DisposeAsync().ConfigureAwait(false);
        await Task.WhenAll(_running).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

        foreach (var side in Ours)
        {
            side.Dispose();
        }

        foreach (var services in _services)
        {
            await services.DisposeAsync().ConfigureAwait(false);
        }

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

    /// <summary>Makes one end, with a container of its own.</summary>
    private ServiceProvider Build(LinkEnd end, LinkSide side, Action<ISecsGemBuilder> addGem)
    {
        var services = new ServiceCollection();

        // First, because the library only adds the system clock and a router of its own where there is none.
        services.AddSingleton(_setup.Pace is { } pace ? new LinkClock(_setup.Clock, pace, Link.Timers) : _setup.Clock);
        services.AddSingleton<ISecsMessageRouter>(provider => side.Wrap(provider.GetRequiredService<SecsMessageRouterBuilder>().Build(provider)));

        if (_loggers is not null)
        {
            services.AddSingleton(_loggers);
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

            if (Link.Transport is TcpTransport tcp)
            {
                (options.IpAddress, options.Port) = (tcp.Address, tcp.Port);
            }
        });

        builder.Services.Replace(ServiceDescriptor.Singleton(provider => Cable.End(side.Role, provider.GetRequiredService<IOptions<SecsGemOptions>>().Value)));
        addGem(builder);
        var built = services.BuildServiceProvider();
        _services.Add(built);
        side.Attach(built.GetRequiredService<HsmsConnection>());
        side.Connection.StateChanged += (_, e) => NoteLink(side.Role, e.Current);
        return built;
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
        if (_isOver)
        {
            return;
        }

        if (end == EndpointRole.Equipment && state != HsmsConnectionState.Selected)
        {
            HasGivenUp = false;
        }

        var shown = state switch
        {
            HsmsConnectionState.Selected => LinkState.Selected,
            HsmsConnectionState.Connected => LinkState.Connected,
            _ => LinkState.NotConnected,
        };

        _setup.Trace.Add(stamp => new LinkChanged(stamp, Link.Id, end, shown), MachineEndpoint.Id);

        if (Ours.Length == 1)
        {
            // What an end outside thinks is not known, so it is taken to think the same.
            _setup.Trace.Add(stamp => new LinkChanged(stamp, Link.Id, end == EndpointRole.Host ? EndpointRole.Equipment : EndpointRole.Host, shown), MachineEndpoint.Id);
        }

        _machineChanged.Pulse();
    }

    private void NoteMachine(GemEquipment machine)
    {
        var state = !machine.IsCommunicating ? MachineState.NotCommunicating : machine.ControlState switch
        {
            GemControlState.OnlineRemote => MachineState.OnlineRemote,
            GemControlState.OnlineLocal => MachineState.OnlineLocal,
            _ => MachineState.Offline,
        };

        if (machine.CommunicationState == GemCommunicationState.WaitingToRetry && MachineSide.Connection.IsSelected)
        {
            HasGivenUp = true;
        }

        if (state != _machineState && !_isOver)
        {
            _machineState = state;
            _setup.Trace.Add(stamp => new MachineChanged(stamp, MachineEndpoint.Id, state), MachineEndpoint.Id);
        }

        _machineChanged.Pulse();
    }

    private sealed class Ending(Action end) : IDisposable
    {
        public void Dispose() => end();
    }
}
