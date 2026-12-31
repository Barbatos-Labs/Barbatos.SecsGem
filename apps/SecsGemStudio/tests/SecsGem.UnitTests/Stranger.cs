// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Barbatos.SecsGem;
using Barbatos.SecsGem.Gem;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGemStudio.Tests;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGemStudio.SecsGem.UnitTests;

/// <summary>Somebody who is not Studio's, at the other end of a TCP connection: a program of its own, by its own clock.</summary>
internal sealed class Stranger : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly ServiceProvider _services;
    private readonly Task _running;

    private Stranger(int port, HsmsConnectionMode mode, Action<ISecsGemBuilder> addGem)
    {
        var services = new ServiceCollection();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));

        var builder = services.AddSecsGem(configure: options =>
        {
            options.DeviceId = LotStart.Project.Links[0].Host.DeviceId;
            options.Mode = mode;
            options.Port = port;

            // Whoever comes first knocks again soon.
            options.T5 = TimeSpan.FromMilliseconds(100);
        }).UseTcp();

        addGem(builder);
        _services = builder.Services.BuildServiceProvider();
        Connection = _services.GetRequiredService<HsmsConnection>();
        var machine = _services.GetService<GemEquipment>();
        _running = Task.WhenAll(Task.Run(() => Connection.RunAsync(_stop.Token)), machine is null ? Task.CompletedTask : Task.Run(() => machine.RunAsync(_stop.Token)));
    }

    public HsmsConnection Connection { get; }

    public GemHost Host => _services.GetRequiredService<GemHost>();

    public GemEquipment Machine => _services.GetRequiredService<GemEquipment>();

    /// <summary>A port of this computer at which nobody is.</summary>
    public static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    /// <summary>Waits until somebody can be called at a port, without calling: who listens takes the first who does.</summary>
    public static async Task IsListeningAsync(int port, CancellationToken cancellationToken)
    {
        while (!IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(listener => listener.Port == port))
        {
            await Task.Delay(10, cancellationToken);
        }
    }

    /// <summary>An etcher that starts a lot when it is told to, and says so with event 101.</summary>
    public static Stranger Etcher(int port, HsmsConnectionMode mode = HsmsConnectionMode.Passive)
    {
        Stranger? etcher = null;

        return etcher = new Stranger(port, mode, builder => builder.AddGemEquipment(
            model => model
                .AddDataVariable(2001, "LotId", () => SecsItem.A("LOT-1"))
                .AddEvent(101, "ProcessStart", [2001])
                .AddRemoteCommand("START", (_, _) =>
                {
                    var machine = etcher!.Machine;
                    _ = Task.Run(async () => await machine.TriggerEventAsync(101), CancellationToken.None);
                    return ValueTask.FromResult(GemHostCommandAcknowledgement.CompletionLater);
                }),
            configure: options => (options.ModelName, options.SoftwareRevision) = ("OUTSIDE", "9"),
            runAsHostedService: false));
    }

    /// <summary>An MES that calls its machine.</summary>
    public static Stranger Mes(int port, HsmsConnectionMode mode = HsmsConnectionMode.Active) => new(port, mode, builder => builder.AddGemHost());

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _running.ContinueWith(_ => { }, TaskScheduler.Default);
        await _services.DisposeAsync();
        _stop.Dispose();
    }
}
