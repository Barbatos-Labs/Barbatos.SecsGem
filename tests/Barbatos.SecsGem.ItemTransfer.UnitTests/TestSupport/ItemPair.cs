// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Testing;
using Microsoft.Extensions.Time.Testing;

namespace Barbatos.SecsGem.ItemTransfer.UnitTests;

/// <summary>Both ends of stream 21 on one link, with a witness reading what crosses.</summary>
/// <remarks>
/// The timeouts run on a fake clock that only a test advances, so a reply that never comes hangs. Every test
/// has a timeout of its own.
/// </remarks>
internal sealed class ItemPair : IAsyncDisposable
{
    private readonly InMemorySecsTransport _active;
    private readonly InMemorySecsTransport _passive;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _running;

    private ItemPair(Setup setup)
    {
        var options = new SecsGemOptions { DeviceId = 7, MaxMessageLength = setup.MaxMessageLength, T3 = TimeSpan.FromMinutes(10) };

        (_active, _passive) = InMemorySecsTransport.CreatePair();

        HostStore = setup.HostStore ?? Items.Store();
        MachineStore = setup.MachineStore ?? Items.Store();

        var hostRoutes = new SecsMessageRouterBuilder();
        var machineRoutes = new SecsMessageRouterBuilder();

        foreach (var (stream, function) in ItemTransferPeer.HandledMessages(ItemTransferRole.Host))
        {
            hostRoutes.OnPrimary(stream, function, (transaction, token) => Host!.HandleAsync(transaction, token));
        }

        foreach (var (stream, function) in ItemTransferPeer.HandledMessages(ItemTransferRole.Equipment))
        {
            machineRoutes.OnPrimary(stream, function, async (transaction, token) =>
            {
                Interlocked.Increment(ref _asked);

                if (setup.Script is null)
                {
                    await Machine!.HandleAsync(transaction, token);
                    return;
                }

                using var reply = new SecsMessage(21, (byte)(function + 1), replyExpected: false)
                {
                    Item = setup.Script(function, transaction.Message.Item),
                };

                await transaction.ReplyAsync(reply, token);
            });
        }

        MachineLink = new HsmsConnection(options, Witness.Wrap(_passive), machineRoutes.Build(), Clock);
        HostLink = new HsmsConnection(options, Witness.Wrap(_active), hostRoutes.Build(), Clock);

        Host = new ItemTransferPeer(ItemTransferRole.Host, HostLink, HostStore, setup.HostOptions, Clock, HostLog);
        Machine = new ItemTransferPeer(ItemTransferRole.Equipment, MachineLink, MachineStore, setup.MachineOptions, Clock, MachineLog);

        _running = Task.WhenAll(HostLink.RunAsync(_cts.Token), MachineLink.RunAsync(_cts.Token));
    }

    private int _asked;

    public FakeTimeProvider Clock { get; } = new();

    public CatalogueWitness Witness { get; } = new();

    public HsmsConnection HostLink { get; }

    public HsmsConnection MachineLink { get; }

    public ItemTransferPeer Host { get; }

    public ItemTransferPeer Machine { get; }

    public IItemStore HostStore { get; }

    public IItemStore MachineStore { get; }

    public RecordingLogger<ItemTransferPeer> HostLog { get; } = new();

    public RecordingLogger<ItemTransferPeer> MachineLog { get; } = new();

    /// <summary>Gets how many primaries the machine has been given.</summary>
    public int Asked => Volatile.Read(ref _asked);

    public static async Task<ItemPair> OpenAsync(Setup? setup = null)
    {
        var pair = new ItemPair(setup ?? new Setup());

        await WaitUntilAsync(() => pair.HostLink.IsSelected && pair.MachineLink.IsSelected, "both ends to be selected");

        return pair;
    }

    /// <summary>Starts a pair whose machine answers everything with a body the test wrote.</summary>
    public static Task<ItemPair> OpenScriptedAsync(Func<SecsItem?> script)
        => OpenAsync(new Setup { Script = (_, _) => script() });

    /// <summary>Sends the machine a body of the test's own, and gives back what was answered.</summary>
    public async Task<SecsMessage> SendAsync(byte function, SecsItem? body, CancellationToken token)
    {
        using var primary = new SecsMessage(21, function, replyExpected: true) { Item = body };

        return await HostLink.SendAsync(primary, token);
    }

    /// <summary>Sends the machine a body of the test's own, and gives back the code and the words.</summary>
    public async Task<ItemReply> AckAsync(byte function, SecsItem? body, CancellationToken token)
    {
        using var reply = await SendAsync(function, body, token);

        Assert.Equal(2, reply.Item!.Count);

        return new ItemReply
        {
            Acknowledgement = (ItemAcknowledgement)reply.Item[0].FirstValue<byte>(),
            Error = reply.Item[1].GetString(),
        };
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

    internal sealed record Setup
    {
        public IItemStore? HostStore { get; init; }

        public IItemStore? MachineStore { get; init; }

        public ItemTransferOptions? HostOptions { get; init; }

        public ItemTransferOptions? MachineOptions { get; init; }

        /// <summary>Gets what the machine answers instead of its own library, given the function and the body.</summary>
        public Func<byte, SecsItem?, SecsItem?>? Script { get; init; }

        public int MaxMessageLength { get; init; } = 16 * 1024 * 1024;
    }
}
