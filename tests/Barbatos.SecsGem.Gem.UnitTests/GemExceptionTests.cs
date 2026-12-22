// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>An exception's life - S5F9 to S5F18, and which end says which part of it.</summary>
public class GemExceptionTests
{
    private static void Model(GemEquipmentModelBuilder builder)
        => builder
            .AddStatusVariable(1, "ControlState", () => SecsItem.U1(5))
            .AddAlarm(new GemAlarm { Id = 900, Text = "Pressure" })
            .AddAlarm(new GemAlarm { Id = 901, Text = "Temperature" })
            .AddAlarm(new GemAlarm { Id = 902, Text = "Flow" });

    // ----------------------------------------------------------------- what the machine reports

    [Fact(Timeout = 15_000)]
    public async Task A_post_offers_its_recoveries_and_the_host_asks_for_one()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        List<GemHostExceptionEventArgs> seen = [];
        pair.Host.ExceptionReceived += (_, e) => seen.Add(e);

        (string Id, string Action)? asked = null;
        pair.Equipment.AnswerExceptionRecovery = (id, action) =>
        {
            asked = (id, action);
            return GemExceptionRecoveryResult.Accept();
        };

        Assert.True(await GemPair.SentAsync(
            pair.Equipment.PostExceptionAsync("E-1", "ALARM", "pressure spiked", ["VENT", "ABORT"], GemPair.Token)));

        var accepted = await pair.Host.RecoverExceptionAsync("E-1", "VENT", GemPair.Token);

        Assert.True(await GemPair.SentAsync(pair.Equipment.NotifyExceptionRecoveryCompleteAsync(
            "E-1",
            GemExceptionRecoveryResult.Refuse(4_000, "the valve is stuck"),
            GemPair.Token)));
        Assert.True(await GemPair.SentAsync(
            pair.Equipment.ClearExceptionAsync("E-1", "ALARM", "pressure is back", GemPair.Token)));

        await GemPair.WaitUntilAsync(() => seen.Count == 3, "the three notices to reach the host");

        Assert.True(accepted.Accepted);
        Assert.Equal(("E-1", "VENT"), asked);

        Assert.Equal(GemExceptionStage.Posted, seen[0].Stage);
        Assert.Equal("E-1", seen[0].Exception.Id);
        Assert.Equal("ALARM", seen[0].Exception.Type);
        Assert.Equal("pressure spiked", seen[0].Exception.Message);
        Assert.Equal(["VENT", "ABORT"], seen[0].Exception.Recoveries);
        Assert.Equal("ALARM E-1 pressure spiked", seen[0].Exception.ToString());
        Assert.Null(seen[0].Recovery);

        // TIMESTAMP is the machine's own clock, which under test both ends share.
        Assert.Equal(pair.Clock.GetUtcNow().UtcDateTime, seen[0].Exception.PostedAt);

        // Accepted was not recovered: how it went arrives later, and it went badly.
        Assert.Equal(GemExceptionStage.RecoveryComplete, seen[1].Stage);
        Assert.Equal("E-1", seen[1].Exception.ToString());
        Assert.False(seen[1].Recovery!.Accepted);
        Assert.Equal("refused: 4000 the valve is stuck", seen[1].Recovery!.ToString());

        Assert.Equal(GemExceptionStage.Cleared, seen[2].Stage);
        Assert.Equal("ALARM", seen[2].Exception.Type);
        Assert.Equal("pressure is back", seen[2].Exception.Message);
        Assert.Empty(seen[2].Exception.Recoveries);
        Assert.Null(seen[2].Recovery);
    }

    [Fact(Timeout = 15_000)]
    public async Task Each_notice_is_confirmed_with_a_header_and_the_machine_does_not_call_that_a_refusal()
    {
        var log = new RecordingLogger<GemEquipment>();
        await using var link = GemLink.Start(Model, logger: log);
        await link.OpenAsync();

        await CheckAsync(() => link.Equipment.PostExceptionAsync("E-1", "ALARM", "up", GemLink.Token), 9);
        await CheckAsync(() => link.Equipment.ClearExceptionAsync("E-1", "ALARM", "down", GemLink.Token), 11);
        await CheckAsync(
            () => link.Equipment.NotifyExceptionRecoveryCompleteAsync(
                "E-1",
                GemExceptionRecoveryResult.Accept(),
                GemLink.Token),
            15);

        Assert.DoesNotContain(
            log.From(LogLevel.Warning),
            message => message.Contains("The host answered S5F", StringComparison.Ordinal));

        async Task CheckAsync(Func<ValueTask<bool>> send, byte function)
        {
            var sent = send().AsTask();
            using var frame = await link.ReadAsync();
            using var notice = frame.Data!;

            Assert.Equal((5, function), (notice.S, notice.F));

            using var confirm = new SecsMessage(5, (byte)(function + 1), replyExpected: false);
            await link.SendDataAsync(confirm, frame.Header.SystemBytes);

            Assert.True(await sent.WaitAsync(TimeSpan.FromSeconds(5), GemLink.Token));
        }
    }

    [Theory(Timeout = 15_000)]
    [InlineData((byte)9)]
    [InlineData((byte)11)]
    [InlineData((byte)15)]
    public async Task The_host_confirms_with_a_header_only(byte function)
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        var raised = 0;
        pair.Host.ExceptionReceived += (_, _) => raised++;

        using var primary = new SecsMessage(5, function, replyExpected: true) { Item = Notice(function) };
        using var reply = await pair.AskHostAsync(primary);

        Assert.Equal(function + 1, reply.F);
        Assert.Null(reply.Item);
        Assert.Equal(1, raised);
    }

    [Theory(Timeout = 15_000)]
    [InlineData((byte)9, "an item short")]
    [InlineData((byte)9, "an item over")]
    [InlineData((byte)9, "a number for EXID")]
    [InlineData((byte)9, "a number for EXTYPE")]
    [InlineData((byte)9, "a number for EXMESSAGE")]
    [InlineData((byte)9, "a bare recovery")]
    [InlineData((byte)9, "a number among the recoveries")]
    [InlineData((byte)9, "nothing")]
    [InlineData((byte)11, "an item short")]
    [InlineData((byte)11, "an item over")]
    [InlineData((byte)15, "an item short")]
    [InlineData((byte)15, "an item over")]
    [InlineData((byte)15, "no ACKA")]
    [InlineData((byte)15, "an ACKA that is not one")]
    public async Task A_notice_nobody_can_read_is_confirmed_logged_and_raised_to_nobody(byte function, string shape)
    {
        var log = new RecordingLogger<GemHost>();
        await using var pair = GemPair.Start(Model, hostLogger: log);
        await pair.OpenAsync();

        var raised = 0;
        pair.Host.ExceptionReceived += (_, _) => raised++;

        SecsItem[] items = [.. Notice(function).Items];

        using var primary = new SecsMessage(5, function, replyExpected: true)
        {
            Item = shape switch
            {
                "nothing" => null,
                "an item short" => SecsItem.L(items[..^1]),
                "an item over" => SecsItem.L([.. items, SecsItem.A("more")]),
                "a number for EXID" => With(1, SecsItem.U4(1)),
                "a number for EXTYPE" => With(2, SecsItem.U4(1)),
                "a number for EXMESSAGE" => With(3, SecsItem.U4(1)),
                "a bare recovery" => With(4, SecsItem.A("VENT")),
                "a number among the recoveries" => With(4, SecsItem.L(SecsItem.A("VENT"), SecsItem.U4(1))),
                "no ACKA" => With(2, SecsItem.L()),
                _ => With(2, SecsItem.L(SecsItem.A("yes"), SecsItem.L())),
            },
        };

        using var reply = await pair.AskHostAsync(primary);

        // The confirmation is a header, so it cannot refuse; the log is where this shows.
        Assert.Equal(function + 1, reply.F);
        Assert.Null(reply.Item);
        Assert.Equal(0, raised);
        Assert.Contains(
            log.From(LogLevel.Warning),
            message => message.Contains($"S5F{function} arrived with a body", StringComparison.Ordinal));

        SecsItem With(int place, SecsItem item)
        {
            items[place] = item;
            return SecsItem.L(items);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_timestamp_that_will_not_parse_leaves_the_instant_unknown_and_the_post_standing()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        GemExceptionPost? seen = null;
        pair.Host.ExceptionReceived += (_, e) => seen = e.Exception;

        SecsItem[] items = [.. Notice(9).Items];
        items[0] = SecsItem.A("not a time");

        using var primary = new SecsMessage(5, 9, replyExpected: true) { Item = SecsItem.L(items) };
        using var reply = await pair.AskHostAsync(primary);

        Assert.Null(seen!.PostedAt);
        Assert.Equal("E-9", seen.Id);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_exception_is_not_an_alarm_and_does_not_arrive_as_one()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        var alarms = 0;
        var exceptions = 0;
        pair.Host.AlarmReceived += (_, _) => alarms++;
        pair.Host.ExceptionReceived += (_, _) => exceptions++;

        Assert.True(await GemPair.SentAsync(pair.Equipment.PostExceptionAsync("E-1", "ERROR", "", GemPair.Token)));
        await GemPair.WaitUntilAsync(() => exceptions == 1, "the exception to reach the host");
        Assert.Equal(0, alarms);

        await pair.Host.EnableAlarmAsync(true, 900, GemPair.Token);
        Assert.True(await GemPair.SentAsync(pair.Equipment.SetAlarmAsync(900, GemPair.Token)));
        await GemPair.WaitUntilAsync(() => alarms == 1, "the alarm to reach the host");
        Assert.Equal(1, exceptions);
    }

    [Theory(Timeout = 15_000)]
    [InlineData((byte)9)]
    [InlineData((byte)11)]
    [InlineData((byte)15)]
    public async Task A_notice_the_link_cannot_carry_is_spooled(byte function)
    {
        var spool = new GemInMemorySpool();
        await using var link = GemLink.Start(Model, spool: spool);

        await link.SelectAsync();
        using var denied = await link.EstablishAsync(GemCommunicationAcknowledgement.Denied);
        await GemLink.WaitUntilAsync(
            () => !link.Equipment.IsCommunicating && link.Equipment.IsSpooling,
            "the equipment to be spooling with nobody to talk to");

        // False means nothing reached the host, kept or not; the count says it was kept.
        Assert.False(await (function switch
        {
            9 => link.Equipment.PostExceptionAsync("E-4", "ALARM", "held", GemLink.Token),
            11 => link.Equipment.ClearExceptionAsync("E-4", "ALARM", "held", GemLink.Token),
            _ => link.Equipment.NotifyExceptionRecoveryCompleteAsync(
                "E-4",
                GemExceptionRecoveryResult.Accept(),
                GemLink.Token),
        }));

        Assert.Equal(1, link.Equipment.SpoolCountActual);

        var held = await spool.TryPeekAsync(GemLink.Token);

        Assert.Equal((5, function), (held!.Stream, held.Function));
        Assert.Contains(((byte)5, function), GemEquipment.SpoolableMessages);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_post_can_be_sent_without_asking_for_the_confirmation()
    {
        await using var link = GemLink.Start(Model, options => options.ExceptionPostsExpectReply = false);
        await link.OpenAsync();

        var sent = link.Equipment.PostExceptionAsync("E-6", "ALARM", "fire and forget", GemLink.Token).AsTask();

        using var frame = await link.ReadAsync();

        Assert.False(frame.Header.ReplyExpected);
        Assert.Equal((5, 9), (frame.Data!.S, frame.Data.F));

        // Bounded on the real clock: force W on and the machine waits on a T3 the fake clock never
        // advances, for a confirmation this test does not send.
        Assert.True(await sent.WaitAsync(TimeSpan.FromSeconds(5), GemLink.Token));
    }

    // ------------------------------------------------------------------- what the host asks for

    [Fact(Timeout = 15_000)]
    public async Task A_machine_nobody_told_how_refuses_both_and_says_so()
    {
        await using var pair = GemPair.Start(Model);
        await pair.OpenAsync();

        var recover = await pair.Host.RecoverExceptionAsync("E-1", "VENT", GemPair.Token);
        var abort = await pair.Host.AbortExceptionRecoveryAsync("E-1", GemPair.Token);

        Assert.False(recover.Accepted);
        Assert.Equal(38u, recover.ErrorCode);
        Assert.Contains("no handler for recovering", recover.ErrorText, StringComparison.Ordinal);
        Assert.False(abort.Accepted);
        Assert.Equal(40u, abort.ErrorCode);
        Assert.Contains("no handler for aborting", abort.ErrorText, StringComparison.Ordinal);
    }

    [Theory(Timeout = 15_000)]
    [InlineData((byte)13)]
    [InlineData((byte)17)]
    public async Task An_answer_names_the_exception_and_explains_only_a_refusal(byte function)
    {
        await using var link = GemLink.Start(Model);
        await link.OpenAsync();

        var answer = GemExceptionRecoveryResult.Accept();
        link.Equipment.AnswerExceptionRecovery = (_, _) => answer;
        link.Equipment.AnswerExceptionAbort = _ => answer;

        using var accepted = await link.RequestAsync(Ask(function));

        Assert.Equal(function + 1, accepted.F);
        Assert.Equal(SecsItem.L(SecsItem.A("E-1"), SecsItem.L(SecsItem.Boolean(true), SecsItem.L())), accepted.Item);

        answer = GemExceptionRecoveryResult.Refuse(4_001, "too late");
        using var refused = await link.RequestAsync(Ask(function));

        Assert.Equal(
            SecsItem.L(
                SecsItem.A("E-1"),
                SecsItem.L(SecsItem.Boolean(false), SecsItem.L(SecsItem.U4(4_001), SecsItem.A("too late")))),
            refused.Item);
    }

    [Theory(Timeout = 15_000)]
    [InlineData((byte)13)]
    [InlineData((byte)17)]
    public async Task A_handler_that_throws_has_decided_nothing_and_is_a_refusal(byte function)
    {
        var log = new RecordingLogger<GemEquipment>();
        await using var link = GemLink.Start(Model, logger: log);
        await link.OpenAsync();

        link.Equipment.AnswerExceptionRecovery = (_, _) => throw new InvalidOperationException("boom");
        link.Equipment.AnswerExceptionAbort = _ => throw new InvalidOperationException("boom");

        using var reply = await link.RequestAsync(Ask(function));

        Assert.False(reply.Item![1][0].FirstValueOrDefault<bool>());
        Assert.Equal(32_770u, reply.Item[1][1][0].FirstValueOrDefault<uint>());
        Assert.Contains("threw", reply.Item[1][1][1].GetString(), StringComparison.Ordinal);
        Assert.Contains(log.From(LogLevel.Error), message => message.Contains("threw", StringComparison.Ordinal));
    }

    [Theory(Timeout = 15_000)]
    [InlineData((byte)13, "nothing", "named no exception")]
    [InlineData((byte)13, "an empty name", "named no exception")]
    [InlineData((byte)13, "a name alone", "named no exception")]
    [InlineData((byte)13, "a number for the action", "named no recovery")]
    [InlineData((byte)17, "nothing", "named no exception")]
    [InlineData((byte)17, "an empty name", "named no exception")]
    public async Task A_request_that_names_nothing_is_refused_without_asking_the_handler(
        byte function,
        string shape,
        string reason)
    {
        await using var link = GemLink.Start(Model);
        await link.OpenAsync();

        var asked = 0;
        link.Equipment.AnswerExceptionRecovery = (_, _) => Count();
        link.Equipment.AnswerExceptionAbort = _ => Count();

        using var reply = await link.RequestAsync(new SecsMessage(5, function, replyExpected: true)
        {
            Item = (shape, function) switch
            {
                ("nothing", _) => null,
                ("an empty name", 17) => SecsItem.A(""),
                ("an empty name", _) => SecsItem.L(SecsItem.A(""), SecsItem.A("VENT")),
                ("a name alone", _) => SecsItem.L(SecsItem.A("E-1")),
                _ => SecsItem.L(SecsItem.A("E-1"), SecsItem.U4(1)),
            },
        });

        Assert.Equal(0, asked);
        Assert.False(reply.Item![1][0].FirstValueOrDefault<bool>());
        Assert.Equal(13u, reply.Item[1][1][0].FirstValueOrDefault<uint>());
        Assert.Contains(reason, reply.Item[1][1][1].GetString(), StringComparison.Ordinal);

        GemExceptionRecoveryResult Count()
        {
            asked++;
            return GemExceptionRecoveryResult.Accept();
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task An_abort_wrapped_in_a_list_of_one_is_read_too()
    {
        await using var link = GemLink.Start(Model);
        await link.OpenAsync();

        link.Equipment.AnswerExceptionAbort = _ => GemExceptionRecoveryResult.Accept();

        using var reply = await link.RequestAsync(new SecsMessage(5, 17, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.A("E-1")),
        });

        Assert.True(reply.Item![1][0].FirstValueOrDefault<bool>());
    }

    [Theory(Timeout = 15_000)]
    [InlineData((byte)13, "another exception")]
    [InlineData((byte)13, "no ACKA")]
    [InlineData((byte)13, "flat")]
    [InlineData((byte)13, "an item over")]
    [InlineData((byte)13, "nothing")]
    [InlineData((byte)17, "another exception")]
    [InlineData((byte)17, "no ACKA")]
    public async Task An_answer_that_cannot_be_taken_as_one_throws(byte function, string shape)
    {
        var verdict = SecsItem.L(SecsItem.Boolean(true), SecsItem.L());

        await using var pair = GemPair.Start(
            Model,
            answerEquipment: transaction => (transaction.Message.S, transaction.Message.F) == (5, function)
                ? new SecsMessage(5, (byte)(function + 1), replyExpected: false)
                {
                    Item = shape switch
                    {
                        "another exception" => SecsItem.L(SecsItem.A("E-2"), verdict),
                        "no ACKA" => SecsItem.L(SecsItem.A("E-1"), SecsItem.L(SecsItem.Boolean(), SecsItem.L())),

                        // What this library itself sent before it was held against the catalogue.
                        "flat" => SecsItem.L(
                            SecsItem.A("E-1"),
                            SecsItem.Boolean(true),
                            SecsItem.U4(0),
                            SecsItem.A("")),
                        "an item over" => SecsItem.L(SecsItem.A("E-1"), verdict, SecsItem.A("")),
                        _ => null,
                    },
                }
                : null);

        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(async () => _ = function == 13
            ? await pair.Host.RecoverExceptionAsync("E-1", "VENT", GemPair.Token)
            : await pair.Host.AbortExceptionRecoveryAsync("E-1", GemPair.Token));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a B[1] of one", true)]
    [InlineData("a U1 of nought", false)]
    [InlineData("FALSE and no list", false)]
    public async Task An_ACKA_in_another_width_is_still_an_answer(string shape, bool accepted)
    {
        await using var pair = GemPair.Start(
            Model,
            answerEquipment: transaction => transaction.Message is { S: 5, F: 13 }
                ? new SecsMessage(5, 14, replyExpected: false)
                {
                    Item = SecsItem.L(
                        SecsItem.A("E-1"),
                        shape switch
                        {
                            "a B[1] of one" => SecsItem.L(SecsItem.B(1), SecsItem.L()),
                            "a U1 of nought" => SecsItem.L(SecsItem.U1(0), SecsItem.L()),
                            _ => SecsItem.L(SecsItem.Boolean(false)),
                        }),
                }
                : null);

        await pair.OpenAsync();

        var answer = await pair.Host.RecoverExceptionAsync("E-1", "VENT", GemPair.Token);

        Assert.Equal(accepted, answer.Accepted);
        Assert.Equal(accepted ? 0u : null, answer.ErrorCode);
    }

    // -------------------------------------------------- S5F5, several identifiers in one item

    [Theory(Timeout = 15_000)]
    [InlineData("a vector")]
    [InlineData("a wide vector")]
    [InlineData("a signed vector")]
    [InlineData("a list")]
    public async Task Every_alarm_a_host_names_is_answered_however_it_wrote_them(string shape)
    {
        await using var link = GemLink.Start(Model);
        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(5, 5, replyExpected: true)
        {
            Item = shape switch
            {
                "a vector" => SecsItem.U4(902, 900),
                "a wide vector" => SecsItem.U8(902, 900),
                "a signed vector" => SecsItem.I2(902, 900),
                _ => SecsItem.L(SecsItem.U4(902), SecsItem.U4(900)),
            },
        });

        // Read as one value the vector was its first alarm, and the second went missing unsaid.
        Assert.Equal([902u, 900u], reply.Item!.Items.ToArray().Select(row => row[1].FirstValueOrDefault<uint>()));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_empty_item_asks_for_every_alarm_and_a_negative_one_keeps_its_place()
    {
        await using var link = GemLink.Start(Model);
        await link.OpenAsync();

        using var all = await link.RequestAsync(new SecsMessage(5, 5, replyExpected: true) { Item = SecsItem.U4() });
        Assert.Equal(3, all.Item!.Count);

        using var some = await link.RequestAsync(new SecsMessage(5, 5, replyExpected: true) { Item = SecsItem.I4(-1, 901) });
        Assert.Equal(2, some.Item!.Count);
        Assert.Equal(0, some.Item[0].Count);
        Assert.Equal(901u, some.Item[1][1].FirstValueOrDefault<uint>());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_vector_and_a_list_of_the_same_identifiers_are_the_same_question()
    {
        await using var link = GemLink.Start(Model);
        await link.OpenAsync();

        // S1F11, because its answer echoes the identifier: a negative one wrapped round comes back
        // as a number the host never sent.
        using var vector = await link.RequestAsync(
            new SecsMessage(1, 11, replyExpected: true) { Item = SecsItem.I4(-1, 1) });
        using var list = await link.RequestAsync(
            new SecsMessage(1, 11, replyExpected: true) { Item = SecsItem.L(SecsItem.I4(-1), SecsItem.I4(1)) });

        Assert.Equal(2, vector.Item!.Count);
        Assert.Equal(list.Item, vector.Item);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_host_writes_the_alarms_it_asks_about_in_one_item()
    {
        SecsItem? asked = null;

        await using var pair = GemPair.Start(
            Model,
            answerEquipment: transaction =>
            {
                if (transaction.Message is not { S: 5, F: 5 } request)
                {
                    return null;
                }

                asked = SecsItem.Decode(request.Item!.ToByteArray());

                return new SecsMessage(5, 6, replyExpected: false)
                {
                    Item = SecsItem.L(
                        SecsItem.L(SecsItem.B(0), SecsItem.U4(901), SecsItem.A("Temperature")),
                        SecsItem.L(SecsItem.B(0), SecsItem.U4(900), SecsItem.A("Pressure"))),
                };
            });

        await pair.OpenAsync();

        await pair.Host.ListAlarmsAsync([901, 900], GemPair.Token);
        Assert.Equal(SecsItem.U4(901, 900), asked);

        await pair.Host.ListAlarmsAsync([], GemPair.Token);
        Assert.Equal(SecsItem.U4(), asked);

        // One ALID no U4 holds takes them all to U8: an item has one format.
        await pair.Host.ListAlarmsAsync([900, 1UL + uint.MaxValue], GemPair.Token);
        Assert.Equal(SecsItem.U8(900, 1UL + uint.MaxValue), asked);
    }

    // ----------------------------------------------------------------------------- the bodies

    private static SecsMessage Ask(byte function) => new(5, function, replyExpected: true)
    {
        Item = function == 13 ? SecsItem.L(SecsItem.A("E-1"), SecsItem.A("VENT")) : SecsItem.A("E-1"),
    };

    private static SecsItem Notice(byte function)
    {
        var at = SecsItem.A("2026010100000000");
        var id = SecsItem.A("E-9");

        return function switch
        {
            9 => SecsItem.L(at, id, SecsItem.A("ALARM"), SecsItem.A("text"), SecsItem.L(SecsItem.A("VENT"))),
            11 => SecsItem.L(at, id, SecsItem.A("ALARM"), SecsItem.A("text")),
            _ => SecsItem.L(at, id, SecsItem.L(SecsItem.Boolean(true), SecsItem.L())),
        };
    }
}
