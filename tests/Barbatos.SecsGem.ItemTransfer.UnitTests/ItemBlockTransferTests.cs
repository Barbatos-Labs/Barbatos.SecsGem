// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.ItemTransfer.UnitTests;

/// <summary>
/// The blocked half of stream 21 - S21F9 and S21F11 - driven end to end.
/// </summary>
/// <remarks>
/// <para>
/// <strong>No blocked transfer was implemented in this repository for many chapters</strong>, and
/// the stated reason was that <c>BLKNUM</c>, <c>BLKEND</c> and <c>BLKSIZE</c> are written by the
/// sending end and read by the receiving one - "the one thing an opaque field cannot be". That is
/// true and it was never the question: nothing here had to be carried opaquely, because the
/// reference writes the vocabulary down and simply never uses it.
/// </para>
/// <para>
/// <strong>Stream 21 defines seven <c>ITEM*</c> items that describe this transfer and that no row
/// names</strong>: <c>ITEMPART</c> a <c>B</c>, <c>ITEMPARTLENGTH</c> a <c>U4[1]</c>,
/// <c>ITEMPARTCOUNT</c>, <c>ITEMINDEX</c> and <c>ITEMLENGTH</c> <c>U4</c>s, <c>ITEMACK</c> a
/// <c>B[1]</c> and <c>ITEMERROR</c> a <c>U1</c>. So a block number is <c>ITEMINDEX</c>'s format and
/// a block size is <c>ITEMPARTLENGTH</c>'s, read off this stream's own family the way <c>CJID</c>
/// read off <c>CTLJOBID</c> and <c>SPACEAVAIL</c> would have read off <c>RMSPACE</c>.
/// </para>
/// <para>
/// <strong>And that is why this is stream 21 alone.</strong> The whole of stream 8's <c>CP*</c>
/// vocabulary is <c>CPNAME</c> and <c>CPVAL</c>, two remote-command parameters, and stream 13's
/// <c>DS*</c> is an identifier, a name and a period. There a block number is a <em>shared</em> gap -
/// a vocabulary the source never wrote down - and the working agreement says to leave those rows
/// alone. <c>SecsCatalogRefusalPartitionTests</c> holds that measurement.
/// </para>
/// </remarks>
public sealed class ItemBlockTransferTests
{
    private static byte[] Block(byte value, int size)
    {
        var block = new byte[size];

        block.AsSpan().Fill(value);

        return block;
    }

    [Fact(Timeout = 20_000)]
    public async Task An_item_sent_in_blocks_arrives_as_one_byte_string()
    {
        await using var pair = ItemPair.Start();
        await pair.OpenAsync();

        var (grant, _) = await pair.Left.RequestBlocksAsync("FIRMWARE", blockSize: 4, ItemPair.Token);

        Assert.Equal(ItemTransferGrant.Accepted, grant.Grant);
        Assert.Equal(4u, grant.BlockSize);
        Assert.Equal(1, pair.RightStore.BlockedCount);

        // Three blocks, the last one short - which is the only one that may be.
        foreach (var (number, value, size, last) in new (uint Number, byte Value, int Size, bool Last)[]
        {
            (1, 0xA1, 4, false),
            (2, 0xB2, 4, false),
            (3, 0xC3, 2, true),
        })
        {
            var (echoed, acknowledgement) = await pair.Left.SendBlockAsync(
                "FIRMWARE",
                number,
                last,
                Block(value, size),
                ItemPair.Token);

            // The number is echoed, which is the only correlation a blocked send has: S21F12
            // carries BLKNUM and BLKACK and nothing else.
            Assert.Equal(number, echoed);
            Assert.Equal(ItemAcknowledgement.Accepted, acknowledgement);
        }

        // Nothing is in flight once the last block has arrived, and the item is in the directory.
        Assert.Equal(0, pair.RightStore.BlockedCount);

        var held = pair.RightStore.Contents("FIRMWARE");

        Assert.NotNull(held);
        Assert.Equal(SecsFormat.Binary, held!.Format);

        using var decoded = held.Decode();

        Assert.Equal<byte[]>(
            [0xA1, 0xA1, 0xA1, 0xA1, 0xB2, 0xB2, 0xB2, 0xB2, 0xC3, 0xC3],
            decoded!.GetSpan<byte>().ToArray());

        // A B and not a list, because ITEMPART is defined as a B - the other reading, each block an
        // item of its own and the whole a list of them, is a nesting that definition contradicts.
        Assert.Equal(10u, pair.RightStore.Find("FIRMWARE")!.Length);
    }

    [Fact(Timeout = 20_000)]
    public async Task A_receiver_reduces_the_block_size_instead_of_refusing_the_transfer()
    {
        await using var pair = ItemPair.Start();

        pair.RightStore.MaximumBlockSize = 8;

        await pair.OpenAsync();

        // The one thing S21F9 adds over S21F5, and the reason its reply carries a second item: a
        // receiver that cannot take blocks of the size offered says so rather than saying no.
        var (grant, _) = await pair.Left.RequestBlocksAsync("FIRMWARE", blockSize: 64, ItemPair.Token);

        Assert.Equal(ItemTransferGrant.Accepted, grant.Grant);
        Assert.Equal(8u, grant.BlockSize);

        // And a block of the size that was ASKED for is refused, which is what makes the echo
        // load-bearing rather than advisory.
        var (_, refused) = await pair.Left.SendBlockAsync(
            "FIRMWARE",
            1,
            last: false,
            Block(0xA1, 64),
            ItemPair.Token);

        Assert.Equal(ItemAcknowledgement.Denied, refused);

        var (_, taken) = await pair.Left.SendBlockAsync(
            "FIRMWARE",
            1,
            last: true,
            Block(0xA1, 8),
            ItemPair.Token);

        Assert.Equal(ItemAcknowledgement.Accepted, taken);
    }

    [Fact(Timeout = 20_000)]
    public async Task Blocks_have_to_arrive_in_order_and_the_first_one_sets_the_base()
    {
        await using var pair = ItemPair.Start();
        await pair.OpenAsync();

        await pair.Left.RequestBlocksAsync("FIRMWARE", blockSize: 4, ItemPair.Token);

        // Nothing in the reference says whether a block number starts at nought or one, so the
        // first block sets the base rather than this store choosing - here it is seven.
        var (_, first) = await pair.Left.SendBlockAsync("FIRMWARE", 7, last: false, Block(0xA1, 4), ItemPair.Token);

        Assert.Equal(ItemAcknowledgement.Accepted, first);

        // In order is forced and not a preference: no row carries a block's offset and BLKSIZE is
        // agreed once for the whole transfer, so a receiver that took block nine before block
        // eight would have nowhere to put it.
        var (_, skipped) = await pair.Left.SendBlockAsync("FIRMWARE", 9, last: false, Block(0xB2, 4), ItemPair.Token);

        Assert.Equal(ItemAcknowledgement.Denied, skipped);

        var (_, repeated) = await pair.Left.SendBlockAsync("FIRMWARE", 7, last: false, Block(0xB2, 4), ItemPair.Token);

        Assert.Equal(ItemAcknowledgement.Denied, repeated);

        var (_, next) = await pair.Left.SendBlockAsync("FIRMWARE", 8, last: true, Block(0xB2, 1), ItemPair.Token);

        Assert.Equal(ItemAcknowledgement.Accepted, next);

        using var decoded = pair.RightStore.Contents("FIRMWARE")!.Decode();

        Assert.Equal<byte[]>([0xA1, 0xA1, 0xA1, 0xA1, 0xB2], decoded!.GetSpan<byte>().ToArray());
    }

    [Fact(Timeout = 20_000)]
    public async Task A_block_with_no_grant_and_a_second_transfer_of_one_item_are_both_refused()
    {
        await using var pair = ItemPair.Start();
        await pair.OpenAsync();

        var (_, ungranted) = await pair.Left.SendBlockAsync(
            "FIRMWARE",
            1,
            last: false,
            Block(0xA1, 4),
            ItemPair.Token);

        Assert.Equal(ItemAcknowledgement.Denied, ungranted);

        await pair.Left.RequestBlocksAsync("FIRMWARE", blockSize: 4, ItemPair.Token);

        // One blocked transfer per item at a time: the only correlation S21F11 carries is the
        // identifier, so two at once would be two senders appending to one buffer.
        var (second, _) = await pair.Left.RequestBlocksAsync("FIRMWARE", blockSize: 4, ItemPair.Token);

        Assert.Equal(ItemTransferGrant.Busy, second.Grant);
        Assert.Equal(0u, second.BlockSize);

        // And blocks of nothing never end, which the table has no code for - DuplicateOrInvalid is
        // the nearest it names.
        var (nothing, _) = await pair.Left.RequestBlocksAsync("OTHER", blockSize: 0, ItemPair.Token);

        Assert.Equal(ItemTransferGrant.DuplicateOrInvalid, nothing.Grant);
    }

    [Fact(Timeout = 20_000)]
    public async Task An_abort_is_the_only_way_out_of_a_blocked_transfer()
    {
        await using var pair = ItemPair.Start();
        await pair.OpenAsync();

        var (_, dataId) = await pair.Left.RequestBlocksAsync("FIRMWARE", blockSize: 4, ItemPair.Token);

        await pair.Left.SendBlockAsync("FIRMWARE", 1, last: false, Block(0xA1, 4), ItemPair.Token);

        Assert.Equal(1, pair.RightStore.BlockedCount);

        // S21F11 has no "give up", so the transfer would otherwise hold the identifier until the
        // process ended - and S21F15 is the row that lets go, which is why it answers a blocked
        // transfer as readily as an unblocked grant.
        Assert.Equal(
            ItemAcknowledgement.Accepted,
            await pair.Left.AbortAsync("FIRMWARE", dataId, ItemPair.Token));

        Assert.Equal(0, pair.RightStore.BlockedCount);
        Assert.Null(pair.RightStore.Contents("FIRMWARE"));

        // And the blocks that were taken are gone with it: a half-received item is a transaction in
        // flight, so it ends the way an interruption ends and the sender starts again.
        await pair.Left.RequestBlocksAsync("FIRMWARE", blockSize: 4, ItemPair.Token);

        var (_, acknowledgement) = await pair.Left.SendBlockAsync(
            "FIRMWARE",
            1,
            last: true,
            Block(0xB2, 2),
            ItemPair.Token);

        Assert.Equal(ItemAcknowledgement.Accepted, acknowledgement);

        using var decoded = pair.RightStore.Contents("FIRMWARE")!.Decode();

        Assert.Equal<byte[]>([0xB2, 0xB2], decoded!.GetSpan<byte>().ToArray());
    }

    [Fact(Timeout = 20_000)]
    public async Task A_block_that_is_not_a_byte_string_is_refused_because_ITEMPART_is_a_B()
    {
        await using var pair = ItemPair.Start();
        await pair.OpenAsync();

        await pair.Left.RequestBlocksAsync("FIRMWARE", blockSize: 4, ItemPair.Token);

        // Sent by hand, because the peer's own method takes bytes and cannot make this mistake.
        // The blocked half carries byte strings where S21F7 carries any item, and that is the
        // dictionary's doing rather than this package's: ITEMPART is defined as a B.
        using var reply = await pair.LeftLink.SendAsync(
            new SecsMessage(21, 11, replyExpected: true)
            {
                Item = SecsItem.L(
                    SecsItem.A("FIRMWARE"),
                    SecsItem.U4(1),
                    SecsItem.Boolean(true),
                    SecsItem.L(SecsItem.A("not bytes"))),
            },
            ItemPair.Token);

        Assert.Equal(12, reply.F);
        Assert.Equal((byte)ItemAcknowledgement.Denied, reply.Item!.Items[1].GetSpan<byte>()[0]);
        Assert.Null(pair.RightStore.Contents("FIRMWARE"));
    }

    [Fact(Timeout = 20_000)]
    public async Task A_body_neither_blocked_row_can_read_is_refused_and_logged()
    {
        await using var pair = ItemPair.Start();
        await pair.OpenAsync();

        using var grant = await pair.LeftLink.SendAsync(
            new SecsMessage(21, 9, replyExpected: true) { Item = SecsItem.A("not a list") },
            ItemPair.Token);

        Assert.Equal((byte)ItemTransferGrant.DuplicateOrInvalid, grant.Item!.Items[0].GetSpan<byte>()[0]);
        Assert.Equal(0u, grant.Item.Items[1].GetSpan<uint>()[0]);

        using var block = await pair.LeftLink.SendAsync(
            new SecsMessage(21, 11, replyExpected: true) { Item = SecsItem.A("not a list") },
            ItemPair.Token);

        // The number is echoed as a zero, because S21F12 has two items and no way to say "I could
        // not read your body" - a refusal is all it can carry.
        Assert.Equal(0u, block.Item!.Items[0].GetSpan<uint>()[0]);
        Assert.Equal((byte)ItemAcknowledgement.Denied, block.Item.Items[1].GetSpan<byte>()[0]);

        await ItemPair.WaitUntilAsync(
            () => pair.RightLog.From(LogLevel.Warning).Count >= 2,
            "the right end to say why twice");

        Assert.Contains(pair.RightLog.From(LogLevel.Warning), line => line.Contains("S21F9", StringComparison.Ordinal));
        Assert.Contains(pair.RightLog.From(LogLevel.Warning), line => line.Contains("S21F11", StringComparison.Ordinal));
    }

    [Fact(Timeout = 20_000)]
    public async Task A_store_that_implements_neither_blocked_row_refuses_both()
    {
        await using var pair = ItemPair.Start(right: new BareStore());
        await pair.OpenAsync();

        // Both members are default implementations on the interface, so a store written before
        // this chapter still compiles and still answers: GRANT 2, no space available, which is the
        // nearest of the four codes the table names to "I do not do this".
        var (grant, _) = await pair.Left.RequestBlocksAsync("FIRMWARE", blockSize: 4, ItemPair.Token);

        Assert.Equal(ItemTransferGrant.NoSpace, grant.Grant);

        var (_, acknowledgement) = await pair.Left.SendBlockAsync(
            "FIRMWARE",
            1,
            last: true,
            Block(0xA1, 4),
            ItemPair.Token);

        Assert.Equal(ItemAcknowledgement.Denied, acknowledgement);
    }

    // A store with no overrides at all, which is how the two defaults get driven over a wire.
    private sealed class BareStore : IItemStore
    {
        public ValueTask<IReadOnlyList<Item>> ListAsync(string itemType, CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<Item>>([]);

        public ValueTask<IReadOnlyList<ItemAttribute>> AttributesAsync(
            ItemAttributeRequest request,
            CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<ItemAttribute>>([]);

        public ValueTask<ItemTransferGrant> RequestAsync(
            ItemTransferRequest request,
            CancellationToken cancellationToken)
            => ValueTask.FromResult(ItemTransferGrant.NoSpace);

        public ValueTask<ItemAcknowledgement> SaveAsync(
            string itemId,
            uint dataId,
            ItemPayload data,
            CancellationToken cancellationToken)
            => ValueTask.FromResult(ItemAcknowledgement.Denied);

        public ValueTask<ItemAcknowledgement> AbortAsync(
            string itemId,
            uint dataId,
            CancellationToken cancellationToken)
            => ValueTask.FromResult(ItemAcknowledgement.Denied);

        public ValueTask<ItemAcknowledgement> DeleteAsync(string itemId, CancellationToken cancellationToken)
            => ValueTask.FromResult(ItemAcknowledgement.Denied);
    }
}
