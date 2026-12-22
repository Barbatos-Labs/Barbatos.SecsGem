// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>The terminal nobody can reach, the two status forms, and the material transfer status.</summary>
public class GemGaplessSweepTests
{
    private void Model(GemEquipmentModelBuilder builder)
        => builder
            .AddStatusVariable(1, "ControlState", () => SecsItem.U1(5))
            .AddStatusVariable(2, "Pressure", () => SecsItem.F8(1013.25), "mbar")
            .AddDataVariable(10, "LotId", () => SecsItem.A("LOT-7"))
            .AddEvent(1_000, "ProcessEnd")

            // Two forms over the same two variables, which is what SFCD selects. Form 9 is
            // deliberately a code nothing else uses, to show the byte is carried and not
            // interpreted.
            .AddStatusForm(1, 1, 2)
            .AddStatusForm(9, 2);

    // ----------------------------------------------- stream 10, the terminal nobody can reach

    [Fact(Timeout = 15_000)]
    public async Task A_terminal_that_cannot_be_reached_is_volunteered_rather_than_answered()
    {
        await using var pair = GemPair.Start(Model, terminal: new GemInMemoryTerminal());
        await pair.OpenAsync();

        byte? seen = null;
        pair.Host.TerminalNotAccessible += (_, e) => seen = e.TerminalId;

        Assert.True(await pair.Equipment.ReportTerminalNotAccessibleAsync(2, GemPair.Token));
        await GemPair.WaitUntilAsync(() => seen is not null, "the notice to reach the host");

        // Not ACKC10 2 by another route, which is the reason this row used to be left out. That
        // code answers a display request; this is a primary with no reply, volunteered before
        // anybody tries - so a host stops sending to terminal 2 without making the failing request.
        Assert.Equal((byte)2, seen);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_notice_needs_no_terminal_capability_and_is_not_spooled()
    {
        var spool = new GemInMemorySpool();
        await using var link = GemLink.Start(Model, spool: spool);

        await link.SelectAsync();
        using var denied = await link.EstablishAsync(GemCommunicationAcknowledgement.Denied);
        await GemLink.WaitUntilAsync(
            () => !link.Equipment.IsCommunicating && link.Equipment.IsSpooling,
            "the equipment to be spooling");

        // False for "nobody to tell", and nothing held: stream 10 is about a person standing at a
        // machine, and which terminals were unreachable an hour ago is not news anybody can act on.
        Assert.False(await link.Equipment.ReportTerminalNotAccessibleAsync(1, GemLink.Token));
        Assert.Equal(0, link.Equipment.SpoolCountActual);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_machine_sends_it_and_does_not_answer_it()
    {
        // Either way on the wire, and only one direction is served: a host telling a machine that
        // one of the host's terminals has gone would be a message nothing here answers, which is
        // the one thing the Gem README says a host method must not be.
        Assert.Contains(((byte)10, (byte)7), GemHost.HandledMessages);
        Assert.DoesNotContain(((byte)10, (byte)7), GemEquipment.TerminalMessages);
        Assert.DoesNotContain(((byte)10, (byte)7), GemEquipment.HandledMessages);
    }

    // ------------------------------------------------ stream 1, the material transfer status

    [Fact(Timeout = 15_000)]
    public async Task The_material_transfer_status_comes_back_as_the_two_strings_the_machine_named()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        pair.Equipment.AnswerMaterialTransferStatus =
            () => new GemMaterialTransferStatus("READY", "BLOCKED");

        var status = await pair.Host.RequestMaterialTransferStatusAsync(GemPair.Token);

        // Carried untouched, which is the whole point: TSIP and TSOP are A[n] with no table, so
        // what "READY" means is between the two ends and nothing here interprets it. The same
        // thing Barbatos.SecsGem.Carriers does with CARRIERSTATUS, on an item that has no
        // definition at all.
        Assert.Equal("READY", status.InputPort);
        Assert.Equal("BLOCKED", status.OutputPort);
        Assert.False(status.IsEmpty);
        Assert.Equal("TSIP=READY TSOP=BLOCKED", status.ToString());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_machine_with_no_transfer_ports_answers_with_both_strings_empty()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        // The delegate's own default, left alone. S1F10 carries no acknowledgement code, so there
        // is nowhere to put "I do not do this" - an empty pair is the only answer available, and a
        // host cannot tell it from a machine whose ports are genuinely unnamed.
        var status = await pair.Host.RequestMaterialTransferStatusAsync(GemPair.Token);

        Assert.True(status.IsEmpty);
        Assert.Equal(string.Empty, status.InputPort);
        Assert.Equal(string.Empty, status.OutputPort);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_machine_that_names_one_port_and_not_the_other_is_not_empty()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        pair.Equipment.AnswerMaterialTransferStatus =
            () => new GemMaterialTransferStatus("READY", string.Empty);

        // IsEmpty is about the whole answer and not about either field, because the row has no
        // code to say which half a machine meant: one port named is a machine that said something,
        // and a host that read this as nothing would discard it.
        var status = await pair.Host.RequestMaterialTransferStatusAsync(GemPair.Token);

        Assert.False(status.IsEmpty);
        Assert.Equal("READY", status.InputPort);
        Assert.Equal(string.Empty, status.OutputPort);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_two_items_go_out_as_text_in_the_rows_order()
    {
        await using var link = GemLink.Start(Model);
        await link.OpenAsync();

        link.Equipment.AnswerMaterialTransferStatus =
            () => new GemMaterialTransferStatus("IN", "OUT");

        using var reply = await link.RequestAsync(new SecsMessage(1, 9, replyExpected: true));

        // Pinned on the wire rather than through a round trip, because the reader takes a number
        // as its digits - so a round trip could not tell an A from a U4. TSIP first and TSOP
        // second, which is the row's order and the only thing in it that is not the machine's
        // choice.
        Assert.Equal(10, reply.F);
        Assert.Equal(2, reply.Item!.Count);
        Assert.Equal(SecsFormat.ASCII, reply.Item[0].Format);
        Assert.Equal(SecsFormat.ASCII, reply.Item[1].Format);
        Assert.Equal("IN", reply.Item[0].GetString());
        Assert.Equal("OUT", reply.Item[1].GetString());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_status_wrapped_in_a_list_of_one_is_read_too()
    {
        // The tolerance every reader here has: a machine that wrapped each item in a list of one
        // is writing the same thing. The machine is played by hand because this library does not
        // write that shape, so two real ends could never exercise the reader that accepts it.
        await using var pair = GemPair.Start(
            Model,
            answerEquipment: _ => new SecsMessage(1, 10, replyExpected: false)
            {
                Item = SecsItem.L(
                    SecsItem.L(SecsItem.A("READY").Named("TSIP")),
                    SecsItem.L(SecsItem.A("IDLE").Named("TSOP"))),
            });

        await pair.OpenAsync();

        var status = await pair.Host.RequestMaterialTransferStatusAsync(GemPair.Token);

        Assert.Equal("READY", status.InputPort);
        Assert.Equal("IDLE", status.OutputPort);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_reply_short_of_two_items_reads_as_nothing_rather_than_throwing()
    {
        // There is no acknowledgement code in the row, so a body this end cannot read has to come
        // back as the same empty pair a machine with nothing to say sends. Throwing would be
        // inventing a distinction the row cannot carry.
        await using var pair = GemPair.Start(
            Model,
            answerEquipment: _ => new SecsMessage(1, 10, replyExpected: false) { Item = SecsItem.L() });

        await pair.OpenAsync();

        Assert.True((await pair.Host.RequestMaterialTransferStatusAsync(GemPair.Token)).IsEmpty);
    }

    // --------------------------------------------------------- stream 1, the two status forms

    [Fact(Timeout = 15_000)]
    public async Task A_form_answers_with_values_and_its_twin_with_names_beside_them()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        using var values = await pair.Host.ReadFormattedStatusAsync(1, GemPair.Token);

        // S1F6 carries SV alone: two values, in form order.
        Assert.Equal(6, values.F);
        Assert.Equal(2, values.Item!.Count);
        Assert.Equal((byte)5, values.Item[0].FirstValueOrDefault<byte>());
        Assert.Equal(1013.25, values.Item[1].FirstValueOrDefault<double>());

        using var named = await pair.Host.ReadFixedFormAsync(1, GemPair.Token);

        // S1F8 carries SVNAME beside every SV, nested per entry the way S1F12 and S2F30 do.
        Assert.Equal(8, named.F);
        Assert.Equal(2, named.Item!.Count);
        Assert.Equal("ControlState", named.Item[0][0].GetString());
        Assert.Equal("Pressure", named.Item[1][0].GetString());
        Assert.Equal(1013.25, named.Item[1][1].FirstValueOrDefault<double>());
    }

    [Fact(Timeout = 15_000)]
    public async Task The_form_code_is_carried_and_not_interpreted()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        // Form 9 is a code nothing else uses, and it has one variable where form 1 has two. SFCD
        // has no table in the reference, so which form a code selects is the machine's to document
        // and this library carries the byte.
        using var nine = await pair.Host.ReadFormattedStatusAsync(9, GemPair.Token);

        Assert.Equal(1, nine.Item!.Count);
        Assert.Equal(1013.25, nine.Item[0].FirstValueOrDefault<double>());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_form_the_machine_has_not_got_is_a_zero_length_list()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        // The refusal these rows have: neither carries an acknowledgement code, exactly as S7F6
        // and S7F26 do not.
        using var missing = await pair.Host.ReadFormattedStatusAsync(200, GemPair.Token);
        using var missingNamed = await pair.Host.ReadFixedFormAsync(200, GemPair.Token);

        Assert.Equal(0, missing.Item!.Count);
        Assert.Equal(0, missingNamed.Item!.Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_body_that_is_not_a_form_code_is_the_same_refusal()
    {
        await using var link = GemLink.Start(Model);
        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(1, 5, replyExpected: true)
        {
            Item = SecsItem.L(),
        });

        Assert.Equal(6, reply.F);
        Assert.Equal(0, reply.Item!.Count);
    }

    [Fact(Timeout = 15_000)]
    public void A_form_is_not_a_report_and_a_host_cannot_define_one()
    {
        var builder = new GemEquipmentModelBuilder();

        Model(builder);

        var model = builder.Build();

        // The machine's own, so they live beside the variables rather than in the state a host can
        // edit - and S2F33 defines reports, never forms.
        Assert.Equal<byte[]>([1, 9], [.. model.StatusForms.Keys.Order()]);
        Assert.Equal<uint[]>([1, 2], [.. model.StatusForms[1]]);

        Assert.Equal(
            GemDefineReportAcknowledgement.Accepted,
            model.DefineReports([(5_000u, (IReadOnlyList<uint>)[1u])]));

        Assert.Equal<byte[]>([1, 9], [.. model.StatusForms.Keys.Order()]);

        model.Reset();

        // And a re-establish clears the reports and leaves the forms, which is the difference
        // stated as a behaviour rather than as a comment.
        Assert.Empty(model.DefinedReports);
        Assert.Equal<byte[]>([1, 9], [.. model.StatusForms.Keys.Order()]);
    }

    [Fact(Timeout = 15_000)]
    public void A_form_naming_a_variable_the_machine_has_not_got_is_caught_at_build()
    {
        var missing = new GemEquipmentModelBuilder()
            .AddStatusVariable(1, "ControlState", () => SecsItem.U1(5))
            .AddStatusForm(1, 1, 999);

        // The same check the reports get, for the same reason: a typo in a form would otherwise
        // answer S1F6 silently short a value.
        var caught = Assert.Throws<InvalidOperationException>(() => missing.Build());

        Assert.Contains("999", caught.Message, StringComparison.Ordinal);

        // And a data variable is refused too, because S1F5 and S1F7 ask for *status* - a data
        // variable there would be the mistake S1F21 exists to keep apart from S1F11.
        var wrongKind = new GemEquipmentModelBuilder()
            .AddDataVariable(10, "LotId", () => SecsItem.A("LOT-7"))
            .AddStatusForm(1, 10);

        Assert.Contains(
            "data variable",
            Assert.Throws<InvalidOperationException>(() => wrongKind.Build()).Message,
            StringComparison.Ordinal);
    }

    [Fact(Timeout = 15_000)]
    public void A_form_code_may_not_be_declared_twice_and_zero_is_a_legitimate_code()
    {
        var builder = new GemEquipmentModelBuilder()
            .AddStatusVariable(1, "ControlState", () => SecsItem.U1(5))
            .AddStatusForm(0, 1);

        // Zero is allowed, unlike the identifiers elsewhere in this builder: SFCD has no table, so
        // nothing in the reference reserves zero - and refusing it would be this library inventing
        // a rule about a byte it does not interpret.
        Assert.Single(builder.Build().StatusForms);

        Assert.Throws<ArgumentException>(() => builder.AddStatusForm(0, 1));
    }
}
