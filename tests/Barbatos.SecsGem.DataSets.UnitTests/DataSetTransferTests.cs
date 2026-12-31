// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.DataSets.UnitTests;

/// <summary>A data set going from one end to the other.</summary>
public sealed class DataSetTransferTests
{
    [Theory(Timeout = 15_000)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(16_384)]
    [InlineData(200_001)]
    public async Task A_stream_arrives_as_it_was(int length)
    {
        var token = TestContext.Current.CancellationToken;
        var sent = Sets.Large("LOG", length);
        await using var pair = await DataSetPair.OpenWithAsync(sent);

        var result = await pair.Host.ReceiveAsync("LOG", DataSetKind.ProcessProgram, token);

        Assert.True(result.IsAccepted);
        Assert.Equal(DataSetAcknowledgement.Accepted, result.Acknowledgement);
        Assert.Equal("LOG", result.DataSet.Name);
        Assert.Equal(DataSetKind.ProcessProgram, result.DataSet.Kind);
        Assert.Equal(DataSetRecordType.Stream, result.DataSet.Content.RecordType);
        Assert.Equal(sent.Content.Bytes(), result.DataSet.Content.Bytes());
        Assert.Empty(pair.Witness.Mismatches);

        // Opened, read to the end and once more, and closed.
        Assert.Equal(((length + 16_383) / 16_384) + 3, pair.Asked);

        await pair.WaitForClosedAsync(1);
        var closed = Assert.Single(pair.Closed);
        Assert.Equal("LOG", closed.Name);
        Assert.True(closed.IsComplete);
    }

    [Fact(Timeout = 15_000)]
    public async Task Records_arrive_with_their_boundaries()
    {
        var token = TestContext.Current.CancellationToken;
        var large = Sets.LargeRecords("LARGE", 65_530, 7, 13, 0, 70_000, 16_384, 1);
        await using var pair = await DataSetPair.OpenWithAsync(Sets.Records("LOG", "one", "", "three"), Sets.Records("NONE"), large);

        Assert.Equal(["one", "", "three"], (await pair.Host.ReceiveAsync("LOG", cancellationToken: token)).DataSet!.Content.RecordTexts());

        var none = (await pair.Host.ReceiveAsync("NONE", cancellationToken: token)).DataSet!.Content;

        Assert.Equal(DataSetRecordType.Discrete, none.RecordType);
        Assert.Equal(0, none.RecordCount);

        var came = (await pair.Host.ReceiveAsync("LARGE", cancellationToken: token)).DataSet!.Content;

        Assert.Equal(large.Content.Bytes(), came.Bytes());
        Assert.Equal(
            Enumerable.Range(0, large.Content.RecordCount).Select(large.Content.GetRecordLength),
            Enumerable.Range(0, came.RecordCount).Select(came.GetRecordLength));
        Assert.Empty(pair.Witness.Mismatches);
    }

    [Fact(Timeout = 15_000)]
    public async Task It_can_be_read_a_piece_at_a_time_and_gone_on_with()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup
        {
            MachineStore = Sets.Store(Sets.Of("A", "abcdefgh")),
            HostOptions = new DataSetOptions { ReadLength = 3 },
        });

        uint checkpoint;

        await using (var first = (await pair.Host.OpenAsync("A", cancellationToken: token)).Reader!)
        {
            Assert.Equal("A", first.Name);
            Assert.Equal(DataSetRecordType.Stream, first.RecordType);
            Assert.Equal(65_536u, first.RecordLength);

            var block = await first.ReadAsync(token);

            Assert.True(block.IsAccepted);
            Assert.False(block.IsEnd);
            Assert.Equal("abc", block.Content.GetText());
            checkpoint = block.Checkpoint!.Value;
        }

        await pair.WaitForClosedAsync(1);
        Assert.False(Assert.Single(pair.Closed).IsComplete);

        await using var second = (await pair.Host.OpenAsync("A", checkpoint, token)).Reader!;

        Assert.Equal("def", (await second.ReadAsync(token)).Content.GetText());
        Assert.Equal("gh", (await second.ReadAsync(token)).Content.GetText());

        var end = await second.ReadAsync(token);

        Assert.True(end.IsAccepted);
        Assert.True(end.IsEnd);
        Assert.Equal(DataSetAcknowledgement.EndOfData, end.Acknowledgement);
        Assert.Equal(0, end.Content.Length);
        Assert.Equal(8u, end.Checkpoint);

        Assert.Equal(DataSetAcknowledgement.Accepted, await second.CloseAsync(token));
        Assert.Equal(DataSetAcknowledgement.Accepted, await second.CloseAsync(token));
        await Assert.ThrowsAsync<ObjectDisposedException>(async () => await second.ReadAsync(token));

        await pair.WaitForClosedAsync(2);
        Assert.Equal([false, true], pair.Closed.Select(static closed => closed.IsComplete));
        Assert.Equal(2, pair.Witness.Seen.Count(static one => one is { Stream: 13, Function: 7 }));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_checkpoint_of_records_is_a_record()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup
        {
            MachineStore = Sets.Store(Sets.Records("A", "aa", "bbbb", "c", "dd")),
            HostOptions = new DataSetOptions { ReadLength = 5 },
        });

        await using var reader = (await pair.Host.OpenAsync("A", 1, token)).Reader!;

        Assert.Equal(DataSetRecordType.Discrete, reader.RecordType);
        Assert.Equal(4u, reader.RecordLength);

        var block = await reader.ReadAsync(token);

        // As many whole records as five bytes have room for.
        Assert.Equal(["bbbb", "c"], block.Content.RecordTexts());
        Assert.Equal(3u, block.Checkpoint);

        Assert.True((await pair.Host.OpenAsync("A", 4, token)).IsAccepted);
        Assert.Equal(DataSetAcknowledgement.IllegalCheckpoint, (await pair.Host.OpenAsync("A", 5, token)).Acknowledgement);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_record_longer_than_a_read_is_asked_for_in_full()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup
        {
            MachineStore = Sets.Store(Sets.Records("A", "ab", "cdefgh")),
            HostOptions = new DataSetOptions { ReadLength = 1 },
        });

        Assert.Equal(["ab", "cdefgh"], (await pair.Host.ReceiveAsync("A", cancellationToken: token)).DataSet!.Content.RecordTexts());

        // Asked for less than it has, the next record is not cut.
        using var opened = await pair.SendAsync(13, 3, SecsItem.L(SecsItem.U4(500), SecsItem.A("A"), SecsItem.U4(0)), token);
        using var first = await pair.SendAsync(13, 5, SecsItem.L(SecsItem.U4(500), SecsItem.U4(2)), token);
        using var second = await pair.SendAsync(13, 5, SecsItem.L(SecsItem.U4(500), SecsItem.U4(5)), token);
        using var third = await pair.SendAsync(13, 5, SecsItem.L(SecsItem.U4(500), SecsItem.U4(6)), token);

        Assert.Equal((0, 1), (first.Item![1].FirstValue<byte>(), first.Item[3].Count));
        Assert.Equal((7, 0), (second.Item![1].FirstValue<byte>(), second.Item[3].Count));
        Assert.Equal((0, 1), (third.Item![1].FirstValue<byte>(), third.Item[3].Count));
    }

    [Fact(Timeout = 15_000)]
    public async Task No_answer_is_longer_than_this_end_gives_or_the_link_takes()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup
        {
            MachineStore = Sets.Store(Sets.Of("S", new string('x', 3_000)), Sets.Records("R", [.. Enumerable.Repeat("", 500)]), Sets.Records("L", new string('x', 1_000))),
            HostOptions = new DataSetOptions { ReadLength = 5_000 },
            MachineOptions = new DataSetOptions { MaximumReadLength = 700 },
            MaxMessageLength = 1_000,
        });

        await using var stream = (await pair.Host.OpenAsync("S", cancellationToken: token)).Reader!;
        await using var records = (await pair.Host.OpenAsync("R", cancellationToken: token)).Reader!;
        await using var long1 = (await pair.Host.OpenAsync("L", cancellationToken: token)).Reader!;

        Assert.Equal(700u, stream.RecordLength);
        Assert.Equal(700, (await stream.ReadAsync(token)).Content.Length);

        // Nothing is in them, and each still takes four bytes.
        Assert.Equal(175, (await records.ReadAsync(token)).Content.RecordCount);

        // The record alone fits in a message, and with what is around it does not.
        Assert.Equal(DataSetAcknowledgement.CannotContinue, (await long1.ReadAsync(token)).Acknowledgement);
        Assert.True(pair.HostLink.IsSelected);

        await using var small = await DataSetPair.OpenAsync(new DataSetPair.Setup
        {
            MachineStore = Sets.Store(Sets.Of("S", new string('x', 3_000))),
            MaxMessageLength = 1_000,
        });

        Assert.Equal(3_000, (await small.Host.ReceiveAsync("S", cancellationToken: token)).DataSet!.Content.Length);
    }

    [Fact(Timeout = 15_000)]
    public async Task What_is_open_does_not_change_under_its_reader()
    {
        var token = TestContext.Current.CancellationToken;
        var store = Sets.Store(Sets.Of("A", "old data"));
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup { MachineStore = store, HostOptions = new DataSetOptions { ReadLength = 4 } });

        await using var reader = (await pair.Host.OpenAsync("A", cancellationToken: token)).Reader!;
        Assert.Equal("old ", (await reader.ReadAsync(token)).Content.GetText());

        store.Put(Sets.Of("A", "new stuff"));
        store.Delete("A");

        Assert.Equal("data", (await reader.ReadAsync(token)).Content.GetText());
    }

    [Fact(Timeout = 15_000)]
    public async Task As_many_are_open_as_may_be()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup
        {
            MachineStore = Sets.Store(Sets.Of("A", "a"), Sets.Of("B", "b"), Sets.Of("C", "c")),
            MachineOptions = new DataSetOptions { MaximumOpen = 3, MaximumOpenPerDataSet = 2 },
        });

        var first = await pair.Host.OpenAsync("A", cancellationToken: token);

        Assert.True(first.IsAccepted);
        Assert.True((await pair.Host.OpenAsync("A", cancellationToken: token)).IsAccepted);
        Assert.Equal(DataSetAcknowledgement.OpenTooManyTimes, (await pair.Host.OpenAsync("A", cancellationToken: token)).Acknowledgement);
        Assert.True((await pair.Host.OpenAsync("B", cancellationToken: token)).IsAccepted);

        var fourth = await pair.Host.OpenAsync("C", cancellationToken: token);

        Assert.False(fourth.IsAccepted);
        Assert.Equal(DataSetAcknowledgement.TooManyOpen, fourth.Acknowledgement);

        await first.Reader.DisposeAsync();

        Assert.True((await pair.Host.OpenAsync("C", cancellationToken: token)).IsAccepted);
    }

    [Fact(Timeout = 15_000)]
    public async Task What_nobody_reads_is_closed_in_time()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup
        {
            MachineStore = Sets.Store(Sets.Of("A", "abc"), Sets.Of("B", "b")),
            HostOptions = new DataSetOptions { ReadLength = 1 },
        });

        var read = (await pair.Host.OpenAsync("A", cancellationToken: token)).Reader!;
        var left = (await pair.Host.OpenAsync("B", cancellationToken: token)).Reader!;

        pair.Clock.Advance(TimeSpan.FromSeconds(59));
        Assert.True((await read.ReadAsync(token)).IsAccepted);
        Assert.Empty(pair.Closed);

        pair.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True((await read.ReadAsync(token)).IsAccepted);
        await pair.WaitForClosedAsync(1);
        Assert.Equal("B", Assert.Single(pair.Closed).Name);
        Assert.False(pair.Closed.First().IsComplete);

        Assert.Equal(DataSetAcknowledgement.NotOpen, (await left.ReadAsync(token)).Acknowledgement);
        Assert.Equal(DataSetAcknowledgement.NotOpen, await left.CloseAsync(token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_reset_closes_everything_at_both_ends()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup
        {
            HostStore = Sets.Store(Sets.Of("H", "h")),
            MachineStore = Sets.Store(Sets.Of("A", "a"), Sets.Of("B", "b")),
        });

        var read = (await pair.Host.OpenAsync("A", cancellationToken: token)).Reader!;
        Assert.True((await pair.Host.OpenAsync("B", cancellationToken: token)).IsAccepted);
        Assert.True((await pair.Machine.OpenAsync("H", cancellationToken: token)).IsAccepted);
        Assert.Equal(1, (await read.ReadAsync(token)).Content.Length);

        await pair.Host.ResetAsync(token);

        await pair.WaitForClosedAsync(2);
        Assert.All(pair.Closed, static closed => Assert.False(closed.IsComplete));
        Assert.Equal("H", Assert.Single(pair.HostClosed).Name);
        Assert.Equal(DataSetAcknowledgement.NotOpen, (await read.ReadAsync(token)).Acknowledgement);
        Assert.Empty(pair.Witness.Mismatches);
    }

    [Fact(Timeout = 15_000)]
    public async Task What_is_open_goes_with_the_link()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenWithAsync(Sets.Of("A", "a"));

        Assert.True((await pair.Host.OpenAsync("A", cancellationToken: token)).IsAccepted);

        await pair.HostLink.DeselectAsync(token);

        await pair.WaitForClosedAsync(1);
        Assert.False(Assert.Single(pair.Closed).IsComplete);
    }

    // ------------------------------------------------------------------ offers

    [Fact(Timeout = 15_000)]
    public async Task An_offered_data_set_is_fetched_and_kept()
    {
        var token = TestContext.Current.CancellationToken;
        var sent = Sets.Large("LOG", 100_000);
        await using var pair = await DataSetPair.OpenWithAsync(sent, Sets.Records("R", "a", "b"));

        Assert.Equal(DataSetAcknowledgement.Accepted, await pair.Machine.OfferAsync("LOG", token));
        await DataSetPair.WaitUntilAsync(() => pair.Received.Count == 1, "the data set to arrive");
        Assert.Equal(DataSetAcknowledgement.Accepted, await pair.Machine.OfferAsync("R", token));
        await DataSetPair.WaitUntilAsync(() => pair.Received.Count == 2, "the data set to arrive");

        Assert.All(pair.Received, static came => Assert.True(came.IsSaved));
        Assert.Equal([("LOG", DataSetKind.Data), ("R", DataSetKind.Data)], pair.Received.Select(static came => (came.Name, came.Kind)));
        Assert.Equal(sent.Content.Bytes(), (await pair.HostStore.GetAsync("LOG", token)).DataSet!.Content.Bytes());
        Assert.Equal(["a", "b"], (await pair.HostStore.GetAsync("R", token)).DataSet!.Content.RecordTexts());
        await pair.WaitForClosedAsync(2);
        Assert.Equal(["LOG", "R"], pair.Closed.Select(static closed => closed.Name));
        Assert.All(pair.Closed, static closed => Assert.True(closed.IsComplete));
        Assert.Empty(pair.Witness.Mismatches);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(DataSetKind.ProcessProgram)]
    [InlineData(DataSetKind.FormattedProcessProgram)]
    public async Task A_large_program_goes_both_ways(DataSetKind kind)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup
        {
            HostStore = Sets.Store(Sets.Large("DOWN", 40_000, kind)),
            MachineStore = Sets.Store(Sets.Large("UP", 50_000, kind)),
        });

        Assert.Equal(LargeProcessProgramAcknowledgement.Accepted, await pair.Host.OfferProgramAsync("DOWN", kind, token));
        await DataSetPair.WaitUntilAsync(() => !pair.MachineReceived.IsEmpty, "the program to arrive");

        var came = Assert.Single(pair.MachineReceived);
        Assert.Equal(("DOWN", kind, true), (came.Name, came.Kind, came.IsSaved));
        Assert.Equal(kind, (await pair.MachineStore.GetAsync("DOWN", token)).DataSet!.Kind);

        var other = kind is DataSetKind.ProcessProgram ? DataSetKind.FormattedProcessProgram : DataSetKind.ProcessProgram;

        Assert.Equal(LargeProcessProgramAcknowledgement.Accepted, await pair.Host.RequestProgramAsync("UP", kind, token));
        Assert.Equal(LargeProcessProgramAcknowledgement.ProgramNotFound, await pair.Host.RequestProgramAsync("UP", other, token));
        Assert.Equal(50_000, (await pair.Host.ReceiveAsync("UP", kind, token)).DataSet!.Content.Length);
        Assert.Empty(pair.Received);

        byte[] functions = kind is DataSetKind.ProcessProgram ? [37, 38, 41, 42, 43, 44] : [39, 40, 41, 42, 43, 44];
        Assert.Equal(functions, pair.Witness.Seen.Where(static one => one.Stream == 7).Select(static one => one.Function).Distinct().Order());
        Assert.Empty(pair.Witness.Mismatches);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_offer_nobody_wants_is_refused_and_not_fetched()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup
        {
            HostStore = Sets.Store(Sets.Of("A", "a")),
            MachineStore = new DataSetInMemoryStore { AcceptsOffers = false },
        });

        Assert.Equal(DataSetAcknowledgement.CannotContinue, await pair.Host.OfferAsync("A", token));
        Assert.Equal(LargeProcessProgramAcknowledgement.PermissionNotGranted, await pair.Host.OfferProgramAsync("A", cancellationToken: token));

        // Refused, the name is free again: it is the store that says no both times.
        Assert.Equal(DataSetAcknowledgement.CannotContinue, await pair.Host.OfferAsync("A", token));
        Assert.Empty(pair.MachineReceived);
        Assert.DoesNotContain(pair.Witness.Seen, static one => one.Function == 3);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>("kind", async () => await pair.Host.OfferProgramAsync("A", DataSetKind.Data, token));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>("kind", async () => await pair.Host.RequestProgramAsync("A", DataSetKind.Data, token));
    }

    [Fact(Timeout = 15_000)]
    public async Task One_offer_of_a_name_at_a_time()
    {
        var token = TestContext.Current.CancellationToken;
        var gate = new GatedStore(Sets.Store(Sets.Of("A", "a")));
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup { HostStore = gate });

        // The machine is told to try later for as long as the gate is shut, so its fetch stays under way.
        Assert.Equal(DataSetAcknowledgement.Accepted, await pair.Host.OfferAsync("A", token));
        await DataSetPair.WaitUntilAsync(() => gate.Asked == 1, "the machine to come for it");

        Assert.Equal(DataSetAcknowledgement.PendingTransaction, await pair.Host.OfferAsync("A", token));
        Assert.Equal(LargeProcessProgramAcknowledgement.PermissionNotGranted, await pair.Host.OfferProgramAsync("A", cancellationToken: token));

        gate.IsOpen = true;
        await DataSetPair.WaitUntilAsync(
            () =>
            {
                pair.Clock.Advance(TimeSpan.FromSeconds(1));
                return !pair.MachineReceived.IsEmpty;
            },
            "the data set to arrive");

        Assert.True(Assert.Single(pair.MachineReceived).IsSaved);
        Assert.Equal(DataSetAcknowledgement.Accepted, await pair.Host.OfferAsync("A", token));
        await DataSetPair.WaitUntilAsync(() => pair.MachineReceived.Count == 2, "it to arrive again");
    }

    [Fact(Timeout = 15_000)]
    public async Task A_reset_ends_what_is_on_its_way()
    {
        var token = TestContext.Current.CancellationToken;
        var gate = new GatedStore(Sets.Store(Sets.Of("A", "a")));
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup { HostStore = gate });

        Assert.Equal(DataSetAcknowledgement.Accepted, await pair.Host.OfferAsync("A", token));
        await DataSetPair.WaitUntilAsync(() => gate.Asked == 1, "the machine to come for it");
        await pair.Host.ResetAsync(token);
        await DataSetPair.WaitUntilAsync(() => !pair.MachineReceived.IsEmpty, "the machine to give up");

        var came = Assert.Single(pair.MachineReceived);
        Assert.False(came.IsSaved);
        Assert.IsAssignableFrom<OperationCanceledException>(came.Error);

        // The end that resets is as good a one to do it.
        Assert.Equal(DataSetAcknowledgement.Accepted, await pair.Host.OfferAsync("A", token));
        await DataSetPair.WaitUntilAsync(() => gate.Asked == 2, "the machine to come again");
        await pair.Machine.ResetAsync(token);
        await DataSetPair.WaitUntilAsync(() => pair.MachineReceived.Count == 2, "the machine to give up again");
    }

    [Fact(Timeout = 15_000)]
    public async Task What_went_wrong_with_an_offer_is_told()
    {
        var token = TestContext.Current.CancellationToken;
        var full = new DataSetInMemoryStore { MaximumDataSets = 1 };
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup { HostStore = Sets.Store(Sets.Of("A", "a")), MachineStore = new LateFullStore(full) });

        // Offered, and not there when the machine comes.
        Assert.Equal(DataSetAcknowledgement.Accepted, await pair.Host.OfferAsync("GONE", token));
        await DataSetPair.WaitUntilAsync(() => pair.MachineReceived.Count == 1, "the first to end");

        // There, and the store cannot keep it after all.
        Assert.Equal(DataSetAcknowledgement.Accepted, await pair.Host.OfferAsync("A", token));
        await DataSetPair.WaitUntilAsync(() => pair.MachineReceived.Count == 2, "the second to end");

        var (gone, kept) = (pair.MachineReceived.First(), pair.MachineReceived.Last());

        Assert.False(gone.IsSaved);
        Assert.Equal(DataSetAcknowledgement.UnknownDataSet, gone.Acknowledgement);
        Assert.Null(gone.Error);
        Assert.False(kept.IsSaved);
        Assert.IsType<InvalidOperationException>(kept.Error);
        Assert.Equal(2, pair.MachineLog.From(LogLevel.Warning).Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_handler_that_throws_stops_nothing()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenWithAsync(Sets.Of("A", "a"));

        pair.Machine.Closed += static (_, _) => throw new InvalidOperationException("mine");

        Assert.True((await pair.Host.ReceiveAsync("A", cancellationToken: token)).IsAccepted);
        Assert.True((await pair.Host.ReceiveAsync("A", cancellationToken: token)).IsAccepted);
        await DataSetPair.WaitUntilAsync(() => pair.MachineLog.From(LogLevel.Error).Count == 2, "both to be logged");
    }

    [Fact(Timeout = 15_000)]
    public async Task A_store_that_fails_is_answered_for()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup { MachineStore = new FailingStore() });

        Assert.Equal(DataSetAcknowledgement.CannotContinue, (await pair.Host.OpenAsync("A", cancellationToken: token)).Acknowledgement);
        Assert.Equal(DataSetAcknowledgement.CannotContinue, await pair.Host.OfferAsync("A", token));
        Assert.Equal(LargeProcessProgramAcknowledgement.PermissionNotGranted, await pair.Host.OfferProgramAsync("A", cancellationToken: token));
        Assert.Equal(LargeProcessProgramAcknowledgement.PermissionNotGranted, await pair.Host.RequestProgramAsync("A", cancellationToken: token));
        Assert.Equal(4, pair.MachineLog.From(LogLevel.Error).Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task Trying_later_has_an_end()
    {
        var token = TestContext.Current.CancellationToken;
        var gate = new GatedStore(Sets.Store(Sets.Of("A", "a")));
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup { MachineStore = gate, HostOptions = new DataSetOptions { MaximumRetries = 2 } });

        var receiving = pair.Host.ReceiveAsync("A", cancellationToken: token).AsTask();

        await DataSetPair.WaitUntilAsync(
            () =>
            {
                pair.Clock.Advance(TimeSpan.FromSeconds(1));
                return receiving.IsCompleted;
            },
            "it to give up");

        Assert.Equal(DataSetAcknowledgement.TryLater, (await receiving).Acknowledgement);
        Assert.Equal(3, gate.Asked);
    }

    /// <summary>Has everybody try later until it is opened.</summary>
    private sealed class GatedStore(IDataSetStore inner) : IDataSetStore
    {
        private int _asked;

        public bool IsOpen { get; set; }

        public int Asked => Volatile.Read(ref _asked);

        public ValueTask<DataSetResult> GetAsync(string name, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _asked);

            return IsOpen ? inner.GetAsync(name, cancellationToken) : ValueTask.FromResult(DataSetResult.Refused(DataSetAcknowledgement.TryLater));
        }

        public ValueTask<DataSetAcknowledgement> InquireAsync(string name, CancellationToken cancellationToken) => inner.InquireAsync(name, cancellationToken);

        public ValueTask<LargeProcessProgramAcknowledgement> InquireProgramAsync(string name, DataSetKind kind, CancellationToken cancellationToken)
            => inner.InquireProgramAsync(name, kind, cancellationToken);

        public ValueTask<LargeProcessProgramAcknowledgement> PrepareProgramAsync(string name, DataSetKind kind, CancellationToken cancellationToken)
            => inner.PrepareProgramAsync(name, kind, cancellationToken);

        public ValueTask SaveAsync(DataSet dataSet, CancellationToken cancellationToken) => inner.SaveAsync(dataSet, cancellationToken);
    }

    /// <summary>Wants a data set, and then has its room taken before it arrives.</summary>
    private sealed class LateFullStore(DataSetInMemoryStore inner) : IDataSetStore
    {
        public ValueTask<DataSetResult> GetAsync(string name, CancellationToken cancellationToken) => inner.GetAsync(name, cancellationToken);

        public ValueTask<DataSetAcknowledgement> InquireAsync(string name, CancellationToken cancellationToken)
            => ValueTask.FromResult(DataSetAcknowledgement.Accepted);

        public ValueTask<LargeProcessProgramAcknowledgement> InquireProgramAsync(string name, DataSetKind kind, CancellationToken cancellationToken)
            => inner.InquireProgramAsync(name, kind, cancellationToken);

        public ValueTask<LargeProcessProgramAcknowledgement> PrepareProgramAsync(string name, DataSetKind kind, CancellationToken cancellationToken)
            => inner.PrepareProgramAsync(name, kind, cancellationToken);

        public ValueTask SaveAsync(DataSet dataSet, CancellationToken cancellationToken)
        {
            inner.Put(Sets.Of("SOMETHING ELSE", ""));

            return inner.SaveAsync(dataSet, cancellationToken);
        }
    }

    private sealed class FailingStore : IDataSetStore
    {
        public ValueTask<DataSetResult> GetAsync(string name, CancellationToken cancellationToken) => throw new IOException("no disk");

        public ValueTask<DataSetAcknowledgement> InquireAsync(string name, CancellationToken cancellationToken) => throw new IOException("no disk");

        public ValueTask<LargeProcessProgramAcknowledgement> InquireProgramAsync(string name, DataSetKind kind, CancellationToken cancellationToken) => throw new IOException("no disk");

        public ValueTask<LargeProcessProgramAcknowledgement> PrepareProgramAsync(string name, DataSetKind kind, CancellationToken cancellationToken) => throw new IOException("no disk");

        public ValueTask SaveAsync(DataSet dataSet, CancellationToken cancellationToken) => throw new IOException("no disk");
    }
}
