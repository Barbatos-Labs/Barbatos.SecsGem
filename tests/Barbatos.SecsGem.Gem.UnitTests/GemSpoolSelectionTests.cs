// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>S2F43, which chooses what is held for a host that is away.</summary>
/// <remarks>
/// For a hundred chapters this library read it backwards, as the messages <em>not</em> to hold. Both
/// ends agreed, so nothing here noticed.
/// </remarks>
public class GemSpoolSelectionTests
{
    private static readonly (byte, byte)[] Stream5 = [(5, 1), (5, 9), (5, 11), (5, 15)];

    private static SecsItem Stream(byte stream, params byte[] functions)
        => SecsItem.L(SecsItem.U1(stream), SecsItem.L([.. functions.Select(function => SecsItem.U1(function))]));

    private static async Task<SecsMessage> SelectAsync(GemLink link, SecsItem? body)
        => await link.RequestAsync(new SecsMessage(2, 43, replyExpected: true) { Item = body });

    private static async Task<GemLink> OpenAsync()
    {
        var link = GemLink.Start(spool: new GemInMemorySpool());
        await link.OpenAsync();
        return link;
    }

    [Fact(Timeout = 15_000)]
    public async Task What_is_named_is_held_and_what_is_not_named_is_not()
    {
        await using var pair = GemPair.Start(spool: new GemInMemorySpool());
        await pair.OpenAsync();

        // Everything it can hold, until somebody chooses.
        Assert.Equal(GemEquipment.SpoolableMessages.Order(), pair.Equipment.SpooledMessages.Order());

        var reply = await GemPair.SentAsync(
            pair.Host.SelectSpoolingAsync([new GemSpoolSelection(6, [11]), new GemSpoolSelection(5, [])], GemPair.Token));

        Assert.True(reply.IsAccepted);
        Assert.Empty(reply.Errors);

        // One function by name and one stream whole. Stream 6's others are off because the message
        // did not mention them.
        Assert.Equal([.. Stream5, ((byte)6, (byte)11)], pair.Equipment.SpooledMessages.Order());

        // The next one replaces it and adds nothing to it.
        Assert.True((await GemPair.SentAsync(
            pair.Host.SelectSpoolingAsync([new GemSpoolSelection(6, [1, 3])], GemPair.Token))).IsAccepted);

        Assert.Equal([((byte)6, (byte)1), ((byte)6, (byte)3)], pair.Equipment.SpooledMessages.Order());

        // And naming nothing holds nothing.
        Assert.True((await GemPair.SentAsync(pair.Host.SelectSpoolingAsync([], GemPair.Token))).IsAccepted);
        Assert.Empty(pair.Equipment.SpooledMessages);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(1, 1, GemSpoolStreamAcknowledgement.NotAllowed)]
    [InlineData(2, 17, GemSpoolStreamAcknowledgement.NotAllowed)]
    [InlineData(10, 1, GemSpoolStreamAcknowledgement.NotAllowed)]
    [InlineData(77, 1, GemSpoolStreamAcknowledgement.UnknownStream)]
    [InlineData(6, 99, GemSpoolStreamAcknowledgement.UnknownFunction)]
    [InlineData(5, 13, GemSpoolStreamAcknowledgement.UnknownFunction)]
    [InlineData(6, 0, GemSpoolStreamAcknowledgement.UnknownFunction)]
    [InlineData(6, 12, GemSpoolStreamAcknowledgement.SecondaryFunction)]
    public async Task One_stream_in_error_refuses_the_message_and_only_it_is_listed(
        byte stream,
        byte function,
        GemSpoolStreamAcknowledgement reason)
    {
        await using var pair = GemPair.Start(spool: new GemInMemorySpool());
        await pair.OpenAsync();
        await pair.Host.SelectSpoolingAsync([new GemSpoolSelection(5, [])], GemPair.Token);

        var reply = await GemPair.SentAsync(pair.Host.SelectSpoolingAsync(
            [new GemSpoolSelection(6, [11]), new GemSpoolSelection(stream, [function])],
            GemPair.Token));

        Assert.Equal(GemSpoolSelectionAcknowledgement.Rejected, reply.Acknowledgement);

        var error = Assert.Single(reply.Errors);
        Assert.Equal((stream, reason), (error.Stream, error.Acknowledgement));

        // The function is named when the function is the fault, and not when the stream is.
        Assert.Equal<byte?[]>(
            reason is GemSpoolStreamAcknowledgement.NotAllowed or GemSpoolStreamAcknowledgement.UnknownStream ? [] : [function],
            [.. error.Functions]);

        // The stream that was right is not in force either.
        Assert.Equal(Stream5, pair.Equipment.SpooledMessages.Order());
    }

    [Fact(Timeout = 15_000)]
    public async Task Every_function_in_error_is_named_and_a_mixed_fault_is_not_called_a_reply()
    {
        await using var pair = GemPair.Start(spool: new GemInMemorySpool());
        await pair.OpenAsync();

        var reply = await GemPair.SentAsync(
            pair.Host.SelectSpoolingAsync([new GemSpoolSelection(6, [12, 11, 99])], GemPair.Token));

        var error = Assert.Single(reply.Errors);
        Assert.Equal(GemSpoolStreamAcknowledgement.UnknownFunction, error.Acknowledgement);
        Assert.Equal<byte?[]>([12, 99], [.. error.Functions]);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("nothing")]
    [InlineData("text")]
    [InlineData("an entry that is text")]
    [InlineData("an entry with nothing in it")]
    [InlineData("a stream past one byte")]
    public async Task A_selection_with_no_stream_to_name_is_refused_and_changes_nothing(string shape)
    {
        await using var link = await OpenAsync();

        using var reply = await SelectAsync(link, shape switch
        {
            "nothing" => null,
            "text" => SecsItem.A("not a list of streams"),
            "an entry that is text" => SecsItem.L(Stream(6, 11), SecsItem.A("nonsense")),
            "an entry with nothing in it" => SecsItem.L(Stream(6, 11), SecsItem.L()),
            _ => SecsItem.L(Stream(6, 11), SecsItem.L(SecsItem.U2(262), SecsItem.L())),
        });

        // Unreadable, where an empty list is an instruction. Told apart, because the empty one turns
        // spooling off.
        Assert.Equal(SecsItem.B(1), reply.Item![0]);
        Assert.Equal(0, reply.Item[1].Count);
        Assert.Equal(GemEquipment.SpoolableMessages.Count, link.Equipment.SpooledMessages.Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_function_nobody_can_read_keeps_its_place_and_does_not_become_the_whole_stream()
    {
        await using var link = await OpenAsync();

        using (var one = await SelectAsync(link, SecsItem.L(SecsItem.L(
            SecsItem.U1(6),
            SecsItem.L(SecsItem.U1(), SecsItem.U1(11), SecsItem.U1(8))))))
        {
            var error = one.Item![1][0];

            Assert.Equal(SecsItem.B(1), one.Item[0]);
            Assert.Equal((SecsItem.U1(6), SecsItem.B(3)), (error[0], error[1]));
            Assert.Equal([0, 1], error[2].Items.ToArray().Select(item => item.Count));
        }

        // And no list of functions at all is not an empty one.
        using var bare = await SelectAsync(link, SecsItem.L(SecsItem.U1(6)));
        Assert.Equal((SecsItem.U1(6), SecsItem.B(3)), (bare.Item![1][0][0], bare.Item[1][0][1]));

        Assert.Equal(GemEquipment.SpoolableMessages.Count, link.Equipment.SpooledMessages.Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_report_nobody_selected_is_dropped_and_logged_and_a_selected_one_is_held()
    {
        var log = new RecordingLogger<GemEquipment>();
        await using var link = GemLink.Start(spool: new GemInMemorySpool(), logger: log);

        // Refused, so the equipment spools with nobody to talk to. First, because it consumes the
        // S1F13 the equipment sends on seeing Selected.
        await link.SelectAsync();

        using (await link.EstablishAsync(GemCommunicationAcknowledgement.Denied))
        {
        }

        await GemLink.WaitUntilAsync(
            () => !link.Equipment.IsCommunicating && link.Equipment.IsSpooling,
            "the equipment to be spooling with nobody to talk to");

        using (await SelectAsync(link, SecsItem.L(Stream(5))))
        {
        }

        Assert.False(await link.Equipment.TriggerEventAsync(1_001, GemLink.Token));
        Assert.Equal(0, link.Equipment.SpoolCountActual);
        Assert.Contains(
            log.From(LogLevel.Information),
            message => message.Contains("S6F11 was dropped", StringComparison.Ordinal));

        using (await SelectAsync(link, SecsItem.L(Stream(6, 11))))
        {
        }

        Assert.False(await link.Equipment.TriggerEventAsync(1_001, GemLink.Token));
        Assert.Equal(1, link.Equipment.SpoolCountActual);
    }

    [Fact(Timeout = 15_000)]
    public async Task Everything_the_machine_holds_is_in_the_list_of_what_it_can_hold()
    {
        var spool = new GemInMemorySpool();
        await using var link = GemLink.Start(spool: spool);

        await link.SelectAsync();

        using (await link.EstablishAsync(GemCommunicationAcknowledgement.Denied))
        {
        }

        await GemLink.WaitUntilAsync(() => !link.Equipment.IsCommunicating, "the equipment to have nobody to talk to");

        var equipment = link.Equipment;
        var token = GemLink.Token;

        await equipment.SetAlarmAsync(9_000, token);
        await equipment.PostExceptionAsync("E-1", "ALARM", "text", ["VENT"], token);
        await equipment.ClearExceptionAsync("E-1", "ALARM", "gone", token);
        await equipment.NotifyExceptionRecoveryCompleteAsync("E-1", GemExceptionRecoveryResult.Accept(), token);
        await equipment.SendDiscreteVariableDataAsync(1_000, token);
        await equipment.SendFormattedVariableDataAsync(1, new GemDiscreteData(1_000, []), token);
        await equipment.TriggerEventAsync(1_001, token);

        List<(byte, byte)> held = [];

        while (await spool.TryPeekAsync(token) is { } message)
        {
            held.Add((message.Stream, message.Function));
            await spool.RemoveHeadAsync(token);
        }

        // Written out, because what is not in the list is not held and the two would agree about
        // anything. The other three are S6F1 and S6F27, which take a trace to send, and S6F13,
        // which takes the place of S6F11.
        (byte, byte)[] sent = [(5, 1), (5, 9), (5, 11), (5, 15), (6, 3), (6, 9), (6, 11)];

        Assert.Equal(sent, held.Distinct().Order());
        Assert.Equal(sent.Append(((byte)6, (byte)1)).Append(((byte)6, (byte)13)).Append(((byte)6, (byte)27)).Order(), GemEquipment.SpoolableMessages.Order());
    }

    [Fact(Timeout = 15_000)]
    public async Task The_machine_can_choose_and_put_a_host_s_choice_back()
    {
        await using var link = await OpenAsync();

        link.Equipment.SelectSpooledMessages([(6, 11)]);
        Assert.Equal([((byte)6, (byte)11)], link.Equipment.SpooledMessages);

        var thrown = Assert.Throws<ArgumentException>(() => link.Equipment.SelectSpooledMessages([(6, 1), (1, 1)]));
        Assert.Contains("S1F1", thrown.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentNullException>(() => link.Equipment.SelectSpooledMessages(null!));

        Assert.Equal([((byte)6, (byte)11)], link.Equipment.SpooledMessages);
    }

    // ------------------------------------------------------------- what a host reads

    private static async Task<GemSpoolSelectionReply> ReadAsync(Func<SecsItem> body)
    {
        await using var pair = GemPair.Start(
            spool: new GemInMemorySpool(),
            answerEquipment: request => request is { S: 2, F: 43 }
                ? new SecsMessage(2, 44, replyExpected: false) { Item = body() }
                : null);

        await pair.OpenAsync();

        return await GemPair.SentAsync(pair.Host.SelectSpoolingAsync([new GemSpoolSelection(6, [11])], GemPair.Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task Every_stream_the_machine_answered_for_keeps_its_place()
    {
        var reply = await ReadAsync(() => SecsItem.L(SecsItem.B(1), SecsItem.L(
            SecsItem.L(SecsItem.U1(6), SecsItem.B(3), SecsItem.L(SecsItem.A("x"), SecsItem.U1(12))),
            SecsItem.L(SecsItem.U2(300), SecsItem.B(1), SecsItem.L()),
            SecsItem.U1(5),
            SecsItem.L(SecsItem.U1(7), SecsItem.B(0)),
            SecsItem.L(SecsItem.U1(8), SecsItem.B(40), SecsItem.U1(3)),
            SecsItem.L())));

        Assert.Equal<byte?[]>([6, null, 5, 7, 8, null], [.. reply.Errors.Select(error => error.Stream)]);

        // The table has no nought: a machine that lists a stream and finds nothing wrong with it has
        // not said anything this end can name.
        Assert.Equal<GemSpoolStreamAcknowledgement[]>(
            [
                GemSpoolStreamAcknowledgement.UnknownFunction, GemSpoolStreamAcknowledgement.NotAllowed,
                GemSpoolStreamAcknowledgement.Other, GemSpoolStreamAcknowledgement.Other,
                GemSpoolStreamAcknowledgement.Other, GemSpoolStreamAcknowledgement.Other,
            ],
            [.. reply.Errors.Select(error => error.Acknowledgement)]);

        Assert.Equal<byte?[]>([null, 12], [.. reply.Errors[0].Functions]);
        Assert.Equal<byte?[]>([3], [.. reply.Errors[4].Functions]);
        Assert.Empty(reply.Errors[1].Functions);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(0, GemSpoolSelectionAcknowledgement.Accepted)]
    [InlineData(1, GemSpoolSelectionAcknowledgement.Rejected)]
    [InlineData(2, GemSpoolSelectionAcknowledgement.Other)]
    [InlineData(40, GemSpoolSelectionAcknowledgement.Other)]
    public async Task A_reserved_code_folds_onto_the_boundary(byte code, GemSpoolSelectionAcknowledgement expected)
    {
        var reply = await ReadAsync(() => SecsItem.L(SecsItem.B(code), SecsItem.L()));

        Assert.Equal(expected, reply.Acknowledgement);
        Assert.Equal(code == 0, reply.IsAccepted);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_reply_that_is_not_a_code_and_a_list_throws()
    {
        await Assert.ThrowsAsync<SecsException>(() => ReadAsync(() => SecsItem.B(0)));
        await Assert.ThrowsAsync<SecsException>(() => ReadAsync(() => SecsItem.L(SecsItem.B(0), SecsItem.U1(6))));
    }
}
