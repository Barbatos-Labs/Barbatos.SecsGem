// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.ControlPrograms.UnitTests;

/// <summary>
/// A length or a block number is read as itself or not at all.
/// </summary>
/// <remarks>
/// <para>
/// Both used to be clamped onto 4294967295 when no <c>U4</c> held them, under a rule every E5
/// package here stated: that refusing would hide which program the sender's bug was about. A clamp
/// keeps order and loses identity, and neither number in stream 8 is only ordered - a block number
/// names one block, and a length is the end S8F7's last block is recognised by - so the clamp named
/// a block and an end the host never sent.
/// </para>
/// <para>
/// Each test drives the number over the wire and asks the store what it was asked, because the
/// difference is invisible in the reply wherever the clamped value happens to be refused as well:
/// an in-memory store with a four-megabyte limit says no space to 4294967295 just as it would to
/// the number the host sent. The boundary goes through every time, because a reader that refused
/// everything would pass the rest.
/// </para>
/// </remarks>
public sealed class ControlProgramNumberTests
{
    private const ulong Widest = uint.MaxValue;

    private const ulong TooWide = (ulong)uint.MaxValue + 1;

    private static readonly byte[] Ten = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9];

    private static CancellationToken Token => ControlProgramPair.Token;

    [Fact(Timeout = 15_000)]
    public async Task An_inquire_whose_length_no_U4_holds_is_refused_as_unreadable_and_asks_the_store_nothing()
    {
        var store = new AskedStore();
        await using var pair = ControlProgramPair.Start(store);
        await pair.OpenAsync();

        using (var reply = await pair.HostLink.SendAsync(
            new SecsMessage(8, 1, replyExpected: true) { Item = SecsItem.U8(TooWide) },
            Token))
        {
            Assert.Equal((byte)ControlProgramGrant.DuplicateOrInvalid, reply.Item!.FirstValueOrDefault<byte>());
        }

        Assert.Empty(store.Inquired);

        // The widest a U4 holds is a length, and the store is asked about exactly it - here, too
        // much for the in-memory store's limit, which is a different answer for a different reason.
        using (var reply = await pair.HostLink.SendAsync(
            new SecsMessage(8, 1, replyExpected: true) { Item = SecsItem.U8(Widest) },
            Token))
        {
            Assert.Equal((byte)ControlProgramGrant.NoSpace, reply.Item!.FirstValueOrDefault<byte>());
        }

        Assert.Equal([uint.MaxValue], store.Inquired);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_block_request_whose_number_no_U4_holds_is_answered_with_nothing_and_asks_the_store_nothing()
    {
        var store = new AskedStore();
        store.Inner.Add("BOOT-A", Ten, "1.0");
        await using var pair = ControlProgramPair.Start(store);
        await pair.OpenAsync();

        using (var reply = await pair.HostLink.SendAsync(
            new SecsMessage(8, 9, replyExpected: true) { Item = SecsItem.L(SecsItem.A("BOOT-A"), SecsItem.U8(TooWide)) },
            Token))
        {
            Assert.True(reply.Item!.IsList);
            Assert.Equal(0, reply.Item.Count);
        }

        Assert.Empty(store.BlocksAsked);
        Assert.Contains(
            pair.Log.From(LogLevel.Warning),
            line => line.Contains("S8F9 arrived with a body this end could not read", StringComparison.Ordinal));

        using (var reply = await pair.HostLink.SendAsync(
            new SecsMessage(8, 9, replyExpected: true) { Item = SecsItem.L(SecsItem.A("BOOT-A"), SecsItem.U8(Widest)) },
            Token))
        {
            Assert.Equal(0, reply.Item!.Count);
        }

        Assert.Equal([uint.MaxValue], store.BlocksAsked);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_block_send_whose_number_no_U4_holds_is_denied_and_stores_nothing()
    {
        var store = new AskedStore();
        await using var pair = ControlProgramPair.Start(store);
        await pair.OpenAsync();

        using (var reply = await pair.HostLink.SendAsync(
            new SecsMessage(8, 7, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("BOOT-A"), SecsItem.U8(TooWide), SecsItem.B(Ten)),
            },
            Token))
        {
            Assert.Equal((byte)ControlProgramAcknowledgement.Denied, reply.Item!.FirstValueOrDefault<byte>());
        }

        Assert.Empty(store.BlocksSaved);

        using (await pair.HostLink.SendAsync(
            new SecsMessage(8, 7, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("BOOT-A"), SecsItem.U8(Widest), SecsItem.B(Ten)),
            },
            Token))
        {
        }

        Assert.Equal([uint.MaxValue], store.BlocksSaved);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_block_whose_number_no_U4_holds_is_a_reply_the_host_cannot_read()
    {
        ulong number = TooWide;

        await using var pair = ControlProgramPair.Start(answer: _ => new SecsMessage(8, 10, replyExpected: false)
        {
            Item = SecsItem.L(
                SecsItem.A("BOOT-A"),
                SecsItem.U8(number),
                SecsItem.Boolean(true),
                SecsItem.B(0x7F)),
        });

        await pair.OpenAsync();

        // Read as itself it is no block this end can name; clamped, it was block 4294967295 - a
        // block the host never asked for, which its echo check would then have blamed on the
        // machine.
        await Assert.ThrowsAsync<SecsException>(
            async () => await pair.Host.RequestBlockAsync("BOOT-A", uint.MaxValue, Token));

        number = Widest;
        var block = await pair.Host.RequestBlockAsync("BOOT-A", uint.MaxValue, Token);

        Assert.NotNull(block);
        Assert.Equal(uint.MaxValue, block.Number);
    }

    /// <summary>An in-memory store that records the numbers it was asked about.</summary>
    private sealed class AskedStore : IControlProgramStore
    {
        private readonly ConcurrentQueue<uint> _inquired = new();
        private readonly ConcurrentQueue<uint> _blocksAsked = new();
        private readonly ConcurrentQueue<uint> _blocksSaved = new();

        public ControlProgramInMemoryStore Inner { get; } = new();

        public IReadOnlyCollection<uint> Inquired => _inquired;

        public IReadOnlyCollection<uint> BlocksAsked => _blocksAsked;

        public IReadOnlyCollection<uint> BlocksSaved => _blocksSaved;

        public ValueTask<ControlProgramGrant> InquireAsync(uint length, CancellationToken cancellationToken)
        {
            _inquired.Enqueue(length);
            return Inner.InquireAsync(length, cancellationToken);
        }

        public ValueTask<ControlProgramAcknowledgement> SaveAsync(ReadOnlyMemory<byte> body, CancellationToken cancellationToken)
            => Inner.SaveAsync(body, cancellationToken);

        public ValueTask<ControlProgramAcknowledgement> SaveBlockAsync(
            string controlProgramId,
            uint blockNumber,
            ReadOnlyMemory<byte> block,
            CancellationToken cancellationToken)
        {
            _blocksSaved.Enqueue(blockNumber);
            return Inner.SaveBlockAsync(controlProgramId, blockNumber, block, cancellationToken);
        }

        public ValueTask<ReadOnlyMemory<byte>?> LoadAsync(string controlProgramId, CancellationToken cancellationToken)
            => Inner.LoadAsync(controlProgramId, cancellationToken);

        public ValueTask<ControlProgramBlock?> LoadBlockAsync(
            string controlProgramId,
            uint blockNumber,
            CancellationToken cancellationToken)
        {
            _blocksAsked.Enqueue(blockNumber);
            return Inner.LoadBlockAsync(controlProgramId, blockNumber, cancellationToken);
        }

        public ValueTask<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken)
            => Inner.ListAsync(cancellationToken);

        public ValueTask<ControlProgramAcknowledgement> AbortAsync(string controlProgramId, CancellationToken cancellationToken)
            => Inner.AbortAsync(controlProgramId, cancellationToken);

        public ValueTask<string?> RevisionAsync(string controlProgramId, CancellationToken cancellationToken)
            => Inner.RevisionAsync(controlProgramId, cancellationToken);
    }
}
