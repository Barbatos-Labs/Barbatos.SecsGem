// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem;
using Barbatos.SecsGem.Gem;
using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Barbatos.SecsGemStudio.Spikes.Cable;

/// <summary>One machine and the host session that talks to it: two containers and a cable.</summary>
/// <remarks>
/// <c>AddSecsGem</c> registers one connection per container, so a host with five machines has five
/// containers for its side alone. Whatever they share, such as the clock, is put into each.
/// </remarks>
internal sealed class Station : IAsyncDisposable
{
    public const uint StartedEvent = 1_000;
    public const uint NodeVariable = 10;
    public const uint Report = 500;

    private readonly ServiceProvider _hostSide;
    private readonly ServiceProvider _machineSide;
    private readonly CancellationTokenSource _stop = new();
    private readonly List<Task> _running = [];

    public Station(string name, TimeProvider clock, Trace trace)
    {
        Name = name;
        Cable = new VirtualCable(name, trace);

        _hostSide = Side(clock, Cable.Active, HsmsConnectionMode.Active, builder => builder.AddGemHost());
        _machineSide = Side(clock, Cable.Passive, HsmsConnectionMode.Passive, builder => builder.AddGemEquipment(
            model => model
                .AddDataVariable(NodeVariable, "STARTEDBY")
                .AddEvent(StartedEvent, "ProcessStarted", enabledByDefault: false)
                .AddRemoteCommand("START", (context, _) =>
                {
                    CommandReceived?.Invoke(context.GetText("NODE") ?? string.Empty);
                    return ValueTask.FromResult(GemHostCommandAcknowledgement.CompletionLater);
                }),
            runAsHostedService: false));

        Host = _hostSide.GetRequiredService<GemHost>();
        Machine = _machineSide.GetRequiredService<GemEquipment>();
        HostLink = _hostSide.GetRequiredService<HsmsConnection>();
        MachineLink = _machineSide.GetRequiredService<HsmsConnection>();
    }

    public event Action<string>? CommandReceived;

    public string Name { get; }

    public VirtualCable Cable { get; }

    public GemHost Host { get; }

    public GemEquipment Machine { get; }

    public HsmsConnection HostLink { get; }

    public HsmsConnection MachineLink { get; }

    /// <summary>Starts what a generic host would have started. <c>WpfApp</c> has no hosted services.</summary>
    public void Start()
    {
        _running.Add(MachineLink.RunAsync(_stop.Token));
        _running.Add(Machine.RunAsync(_stop.Token));
        _running.Add(HostLink.RunAsync(_stop.Token));
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);

        try
        {
            await Task.WhenAll(_running).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // What was asked for.
        }

        await _hostSide.DisposeAsync().ConfigureAwait(false);
        await _machineSide.DisposeAsync().ConfigureAwait(false);
        _stop.Dispose();
    }

    private static ServiceProvider Side(
        TimeProvider clock,
        ISecsTransport end,
        HsmsConnectionMode mode,
        Action<ISecsGemBuilder> addGem)
    {
        var services = new ServiceCollection();

        // First, because AddSecsGem only adds the system clock where there is none.
        services.AddSingleton(clock);

        var builder = services.AddSecsGem(configure: options =>
        {
            options.DeviceId = 1;
            options.Mode = mode;
        });

        // UseTransport<T> makes the transport itself, and this one is made by the cable.
        builder.Services.Replace(ServiceDescriptor.Singleton(end));
        addGem(builder);

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }
}
