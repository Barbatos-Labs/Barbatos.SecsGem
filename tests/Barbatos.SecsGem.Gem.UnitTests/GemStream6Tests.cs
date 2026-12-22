// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>
/// The event reports: the three forms one goes out in, the ways a host asks for one, and the data a
/// machine groups itself.
/// </summary>
/// <remarks>
/// Every body here is read as a frame at least once and held against its catalogue row by
/// <c>GemPair.Witness</c>. Two ends of one library agree with each other whatever they write.
/// </remarks>
public class GemStream6Tests
{
    private const uint EventId = 1_001;

    private static void Model(GemEquipmentModelBuilder builder) => GemLink.DefaultModel(builder);

    // ------------------------------------------------------------- the form an event goes out in

    [Theory(Timeout = 15_000)]
    [InlineData(GemEventReportForm.EventReport)]
    [InlineData(GemEventReportForm.AnnotatedEventReport)]
    public async Task An_event_goes_out_in_the_form_the_machine_was_given(GemEventReportForm form)
    {
        await using var pair = GemPair.Start(Model, gem: options => options.EventReportForm = form);
        await LinkedAsync(pair);

        var annotated = form is GemEventReportForm.AnnotatedEventReport;
        List<string> seen = [];

        pair.Host.DiscreteDataReceived += (_, _) => seen.Add("discrete");
        pair.Host.EventReportReceived += (_, e) =>
        {
            var report = Assert.Single(e.Reports);
            var variables = report.VariableIds is { } ids ? string.Join('+', ids) : "unsaid";

            seen.Add($"S6F{e.Function} {e.EventId} report {report.Id} of {variables}: "
                + $"{report.Values[0].FirstValueOrDefault<byte>()}, {report.Values[1].FirstValueOrDefault<double>()}");
        };

        Assert.True(await GemPair.SentAsync(pair.Equipment.TriggerEventAsync(EventId, GemPair.Token)));

        Assert.Equal(
            [annotated ? "S6F13 1001 report 5000 of 1+2: 5, 1013.25" : "S6F11 1001 report 5000 of unsaid: 5, 1013.25"],
            seen);
        Assert.Contains(pair.Witness.Seen, one => (one.Stream, one.Function) == (6, (byte)(annotated ? 14 : 12)));
        Assert.Empty(pair.Witness.Mismatches);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_discrete_form_names_the_values_of_the_linked_reports(bool asTheOption)
    {
        await using var pair = GemPair.Start(
            Model,
            gem: options => options.EventReportForm = asTheOption ? GemEventReportForm.DiscreteVariables : GemEventReportForm.EventReport);
        await LinkedAsync(pair);

        List<string> seen = [];

        pair.Host.EventReportReceived += (_, _) => seen.Add("report");
        pair.Host.DiscreteDataReceived += (_, e) =>
        {
            Assert.Equal(3, e.Function);
            Assert.Null(e.FormCode);
            Assert.NotEqual(0u, e.Data.DataId ?? 0u);

            seen.Add($"{e.Data.EventId}:{string.Join(';', e.Data.DataSets.Select(static set =>
                $"{set.Id}[{string.Join(',', set.Values.Select(static value => value.Name))}]"))}");
        };

        Assert.True(await GemPair.SentAsync(asTheOption
            ? pair.Equipment.TriggerEventAsync(EventId, GemPair.Token)
            : pair.Equipment.SendDiscreteVariableDataAsync(EventId, GemPair.Token)));

        Assert.Equal(["1001:5000[ControlState,Pressure]"], seen);
        Assert.Empty(pair.Witness.Mismatches);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_discrete_send_is_a_DATAID_a_CEID_and_named_groups_on_the_wire()
    {
        await using var link = GemLink.Start(Model);
        await link.OpenAsync();

        var sent = link.Equipment.SendDiscreteVariableDataAsync(
            new GemDiscreteData(
                1_000,
                [
                    new GemDiscreteDataSet("Chamber", [new GemDiscreteValue("Pressure", SecsItem.F8(1.5d))]),
                    new GemDiscreteDataSet(7, []),
                ]),
            GemLink.Token);
        using var message = await link.ReceiveAsync();

        Assert.True(await sent);
        Assert.Equal((6, 3), (message.S, message.F));

        var body = message.Item!;
        Assert.Equal(3, body.Count);
        Assert.Equal(1_000u, body[1].FirstValueOrDefault<uint>());
        Assert.Equal(2, body[2].Count);

        // A group named by text, and one named by a number that stays a number.
        Assert.Equal("Chamber", body[2][0][0].GetString());
        Assert.Equal("Pressure", body[2][0][1][0][0].GetString());
        Assert.Equal(SecsItem.F8(1.5d), body[2][0][1][0][1]);
        Assert.Equal(SecsItem.U4(7u), body[2][1][0]);
        Assert.Equal(0, body[2][1][1].Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_form_code_goes_in_front_and_the_names_stay_behind()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        List<string> seen = [];

        pair.Host.DiscreteDataReceived += (_, e) =>
        {
            var set = Assert.Single(e.Data.DataSets);
            var value = Assert.Single(set.Values);

            Assert.Equal(9, e.Function);
            Assert.Null(value.Name);
            seen.Add($"form {e.FormCode}, {e.Data.EventId}, {set.Id}, {value.Value.FirstValueOrDefault<double>()}");
        };

        Assert.True(await GemPair.SentAsync(pair.Equipment.SendFormattedVariableDataAsync(
            3,
            new GemDiscreteData(1_000, [new GemDiscreteDataSet("Chamber", [new GemDiscreteValue("Pressure", SecsItem.F8(1.5d))])]),
            GemPair.Token)));

        Assert.Equal(["form 3, 1000, Chamber, 1.5"], seen);
        Assert.Empty(pair.Witness.Mismatches);
    }

    // ------------------------------------------------------------------------- what is not sent

    [Fact(Timeout = 15_000)]
    public async Task An_event_the_host_disabled_is_reported_in_no_form()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        Assert.Equal(
            GemEnableEventAcknowledgement.Accepted,
            await pair.Host.EnableEventsAsync(false, [1_000UL], GemPair.Token));

        var before = pair.Witness.Seen.Count;

        // Disabled, not declared, and a CEID no machine of this library can declare: narrowed to a
        // U4 the last one is event 1001, which is enabled.
        foreach (var id in new ulong[] { 1_000, 4_242, (1UL << 32) + 1_001 })
        {
            Assert.False(await pair.Equipment.SendDiscreteVariableDataAsync(new GemDiscreteData(id, []), GemPair.Token));
            Assert.False(await pair.Equipment.SendFormattedVariableDataAsync(1, new GemDiscreteData(id, []), GemPair.Token));
        }

        Assert.False(await pair.Equipment.SendDiscreteVariableDataAsync(1_000, GemPair.Token));
        Assert.Equal(before, pair.Witness.Seen.Count);

        // Another event still goes, so the refusals above are the host's doing and not a broken send.
        Assert.True(await GemPair.SentAsync(pair.Equipment.SendDiscreteVariableDataAsync(1_001, GemPair.Token)));
    }

    [Theory(Timeout = 15_000)]
    [InlineData(3)]
    [InlineData(9)]
    [InlineData(13)]
    public async Task Each_form_is_held_for_a_host_that_is_not_there(byte function)
    {
        var spool = new GemInMemorySpool();

        await using var link = GemLink.Start(
            Model,
            spool: spool,
            configure: options => options.EventReportForm = GemEventReportForm.AnnotatedEventReport);

        await link.SelectAsync();
        using (await link.EstablishAsync(GemCommunicationAcknowledgement.Denied))
        {
        }

        await GemLink.WaitUntilAsync(
            () => !link.Equipment.IsCommunicating && link.Equipment.IsSpooling,
            "the equipment to be spooling with nobody to talk to");

        // False means nothing reached the host, which is true whether or not it was kept.
        Assert.False(await (function switch
        {
            3 => link.Equipment.SendDiscreteVariableDataAsync(1_000, GemLink.Token),
            9 => link.Equipment.SendFormattedVariableDataAsync(1, new GemDiscreteData(1_000, []), GemLink.Token),
            _ => link.Equipment.TriggerEventAsync(1_000, GemLink.Token),
        }));

        var held = await spool.TryPeekAsync(GemLink.Token);

        Assert.NotNull(held);
        Assert.Equal((6, function), (held!.Stream, held.Function));
        Assert.True(held.ReplyExpected);
        Assert.Contains((byte)6, GemEquipment.SpoolableMessages.Where(one => one.Function == function).Select(static one => one.Stream));
    }

    // -------------------------------------------------------------- what the host does with them

    [Theory(Timeout = 15_000)]
    [InlineData(3)]
    [InlineData(9)]
    public async Task What_a_handler_answers_is_on_the_wire(byte function)
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        GemReportAcknowledgement? answer = null;

        pair.Host.DiscreteDataReceived += (_, e) => e.Acknowledgement = answer ?? e.Acknowledgement;

        using var accepted = await pair.AskHostAsync(Sent(function, SecsItem.L()));
        Assert.Equal((6, function + 1), (accepted.S, accepted.F));
        Assert.Equal(SecsItem.B(0), accepted.Item);

        answer = GemReportAcknowledgement.Error;

        using var refused = await pair.AskHostAsync(Sent(function, SecsItem.L()));
        Assert.Equal(SecsItem.B(1), refused.Item);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(3, "no body")]
    [InlineData(9, "no body")]
    [InlineData(3, "a bare CEID")]
    [InlineData(3, "the two items this library used to send")]
    [InlineData(3, "a DATAID that is text")]
    [InlineData(3, "a CEID that is text")]
    [InlineData(3, "groups that are not a list")]
    [InlineData(3, "a group without its values")]
    [InlineData(9, "a group without its values")]
    [InlineData(3, "a group whose name is a list")]
    [InlineData(3, "a group whose name is a fraction")]
    [InlineData(3, "values that are not a list")]
    [InlineData(3, "a value without a name")]
    [InlineData(3, "a value whose name is a list")]
    [InlineData(9, "a form that is text")]
    [InlineData(9, "no form")]
    [InlineData(3, "one item more")]
    [InlineData(9, "one item more")]
    public async Task Data_that_cannot_be_read_whole_is_refused_and_raised_to_nobody(byte function, string shape)
    {
        var log = new RecordingLogger<GemHost>();

        await using var pair = GemPair.Start(Model, hostLogger: log);
        await pair.OpenAsync();

        var raised = 0;
        pair.Host.DiscreteDataReceived += (_, _) => raised++;

        static SecsItem Good() => SecsItem.L(SecsItem.A("Good"), SecsItem.L(SecsItem.L(SecsItem.A("x"), SecsItem.U1(1))));

        // The good group in front is what a reader that skipped the bad one would hand over.
        using var primary = shape switch
        {
            "no body" => new SecsMessage(6, function, replyExpected: true),
            "a bare CEID" => new SecsMessage(6, 3, replyExpected: true) { Item = SecsItem.U4(1_000u) },
            "the two items this library used to send" => Raw(3, SecsItem.U4(1u), SecsItem.U4(1_000u)),
            "a DATAID that is text" => Raw(3, SecsItem.A("one"), SecsItem.U4(1_000u), SecsItem.L()),
            "a CEID that is text" => Raw(3, SecsItem.U4(1u), SecsItem.A("start"), SecsItem.L()),
            "groups that are not a list" => Sent(3, SecsItem.A("Chamber")),
            "a group without its values" when function == 3 => Sent(3, SecsItem.L(Good(), SecsItem.L(SecsItem.A("Chamber")))),
            "a group without its values" => Sent(9, SecsItem.L(SecsItem.L(SecsItem.A("Chamber")))),
            "a group whose name is a list" => Sent(3, SecsItem.L(Good(), SecsItem.L(SecsItem.L(), SecsItem.L()))),
            "a group whose name is a fraction" => Sent(3, SecsItem.L(Good(), SecsItem.L(SecsItem.F8(1.5d), SecsItem.L()))),
            "values that are not a list" => Sent(3, SecsItem.L(Good(), SecsItem.L(SecsItem.A("Chamber"), SecsItem.U1(1)))),
            "a value without a name" => Sent(3, SecsItem.L(SecsItem.L(SecsItem.A("Chamber"), SecsItem.L(SecsItem.U1(1))))),
            "a value whose name is a list" => Sent(
                3,
                SecsItem.L(SecsItem.L(SecsItem.A("Chamber"), SecsItem.L(SecsItem.L(SecsItem.L(), SecsItem.U1(1)))))),
            "a form that is text" => Raw(9, SecsItem.A("one"), SecsItem.U4(1u), SecsItem.U4(1_000u), SecsItem.L()),
            "no form" => Raw(9, SecsItem.U4(1u), SecsItem.U4(1_000u), SecsItem.L()),
            _ when function == 3 => Raw(3, SecsItem.U4(1u), SecsItem.U4(1_000u), SecsItem.L(), SecsItem.L()),
            _ => Raw(9, SecsItem.B(1), SecsItem.U4(1u), SecsItem.U4(1_000u), SecsItem.L(), SecsItem.L()),
        };

        using var reply = await pair.AskHostAsync(primary);

        // ACKC6 1 is also what a handler answers for data it read and did not want, so the log is
        // the only place the two differ.
        Assert.Equal(function + 1, reply.F);
        Assert.Equal(SecsItem.B(1), reply.Item);
        Assert.Equal(0, raised);
        Assert.Contains(
            log.From(LogLevel.Warning),
            message => message.Contains($"S6F{function} arrived with a body this host could not read", StringComparison.Ordinal));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a value without its VID")]
    [InlineData("a VID that is text")]
    [InlineData("a value and something else")]
    public async Task An_annotated_event_report_that_cannot_be_read_whole_is_refused(string shape)
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        var raised = 0;
        pair.Host.EventReportReceived += (_, _) => raised++;

        var bad = shape switch
        {
            "a value without its VID" => SecsItem.F8(1.5d),
            "a VID that is text" => SecsItem.L(SecsItem.A("Pressure"), SecsItem.F8(1.5d)),
            _ => SecsItem.L(SecsItem.U4(2u), SecsItem.F8(1.5d), SecsItem.A("mbar")),
        };

        using var reply = await pair.AskHostAsync(Raw(
            13,
            SecsItem.U4(1u),
            SecsItem.U4(1_000u),
            SecsItem.L(SecsItem.L(SecsItem.U4(5_000u), SecsItem.L(SecsItem.L(SecsItem.U4(1u), SecsItem.U1(5)), bad)))));

        Assert.Equal(SecsItem.B(1), reply.Item);
        Assert.Equal(0, raised);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_report_whose_values_are_not_a_list_is_refused()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        var raised = 0;
        pair.Host.EventReportReceived += (_, _) => raised++;

        using var reply = await pair.AskHostAsync(Raw(
            11,
            SecsItem.U4(1u),
            SecsItem.U4(1_000u),
            SecsItem.L(SecsItem.L(SecsItem.U4(5_000u), SecsItem.U1(5)))));

        Assert.Equal(SecsItem.B(1), reply.Item);
        Assert.Equal(0, raised);
    }

    // ------------------------------------------------------------------ asking for an event report

    [Theory(Timeout = 15_000)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_host_asks_for_an_events_reports_with_or_without_the_VIDs(bool annotated)
    {
        await using var pair = GemPair.Start(Model);
        await LinkedAsync(pair);

        ValueTask<SecsMessage> AskAsync(ulong eventId) => annotated
            ? pair.Host.RequestAnnotatedEventReportAsync(eventId, GemPair.Token)
            : pair.Host.RequestEventReportAsync(eventId, GemPair.Token);

        using var reply = await GemPair.SentAsync(AskAsync(EventId));
        var read = GemHost.ReadEventReport(reply);

        Assert.Equal((6, annotated ? 18 : 16), (reply.S, reply.F));
        Assert.NotNull(read);
        Assert.Equal(EventId, read!.EventId);
        Assert.NotEqual(0u, read.DataId);

        var report = Assert.Single(read.Reports);
        Assert.Equal(5_000UL, report.Id);
        Assert.Equal([SecsItem.U1(5), SecsItem.F8(1013.25d)], report.Values);

        if (annotated)
        {
            Assert.Equal<ulong>([1, 2], report.VariableIds!);
        }
        else
        {
            Assert.Null(report.VariableIds);
        }

        // An event with nothing linked has no reports, and one the machine does not have is no event.
        using var bare = await GemPair.SentAsync(AskAsync(1_000));
        Assert.Empty(GemHost.ReadEventReport(bare)!.Reports);

        using var unknown = await GemPair.SentAsync(AskAsync(9_999));
        Assert.Null(GemHost.ReadEventReport(unknown));

        Assert.Empty(pair.Witness.Mismatches);
    }

    [Fact]
    public void An_event_report_that_cannot_be_read_is_not_an_event_the_machine_does_not_have()
    {
        static SecsItem Report(SecsItem value) => SecsItem.L(SecsItem.L(SecsItem.U4(5_000u), SecsItem.L(value)));

        foreach (var (function, body) in new (byte Function, SecsItem Body)[]
        {
            (16, SecsItem.U4(1_000u)),
            (16, SecsItem.L(SecsItem.U4(1_000u), SecsItem.L())),
            (16, SecsItem.L(SecsItem.A("x"), SecsItem.U4(1_000u), SecsItem.L())),
            (16, SecsItem.L(SecsItem.U4(1u), SecsItem.A("x"), SecsItem.L())),
            (16, SecsItem.L(SecsItem.U4(1u), SecsItem.U4(1_000u), SecsItem.L(SecsItem.U4(5_000u)))),
            (18, SecsItem.L(SecsItem.U4(1u), SecsItem.U4(1_000u), Report(SecsItem.U1(5)))),
        })
        {
            using var reply = new SecsMessage(6, function, replyExpected: false) { Item = body };

            Assert.Contains($"S6F{function}", Assert.Throws<SecsException>(() => GemHost.ReadEventReport(reply)).Message, StringComparison.Ordinal);
        }

        // The same report in the other message is one value, and the pair is that value.
        using var plain = new SecsMessage(6, 16, replyExpected: false)
        {
            Item = SecsItem.L(SecsItem.U4(1u), SecsItem.U4(1_000u), Report(SecsItem.L(SecsItem.U4(2u), SecsItem.U1(5)))),
        };
        Assert.True(GemHost.ReadEventReport(plain)!.Reports[0].Values[0].IsList);

        using var other = new SecsMessage(6, 20, replyExpected: false) { Item = SecsItem.L() };
        Assert.Throws<ArgumentException>(() => GemHost.ReadEventReport(other));
        Assert.Throws<ArgumentNullException>(() => GemHost.ReadEventReport(null!));
    }

    // --------------------------------------------------------------------------- asking for a report

    [Fact(Timeout = 15_000)]
    public async Task An_annotated_report_says_which_variable_each_value_is_of()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        using var reply = await GemPair.SentAsync(pair.Host.RequestAnnotatedReportAsync(5_000, GemPair.Token));
        var values = GemHost.ReadAnnotatedReport(reply);

        Assert.Equal((6, 22), (reply.S, reply.F));
        Assert.Equal([1UL, 2UL], values.Select(static value => value.VariableId));
        Assert.Equal([SecsItem.U1(5), SecsItem.F8(1013.25d)], values.Select(static value => value.Value));

        // The plain one has the values alone.
        using var plain = await GemPair.SentAsync(pair.Host.RequestReportAsync(5_000, GemPair.Token));
        Assert.All(plain.Item!.Items.ToArray(), static value => Assert.False(value.IsList));

        using var unknown = await GemPair.SentAsync(pair.Host.RequestAnnotatedReportAsync(9_999, GemPair.Token));
        Assert.Empty(GemHost.ReadAnnotatedReport(unknown));
        Assert.Equal(0, unknown.Item!.Count);

        Assert.Empty(pair.Witness.Mismatches);
    }

    [Fact]
    public void An_annotated_entry_that_is_not_a_VID_and_a_value_is_no_answer()
    {
        // ReadAnnotatedReport is static, so a host with a stored reply can read it later. The three
        // items are what this library used to write.
        foreach (var bad in new Func<SecsItem>[]
        {
            static () => SecsItem.L(SecsItem.U4(2u), SecsItem.F8(1013.25d), SecsItem.A("mbar")),
            static () => SecsItem.L(SecsItem.U4(2u)),
            static () => SecsItem.L(SecsItem.A("Pressure"), SecsItem.F8(1013.25d)),
            static () => SecsItem.U4(3u),
        })
        {
            using var reply = new SecsMessage(6, 22, replyExpected: false)
            {
                Item = SecsItem.L(SecsItem.L(SecsItem.U4(1u), SecsItem.U1(5)), bad()),
            };

            Assert.Contains("S6F22", Assert.Throws<SecsException>(() => GemHost.ReadAnnotatedReport(reply)).Message, StringComparison.Ordinal);
        }

        using var bare = new SecsMessage(6, 22, replyExpected: false) { Item = SecsItem.U4(3u) };
        Assert.Throws<SecsException>(() => GemHost.ReadAnnotatedReport(bare));
    }

    [Fact]
    public void A_report_naming_a_variable_the_model_does_not_hold_is_refused_at_build_time()
    {
        // So no value of a report can go missing and shift the ones after it.
        var builder = new GemEquipmentModelBuilder();

        Model(builder);
        builder.AddReport(5_001, 1, 77, 2);

        Assert.Contains("77", Assert.Throws<InvalidOperationException>(() => builder.Build()).Message, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------------ S6F7, data by DATAID

    [Fact(Timeout = 15_000)]
    public async Task A_host_asks_for_the_data_a_machine_has_under_an_identifier()
    {
        await using var pair = GemPair.Start(Model);

        await pair.OpenAsync();

        // Nothing until the machine is told how to answer.
        using (var none = await GemPair.SentAsync(pair.Host.RequestDataTransferAsync(41, GemPair.Token)))
        {
            Assert.Null(GemHost.ReadDiscreteData(none));
        }

        pair.Equipment.AnswerDataTransfer = static id => id == 41
            ? new GemDiscreteData(1_000, [new GemDiscreteDataSet("Chamber", [new GemDiscreteValue("Pressure", SecsItem.F8(1.5d))])])
            : null;

        using var reply = await GemPair.SentAsync(pair.Host.RequestDataTransferAsync(41, GemPair.Token));
        var data = GemHost.ReadDiscreteData(reply);

        Assert.Equal((6, 8), (reply.S, reply.F));
        Assert.NotNull(data);

        // The identifier asked for, and not one of the machine's next ones.
        Assert.Equal(41u, data!.DataId);
        Assert.Equal(1_000UL, data.EventId);
        Assert.Equal("Chamber = Pressure", $"{data.DataSets[0].Id} = {data.DataSets[0].Values[0].Name}");
        Assert.Equal(SecsItem.F8(1.5d), data.DataSets[0].Values[0].Value);

        using var absent = await GemPair.SentAsync(pair.Host.RequestDataTransferAsync(42, GemPair.Token));
        Assert.Null(GemHost.ReadDiscreteData(absent));
        Assert.Equal(0, absent.Item!.Count);

        Assert.Empty(pair.Witness.Mismatches);
    }

    [Fact]
    public void Data_a_host_cannot_read_is_not_data_the_machine_does_not_have()
    {
        foreach (var body in new[]
        {
            SecsItem.B(1, 2, 3),
            SecsItem.L(SecsItem.U4(41u), SecsItem.B(1, 2, 3)),
            SecsItem.L(SecsItem.U4(41u), SecsItem.U4(1_000u), SecsItem.L(SecsItem.A("Chamber"))),
        })
        {
            using var reply = new SecsMessage(6, 8, replyExpected: false) { Item = body };

            Assert.Throws<SecsException>(() => GemHost.ReadDiscreteData(reply));
        }

        Assert.Throws<ArgumentNullException>(() => GemHost.ReadDiscreteData(null!));
    }

    [Fact]
    public void A_name_that_arrives_as_a_number_is_its_digits()
    {
        using var reply = new SecsMessage(6, 8, replyExpected: false)
        {
            Item = SecsItem.L(
                SecsItem.U4(41u),
                SecsItem.U4(1_000u),
                SecsItem.L(SecsItem.L(SecsItem.U2(7), SecsItem.L(
                    SecsItem.L(SecsItem.U1(8), SecsItem.U1(5)),
                    SecsItem.L(SecsItem.A(string.Empty), SecsItem.U1(5)))))),
        };

        var set = Assert.Single(GemHost.ReadDiscreteData(reply)!.DataSets);

        Assert.Equal("7", set.Id);
        Assert.Equal(["8", string.Empty], set.Values.Select(static value => value.Name));
    }

    [Fact]
    public void What_has_no_name_or_no_value_is_not_built()
    {
        Assert.Throws<ArgumentNullException>(() => new GemDiscreteData(1, null!));
        Assert.Throws<ArgumentNullException>(() => new GemDiscreteDataSet(null!, []));
        Assert.Throws<ArgumentNullException>(() => new GemDiscreteDataSet("Chamber", null!));
        Assert.Throws<ArgumentNullException>(() => new GemDiscreteValue(null!, SecsItem.L()));
        Assert.Throws<ArgumentNullException>(() => new GemDiscreteValue("Pressure", null!));
    }

    // ------------------------------------------------------------------------------------- helpers

    private static async Task LinkedAsync(GemPair pair)
    {
        await pair.OpenAsync();

        Assert.Equal(
            GemLinkReportAcknowledgement.Accepted,
            await pair.Host.LinkEventsAsync([((ulong)EventId, [5_000UL])], GemPair.Token));
    }

    private static SecsMessage Sent(byte function, SecsItem groups) => function == 3
        ? Raw(3, SecsItem.U4(1u), SecsItem.U4(1_000u), groups)
        : Raw(9, SecsItem.B(1), SecsItem.U4(1u), SecsItem.U4(1_000u), groups);

    private static SecsMessage Raw(byte function, params SecsItem[] items)
        => new(6, function, replyExpected: true) { Item = SecsItem.L(items) };
}
