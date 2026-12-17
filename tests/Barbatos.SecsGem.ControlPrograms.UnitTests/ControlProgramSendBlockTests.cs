// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.ControlPrograms.UnitTests;

/// <summary>
/// S8F7/F8, the blocked send: a named program given to the machine a block at a time.
/// </summary>
/// <remarks>
/// <para>
/// Kept out one chapter longer than the blocked request, on the ground that it carries no
/// <c>BLKEND</c> and so a machine could never learn that the last block had arrived. True of the
/// row and not of the transfer: S8F1 told the machine the length before the first block was sent,
/// and of the reference's four messages that carry a block, the two that name an end are exactly
/// the two whose receiver was never told one. So the block that brings what has arrived to the
/// granted length is the last, and that is the rule these tests hold both stores to.
/// </para>
/// <para>
/// The rest are S21F11's rules, for S21F11's reasons - in order, the first block setting the base -
/// and the rename's from chapter 91: a refused block changes nothing, because <c>ACKC8</c> has one
/// refusal and "nothing happened" is the meaning a host can always act on.
/// </para>
/// <para>
/// Every test carries a timeout, for the reason the project file gives.
/// </para>
/// </remarks>
public sealed class ControlProgramSendBlockTests
{
    private static readonly byte[] Ten = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9];

    private static CancellationToken Token => ControlProgramPair.Token;

    private static Task<ControlProgramAcknowledgement> Block(IControlProgramStore store, string id, uint number, byte[] bytes)
        => store.SaveBlockAsync(id, number, bytes, Token).AsTask();

    // ----------------------------------------------------------------- the end is the grant's

    [Fact(Timeout = 15_000)]
    public async Task The_block_that_reaches_the_granted_length_stores_the_program_and_none_before_it_does()
    {
        var store = new ControlProgramInMemoryStore();

        Assert.Equal(ControlProgramGrant.Accepted, await store.InquireAsync(10, Token));

        Assert.Equal(ControlProgramAcknowledgement.Accepted, await Block(store, "BOOT-A", 1, [0, 1, 2, 3]));
        Assert.Equal(ControlProgramAcknowledgement.Accepted, await Block(store, "BOOT-A", 2, [4, 5, 6, 7]));

        // Eight of ten: a transfer in flight, so nothing is a program yet - not in the store, not in
        // the directory a host lists - and the grant is still being spent.
        Assert.Null(store.Find("BOOT-A"));
        Assert.Empty(await store.ListAsync(Token));
        Assert.Equal("BOOT-A", store.ReceivingProgramId);
        Assert.Equal(8, store.ReceivedLength);
        Assert.Equal(10u, store.GrantedLength);

        Assert.Equal(ControlProgramAcknowledgement.Accepted, await Block(store, "BOOT-A", 3, [8, 9]));

        // The third block brought it to ten, so it was the last: stored, and the grant spent.
        Assert.Equal(Ten, store.Find("BOOT-A")?.Body.ToArray());
        Assert.Equal(["BOOT-A"], await store.ListAsync(Token));
        Assert.Null(store.GrantedLength);
        Assert.Null(store.ReceivingProgramId);
        Assert.Equal(0, store.ReceivedLength);

        // And with no revision, because S8F7 carries no SOFTREV.
        Assert.Null(await store.RevisionAsync("BOOT-A", Token));

        // The grant is spent, so the next block is a transfer nobody made room for.
        Assert.Equal(ControlProgramAcknowledgement.Denied, await Block(store, "BOOT-A", 4, [10]));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_block_that_would_carry_the_total_past_the_grant_is_refused_and_the_right_one_still_completes()
    {
        var store = new ControlProgramInMemoryStore();

        await store.InquireAsync(10, Token);
        await Block(store, "BOOT-A", 1, [0, 1, 2, 3]);

        // Seven more would make eleven. Refused, and nothing moves: the run still waits for block
        // two, holding the four bytes it had.
        Assert.Equal(ControlProgramAcknowledgement.Denied, await Block(store, "BOOT-A", 2, [4, 5, 6, 7, 8, 9, 10]));
        Assert.Equal(4, store.ReceivedLength);
        Assert.Equal(10u, store.GrantedLength);

        Assert.Equal(ControlProgramAcknowledgement.Accepted, await Block(store, "BOOT-A", 2, [4, 5, 6, 7, 8, 9]));
        Assert.Equal(Ten, store.Find("BOOT-A")?.Body.ToArray());
    }

    [Fact(Timeout = 15_000)]
    public async Task An_empty_program_is_one_empty_block_under_a_grant_of_nought()
    {
        var store = new ControlProgramInMemoryStore();

        await store.InquireAsync(0, Token);

        // A grant of nought has room for no byte at all.
        Assert.Equal(ControlProgramAcknowledgement.Denied, await Block(store, "EMPTY", 1, [1]));
        Assert.Null(store.Find("EMPTY"));

        // And one empty block reaches it, which is what SendProgramInBlocksAsync sends.
        Assert.Equal(ControlProgramAcknowledgement.Accepted, await Block(store, "EMPTY", 1, []));
        Assert.True(store.Find("EMPTY")?.Body.IsEmpty);
        Assert.Equal(["EMPTY"], await store.ListAsync(Token));
    }

    // ----------------------------------------------------------------- S21F11's two rules

    [Fact(Timeout = 15_000)]
    public async Task The_first_block_sets_the_base_whatever_it_is()
    {
        // The base mattered at S8F9 because there the host names a block the machine must FIND.
        // Here the machine finds nothing - it appends - so a host counting from nought, or from
        // seven, sends a program as well as one counting from one.
        foreach (var first in new uint[] { 0, 1, 7, uint.MaxValue - 2 })
        {
            var store = new ControlProgramInMemoryStore();

            await store.InquireAsync(10, Token);

            Assert.Equal(ControlProgramAcknowledgement.Accepted, await Block(store, "BOOT-A", first, [0, 1, 2, 3]));
            Assert.Equal(ControlProgramAcknowledgement.Accepted, await Block(store, "BOOT-A", first + 1, [4, 5, 6, 7]));
            Assert.Equal(ControlProgramAcknowledgement.Accepted, await Block(store, "BOOT-A", first + 2, [8, 9]));
            Assert.Equal(Ten, store.Find("BOOT-A")?.Body.ToArray());
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task The_number_after_the_largest_does_not_wrap_to_nought()
    {
        var store = new ControlProgramInMemoryStore();

        await store.InquireAsync(10, Token);

        Assert.Equal(ControlProgramAcknowledgement.Accepted, await Block(store, "BOOT-A", uint.MaxValue, [0, 1, 2, 3]));

        // The run counts in a long, so the next number is 2^32 and no BLKNUM can carry it - where a
        // uint would have wrapped and taken block nought as the second block.
        Assert.Equal(ControlProgramAcknowledgement.Denied, await Block(store, "BOOT-A", 0, [4, 5, 6, 7, 8, 9]));
        Assert.Equal(4, store.ReceivedLength);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_block_out_of_order_is_refused_and_changes_nothing()
    {
        var store = new ControlProgramInMemoryStore();

        await store.InquireAsync(10, Token);
        await Block(store, "BOOT-A", 1, [0, 1, 2, 3]);

        // A gap, a repeat and a step back: no row carries an offset, so a block that is not the
        // next one has nowhere to go - and a repeat is refused rather than appended twice.
        Assert.Equal(ControlProgramAcknowledgement.Denied, await Block(store, "BOOT-A", 3, [8, 9]));
        Assert.Equal(ControlProgramAcknowledgement.Denied, await Block(store, "BOOT-A", 1, [0, 1, 2, 3]));
        Assert.Equal(ControlProgramAcknowledgement.Denied, await Block(store, "BOOT-A", 0, [0, 1, 2, 3]));

        Assert.Equal(4, store.ReceivedLength);
        Assert.Equal("BOOT-A", store.ReceivingProgramId);

        Assert.Equal(ControlProgramAcknowledgement.Accepted, await Block(store, "BOOT-A", 2, [4, 5, 6, 7]));
        Assert.Equal(ControlProgramAcknowledgement.Accepted, await Block(store, "BOOT-A", 3, [8, 9]));
        Assert.Equal(Ten, store.Find("BOOT-A")?.Body.ToArray());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_block_of_another_program_is_a_second_transfer_on_one_grant_and_is_refused()
    {
        var store = new ControlProgramInMemoryStore();

        await store.InquireAsync(10, Token);
        await Block(store, "BOOT-A", 1, [0, 1, 2, 3]);

        Assert.Equal(ControlProgramAcknowledgement.Denied, await Block(store, "BOOT-B", 2, [4, 5, 6, 7]));
        Assert.Equal(ControlProgramAcknowledgement.Denied, await Block(store, "BOOT-B", 1, [0, 1, 2, 3]));

        // Case matters, as it does everywhere a CPID is compared here.
        Assert.Equal(ControlProgramAcknowledgement.Denied, await Block(store, "boot-a", 2, [4, 5, 6, 7]));

        Assert.Equal("BOOT-A", store.ReceivingProgramId);
        Assert.Equal(4, store.ReceivedLength);
        Assert.Null(store.Find("BOOT-B"));
    }

    // ----------------------------------------------------------------- one grant, one transfer

    [Fact(Timeout = 15_000)]
    public async Task S8F3_is_refused_while_a_run_is_spending_the_grant_and_the_run_stands()
    {
        var store = new ControlProgramInMemoryStore();

        await store.InquireAsync(10, Token);
        await Block(store, "BOOT-A", 1, [0, 1, 2, 3]);

        // The boot program would be a second transfer on the grant the run is spending - and of
        // exactly the granted length, so a store that checked only the length would take it.
        Assert.Equal(ControlProgramAcknowledgement.Denied, await store.SaveAsync(Ten, Token));
        Assert.Null(store.Find(ControlProgramInMemoryStore.BootProgramId));
        Assert.Equal(4, store.ReceivedLength);
        Assert.Equal(10u, store.GrantedLength);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_new_grant_begins_a_new_transfer_and_drops_the_old_run()
    {
        var store = new ControlProgramInMemoryStore();

        await store.InquireAsync(10, Token);
        await Block(store, "BOOT-A", 1, [0, 1, 2, 3]);

        Assert.Equal(ControlProgramGrant.Accepted, await store.InquireAsync(6, Token));

        Assert.Null(store.ReceivingProgramId);
        Assert.Equal(0, store.ReceivedLength);

        // The old run's bytes are gone with it. The block numbered as its next one is now the FIRST
        // block of a new run - the first block sets the base - so the program it completes is six
        // bytes from block two on, and the four the old run held are in it nowhere.
        Assert.Equal(ControlProgramAcknowledgement.Accepted, await Block(store, "BOOT-A", 2, [4, 5, 6, 7]));
        Assert.Equal(4, store.ReceivedLength);
        Assert.Equal(ControlProgramAcknowledgement.Accepted, await Block(store, "BOOT-A", 3, [8, 9]));
        Assert.Equal<byte[]>([4, 5, 6, 7, 8, 9], store.Find("BOOT-A")?.Body.ToArray());
    }

    [Fact(Timeout = 15_000)]
    public async Task An_abort_naming_the_run_releases_it_and_one_naming_another_program_aborts_nothing()
    {
        var store = new ControlProgramInMemoryStore();

        await store.InquireAsync(10, Token);
        await Block(store, "BOOT-A", 1, [0, 1, 2, 3]);

        // S8F13 carries a CPID, and a blocked send is the one transfer in stream 8 that has one.
        Assert.Equal(ControlProgramAcknowledgement.Denied, await store.AbortAsync("BOOT-B", Token));
        Assert.Equal("BOOT-A", store.ReceivingProgramId);
        Assert.Equal(10u, store.GrantedLength);

        Assert.Equal(ControlProgramAcknowledgement.Accepted, await store.AbortAsync("BOOT-A", Token));
        Assert.Null(store.ReceivingProgramId);
        Assert.Null(store.GrantedLength);
        Assert.Null(store.Find("BOOT-A"));

        // Nothing is held, so there is nothing to abort.
        Assert.Equal(ControlProgramAcknowledgement.Denied, await store.AbortAsync("BOOT-A", Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_grant_no_block_has_named_aborts_under_any_name_and_keeps_what_is_stored()
    {
        var store = new ControlProgramInMemoryStore();
        store.Add("BOOT-A", Ten, "1.4.2");

        await store.InquireAsync(10, Token);

        // The reading S8F13 had before the blocked send was served, kept because an anonymous
        // grant has no name to check.
        Assert.Equal(ControlProgramAcknowledgement.Accepted, await store.AbortAsync("ANYTHING", Token));
        Assert.Null(store.GrantedLength);

        // And aborting is not deleting.
        Assert.Equal(Ten, store.Find("BOOT-A")?.Body.ToArray());
        Assert.Equal("1.4.2", await store.RevisionAsync("BOOT-A", Token));
    }

    // ----------------------------------------------------------------- names and room

    [Fact(Timeout = 15_000)]
    public async Task A_program_sent_in_blocks_replaces_one_and_drops_the_revision_it_had()
    {
        var store = new ControlProgramInMemoryStore();
        store.Add("BOOT-A", new byte[] { 0xFF }, "1.4.2");

        await store.InquireAsync(10, Token);
        await Block(store, "BOOT-A", 1, Ten);

        // The revision described the byte that was replaced. S8F7 brought no SOFTREV for the new
        // bytes, and keeping the old one would answer S8F16 with a number that is no longer true -
        // the reason a stream 15 send clears a recipe's version.
        Assert.Equal(Ten, store.Find("BOOT-A")?.Body.ToArray());
        Assert.Null(await store.RevisionAsync("BOOT-A", Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task Capacity_is_checked_at_the_first_block_and_a_replacement_is_not_a_new_program()
    {
        var store = new ControlProgramInMemoryStore { Capacity = 1 };
        store.Add("BOOT-A", new byte[] { 0xFF }, "1.4.2");

        // The inquire names nothing, so it cannot know whether the program will be new.
        Assert.Equal(ControlProgramGrant.Accepted, await store.InquireAsync(10, Token));

        // The first block is the first moment a name is known: a second program has no room.
        Assert.Equal(ControlProgramAcknowledgement.Denied, await Block(store, "BOOT-B", 1, Ten));
        Assert.Null(store.Find("BOOT-B"));
        Assert.Null(store.ReceivingProgramId);

        Assert.Equal(ControlProgramAcknowledgement.Accepted, await Block(store, "BOOT-A", 1, Ten));
        Assert.Equal(Ten, store.Find("BOOT-A")?.Body.ToArray());
    }

    [Fact(Timeout = 15_000)]
    public async Task The_boot_program_does_not_count_against_capacity_and_is_untouched_by_a_blocked_send()
    {
        var store = new ControlProgramInMemoryStore { Capacity = 1 };

        await store.InquireAsync(2, Token);
        await store.SaveAsync(new byte[] { 0xB0, 0x07 }, Token);

        await store.InquireAsync(10, Token);
        Assert.Equal(ControlProgramAcknowledgement.Accepted, await Block(store, "BOOT-A", 1, Ten));

        Assert.Equal<byte[]>([0xB0, 0x07], store.Find(ControlProgramInMemoryStore.BootProgramId)?.Body.ToArray());
        Assert.Equal(["BOOT-A"], await store.ListAsync(Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task The_empty_identifier_is_the_boot_program_slot_and_takes_no_block()
    {
        var store = new ControlProgramInMemoryStore();

        await store.InquireAsync(10, Token);

        // S8F3 is how the boot program arrives; a block naming its slot would write firmware
        // through a door the stream does not have.
        Assert.Equal(ControlProgramAcknowledgement.Denied, await Block(store, ControlProgramInMemoryStore.BootProgramId, 1, Ten));
        Assert.Null(store.Find(ControlProgramInMemoryStore.BootProgramId));
        Assert.Equal(10u, store.GrantedLength);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_store_written_before_the_blocked_send_refuses_every_block()
    {
        IControlProgramStore store = new SevenMethodStore();

        Assert.Equal(ControlProgramAcknowledgement.Denied, await Block(store, "BOOT-A", 1, Ten));
    }

    // ----------------------------------------------------------------- the file store

    [Fact(Timeout = 15_000)]
    public async Task The_file_store_writes_nothing_until_the_last_block_and_then_one_record()
    {
        using var temporary = new TempDirectory();
        var store = new ControlProgramFileStore(temporary.Path);

        await store.InquireAsync(10, Token);
        await Block(store, "BOOT-A", 1, [0, 1, 2, 3]);
        await Block(store, "BOOT-A", 2, [4, 5, 6, 7]);

        // A transfer in flight: nothing on the disk, not even a partial.
        Assert.Empty(Directory.EnumerateFileSystemEntries(temporary.Path));
        Assert.False(store.Has("BOOT-A"));
        Assert.Equal("BOOT-A", store.ReceivingProgramId);
        Assert.Equal(8, store.ReceivedLength);

        Assert.Equal(ControlProgramAcknowledgement.Accepted, await Block(store, "BOOT-A", 3, [8, 9]));

        Assert.Single(Directory.EnumerateFileSystemEntries(temporary.Path));
        Assert.Null(store.ReceivingProgramId);
        Assert.Null(store.GrantedLength);

        // The running store cuts it as a restart would: the index took the length of the whole,
        // not of the block that completed it.
        store.BlockSize = 4;

        Assert.Equal<byte[]>([8, 9], (await store.LoadBlockAsync("BOOT-A", 3, Token))?.Body.ToArray());
        Assert.Null(await store.LoadBlockAsync("BOOT-A", 4, Token));

        var reopened = new ControlProgramFileStore(temporary.Path) { BlockSize = 4 };

        Assert.Equal(Ten, (await reopened.LoadAsync("BOOT-A", Token))?.ToArray());
        Assert.Null(await reopened.RevisionAsync("BOOT-A", Token));
        Assert.Equal(["BOOT-A"], await reopened.ListAsync(Token));

        // And the length the index keeps for cutting blocks is the sum of the pieces.
        var last = await reopened.LoadBlockAsync("BOOT-A", 3, Token);

        Assert.Equal<byte[]>([8, 9], last?.Body.ToArray());
        Assert.True(last?.IsLast);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_record_written_in_blocks_is_byte_for_byte_the_record_written_whole()
    {
        using var whole = new TempDirectory();
        using var pieces = new TempDirectory();

        await new ControlProgramFileStore(whole.Path).AddAsync("BOOT-A", Ten, string.Empty, Token);

        var blocked = new ControlProgramFileStore(pieces.Path);

        await blocked.InquireAsync(10, Token);
        await Block(blocked, "BOOT-A", 1, [0, 1, 2]);
        await Block(blocked, "BOOT-A", 2, []);
        await Block(blocked, "BOOT-A", 3, [3, 4, 5, 6, 7, 8]);
        await Block(blocked, "BOOT-A", 4, [9]);

        // One length in front of the tail and the pieces behind it, so a program reads back the
        // same whichever row brought it - and an empty piece adds nothing.
        var a = Assert.Single(Directory.GetFiles(whole.Path));
        var b = Assert.Single(Directory.GetFiles(pieces.Path));

        Assert.Equal(Path.GetFileName(a), Path.GetFileName(b));
        Assert.Equal(await File.ReadAllBytesAsync(a, Token), await File.ReadAllBytesAsync(b, Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_restart_ends_a_blocked_send_the_way_an_interruption_ends_and_the_host_starts_again()
    {
        using var temporary = new TempDirectory();
        var store = new ControlProgramFileStore(temporary.Path);

        await store.InquireAsync(10, Token);
        await Block(store, "BOOT-A", 1, [0, 1, 2, 3]);

        var reopened = new ControlProgramFileStore(temporary.Path);

        Assert.Null(reopened.GrantedLength);
        Assert.Null(reopened.ReceivingProgramId);
        Assert.Equal(0, reopened.ReceivedLength);
        Assert.Equal(ControlProgramAcknowledgement.Denied, await Block(reopened, "BOOT-A", 2, [4, 5, 6, 7, 8, 9]));
        Assert.Equal(0, reopened.Count);

        Assert.Equal(ControlProgramGrant.Accepted, await reopened.InquireAsync(10, Token));
        Assert.Equal(ControlProgramAcknowledgement.Accepted, await Block(reopened, "BOOT-A", 1, Ten));
        Assert.Equal(Ten, (await new ControlProgramFileStore(temporary.Path).LoadAsync("BOOT-A", Token))?.ToArray());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_last_block_the_disk_refuses_changes_nothing_and_the_same_block_completes_it_afterwards()
    {
        using var temporary = new TempDirectory();
        var store = new ControlProgramFileStore(temporary.Path);

        await store.AddAsync("BOOT-A", new byte[] { 0xFF }, "1.4.2", Token);

        // The disk refuses in its own terms: a directory where the temporary file has to go, which
        // refuses an administrator too. A replacement rewrites the program's own record, so the
        // name of that temporary file is known.
        var record = Assert.Single(Directory.GetFiles(temporary.Path, "*" + ControlProgramFileStore.RecordExtension));
        var blocker = Directory.CreateDirectory(record + ControlProgramFileStore.PartialExtension);

        await store.InquireAsync(10, Token);
        await Block(store, "BOOT-A", 1, [0, 1, 2, 3]);

        var thrown = await Record.ExceptionAsync(() => Block(store, "BOOT-A", 2, [4, 5, 6, 7, 8, 9]));

        Assert.True(thrown is IOException or UnauthorizedAccessException, $"expected the disk's refusal, got {thrown}");

        // The last block was not taken, so the run still waits for it under the same grant - and
        // the program on the disk is the one that was there, revision and all.
        Assert.Equal("BOOT-A", store.ReceivingProgramId);
        Assert.Equal(4, store.ReceivedLength);
        Assert.Equal(10u, store.GrantedLength);
        Assert.Equal<byte[]>([0xFF], (await store.LoadAsync("BOOT-A", Token))?.ToArray());
        Assert.Equal("1.4.2", await store.RevisionAsync("BOOT-A", Token));

        // And the host, told nothing, sends the same block again once the disk will take it.
        blocker.Delete();

        Assert.Equal(ControlProgramAcknowledgement.Accepted, await Block(store, "BOOT-A", 2, [4, 5, 6, 7, 8, 9]));
        Assert.Equal(Ten, (await new ControlProgramFileStore(temporary.Path).LoadAsync("BOOT-A", Token))?.ToArray());
        Assert.Null(await store.RevisionAsync("BOOT-A", Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task Both_stores_take_blocks_by_the_same_rules()
    {
        using var temporary = new TempDirectory();

        IControlProgramStore[] stores =
        [
            new ControlProgramInMemoryStore { Capacity = 2 },
            new ControlProgramFileStore(temporary.Path) { Capacity = 2 },
        ];

        var answers = new List<string>();

        foreach (var store in stores)
        {
            var trace = new List<object>
            {
                await Block(store, "BOOT-A", 1, Ten),                       // no grant
                await store.InquireAsync(10, Token),
                await Block(store, string.Empty, 1, Ten),                   // the boot slot
                await Block(store, "BOOT-A", 5, [0, 1, 2, 3]),             // sets the base
                await Block(store, "BOOT-A", 7, [4]),                       // a gap
                await Block(store, "BOOT-B", 6, [4]),                       // another program
                await Block(store, "BOOT-A", 6, [4, 5, 6, 7, 8, 9, 10]),   // past the grant
                await store.SaveAsync(Ten, Token),                          // S8F3 mid-run
                await store.AbortAsync("BOOT-B", Token),                    // another run's name
                await Block(store, "BOOT-A", 6, [4, 5, 6, 7]),
                await Block(store, "BOOT-A", 7, [8, 9]),                    // the last
                await Block(store, "BOOT-A", 8, []),                        // the grant is spent
                await store.InquireAsync(1, Token),
                await Block(store, "BOOT-B", 1, [1]),
                await store.InquireAsync(10, Token),
                await Block(store, "BOOT-A", 1, [0, 1, 2, 3]),
                await store.InquireAsync(6, Token),                         // drops that run
                await Block(store, "BOOT-A", 2, [4, 5, 6, 7, 8, 9]),       // so this one begins anew
                await store.InquireAsync(1, Token),
                await Block(store, "BOOT-C", 1, [1]),                       // beyond capacity
                await store.AbortAsync("WHATEVER", Token),                  // an unbound grant
            };

            answers.Add(string.Join(",", trace));
        }

        Assert.Equal(answers[0], answers[1]);
        Assert.Equal(
            "Denied,Accepted,Denied,Accepted,Denied,Denied,Denied,Denied,Denied,Accepted,Accepted,Denied,"
            + "Accepted,Accepted,Accepted,Accepted,Accepted,Accepted,Accepted,Denied,Accepted",
            answers[0]);
    }

    // ----------------------------------------------------------------- and on the wire

    [Fact(Timeout = 15_000)]
    public async Task A_host_sends_a_named_program_in_blocks_and_fetches_it_back_both_ways()
    {
        await using var pair = ControlProgramPair.Start(new ControlProgramInMemoryStore { BlockSize = 3 });
        await pair.OpenAsync();

        var (grant, acknowledgement) = await pair.Host.SendProgramInBlocksAsync("BOOT-A", Ten, blockSize: 4, Token);

        Assert.Equal(ControlProgramGrant.Accepted, grant);
        Assert.Equal(ControlProgramAcknowledgement.Accepted, acknowledgement);

        // One inquire and three blocks of four, four and two.
        Assert.Equal([(8, 1), (8, 7), (8, 7), (8, 7)], pair.Asked);

        // Whole, by S8F5, and in the machine's own blocks of three by S8F9 - the block size never
        // travels, so the two ends need not agree on it.
        Assert.Equal(Ten, (await pair.Host.RequestAsync("BOOT-A", Token))?.Body.ToArray());
        Assert.Equal(["BOOT-A"], await pair.Host.ListAsync(Token));
        Assert.Null(await pair.Host.RevisionAsync("BOOT-A", Token));

        var assembled = new List<byte>();

        for (var number = ControlProgramBlock.FirstNumber; ; number++)
        {
            var block = await pair.Host.RequestBlockAsync("BOOT-A", number, Token);

            assembled.AddRange(block!.Body.ToArray());

            if (block.IsLast)
            {
                break;
            }
        }

        Assert.Equal(Ten, assembled);
    }

    [Fact(Timeout = 30_000)]
    public async Task A_host_sends_a_named_program_in_blocks_to_one_process_and_the_next_one_has_it()
    {
        using var temporary = new TempDirectory();

        await using (var pair = ControlProgramPair.Start(new ControlProgramFileStore(temporary.Path)))
        {
            await pair.OpenAsync();

            var (grant, acknowledgement) = await pair.Host.SendProgramInBlocksAsync("BOOT-A", Ten, blockSize: 3, Token);

            Assert.Equal(ControlProgramGrant.Accepted, grant);
            Assert.Equal(ControlProgramAcknowledgement.Accepted, acknowledgement);
        }

        await using var restarted = ControlProgramPair.Start(new ControlProgramFileStore(temporary.Path));
        await restarted.OpenAsync();

        Assert.Equal(Ten, (await restarted.Host.RequestAsync("BOOT-A", Token))?.Body.ToArray());
        Assert.Equal(["BOOT-A"], await restarted.Host.ListAsync(Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_empty_program_goes_as_one_empty_block()
    {
        await using var pair = ControlProgramPair.Start();
        await pair.OpenAsync();

        var (grant, acknowledgement) = await pair.Host.SendProgramInBlocksAsync("EMPTY", ReadOnlyMemory<byte>.Empty, cancellationToken: Token);

        Assert.Equal(ControlProgramGrant.Accepted, grant);
        Assert.Equal(ControlProgramAcknowledgement.Accepted, acknowledgement);
        Assert.Equal([(8, 1), (8, 7)], pair.Asked);
        Assert.True(pair.Memory.Find("EMPTY")?.Body.IsEmpty);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_refused_grant_sends_no_block_and_a_refused_block_stops_the_rest()
    {
        await using var pair = ControlProgramPair.Start(new ControlProgramInMemoryStore { MaxLength = 4, Capacity = 0 });
        await pair.OpenAsync();

        var (refusedGrant, none) = await pair.Host.SendProgramInBlocksAsync("BOOT-A", Ten, blockSize: 4, Token);

        Assert.Equal(ControlProgramGrant.NoSpace, refusedGrant);
        Assert.Null(none);
        Assert.Equal([(8, 1)], pair.Asked);

        // A capacity of nought grants the inquire, which names nothing, and refuses the first
        // block, which names a new program. The host stops there: one block, not two.
        var (grant, acknowledgement) = await pair.Host.SendProgramInBlocksAsync("BOOT-A", Ten.AsMemory(0, 4), blockSize: 2, Token);

        Assert.Equal(ControlProgramGrant.Accepted, grant);
        Assert.Equal(ControlProgramAcknowledgement.Denied, acknowledgement);
        Assert.Equal([(8, 1), (8, 1), (8, 7)], pair.Asked);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_block_size_outside_one_to_the_maximum_is_refused_before_anything_is_sent()
    {
        await using var pair = ControlProgramPair.Start();
        await pair.OpenAsync();

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => pair.Host.SendProgramInBlocksAsync(null!, Ten, cancellationToken: Token).AsTask());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => pair.Host.SendProgramInBlocksAsync("BOOT-A", Ten, 0, Token).AsTask());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => pair.Host.SendProgramInBlocksAsync("BOOT-A", Ten, ControlProgramBlock.MaximumSize + 1, Token).AsTask());
        await Assert.ThrowsAsync<ArgumentNullException>(
            () => pair.Host.SendBlockAsync(null!, 1, Ten, Token).AsTask());

        // Refused before the inquire, so the machine holds no grant a refused call left behind.
        Assert.Empty(pair.Asked);
        Assert.Null(pair.Memory.GrantedLength);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_host_writes_a_block_as_S8F10_writes_one_less_its_end()
    {
        SecsItem? seen = null;

        await using var pair = ControlProgramPair.Start(answer: transaction =>
        {
            seen = SecsItem.Decode(transaction.Message.Item!.ToByteArray());

            return new SecsMessage(8, 8, replyExpected: false) { Item = SecsItem.B(0) };
        });
        await pair.OpenAsync();

        Assert.Equal(ControlProgramAcknowledgement.Accepted, await pair.Host.SendBlockAsync("BOOT-A", 3, new byte[] { 1, 2 }, Token));

        // CPID as text, BLKNUM as the U4 S8F10 and S21F11 carry it - one item, one format - and
        // CPBODY as bytes. Three items, where S8F10 has four: no BLKEND.
        using (seen)
        {
            Assert.NotNull(seen);
            Assert.True(seen.IsList);
            Assert.Equal(3, seen.Count);
            Assert.Equal(SecsFormat.ASCII, seen.Items[0].Format);
            Assert.Equal("BOOT-A", seen.Items[0].GetString());
            Assert.Equal(SecsFormat.U4, seen.Items[1].Format);
            Assert.Equal(3u, seen.Items[1].FirstValueOrDefault<uint>());
            Assert.Equal(SecsFormat.Binary, seen.Items[2].Format);
            Assert.Equal<byte[]>([1, 2], seen.Items[2].GetMemory<byte>().ToArray());
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_block_this_end_cannot_read_is_denied_out_loud_and_changes_nothing()
    {
        await using var pair = ControlProgramPair.Start();
        await pair.OpenAsync();

        await pair.Host.InquireAsync(10, Token);
        await pair.Host.SendBlockAsync("BOOT-A", 1, new byte[] { 0, 1, 2, 3 }, Token);

        SecsItem[] unreadable =
        [
            SecsItem.B(4, 5, 6, 7, 8, 9),                                                   // not a list
            SecsItem.L(SecsItem.A("BOOT-A"), SecsItem.U4(2)),                               // no body
            SecsItem.L(SecsItem.A("BOOT-A"), SecsItem.U4(2), SecsItem.B(4), SecsItem.Boolean(true)), // a fourth item
            SecsItem.L(SecsItem.A("    "), SecsItem.U4(2), SecsItem.B(4, 5, 6, 7, 8, 9)),   // a name of padding
            SecsItem.L(SecsItem.A("BOOT-A"), SecsItem.A("2"), SecsItem.B(4, 5, 6, 7, 8, 9)), // a number as text
            SecsItem.L(SecsItem.A("BOOT-A"), SecsItem.I4(-1), SecsItem.B(4, 5, 6, 7, 8, 9)), // a negative number
            SecsItem.L(SecsItem.A("BOOT-A"), SecsItem.U4(2), SecsItem.F4(1.5f)),            // no bytes in the body
        ];

        foreach (var body in unreadable)
        {
            var warnings = pair.Log.From(LogLevel.Warning).Count;

            using var reply = await pair.HostLink.SendAsync(
                new SecsMessage(8, 7, replyExpected: true) { Item = body },
                Token);

            // S8F8 carries an ACKC8, so the refusal is said in it rather than with an empty body.
            Assert.Equal(8, reply.F);
            Assert.Equal((byte)ControlProgramAcknowledgement.Denied, reply.Item!.FirstValueOrDefault<byte>());
            Assert.Equal(warnings + 1, pair.Log.From(LogLevel.Warning).Count);
            Assert.Contains(
                pair.Log.From(LogLevel.Warning),
                line => line.Contains("S8F7 arrived with a body this end could not read", StringComparison.Ordinal));
        }

        // And none of them moved the run, which still completes with the block it was waiting for.
        Assert.Equal(4, pair.Memory.ReceivedLength);
        Assert.Equal(ControlProgramAcknowledgement.Accepted, await pair.Host.SendBlockAsync("BOOT-A", 2, new byte[] { 4, 5, 6, 7, 8, 9 }, Token));
        Assert.Equal(Ten, pair.Memory.Find("BOOT-A")?.Body.ToArray());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_block_number_sent_in_another_unsigned_format_reads_as_the_same_number()
    {
        await using var pair = ControlProgramPair.Start();
        await pair.OpenAsync();

        await pair.Host.InquireAsync(10, Token);

        // Read as S8F9 reads one: a host that writes BLKNUM as a U1, a U2 or a U8 is understood.
        SecsItem[] numbers = [SecsItem.U1(1), SecsItem.U2(2), SecsItem.U8(3)];
        byte[][] blocks = [[0, 1, 2, 3], [4, 5, 6, 7], [8, 9]];

        for (var i = 0; i < numbers.Length; i++)
        {
            using var reply = await pair.HostLink.SendAsync(
                new SecsMessage(8, 7, replyExpected: true)
                {
                    Item = SecsItem.L(SecsItem.A("BOOT-A"), numbers[i], SecsItem.B(blocks[i])),
                },
                Token);

            Assert.Equal((byte)ControlProgramAcknowledgement.Accepted, reply.Item!.FirstValueOrDefault<byte>());
        }

        Assert.Equal(Ten, pair.Memory.Find("BOOT-A")?.Body.ToArray());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_block_number_past_any_U4_is_refused_and_never_wraps_to_a_small_one()
    {
        await using var pair = ControlProgramPair.Start();
        await pair.OpenAsync();

        await pair.Host.InquireAsync(10, Token);

        // 2^32 + 1 in a U8. Wrapped, it would be block one and block two would complete the
        // program. It used to be clamped, which began a run at the largest number - a block the
        // host never sent - and it is refused now, as no block at all: a clamp keeps order and
        // loses identity, and a block number is nothing but an identity.
        using (var first = await pair.HostLink.SendAsync(
            new SecsMessage(8, 7, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("BOOT-A"), SecsItem.U8(4_294_967_297UL), SecsItem.B(0, 1, 2, 3)),
            },
            Token))
        {
            Assert.Equal((byte)ControlProgramAcknowledgement.Denied, first.Item!.FirstValueOrDefault<byte>());
        }

        // The refused block took nothing and the grant stands, so the host's real first block
        // begins the run and its second completes it - with none of the refused block's bytes.
        Assert.Null(pair.Memory.Find("BOOT-A"));
        Assert.Equal(ControlProgramAcknowledgement.Accepted, await pair.Host.SendBlockAsync("BOOT-A", 1, new byte[] { 10, 11, 12, 13 }, Token));
        Assert.Equal(ControlProgramAcknowledgement.Accepted, await pair.Host.SendBlockAsync("BOOT-A", 2, new byte[] { 4, 5, 6, 7, 8, 9 }, Token));
        Assert.Equal(new byte[] { 10, 11, 12, 13, 4, 5, 6, 7, 8, 9 }, pair.Memory.Find("BOOT-A")!.Body.ToArray());
    }

    [Fact(Timeout = 15_000)]
    public async Task The_host_numbers_its_blocks_from_one_and_declares_the_whole_length()
    {
        var numbers = new List<uint>();
        var lengths = new List<uint>();

        await using var pair = ControlProgramPair.Start(answer: transaction =>
        {
            if (transaction.F == 1)
            {
                lengths.Add(transaction.Message.Item!.FirstValueOrDefault<uint>());

                return new SecsMessage(8, 2, replyExpected: false) { Item = SecsItem.B(0) };
            }

            numbers.Add(transaction.Message.Item!.Items[1].FirstValueOrDefault<uint>());

            return new SecsMessage(8, 8, replyExpected: false) { Item = SecsItem.B(0) };
        });
        await pair.OpenAsync();

        await pair.Host.SendProgramInBlocksAsync("BOOT-A", Ten, blockSize: 4, Token);

        // From one, the base this library reads blocks back from, so a program a host sent and
        // then asks for block by block comes back under the numbers it went out under.
        Assert.Equal([10u], lengths);
        Assert.Equal([1u, 2u, 3u], numbers);
        Assert.Equal(1u, ControlProgramBlock.FirstNumber);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_abort_over_the_wire_names_the_run_it_releases()
    {
        await using var pair = ControlProgramPair.Start();
        await pair.OpenAsync();

        await pair.Host.InquireAsync(10, Token);
        await pair.Host.SendBlockAsync("BOOT-A", 1, new byte[] { 0, 1, 2, 3 }, Token);

        Assert.Equal(ControlProgramAcknowledgement.Denied, await pair.Host.AbortAsync("BOOT-B", Token));
        Assert.Equal(ControlProgramAcknowledgement.Accepted, await pair.Host.AbortAsync("BOOT-A", Token));

        // Released: the grant went with it, so the next block is a transfer nobody made room for.
        Assert.Equal(ControlProgramAcknowledgement.Denied, await pair.Host.SendBlockAsync("BOOT-A", 2, new byte[] { 4, 5, 6, 7, 8, 9 }, Token));
        Assert.Null(pair.Memory.Find("BOOT-A"));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_block_sent_without_the_reply_bit_is_still_taken()
    {
        await using var pair = ControlProgramPair.Start();
        await pair.OpenAsync();

        await pair.Host.InquireAsync(10, Token);

        await pair.HostLink.PostAsync(
            new SecsMessage(8, 7, replyExpected: false)
            {
                Item = SecsItem.L(SecsItem.A("BOOT-A"), SecsItem.U4(1), SecsItem.B(Ten)),
            },
            Token);

        // A message that asked for no acknowledgement is not a message that asked to be ignored.
        await ControlProgramPair.WaitUntilAsync(() => pair.Memory.Find("BOOT-A") is not null, "the program to be stored");

        Assert.Equal(Ten, pair.Memory.Find("BOOT-A")?.Body.ToArray());
    }

    /// <summary>A store with the seven methods a store had before S8F7 was served, and nothing else.</summary>
    private sealed class SevenMethodStore : IControlProgramStore
    {
        public ValueTask<ControlProgramGrant> InquireAsync(uint length, CancellationToken cancellationToken)
            => ValueTask.FromResult(ControlProgramGrant.Accepted);

        public ValueTask<ControlProgramAcknowledgement> SaveAsync(ReadOnlyMemory<byte> body, CancellationToken cancellationToken)
            => ValueTask.FromResult(ControlProgramAcknowledgement.Accepted);

        public ValueTask<ReadOnlyMemory<byte>?> LoadAsync(string controlProgramId, CancellationToken cancellationToken)
            => ValueTask.FromResult<ReadOnlyMemory<byte>?>(null);

        public ValueTask<ControlProgramBlock?> LoadBlockAsync(string controlProgramId, uint blockNumber, CancellationToken cancellationToken)
            => ValueTask.FromResult<ControlProgramBlock?>(null);

        public ValueTask<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<string>>([]);

        public ValueTask<ControlProgramAcknowledgement> AbortAsync(string controlProgramId, CancellationToken cancellationToken)
            => ValueTask.FromResult(ControlProgramAcknowledgement.Accepted);

        public ValueTask<string?> RevisionAsync(string controlProgramId, CancellationToken cancellationToken)
            => ValueTask.FromResult<string?>(null);
    }

    private sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
            => Path = Directory.CreateDirectory(System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "barbatos-programs-" + Guid.NewGuid().ToString("N"))).FullName;

        public string Path { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A test that cannot clean up after itself should not fail for it.
            }
        }
    }
}
