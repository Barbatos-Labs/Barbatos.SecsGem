// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.DataSets.UnitTests;

/// <summary>
/// Every number in stream 13 is read as itself or not at all: an identifier, a correlation number,
/// a declared length and a block number are each matched against something, and a number no
/// <c>U4</c> holds used to be clamped onto 4294967295 - which named a data set, a request or a
/// length the host never sent.
/// </summary>
public sealed class DataSetNumberTests
{
    private const ulong PastAnyU4 = 0x1_0000_0000ul;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static async Task<SecsItem?> SendAsync(DataSetPair pair, byte function, SecsItem body)
    {
        using var primary = new SecsMessage(13, function, replyExpected: true) { Item = body };
        using var reply = await pair.HostLink.SendAsync(primary, Token);

        Assert.Equal(function + 1, reply.F);

        return reply.Item is null ? null : SecsItem.Decode(reply.Item.ToByteArray());
    }

    // ------------------------------------------------------------------- the opens

    [Fact(Timeout = 15_000)]
    public async Task An_open_for_send_naming_a_data_set_past_any_U4_is_refused_and_reaches_no_store()
    {
        var store = new AskedStore();

        await using var pair = DataSetPair.Start(store);
        await pair.OpenAsync();

        // Clamped, this opened data set 4294967295 for a host that named 4294967296.
        using (var refused = await SendAsync(pair, 1, SecsItem.L(SecsItem.U8(PastAnyU4), SecsItem.U4(4))))
        {
            Assert.Equal((byte)DataSetGrant.NoSpace, refused!.FirstValueOrDefault<byte>());
        }

        using (var bare = await SendAsync(pair, 1, SecsItem.U8(PastAnyU4)))
        {
            Assert.Equal((byte)DataSetGrant.NoSpace, bare!.FirstValueOrDefault<byte>());
        }

        Assert.Empty(store.Opened);

        // The largest U4 is a data set like any other, in any unsigned format.
        using (await SendAsync(pair, 1, SecsItem.L(SecsItem.U8(uint.MaxValue), SecsItem.U8(uint.MaxValue))))
        {
        }

        var opened = Assert.Single(store.Opened);
        Assert.Equal(uint.MaxValue, opened.DataSetId);
        Assert.Equal(uint.MaxValue, opened.Length);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_declared_length_that_is_there_and_cannot_be_read_refuses_the_open()
    {
        var store = new AskedStore();

        await using var pair = DataSetPair.Start(store);
        await pair.OpenAsync();

        // A length past any U4 is no length this end could ever count up to, and text is not a
        // length at all. Either used to open a data set of length nought, which the first value
        // sent would then overrun.
        SecsItem[] lengths = [SecsItem.U8(PastAnyU4), SecsItem.A("ten"), SecsItem.U4()];

        foreach (var length in lengths)
        {
            using var refused = await SendAsync(pair, 1, SecsItem.L(SecsItem.U4(41), length));

            Assert.Equal((byte)DataSetGrant.NoSpace, refused!.FirstValueOrDefault<byte>());
        }

        Assert.Empty(store.Opened);

        // A length that is not there at all is still a length of nought, the documented reading.
        using (var bare = await SendAsync(pair, 1, SecsItem.L(SecsItem.U4(41))))
        {
            Assert.Equal((byte)DataSetGrant.Ok, bare!.FirstValueOrDefault<byte>());
        }

        var opened = Assert.Single(store.Opened);
        Assert.Equal(41u, opened.DataSetId);
        Assert.Equal(0u, opened.Length);

        await DataSetPair.WaitUntilAsync(() => pair.Log.From(LogLevel.Warning).Count >= 3, "the three refusals' warnings");
        Assert.All(pair.Log.From(LogLevel.Warning), line => Assert.Contains("S13F1 arrived with a body this end could not read", line));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_bare_data_set_past_any_U4_is_refused_at_the_open_for_read_the_close_and_the_status()
    {
        var store = new AskedStore();

        await using var pair = DataSetPair.Start(store);
        await pair.OpenAsync();

        using (var open = await SendAsync(pair, 5, SecsItem.U8(PastAnyU4)))
        {
            Assert.Equal((byte)DataSetGrant.NoSpace, open!.Items[0].FirstValueOrDefault<byte>());
        }

        using (var close = await SendAsync(pair, 13, SecsItem.U8(PastAnyU4)))
        {
            Assert.Equal((byte)DataSetAcknowledgement.InvalidDataSet, close!.FirstValueOrDefault<byte>());
        }

        using (var status = await SendAsync(pair, 15, SecsItem.U8(PastAnyU4)))
        {
            Assert.True(status!.IsList);
            Assert.Equal(0, status.Count);
        }

        Assert.Empty(store.Opened);
        Assert.Empty(store.Closed);
        Assert.Empty(store.StatusAsked);

        // The largest U4 is asked about like any other.
        using (await SendAsync(pair, 15, SecsItem.U8(uint.MaxValue)))
        {
        }

        Assert.Equal([uint.MaxValue], store.StatusAsked);
    }

    // ------------------------------------------------------------------- the data

    [Fact(Timeout = 15_000)]
    public async Task A_send_with_a_number_past_any_U4_is_refused_and_files_nothing()
    {
        var store = new AskedStore();

        await using var pair = DataSetPair.Start(store);
        await pair.OpenAsync();

        Assert.Equal(DataSetGrant.Ok, (await pair.Host.OpenAsync(41, DataSetOpenMode.Send, 2, Token)).Grant);

        // The data set and the correlation number, each in turn. Clamped, the second paired this
        // send with a request numbered 4294967295 - a request the host never made.
        SecsItem[][] bodies =
        [
            [SecsItem.U8(PastAnyU4), SecsItem.U4(1), SecsItem.U4(5, 6)],
            [SecsItem.U4(41), SecsItem.U8(PastAnyU4), SecsItem.U4(5, 6)],
        ];

        foreach (var fields in bodies)
        {
            using var refused = await SendAsync(pair, 3, SecsItem.L(fields));

            Assert.Equal((byte)DataSetAcknowledgement.InvalidData, refused!.FirstValueOrDefault<byte>());
        }

        Assert.Empty(store.Saved);
        Assert.Null(store.Inner.Get(41));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_block_with_a_data_set_or_correlation_number_past_any_U4_is_refused()
    {
        var store = new AskedStore();

        await using var pair = DataSetPair.Start(store);
        await pair.OpenAsync();

        Assert.Equal(DataSetGrant.Ok, (await pair.Host.OpenAsync(41, DataSetOpenMode.Send, 2, Token)).Grant);

        SecsItem[][] bodies =
        [
            [SecsItem.U8(PastAnyU4), SecsItem.U4(1), SecsItem.U4(1), SecsItem.U4(5, 6)],
            [SecsItem.U4(41), SecsItem.U8(PastAnyU4), SecsItem.U4(1), SecsItem.U4(5, 6)],
            [SecsItem.U4(41), SecsItem.U4(1), SecsItem.U8(PastAnyU4), SecsItem.U4(5, 6)],
        ];

        foreach (var fields in bodies)
        {
            using var refused = await SendAsync(pair, 9, SecsItem.L(fields));

            Assert.Equal((byte)DataSetAcknowledgement.InvalidData, refused!.FirstValueOrDefault<byte>());
        }

        Assert.Empty(store.Blocks);

        // The same block with numbers a U4 holds completes the data set.
        using (var accepted = await SendAsync(pair, 9, SecsItem.L(SecsItem.U4(41), SecsItem.U8(uint.MaxValue), SecsItem.U4(1), SecsItem.U4(5, 6))))
        {
            Assert.Equal((byte)DataSetAcknowledgement.Accepted, accepted!.FirstValueOrDefault<byte>());
        }

        Assert.Equal([uint.MaxValue], store.Blocks);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_request_whose_correlation_number_is_there_and_unreadable_is_answered_with_nothing()
    {
        var store = new AskedStore();

        using (var five = SecsItem.U4(5, 6))
        {
            store.Inner.Add(41, DataSetPayload.From(five));
        }

        await using var pair = DataSetPair.Start(store);
        await pair.OpenAsync();

        Assert.Equal(DataSetGrant.Ok, (await pair.Host.OpenAsync(41, DataSetOpenMode.Request, cancellationToken: Token)).Grant);

        // Nought is a correlation number too, so one that cannot be read is not read as nought:
        // the reply would echo a number the host never sent and a host matching on it would drop
        // the data or, worse, pair it with a request of its own that really was numbered nought.
        SecsItem[] dataIds = [SecsItem.U8(PastAnyU4), SecsItem.A("seven"), SecsItem.U4()];

        foreach (var dataId in dataIds)
        {
            using var nothing = await SendAsync(pair, 7, SecsItem.L(SecsItem.U4(41), dataId));

            Assert.True(nothing!.IsList);
            Assert.Equal(0, nothing.Count);
        }

        // And the data set itself, in the list and bare.
        using (var nothing = await SendAsync(pair, 7, SecsItem.L(SecsItem.U8(PastAnyU4), SecsItem.U4(1))))
        {
            Assert.Equal(0, nothing!.Count);
        }

        using (var nothing = await SendAsync(pair, 7, SecsItem.U8(PastAnyU4)))
        {
            Assert.Equal(0, nothing!.Count);
        }

        Assert.Empty(store.Loaded);

        // A request with no correlation number at all is still read as nought, as documented, and
        // the largest U4 is echoed as itself.
        using (var bare = await SendAsync(pair, 7, SecsItem.L(SecsItem.U4(41))))
        {
            Assert.Equal(0u, bare!.Items[1].FirstValueOrDefault<uint>());
        }

        using (var boundary = await SendAsync(pair, 7, SecsItem.L(SecsItem.U4(41), SecsItem.U8(uint.MaxValue))))
        {
            Assert.Equal(uint.MaxValue, boundary!.Items[1].FirstValueOrDefault<uint>());
        }

        Assert.Equal(2, store.Loaded.Count);
    }

    // ------------------------------------------------------------------- the host

    [Fact(Timeout = 15_000)]
    public async Task A_status_reply_with_a_number_past_any_U4_is_no_status()
    {
        var replies = new Queue<SecsItem>(
        [
            SecsItem.L(SecsItem.U4(41), SecsItem.U8(PastAnyU4), SecsItem.B(0)),
            SecsItem.L(SecsItem.U8(PastAnyU4), SecsItem.U4(3), SecsItem.B(0)),
            SecsItem.L(SecsItem.U4(41), SecsItem.U8(uint.MaxValue), SecsItem.B(0)),
        ]);

        await using var pair = DataSetPair.Start(answer: _ => new SecsMessage(13, 16, replyExpected: false)
        {
            Item = replies.Dequeue(),
        });

        await pair.OpenAsync();

        // Clamped, the first reported a data set 4294967295 values long - a figure the machine
        // never gave - and the second a status about a data set nobody asked after.
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.StatusAsync(41, Token));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.StatusAsync(41, Token));

        var boundary = await pair.Host.StatusAsync(41, Token);
        Assert.Equal(uint.MaxValue, boundary.Length);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_data_reply_echoing_a_number_past_any_U4_is_no_data_set()
    {
        await using var pair = DataSetPair.Start(answer: transaction => new SecsMessage(13, 8, replyExpected: false)
        {
            Item = SecsItem.L(
                SecsItem.U4(41),
                SecsItem.U8(PastAnyU4 + transaction.Message.Item!.Items[1].FirstValueOrDefault<uint>()),
                SecsItem.U4(5, 6)),
        });

        await pair.OpenAsync();

        // Clamped, the echo read as correlation number 4294967295, which this end then logged as
        // a mismatch and returned the data anyway - another request's data, by the echo's own
        // account. An echo this end cannot read is no reply to its request at all.
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.GetAsync(41, Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_directory_entry_past_any_U4_is_left_out_and_counted()
    {
        await using var pair = DataSetPair.Start(answer: _ => new SecsMessage(13, 12, replyExpected: false)
        {
            Item = SecsItem.L(
                SecsItem.U4(1),
                SecsItem.U8(PastAnyU4),
                SecsItem.U8(uint.MaxValue),
                SecsItem.A("three")),
        });

        await pair.OpenAsync();

        // Clamped, the second entry came back as 4294967295 - a data set the host could then ask
        // about and be told about the third, which really is numbered that.
        Assert.Equal([1u, uint.MaxValue], await pair.Host.ListAsync(Token));

        await DataSetPair.WaitUntilAsync(() => pair.HostLog.From(LogLevel.Warning).Count > 0, "the directory's warning");
        Assert.Contains(
            pair.HostLog.From(LogLevel.Warning),
            line => line.Contains("S13F12 carried 2 entries with no DSID this end could read; 2 came back.", StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------- the store

    /// <summary>An in-memory store that records what reached it.</summary>
    private sealed class AskedStore : IDataSetStore
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<DataSetOpenRequest> _opened = new();
        private readonly System.Collections.Concurrent.ConcurrentQueue<uint> _saved = new();
        private readonly System.Collections.Concurrent.ConcurrentQueue<uint> _blocks = new();
        private readonly System.Collections.Concurrent.ConcurrentQueue<uint> _loaded = new();
        private readonly System.Collections.Concurrent.ConcurrentQueue<uint> _closed = new();
        private readonly System.Collections.Concurrent.ConcurrentQueue<uint> _statusAsked = new();

        public DataSetInMemoryStore Inner { get; } = new();

        public IReadOnlyList<DataSetOpenRequest> Opened => [.. _opened];

        public IReadOnlyList<uint> Saved => [.. _saved];

        public IReadOnlyList<uint> Blocks => [.. _blocks];

        public IReadOnlyList<uint> Loaded => [.. _loaded];

        public IReadOnlyList<uint> Closed => [.. _closed];

        public IReadOnlyList<uint> StatusAsked => [.. _statusAsked];

        public ValueTask<DataSetOpening> OpenAsync(DataSetOpenRequest request, CancellationToken cancellationToken)
        {
            _opened.Enqueue(request);
            return Inner.OpenAsync(request, cancellationToken);
        }

        public ValueTask<DataSetAcknowledgement> SaveAsync(DataSetContent content, CancellationToken cancellationToken)
        {
            _saved.Enqueue(content.DataId);
            return Inner.SaveAsync(content, cancellationToken);
        }

        public ValueTask<DataSetAcknowledgement> SaveBlockAsync(DataSetBlock block, CancellationToken cancellationToken)
        {
            _blocks.Enqueue(block.DataId);
            return Inner.SaveBlockAsync(block, cancellationToken);
        }

        public ValueTask<DataSetPayload?> LoadAsync(DataSetRequest request, CancellationToken cancellationToken)
        {
            _loaded.Enqueue(request.DataId);
            return Inner.LoadAsync(request, cancellationToken);
        }

        public ValueTask<IReadOnlyList<uint>> ListAsync(CancellationToken cancellationToken)
            => Inner.ListAsync(cancellationToken);

        public ValueTask<DataSetAcknowledgement> CloseAsync(uint dataSetId, CancellationToken cancellationToken)
        {
            _closed.Enqueue(dataSetId);
            return Inner.CloseAsync(dataSetId, cancellationToken);
        }

        public ValueTask<DataSetStatus> StatusAsync(uint dataSetId, CancellationToken cancellationToken)
        {
            _statusAsked.Enqueue(dataSetId);
            return Inner.StatusAsync(dataSetId, cancellationToken);
        }
    }

    // ------------------------------------------------------------ the length that is reported

    [Theory(Timeout = 15_000)]
    [InlineData("one past the largest", null)]
    [InlineData("a word", null)]
    [InlineData("nothing in it", null)]
    [InlineData("not there", null)]
    [InlineData("the largest", uint.MaxValue)]
    [InlineData("nought", 0u)]
    public async Task The_length_an_open_reports_is_itself_or_not_given_and_the_grant_stands(string shape, uint? expected)
    {
        var grant = SecsItem.B(0);

        await using var pair = DataSetPair.Start(answer: _ => new SecsMessage(13, 6, replyExpected: false)
        {
            Item = shape switch
            {
                "one past the largest" => SecsItem.L(grant, SecsItem.U8(PastAnyU4)),
                "a word" => SecsItem.L(grant, SecsItem.A("ten")),
                "nothing in it" => SecsItem.L(grant, SecsItem.U4()),
                "not there" => SecsItem.L(grant),
                "the largest" => SecsItem.L(grant, SecsItem.U8(uint.MaxValue)),
                _ => SecsItem.L(grant, SecsItem.U1(0)),
            },
        });

        await pair.OpenAsync();

        var opening = await pair.Host.OpenAsync(41, DataSetOpenMode.Request, cancellationToken: TestContext.Current.CancellationToken);

        // The grant is the answer and the length is reported beside it. It used to be 4294967295 or
        // nought, and nought is a data set there would have been no reason to fetch.
        Assert.True(opening.IsGranted);
        Assert.Equal(expected, opening.Length);
        Assert.Equal(expected is { } length ? $"Ok, {length} long" : "Ok, no length given", opening.ToString());
    }

    [Theory(Timeout = 15_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_store_that_does_not_know_a_length_sends_none(bool known)
    {
        await using var pair = DataSetPair.Start(new UnmeasuredStore(known ? 9u : null));
        await pair.OpenAsync();

        using var primary = new SecsMessage(13, 5, replyExpected: true) { Item = SecsItem.U4(41) };
        using var reply = await pair.HostLink.SendAsync(primary, TestContext.Current.CancellationToken);

        Assert.Equal(known ? SecsItem.U4(9) : SecsItem.U4(), reply.Item![1]);
    }

    /// <summary>A store that grants every open with one length, or with none.</summary>
    private sealed class UnmeasuredStore(uint? length) : IDataSetStore
    {
        private readonly DataSetInMemoryStore _inner = new();

        public ValueTask<DataSetOpening> OpenAsync(DataSetOpenRequest request, CancellationToken cancellationToken)
            => ValueTask.FromResult(new DataSetOpening { Grant = DataSetGrant.Ok, Length = length });

        public ValueTask<DataSetAcknowledgement> SaveAsync(DataSetContent content, CancellationToken cancellationToken)
            => _inner.SaveAsync(content, cancellationToken);

        public ValueTask<DataSetPayload?> LoadAsync(DataSetRequest request, CancellationToken cancellationToken)
            => _inner.LoadAsync(request, cancellationToken);

        public ValueTask<IReadOnlyList<uint>> ListAsync(CancellationToken cancellationToken)
            => _inner.ListAsync(cancellationToken);

        public ValueTask<DataSetAcknowledgement> CloseAsync(uint dataSetId, CancellationToken cancellationToken)
            => _inner.CloseAsync(dataSetId, cancellationToken);

        public ValueTask<DataSetStatus> StatusAsync(uint dataSetId, CancellationToken cancellationToken)
            => _inner.StatusAsync(dataSetId, cancellationToken);
    }
}
