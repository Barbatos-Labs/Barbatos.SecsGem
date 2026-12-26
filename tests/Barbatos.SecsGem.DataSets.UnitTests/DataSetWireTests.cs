// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Catalog;
using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.DataSets.UnitTests;

/// <summary>What each end makes of a body another library wrote, and what this one writes.</summary>
public sealed class DataSetWireTests
{
    private static SecsItem No => SecsItem.Boolean(true);

    // ------------------------------------------------------------------ the catalogue

    [Fact(Timeout = 15_000)]
    public async Task Every_message_is_as_the_catalogue_prints_it()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup
        {
            HostStore = Sets.Store(Sets.Of("P", "p", DataSetKind.ProcessProgram), Sets.Of("F", "f", DataSetKind.FormattedProcessProgram)),
            MachineStore = Sets.Store(Sets.Of("A", "abc"), Sets.Of("Q", "q", DataSetKind.ProcessProgram), Sets.Of("G", "g", DataSetKind.FormattedProcessProgram)),
        });

        Assert.True((await pair.Host.ReceiveAsync("A", cancellationToken: token)).IsAccepted);
        Assert.Equal(DataSetAcknowledgement.Accepted, await pair.Machine.OfferAsync("A", token));
        await pair.Host.OfferProgramAsync("P", DataSetKind.ProcessProgram, token);
        await pair.Host.OfferProgramAsync("F", DataSetKind.FormattedProcessProgram, token);
        await pair.Host.RequestProgramAsync("Q", DataSetKind.ProcessProgram, token);
        await pair.Host.RequestProgramAsync("G", DataSetKind.FormattedProcessProgram, token);
        await DataSetPair.WaitUntilAsync(() => pair.MachineReceived.Count == 2 && pair.Received.Count == 1, "everything to arrive");
        await pair.Host.ResetAsync(token);

        Assert.Empty(pair.Witness.Mismatches);
        Assert.Empty(pair.Witness.NeverFilled);
        Assert.Empty(pair.Witness.EmptyInAnotherFormat);

        (byte, byte)[] all = [.. DataSetPeer.HandledMessages.SelectMany(static one => new[] { (one.Stream, one.Function), (one.Stream, (byte)(one.Function + 1)) })];

        Assert.Equal(all.Order(), pair.Witness.Seen.Select(static one => (one.Stream, one.Function)).Distinct().Order());
        Assert.All(all, static one => Assert.True(SecsCatalog.TryGetMessage(one.Item1, one.Item2, out var row) && row!.IsConfirmed));
    }

    [Fact]
    public void The_codes_are_the_items_own()
    {
        Check<DataSetAcknowledgement>("ACKC13", DataSetAcknowledgement.Other);
        Check<LargeProcessProgramAcknowledgement>("ACKC7", LargeProcessProgramAcknowledgement.Other);
        Check<DataSetRecordType>("RTYPE", null);
        Check<DataTableCommand>("TBLCMD", null);

        static void Check<T>(string item, T? firstReserved)
            where T : struct, Enum
        {
            Assert.True(SecsCatalog.TryGetDataItem(item, out var defined));

            string[] printed = [.. defined!.Codes.Select(static code => code.Value.Split('-')[0])];
            string[] ours = [.. Enum.GetValues<T>().Select(static code => Convert.ToByte(code, null).ToString())];

            Assert.Equal(printed, ours);
            Assert.True(firstReserved is null || defined.Codes[^1].Meaning == "Reserved", item);
        }
    }

    // ------------------------------------------------------------------ requests

    public static TheoryData<string, SecsItem?, byte> UnreadableOpens => new()
    {
        { "nothing", null, 7 },
        { "a field short", SecsItem.L(SecsItem.U4(1), SecsItem.A("A")), 7 },
        { "a handle that is no number", SecsItem.L(SecsItem.A("1"), SecsItem.A("A"), SecsItem.U4(0)), 7 },
        { "a handle nobody gave", SecsItem.L(SecsItem.U4(), SecsItem.A("A"), SecsItem.U4(0)), 7 },
        { "a name that is no text", SecsItem.L(SecsItem.U4(1), No, SecsItem.U4(0)), 2 },
        { "a checkpoint nobody gave", SecsItem.L(SecsItem.U4(1), SecsItem.A("A"), SecsItem.U4()), 3 },
        { "a checkpoint below nought", SecsItem.L(SecsItem.U4(1), SecsItem.A("A"), SecsItem.I4(-1)), 3 },
        { "a checkpoint past U4", SecsItem.L(SecsItem.U4(1), SecsItem.A("A"), SecsItem.U8(1UL << 32)), 3 },
    };

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(UnreadableOpens))]
    public async Task An_open_nobody_can_read_is_refused(string what, SecsItem? body, byte code)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenWithAsync(Sets.Of("A", "a"));

        using var reply = await pair.SendAsync(13, 3, body, token);

        Assert.True(reply.Item![2].FirstValue<byte>() == code, $"{what}: {reply.Item[2].FirstValue<byte>()}");
        Assert.Single(pair.MachineLog.From(LogLevel.Warning));

        // A handle nobody could read is nobody's, and an empty number says so.
        Assert.Equal(SecsFormat.U4, reply.Item[0].Format);
        Assert.Equal(code == 7 ? 0 : 1, reply.Item[0].Count);
        Assert.DoesNotContain(pair.Witness.Mismatches, static line => line.StartsWith("S13F4", StringComparison.Ordinal));

        // Nothing was opened under the handle.
        using var read = await pair.SendAsync(13, 5, SecsItem.L(SecsItem.U4(1), SecsItem.U4(1)), token);
        Assert.Equal(6, read.Item![1].FirstValue<byte>());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_handle_is_any_number_and_comes_back_in_its_own_format()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup
        {
            MachineStore = Sets.Store(Sets.Of("A", "a")),
            MachineOptions = new DataSetOptions { MaximumOpenPerDataSet = 20 },
        });

        Func<SecsItem>[] handles =
        [
            static () => SecsItem.U1(200), static () => SecsItem.U2(60_000), static () => SecsItem.U4(4_000_000_000), static () => SecsItem.U8(ulong.MaxValue),
            static () => SecsItem.I1(-5), static () => SecsItem.I2(-300), static () => SecsItem.I4(-70_000), static () => SecsItem.I8(long.MinValue),
        ];

        foreach (var handle in handles)
        {
            using var opened = await pair.SendAsync(13, 3, SecsItem.L(handle(), SecsItem.A("A"), SecsItem.U4(0)), token);
            using var again = await pair.SendAsync(13, 3, SecsItem.L(handle(), SecsItem.A("A"), SecsItem.U4(0)), token);

            Assert.Equal(handle(), opened.Item![0]);
            Assert.Equal(0, opened.Item[2].FirstValue<byte>());
            Assert.Equal(9, again.Item![2].FirstValue<byte>());
        }

        foreach (var handle in handles)
        {
            using var read = await pair.SendAsync(13, 5, SecsItem.L(handle(), SecsItem.U4(10)), token);
            using var closed = await pair.SendAsync(13, 7, SecsItem.L(handle()), token);

            Assert.Equal(handle(), read.Item![0]);
            Assert.Equal(0, read.Item[1].FirstValue<byte>());
            Assert.Equal(handle(), closed.Item![0]);
            Assert.Equal(0, closed.Item[1].FirstValue<byte>());
        }

        // The same number in another format is the same handle.
        using var first = await pair.SendAsync(13, 3, SecsItem.L(SecsItem.U1(1), SecsItem.A("A"), SecsItem.U4(0)), token);
        using var second = await pair.SendAsync(13, 3, SecsItem.L(SecsItem.I8(1), SecsItem.A("A"), SecsItem.U4(0)), token);
        Assert.Equal(9, second.Item![2].FirstValue<byte>());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_read_or_a_close_nobody_can_read_is_refused()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenWithAsync(Sets.Of("A", "abc"));

        using var opened = await pair.SendAsync(13, 3, SecsItem.L(SecsItem.U4(1), SecsItem.A("A"), SecsItem.U4(1)), token);

        foreach (var (body, code) in new (SecsItem?, byte)[]
        {
            (null, 6),
            (SecsItem.L(SecsItem.U4(1)), 6),
            (SecsItem.L(SecsItem.A("1"), SecsItem.U4(1)), 6),
            (SecsItem.L(SecsItem.U4(2), SecsItem.U4(1)), 6),
            (SecsItem.L(SecsItem.U4(1), No), 7),
            (SecsItem.L(SecsItem.U4(1), SecsItem.I4(-1)), 7),
            (SecsItem.L(SecsItem.U4(1), SecsItem.U4(0)), 7),
        })
        {
            using var read = await pair.SendAsync(13, 5, body, token);

            Assert.Equal(code, read.Item![1].FirstValue<byte>());
            Assert.Equal(0, read.Item[3].Count);
            Assert.Equal(code == 7 ? 1u : 0u, read.Item[2].FirstValue<uint>());
        }

        foreach (var body in new[] { null, SecsItem.L(), SecsItem.L(No), SecsItem.L(SecsItem.U4(2)) })
        {
            using var close = await pair.SendAsync(13, 7, body, token);
            Assert.Equal(6, close.Item![1].FirstValue<byte>());
        }

        // None of that moved the reader on. A length no U4 holds is only a large one.
        using var rest = await pair.SendAsync(13, 5, SecsItem.L(SecsItem.U4(1), SecsItem.U8(1UL << 32)), token);
        Assert.Equal("bc"u8.ToArray(), rest.Item![3][0].GetMemory<byte>().ToArray());

        // The handle by itself is a close as well.
        using var bare = await pair.SendAsync(13, 7, SecsItem.U4(1), token);
        Assert.Equal(0, bare.Item![1].FirstValue<byte>());
    }

    [Fact(Timeout = 15_000)]
    public async Task An_offer_is_read_with_its_list_and_without()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup { HostStore = Sets.Store(Sets.Of("A", "a", DataSetKind.ProcessProgram)) });

        foreach (var (stream, function) in new (byte, byte)[] { (13, 1), (7, 37), (7, 39) })
        {
            foreach (var body in new[] { SecsItem.A("A"), SecsItem.L(SecsItem.A("A")) })
            {
                var before = pair.MachineReceived.Count;
                using var reply = await pair.SendAsync(stream, function, body, token);

                Assert.Equal(0, Code(reply));
                await DataSetPair.WaitUntilAsync(() => pair.MachineReceived.Count > before, "it to arrive");
            }

            foreach (var body in new[] { null, No, SecsItem.L(), SecsItem.L(SecsItem.A("A"), SecsItem.A("B")), SecsItem.U4(1) })
            {
                using var reply = await pair.SendAsync(stream, function, body, token);

                Assert.Equal(stream == 13 ? 2 : 4, Code(reply));
            }
        }

        foreach (var function in new byte[] { 41, 43 })
        {
            using var reply = await pair.SendAsync(7, function, No, token);
            Assert.Equal(4, Code(reply));
        }

        Assert.Equal(6, pair.MachineReceived.Count);
        Assert.Equal(17, pair.MachineLog.From(LogLevel.Warning).Count);

        static byte Code(SecsMessage reply) => (reply.S == 13 ? reply.Item![1] : reply.Item!).FirstValue<byte>();
    }

    [Fact(Timeout = 15_000)]
    public async Task Without_a_reply_to_go_in_nothing_is_read()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup
        {
            HostStore = Sets.Store(Sets.Of("B", "b")),
            MachineStore = Sets.Store(Sets.Of("A", "abc")),
        });

        using var opened = await pair.SendAsync(13, 3, SecsItem.L(SecsItem.U4(1), SecsItem.A("A"), SecsItem.U4(0)), token);

        await PostAsync(3, SecsItem.L(SecsItem.U4(2), SecsItem.A("A"), SecsItem.U4(0)));
        await PostAsync(5, SecsItem.L(SecsItem.U4(1), SecsItem.U4(1)));

        using var read = await pair.SendAsync(13, 5, SecsItem.L(SecsItem.U4(1), SecsItem.U4(1)), token);
        Assert.Equal("a"u8.ToArray(), read.Item![3][0].GetMemory<byte>().ToArray());

        using var never = await pair.SendAsync(13, 5, SecsItem.L(SecsItem.U4(2), SecsItem.U4(1)), token);
        Assert.Equal(6, never.Item![1].FirstValue<byte>());

        // A close and an offer mean something without an answer.
        await PostAsync(7, SecsItem.L(SecsItem.U4(1)));
        await PostAsync(1, SecsItem.L(SecsItem.A("B")));
        await DataSetPair.WaitUntilAsync(() => !pair.Closed.IsEmpty && !pair.MachineReceived.IsEmpty, "both to be done");
        Assert.True(pair.MachineReceived.First().IsSaved);

        async Task PostAsync(byte function, SecsItem body)
        {
            using var message = new SecsMessage(13, function, replyExpected: false) { Item = body };
            await pair.HostLink.PostAsync(message, token);
        }
    }

    // ------------------------------------------------------------------ replies

    public static TheoryData<string, SecsItem?> UnreadableOpened => new()
    {
        { "nothing", null },
        { "a field short", SecsItem.L(SecsItem.U4(1), SecsItem.A("A"), SecsItem.B(0), SecsItem.U1(0)) },
        { "a code that is no code", SecsItem.L(SecsItem.U4(1), SecsItem.A("A"), SecsItem.A("0"), SecsItem.U1(0), SecsItem.U4(1)) },
        { "a code nobody gave", SecsItem.L(SecsItem.U4(1), SecsItem.A("A"), SecsItem.B(), SecsItem.U1(0), SecsItem.U4(1)) },
        { "another handle", SecsItem.L(SecsItem.U4(2), SecsItem.A("A"), SecsItem.B(0), SecsItem.U1(0), SecsItem.U4(1)) },
        { "no handle", SecsItem.L(SecsItem.U4(), SecsItem.A("A"), SecsItem.B(0), SecsItem.U1(0), SecsItem.U4(1)) },
        { "another name", SecsItem.L(SecsItem.U4(1), SecsItem.A("B"), SecsItem.B(0), SecsItem.U1(0), SecsItem.U4(1)) },
        { "a name that is no text", SecsItem.L(SecsItem.U4(1), No, SecsItem.B(0), SecsItem.U1(0), SecsItem.U4(1)) },
        { "a record type that is none", SecsItem.L(SecsItem.U4(1), SecsItem.A("A"), SecsItem.B(0), SecsItem.U1(2), SecsItem.U4(1)) },
        { "a record length below nought", SecsItem.L(SecsItem.U4(1), SecsItem.A("A"), SecsItem.B(0), SecsItem.U1(0), SecsItem.I4(-1)) },
    };

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(UnreadableOpened))]
    public async Task An_opening_nobody_can_read_throws(string what, SecsItem? body)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup { Script = (_, _) => body });

        var thrown = await Record.ExceptionAsync(async () => await pair.Host.OpenAsync("A", cancellationToken: token));

        Assert.True(thrown is SecsException, what);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_refusal_needs_to_be_about_nothing()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup
        {
            Script = static (function, _) => function switch
            {
                1 => SecsItem.B(1),
                3 => SecsItem.L(SecsItem.U4(), SecsItem.A(""), SecsItem.U1(63), SecsItem.U1(), SecsItem.U4()),
                37 => SecsItem.U1(6),
                39 => SecsItem.B(63),
                _ => null,
            },
        });

        Assert.Equal(DataSetAcknowledgement.Other, (await pair.Host.OpenAsync("A", cancellationToken: token)).Acknowledgement);
        Assert.Equal(DataSetAcknowledgement.TryLater, await pair.Host.OfferAsync("A", token));
        Assert.Equal(LargeProcessProgramAcknowledgement.WillBePerformedLater, await pair.Host.OfferProgramAsync("A", cancellationToken: token));
        Assert.Equal(LargeProcessProgramAcknowledgement.Other, await pair.Host.OfferProgramAsync("A", DataSetKind.FormattedProcessProgram, token));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.RequestProgramAsync("A", cancellationToken: token));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_answer_to_an_offer_is_about_the_offer()
    {
        var token = TestContext.Current.CancellationToken;
        SecsItem? body = null;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup { Script = (_, _) => body });

        body = SecsItem.L(SecsItem.A("A  "), SecsItem.B(0));
        Assert.Equal(DataSetAcknowledgement.Accepted, await pair.Host.OfferAsync("A", token));

        body = SecsItem.L(SecsItem.A("B"), SecsItem.B(0));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.OfferAsync("A", token));

        body = SecsItem.L(SecsItem.A("B"), SecsItem.B(1));
        Assert.Equal(DataSetAcknowledgement.TryLater, await pair.Host.OfferAsync("A", token));

        body = SecsItem.L(SecsItem.A("A"), No);
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.OfferAsync("A", token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_machine_may_send_the_last_of_the_data_with_the_end()
    {
        var token = TestContext.Current.CancellationToken;
        var reads = 0;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup
        {
            Script = (function, body) => function switch
            {
                3 => Opened(body!, recordType: 0),
                5 when ++reads == 1 => SecsItem.L(SecsItem.U4(Handle(body!)), SecsItem.B(0), SecsItem.U4(77), SecsItem.L(SecsItem.A("a\u00FFb"), SecsItem.B(1))),
                5 => SecsItem.L(SecsItem.U4(Handle(body!)), SecsItem.B(8), SecsItem.U4(), SecsItem.L(SecsItem.B(2, 3))),
                _ => SecsItem.L(SecsItem.U4(Handle(body!)), SecsItem.B(6)),
            },
        });

        var result = await pair.Host.ReceiveAsync("A", cancellationToken: token);

        Assert.True(result.IsAccepted);
        Assert.Equal([(byte)'a', 0xFF, (byte)'b', 1, 2, 3], result.DataSet.Content.Bytes());
        Assert.Equal(2, reads);
        Assert.Empty(pair.HostLog.From(LogLevel.Warning));
    }

    public static TheoryData<string, SecsItem?> UnreadableReads => new()
    {
        { "nothing", null },
        { "a field short", SecsItem.L(SecsItem.U4(1), SecsItem.B(0), SecsItem.U4(1)) },
        { "a code that is no code", SecsItem.L(SecsItem.U4(1), SecsItem.A("8"), SecsItem.U4(1), SecsItem.L(SecsItem.B(1))) },
        { "another handle", SecsItem.L(SecsItem.U4(2), SecsItem.B(8), SecsItem.U4(1), SecsItem.L(SecsItem.B(1))) },
        { "data outside a list", SecsItem.L(SecsItem.U4(1), SecsItem.B(8), SecsItem.U4(1), SecsItem.B(1)) },
        { "data that is numbers", SecsItem.L(SecsItem.U4(1), SecsItem.B(8), SecsItem.U4(1), SecsItem.L(SecsItem.B(1), SecsItem.U4(1))) },
        { "nothing, and not the end", SecsItem.L(SecsItem.U4(1), SecsItem.B(0), SecsItem.U4(1), SecsItem.L()) },
        { "more than this end takes", SecsItem.L(SecsItem.U4(1), SecsItem.B(8), SecsItem.U4(1), SecsItem.L(SecsItem.B(1, 2, 3, 4, 5))) },
    };

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(UnreadableReads))]
    public async Task A_read_that_cannot_go_on_throws_and_closes(string what, SecsItem? answer)
    {
        var token = TestContext.Current.CancellationToken;
        var closed = 0;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup
        {
            HostOptions = new DataSetOptions { MaximumLength = 4 },
            Script = (function, body) =>
            {
                switch (function)
                {
                    case 3:
                        return Opened(body!, recordType: 0);
                    case 5:
                        return answer;
                    default:
                        closed++;
                        return SecsItem.L(SecsItem.U4(Handle(body!)), SecsItem.B(0));
                }
            },
        });

        var thrown = await Record.ExceptionAsync(async () => await pair.Host.ReceiveAsync("A", cancellationToken: token));

        Assert.True(thrown is SecsException, what);
        Assert.Equal(1, closed);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_read_that_is_refused_ends_it_and_one_that_has_to_wait_does_not()
    {
        var token = TestContext.Current.CancellationToken;
        byte code = 1;
        var reads = 0;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup
        {
            Script = (function, body) => function switch
            {
                3 => Opened(body!, recordType: 1),
                5 when ++reads < 3 => SecsItem.L(SecsItem.U4(), SecsItem.B(code), SecsItem.U4(), SecsItem.L()),
                5 => SecsItem.L(SecsItem.U4(Handle(body!)), SecsItem.B(8), SecsItem.U4(1), SecsItem.L(SecsItem.B())),
                _ => SecsItem.L(SecsItem.U4(Handle(body!)), SecsItem.B(0)),
            },
        });

        var receiving = pair.Host.ReceiveAsync("A", cancellationToken: token).AsTask();

        await DataSetPair.WaitUntilAsync(
            () =>
            {
                pair.Clock.Advance(TimeSpan.FromSeconds(1));
                return receiving.IsCompleted;
            },
            "the data set");

        // One record with nothing in it is a record.
        Assert.Equal(1, (await receiving).DataSet!.Content.RecordCount);

        (code, reads) = (7, 0);
        Assert.Equal(DataSetAcknowledgement.CannotContinue, (await pair.Host.ReceiveAsync("A", cancellationToken: token)).Acknowledgement);
        Assert.Equal(1, reads);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_close_that_fails_is_logged_and_does_not_throw()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenAsync(new DataSetPair.Setup
        {
            Script = static (function, body) => function switch
            {
                3 => Opened(body!, recordType: 0),
                5 => SecsItem.L(SecsItem.U4(Handle(body!)), SecsItem.B(8), SecsItem.U4(0), SecsItem.L()),
                _ => null,
            },
        });

        Assert.True((await pair.Host.ReceiveAsync("A", cancellationToken: token)).IsAccepted);
        Assert.Single(pair.HostLog.From(LogLevel.Warning));

        var reader = (await pair.Host.OpenAsync("A", cancellationToken: token)).Reader!;
        await Assert.ThrowsAsync<SecsException>(async () => await reader.CloseAsync(token));
    }

    [Fact(Timeout = 15_000)]
    public async Task Null_arguments_throw()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await DataSetPair.OpenAsync();

        Assert.Throws<ArgumentNullException>("connection", static () => new DataSetPeer(null!, new DataSetInMemoryStore()));
        Assert.Throws<ArgumentNullException>("store", () => new DataSetPeer(pair.HostLink, null!));
        Assert.Throws<ArgumentNullException>("connection", static () => new DataTablePeer(null!));
        await Assert.ThrowsAsync<ArgumentNullException>("name", async () => await pair.Host.ReceiveAsync(null!, cancellationToken: token));
        await Assert.ThrowsAsync<ArgumentNullException>("name", async () => await pair.Host.OpenAsync(null!, cancellationToken: token));
        await Assert.ThrowsAsync<ArgumentNullException>("name", async () => await pair.Host.OfferAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>("name", async () => await pair.Host.OfferProgramAsync(null!, cancellationToken: token));
        await Assert.ThrowsAsync<ArgumentNullException>("transaction", async () => await pair.Host.HandleAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>("transaction", async () => await pair.HostTables.HandleAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>("transfer", async () => await pair.HostTables.SendAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>("request", async () => await pair.HostTables.RequestAsync(null!, static _ => { }, token));
        Assert.Equal(0, pair.Asked);
    }

    private static uint Handle(SecsItem request) => request[0].FirstValue<uint>();

    private static SecsItem Opened(SecsItem request, byte recordType)
        => SecsItem.L(SecsItem.U4(Handle(request)), SecsItem.A(request[1].GetString()), SecsItem.B(0), SecsItem.U1(recordType), SecsItem.U4(0));
}
