// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>
/// A number is read as itself or not at all, at both ends of a GEM conversation.
/// </summary>
/// <remarks>
/// <para>
/// <strong>A clamp keeps order and loses identity.</strong> Every site here clamped a number onto
/// 4294967295 or onto <see cref="int.MaxValue"/>, and the question that sorted them is whether this
/// end <em>matches</em> the number or only <em>orders</em> it. A <c>SPID</c>, a correlation
/// <c>DATAID</c>, a trace's <c>TRID</c> and <c>SMPLN</c> are matched, so a clamped one is another
/// number: the row refuses with the code it already has for a body it cannot read. A length is
/// ordered against a store's room, and one larger than any room a store can be told about is
/// <c>NoSpace</c> without asking - clamped, it was a smaller length, and a store whose limit is the
/// maximum granted it. A name-list echoes the identifier it was asked about as itself, a
/// <c>U8</c> where no <c>U4</c> holds it.
/// </para>
/// <para>
/// <strong>The host's primaries are refused and raised to nobody</strong> when a number cannot be
/// read, because their arguments hold numbers and nought is a real one: a handler that set its own
/// answer acted on a <c>DATAID</c> the machine never sent. And a reply list with an entry this end
/// cannot read throws, chapter 101's S2F62 precedent, because a shorter list is a different answer.
/// </para>
/// <para>
/// <strong>No test here could fail before this chapter</strong>, because nothing had ever sent a
/// number wider than its row's format - a real <see cref="GemEquipment"/> and a real
/// <see cref="GemHost"/> cannot. Every primary is written by hand.
/// </para>
/// </remarks>
public class GemNumberTests
{
    private const ulong PastAnyU4 = (ulong)uint.MaxValue + 7;

    private const ulong PastAnyInt = (ulong)int.MaxValue + 1;

    private static void Model(GemEquipmentModelBuilder builder) => GemLink.DefaultModel(builder);

    // ----------------------------------------------------------------- the equipment: SPID

    [Fact(Timeout = 15_000)]
    public async Task A_service_program_inquire_for_a_SPID_no_U4_holds_is_refused_and_the_send_after_it_files_nothing()
    {
        var store = new GemInMemoryServiceProgramStore();

        await using var link = GemLink.Start(servicePrograms: store);
        await link.OpenAsync();

        using (var refused = await link.RequestAsync(Inquire(SecsItem.U8(PastAnyU4), SecsItem.U4(4u))))
        {
            Assert.Equal((byte)GemGrant.DuplicateOrInvalid, refused.Item!.FirstValueOrDefault<byte>());
        }

        using (var sent = await link.RequestAsync(new SecsMessage(2, 3, replyExpected: true) { Item = SecsItem.A("TEXT") }))
        {
            Assert.Equal((byte)GemServiceProgramAcknowledgement.Error, sent.Item!.FirstValueOrDefault<byte>());
        }

        // Clamped, the inquire was granted for 4294967295 and the text was filed there.
        Assert.Empty(await store.ListAsync(TestContext.Current.CancellationToken));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_inquire_this_end_cannot_read_takes_back_the_grant_an_earlier_one_was_given()
    {
        var store = new GemInMemoryServiceProgramStore();

        await using var link = GemLink.Start(servicePrograms: store);
        await link.OpenAsync();

        using (var granted = await link.RequestAsync(Inquire(SecsItem.U4(5u), SecsItem.U4(4u))))
        {
            Assert.Equal((byte)GemGrant.Accepted, granted.Item!.FirstValueOrDefault<byte>());
        }

        // The send after this answers THIS inquire, which was refused. It used to leave program 5
        // granted, so the text below was stored as program 5 - a program the host had not named.
        using (var refused = await link.RequestAsync(Inquire(SecsItem.A("five"), SecsItem.U4(4u))))
        {
            Assert.Equal((byte)GemGrant.DuplicateOrInvalid, refused.Item!.FirstValueOrDefault<byte>());
        }

        using (var sent = await link.RequestAsync(new SecsMessage(2, 3, replyExpected: true) { Item = SecsItem.A("TEXT") }))
        {
            Assert.Equal((byte)GemServiceProgramAcknowledgement.Error, sent.Item!.FirstValueOrDefault<byte>());
        }

        Assert.Null(await store.LoadAsync(5u, TestContext.Current.CancellationToken));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_service_program_length_no_int_holds_is_no_space_even_for_a_store_whose_limit_is_the_largest_int()
    {
        var store = new GemInMemoryServiceProgramStore { MaxLength = int.MaxValue };

        await using var link = GemLink.Start(servicePrograms: store);
        await link.OpenAsync();

        using (var past = await link.RequestAsync(Inquire(SecsItem.U4(6u), SecsItem.U8(PastAnyInt))))
        {
            Assert.Equal((byte)GemGrant.NoSpace, past.Item!.FirstValueOrDefault<byte>());
        }

        // The boundary is the store's to judge, and it holds exactly that many.
        using var at = await link.RequestAsync(Inquire(SecsItem.U4(6u), SecsItem.U4((uint)int.MaxValue)));

        Assert.Equal((byte)GemGrant.Accepted, at.Item!.FirstValueOrDefault<byte>());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_SPID_no_U4_holds_fetches_runs_and_reads_nothing_where_it_used_to_reach_program_4294967295()
    {
        var token = TestContext.Current.CancellationToken;
        List<uint> ran = [];
        var store = new GemInMemoryServiceProgramStore
        {
            Run = (id, _) =>
            {
                ran.Add(id);
                return "RESULTS";
            },
        };

        Assert.Equal(GemServiceProgramAcknowledgement.Accepted, await store.SaveAsync(uint.MaxValue, "PROGRAM", token));
        Assert.Equal(GemServiceProgramAcknowledgement.Accepted, await store.RunAsync(uint.MaxValue, token));
        ran.Clear();

        await using var link = GemLink.Start(servicePrograms: store);
        await link.OpenAsync();

        using (var program = await link.RequestAsync(new SecsMessage(2, 5, replyExpected: true) { Item = SecsItem.U8(PastAnyU4) }))
        {
            Assert.Equal(string.Empty, program.Item!.GetString());
        }

        using (var run = await link.RequestAsync(new SecsMessage(2, 7, replyExpected: true) { Item = SecsItem.U8(PastAnyU4) }))
        {
            Assert.Equal((byte)GemServiceProgramAcknowledgement.Error, run.Item!.FirstValueOrDefault<byte>());
        }

        using (var results = await link.RequestAsync(new SecsMessage(2, 9, replyExpected: true) { Item = SecsItem.U8(PastAnyU4) }))
        {
            Assert.Equal(string.Empty, results.Item!.GetString());
        }

        Assert.Empty(ran);

        // And the program at the boundary is still reached by its own number.
        using var own = await link.RequestAsync(new SecsMessage(2, 5, replyExpected: true) { Item = SecsItem.U4(uint.MaxValue) });

        Assert.Equal("PROGRAM", own.Item!.GetString());
    }

    // ----------------------------------------------------------------- the equipment: S2F39

    [Fact(Timeout = 15_000)]
    public async Task A_multi_block_inquire_reads_its_DATAID_as_itself_and_refuses_a_length_past_any_U4_without_asking()
    {
        await using var link = GemLink.Start();
        await link.OpenAsync();

        List<(uint DataId, uint Length)> asked = [];
        link.Equipment.AnswerMultiBlockInquiry = (dataId, length) =>
        {
            asked.Add((dataId, length));
            return GemGrant.Accepted;
        };

        using (var wideId = await link.RequestAsync(MultiBlock(SecsItem.U8(PastAnyU4), SecsItem.U4(100u))))
        {
            Assert.Equal((byte)GemGrant.DuplicateOrInvalid, wideId.Item!.FirstValueOrDefault<byte>());
        }

        using (var wideLength = await link.RequestAsync(MultiBlock(SecsItem.U4(1u), SecsItem.U8(PastAnyU4))))
        {
            // The default grants everything, so a clamp asked it about 4294967295 and it said yes.
            Assert.Equal((byte)GemGrant.NoSpace, wideLength.Item!.FirstValueOrDefault<byte>());
        }

        Assert.Empty(asked);

        using var boundary = await link.RequestAsync(MultiBlock(SecsItem.U4(uint.MaxValue), SecsItem.U4(uint.MaxValue)));

        Assert.Equal((byte)GemGrant.Accepted, boundary.Item!.FirstValueOrDefault<byte>());
        Assert.Equal((uint.MaxValue, uint.MaxValue), Assert.Single(asked));
    }

    // ----------------------------------------------------------------- the equipment: stream 7

    [Fact(Timeout = 15_000)]
    public async Task A_process_program_length_no_int_holds_is_no_space_for_a_store_whose_limit_is_the_largest_int()
    {
        await using var link = GemLink.Start(programs: new GemInMemoryProcessProgramStore { MaxBodyLength = int.MaxValue });
        await link.OpenAsync();

        using (var past = await link.RequestAsync(ProgramInquire(1, "RECIPE", SecsItem.U8(PastAnyInt))))
        {
            Assert.Equal((byte)GemProcessProgramGrant.NoSpace, past.Item!.FirstValueOrDefault<byte>());
        }

        using var at = await link.RequestAsync(ProgramInquire(1, "RECIPE", SecsItem.U4((uint)int.MaxValue)));

        Assert.Equal((byte)GemProcessProgramGrant.Ok, at.Item!.FirstValueOrDefault<byte>());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_matrix_length_no_int_holds_is_no_space_for_a_store_whose_limit_is_the_largest_int()
    {
        await using var link = GemLink.Start(matrices: new GemInMemoryProcessProgramMatrixStore { MaxBodyLength = int.MaxValue });
        await link.OpenAsync();

        using (var past = await link.RequestAsync(ProgramInquire(13, "MATRIX", SecsItem.U8(PastAnyInt))))
        {
            Assert.Equal((byte)GemProcessProgramGrant.NoSpace, past.Item!.FirstValueOrDefault<byte>());
        }

        using var at = await link.RequestAsync(ProgramInquire(13, "MATRIX", SecsItem.U4((uint)int.MaxValue)));

        Assert.Equal((byte)GemProcessProgramGrant.Ok, at.Item!.FirstValueOrDefault<byte>());
    }

    // ----------------------------------------------------------------- the equipment: name-lists

    [Theory(Timeout = 15_000)]
    [InlineData(1, 11)]
    [InlineData(1, 21)]
    [InlineData(1, 23)]
    [InlineData(2, 29)]
    public async Task A_name_list_echoes_an_identifier_no_U4_holds_as_itself(byte stream, byte function)
    {
        _ = TestContext.Current.CancellationToken;

        await using var link = GemLink.Start();
        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(stream, function, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U8(PastAnyU4), SecsItem.U4(uint.MaxValue)),
        });

        Assert.Equal(2, reply.Item!.Count);

        // A U8 where no U4 holds it, and the name of an identifier this machine has not got.
        // Clamped, the first entry echoed 4294967295 - the second entry's identifier, which the
        // host asked about separately.
        var wide = reply.Item[0][0];
        Assert.Equal(SecsFormat.U8, wide.Format);
        Assert.Equal(PastAnyU4, wide.FirstValueOrDefault<ulong>());
        Assert.Equal(string.Empty, reply.Item[0][1].GetString());

        // And the narrowest format that holds it everywhere else, which is still a U4.
        var boundary = reply.Item[1][0];
        Assert.Equal(SecsFormat.U4, boundary.Format);
        Assert.Equal(uint.MaxValue, boundary.FirstValueOrDefault<uint>());
    }

    // ----------------------------------------------------------------- the host: replies

    [Fact(Timeout = 15_000)]
    public async Task A_notification_report_reply_with_an_RPTID_this_host_cannot_read_is_not_an_answer()
    {
        var reports = SecsItem.L(SecsItem.U4(5_000u), SecsItem.U8(PastAnyU4));

        await using var pair = GemPair.Start(
            Model,
            answerEquipment: transaction => transaction.Message is { S: 6, F: 27 }
                ? new SecsMessage(6, 28, replyExpected: false) { Item = SecsItem.L(SecsItem.U4(1_000u), reports) }
                : null);

        await pair.OpenAsync();

        // Clamped, this was [5000, 4294967295]: a report nobody linked.
        await Assert.ThrowsAsync<SecsException>(
            () => GemPair.SentAsync(pair.Host.RequestNotificationReportsAsync(1_000, GemPair.Token)));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_notification_report_reply_is_n_reports_or_no_answer()
    {
        await using var pair = GemPair.Start(
            Model,
            answerEquipment: transaction => transaction.Message is { S: 6, F: 27 }
                ? new SecsMessage(6, 28, replyExpected: false)
                {
                    Item = SecsItem.L(SecsItem.U4(1_000u), SecsItem.L(SecsItem.U4(uint.MaxValue), SecsItem.A("x"))),
                }
                : null);

        await pair.OpenAsync();

        // Skipped, the entry made this a list of one - a machine with one report linked where it
        // named two.
        await Assert.ThrowsAsync<SecsException>(
            () => GemPair.SentAsync(pair.Host.RequestNotificationReportsAsync(1_000, GemPair.Token)));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_notification_report_at_the_boundary_is_read_as_itself()
    {
        await using var pair = GemPair.Start(
            Model,
            answerEquipment: transaction => transaction.Message is { S: 6, F: 27 }
                ? new SecsMessage(6, 28, replyExpected: false)
                {
                    Item = SecsItem.L(SecsItem.U4(1_000u), SecsItem.L(SecsItem.U8(uint.MaxValue))),
                }
                : null);

        await pair.OpenAsync();

        var reports = await GemPair.SentAsync(pair.Host.RequestNotificationReportsAsync(1_000, GemPair.Token));

        Assert.Equal(uint.MaxValue, Assert.Single(reports));
    }

    [Theory(Timeout = 15_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_service_program_directory_with_a_SPID_this_host_cannot_read_is_not_an_answer(bool wide)
    {
        var entry = wide ? SecsItem.U8(PastAnyU4) : SecsItem.A("seven");

        await using var pair = GemPair.Start(
            Model,
            servicePrograms: new GemInMemoryServiceProgramStore(),
            answerEquipment: transaction => transaction.Message is { S: 2, F: 11 }
                ? new SecsMessage(2, 12, replyExpected: false) { Item = SecsItem.L(SecsItem.U4(1u), entry) }
                : null);

        await pair.OpenAsync();

        // A clamped SPID is one S2F5, S2F7 and S2F9 would then fetch, run and read.
        await Assert.ThrowsAsync<SecsException>(
            () => GemPair.SentAsync(pair.Host.ListServiceProgramsAsync(GemPair.Token)));
    }

    // ----------------------------------------------------------------- the host: primaries

    [Theory(Timeout = 15_000)]
    [InlineData(3)]
    [InlineData(25)]
    public async Task A_bare_event_report_with_a_DATAID_no_U4_holds_is_refused_and_raised_to_nobody(byte function)
    {
        var log = new RecordingLogger<GemHost>();

        await using var pair = GemPair.Start(Model, hostLogger: log);
        await pair.OpenAsync();

        var raised = 0;
        pair.Host.EventReportReceived += (_, _) => raised++;

        using var primary = new SecsMessage(6, function, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U8(PastAnyU4), SecsItem.U4(1_000u)),
        };

        using var reply = await pair.AskHostAsync(primary);

        Assert.Equal(function + 1, reply.F);
        Assert.Equal((byte)GemReportAcknowledgement.Error, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(0, raised);
        Assert.Contains(
            log.From(LogLevel.Warning),
            message => message.Contains($"S6F{function} arrived with a body this host could not read", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_bare_event_report_whose_CEID_is_not_a_number_is_refused_rather_than_raised_as_event_nought()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        var raised = 0;
        pair.Host.EventReportReceived += (_, _) => raised++;

        using var primary = new SecsMessage(6, 3, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U4(1u), SecsItem.A("start")),
        };

        using var reply = await pair.AskHostAsync(primary);

        // Raised as Accepted with CEID nought, which a handler cannot tell from event nought.
        Assert.Equal((byte)GemReportAcknowledgement.Error, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(0, raised);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_bare_event_report_at_the_boundary_is_raised_with_its_own_DATAID()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        GemEventReportEventArgs? seen = null;
        pair.Host.EventReportReceived += (_, e) => seen = e;

        using var primary = new SecsMessage(6, 3, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U8(uint.MaxValue), SecsItem.U8(PastAnyU4)),
        };

        using var reply = await pair.AskHostAsync(primary);

        // A CEID is a ulong here, so one wider than a U4 is still read as itself.
        Assert.Equal((byte)GemReportAcknowledgement.Accepted, reply.Item!.FirstValueOrDefault<byte>());
        Assert.NotNull(seen);
        Assert.Equal(uint.MaxValue, seen!.DataId);
        Assert.Equal(PastAnyU4, seen.EventId);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(11)]
    [InlineData(13)]
    public async Task An_event_report_with_a_DATAID_no_U4_holds_is_refused_and_raised_to_nobody(byte function)
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        var raised = 0;
        pair.Host.EventReportReceived += (_, _) => raised++;

        using var primary = new SecsMessage(6, function, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U8(PastAnyU4), SecsItem.U4(1_000u), SecsItem.L()),
        };

        using var reply = await pair.AskHostAsync(primary);

        Assert.Equal(function + 1, reply.F);
        Assert.Equal((byte)GemReportAcknowledgement.Error, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(0, raised);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_event_report_with_one_report_this_host_cannot_read_is_refused_whole()
    {
        var log = new RecordingLogger<GemHost>();

        await using var pair = GemPair.Start(Model, hostLogger: log);
        await pair.OpenAsync();

        var raised = 0;
        pair.Host.EventReportReceived += (_, _) => raised++;

        using var primary = new SecsMessage(6, 11, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.U4(1u),
                SecsItem.U4(1_000u),
                SecsItem.L(
                    SecsItem.L(SecsItem.U4(5_000u), SecsItem.L(SecsItem.U1(5))),
                    SecsItem.L(SecsItem.A("report"), SecsItem.L()))),
        };

        using var reply = await pair.AskHostAsync(primary);

        // It used to be raised with the one report it could read and acknowledged Accepted, so the
        // machine was told the second had landed when nobody had seen it.
        Assert.Equal((byte)GemReportAcknowledgement.Error, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(0, raised);
        Assert.Contains(
            log.From(LogLevel.Warning),
            message => message.Contains("S6F11 arrived with a body this host could not read", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task Unformatted_data_with_a_DATAID_no_U4_holds_is_refused_and_raised_to_nobody()
    {
        var log = new RecordingLogger<GemHost>();

        await using var pair = GemPair.Start(Model, hostLogger: log);
        await pair.OpenAsync();

        var raised = 0;
        pair.Host.UnformattedDataReceived += (_, _) => raised++;

        using var primary = new SecsMessage(6, 9, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U8(PastAnyU4), SecsItem.B(1, 2, 3)),
        };

        using var reply = await pair.AskHostAsync(primary);

        Assert.Equal((byte)GemReportAcknowledgement.Error, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(0, raised);
        Assert.Contains(
            log.From(LogLevel.Warning),
            message => message.Contains("S6F9 arrived with a body this host could not read", StringComparison.Ordinal));
    }

    [Theory(Timeout = 15_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_multi_block_inquire_the_host_cannot_read_a_number_of_is_no_space_and_raised_to_nobody(bool wideDataId)
    {
        var log = new RecordingLogger<GemHost>();

        await using var pair = GemPair.Start(Model, hostLogger: log);
        await pair.OpenAsync();

        var raised = 0;
        pair.Host.MultiBlockInquired += (_, _) => raised++;

        using var primary = new SecsMessage(6, 5, replyExpected: true)
        {
            Item = wideDataId
                ? SecsItem.L(SecsItem.U8(PastAnyU4), SecsItem.U4(10u))
                : SecsItem.L(SecsItem.U4(1u), SecsItem.A("ten")),
        };

        using var reply = await pair.AskHostAsync(primary);

        // A DATALENGTH that was not a number used to be raised as nought - with the grant left at
        // Ok, because the body was the right shape - so a host granting whatever fits granted it.
        Assert.Equal((byte)GemMultiBlockGrant.NoSpace, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(0, raised);
        Assert.Contains(
            log.From(LogLevel.Warning),
            message => message.Contains("S6F5 arrived with a body this host could not read", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_multi_block_length_past_any_U4_is_no_space_and_the_largest_U4_is_the_handlers_to_judge()
    {
        var log = new RecordingLogger<GemHost>();

        await using var pair = GemPair.Start(Model, hostLogger: log);
        await pair.OpenAsync();

        List<uint> lengths = [];
        pair.Host.MultiBlockInquired += (_, e) => lengths.Add(e.Length);

        using (var past = new SecsMessage(6, 5, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U4(1u), SecsItem.U8(PastAnyU4)),
        })
        {
            using var reply = await pair.AskHostAsync(past);

            Assert.Equal((byte)GemMultiBlockGrant.NoSpace, reply.Item!.FirstValueOrDefault<byte>());
        }

        Assert.Empty(lengths);
        Assert.Contains(
            log.From(LogLevel.Warning),
            message => message.Contains("no U4 holds", StringComparison.Ordinal)
                && message.Contains(PastAnyU4.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal));

        using var at = new SecsMessage(6, 5, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U4(1u), SecsItem.U8(uint.MaxValue)),
        };

        using var granted = await pair.AskHostAsync(at);

        Assert.Equal((byte)GemMultiBlockGrant.Ok, granted.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(uint.MaxValue, Assert.Single(lengths));
    }

    [Theory(Timeout = 15_000)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public async Task Trace_data_the_host_cannot_read_whole_is_refused_and_raised_to_nobody(int broken)
    {
        await using var pair = GemPair.Start(Model, traces: true);
        await pair.OpenAsync();

        var raised = 0;
        pair.Host.TraceDataReceived += (_, _) => raised++;

        SecsItem[] fields =
        [
            SecsItem.U4(1u),
            SecsItem.U4(2u),
            SecsItem.A("2026121700000000"),
            SecsItem.L(SecsItem.U1(5)),
        ];

        // TRID and SMPLN past any U4, and samples that are not a list. The last used to be
        // Accepted with no samples, and the first two raised as trace 4294967295.
        fields[broken] = broken == 3 ? SecsItem.U1(5) : SecsItem.U8(PastAnyU4);

        using var primary = new SecsMessage(6, 1, replyExpected: true) { Item = SecsItem.L(fields) };
        using var reply = await pair.AskHostAsync(primary);

        Assert.Equal(2, reply.F);
        Assert.Equal((byte)GemReportAcknowledgement.Error, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(0, raised);
    }

    [Fact(Timeout = 15_000)]
    public async Task Trace_data_whose_time_will_not_parse_is_still_raised_because_the_arguments_can_say_so()
    {
        await using var pair = GemPair.Start(Model, traces: true);
        await pair.OpenAsync();

        GemTraceDataEventArgs? seen = null;
        pair.Host.TraceDataReceived += (_, e) => seen = e;

        using var primary = new SecsMessage(6, 1, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.U8(uint.MaxValue),
                SecsItem.U4(uint.MaxValue),
                SecsItem.A("not a time"),
                SecsItem.L(SecsItem.U1(5))),
        };

        using var reply = await pair.AskHostAsync(primary);

        Assert.Equal((byte)GemReportAcknowledgement.Accepted, reply.Item!.FirstValueOrDefault<byte>());
        Assert.NotNull(seen);
        Assert.Equal(uint.MaxValue, seen!.TraceId);
        Assert.Equal(uint.MaxValue, seen.SampleNumber);
        Assert.Null(seen.SampledAt);
    }

    // ----------------------------------------------------------------- the host: streams 5 and 10

    [Theory(Timeout = 15_000)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task An_alarm_report_this_host_cannot_read_is_refused_rather_than_raised_as_alarm_nought(int broken)
    {
        var log = new RecordingLogger<GemHost>();

        await using var pair = GemPair.Start(Model, hostLogger: log);
        await pair.OpenAsync();

        var raised = 0;
        pair.Host.AlarmReceived += (_, _) => raised++;

        // An ALCD no byte holds, an ALID that is a word, and a body one item short. Each used to be
        // raised as alarm nought, category nought - a real alarm, cleared - and answered Accepted.
        var body = broken switch
        {
            0 => SecsItem.L(SecsItem.U2(300), SecsItem.U4(7u), SecsItem.A("door")),
            1 => SecsItem.L(SecsItem.B(0x80), SecsItem.A("door"), SecsItem.A("door")),
            _ => SecsItem.L(SecsItem.B(0x80), SecsItem.U4(7u)),
        };

        using var primary = new SecsMessage(5, 1, replyExpected: true) { Item = body };
        using var reply = await pair.AskHostAsync(primary);

        Assert.Equal(2, reply.F);
        Assert.Equal((byte)GemAlarmAcknowledgement.Error, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(0, raised);
        Assert.Contains(
            log.From(LogLevel.Warning),
            message => message.Contains("S5F1 arrived with a body this host could not read", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_alarm_report_at_the_boundary_is_raised_as_itself()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        GemHostAlarmEventArgs? seen = null;
        pair.Host.AlarmReceived += (_, e) => seen = e;

        using var primary = new SecsMessage(5, 1, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U1(255), SecsItem.U8(PastAnyU4), SecsItem.A("door")),
        };

        using var reply = await pair.AskHostAsync(primary);

        // An ALID is a ulong here, so one wider than a U4 is still itself, and an ALCD of 255 is
        // the largest a byte holds.
        Assert.Equal((byte)GemAlarmAcknowledgement.Accepted, reply.Item!.FirstValueOrDefault<byte>());
        Assert.NotNull(seen);
        Assert.Equal(PastAnyU4, seen!.Alarm.Id);
        Assert.Equal((byte)255, seen.Alarm.Code);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task A_terminal_request_this_host_cannot_read_will_not_be_displayed_and_is_raised_to_nobody(int broken)
    {
        var log = new RecordingLogger<GemHost>();

        await using var pair = GemPair.Start(Model, hostLogger: log);
        await pair.OpenAsync();

        var raised = 0;
        pair.Host.TerminalRequestReceived += (_, _) => raised++;

        // A TID no byte holds, a TID that is a word, and a bare text with no TID at all. Each used
        // to be raised as a message from terminal nought, the operator's own console.
        var body = broken switch
        {
            0 => SecsItem.L(SecsItem.U2(256), SecsItem.A("hello")),
            1 => SecsItem.L(SecsItem.A("one"), SecsItem.A("hello")),
            _ => SecsItem.A("hello"),
        };

        using var primary = new SecsMessage(10, 1, replyExpected: true) { Item = body };
        using var reply = await pair.AskHostAsync(primary);

        Assert.Equal(2, reply.F);
        Assert.Equal((byte)GemTerminalAcknowledgement.WillNotDisplay, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(0, raised);
        Assert.Contains(
            log.From(LogLevel.Warning),
            message => message.Contains("S10F1 arrived with a body this host could not read", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_terminal_request_at_the_boundary_is_raised_as_itself()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        GemTerminalRequestEventArgs? seen = null;
        pair.Host.TerminalRequestReceived += (_, e) => seen = e;

        using var primary = new SecsMessage(10, 1, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U2(255), SecsItem.A("hello")),
        };

        using var reply = await pair.AskHostAsync(primary);

        Assert.Equal((byte)GemTerminalAcknowledgement.Accepted, reply.Item!.FirstValueOrDefault<byte>());
        Assert.NotNull(seen);
        Assert.Equal((byte)255, seen!.TerminalId);
        Assert.Equal("hello", seen.Text);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_terminal_not_accessible_this_host_cannot_read_is_logged_and_raised_to_nobody()
    {
        var log = new RecordingLogger<GemHost>();

        await using var pair = GemPair.Start(Model, hostLogger: log);
        await pair.OpenAsync();

        List<byte> seen = [];
        pair.Host.TerminalNotAccessible += (_, e) => seen.Add(e.TerminalId);

        // S10F7 has no reply, so the only record of a refusal is the log - and the reading that
        // follows proves the first was handled rather than still on its way.
        using (var unreadable = new SecsMessage(10, 7, replyExpected: false) { Item = SecsItem.U2(256) })
        {
            await pair.EquipmentLink.PostAsync(unreadable, TestContext.Current.CancellationToken);
        }

        await GemPair.WaitUntilAsync(
            () => log.From(LogLevel.Warning).Any(m => m.Contains("S10F7 arrived with a TID", StringComparison.Ordinal)),
            "the unreadable S10F7 to be logged");

        using (var readable = new SecsMessage(10, 7, replyExpected: false) { Item = SecsItem.B(255) })
        {
            await pair.EquipmentLink.PostAsync(readable, TestContext.Current.CancellationToken);
        }

        await GemPair.WaitUntilAsync(() => seen.Count > 0, "the readable S10F7 to be raised");

        // It used to be raised as terminal nought, which reports the main console as gone.
        Assert.Equal((byte)255, Assert.Single(seen));
    }

    // ----------------------------------------------------------------- helpers

    private static SecsMessage Inquire(SecsItem id, SecsItem length) => new(2, 1, replyExpected: true)
    {
        Name = "ServiceProgramLoadInquire",
        Item = SecsItem.L(id.Named("SPID"), length.Named("LENGTH")),
    };

    private static SecsMessage MultiBlock(SecsItem dataId, SecsItem length) => new(2, 39, replyExpected: true)
    {
        Name = "MultiBlockInquire",
        Item = SecsItem.L(dataId.Named("DATAID"), length.Named("DATALENGTH")),
    };

    private static SecsMessage ProgramInquire(byte function, string id, SecsItem length) => new(7, function, replyExpected: true)
    {
        Item = SecsItem.L(SecsItem.A(id).Named("PPID"), length.Named("LENGTH")),
    };

    // ------------------------------------------------------------ the code that is reported

    [Theory(Timeout = 15_000)]
    [InlineData("one past the largest", null)]
    [InlineData("a word", null)]
    [InlineData("nothing in it", null)]
    [InlineData("the largest", uint.MaxValue)]
    [InlineData("nought", 0u)]
    public async Task The_code_of_a_refused_abort_is_itself_or_not_given_and_the_refusal_stands(string shape, uint? expected)
    {
        SecsItem Number() => shape switch
        {
            "one past the largest" => SecsItem.U8((ulong)uint.MaxValue + 1),
            "a word" => SecsItem.A("four"),
            "nothing in it" => SecsItem.U4(),
            "the largest" => SecsItem.U8(uint.MaxValue),
            _ => SecsItem.U1(0),
        };

        await using var pair = GemPair.Start(
            Model,
            answerEquipment: transaction => transaction.Message is { S: 5, F: 17 }
                ? new SecsMessage(5, 18, replyExpected: false)
                {
                    Item = SecsItem.L(
                        SecsItem.A("E-1"),
                        SecsItem.L(SecsItem.Boolean(false), SecsItem.L(Number(), SecsItem.A("why")))),
                }
                : null);

        await pair.OpenAsync();

        var refused = await pair.Host.AbortExceptionRecoveryAsync("E-1", TestContext.Current.CancellationToken);

        // Nought is what an acceptance carries, and it is what a word used to be read as.
        Assert.False(refused.Accepted);
        Assert.Equal(expected, refused.ErrorCode);
        Assert.Equal("why", refused.ErrorText);
        Assert.Equal(expected is { } code ? $"refused: {code} why" : "refused: no code why", refused.ToString());
    }

    [Theory(Timeout = 15_000)]
    [InlineData(null)]
    [InlineData(0u)]
    [InlineData(7u)]
    public async Task A_machine_that_refuses_without_a_code_sends_none(uint? code)
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        pair.Equipment.AnswerExceptionAbort = _ => GemExceptionRecoveryResult.Refuse(code, "why");

        using var primary = new SecsMessage(5, 17, replyExpected: true) { Item = SecsItem.A("E-1") };
        using var reply = await pair.HostLink.SendAsync(primary, TestContext.Current.CancellationToken);

        Assert.Equal(code is { } known ? SecsItem.U4(known) : SecsItem.U4(), reply.Item![1][1][0]);
        Assert.Equal("refused", GemExceptionRecoveryResult.Refuse(code).ToString()[..7]);
        Assert.Equal(0u, GemExceptionRecoveryResult.Accept().ErrorCode);
    }
}
