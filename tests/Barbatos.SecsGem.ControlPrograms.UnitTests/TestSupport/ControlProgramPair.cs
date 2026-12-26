// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Testing;
using Microsoft.Extensions.Time.Testing;

namespace Barbatos.SecsGem.ControlPrograms.UnitTests;

/// <summary>An end of stream 8 on each side of one link, with a witness reading what crosses.</summary>
/// <remarks>
/// The timeouts run on a fake clock that nobody advances, so a reply that never comes hangs. Every test
/// has a timeout of its own.
/// </remarks>
internal sealed class ControlProgramPair : IAsyncDisposable
{
    private readonly InMemorySecsTransport _active;
    private readonly InMemorySecsTransport _passive;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _running;

    private ControlProgramPair(SecsItem? scripted, bool isScripted, (byte Stream, byte Function)? alsoRoute, int maxMessageLength)
    {
        var options = new SecsGemOptions { DeviceId = 7, MaxMessageLength = maxMessageLength };
        var clock = new FakeTimeProvider();

        (_active, _passive) = InMemorySecsTransport.CreatePair();

        var machineRoutes = new SecsMessageRouterBuilder();
        var hostRoutes = new SecsMessageRouterBuilder();

        foreach (var (stream, function) in ControlProgramPeer.HandledMessages)
        {
            hostRoutes.OnPrimary(stream, function, (transaction, token) => Host!.HandleAsync(transaction, token));
            machineRoutes.OnPrimary(stream, function, async (transaction, token) =>
            {
                if (!isScripted)
                {
                    await Machine!.HandleAsync(transaction, token);
                    return;
                }

                using var reply = new SecsMessage(transaction.S, (byte)(transaction.F + 1), replyExpected: false) { Item = scripted };

                await transaction.ReplyAsync(reply, token);
            });
        }

        if (alsoRoute is { } other)
        {
            machineRoutes.OnPrimary(other.Stream, other.Function, async (transaction, token) =>
            {
                await Machine!.HandleAsync(transaction, token);
                Interlocked.Increment(ref _strangers);
            });
        }

        MachineLink = new HsmsConnection(options, Witness.Wrap(_passive), machineRoutes.Build(), clock);
        HostLink = new HsmsConnection(options, Witness.Wrap(_active), hostRoutes.Build(), clock);

        Machine = new ControlProgramPeer(MachineLink, MachineSource, MachineLog);
        Host = new ControlProgramPeer(HostLink, HostSource);

        _running = Task.WhenAll(HostLink.RunAsync(_cts.Token), MachineLink.RunAsync(_cts.Token));
    }

    private int _strangers;

    public CatalogueWitness Witness { get; } = new();

    public CountingSource MachineSource { get; } = new();

    public CountingSource HostSource { get; } = new();

    public HsmsConnection HostLink { get; }

    public HsmsConnection MachineLink { get; }

    public ControlProgramPeer Host { get; }

    public ControlProgramPeer Machine { get; }

    public RecordingLogger<ControlProgramPeer> MachineLog { get; } = new();

    /// <summary>Gets how many messages outside the machine's own list its handler has been given.</summary>
    public int Strangers => Volatile.Read(ref _strangers);

    /// <summary>Starts a pair whose two ends are this library's.</summary>
    /// <param name="alsoRoute">A message outside the machine's own list to give its handler.</param>
    /// <param name="maxMessageLength">The limit of the link at both ends. It starts where the options start.</param>
    /// <returns>The pair.</returns>
    public static Task<ControlProgramPair> OpenAsync(
        (byte Stream, byte Function)? alsoRoute = null,
        int maxMessageLength = 16 * 1024 * 1024)
        => OpenAsync(new ControlProgramPair(null, isScripted: false, alsoRoute, maxMessageLength));

    /// <summary>Starts a pair whose machine answers everything with a body the test wrote.</summary>
    public static Task<ControlProgramPair> OpenScriptedAsync(SecsItem? body)
        => OpenAsync(new ControlProgramPair(body, isScripted: true, null, 16 * 1024 * 1024));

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

    private static async Task<ControlProgramPair> OpenAsync(ControlProgramPair pair)
    {
        await WaitUntilAsync(() => pair.HostLink.IsSelected && pair.MachineLink.IsSelected, "both ends to be selected");

        return pair;
    }

    /// <summary>A source that says how often it was asked.</summary>
    internal sealed class CountingSource : IControlProgramSource
    {
        private int _asked;

        public ControlProgramSource Held { get; } = new();

        public int Asked => Volatile.Read(ref _asked);

        public ValueTask<ReadOnlyMemory<byte>?> GetBootProgramAsync(CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _asked);

            return Held.GetBootProgramAsync(cancellationToken);
        }

        public ValueTask<ReadOnlyMemory<byte>?> GetExecutiveProgramAsync(CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _asked);

            return Held.GetExecutiveProgramAsync(cancellationToken);
        }
    }
}
