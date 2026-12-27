// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Testing;
using Microsoft.Extensions.Time.Testing;

namespace Barbatos.SecsGem.ProcessDefinitions.UnitTests;

/// <summary>Both ends of stream 19 on one link, with a witness reading what crosses.</summary>
/// <remarks>
/// The timeouts run on a fake clock that nothing advances, so a reply that never comes hangs. Every test has a
/// timeout of its own.
/// </remarks>
internal sealed class PdePair : IAsyncDisposable
{
    private readonly InMemorySecsTransport _active;
    private readonly InMemorySecsTransport _passive;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _running;

    private PdePair(Setup setup)
    {
        var options = new SecsGemOptions { DeviceId = 7, MaxMessageLength = setup.MaxMessageLength, T3 = TimeSpan.FromMinutes(10) };
        var clock = new FakeTimeProvider();

        (_active, _passive) = InMemorySecsTransport.CreatePair();

        var hostRoutes = new SecsMessageRouterBuilder();
        var machineRoutes = new SecsMessageRouterBuilder();

        // Everything but what only a machine answers goes either way.
        foreach (var (stream, function) in PdePeer.HandledMessages.Concat(PdePeer.LibraryMessages))
        {
            hostRoutes.OnPrimary(stream, function, (transaction, token) => Host!.HandleAsync(transaction, token));
        }

        foreach (var (stream, function) in PdePeer.HandledMessages.Concat(PdePeer.LibraryMessages).Concat(PdePeer.ExecutorMessages))
        {
            machineRoutes.OnPrimary(stream, function, (transaction, token) => setup.Script is { } script
                ? ScriptAsync(script, transaction, token)
                : AnswerAsync(transaction, token));
        }

        // Neither is one of its own, for what it does with one it was handed by mistake.
        machineRoutes.OnPrimary(1, 1, (transaction, token) => Machine!.HandleAsync(transaction, token));
        machineRoutes.OnPrimary(19, 21, (transaction, token) => Machine!.HandleAsync(transaction, token));

        MachineLink = new HsmsConnection(options, Witness.Wrap(_passive), machineRoutes.Build(), clock);
        HostLink = new HsmsConnection(options, Witness.Wrap(_active), hostRoutes.Build(), clock);

        Host = new PdePeer(HostLink, HostSide, logger: HostLog);
        Machine = setup.MachineIsBare ? new PdePeer(MachineLink, logger: MachineLog) : new PdePeer(MachineLink, MachineSide, MachineSide, MachineLog);

        Host.Reported += (_, args) => Reports.Enqueue(args.Report);
        Machine.Reported += (_, args) => Reports.Enqueue(args.Report);

        _running = Task.WhenAll(HostLink.RunAsync(_cts.Token), MachineLink.RunAsync(_cts.Token));
    }

    public CatalogueWitness Witness { get; } = new();

    public HsmsConnection HostLink { get; }

    public HsmsConnection MachineLink { get; }

    public PdePeer Host { get; }

    public PdePeer Machine { get; }

    public Application HostSide { get; } = new();

    public Application MachineSide { get; } = new();

    /// <summary>Gets what either end was told about its containers.</summary>
    public ConcurrentQueue<PdeContainerReport> Reports { get; } = new();

    /// <summary>Gets what the machine's handler threw instead of answering.</summary>
    public ConcurrentQueue<Exception> Thrown { get; } = new();

    public RecordingLogger<PdePeer> HostLog { get; } = new();

    public RecordingLogger<PdePeer> MachineLog { get; } = new();

    public static async Task<PdePair> OpenAsync(Setup? setup = null)
    {
        var pair = new PdePair(setup ?? new Setup());

        await WaitUntilAsync(() => pair.HostLink.IsSelected && pair.MachineLink.IsSelected, "both ends to be selected");

        return pair;
    }

    /// <summary>Starts a pair whose machine answers with one body, whatever it is asked.</summary>
    public static Task<PdePair> OpenWithAnswerAsync(Func<SecsItem?> answer)
        => OpenAsync(new Setup { Script = (_, _) => answer() });

    /// <summary>Sends the machine a body of the test's own, and gives back what was answered.</summary>
    public Task<SecsMessage> SendAsync(byte function, SecsItem? body, CancellationToken token)
        => SendAsync(HostLink, 19, function, body, token);

    public static async Task<SecsMessage> SendAsync(HsmsConnection from, byte stream, byte function, SecsItem? body, CancellationToken token)
    {
        using var primary = new SecsMessage(stream, function, replyExpected: true) { Item = body };

        return await from.SendAsync(primary, token);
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

    private async ValueTask AnswerAsync(SecsTransaction transaction, CancellationToken token)
    {
        try
        {
            await Machine.HandleAsync(transaction, token);
        }
        catch (InvalidOperationException exception)
        {
            Thrown.Enqueue(exception);
            throw;
        }
    }

    private static async ValueTask ScriptAsync(Func<byte, SecsItem?, SecsItem?> script, SecsTransaction transaction, CancellationToken token)
    {
        using var reply = new SecsMessage(transaction.S, (byte)(transaction.F + 1), replyExpected: false)
        {
            Item = script(transaction.F, transaction.Message.Item),
        };

        await transaction.ReplyAsync(reply, token);
    }

    internal sealed record Setup
    {
        /// <summary>Gets what the machine answers instead of its own library, given the function and the body.</summary>
        public Func<byte, SecsItem?, SecsItem?>? Script { get; init; }

        /// <summary>Gets a value indicating whether the machine has neither elements nor a use for them.</summary>
        public bool MachineIsBare { get; init; }

        public int MaxMessageLength { get; init; } = 16 * 1024 * 1024;
    }
}
