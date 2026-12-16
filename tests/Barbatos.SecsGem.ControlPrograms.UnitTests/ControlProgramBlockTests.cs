// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.ControlPrograms.UnitTests;

/// <summary>
/// S8F9/F10, the blocked request: a named program asked for a block at a time.
/// </summary>
/// <remarks>
/// <para>
/// Refused for as long as this package existed, on the ground that stream 8 has no family to read a
/// block vocabulary off. That was a claim about a stream, and <c>BLKNUM</c> and <c>BLKEND</c> are
/// items: the reference names each of them in several streams and defines neither, and
/// <c>Barbatos.SecsGem.ItemTransfer</c> serves S21F11 with both - the number as a <c>U4</c>, the end
/// as a <c>BOOLEAN</c>. So every field of this row reads, and what was left to decide is what the
/// reference never says: where counting starts. The stores count from one, because that is the
/// base whose mismatch is loud, and the tests below hold both halves of that.
/// </para>
/// <para>
/// Every test carries a timeout, for the reason the project file gives: a control that breaks the
/// equipment can leave a host waiting on a T3 the fake clock never advances.
/// </para>
/// </remarks>
public sealed class ControlProgramBlockTests
{
    private static readonly byte[] Ten = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9];

    private static CancellationToken Token => ControlProgramPair.Token;

    private static async Task<ControlProgramPair> OpenAsync(int blockSize, params (string Id, byte[] Body)[] programs)
    {
        var store = new ControlProgramInMemoryStore { BlockSize = blockSize };

        foreach (var (id, body) in programs)
        {
            store.Add(id, body, "1.0");
        }

        var pair = ControlProgramPair.Start(store);
        await pair.OpenAsync();

        return pair;
    }

    // ----------------------------------------------------------------- the blocks

    [Fact(Timeout = 15_000)]
    public async Task A_program_comes_back_in_blocks_counted_from_one_and_the_last_says_so()
    {
        await using var pair = await OpenAsync(4, ("BOOT-A", Ten));

        var first = await pair.Host.RequestBlockAsync("BOOT-A", 1, Token);
        var second = await pair.Host.RequestBlockAsync("BOOT-A", 2, Token);
        var third = await pair.Host.RequestBlockAsync("BOOT-A", 3, Token);

        // The block size is the machine's and never travels: the host learns where a block ends
        // from the bytes it was given, and where the program ends from BLKEND - which is exactly
        // what the blocked SEND lacks.
        Assert.Equal<byte[]>([0, 1, 2, 3], first!.Body.ToArray());
        Assert.Equal<byte[]>([4, 5, 6, 7], second!.Body.ToArray());
        Assert.Equal<byte[]>([8, 9], third!.Body.ToArray());

        Assert.Equal([false, false, true], new[] { first.IsLast, second.IsLast, third.IsLast });
        Assert.Equal([1u, 2u, 3u], new[] { first.Number, second.Number, third.Number });
        Assert.All(new[] { first, second, third }, block => Assert.Equal("BOOT-A", block.ControlProgramId));
        Assert.Equal(1u, ControlProgramBlock.FirstNumber);
    }

    [Fact(Timeout = 15_000)]
    public async Task Block_nought_and_a_block_past_the_last_are_no_block_and_neither_is_a_warning()
    {
        await using var pair = await OpenAsync(4, ("BOOT-A", Ten));

        // The half of the base argument that makes one the right choice: a host that counts from
        // nought asks for block nought FIRST, and is told there is none - before it has appended
        // anything. A machine counting from nought, asked for block one by a host counting from
        // one, would have handed over the second block and lost the first without a word.
        Assert.Null(await pair.Host.RequestBlockAsync("BOOT-A", 0, Token));
        Assert.Null(await pair.Host.RequestBlockAsync("BOOT-A", 4, Token));
        Assert.Null(await pair.Host.RequestBlockAsync("BOOT-A", uint.MaxValue, Token));

        // Logged, and at information: asking where counting starts is a legitimate question.
        Assert.Contains(
            pair.Log.Entries,
            entry => entry.Level == LogLevel.Information
                && entry.Message.Contains("block 0 of control program 'BOOT-A'", StringComparison.Ordinal));
        Assert.Empty(pair.Log.From(LogLevel.Warning));
        Assert.Empty(pair.HostLog.From(LogLevel.Warning));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_program_that_is_an_exact_number_of_blocks_ends_on_a_full_one()
    {
        await using var pair = await OpenAsync(5, ("BOOT-A", Ten));

        var second = await pair.Host.RequestBlockAsync("BOOT-A", 2, Token);

        // No empty block after it: a host that appended one would append nothing, but a host that
        // asked for it and was told "no such block" after a block that said "more to come" would be
        // looking at a machine contradicting itself.
        Assert.Equal<byte[]>([5, 6, 7, 8, 9], second!.Body.ToArray());
        Assert.True(second.IsLast);
        Assert.Null(await pair.Host.RequestBlockAsync("BOOT-A", 3, Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_empty_program_has_one_block_and_it_is_the_last()
    {
        await using var pair = await OpenAsync(4, ("EMPTY", []));

        var only = await pair.Host.RequestBlockAsync("EMPTY", 1, Token);

        // Told apart from "no such program" by coming back at all: a zero-length REPLY is no, and
        // this is a block with no bytes in it, an identifier, a number and BLKEND set.
        Assert.NotNull(only);
        Assert.True(only.IsLast);
        Assert.True(only.Body.IsEmpty);
        Assert.Null(await pair.Host.RequestBlockAsync("EMPTY", 2, Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_unknown_program_has_no_blocks_and_the_boot_program_cannot_be_named()
    {
        await using var pair = await OpenAsync(4, ("BOOT-A", Ten));

        Assert.Equal(ControlProgramGrant.Accepted, await pair.Host.InquireAsync((uint)Ten.Length, Token));
        Assert.Equal(ControlProgramAcknowledgement.Accepted, await pair.Host.SendAsync(Ten, Token));

        Assert.Null(await pair.Host.RequestBlockAsync("NOBODY", 1, Token));

        // The boot program is held under the empty identifier, which is this library's slot and
        // not a name a host is given - so it is write-only here as it is at S8F5, and the request
        // is a body this end cannot read rather than a program it does not have.
        Assert.Null(await pair.Host.RequestBlockAsync(ControlProgramInMemoryStore.BootProgramId, 1, Token));
        Assert.Contains(
            pair.Log.From(LogLevel.Warning),
            line => line.Contains("S8F9 arrived with a body this end could not read", StringComparison.Ordinal));
        Assert.Null(await pair.Memory.LoadBlockAsync(ControlProgramInMemoryStore.BootProgramId, 1, Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_program_too_large_for_one_block_is_assembled_whole_from_the_default_size()
    {
        var program = new byte[200_000];
        new Random(8).NextBytes(program);

        await using var pair = await OpenAsync(ControlProgramBlock.MaximumSize, ("FIRMWARE", program));

        // The loop the README shows, run for real: ask from the first, append, stop at BLKEND.
        using var assembled = new MemoryStream();
        var blocks = new List<ControlProgramBlock>();

        for (var number = ControlProgramBlock.FirstNumber; ; number++)
        {
            var block = await pair.Host.RequestBlockAsync("FIRMWARE", number, Token);

            Assert.NotNull(block);
            Assert.Equal(number, block.Number);

            blocks.Add(block);
            assembled.Write(block.Body.Span);

            if (block.IsLast)
            {
                break;
            }
        }

        Assert.Equal(program, assembled.ToArray());
        Assert.Equal(4, blocks.Count);
        Assert.Equal(200_000 - (3 * 65_536), blocks[^1].Body.Length);

        // And the blocks are the host's to keep: each one is far above the size the codec lends
        // out of a pool, and every reply that carried one has been disposed and its buffer handed
        // to the next. A block that still pointed into the first reply would now hold the fourth.
        Assert.Equal(program.AsSpan(0, 65_536).ToArray(), blocks[0].Body.ToArray());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_store_written_before_the_blocked_request_has_no_blocks_and_still_has_the_program()
    {
        var store = new SixMethodStore();

        await using var pair = ControlProgramPair.Start(store);
        await pair.OpenAsync();

        // LoadBlockAsync is defaulted, so a store that cuts no blocks says it has none - which is
        // true - while S8F5 still hands back the whole program it always did.
        Assert.Null(await pair.Host.RequestBlockAsync("BOOT-A", 1, Token));
        Assert.Equal(Ten, (await pair.Host.RequestAsync("BOOT-A", Token))?.Body.ToArray());
    }

    // ----------------------------------------------------------------- the wire

    [Fact(Timeout = 15_000)]
    public async Task The_request_goes_out_as_text_and_a_U4()
    {
        SecsFormat[] sent = [];

        await using var pair = ControlProgramPair.Start(answer: transaction =>
        {
            sent = [.. transaction.Message.Item!.Items.ToArray().Select(item => item.Format)];

            return new SecsMessage(8, 10, replyExpected: false) { Item = SecsItem.L() };
        });

        await pair.OpenAsync();
        await pair.Host.RequestBlockAsync("BOOT-A", 3, Token);

        // CPID off PPID's slot, and BLKNUM as S21F11 writes it - ITEMINDEX's U4, one item named by
        // three streams.
        Assert.Equal([SecsFormat.ASCII, SecsFormat.U4], sent);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_reply_goes_out_as_text_a_U4_a_BOOLEAN_and_binary()
    {
        await using var pair = await OpenAsync(4, ("BOOT-A", Ten));

        // Sent by hand on the host's own link, so the reply is the equipment's bytes and not this
        // package's reading of them - a tolerant reader cannot tell a BOOLEAN from a U1.
        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(8, 9, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("BOOT-A"), SecsItem.U4(3)),
            },
            Token);

        Assert.Equal(
            [SecsFormat.ASCII, SecsFormat.U4, SecsFormat.Boolean, SecsFormat.Binary],
            reply.Item!.Items.ToArray().Select(item => item.Format));
        Assert.True(reply.Item.Items[2].FirstValueOrDefault<bool>());
        Assert.Equal(2, reply.Item.Items[3].Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_block_number_in_another_unsigned_format_is_read_and_a_negative_one_is_not()
    {
        await using var pair = await OpenAsync(4, ("BOOT-A", Ten));

        using (var u1 = await pair.HostLink.SendAsync(
            new SecsMessage(8, 9, replyExpected: true) { Item = SecsItem.L(SecsItem.A("BOOT-A"), SecsItem.U1(2)) },
            Token))
        {
            Assert.Equal(4, u1.Item!.Count);
            Assert.Equal(2u, u1.Item.Items[1].FirstValueOrDefault<uint>());
        }

        using (var negative = await pair.HostLink.SendAsync(
            new SecsMessage(8, 9, replyExpected: true) { Item = SecsItem.L(SecsItem.A("BOOT-A"), SecsItem.I4(-1)) },
            Token))
        {
            Assert.Equal(0, negative.Item!.Count);
        }

        using (var three = await pair.HostLink.SendAsync(
            new SecsMessage(8, 9, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("BOOT-A"), SecsItem.U4(1), SecsItem.U4(2)),
            },
            Token))
        {
            Assert.Equal(0, three.Item!.Count);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_flag_that_is_not_a_BOOLEAN_is_not_a_block()
    {
        await using var pair = ControlProgramPair.Start(answer: _ => new SecsMessage(8, 10, replyExpected: false)
        {
            Item = SecsItem.L(
                SecsItem.A("BOOT-A"),
                SecsItem.U4(1),
                SecsItem.U1(1),
                SecsItem.B(0x7F)),
        });

        await pair.OpenAsync();

        // S21F11's rule for the same item: a host that misread "more to come" as "that was the
        // last" would stop half way through a program.
        await Assert.ThrowsAsync<SecsException>(
            async () => await pair.Host.RequestBlockAsync("BOOT-A", 1, Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_reply_for_another_block_is_logged_and_returned_as_it_arrived()
    {
        await using var pair = ControlProgramPair.Start(answer: _ => new SecsMessage(8, 10, replyExpected: false)
        {
            Item = SecsItem.L(
                SecsItem.A("BOOT-A"),
                SecsItem.U4(2),
                SecsItem.Boolean(false),
                SecsItem.B(0x7F)),
        });

        await pair.OpenAsync();

        var block = await pair.Host.RequestBlockAsync("BOOT-A", 1, Token);

        // The echo is the only correlation the row has, and the S8F6 rule applies: log it and hand
        // the block back as it came, so the caller assembling a program is the one who refuses it.
        Assert.Equal(2u, block!.Number);
        Assert.Contains(
            pair.HostLog.From(LogLevel.Warning),
            line => line.Contains("block 2 of 'BOOT-A' for a request that asked for block 1", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task The_equipment_sends_the_block_the_store_handed_it_so_a_wrong_one_is_caught()
    {
        var inner = new ControlProgramInMemoryStore { BlockSize = 4 };
        inner.Add("BOOT-A", Ten, "1.0");

        await using var pair = ControlProgramPair.Start(new NextBlockStore(inner));
        await pair.OpenAsync();

        var block = await pair.Host.RequestBlockAsync("BOOT-A", 1, Token);

        // S8F10 carries the block's OWN identifier and number, not the request's - so a store that
        // answered with the wrong block is caught by the host's echo check, the only correlation the
        // row has. Echoing the request instead would label the second block as the first and the
        // host would append it in the first one's place without a word.
        Assert.Equal(2u, block!.Number);
        Assert.Equal<byte[]>([4, 5, 6, 7], block.Body.ToArray());
        Assert.Contains(
            pair.HostLog.From(LogLevel.Warning),
            line => line.Contains("block 2 of 'BOOT-A' for a request that asked for block 1", StringComparison.Ordinal));
    }

    // ----------------------------------------------------------------- the store's own rules

    [Fact(Timeout = 15_000)]
    public void A_block_size_is_at_least_one_byte_and_stays_off_the_large_object_heap()
    {
        var memory = new ControlProgramInMemoryStore();

        Assert.Equal(ControlProgramBlock.MaximumSize, memory.BlockSize);
        Assert.Equal(65_536, ControlProgramBlock.MaximumSize);
        Assert.True(ControlProgramBlock.MaximumSize < 85_000);

        Assert.Throws<ArgumentOutOfRangeException>(() => memory.BlockSize = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => memory.BlockSize = ControlProgramBlock.MaximumSize + 1);

        memory.BlockSize = 1;
        Assert.Equal(1, memory.BlockSize);
    }

    [Fact(Timeout = 15_000)]
    public void A_block_describes_itself_for_a_log()
    {
        Assert.Equal(
            "block 3 of BOOT-A, 2 byte(s), the last",
            new ControlProgramBlock { ControlProgramId = "BOOT-A", Number = 3, IsLast = true, Body = new byte[2] }.ToString());

        Assert.Equal(
            "block 1 of BOOT-A, 4 byte(s)",
            new ControlProgramBlock { ControlProgramId = "BOOT-A", Number = 1, IsLast = false, Body = new byte[4] }.ToString());
    }

    /// <summary>A store that answers every block request with the block after the one asked for.</summary>
    private sealed class NextBlockStore(ControlProgramInMemoryStore inner) : IControlProgramStore
    {
        public ValueTask<ControlProgramGrant> InquireAsync(uint length, CancellationToken cancellationToken)
            => inner.InquireAsync(length, cancellationToken);

        public ValueTask<ControlProgramAcknowledgement> SaveAsync(ReadOnlyMemory<byte> body, CancellationToken cancellationToken)
            => inner.SaveAsync(body, cancellationToken);

        public ValueTask<ReadOnlyMemory<byte>?> LoadAsync(string controlProgramId, CancellationToken cancellationToken)
            => inner.LoadAsync(controlProgramId, cancellationToken);

        public ValueTask<ControlProgramBlock?> LoadBlockAsync(string controlProgramId, uint blockNumber, CancellationToken cancellationToken)
            => inner.LoadBlockAsync(controlProgramId, blockNumber + 1, cancellationToken);

        public ValueTask<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken)
            => inner.ListAsync(cancellationToken);

        public ValueTask<ControlProgramAcknowledgement> AbortAsync(string controlProgramId, CancellationToken cancellationToken)
            => inner.AbortAsync(controlProgramId, cancellationToken);

        public ValueTask<string?> RevisionAsync(string controlProgramId, CancellationToken cancellationToken)
            => inner.RevisionAsync(controlProgramId, cancellationToken);
    }

    /// <summary>A store with the six methods a store had before S8F9 was served, and nothing else.</summary>
    private sealed class SixMethodStore : IControlProgramStore
    {
        public ValueTask<ControlProgramGrant> InquireAsync(uint length, CancellationToken cancellationToken)
            => ValueTask.FromResult(ControlProgramGrant.NoSpace);

        public ValueTask<ControlProgramAcknowledgement> SaveAsync(ReadOnlyMemory<byte> body, CancellationToken cancellationToken)
            => ValueTask.FromResult(ControlProgramAcknowledgement.Denied);

        public ValueTask<ReadOnlyMemory<byte>?> LoadAsync(string controlProgramId, CancellationToken cancellationToken)
            => ValueTask.FromResult<ReadOnlyMemory<byte>?>(controlProgramId == "BOOT-A" ? Ten : null);

        public ValueTask<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<string>>(["BOOT-A"]);

        public ValueTask<ControlProgramAcknowledgement> AbortAsync(string controlProgramId, CancellationToken cancellationToken)
            => ValueTask.FromResult(ControlProgramAcknowledgement.Denied);

        public ValueTask<string?> RevisionAsync(string controlProgramId, CancellationToken cancellationToken)
            => ValueTask.FromResult<string?>("1.0");
    }
}
