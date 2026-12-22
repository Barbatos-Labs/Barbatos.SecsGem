// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.ItemTransfer.UnitTests;

/// <summary>
/// A correlation number, a declared length and a block number are each matched against something,
/// so one no <c>U4</c> holds is refused rather than clamped onto 4294967295 - and the block size,
/// which is only ever ordered against a receiver's own, keeps its clamp.
/// </summary>
public sealed class ItemTransferNumberTests
{
    private const ulong PastAnyU4 = 0x1_0000_0000ul;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static async Task<SecsItem?> SendAsync(ItemPair pair, byte function, SecsItem body)
    {
        using var primary = new SecsMessage(21, function, replyExpected: true) { Item = body };
        using var reply = await pair.LeftLink.SendAsync(primary, Token);

        Assert.Equal(function + 1, reply.F);

        return reply.Item is null ? null : SecsItem.Decode(reply.Item.ToByteArray());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_transfer_request_with_a_number_past_any_U4_is_refused_and_reaches_no_store()
    {
        var store = new AskedStore();

        await using var pair = ItemPair.Start(right: store);
        await pair.OpenAsync();

        // The correlation number, a length past any U4, and a length that is not a number. The
        // first clamped paired the transfer with a request numbered 4294967295; the other two
        // granted an item of a length nobody declared.
        SecsItem[][] bodies =
        [
            [SecsItem.A("RECIPE-A"), SecsItem.U8(PastAnyU4), SecsItem.U4(4)],
            [SecsItem.A("RECIPE-A"), SecsItem.U4(1), SecsItem.U8(PastAnyU4)],
            [SecsItem.A("RECIPE-A"), SecsItem.U4(1), SecsItem.A("four")],
        ];

        foreach (var fields in bodies)
        {
            using var refused = await SendAsync(pair, 5, SecsItem.L(fields));

            Assert.Equal((byte)ItemTransferGrant.DuplicateOrInvalid, refused!.FirstValueOrDefault<byte>());
        }

        Assert.Empty(store.Requests);

        // A body with no length is still a length of nought, and the largest U4 is itself.
        using (await SendAsync(pair, 5, SecsItem.L(SecsItem.A("RECIPE-A"), SecsItem.U4(2))))
        {
        }

        using (await SendAsync(pair, 5, SecsItem.L(SecsItem.A("RECIPE-B"), SecsItem.U8(uint.MaxValue), SecsItem.U8(uint.MaxValue))))
        {
        }

        Assert.Collection(
            store.Requests,
            request => Assert.Equal((2u, 0u), (request.DataId, request.Length)),
            request => Assert.Equal((uint.MaxValue, uint.MaxValue), (request.DataId, request.Length)));

        await ItemPair.WaitUntilAsync(() => pair.RightLog.From(LogLevel.Warning).Count >= 3, "the three refusals' warnings");
        Assert.All(pair.RightLog.From(LogLevel.Warning), line => Assert.Contains("S21F5 arrived with a body this end could not read", line));
    }

    [Fact(Timeout = 15_000)]
    public async Task Data_with_a_correlation_number_past_any_U4_is_refused_and_saves_nothing()
    {
        var store = new AskedStore();

        await using var pair = ItemPair.Start(right: store);
        await pair.OpenAsync();

        using (var refused = await SendAsync(pair, 7, SecsItem.L(SecsItem.A("RECIPE-A"), SecsItem.U8(PastAnyU4), SecsItem.U4(5, 6))))
        {
            Assert.Equal((byte)ItemAcknowledgement.Denied, refused!.FirstValueOrDefault<byte>());
        }

        Assert.Empty(store.Saved);

        using (await SendAsync(pair, 7, SecsItem.L(SecsItem.A("RECIPE-A"), SecsItem.U8(uint.MaxValue), SecsItem.U4(5, 6))))
        {
        }

        Assert.Equal([uint.MaxValue], store.Saved);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_block_request_refuses_a_correlation_number_past_any_U4_and_keeps_the_block_size_clamp()
    {
        var store = new AskedStore();

        await using var pair = ItemPair.Start(right: store);
        await pair.OpenAsync();

        using (var refused = await SendAsync(pair, 9, SecsItem.L(SecsItem.A("RECIPE-A"), SecsItem.U8(PastAnyU4), SecsItem.U4(64))))
        {
            Assert.Equal((byte)ItemTransferGrant.DuplicateOrInvalid, refused!.Items[0].FirstValueOrDefault<byte>());
        }

        Assert.Empty(store.BlockRequests);

        // A block size is only ordered: a receiver grants it or less. Read as the largest U4, an
        // offer past any U4 is still an offer larger than anything the receiver will take, which
        // is all the comparison needs - so the clamp loses nothing there and stays.
        using (await SendAsync(pair, 9, SecsItem.L(SecsItem.A("RECIPE-A"), SecsItem.U4(3), SecsItem.U8(PastAnyU4))))
        {
        }

        var asked = Assert.Single(store.BlockRequests);
        Assert.Equal(3u, asked.DataId);
        Assert.Equal(uint.MaxValue, asked.BlockSize);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_block_numbered_past_any_U4_is_refused_and_never_reaches_the_store()
    {
        var store = new AskedStore();

        await using var pair = ItemPair.Start(right: store);
        await pair.OpenAsync();

        // Clamped, this was block 4294967295 - which, the first block setting the base, began a
        // run at a number the sender never used and refused its real first block after it.
        using (var refused = await SendAsync(
            pair,
            11,
            SecsItem.L(SecsItem.A("RECIPE-A"), SecsItem.U8(PastAnyU4 + 1), SecsItem.Boolean(false), SecsItem.B(1, 2))))
        {
            Assert.Equal(0u, refused!.Items[0].FirstValueOrDefault<uint>());
            Assert.Equal((byte)ItemAcknowledgement.Denied, refused.Items[1].FirstValueOrDefault<byte>());
        }

        Assert.Empty(store.Blocks);

        using (var boundary = await SendAsync(
            pair,
            11,
            SecsItem.L(SecsItem.A("RECIPE-A"), SecsItem.U8(uint.MaxValue), SecsItem.Boolean(false), SecsItem.B(1, 2))))
        {
            Assert.Equal(uint.MaxValue, boundary!.Items[0].FirstValueOrDefault<uint>());
        }

        Assert.Equal([uint.MaxValue], store.Blocks);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_abort_naming_a_transfer_past_any_U4_is_refused_and_a_bare_one_still_aborts_nought()
    {
        var store = new AskedStore();

        await using var pair = ItemPair.Start(right: store);
        await pair.OpenAsync();

        using (var refused = await SendAsync(pair, 15, SecsItem.L(SecsItem.A("RECIPE-A"), SecsItem.U8(PastAnyU4))))
        {
            Assert.Equal((byte)ItemAcknowledgement.Denied, refused!.FirstValueOrDefault<byte>());
        }

        using (var refused = await SendAsync(pair, 15, SecsItem.L(SecsItem.A("RECIPE-A"), SecsItem.A("seven"))))
        {
            Assert.Equal((byte)ItemAcknowledgement.Denied, refused!.FirstValueOrDefault<byte>());
        }

        Assert.Empty(store.Aborted);

        using (await SendAsync(pair, 15, SecsItem.L(SecsItem.A("RECIPE-A"))))
        {
        }

        using (await SendAsync(pair, 15, SecsItem.L(SecsItem.A("RECIPE-A"), SecsItem.U8(uint.MaxValue))))
        {
        }

        Assert.Equal([0u, uint.MaxValue], store.Aborted);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_block_acknowledgement_echoing_a_number_past_any_U4_is_no_acknowledgement()
    {
        var echoes = new Queue<SecsItem>([SecsItem.U8(PastAnyU4 + 1), SecsItem.U8(uint.MaxValue)]);

        await using var pair = ItemPair.Start(answerRight: _ => new SecsMessage(21, 12, replyExpected: false)
        {
            Item = SecsItem.L(echoes.Dequeue(), SecsItem.B(0)),
        });

        await pair.OpenAsync();

        // Clamped, the echo read as 4294967295 and a sender comparing it with the block it sent
        // was told the other end was somewhere it is not. An echo nobody can read is no echo.
        await Assert.ThrowsAsync<SecsException>(
            async () => await pair.Left.SendBlockAsync("RECIPE-A", 1, false, new byte[] { 1 }, Token));

        var (number, acknowledgement) = await pair.Left.SendBlockAsync("RECIPE-A", 1, false, new byte[] { 1 }, Token);

        Assert.Equal(uint.MaxValue, number);
        Assert.Equal(ItemAcknowledgement.Accepted, acknowledgement);
    }

    /// <summary>An in-memory store that records what reached it.</summary>
    private sealed class AskedStore : IItemStore
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<ItemTransferRequest> _requests = new();
        private readonly System.Collections.Concurrent.ConcurrentQueue<uint> _saved = new();
        private readonly System.Collections.Concurrent.ConcurrentQueue<ItemBlockRequest> _blockRequests = new();
        private readonly System.Collections.Concurrent.ConcurrentQueue<uint> _blocks = new();
        private readonly System.Collections.Concurrent.ConcurrentQueue<uint> _aborted = new();

        public ItemInMemoryStore Inner { get; } = new();

        public IReadOnlyList<ItemTransferRequest> Requests => [.. _requests];

        public IReadOnlyList<uint> Saved => [.. _saved];

        public IReadOnlyList<ItemBlockRequest> BlockRequests => [.. _blockRequests];

        public IReadOnlyList<uint> Blocks => [.. _blocks];

        public IReadOnlyList<uint> Aborted => [.. _aborted];

        public ValueTask<IReadOnlyList<Item>> ListAsync(string itemType, CancellationToken cancellationToken)
            => Inner.ListAsync(itemType, cancellationToken);

        public ValueTask<IReadOnlyList<ItemAttribute>> AttributesAsync(
            ItemAttributeRequest request,
            CancellationToken cancellationToken)
            => Inner.AttributesAsync(request, cancellationToken);

        public ValueTask<ItemTransferGrant> RequestAsync(ItemTransferRequest request, CancellationToken cancellationToken)
        {
            _requests.Enqueue(request);
            return Inner.RequestAsync(request, cancellationToken);
        }

        public ValueTask<ItemAcknowledgement> SaveAsync(
            string itemId,
            uint dataId,
            ItemPayload data,
            CancellationToken cancellationToken)
        {
            _saved.Enqueue(dataId);
            return Inner.SaveAsync(itemId, dataId, data, cancellationToken);
        }

        public ValueTask<ItemBlockGrant> RequestBlocksAsync(ItemBlockRequest request, CancellationToken cancellationToken)
        {
            _blockRequests.Enqueue(request);
            return Inner.RequestBlocksAsync(request, cancellationToken);
        }

        public ValueTask<ItemAcknowledgement> SaveBlockAsync(
            string itemId,
            uint blockNumber,
            bool last,
            ItemPayload data,
            CancellationToken cancellationToken)
        {
            _blocks.Enqueue(blockNumber);
            return Inner.SaveBlockAsync(itemId, blockNumber, last, data, cancellationToken);
        }

        public ValueTask<ItemAcknowledgement> AbortAsync(string itemId, uint dataId, CancellationToken cancellationToken)
        {
            _aborted.Enqueue(dataId);
            return Inner.AbortAsync(itemId, dataId, cancellationToken);
        }

        public ValueTask<ItemAcknowledgement> DeleteAsync(string itemId, CancellationToken cancellationToken)
            => Inner.DeleteAsync(itemId, cancellationToken);
    }

    // ------------------------------------------------------------ the length that is reported

    [Theory(Timeout = 15_000)]
    [InlineData("one past the largest", null)]
    [InlineData("a word", null)]
    [InlineData("nothing in it", null)]
    [InlineData("the largest", uint.MaxValue)]
    [InlineData("nought", 0u)]
    public async Task A_listed_length_is_itself_or_not_given_and_the_item_is_listed_either_way(string shape, uint? expected)
    {
        SecsItem Number() => shape switch
        {
            "one past the largest" => SecsItem.U8((ulong)uint.MaxValue + 1),
            "a word" => SecsItem.A("four"),
            "nothing in it" => SecsItem.U4(),
            "the largest" => SecsItem.U8(uint.MaxValue),
            _ => SecsItem.U1(0),
        };

        await using var pair = ItemPair.Start(answerRight: _ => new SecsMessage(21, 2, replyExpected: false)
        {
            Item = SecsItem.L(SecsItem.L(SecsItem.A("RECIPE-A"), SecsItem.A("log"), Number())),
        });

        await pair.OpenAsync();

        var listed = Assert.Single(await pair.Left.ListAsync(string.Empty, TestContext.Current.CancellationToken));

        Assert.Equal(("RECIPE-A", "log"), (listed.Id, listed.Type));
        Assert.Equal(expected, listed.Length);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task An_item_listed_without_a_length_is_sent_without_one(bool known)
    {
        var store = new ItemInMemoryStore();
        store.Add(new Item { Id = "RECIPE-A", Length = known ? 0u : null });

        await using var pair = ItemPair.Start(right: store);
        await pair.OpenAsync();

        using var primary = new SecsMessage(21, 1, replyExpected: true) { Item = SecsItem.A(string.Empty) };
        using var reply = await pair.LeftLink.SendAsync(primary, TestContext.Current.CancellationToken);

        Assert.Equal(known ? SecsItem.U4(0u) : SecsItem.U4(), reply.Item![0][2]);
    }
}
