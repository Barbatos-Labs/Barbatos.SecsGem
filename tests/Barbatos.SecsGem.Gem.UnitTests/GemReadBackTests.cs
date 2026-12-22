// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>S2F51 to S2F64: a host reading back what a host configured.</summary>
public class GemReadBackTests
{
    private const ulong Start = 1_000;
    private const ulong End = 1_001;

    private static async Task<GemPair> OpenAsync(bool spool = false)
    {
        var pair = GemPair.Start(
            static builder =>
            {
                GemLink.DefaultModel(builder);
                builder.AddVariable(new GemVariable
                {
                    Id = 7_100,
                    Name = "Temperature",
                    Kind = GemVariableKind.Status,
                    Read = static () => SecsItem.U4(20u),
                });
            },
            traces: true,
            spool: spool ? new GemInMemorySpool() : null);

        await pair.OpenAsync();

        return pair;
    }

    private static GemTraceRequest Trace(uint id, params uint[] variables)
        => new(id, TimeSpan.FromMilliseconds(1_250), 100, 2, variables);

    // ----------------------------------------------------------------- reports, links and events

    [Fact(Timeout = 15_000)]
    public async Task Reports_come_back_as_they_were_defined()
    {
        await using var pair = await OpenAsync();

        await pair.Host.DeleteAllReportsAsync(GemPair.Token);
        await pair.Host.DefineReportsAsync([(5_001UL, [10UL, 2UL]), (5_000UL, [2UL])], GemPair.Token);

        Assert.Equal([5_000UL, 5_001UL], await pair.Host.ReadReportIdsAsync(GemPair.Token));

        var every = await pair.Host.ReadReportDefinitionsAsync([], GemPair.Token);

        // In report order, which is the order the values of an event report come in.
        Assert.Equal(["RPTID 5000: 2", "RPTID 5001: 10, 2"], every.Select(static report => report.ToString()));

        var asked = await pair.Host.ReadReportDefinitionsAsync([5_001, 9_999, 1UL << 40], GemPair.Token);

        Assert.Equal([5_001UL, 9_999UL, 1UL << 40], asked.Select(static report => report.Id));
        Assert.Equal([true, false, false], asked.Select(static report => report.Exists));

        await pair.Host.DeleteAllReportsAsync(GemPair.Token);

        Assert.Empty(await pair.Host.ReadReportIdsAsync(GemPair.Token));
        Assert.Empty(await pair.Host.ReadReportDefinitionsAsync([], GemPair.Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task Links_come_back_in_the_order_they_are_sent()
    {
        await using var pair = await OpenAsync();

        await pair.Host.DeleteAllReportsAsync(GemPair.Token);
        await pair.Host.DefineReportsAsync([(5_000UL, [2UL]), (5_001UL, [10UL])], GemPair.Token);
        await pair.Host.LinkEventsAsync([(Start, [5_001UL, 5_000UL])], GemPair.Token);

        var every = await pair.Host.ReadEventLinksAsync([], GemPair.Token);

        Assert.Equal(
            pair.Equipment.Model.Events.Values.OrderBy(static known => known.Id).Select(static known => ((ulong)known.Id, known.Name)),
            every.Select(static links => (links.Id, links.Name)));

        var asked = await pair.Host.ReadEventLinksAsync([Start, End, 9_999, 1UL << 40], GemPair.Token);

        Assert.Equal([Start, End, 9_999UL, 1UL << 40], asked.Select(static links => links.Id));
        Assert.Equal([5_001UL, 5_000UL], asked[0].ReportIds);

        // One with nothing linked and one that is not there are two answers.
        Assert.Empty(asked[1].ReportIds);
        Assert.Equal([true, true, false, false], asked.Select(static links => links.Exists));
    }

    [Fact(Timeout = 15_000)]
    public async Task Enabled_events_are_the_ones_that_report()
    {
        await using var pair = await OpenAsync();

        await pair.Host.EnableEventsAsync(false, [], GemPair.Token);
        Assert.Empty(await pair.Host.ReadEnabledEventsAsync(GemPair.Token));

        await pair.Host.EnableEventsAsync(true, [End], GemPair.Token);
        Assert.Equal([End], await pair.Host.ReadEnabledEventsAsync(GemPair.Token));
    }

    [Theory(Timeout = 15_000)]
    [InlineData(53)]
    [InlineData(55)]
    [InlineData(63)]
    public async Task An_identifier_the_machine_cannot_read_keeps_its_place(byte function)
    {
        await using var pair = await OpenAsync();

        await pair.Host.DefineReportsAsync([(5_000UL, [2UL])], GemPair.Token);
        await pair.Host.StartTraceAsync(Trace(1, 2), GemPair.Token);

        using var question = new SecsMessage(2, function, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U4(), SecsItem.U4(7u)),
        };
        using var reply = await pair.AskEquipmentAsync(question);

        // Dropped, the first would leave a list of one; a list of none would be every one there is.
        Assert.Equal(2, reply.Item!.Count);
        Assert.Equal(0, reply.Item[0].Count);
        Assert.Equal(7u, reply.Item[1][0].FirstValueOrDefault<uint>());
    }

    // ----------------------------------------------------------------- spooling

    [Fact(Timeout = 15_000)]
    public async Task The_spooling_selection_names_every_function()
    {
        await using var pair = await OpenAsync(spool: true);

        await pair.Host.SelectSpoolingAsync(
            [new GemSpoolSelection(6, [11, 1]), new GemSpoolSelection(5, [])],
            GemPair.Token);

        var selected = await pair.Host.ReadSpoolingAsync(GemPair.Token);

        Assert.Equal([5, 6], selected.Select(static one => (int)one.Stream));
        Assert.Equal([1, 11], selected[1].Functions);

        // The whole stream was asked for, and which functions that is, is the machine's to say.
        Assert.Equal(
            GemEquipment.SpoolableMessages.Where(static one => one.Stream == 5).Select(static one => one.Function).Order(),
            selected[0].Functions);

        // What came back can be sent again.
        Assert.True((await pair.Host.SelectSpoolingAsync(selected, GemPair.Token)).IsAccepted);

        await pair.Host.SelectSpoolingAsync([], GemPair.Token);
        Assert.Empty(await pair.Host.ReadSpoolingAsync(GemPair.Token));
    }

    [Fact]
    public void Each_question_belongs_to_the_capability_it_asks_about()
    {
        Assert.Equal([((byte)6, (byte)23), ((byte)2, (byte)43), ((byte)2, (byte)59)], GemEquipment.SpoolMessages);
        Assert.Equal(
            [51, 53, 55, 57],
            GemEquipment.HandledMessages.Where(static one => one is (2, > 41)).Select(static one => (int)one.Function));
    }

    // ----------------------------------------------------------------- traces

    [Fact(Timeout = 15_000)]
    public async Task Traces_come_back_as_they_were_asked_for()
    {
        await using var pair = await OpenAsync();

        await pair.Host.StartTraceAsync(Trace(2, 7_100, 2), GemPair.Token);
        await pair.Host.StartTraceAsync(Trace(1, 2), GemPair.Token);

        Assert.Equal([1UL, 2UL], await pair.Host.ReadTraceIdsAsync(GemPair.Token));
        Assert.Equal([1u, 2u], (await pair.Host.ReadTracesAsync([], GemPair.Token)).Select(static trace => trace.Id));

        var asked = await pair.Host.ReadTracesAsync([2, 9], GemPair.Token);

        Assert.Equal(Trace(2, 7_100, 2).ToString(), asked[0].ToString());
        Assert.Equal([7_100u, 2u], asked[0].VariableIds);

        // One that is not running is answered as the S2F23 that would stop it.
        Assert.Equal("trace 9: cancel", asked[1].ToString());
        Assert.Empty(asked[1].VariableIds);

        await pair.Host.StopTraceAsync(2, GemPair.Token);
        Assert.Equal([1UL], await pair.Host.ReadTraceIdsAsync(GemPair.Token));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("000001", 1_000)]
    [InlineData("00000125", 1_250)]
    [InlineData("000090", 90_000)]
    [InlineData("995959", 359_999_000)]
    [InlineData("999999", null)]
    [InlineData("0001-1", null)]
    [InlineData("00 001", null)]
    [InlineData("000000", null)]
    [InlineData("0000010", null)]
    public async Task A_period_is_taken_only_when_it_can_be_given_back(string dsper, int? milliseconds)
    {
        await using var pair = await OpenAsync();

        using var start = new SecsMessage(2, 23, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.U4(1u),
                SecsItem.A(dsper),
                SecsItem.U4(10u),
                SecsItem.U4(1u),
                SecsItem.L(SecsItem.U4(2u))),
        };
        using var answer = await pair.AskEquipmentAsync(start);

        Assert.Equal(
            milliseconds is null ? GemTraceAcknowledgement.InvalidPeriod : GemTraceAcknowledgement.Accepted,
            (GemTraceAcknowledgement)answer.Item!.FirstValueOrDefault<byte>());

        var traces = await pair.Host.ReadTracesAsync([], GemPair.Token);

        Assert.Equal(
            milliseconds is { } expected ? [TimeSpan.FromMilliseconds(expected)] : [],
            traces.Select(static trace => trace.Period));
    }

    [Fact(Timeout = 15_000)]
    public async Task Reading_the_traces_teaches_a_restarted_host_to_divide_their_samples()
    {
        await using var pair = await OpenAsync();

        List<int?> samples = [];
        pair.Host.TraceDataReceived += (_, e) => samples.Add(e.Samples?.Count);

        // Started by somebody this host has not met.
        using var start = new SecsMessage(2, 23, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.U4(1u),
                SecsItem.A("000001"),
                SecsItem.U4(100u),
                SecsItem.U4(2u),
                SecsItem.L(SecsItem.U4(2u), SecsItem.U4(7_100u))),
        };
        using var started = await pair.AskEquipmentAsync(start);

        await GroupAsync(pair);
        await pair.Host.ReadTracesAsync([], GemPair.Token);
        await GroupAsync(pair);

        Assert.Equal([null, 2], samples);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_trace_given_other_variables_is_divided_by_them_once_read()
    {
        await using var pair = await OpenAsync();

        await pair.Host.StartTraceAsync(Trace(1, 2, 7_100), GemPair.Token);

        List<int?> samples = [];
        pair.Host.TraceDataReceived += (_, e) => samples.Add(e.Samples?.Count);

        using var restart = new SecsMessage(2, 23, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.U4(1u),
                SecsItem.A("000001"),
                SecsItem.U4(100u),
                SecsItem.U4(2u),
                SecsItem.L(SecsItem.U4(2u))),
        };
        using var restarted = await pair.AskEquipmentAsync(restart);

        Assert.Single((await pair.Host.ReadTracesAsync([], GemPair.Token))[0].VariableIds);

        await GroupAsync(pair);

        Assert.Equal([4], samples);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_trace_whose_restart_is_unanswered_is_divided_by_nothing_yet()
    {
        // The machine answers the first S2F23 and not the second, and what it reports meanwhile may
        // be either trace.
        var starts = 0;

        await using var pair = GemPair.Start(traces: true, answerEquipment: transaction => transaction.F switch
        {
            23 when Interlocked.Increment(ref starts) == 1 => new SecsMessage(2, 24, replyExpected: false) { Item = SecsItem.B(0) },
            63 => new SecsMessage(2, 64, replyExpected: false)
            {
                Item = SecsItem.L(SecsItem.L(
                    SecsItem.U4(1u),
                    SecsItem.A("000001"),
                    SecsItem.U4(100u),
                    SecsItem.U4(2u),
                    SecsItem.L(SecsItem.U4(2u)))),
            },
            _ => null,
        });

        await pair.OpenAsync();

        List<int?> samples = [];
        pair.Host.TraceDataReceived += (_, e) => samples.Add(e.Samples?.Count);

        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(GemPair.Token);

        await pair.Host.StartTraceAsync(Trace(1, 2), GemPair.Token);
        var second = pair.Host.StartTraceAsync(Trace(1, 2, 7_100), waiting.Token).AsTask();

        await pair.Host.ReadTracesAsync([], GemPair.Token);
        await GroupAsync(pair);

        Assert.Equal([null], samples);

        await waiting.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => second);

        // Nobody answered, so nobody knows which one is running until it is asked.
        await GroupAsync(pair);
        await pair.Host.ReadTracesAsync([], GemPair.Token);
        await GroupAsync(pair);

        Assert.Equal([null, null, 4], samples);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_refused_trace_leaves_no_number_to_divide_by()
    {
        await using var pair = await OpenAsync();

        List<int?> samples = [];
        pair.Host.TraceDataReceived += (_, e) => samples.Add(e.Samples?.Count);

        // No such variable, so TRID 1 is still whatever it was before this host asked.
        Assert.Equal(
            GemTraceAcknowledgement.UnknownVariable,
            await pair.Host.StartTraceAsync(Trace(1, 2, 99), GemPair.Token));

        await GroupAsync(pair);

        Assert.Equal([null], samples);
    }

    /// <summary>One group of trace 1 with four values, as a machine would send it.</summary>
    private static async Task GroupAsync(GemPair pair)
    {
        using var group = new SecsMessage(6, 1, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.U4(1u),
                SecsItem.U4(2u),
                SecsItem.A("2026010100000000"),
                SecsItem.L(SecsItem.U4(1u), SecsItem.U4(2u), SecsItem.U4(3u), SecsItem.U4(4u))),
        };
        using var reply = await pair.AskHostAsync(group);
    }

    // ----------------------------------------------------------------- answers nobody can use

    public static TheoryData<byte, string> Unreadable => new()
    {
        { 52, "a word for the list" },
        { 52, "an identifier of nothing" },
        { 54, "a report without its variables" },
        { 54, "a variable of nothing" },
        { 54, "an identifier of nothing" },
        { 56, "an event without its name" },
        { 56, "an event whose name is a number" },
        { 56, "a report of nothing" },
        { 58, "an identifier of nothing" },
        { 60, "a stream without its functions" },
        { 60, "a function of nothing" },
        { 62, "an identifier of nothing" },
        { 64, "a trace without its variables" },
        { 64, "a period that is a number" },
        { 64, "a period that is a word" },
        { 64, "a period of nothing" },
        { 64, "a variable over U4" },
        { 64, "samples over what a count holds" },
        { 64, "an identifier of nothing" },
    };

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Unreadable))]
    public async Task An_answer_with_an_entry_nobody_can_read_is_no_answer(byte function, string what)
    {
        static SecsItem Trace(SecsItem? period = null, SecsItem? variable = null, ulong total = 5) => SecsItem.L(
            SecsItem.U4(1u),
            period ?? SecsItem.A("000001"),
            SecsItem.U8(total),
            SecsItem.U4(1u),
            SecsItem.L(variable ?? SecsItem.U4(2u)));

        SecsItem Body() => what switch
        {
            "a word for the list" => SecsItem.A("none"),
            "an identifier of nothing" => SecsItem.L(SecsItem.L()),
            "a report without its variables" => SecsItem.L(SecsItem.L(SecsItem.U4(1u))),
            "a variable of nothing" => SecsItem.L(SecsItem.L(SecsItem.U4(1u), SecsItem.L(SecsItem.U4(2u), SecsItem.L()))),
            "an event without its name" => SecsItem.L(SecsItem.L(SecsItem.U4(1u), SecsItem.L())),
            "an event whose name is a number" => SecsItem.L(SecsItem.L(SecsItem.U4(1u), SecsItem.U4(7u), SecsItem.L())),
            "a report of nothing" => SecsItem.L(SecsItem.L(SecsItem.U4(1u), SecsItem.A("X"), SecsItem.L(SecsItem.L()))),
            "a stream without its functions" => SecsItem.L(SecsItem.L(SecsItem.U1(6))),
            "a function of nothing" => SecsItem.L(SecsItem.L(SecsItem.U1(6), SecsItem.L(SecsItem.L()))),
            "a trace without its variables" => SecsItem.L(SecsItem.L(SecsItem.U4(1u), SecsItem.A("000001"), SecsItem.U4(5u), SecsItem.U4(1u))),
            "a period that is a number" => SecsItem.L(Trace(period: SecsItem.U4(1u))),
            "a period that is a word" => SecsItem.L(Trace(period: SecsItem.A("second"))),
            "a period of nothing" => SecsItem.L(Trace(period: SecsItem.A("000000"))),
            "a variable over U4" => SecsItem.L(Trace(variable: SecsItem.U8(1UL << 40))),
            "samples over what a count holds" => SecsItem.L(Trace(total: uint.MaxValue)),
            _ => throw new ArgumentOutOfRangeException(nameof(what)),
        };

        await using var pair = GemPair.Start(
            spool: new GemInMemorySpool(),
            traces: true,
            answerEquipment: _ => new SecsMessage(2, function, replyExpected: false) { Item = Body() });

        await pair.OpenAsync();
        var host = pair.Host;

        var thrown = await Assert.ThrowsAsync<SecsException>(async () => _ = function switch
        {
            52 => (await host.ReadReportIdsAsync(GemPair.Token)).Count,
            54 => (await host.ReadReportDefinitionsAsync([], GemPair.Token)).Count,
            56 => (await host.ReadEventLinksAsync([], GemPair.Token)).Count,
            58 => (await host.ReadEnabledEventsAsync(GemPair.Token)).Count,
            60 => (await host.ReadSpoolingAsync(GemPair.Token)).Count,
            62 => (await host.ReadTraceIdsAsync(GemPair.Token)).Count,
            _ => (await host.ReadTracesAsync([], GemPair.Token)).Count,
        });

        Assert.Contains($"S2F{function} did not carry", thrown.Message, StringComparison.Ordinal);
    }

    [Fact(Timeout = 15_000)]
    public async Task Null_arguments_throw()
    {
        await using var pair = await OpenAsync();

        await Assert.ThrowsAsync<ArgumentNullException>(async () => await pair.Host.ReadReportDefinitionsAsync(null!, GemPair.Token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await pair.Host.ReadEventLinksAsync(null!, GemPair.Token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await pair.Host.ReadTracesAsync(null!, GemPair.Token));
        Assert.Throws<ArgumentNullException>(() => new GemReportDefinition(1, null!));
        Assert.Throws<ArgumentNullException>(() => new GemEventLinks(1, null!, []));
        Assert.Throws<ArgumentNullException>(() => new GemEventLinks(1, "X", null!));
    }
}
