// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>
/// What a machine that is off-line does, and what it says about going there and coming back.
/// </summary>
/// <remarks>
/// Off-line is about the machine. Every test here has a host that is there and talking, but for those
/// that say it is not.
/// </remarks>
public sealed class GemControlStateTests
{
    private const uint Offline = 3_000;
    private const uint Local = 3_001;
    private const uint Remote = 3_002;

    private static void Model(GemEquipmentModelBuilder builder)
    {
        GemLink.DefaultModel(builder);
        builder.AddControlStateEvents(Offline, Local, Remote);
    }

    // ----------------------------------------------------------------- what a host is answered

    [Theory(Timeout = 15_000)]
    [InlineData(1, 1)]
    [InlineData(1, 3)]
    [InlineData(1, 11)]
    [InlineData(1, 15)]
    [InlineData(2, 25)]
    [InlineData(2, 41)]
    [InlineData(5, 5)]
    [InlineData(6, 15)]
    [InlineData(12, 1)]
    public async Task Off_line_it_aborts_whatever_it_is_asked(byte stream, byte function)
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start();
        await link.OpenAsync();

        foreach (var byTheHost in new[] { true, false })
        {
            if (byTheHost)
            {
                using var off = await link.RequestAsync(new SecsMessage(1, 15));
                Assert.Equal((1, 16), (off.S, off.F));
            }
            else
            {
                Assert.True(link.Equipment.GoOffline());
            }

            Assert.False(link.Equipment.IsOnline);
            using var reply = await link.RequestAsync(new SecsMessage(stream, function));
            Assert.Equal((stream, 0), (reply.S, reply.F));
            Assert.Null(reply.Item);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task Off_line_it_still_establishes_communications()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(configure: static o => o.DefaultControlState = GemControlState.EquipmentOffline);
        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(1, 13) { Item = SecsItem.L() });

        Assert.Equal((1, 14), (reply.S, reply.F));
        Assert.Equal((byte)GemCommunicationAcknowledgement.Accepted, reply.Item![0].FirstValueOrDefault<byte>());
        Assert.Equal(GemControlState.EquipmentOffline, link.Equipment.ControlState);
    }

    // ----------------------------------------------------------------- what it sends

    [Fact(Timeout = 15_000)]
    public async Task Off_line_it_reports_nothing_and_keeps_nothing()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(spool: new GemInMemorySpool());
        await link.OpenAsync();
        var equipment = link.Equipment;
        Assert.True(equipment.GoOffline());

        Assert.False(await equipment.TriggerEventAsync(1_000, GemLink.Token));
        Assert.False(await equipment.SetAlarmAsync(9_000, GemLink.Token));
        Assert.False(await equipment.PostExceptionAsync("E-1", "ALARM", "Vent", ["VENT"], GemLink.Token));
        Assert.Null(await equipment.SendTerminalRequestAsync("Anyone?", cancellationToken: GemLink.Token));
        Assert.False(await equipment.ReportMultiBlockNotAllowedAsync(cancellationToken: GemLink.Token));
        Assert.Equal(GemMultiBlockGrant.NoSpace, await equipment.InquireMultiBlockAsync(9, GemLink.Token));
        Assert.Equal(GemProcessProgramGrant.Busy, await equipment.InquireProcessProgramVerificationAsync(9, GemLink.Token));

        Assert.Equal(0, equipment.SpoolCountActual);
        await AssertNothingWasSentAsync(link);

        // The link goes as well, and that changes nothing: off-line is not a reason to keep a report.
        await link.DropAsync();
        await GemLink.WaitUntilAsync(() => !equipment.IsCommunicating, "the conversation to end");
        Assert.False(await equipment.TriggerEventAsync(1_000, GemLink.Token));
        Assert.Equal(0, equipment.SpoolCountActual);
    }

    [Fact(Timeout = 15_000)]
    public async Task On_line_it_keeps_its_reports_for_a_host_that_has_gone()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(spool: new GemInMemorySpool());
        await link.OpenAsync();

        await link.DropAsync();
        await GemLink.WaitUntilAsync(() => !link.Equipment.IsCommunicating, "the conversation to end");

        Assert.True(link.Equipment.IsOnline);
        Assert.False(await link.Equipment.TriggerEventAsync(1_000, GemLink.Token));
        Assert.Equal(1, link.Equipment.SpoolCountActual);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_report_still_in_the_queue_when_it_goes_off_line_stays_there()
    {
        _ = TestContext.Current.CancellationToken;
        using var gate = new OutputGate();
        await using var link = GemLink.Start(Model, static o => o.EventReportsExpectReply = false, outputGate: gate);
        await link.OpenAsync();
        await AssertEventAsync(link, Remote);

        gate.HoldNextFlush();
        var first = link.Equipment.TriggerEventAsync(1_000, GemLink.Token).AsTask();
        await gate.WhenHeld;

        // On-line when it was triggered, and off-line before the one ahead of it has gone.
        var second = link.Equipment.TriggerEventAsync(1_001, GemLink.Token).AsTask();
        Assert.True(link.Equipment.GoOffline());
        gate.Release();
        await Task.WhenAll(first, second);

        await AssertEventAsync(link, 1_000);
        await AssertEventAsync(link, Offline);
        await AssertNothingWasSentAsync(link);
    }

    // ----------------------------------------------------------------- the events

    [Fact(Timeout = 15_000)]
    public async Task The_first_host_hears_that_it_started_on_line_and_the_next_does_not()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model);
        await link.OpenAsync();

        await AssertEventAsync(link, Remote);

        await link.DeselectAsync();
        await link.SelectAsync();
        using var again = await link.EstablishAsync();

        // The next one off the same loop, so a second Remote would be in front of it.
        Assert.True(await link.Equipment.GoOnlineAsync(remote: false, GemLink.Token));
        await AssertEventAsync(link, Local);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_that_establishes_gets_its_answer_before_the_first_event()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model);
        await link.SelectAsync();
        using var denied = await link.EstablishAsync(GemCommunicationAcknowledgement.Denied);

        using var reply = await link.RequestAsync(new SecsMessage(1, 13) { Item = SecsItem.L() });
        Assert.Equal((1, 14), (reply.S, reply.F));

        await AssertEventAsync(link, Remote);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_that_asks_for_off_line_and_back_gets_each_event_behind_its_answer()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model);
        await link.OpenAsync();
        await AssertEventAsync(link, Remote);
        List<(GemControlState Previous, GemControlState Current)> told = [];
        link.Equipment.ControlStateChanged += (_, change) =>
        {
            lock (told)
            {
                told.Add((change.Previous, change.Current));
            }
        };

        using var off = await link.RequestAsync(new SecsMessage(1, 15));
        Assert.Equal((1, 16), (off.S, off.F));
        await AssertEventAsync(link, Offline);
        Assert.Equal(GemControlState.HostOffline, link.Equipment.ControlState);

        using var on = await link.RequestAsync(new SecsMessage(1, 17));
        Assert.Equal((byte)GemOnlineAcknowledgement.Accepted, on.Item!.FirstValueOrDefault<byte>());
        await AssertEventAsync(link, Remote);

        // Straight on-line: there is no host to ask for permission when the host is asking.
        Assert.Equal(
            [
                (GemControlState.OnlineRemote, GemControlState.HostOffline),
                (GemControlState.HostOffline, GemControlState.OnlineRemote),
            ],
            told);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_gets_back_the_switch_the_operator_left()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start();
        await link.OpenAsync();
        Assert.True(await link.Equipment.GoOnlineAsync(remote: false, GemLink.Token));

        using var off = await link.RequestAsync(new SecsMessage(1, 15));
        using var on = await link.RequestAsync(new SecsMessage(1, 17));

        Assert.Equal((byte)GemOnlineAcknowledgement.Accepted, on.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(GemControlState.OnlineLocal, link.Equipment.ControlState);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_operator_moves_between_local_and_remote_without_leaving_on_line()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model);
        await link.OpenAsync();
        await AssertEventAsync(link, Remote);
        List<GemControlState> seen = [];
        link.Equipment.ControlStateChanged += (_, change) => seen.Add(change.Current);

        Assert.True(await link.Equipment.GoOnlineAsync(remote: false, GemLink.Token));
        await AssertEventAsync(link, Local);
        Assert.True(await link.Equipment.GoOnlineAsync(remote: true, GemLink.Token));
        await AssertEventAsync(link, Remote);

        Assert.Equal([GemControlState.OnlineLocal, GemControlState.OnlineRemote], seen);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_attempt_to_go_on_line_is_no_event()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model, static o => o.DefaultControlState = GemControlState.EquipmentOffline);
        await link.OpenAsync();
        List<GemControlState> seen = [];
        link.Equipment.ControlStateChanged += (_, change) => seen.Add(change.Current);

        // It started off-line as well, which is nobody's event either.
        Assert.True(await link.GoOnlineAsync());
        await AssertEventAsync(link, Remote);
        Assert.True(link.Equipment.GoOffline());
        await AssertEventAsync(link, Offline);

        Assert.Equal([GemControlState.AttemptOnline, GemControlState.OnlineRemote, GemControlState.EquipmentOffline], seen);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_operator_has_that_switch_with_no_host_there()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start();

        Assert.True(await link.Equipment.GoOnlineAsync(remote: false, GemLink.Token));
        Assert.Equal(GemControlState.OnlineLocal, link.Equipment.ControlState);

        // From off-line there is a question to ask, and nobody to ask it of.
        Assert.True(link.Equipment.GoOffline());
        Assert.False(await link.Equipment.GoOnlineAsync(cancellationToken: GemLink.Token));
        Assert.Equal(GemControlState.HostOffline, link.Equipment.ControlState);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_operator_takes_a_machine_over_that_the_host_had_put_off_line()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model);
        await link.OpenAsync();
        await AssertEventAsync(link, Remote);
        using var off = await link.RequestAsync(new SecsMessage(1, 15));
        await AssertEventAsync(link, Offline);

        Assert.True(link.Equipment.GoOffline());
        await AssertEventAsync(link, Offline);
        Assert.Equal(GemControlState.EquipmentOffline, link.Equipment.ControlState);

        // And the host has lost its way back, which is the difference between the two.
        using var on = await link.RequestAsync(new SecsMessage(1, 17));
        Assert.Equal((byte)GemOnlineAcknowledgement.Refused, on.Item!.FirstValueOrDefault<byte>());
    }

    [Fact(Timeout = 15_000)]
    public async Task The_off_line_event_is_never_kept()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model, spool: new GemInMemorySpool());
        await link.OpenAsync();
        await AssertEventAsync(link, Remote);
        await link.DeselectAsync();

        Assert.True(link.Equipment.GoOffline());

        // The S1F13 comes from the same loop, behind the event.
        await link.SelectAsync();
        using var again = await link.EstablishAsync();

        Assert.Equal(0, link.Equipment.SpoolCountActual);
        await AssertNothingWasSentAsync(link);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_that_disabled_the_off_line_event_does_not_get_it()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model);
        await link.OpenAsync();
        await AssertEventAsync(link, Remote);
        using var disabled = await link.RequestAsync(new SecsMessage(2, 37)
        {
            Item = SecsItem.L(SecsItem.Boolean(false), SecsItem.L(SecsItem.U4(Offline))),
        });
        Assert.Equal((byte)GemEnableEventAcknowledgement.Accepted, disabled.Item!.FirstValueOrDefault<byte>());

        using var off = await link.RequestAsync(new SecsMessage(1, 15));
        using var on = await link.RequestAsync(new SecsMessage(1, 17));

        await AssertEventAsync(link, Remote);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_variable_that_throws_costs_its_report_and_not_the_conversation()
    {
        _ = TestContext.Current.CancellationToken;
        var broken = true;
        var logger = new RecordingLogger<GemEquipment>();
        await using var link = GemLink.Start(
            builder =>
            {
                Model(builder);
                builder.AddStatusVariable(50, "Sensor", () => broken ? throw new InvalidOperationException("no sensor") : SecsItem.U1(1), "");
            },
            static options => options.ResetLinkStateOnDisconnect = false,
            logger: logger);
        await link.SelectAsync();
        using var denied = await link.EstablishAsync(GemCommunicationAcknowledgement.Denied);
        link.Equipment.Model.DefineReports([(7_000u, new uint[] { 50 })]);
        link.Equipment.Model.LinkEventReports([(Remote, new uint[] { 7_000 })]);

        using var established = await link.RequestAsync(new SecsMessage(1, 13) { Item = SecsItem.L() });
        await GemLink.WaitUntilAsync(
            () => logger.From(LogLevel.Error).Any(static line => line.Contains("3002 for control state OnlineRemote was not reported", StringComparison.Ordinal)),
            "the report to be given up");
        await AssertNothingWasSentAsync(link);

        broken = false;
        Assert.True(await link.Equipment.GoOnlineAsync(remote: false, GemLink.Token));
        await AssertEventAsync(link, Local);
        Assert.False(link.EquipmentRunning.IsCompleted);
    }

    [Fact]
    public void The_events_are_the_machine_s_like_any_other()
    {
        var model = new GemEquipmentModelBuilder()
            .AddControlStateEvents(Offline, Local, Remote, enabledByDefault: false)
            .Build();

        Assert.Equal(new GemControlStateEvents(Offline, Local, Remote), model.ControlStateEvents);
        Assert.Equal<uint[]>([Offline, Local, Remote], [.. model.Events.Keys.Order()]);
        Assert.False(model.IsEventEnabled(Offline));
        Assert.Null(new GemEquipmentModelBuilder().Build().ControlStateEvents);

        Assert.Throws<ArgumentException>(static () => new GemEquipmentModelBuilder().AddControlStateEvents(1, 2, 1));
        Assert.Throws<InvalidOperationException>(static () => new GemEquipmentModelBuilder()
            .AddControlStateEvents(1, 2, 3)
            .AddControlStateEvents(4, 5, 6));
    }

    [Fact]
    public void The_numbers_are_those_of_CONTROLSTATE()
    {
        Assert.Equal(1, (int)GemControlState.EquipmentOffline);
        Assert.Equal(2, (int)GemControlState.AttemptOnline);
        Assert.Equal(3, (int)GemControlState.HostOffline);
        Assert.Equal(4, (int)GemControlState.OnlineLocal);
        Assert.Equal(5, (int)GemControlState.OnlineRemote);
    }

    // ----------------------------------------------------------------- asking

    [Fact(Timeout = 15_000)]
    public async Task It_asks_with_S1F1_and_waits_for_the_answer()
    {
        await using var link = GemLink.Start(Model, StartsOffline);
        await link.OpenAsync();

        var asked = link.Equipment.GoOnlineAsync(cancellationToken: TestContext.Current.CancellationToken).AsTask();
        using var question = await link.ReadAsync();
        Assert.Equal((1, 1, true), (question.Data!.S, question.Data.F, question.Header.ReplyExpected));
        Assert.Null(question.Data.Item);
        Assert.Equal(GemControlState.AttemptOnline, link.Equipment.ControlState);

        // Still off-line, to the host and to the application.
        using var aborted = await link.RequestAsync(new SecsMessage(1, 3) { Item = SecsItem.L() });
        Assert.Equal((1, 0), (aborted.S, aborted.F));
        using var refused = await link.RequestAsync(new SecsMessage(1, 17));
        Assert.Equal((byte)GemOnlineAcknowledgement.Refused, refused.Item!.FirstValueOrDefault<byte>());
        Assert.False(await link.Equipment.TriggerEventAsync(1_000, GemLink.Token));

        // And neither switch does anything but say which of the two on-line states is wanted.
        Assert.False(link.Equipment.GoOffline());
        Assert.False(await link.Equipment.GoOnlineAsync(remote: false, GemLink.Token));
        Assert.Equal(GemControlState.AttemptOnline, link.Equipment.ControlState);
        Assert.False(asked.IsCompleted);

        await link.AnswerAsync(question, 2);
        Assert.True(await asked);
        Assert.Equal(GemControlState.OnlineLocal, link.Equipment.ControlState);
        await AssertEventAsync(link, Local);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("S1F0", GemControlState.HostOffline)]
    [InlineData("S1F0", GemControlState.EquipmentOffline)]
    [InlineData("S9F3", GemControlState.HostOffline)]
    [InlineData("S1F4", GemControlState.HostOffline)]
    [InlineData("T3", GemControlState.HostOffline)]
    [InlineData("T3", GemControlState.EquipmentOffline)]
    public async Task An_attempt_that_fails_ends_off_line_where_it_was_told_to(string how, GemControlState ends)
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model, options =>
        {
            StartsOffline(options);
            options.FailedOnlineControlState = ends;
        });
        await link.OpenAsync();
        List<GemControlState> seen = [];
        link.Equipment.ControlStateChanged += (_, change) => seen.Add(change.Current);

        var asked = link.Equipment.GoOnlineAsync(cancellationToken: GemLink.Token).AsTask();
        using var question = await link.ReadAsync();

        switch (how)
        {
            case "S1F0":
                await link.AnswerAsync(question, 0);
                break;

            case "S1F4":
                await link.AnswerAsync(question, 4);
                break;

            case "S9F3":
                using (var report = new SecsMessage(9, 3, replyExpected: false) { Item = SecsItem.B(HeaderOf(question)) })
                {
                    await link.SendDataAsync(report, 0x7001);
                }

                break;

            default:
                Assert.False(asked.IsCompleted);
                await link.AdvanceUntilAsync(TimeSpan.FromSeconds(5), () => asked.IsCompleted, "T3 to expire");

                // The connection reports its own timer, off-line or not.
                using (var timeout = await link.ReadAsync())
                {
                    Assert.Equal((9, 9), (timeout.Data!.S, timeout.Data.F));
                }

                break;
        }

        Assert.False(await asked);
        Assert.Equal([GemControlState.AttemptOnline, ends], seen);

        // It was off-line before and is off-line now, which is no event: S1F18 is the next thing out.
        // Where the attempt ended is who has the next word.
        using var on = await link.RequestAsync(new SecsMessage(1, 17));
        Assert.Equal((1, 18), (on.S, on.F));
        Assert.Equal(
            ends is GemControlState.HostOffline ? GemOnlineAcknowledgement.Accepted : GemOnlineAcknowledgement.Refused,
            (GemOnlineAcknowledgement)on.Item!.FirstValueOrDefault<byte>());
    }

    [Fact(Timeout = 15_000)]
    public async Task An_attempt_ends_with_the_link()
    {
        await using var link = GemLink.Start(Model, StartsOffline);
        await link.OpenAsync();

        var asked = link.Equipment.GoOnlineAsync(cancellationToken: TestContext.Current.CancellationToken).AsTask();
        using var question = await link.ReadAsync();
        await link.DropAsync();

        Assert.False(await asked);
        Assert.Equal(GemControlState.HostOffline, link.Equipment.ControlState);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_attempt_that_is_given_up_ends_as_one_that_failed()
    {
        await using var link = GemLink.Start(Model, StartsOffline);
        await link.OpenAsync();
        using var giveUp = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        var asked = link.Equipment.GoOnlineAsync(cancellationToken: giveUp.Token).AsTask();
        using var question = await link.ReadAsync();
        await giveUp.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => asked);
        Assert.Equal(GemControlState.HostOffline, link.Equipment.ControlState);

        // The host's yes comes too late, and moves nothing.
        await link.AnswerAsync(question, 2);
        await AssertNothingWasSentAsync(link);
        Assert.Equal(GemControlState.HostOffline, link.Equipment.ControlState);

        // One cancelled before it began has asked nothing and changed nothing.
        Assert.True(link.Equipment.GoOffline());
        await AssertEventAsync(link, Offline);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => link.Equipment.GoOnlineAsync(cancellationToken: giveUp.Token).AsTask());
        Assert.Equal(GemControlState.EquipmentOffline, link.Equipment.ControlState);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_application_that_throws_at_the_attempt_does_not_leave_the_machine_in_it()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model, StartsOffline);
        await link.OpenAsync();
        link.Equipment.ControlStateChanged += static (_, _) => throw new InvalidOperationException("a broken panel");

        await Assert.ThrowsAsync<InvalidOperationException>(() => link.Equipment.GoOnlineAsync(cancellationToken: GemLink.Token).AsTask());

        Assert.Equal(GemControlState.HostOffline, link.Equipment.ControlState);
        await AssertNothingWasSentAsync(link);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_operator_does_not_overrule_a_host_that_said_off_line()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start();
        await link.OpenAsync();
        using var off = await link.RequestAsync(new SecsMessage(1, 15));

        // The operator wants it on-line already. What the switch still says is local or remote.
        Assert.False(await link.Equipment.GoOnlineAsync(remote: false, GemLink.Token));
        Assert.Equal(GemControlState.HostOffline, link.Equipment.ControlState);
        await AssertNothingWasSentAsync(link);

        using var on = await link.RequestAsync(new SecsMessage(1, 17));
        Assert.Equal(GemControlState.OnlineLocal, link.Equipment.ControlState);

        // Off and on again is a new question.
        using var again = await link.RequestAsync(new SecsMessage(1, 15));
        Assert.True(link.Equipment.GoOffline());
        Assert.True(await link.GoOnlineAsync());
        Assert.Equal(GemControlState.OnlineRemote, link.Equipment.ControlState);
    }

    // ----------------------------------------------------------------- where it starts

    [Fact(Timeout = 15_000)]
    public async Task A_machine_that_starts_in_the_attempt_asks_its_first_host()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model, static o => o.DefaultControlState = GemControlState.AttemptOnline);

        // It waits for one, and the wait is not the question: S1F13 goes first, and is refused.
        await link.SelectAsync();
        using var denied = await link.EstablishAsync(GemCommunicationAcknowledgement.Denied);
        Assert.Equal(GemControlState.AttemptOnline, link.Equipment.ControlState);

        using var established = await link.RequestAsync(new SecsMessage(1, 13) { Item = SecsItem.L() });
        using var question = await link.ReadAsync();
        Assert.Equal((1, 1), (question.Data!.S, question.Data.F));
        Assert.False(link.Equipment.GoOffline());

        await link.AnswerAsync(question, 2);
        await AssertEventAsync(link, Remote);
        Assert.Equal(GemControlState.OnlineRemote, link.Equipment.ControlState);

        // Once. The next host finds the machine as this one left it.
        await link.DeselectAsync();
        await link.SelectAsync();
        using var next = await link.EstablishAsync();
        await AssertNothingWasSentAsync(link);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_operator_can_take_a_machine_back_that_waits_for_its_first_host()
    {
        _ = TestContext.Current.CancellationToken;
        var logger = new RecordingLogger<GemEquipment>();
        await using var link = GemLink.Start(
            configure: static o => o.DefaultControlState = GemControlState.AttemptOnline,
            logger: logger);

        Assert.False(await link.Equipment.GoOnlineAsync(cancellationToken: GemLink.Token));
        Assert.True(link.Equipment.GoOffline());
        Assert.False(link.Equipment.GoOffline());

        await link.OpenAsync();
        await AssertNothingWasSentAsync(link);
        Assert.Equal(GemControlState.EquipmentOffline, link.Equipment.ControlState);

        // The switch is on again from here, and asks once.
        Assert.True(await link.GoOnlineAsync());
        await AssertNothingWasSentAsync(link);

        // And nothing was tried on the way that the gate had to stop.
        Assert.DoesNotContain(
            logger.From(LogLevel.Information),
            static line => line.Contains("did not let the equipment go on-line", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_machine_can_start_by_leaving_it_to_the_host()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model, static o => o.DefaultControlState = GemControlState.HostOffline);
        await link.OpenAsync();

        using var on = await link.RequestAsync(new SecsMessage(1, 17));
        Assert.Equal((byte)GemOnlineAcknowledgement.Accepted, on.Item!.FirstValueOrDefault<byte>());
        await AssertEventAsync(link, Remote);
    }

    // ----------------------------------------------------------------- the host's half

    [Fact(Timeout = 15_000)]
    public async Task A_host_lets_a_machine_on_line_or_does_not()
    {
        _ = TestContext.Current.CancellationToken;
        await using var pair = GemPair.Start(gem: StartsOffline);
        await pair.OpenAsync();
        var allowed = false;
        var asked = 0;
        pair.Host.OnlineRequested += (_, request) =>
        {
            Assert.True(request.IsAllowed);
            request.IsAllowed = Volatile.Read(ref allowed);
            Interlocked.Increment(ref asked);
        };

        Assert.False(await GemPair.SentAsync(pair.Equipment.GoOnlineAsync(cancellationToken: GemPair.Token)));
        Assert.Equal(GemControlState.HostOffline, pair.Equipment.ControlState);

        Assert.True(pair.Equipment.GoOffline());
        Volatile.Write(ref allowed, true);
        Assert.True(await GemPair.SentAsync(pair.Equipment.GoOnlineAsync(cancellationToken: GemPair.Token)));
        Assert.Equal(GemControlState.OnlineRemote, pair.Equipment.ControlState);
        Assert.Equal(2, asked);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_that_has_no_opinion_lets_it()
    {
        _ = TestContext.Current.CancellationToken;
        await using var pair = GemPair.Start(gem: StartsOffline);
        await pair.OpenAsync();

        Assert.True(await GemPair.SentAsync(pair.Equipment.GoOnlineAsync(cancellationToken: GemPair.Token)));
    }

    // ----------------------------------------------------------------- the link

    [Fact(Timeout = 15_000)]
    public async Task A_link_that_comes_back_leaves_the_control_state_as_it_was_left()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start();
        await link.OpenAsync();

        foreach (var expected in new[] { GemControlState.HostOffline, GemControlState.EquipmentOffline })
        {
            if (expected == GemControlState.HostOffline)
            {
                using var off = await link.RequestAsync(new SecsMessage(1, 15));
            }
            else
            {
                Assert.True(link.Equipment.GoOffline());
            }

            await link.DeselectAsync();
            Assert.Equal(expected, link.Equipment.ControlState);
            await link.SelectAsync();
            using var again = await link.EstablishAsync();
            Assert.Equal(expected, link.Equipment.ControlState);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task Equipment_that_is_disposed_leaves_the_connection_open_to_all()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start();
        Assert.NotNull(link.Connection.PrimaryGate);

        await link.Equipment.DisposeAsync();
        Assert.Null(link.Connection.PrimaryGate);
    }

    private static void StartsOffline(GemOptions options) => options.DefaultControlState = GemControlState.EquipmentOffline;

    /// <summary>The ten bytes a report of stream 9 carries.</summary>
    private static byte[] HeaderOf(HsmsMessage message)
    {
        var bytes = new byte[MessageHeader.Length];
        message.Header.WriteTo(bytes);

        return bytes;
    }

    private static async Task AssertEventAsync(GemLink link, uint expected)
    {
        using var report = await link.ReceiveAsync();
        Assert.Equal((6, 11), (report.S, report.F));
        Assert.Equal(expected, report.Item![1].FirstValueOrDefault<uint>());
    }

    /// <summary>Asks S1F13 and finds its reply the very next frame out.</summary>
    private static async Task AssertNothingWasSentAsync(GemLink link)
    {
        using var reply = await link.RequestAsync(new SecsMessage(1, 13) { Item = SecsItem.L() });
        Assert.Equal((1, 14), (reply.S, reply.F));
    }
}
