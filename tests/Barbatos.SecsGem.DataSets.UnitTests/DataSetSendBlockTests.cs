// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.DataSets.UnitTests;

/// <summary>
/// S13F9, the blocked send: a block is an item of the whole's format carrying a run of its values,
/// and the end is the open's <c>LENGTH</c> counted in values.
/// </summary>
public sealed class DataSetSendBlockTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static async ValueTask<DataSetGrant> OpenAsync(IDataSetStore store, uint dataSetId, uint length)
        => (await store.OpenAsync(
            new DataSetOpenRequest { DataSetId = dataSetId, Mode = DataSetOpenMode.Send, Length = length },
            Token)).Grant;

    private static async ValueTask<DataSetAcknowledgement> BlockAsync(
        IDataSetStore store,
        uint dataSetId,
        uint dataId,
        uint number,
        SecsItem item)
    {
        using (item)
        {
            return await store.SaveBlockAsync(
                new DataSetBlock
                {
                    DataSetId = dataSetId,
                    DataId = dataId,
                    Number = number,
                    Data = DataSetPayload.From(item),
                },
                Token);
        }
    }

    private static async ValueTask<byte[]?> ReadAsync(IDataSetStore store, uint dataSetId)
    {
        await store.OpenAsync(new DataSetOpenRequest { DataSetId = dataSetId, Mode = DataSetOpenMode.Request }, Token);

        return (await store.LoadAsync(new DataSetRequest { DataSetId = dataSetId, DataId = 1 }, Token))?.Encoded.ToArray();
    }

    // ------------------------------------------------------------------- the assembly

    [Fact(Timeout = 15_000)]
    public async Task Blocks_of_an_array_join_into_the_array()
    {
        var store = new DataSetInMemoryStore();

        Assert.Equal(DataSetGrant.Ok, await OpenAsync(store, 41, 5));
        Assert.Equal(DataSetAcknowledgement.Accepted, await BlockAsync(store, 41, 9, 1, SecsItem.U4(1, 2)));
        Assert.Equal(DataSetAcknowledgement.Accepted, await BlockAsync(store, 41, 9, 2, SecsItem.U4(3)));
        Assert.Equal(DataSetAcknowledgement.Accepted, await BlockAsync(store, 41, 9, 3, SecsItem.U4(4, 5)));

        using var whole = SecsItem.U4(1, 2, 3, 4, 5);

        var held = store.Get(41);
        Assert.NotNull(held);
        Assert.Equal(whole.ToByteArray(), held.Encoded.ToArray());

        // Joined from the headers, so the format and the count come with it - which a data set
        // sent whole reports too, and FromEncoded on its own would not.
        Assert.Equal(SecsFormat.U4, held.Format);
        Assert.Equal(5, held.Count);
        Assert.Null(store.ReceivedCount(41));
    }

    [Fact(Timeout = 15_000)]
    public async Task Blocks_of_a_list_join_into_one_list_of_their_elements()
    {
        var store = new DataSetInMemoryStore();

        // Elements of three formats and a nesting, because a list's header counts elements and not
        // bytes: the join is right only if every element's encoding is carried whole.
        Assert.Equal(DataSetGrant.Ok, await OpenAsync(store, 41, 3));
        Assert.Equal(
            DataSetAcknowledgement.Accepted,
            await BlockAsync(store, 41, 9, 1, SecsItem.L(SecsItem.A("recipe-7"), SecsItem.L(SecsItem.B(0xDE, 0xAD), SecsItem.F4(1.5f)))));
        Assert.Equal(DataSetAcknowledgement.Accepted, await BlockAsync(store, 41, 9, 2, SecsItem.L(SecsItem.U8(77ul))));

        using var whole = SecsItem.L(
            SecsItem.A("recipe-7"),
            SecsItem.L(SecsItem.B(0xDE, 0xAD), SecsItem.F4(1.5f)),
            SecsItem.U8(77ul));

        Assert.Equal(whole.ToByteArray(), store.Get(41)!.Encoded.ToArray());
    }

    [Fact(Timeout = 15_000)]
    public async Task One_block_is_the_data_set_a_whole_send_stores()
    {
        // The property the reading was chosen for. Blocks as elements of a list would store L[1]
        // here; bytes of an encoding would store a B. Only a run of the whole's values stores what
        // S13F3 stores.
        using var item = SecsItem.L(SecsItem.A("LOT-1"), SecsItem.U4(7u));

        var whole = new DataSetInMemoryStore();
        await OpenAsync(whole, 41, 2);
        await whole.SaveAsync(new DataSetContent { DataSetId = 41, DataId = 1, Data = DataSetPayload.From(item) }, Token);

        var blocked = new DataSetInMemoryStore();
        await OpenAsync(blocked, 41, 2);

        Assert.Equal(
            DataSetAcknowledgement.Accepted,
            await BlockAsync(blocked, 41, 1, 1, SecsItem.Decode(item.ToByteArray())));

        Assert.Equal(whole.Get(41)!.Encoded.ToArray(), blocked.Get(41)!.Encoded.ToArray());
    }

    [Fact(Timeout = 15_000)]
    public async Task Text_joins_character_by_character()
    {
        var store = new DataSetInMemoryStore();

        await OpenAsync(store, 41, 11);
        await BlockAsync(store, 41, 9, 1, SecsItem.A("hello "));
        await BlockAsync(store, 41, 9, 2, SecsItem.A("world"));

        using var decoded = store.Get(41)!.Decode();
        Assert.Equal("hello world", decoded!.GetString());
    }

    [Fact(Timeout = 15_000)]
    public async Task An_empty_data_set_is_one_empty_block_against_a_length_of_nought()
    {
        var store = new DataSetInMemoryStore();

        await OpenAsync(store, 41, 0);

        // Anything with a value in it carries the count past nought; an empty item does not, and
        // reaches it - so it is the last block and the first.
        Assert.Equal(DataSetAcknowledgement.InvalidData, await BlockAsync(store, 41, 9, 1, SecsItem.U4(1)));
        Assert.Equal(DataSetAcknowledgement.Accepted, await BlockAsync(store, 41, 9, 1, SecsItem.L()));

        Assert.Equal(SecsItem.L().ToByteArray(), store.Get(41)!.Encoded.ToArray());
        Assert.True(store.Get(41)!.IsEmpty);
    }

    // ---------------------------------------------------------------------- the rules

    [Fact(Timeout = 15_000)]
    public async Task A_block_for_a_data_set_not_open_for_send_is_an_invalid_data_set()
    {
        var store = new DataSetInMemoryStore();
        store.Add(41, DataSetPayload.From(SecsItem.A("there")), 5);

        Assert.Equal(DataSetAcknowledgement.InvalidDataSet, await BlockAsync(store, 41, 9, 1, SecsItem.A("x")));

        await store.OpenAsync(new DataSetOpenRequest { DataSetId = 41, Mode = DataSetOpenMode.Request }, Token);

        Assert.Equal(DataSetAcknowledgement.InvalidDataSet, await BlockAsync(store, 41, 9, 1, SecsItem.A("x")));
        Assert.Equal(DataSetAcknowledgement.InvalidDataSet, await BlockAsync(store, 42, 9, 1, SecsItem.A("x")));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_refused_block_changes_nothing()
    {
        var store = new DataSetInMemoryStore();

        await OpenAsync(store, 41, 6);
        Assert.Equal(DataSetAcknowledgement.Accepted, await BlockAsync(store, 41, 9, 1, SecsItem.U4(1, 2)));
        Assert.Equal(2, store.ReceivedCount(41));

        // A gap, a repeat, another format, another correlation number, and a count past the open's.
        Assert.Equal(DataSetAcknowledgement.InvalidData, await BlockAsync(store, 41, 9, 3, SecsItem.U4(3)));
        Assert.Equal(DataSetAcknowledgement.InvalidData, await BlockAsync(store, 41, 9, 1, SecsItem.U4(3)));
        Assert.Equal(DataSetAcknowledgement.InvalidData, await BlockAsync(store, 41, 9, 2, SecsItem.U2(3)));
        Assert.Equal(DataSetAcknowledgement.InvalidData, await BlockAsync(store, 41, 8, 2, SecsItem.U4(3)));
        Assert.Equal(DataSetAcknowledgement.InvalidData, await BlockAsync(store, 41, 9, 2, SecsItem.U4(3, 4, 5, 6, 7)));

        Assert.Equal(2, store.ReceivedCount(41));
        Assert.Null(store.Get(41));

        // And the run still waits for exactly the block it waited for before.
        Assert.Equal(DataSetAcknowledgement.Accepted, await BlockAsync(store, 41, 9, 2, SecsItem.U4(3, 4, 5, 6)));

        using var whole = SecsItem.U4(1, 2, 3, 4, 5, 6);
        Assert.Equal(whole.ToByteArray(), store.Get(41)!.Encoded.ToArray());
    }

    [Fact(Timeout = 15_000)]
    public async Task The_first_block_sets_the_base()
    {
        var store = new DataSetInMemoryStore();

        await OpenAsync(store, 41, 2);

        // The receiver appends and finds nothing by number, so it has no base of its own to insist
        // on - where S8F9's machine does, because there the host names a block it must find.
        Assert.Equal(DataSetAcknowledgement.Accepted, await BlockAsync(store, 41, 9, 7, SecsItem.B(1)));
        Assert.Equal(DataSetAcknowledgement.InvalidData, await BlockAsync(store, 41, 9, 9, SecsItem.B(2)));
        Assert.Equal(DataSetAcknowledgement.Accepted, await BlockAsync(store, 41, 9, 8, SecsItem.B(2)));

        using var whole = SecsItem.B(1, 2);
        Assert.Equal(whole.ToByteArray(), store.Get(41)!.Encoded.ToArray());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_run_is_invisible_until_its_last_block()
    {
        var store = new DataSetInMemoryStore();
        store.Add(41, DataSetPayload.From(SecsItem.A("before")), 6);

        await OpenAsync(store, 41, 4);
        await BlockAsync(store, 41, 9, 1, SecsItem.A("af"));

        // A run is a transaction in flight: the directory, the status and the contents all report
        // what was there before it began, exactly as they would between S13F1 and S13F3.
        Assert.Equal("before", store.Get(41)!.Decode()!.GetString());
        Assert.Contains(41u, await store.ListAsync(Token));

        await BlockAsync(store, 41, 9, 2, SecsItem.A("te"));

        Assert.Equal("afte", store.Get(41)!.Decode()!.GetString());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_new_data_set_sent_in_blocks_is_not_there_until_it_is_complete()
    {
        var store = new DataSetInMemoryStore();

        await OpenAsync(store, 41, 2);
        await BlockAsync(store, 41, 9, 1, SecsItem.U1(1));

        Assert.Empty(await store.ListAsync(Token));
        Assert.Equal(DataSetAcknowledgement.InvalidDataSet, (await store.StatusAsync(41, Token)).Acknowledgement);

        await BlockAsync(store, 41, 9, 2, SecsItem.U1(2));

        Assert.Equal([41u], await store.ListAsync(Token));
        Assert.Equal(2u, (await store.StatusAsync(41, Token)).Length);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_close_or_a_whole_send_in_the_middle_of_a_run_is_refused_and_changes_nothing()
    {
        var store = new DataSetInMemoryStore();

        await OpenAsync(store, 41, 3);
        await BlockAsync(store, 41, 9, 1, SecsItem.U4(1));

        Assert.Equal(DataSetAcknowledgement.InvalidData, await store.CloseAsync(41, Token));
        Assert.True(store.IsOpen(41, out var mode));
        Assert.Equal(DataSetOpenMode.Send, mode);

        using var whole = SecsItem.U4(7, 8, 9);
        Assert.Equal(
            DataSetAcknowledgement.InvalidData,
            await store.SaveAsync(new DataSetContent { DataSetId = 41, DataId = 2, Data = DataSetPayload.From(whole) }, Token));

        Assert.Equal(1, store.ReceivedCount(41));
        Assert.Equal(DataSetAcknowledgement.Accepted, await BlockAsync(store, 41, 9, 2, SecsItem.U4(2, 3)));
        Assert.Equal(DataSetAcknowledgement.Accepted, await store.CloseAsync(41, Token));
        Assert.False(store.IsOpen(41, out _));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_new_open_abandons_a_run_and_a_refused_one_does_not()
    {
        var store = new DataSetInMemoryStore();

        await OpenAsync(store, 41, 4);
        await BlockAsync(store, 41, 9, 1, SecsItem.U4(1, 2));

        // An open for read of a data set with no contents is refused, and a refusal changes nothing.
        var refused = await store.OpenAsync(new DataSetOpenRequest { DataSetId = 41, Mode = DataSetOpenMode.Request }, Token);
        Assert.Equal(DataSetGrant.NoSpace, refused.Grant);
        Assert.Equal(2, store.ReceivedCount(41));

        // Stream 13 has no abort, so a granted open is how a host abandons a run: it begins a new
        // transfer, whose first block sets a new base, a new format and a new correlation number.
        Assert.Equal(DataSetGrant.Ok, await OpenAsync(store, 41, 2));
        Assert.Null(store.ReceivedCount(41));

        Assert.Equal(DataSetAcknowledgement.Accepted, await BlockAsync(store, 41, 3, 5, SecsItem.A("ok")));
        Assert.Equal("ok", store.Get(41)!.Decode()!.GetString());
    }

    [Fact(Timeout = 15_000)]
    public async Task After_the_last_block_the_open_may_take_another_run()
    {
        var store = new DataSetInMemoryStore();

        await OpenAsync(store, 41, 1);
        Assert.Equal(DataSetAcknowledgement.Accepted, await BlockAsync(store, 41, 9, 1, SecsItem.U4(1)));

        // As a second S13F3 under one open replaces the first, a second run does: the open is for
        // sending, and every completed send replaces what was there.
        Assert.Equal(DataSetAcknowledgement.Accepted, await BlockAsync(store, 41, 10, 1, SecsItem.U4(2)));
        Assert.Equal(2u, store.Get(41)!.Decode()!.FirstValueOrDefault<uint>());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_block_that_is_not_one_item_is_invalid_data()
    {
        var store = new DataSetInMemoryStore();

        await OpenAsync(store, 41, 4);

        // Only a store can be handed such a thing - everything off the wire is one item - but a
        // store is public, so the rule is its and not the equipment's.
        byte[][] malformed =
        [
            [],
            [0xB1],                         // a header promising one length byte and having none
            [0xB0],                         // a header with no length bytes, which SECS-II forbids
            [0xB1, 0x04, 0, 0, 0],          // four bytes promised, three there
            [0xB1, 0x03, 0, 0, 1],          // three bytes of a U4, which is no whole number of them
            [0xB1, 0x04, 0, 0, 0, 1, 0x41], // a U4, then a stray byte
            [0xFD, 0x01, 0],                // a format code no format has
        ];

        foreach (var bytes in malformed)
        {
            var acknowledgement = await store.SaveBlockAsync(
                new DataSetBlock { DataSetId = 41, DataId = 9, Number = 1, Data = DataSetPayload.FromEncoded(bytes) },
                Token);

            Assert.Equal(DataSetAcknowledgement.InvalidData, acknowledgement);
        }

        Assert.Null(store.ReceivedCount(41));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_store_that_predates_the_blocked_send_says_the_data_set_is_not_available()
    {
        IDataSetStore store = new WholeOnlyStore();

        Assert.Equal(DataSetAcknowledgement.NotAvailable, await BlockAsync(store, 41, 9, 1, SecsItem.U4(1)));
    }

    [Fact(Timeout = 15_000)]
    public async Task Both_stores_take_blocks_by_the_same_rules()
    {
        using var temporary = new TempDirectory();

        IDataSetStore[] stores =
        [
            new DataSetInMemoryStore(),
            new DataSetFileStore(temporary.Path),
        ];

        var answers = new List<string>();

        foreach (var store in stores)
        {
            var trace = new List<object>
            {
                await BlockAsync(store, 41, 9, 1, SecsItem.U4(1)),                 // nothing open
                await OpenAsync(store, 41, 5),
                await BlockAsync(store, 41, 9, 4, SecsItem.U4(1, 2)),              // sets the base
                await BlockAsync(store, 41, 9, 6, SecsItem.U4(3)),                 // a gap
                await BlockAsync(store, 41, 9, 5, SecsItem.I4(3)),                 // another format
                await BlockAsync(store, 41, 2, 5, SecsItem.U4(3)),                 // another run
                await BlockAsync(store, 41, 9, 5, SecsItem.U4(3, 4, 5, 6)),        // past the length
                await store.CloseAsync(41, Token),                                  // mid-run
                await store.SaveAsync(Content(41, SecsItem.U4(9)), Token),          // S13F3 mid-run
                await store.StatusAsync(41, Token),                                 // not there yet
                await BlockAsync(store, 41, 9, 5, SecsItem.U4(3, 4)),
                await BlockAsync(store, 41, 9, 6, SecsItem.U4(5)),                 // the last
                await store.StatusAsync(41, Token),
                await BlockAsync(store, 41, 9, 7, SecsItem.U4(6)),                 // the open takes another run
                await BlockAsync(store, 41, 9, 1, SecsItem.U4(1, 2, 3)),           // not that run's next
                await OpenAsync(store, 41, 1),                                      // drops that run
                await BlockAsync(store, 41, 3, 2, SecsItem.A("z")),                // so this one begins anew
                await store.CloseAsync(41, Token),
                await store.CloseAsync(41, Token),                                  // nothing open
            };

            trace.Add(await ReadAsync(store, 41) is { } bytes ? Convert.ToHexString(bytes) : "none");
            answers.Add(string.Join(",", trace));
        }

        Assert.Equal(answers[0], answers[1]);
        Assert.Equal(
            "InvalidDataSet,Ok,Accepted,InvalidData,InvalidData,InvalidData,InvalidData,InvalidData,InvalidData,"
            + "data set 41: InvalidDataSet, 0 long,Accepted,Accepted,data set 41: Accepted, 5 long,Accepted,"
            + "InvalidData,Ok,Accepted,Accepted,InvalidDataSet,41017A",
            answers[0]);

        static DataSetContent Content(uint id, SecsItem item)
        {
            using (item)
            {
                return new DataSetContent { DataSetId = id, DataId = 1, Data = DataSetPayload.From(item) };
            }
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task Both_stores_refuse_to_open_for_read_a_length_with_nothing_behind_it()
    {
        using var temporary = new TempDirectory();

        IDataSetStore[] stores =
        [
            new DataSetInMemoryStore(),
            new DataSetFileStore(temporary.Path),
        ];

        foreach (var store in stores)
        {
            // Declared and never sent: S13F16 says no data set, and so must the open. The
            // in-memory store granted this until the chapter that wrote the block rules for both
            // stores compared them.
            Assert.Equal(DataSetGrant.Ok, await OpenAsync(store, 41, 3));

            var read = await store.OpenAsync(new DataSetOpenRequest { DataSetId = 41, Mode = DataSetOpenMode.Request }, Token);

            Assert.Equal(DataSetGrant.NoSpace, read.Grant);
            Assert.Equal(0u, read.Length);

            // And mid-run: the refusal changes nothing, so the run it did not drop still completes.
            Assert.Equal(DataSetAcknowledgement.Accepted, await BlockAsync(store, 41, 9, 1, SecsItem.U4(1, 2)));
            Assert.Equal(
                DataSetGrant.NoSpace,
                (await store.OpenAsync(new DataSetOpenRequest { DataSetId = 41, Mode = DataSetOpenMode.Request }, Token)).Grant);
            Assert.Equal(DataSetAcknowledgement.Accepted, await BlockAsync(store, 41, 9, 2, SecsItem.U4(3)));

            using var whole = SecsItem.U4(1, 2, 3);
            Assert.Equal(whole.ToByteArray(), await ReadAsync(store, 41));
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_run_cannot_grow_past_what_one_item_can_encode()
    {
        using var temporary = new TempDirectory();

        IDataSetStore[] stores =
        [
            new DataSetInMemoryStore(),
            new DataSetFileStore(temporary.Path),
        ];

        // A B of 0xFFFFFF bytes is the largest item SECS-II can encode: three length bytes. A run
        // that would join into a larger one has no header to be written under, so the block that
        // would take it there is refused - whatever the open declared, since a LENGTH past it
        // describes a data set no message could carry whole.
        var largest = new byte[4 + 0xFF_FFFF];
        largest[0] = 0x23;
        largest[1] = largest[2] = largest[3] = 0xFF;

        foreach (var store in stores)
        {
            Assert.Equal(DataSetGrant.Ok, await OpenAsync(store, 41, 0x100_0000));
            Assert.Equal(
                DataSetAcknowledgement.Accepted,
                await store.SaveBlockAsync(
                    new DataSetBlock { DataSetId = 41, DataId = 9, Number = 1, Data = DataSetPayload.FromEncoded(largest) },
                    Token));

            Assert.Equal(DataSetAcknowledgement.InvalidData, await BlockAsync(store, 41, 9, 2, SecsItem.B(0x01)));

            // Refused, so nothing changed: the run still holds every byte of the first block.
            var received = store switch
            {
                DataSetInMemoryStore memory => memory.ReceivedCount(41),
                DataSetFileStore file => await file.ReceivedCountAsync(41, Token),
                _ => null,
            };

            Assert.Equal((long?)0xFF_FFFF, received);
        }
    }

    // ---------------------------------------------------------------- the file store

    [Fact(Timeout = 15_000)]
    public async Task The_file_store_writes_nothing_until_the_last_block_and_one_record_then()
    {
        using var temporary = new TempDirectory();

        var store = new DataSetFileStore(temporary.Path);
        await OpenAsync(store, 41, 3);
        await BlockAsync(store, 41, 9, 1, SecsItem.F8(1.5, 2.5));

        Assert.Empty(Directory.EnumerateFiles(temporary.Path));
        Assert.Equal(2, await store.ReceivedCountAsync(41, Token));

        // A restart mid-run ends it the way an interruption ends: nothing on the disk, and nothing
        // in flight on the next open of the store.
        var restarted = new DataSetFileStore(temporary.Path);
        Assert.Null(await restarted.ReceivedCountAsync(41, Token));
        Assert.False(restarted.Has(41));

        await BlockAsync(store, 41, 9, 2, SecsItem.F8(3.5));

        Assert.Single(Directory.EnumerateFiles(temporary.Path, "*" + DataSetFileStore.RecordExtension));
        Assert.Null(await store.ReceivedCountAsync(41, Token));

        var reopened = new DataSetFileStore(temporary.Path);
        using var whole = SecsItem.F8(1.5, 2.5, 3.5);

        Assert.Equal(whole.ToByteArray(), await ReadAsync(reopened, 41));
        Assert.Equal(3u, (await reopened.StatusAsync(41, Token)).Length);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_file_store_joins_blocks_large_enough_to_need_a_three_byte_header()
    {
        using var temporary = new TempDirectory();

        // Three blocks of 40,000 bytes each: every block's header has two length bytes and the
        // whole's needs three, so a join that copied the first block's header would write a record
        // its own reader refuses.
        var bytes = new byte[120_000];
        Random.Shared.NextBytes(bytes);

        var store = new DataSetFileStore(temporary.Path);
        await OpenAsync(store, 41, (uint)bytes.Length);

        for (var block = 0; block < 3; block++)
        {
            Assert.Equal(
                DataSetAcknowledgement.Accepted,
                await BlockAsync(store, 41, 9, (uint)block + 1, SecsItem.B(bytes.AsSpan(block * 40_000, 40_000).ToArray())));
        }

        using var whole = SecsItem.B(bytes);
        Assert.Equal(whole.ToByteArray(), await ReadAsync(new DataSetFileStore(temporary.Path), 41));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_failed_write_takes_nothing_and_the_last_block_can_be_sent_again()
    {
        using var temporary = new TempDirectory();

        var store = new DataSetFileStore(temporary.Path);
        await OpenAsync(store, 41, 2);
        await BlockAsync(store, 41, 9, 1, SecsItem.U1(1));

        // A directory where the record's temporary file must go makes the disk refuse the write in
        // terms every platform honours, an administrator's included.
        var partial = Path.Combine(temporary.Path, 0L.ToString("D19") + DataSetFileStore.RecordExtension + DataSetFileStore.PartialExtension);
        Directory.CreateDirectory(partial);

        var thrown = await Record.ExceptionAsync(async () => await BlockAsync(store, 41, 9, 2, SecsItem.U1(2)));

        Assert.True(thrown is IOException or UnauthorizedAccessException, $"expected the disk's refusal, got {thrown}");

        Assert.Equal(1, await store.ReceivedCountAsync(41, Token));
        Assert.False(store.Has(41));

        Directory.Delete(partial);

        Assert.Equal(DataSetAcknowledgement.Accepted, await BlockAsync(store, 41, 9, 2, SecsItem.U1(2)));
        Assert.True(store.Has(41));
    }

    // ------------------------------------------------------------------- on the wire

    [Fact(Timeout = 15_000)]
    public async Task A_host_sends_a_data_set_in_blocks_and_gets_it_back()
    {
        await using var pair = DataSetPair.Start();
        await pair.OpenAsync();

        using var original = SecsItem.U2([.. Enumerable.Range(0, 1000).Select(value => (ushort)value)]);

        var (grant, acknowledgement) = await pair.Host.SendInBlocksAsync(41, DataSetPayload.From(original), 300, Token);

        Assert.Equal(DataSetGrant.Ok, grant);
        Assert.Equal(DataSetAcknowledgement.Accepted, acknowledgement);

        // 300 bytes is 150 two-byte values, so a thousand of them is seven blocks - the last short.
        Assert.Equal(7, pair.Asked.Count(asked => asked == (13, 9)));
        Assert.Equal(DataSetAcknowledgement.Accepted, await pair.Host.CloseAsync(41, Token));

        await pair.Host.OpenAsync(41, DataSetOpenMode.Request, cancellationToken: Token);
        var fetched = await pair.Host.GetAsync(41, Token);

        Assert.Equal(original.ToByteArray(), fetched!.Encoded.ToArray());

        // The length the open declared is the value count, which is what the status reports back.
        Assert.Equal(1000u, (await pair.Host.StatusAsync(41, Token)).Length);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_never_splits_an_element_of_a_list()
    {
        await using var pair = DataSetPair.Start();
        await pair.OpenAsync();

        // Each element encodes to more than the block size, so each goes alone - three blocks -
        // where a cut that split values would have sent more, and one that ignored them fewer.
        using var original = SecsItem.L(
            SecsItem.A(new string('a', 40)),
            SecsItem.A(new string('b', 40)),
            SecsItem.L(SecsItem.U4(1), SecsItem.A(new string('c', 40))));

        var (_, acknowledgement) = await pair.Host.SendInBlocksAsync(41, DataSetPayload.From(original), 16, Token);

        Assert.Equal(DataSetAcknowledgement.Accepted, acknowledgement);
        Assert.Equal(3, pair.Asked.Count(asked => asked == (13, 9)));
        Assert.Equal(original.ToByteArray(), pair.Memory.Get(41)!.Encoded.ToArray());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_never_splits_a_value_of_an_array()
    {
        await using var pair = DataSetPair.Start();
        await pair.OpenAsync();

        // Six bytes is a value and a half of a U4, so the block size is rounded down to one value
        // and five values go as five blocks - where a cut by bytes would have sent a block of six
        // bytes, which is no U4 at all.
        using var original = SecsItem.U4(1, 2, 3, 4, 5);

        var (_, acknowledgement) = await pair.Host.SendInBlocksAsync(41, DataSetPayload.From(original), 6, Token);

        Assert.Equal(DataSetAcknowledgement.Accepted, acknowledgement);
        Assert.Equal(5, pair.Asked.Count(asked => asked == (13, 9)));
        Assert.Equal(original.ToByteArray(), pair.Memory.Get(41)!.Encoded.ToArray());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_whose_open_is_refused_sends_no_block()
    {
        var store = new DataSetInMemoryStore { Capacity = 0 };

        await using var pair = DataSetPair.Start(store);
        await pair.OpenAsync();

        using var original = SecsItem.U4(1, 2, 3);
        var (grant, acknowledgement) = await pair.Host.SendInBlocksAsync(41, DataSetPayload.From(original), 4, Token);

        Assert.Equal(DataSetGrant.NoSpace, grant);
        Assert.Null(acknowledgement);
        Assert.DoesNotContain(((byte)13, (byte)9), pair.Asked);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_stops_at_the_first_refused_block_and_says_which()
    {
        var store = new RefusingFromTheSecondBlock();

        await using var pair = DataSetPair.Start(store);
        await pair.OpenAsync();

        using var original = SecsItem.U4(1, 2, 3);
        var (grant, acknowledgement) = await pair.Host.SendInBlocksAsync(41, DataSetPayload.From(original), 4, Token);

        Assert.Equal(DataSetGrant.Ok, grant);
        Assert.Equal(DataSetAcknowledgement.InvalidData, acknowledgement);
        Assert.Equal([1u, 2u], store.Numbers);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_refuses_a_payload_it_cannot_cut_before_the_wire()
    {
        await using var pair = DataSetPair.Start();
        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(
            async () => await pair.Host.SendInBlocksAsync(41, DataSetPayload.FromEncoded(new byte[] { 0xB1, 0x08, 0 }), 4, Token));

        await Assert.ThrowsAsync<SecsException>(
            async () => await pair.Host.SendInBlocksAsync(41, DataSetPayload.FromEncoded(new byte[] { 0xB0 }), 4, Token));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            async () => await pair.Host.SendInBlocksAsync(41, DataSetPayload.From(SecsItem.U4(1)), 0, Token));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            async () => await pair.Host.SendInBlocksAsync(41, DataSetPayload.From(SecsItem.U4(1)), DataSetBlock.MaximumSize + 1, Token));

        await Assert.ThrowsAsync<ArgumentNullException>(
            async () => await pair.Host.SendInBlocksAsync(41, null!, 4, Token));

        await Assert.ThrowsAsync<ArgumentNullException>(
            async () => await pair.Host.SendBlockAsync(41, 1, 1, null!, Token));

        Assert.Empty(pair.Asked);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_empty_data_set_crosses_as_one_empty_block()
    {
        await using var pair = DataSetPair.Start();
        await pair.OpenAsync();

        using var original = SecsItem.A(string.Empty);
        var (_, acknowledgement) = await pair.Host.SendInBlocksAsync(41, DataSetPayload.From(original), 4, Token);

        Assert.Equal(DataSetAcknowledgement.Accepted, acknowledgement);
        Assert.Equal(1, pair.Asked.Count(asked => asked == (13, 9)));
        Assert.Equal(original.ToByteArray(), pair.Memory.Get(41)!.Encoded.ToArray());
    }

    [Fact(Timeout = 15_000)]
    public async Task An_unreadable_block_is_refused_as_invalid_data_and_said_so()
    {
        await using var pair = DataSetPair.Start();
        await pair.OpenAsync();
        await pair.Host.OpenAsync(41, DataSetOpenMode.Send, 1, Token);

        // Three items: a block with no number, or a number with no block - DSDATA has no format to
        // tell which, so the equipment does not guess. And five: S13F9 carries nothing after its
        // block, and taking the first four of five would be guessing which four - here the fourth
        // is a U4 that would complete the data set the open declared.
        SecsItem[] bodies =
        [
            SecsItem.L(SecsItem.U4(41), SecsItem.U4(1), SecsItem.U4(7)),
            SecsItem.L(SecsItem.U4(41), SecsItem.U4(1), SecsItem.U4(1), SecsItem.U4(7), SecsItem.U4(8)),
        ];

        foreach (var body in bodies)
        {
            using var primary = new SecsMessage(13, 9, replyExpected: true) { Item = body };

            using var reply = await pair.HostLink.SendAsync(primary, Token);

            Assert.Equal(10, reply.F);
            Assert.Equal((byte)DataSetAcknowledgement.InvalidData, reply.Item!.FirstValueOrDefault<byte>());
            Assert.Null(pair.Memory.ReceivedCount(41));
        }

        await DataSetPair.WaitUntilAsync(() => pair.Log.From(LogLevel.Warning).Count >= 2, "both warnings");
        Assert.Contains(pair.Log.From(LogLevel.Warning), line => line.Contains("S13F9 arrived with a body this end could not read", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_block_crosses_as_four_items_with_its_values_untouched()
    {
        SecsItem? seen = null;

        await using var pair = DataSetPair.Start(answer: transaction =>
        {
            seen = SecsItem.Decode(transaction.Message.Item!.ToByteArray());

            return new SecsMessage(13, 10, replyExpected: false) { Item = SecsItem.B(0) };
        });

        await pair.OpenAsync();

        Assert.Equal(
            DataSetAcknowledgement.Accepted,
            await pair.Host.SendBlockAsync(41, 77, 3, SecsItem.U4(5, 6), Token));

        using (seen)
        {
            Assert.NotNull(seen);
            Assert.Equal(4, seen.Count);
            Assert.Equal(41u, seen.Items[0].FirstValueOrDefault<uint>());
            Assert.Equal(77u, seen.Items[1].FirstValueOrDefault<uint>());
            Assert.Equal(3u, seen.Items[2].FirstValueOrDefault<uint>());
            Assert.Equal(SecsFormat.U4, seen.Items[3].Format);
            Assert.Equal(2, seen.Items[3].Count);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_block_number_reads_in_any_unsigned_format_and_one_past_any_U4_is_refused()
    {
        // The store records the number of every block it is handed, whatever it answers.
        var store = new RefusingFromTheSecondBlock();

        await using var pair = DataSetPair.Start(store);
        await pair.OpenAsync();

        // A U8 past any U4 is no block at all, never wrapped round to a small number - which would
        // put a block where a store expects an early one - and never clamped onto the largest U4
        // either, which named a block the host never sent. U1 and U2 read as themselves.
        SecsItem[] numbers = [SecsItem.U8(0x1_0000_0001ul), SecsItem.U1(2), SecsItem.U2(3)];

        foreach (var number in numbers)
        {
            using var primary = new SecsMessage(13, 9, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.U4(41), SecsItem.U4(1), number, SecsItem.U4(7)),
            };

            using var reply = await pair.HostLink.SendAsync(primary, Token);

            Assert.Equal(10, reply.F);
        }

        Assert.Equal([2u, 3u], store.Numbers);
    }

    [Fact(Timeout = 15_000)]
    public async Task One_run_carries_one_correlation_number()
    {
        var correlation = new System.Collections.Concurrent.ConcurrentQueue<uint>();

        await using var pair = DataSetPair.Start(answer: transaction =>
        {
            if (transaction.F == 1)
            {
                return new SecsMessage(13, 2, replyExpected: false) { Item = SecsItem.B(0) };
            }

            correlation.Enqueue(transaction.Message.Item!.Items[1].FirstValueOrDefault<uint>());

            return new SecsMessage(13, 10, replyExpected: false) { Item = SecsItem.B(0) };
        });

        await pair.OpenAsync();

        using var original = SecsItem.U4(1, 2, 3);
        await pair.Host.SendInBlocksAsync(41, DataSetPayload.From(original), 4, Token);
        await pair.Host.SendInBlocksAsync(42, DataSetPayload.From(original), 4, Token);

        var seen = correlation.ToArray();

        Assert.Equal(6, seen.Length);
        Assert.Single(seen[..3].Distinct());
        Assert.Single(seen[3..].Distinct());
        Assert.NotEqual(seen[0], seen[3]);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(4, DataSetAcknowledgement.Other)]
    [InlineData(255, DataSetAcknowledgement.Other)]
    [InlineData(3, DataSetAcknowledgement.InvalidData)]
    [InlineData(1, DataSetAcknowledgement.NotAvailable)]
    public async Task The_block_acknowledgement_is_read_off_the_table(byte code, DataSetAcknowledgement expected)
    {
        await using var pair = DataSetPair.Start(answer: _ => new SecsMessage(13, 10, replyExpected: false) { Item = SecsItem.B(code) });
        await pair.OpenAsync();

        Assert.Equal(expected, await pair.Host.SendBlockAsync(41, 1, 1, SecsItem.U4(1), Token));
    }

    // ---------------------------------------------------------------------- the stubs

    private sealed class WholeOnlyStore : IDataSetStore
    {
        public ValueTask<DataSetOpening> OpenAsync(DataSetOpenRequest request, CancellationToken cancellationToken)
            => ValueTask.FromResult(new DataSetOpening { Grant = DataSetGrant.Ok });

        public ValueTask<DataSetAcknowledgement> SaveAsync(DataSetContent content, CancellationToken cancellationToken)
            => ValueTask.FromResult(DataSetAcknowledgement.Accepted);

        public ValueTask<DataSetPayload?> LoadAsync(DataSetRequest request, CancellationToken cancellationToken)
            => ValueTask.FromResult<DataSetPayload?>(null);

        public ValueTask<IReadOnlyList<uint>> ListAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<uint>>([]);

        public ValueTask<DataSetAcknowledgement> CloseAsync(uint dataSetId, CancellationToken cancellationToken)
            => ValueTask.FromResult(DataSetAcknowledgement.Accepted);

        public ValueTask<DataSetStatus> StatusAsync(uint dataSetId, CancellationToken cancellationToken)
            => ValueTask.FromResult(new DataSetStatus { DataSetId = dataSetId, Acknowledgement = DataSetAcknowledgement.InvalidDataSet });
    }

    private sealed class RefusingFromTheSecondBlock : IDataSetStore
    {
        private readonly List<uint> _numbers = [];

        public IReadOnlyList<uint> Numbers => _numbers;

        public ValueTask<DataSetOpening> OpenAsync(DataSetOpenRequest request, CancellationToken cancellationToken)
            => ValueTask.FromResult(new DataSetOpening { Grant = DataSetGrant.Ok });

        public ValueTask<DataSetAcknowledgement> SaveAsync(DataSetContent content, CancellationToken cancellationToken)
            => ValueTask.FromResult(DataSetAcknowledgement.Accepted);

        public ValueTask<DataSetAcknowledgement> SaveBlockAsync(DataSetBlock block, CancellationToken cancellationToken)
        {
            _numbers.Add(block.Number);

            return ValueTask.FromResult(
                _numbers.Count < 2 ? DataSetAcknowledgement.Accepted : DataSetAcknowledgement.InvalidData);
        }

        public ValueTask<DataSetPayload?> LoadAsync(DataSetRequest request, CancellationToken cancellationToken)
            => ValueTask.FromResult<DataSetPayload?>(null);

        public ValueTask<IReadOnlyList<uint>> ListAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<uint>>([]);

        public ValueTask<DataSetAcknowledgement> CloseAsync(uint dataSetId, CancellationToken cancellationToken)
            => ValueTask.FromResult(DataSetAcknowledgement.Accepted);

        public ValueTask<DataSetStatus> StatusAsync(uint dataSetId, CancellationToken cancellationToken)
            => ValueTask.FromResult(new DataSetStatus { DataSetId = dataSetId, Acknowledgement = DataSetAcknowledgement.InvalidDataSet });
    }

    private sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
            => Path = Directory.CreateDirectory(System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "barbatos-datasets-blocks-" + Guid.NewGuid().ToString("N"))).FullName;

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
