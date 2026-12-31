// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Testing;
using Microsoft.Extensions.Time.Testing;

namespace Barbatos.SecsGem.DataSets.UnitTests;

/// <summary>Both ends of stream 13 on one link, with a witness reading what crosses.</summary>
/// <remarks>
/// The timeouts run on a fake clock that only a test advances, so a reply that never comes hangs. Every test
/// has a timeout of its own.
/// </remarks>
internal sealed class DataSetPair : IAsyncDisposable
{
    private readonly InMemorySecsTransport _active;
    private readonly InMemorySecsTransport _passive;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _running;
    private int _asked;

    private DataSetPair(Setup setup)
    {
        var options = new SecsGemOptions { DeviceId = 7, MaxMessageLength = setup.MaxMessageLength, T3 = TimeSpan.FromMinutes(10) };

        (_active, _passive) = InMemorySecsTransport.CreatePair();

        HostStore = setup.HostStore ?? new DataSetInMemoryStore();
        MachineStore = setup.MachineStore ?? new DataSetInMemoryStore();

        var hostRoutes = new SecsMessageRouterBuilder();
        var machineRoutes = new SecsMessageRouterBuilder();

        foreach (var (stream, function) in DataSetPeer.HandledMessages)
        {
            hostRoutes.OnPrimary(stream, function, (transaction, token) => Host!.HandleAsync(transaction, token));
            machineRoutes.OnPrimary(stream, function, (transaction, token) => AnswerAsync(setup.Script, transaction, () => Machine!.HandleAsync(transaction, token), token));
        }

        foreach (var (stream, function) in DataTablePeer.HandledMessages)
        {
            machineRoutes.OnPrimary(stream, function, (transaction, token) => AnswerAsync(setup.Script, transaction, () => MachineTables!.HandleAsync(transaction, token), token));
        }

        MachineLink = new HsmsConnection(options, Witness.Wrap(_passive), machineRoutes.Build(), Clock);
        HostLink = new HsmsConnection(options, Witness.Wrap(_active), hostRoutes.Build(), Clock);

        Host = new DataSetPeer(HostLink, HostStore, setup.HostOptions, Clock, HostLog);
        Machine = new DataSetPeer(MachineLink, MachineStore, setup.MachineOptions, Clock, MachineLog);
        HostTables = new DataTablePeer(HostLink);
        MachineTables = new DataTablePeer(MachineLink, setup.Tables, TableLog);

        Host.Received += (_, args) => Received.Enqueue(args);
        Machine.Received += (_, args) => MachineReceived.Enqueue(args);
        Machine.Closed += (_, args) => Closed.Enqueue(args);
        Host.Closed += (_, args) => HostClosed.Enqueue(args);

        _running = Task.WhenAll(HostLink.RunAsync(_cts.Token), MachineLink.RunAsync(_cts.Token));
    }

    public FakeTimeProvider Clock { get; } = new();

    public CatalogueWitness Witness { get; } = new();

    public HsmsConnection HostLink { get; }

    public HsmsConnection MachineLink { get; }

    public DataSetPeer Host { get; }

    public DataSetPeer Machine { get; }

    public DataTablePeer HostTables { get; }

    public DataTablePeer MachineTables { get; }

    public IDataSetStore HostStore { get; }

    public IDataSetStore MachineStore { get; }

    /// <summary>Gets what the host said had come of what the machine offered it.</summary>
    public ConcurrentQueue<DataSetReceivedEventArgs> Received { get; } = new();

    public ConcurrentQueue<DataSetReceivedEventArgs> MachineReceived { get; } = new();

    /// <summary>Gets the machine's data sets that the host was done with.</summary>
    public ConcurrentQueue<DataSetClosedEventArgs> Closed { get; } = new();

    public ConcurrentQueue<DataSetClosedEventArgs> HostClosed { get; } = new();

    public RecordingLogger<DataSetPeer> HostLog { get; } = new();

    public RecordingLogger<DataSetPeer> MachineLog { get; } = new();

    public RecordingLogger<DataTablePeer> TableLog { get; } = new();

    /// <summary>Gets how many primaries the machine has been given.</summary>
    public int Asked => Volatile.Read(ref _asked);

    public static async Task<DataSetPair> OpenAsync(Setup? setup = null)
    {
        var pair = new DataSetPair(setup ?? new Setup());

        await WaitUntilAsync(() => pair.HostLink.IsSelected && pair.MachineLink.IsSelected, "both ends to be selected");

        return pair;
    }

    /// <summary>Starts a pair whose machine has these data sets.</summary>
    public static Task<DataSetPair> OpenWithAsync(params DataSet[] dataSets)
        => OpenAsync(new Setup { MachineStore = Sets.Store(dataSets) });

    /// <summary>Sends the machine a body of the test's own, and gives back what was answered.</summary>
    public async Task<SecsMessage> SendAsync(byte stream, byte function, SecsItem? body, CancellationToken token)
    {
        using var primary = new SecsMessage(stream, function, replyExpected: true) { Item = body };

        return await HostLink.SendAsync(primary, token);
    }

    /// <summary>Waits until the machine has said of so many data sets that they are done with. It answers first, and then says so.</summary>
    public Task WaitForClosedAsync(int count) => WaitUntilAsync(() => Closed.Count >= count, "the machine to say what was closed");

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

    private async ValueTask AnswerAsync(
        Func<byte, SecsItem?, SecsItem?>? script,
        SecsTransaction transaction,
        Func<ValueTask> answer,
        CancellationToken token)
    {
        Interlocked.Increment(ref _asked);

        if (script is null)
        {
            await answer();
            return;
        }

        using var reply = new SecsMessage(transaction.S, (byte)(transaction.F + 1), replyExpected: false)
        {
            Item = script(transaction.F, transaction.Message.Item),
        };

        await transaction.ReplyAsync(reply, token);
    }

    internal sealed record Setup
    {
        public IDataSetStore? HostStore { get; init; }

        public IDataSetStore? MachineStore { get; init; }

        public IDataTableService? Tables { get; init; }

        public DataSetOptions? HostOptions { get; init; }

        public DataSetOptions? MachineOptions { get; init; }

        /// <summary>Gets what the machine answers instead of its own library, given the function and the body.</summary>
        public Func<byte, SecsItem?, SecsItem?>? Script { get; init; }

        public int MaxMessageLength { get; init; } = 16 * 1024 * 1024;
    }
}
