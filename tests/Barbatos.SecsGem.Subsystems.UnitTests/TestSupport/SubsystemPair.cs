// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Testing;
using Microsoft.Extensions.Time.Testing;

namespace Barbatos.SecsGem.Subsystems.UnitTests;

/// <summary>Both ends of stream 18 on one link, with a witness reading what crosses.</summary>
/// <remarks>
/// The timeouts run on a fake clock that nobody advances, so a reply that never comes hangs. Every test
/// has a timeout of its own.
/// </remarks>
internal sealed class SubsystemPair : IAsyncDisposable
{
    private readonly InMemorySecsTransport _active;
    private readonly InMemorySecsTransport _passive;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _running;
    private int _strangers;

    private SubsystemPair(ISubsystemService service, Func<SecsItem?, SecsItem?>? script, (byte Stream, byte Function)? alsoRoute)
    {
        var options = new SecsGemOptions { DeviceId = 7 };
        var clock = new FakeTimeProvider();

        (_active, _passive) = InMemorySecsTransport.CreatePair();

        Machine = new SubsystemEquipment(service, MachineLog);

        var routes = new SecsMessageRouterBuilder();

        foreach (var (stream, function) in SubsystemEquipment.HandledMessages)
        {
            routes.OnPrimary(stream, function, async (transaction, token) =>
            {
                if (script is null)
                {
                    await Machine.HandleAsync(transaction, token);
                    return;
                }

                using var reply = new SecsMessage(transaction.S, (byte)(transaction.F + 1), replyExpected: false) { Item = script(transaction.Message.Item) };

                await transaction.ReplyAsync(reply, token);
            });
        }

        if (alsoRoute is { } other)
        {
            routes.OnPrimary(other.Stream, other.Function, async (transaction, token) =>
            {
                await Machine.HandleAsync(transaction, token);
                Interlocked.Increment(ref _strangers);
            });
        }

        MachineLink = new HsmsConnection(options, Witness.Wrap(_passive), routes.Build(), clock);
        HostLink = new HsmsConnection(options, Witness.Wrap(_active), new SecsMessageRouterBuilder().Build(), clock);
        Host = new SubsystemHost(HostLink);

        _running = Task.WhenAll(HostLink.RunAsync(_cts.Token), MachineLink.RunAsync(_cts.Token));
    }

    public CatalogueWitness Witness { get; } = new();

    public HsmsConnection HostLink { get; }

    public HsmsConnection MachineLink { get; }

    public SubsystemHost Host { get; }

    public SubsystemEquipment Machine { get; }

    public RecordingLogger<SubsystemEquipment> MachineLog { get; } = new();

    /// <summary>Gets how many messages outside the machine's own list its handler has been given.</summary>
    public int Strangers => Volatile.Read(ref _strangers);

    /// <summary>Starts a pair whose two ends are this library's.</summary>
    public static Task<SubsystemPair> OpenAsync(ISubsystemService service, (byte Stream, byte Function)? alsoRoute = null)
        => OpenAsync(new SubsystemPair(service, null, alsoRoute));

    /// <summary>Starts a pair whose machine answers everything with a body the test wrote.</summary>
    public static Task<SubsystemPair> OpenScriptedAsync(Func<SecsItem?> script) => OpenScriptedAsync(_ => script());

    /// <summary>Starts a pair whose machine answers everything with what the test makes of the request.</summary>
    public static Task<SubsystemPair> OpenScriptedAsync(Func<SecsItem?, SecsItem?> script)
        => OpenAsync(new SubsystemPair(new SubsystemInMemoryService(), script, null));

    /// <summary>Sends a body of the test's own as a primary of stream 18, and gives back what was answered.</summary>
    public async Task<SecsMessage> SendAsync(byte function, SecsItem? body, CancellationToken token)
    {
        using var primary = new SecsMessage(18, function, replyExpected: true) { Item = body };

        return await HostLink.SendAsync(primary, token);
    }

    public static async Task WaitUntilAsync(Func<bool> condition, string what)
    {
        for (var attempt = 0; attempt < 5_000; attempt++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(1, TestContext.Current.CancellationToken);
        }

        Assert.Fail($"Timed out waiting for {what}.");
    }

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync();

        try
        {
            await _running.WaitAsync(TimeSpan.FromSeconds(10), CancellationToken.None);
        }
        catch (OperationCanceledException)
        {
            // That is how the loops stop.
        }

        await HostLink.DisposeAsync();
        await MachineLink.DisposeAsync();
        await _active.DisposeAsync();
        await _passive.DisposeAsync();
        _cts.Dispose();
    }

    private static async Task<SubsystemPair> OpenAsync(SubsystemPair pair)
    {
        await WaitUntilAsync(() => pair.HostLink.IsSelected && pair.MachineLink.IsSelected, "both ends to be selected");

        return pair;
    }
}
