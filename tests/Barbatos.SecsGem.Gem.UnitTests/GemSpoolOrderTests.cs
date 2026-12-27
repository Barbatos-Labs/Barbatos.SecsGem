// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>
/// The states of the spool: active from the loss of the host until the host has had the last message, with
/// everything new behind what is held, and the three events that say so.
/// </summary>
public sealed class GemSpoolOrderTests
{
    private const uint Activated = 1;
    private const uint Deactivated = 2;
    private const uint Failure = 3;

    private static void Model(GemEquipmentModelBuilder builder)
        => builder
            .AddEvent(10, "First")
            .AddEvent(11, "Second")
            .AddEvent(12, "Third")
            .AddEvent(13, "Fourth")
            .AddStatusVariable(1, "Level", static () => SecsItem.F8(1d))
            .AddAlarm(new GemAlarm { Id = 900, Text = "Pressure" });

    private static void ModelWithEvents(GemEquipmentModelBuilder builder)
    {
        Model(builder);
        builder.AddSpoolEvents(Activated, Deactivated, Failure);
    }

    // ----------------------------------------------------------------- order

    [Fact(Timeout = 15_000)]
    public async Task A_new_report_goes_behind_the_ones_the_host_has_not_had()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = await LostAsync(Model);
        await TriggerAsync(link, 10, isSent: false);

        await link.OpenAsync();
        await TriggerAsync(link, 11, isSent: false);
        Assert.False(await link.Equipment.SetAlarmAsync(900, GemLink.Token));
        Assert.False(await link.Equipment.PostExceptionAsync("E-1", "Process", "too hot", GemLink.Token));
        await AssertQuietAsync(link);

        await AskAsync(link, GemSpooledDataRequest.Transmit);
        await AssertEventsAsync(link, 10, 11);
        using var alarm = await link.ReceiveAsync();
        Assert.Equal((5, 1), (alarm.S, alarm.F));
        using var exception = await link.ReceiveAsync();
        Assert.Equal((5, 9), (exception.S, exception.F));

        await WaitForAsync(link, GemSpoolState.Inactive);
        Assert.Null(link.Equipment.SpoolStartTime);
        var sending = link.Equipment.TriggerEventAsync(12, GemLink.Token).AsTask();
        await AssertEventsAsync(link, 12);
        Assert.True(await sending);
    }

    [Fact(Timeout = 15_000)]
    public async Task What_is_not_held_waits_for_the_spool_too()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = await LostAsync(Model);
        await TriggerAsync(link, 10, isSent: false);
        await link.OpenAsync();

        // GEM has everything but stream 1 dropped here, and that goes for the packages that share the link.
        Assert.False(await link.Equipment.SynchronizeClockAsync(GemLink.Token).AsTask().WaitAsync(TimeSpan.FromSeconds(5), GemLink.Token));
        using var map = new SecsMessage(12, 3, replyExpected: true) { Item = SecsItem.L() };
        await Assert.ThrowsAsync<SecsException>(async () => await link.Connection.SendAsync(map, GemLink.Token).AsTask().WaitAsync(TimeSpan.FromSeconds(5), GemLink.Token));

        using var areYouThere = new SecsMessage(1, 1, replyExpected: true);
        var asking = link.Connection.SendAsync(areYouThere, GemLink.Token).AsTask();
        using var question = await link.ReceiveAsync(body: SecsItem.L());
        Assert.Equal((1, 1), (question.S, question.F));
        using var there = await asking;

        await AskAsync(link, GemSpooledDataRequest.Purge);
        var allowed = link.Connection.SendAsync(map, GemLink.Token).AsTask();
        using var sent = await link.ReceiveAsync(body: SecsItem.L());
        Assert.Equal((12, 3), (sent.S, sent.F));
        using var answer = await allowed;
    }

    [Fact(Timeout = 15_000)]
    public async Task Going_off_line_is_not_said_in_front_of_what_is_held()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = await LostAsync(static builder =>
        {
            Model(builder);
            builder.AddControlStateEvents(20, 21, 22, enabledByDefault: false);
        });
        await TriggerAsync(link, 10, isSent: false);
        await link.OpenAsync();
        using var enabled = await link.RequestAsync(new SecsMessage(2, 37)
        {
            Item = SecsItem.L(SecsItem.Boolean(true), SecsItem.L(SecsItem.U4(20))),
        });
        Assert.Equal(0, enabled.Item!.FirstValueOrDefault<byte>());

        Assert.True(link.Equipment.GoOffline());
        using var aborted = await link.RequestAsync(new SecsMessage(1, 3) { Item = SecsItem.L() });
        Assert.Equal((1, 0), (aborted.S, aborted.F));
        Assert.Equal(1, link.Equipment.SpoolCountActual);
    }

    // ----------------------------------------------------------------- when it starts and ends

    [Fact(Timeout = 15_000)]
    public async Task Losing_the_host_starts_it_and_the_event_is_the_oldest_message()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = await LostAsync(ModelWithEvents);
        await WaitForAsync(link, GemSpoolState.Active);
        var since = link.Clock.GetUtcNow();
        Assert.Equal(since, link.Equipment.SpoolStartTime);

        link.Clock.Advance(TimeSpan.FromSeconds(1));
        await TriggerAsync(link, 10, isSent: false);
        Assert.Equal(since, link.Equipment.SpoolStartTime);
        Assert.Equal(2, link.Equipment.SpoolCountTotal);

        await link.OpenAsync();
        await AskAsync(link, GemSpooledDataRequest.Transmit);
        await AssertEventsAsync(link, Activated, 10, Deactivated);
        Assert.Equal(GemSpoolState.Inactive, link.Equipment.SpoolState);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_machine_that_never_had_a_host_starts_with_its_first_report()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(ModelWithEvents, spool: new GemInMemorySpool());
        await link.SelectAsync();
        using var denied = await link.EstablishAsync(GemCommunicationAcknowledgement.Denied);
        Assert.Equal(GemSpoolState.Inactive, link.Equipment.SpoolState);

        await TriggerAsync(link, 10, isSent: false);
        Assert.Equal(GemSpoolState.Active, link.Equipment.SpoolState);

        using var establish = await link.RequestAsync(new SecsMessage(1, 13) { Item = SecsItem.L() });
        await AskAsync(link, GemSpooledDataRequest.Transmit);
        await AssertEventsAsync(link, Activated, 10, Deactivated);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_link_that_goes_before_there_was_a_host_starts_nothing()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(ModelWithEvents, spool: new GemInMemorySpool());
        await link.SelectAsync();
        using var denied = await link.EstablishAsync(GemCommunicationAcknowledgement.Denied);
        await link.DeselectAsync();

        await link.OpenAsync();
        var sending = link.Equipment.TriggerEventAsync(10, GemLink.Token).AsTask();
        await AssertEventsAsync(link, 10);
        Assert.True(await sending);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_purge_ends_it_and_the_event_follows_the_answer()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = await LostAsync(ModelWithEvents);
        await link.OpenAsync();

        await AskAsync(link, GemSpooledDataRequest.Purge);
        await AssertEventsAsync(link, Deactivated);
        Assert.Equal(GemSpoolState.Inactive, link.Equipment.SpoolState);
        await AssertQuietAsync(link);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_host_that_missed_nothing_has_nothing_to_ask_for(bool isReported)
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(
            static builder =>
            {
                Model(builder);
                builder.AddSpoolEvents(Activated, Deactivated, Failure, enabledByDefault: false);
            },
            static options => options.ResetLinkStateOnDisconnect = false,
            spool: new GemInMemorySpool());
        await link.OpenAsync();

        if (isReported)
        {
            using var enabled = await link.RequestAsync(new SecsMessage(2, 37)
            {
                Item = SecsItem.L(SecsItem.Boolean(true), SecsItem.L(SecsItem.U4(Deactivated))),
            });
        }

        await link.DeselectAsync();
        await WaitForAsync(link, GemSpoolState.Active);
        Assert.Equal(0, link.Equipment.SpoolCountActual);
        await link.OpenAsync();
        await WaitForAsync(link, GemSpoolState.Inactive);

        if (isReported)
        {
            await AssertEventsAsync(link, Deactivated);
        }

        var sending = link.Equipment.TriggerEventAsync(10, GemLink.Token).AsTask();
        await AssertEventsAsync(link, 10);
        Assert.True(await sending);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_off_line_machine_that_loses_its_host_holds_nothing()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(ModelWithEvents, spool: new GemInMemorySpool());
        await link.OpenAsync();
        Assert.True(link.Equipment.GoOffline());
        await link.DeselectAsync();
        await WaitForAsync(link, GemSpoolState.Active);

        Assert.Equal(0, link.Equipment.SpoolCountActual);
        await link.OpenAsync();
        await WaitForAsync(link, GemSpoolState.Inactive);
        await link.GoOnlineAsync();
        var sending = link.Equipment.TriggerEventAsync(10, GemLink.Token).AsTask();
        await AssertEventsAsync(link, 10);
        Assert.True(await sending);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task What_ended_off_line_is_not_reported_by_a_machine_that_is_on_line_since(bool isOffline)
    {
        _ = TestContext.Current.CancellationToken;
        using var going = new ManualResetEventSlim(isOffline is false);
        var log = new WaitingLogger("Active -> Inactive", going);
        await using var link = GemLink.Start(ModelWithEvents, spool: new GemInMemorySpool(), logger: log);
        await link.OpenAsync();
        link.Equipment.SelectSpooledMessages([(5, 1)]);

        if (isOffline)
        {
            Assert.True(link.Equipment.GoOffline());
        }

        await link.DeselectAsync();
        await WaitForAsync(link, GemSpoolState.Active);
        await link.OpenAsync();

        if (isOffline)
        {
            // The spool is ending, and the machine's loop has not come to the event yet.
            Assert.True(log.Reached.Wait(TimeSpan.FromSeconds(10), GemLink.Token));
            Assert.True(await link.GoOnlineAsync());
            going.Set();
        }
        else
        {
            await AssertEventsAsync(link, Deactivated);
        }

        await WaitForAsync(link, GemSpoolState.Inactive);
        await AssertQuietAsync(link);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_event_is_held_only_when_events_are()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(ModelWithEvents, spool: new GemInMemorySpool());
        await link.OpenAsync();
        link.Equipment.SelectSpooledMessages([(5, 1)]);
        await link.DeselectAsync();
        await WaitForAsync(link, GemSpoolState.Active);

        Assert.Equal(0, link.Equipment.SpoolCountActual);
        Assert.False(await link.Equipment.SetAlarmAsync(900, GemLink.Token));
        Assert.Equal(1, link.Equipment.SpoolCountActual);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_variable_that_cannot_be_read_costs_the_event_and_nothing_else()
    {
        _ = TestContext.Current.CancellationToken;
        var log = new RecordingLogger<GemEquipment>();
        await using var link = GemLink.Start(
            static builder =>
            {
                ModelWithEvents(builder);
                builder.AddStatusVariable(2, "Broken", static () => throw new InvalidOperationException("no sensor")).AddReport(5, 2);
            },
            static options => options.ResetLinkStateOnDisconnect = false,
            spool: new GemInMemorySpool(),
            logger: log);
        await link.OpenAsync();
        using var linked = await link.RequestAsync(new SecsMessage(2, 35)
        {
            Item = SecsItem.L(SecsItem.U4(1), SecsItem.L(
                SecsItem.L(SecsItem.U4(Activated), SecsItem.L(SecsItem.U4(5))),
                SecsItem.L(SecsItem.U4(Deactivated), SecsItem.L(SecsItem.U4(5))))),
        });
        Assert.Equal(0, linked.Item!.FirstValueOrDefault<byte>());
        await link.DeselectAsync();
        await WaitForAsync(link, GemSpoolState.Active);
        await TriggerAsync(link, 10, isSent: false);
        Assert.Equal(1, link.Equipment.SpoolCountActual);

        await link.OpenAsync();
        await AskAsync(link, GemSpooledDataRequest.Transmit);
        await AssertEventsAsync(link, 10);
        await GemLink.WaitUntilAsync(
            () => log.From(LogLevel.Error).Any(static line => line.Contains("event 2 of the spool was not reported", StringComparison.Ordinal)),
            "the second event to be given up");
        Assert.Contains(log.From(LogLevel.Error), static line => line.Contains("event 1, that spooling began, was not held", StringComparison.Ordinal));
        Assert.False(link.EquipmentRunning.IsCompleted);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_restart_goes_on_with_what_was_active()
    {
        var token = TestContext.Current.CancellationToken;
        var spool = new GemInMemorySpool();
        using (var held = new SecsMessage(6, 11, replyExpected: true) { Item = SecsItem.L(SecsItem.U4(1), SecsItem.U4(10), SecsItem.L()) })
        {
            Assert.True(await spool.TryAppendAsync(GemSpooledMessage.From(held, DateTimeOffset.UnixEpoch), token));
        }

        await using var link = GemLink.Start(ModelWithEvents, spool: spool);
        await WaitForAsync(link, GemSpoolState.Active);
        await link.OpenAsync();
        await TriggerAsync(link, 11, isSent: false);
        await AskAsync(link, GemSpooledDataRequest.Transmit);
        await AssertEventsAsync(link, 10, 11, Deactivated);
    }

    // ----------------------------------------------------------------- full

    [Fact(Timeout = 15_000)]
    public async Task Full_lasts_until_it_is_empty_and_leaves_no_gap()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = await LostAsync(Model, new GemInMemorySpool(capacity: 2), static options => options.MaxSpoolTransmit = 1);

        foreach (var eventId in new uint[] { 10, 11, 12 })
        {
            await TriggerAsync(link, eventId, isSent: false);
        }

        Assert.Equal((2, 3, 1), Counts(link));
        await link.OpenAsync();
        await AskAsync(link, GemSpooledDataRequest.Transmit);
        await AssertEventsAsync(link, 10);
        await GemLink.WaitUntilAsync(() => link.Equipment.SpoolCountActual == 1, "the first to leave the spool");

        // There is room, and 13 without 12 would be a gap nobody could see.
        Assert.Equal(GemSpoolState.Full, link.Equipment.SpoolState);
        await TriggerAsync(link, 13, isSent: false);
        Assert.Equal((1, 4, 2), Counts(link));
        await AssertQuietAsync(link);

        await AskAsync(link, GemSpooledDataRequest.Transmit);
        await AssertEventsAsync(link, 11);
        await WaitForAsync(link, GemSpoolState.Inactive);

        // And the next one starts with room.
        await link.DeselectAsync();
        await WaitForAsync(link, GemSpoolState.Active);
        await TriggerAsync(link, 10, isSent: false);
        Assert.Equal((1, 1, 0), Counts(link));
    }

    [Fact(Timeout = 15_000)]
    public async Task What_makes_room_for_a_newer_one_while_it_is_sent_is_not_lost_and_takes_nobody_with_it()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = await LostAsync(Model, new GemInMemorySpool(capacity: 2, overflow: GemSpoolOverflowPolicy.DiscardOldest));
        await TriggerAsync(link, 10, isSent: false);
        await TriggerAsync(link, 11, isSent: false);
        await link.OpenAsync();
        await AskAsync(link, GemSpooledDataRequest.Transmit);

        using var first = await link.ReadAsync();
        Assert.Equal(10u, EventOf(first.Data!));
        await TriggerAsync(link, 12, isSent: false);
        Assert.Equal((2, 3, 0), Counts(link));
        await link.AnswerAsync(first, 12);

        await AssertEventsAsync(link, 11, 12);
        await WaitForAsync(link, GemSpoolState.Inactive);
    }

    [Fact(Timeout = 15_000)]
    public async Task What_made_room_and_then_did_not_arrive_is_lost()
    {
        _ = TestContext.Current.CancellationToken;
        var spool = new GemInMemorySpool(capacity: 2, overflow: GemSpoolOverflowPolicy.DiscardOldest);
        await using var link = await LostAsync(Model, spool);
        await TriggerAsync(link, 10, isSent: false);
        await TriggerAsync(link, 11, isSent: false);
        await link.OpenAsync();
        await AskAsync(link, GemSpooledDataRequest.Transmit);
        using var first = await link.ReadAsync();
        await TriggerAsync(link, 12, isSent: false);
        Assert.Equal(0, link.Equipment.SpoolCountDiscarded);

        await link.DropAsync();
        await GemLink.WaitUntilAsync(() => link.Equipment.SpoolCountDiscarded == 1, "the first to be counted as lost");
        Assert.Equal<uint[]>([11, 12], await DrainAsync(spool));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_disk_that_failed_once_is_tried_again()
    {
        _ = TestContext.Current.CancellationToken;
        var spool = new FaultySpool();
        await using var link = await LostAsync(Model, spool);
        spool.IsBroken = true;
        await TriggerAsync(link, 10, isSent: false);
        Assert.Equal(GemSpoolState.Full, link.Equipment.SpoolState);

        spool.IsBroken = false;
        await TriggerAsync(link, 11, isSent: false);
        Assert.Equal((1, 2, 1), Counts(link));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_spool_that_finds_its_last_record_unreadable_is_over()
    {
        _ = TestContext.Current.CancellationToken;
        var spool = new FaultySpool();
        await using var link = await LostAsync(ModelWithEvents, spool);
        await WaitForAsync(link, GemSpoolState.Active);
        await link.OpenAsync();
        await GemLink.WaitUntilAsync(() => link.Equipment.SpoolCountActual == 1, "the event to be held");
        spool.IsLost = true;

        await AskAsync(link, GemSpooledDataRequest.Transmit);
        await AssertEventsAsync(link, Deactivated);
        Assert.Equal(0, link.Equipment.SpoolCountActual);
    }

    // ----------------------------------------------------------------- failure

    [Theory(Timeout = 15_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_transmit_that_fails_is_an_event_behind_what_is_still_held(bool isLinkLost)
    {
        _ = TestContext.Current.CancellationToken;
        var spool = new GemInMemorySpool();
        await using var link = await LostAsync(ModelWithEvents, spool);
        await TriggerAsync(link, 10, isSent: false);
        await link.OpenAsync();
        await AskAsync(link, GemSpooledDataRequest.Transmit);
        await AssertEventsAsync(link, Activated);
        using var unanswered = await link.ReadAsync();
        Assert.Equal(10u, EventOf(unanswered.Data!));

        if (isLinkLost)
        {
            await link.DropAsync();
            await GemLink.WaitUntilAsync(() => link.Equipment.SpoolCountActual == 2, "the failure to be held");
            Assert.Equal<uint[]>([10, Failure], await DrainAsync(spool));
        }
        else
        {
            link.Clock.Advance(link.LinkOptions.T3);
            using var timeout = await link.ReadAsync();
            Assert.Equal((9, 9), (timeout.Data!.S, timeout.Data.F));
            await GemLink.WaitUntilAsync(() => link.Equipment.SpoolCountActual == 2, "the failure to be held");

            await AskAsync(link, GemSpooledDataRequest.Transmit);
            await AssertEventsAsync(link, 10, Failure, Deactivated);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task Stopping_at_the_cap_is_no_event()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = await LostAsync(ModelWithEvents, configure: static options => options.MaxSpoolTransmit = 1);
        await TriggerAsync(link, 10, isSent: false);
        await link.OpenAsync();
        await AskAsync(link, GemSpooledDataRequest.Transmit);
        await AssertEventsAsync(link, Activated);
        await GemLink.WaitUntilAsync(() => link.Equipment.SpoolCountActual == 1, "one to remain");
        await AssertQuietAsync(link);
        Assert.Equal(1, link.Equipment.SpoolCountActual);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_report_that_was_on_its_way_when_the_link_went_is_held_behind_the_event(bool isDropped)
    {
        _ = TestContext.Current.CancellationToken;
        var spool = new GemInMemorySpool();
        await using var link = GemLink.Start(ModelWithEvents, spool: spool);
        await link.OpenAsync();
        var sending = link.Equipment.TriggerEventAsync(10, GemLink.Token).AsTask();
        using var unanswered = await link.ReadAsync();

        if (isDropped)
        {
            await link.DropAsync();
        }
        else
        {
            // The connection stays, so nothing ends the wait but T3 - and by then there is no host.
            await link.DeselectAsync();
            link.Clock.Advance(link.LinkOptions.T3);
        }

        await sending;
        await GemLink.WaitUntilAsync(() => link.Equipment.SpoolCountActual == 2, "both to be held");
        Assert.Equal<uint[]>([Activated, 10], await DrainAsync(spool));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_that_does_not_answer_one_report_still_gets_the_next()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(ModelWithEvents, spool: new GemInMemorySpool());
        await link.OpenAsync();
        var sending = link.Equipment.TriggerEventAsync(10, GemLink.Token).AsTask();
        using var unanswered = await link.ReadAsync();
        link.Clock.Advance(link.LinkOptions.T3);
        using var timeout = await link.ReadAsync();
        Assert.Equal((9, 9), (timeout.Data!.S, timeout.Data.F));
        await sending;

        Assert.Equal((GemSpoolState.Inactive, 0), (link.Equipment.SpoolState, link.Equipment.SpoolCountActual));
        var next = link.Equipment.TriggerEventAsync(11, GemLink.Token).AsTask();
        await AssertEventsAsync(link, 11);
        Assert.True(await next);
    }

    // ----------------------------------------------------------------- the model

    [Fact]
    public void The_events_are_the_machine_s_like_any_other()
    {
        var model = new GemEquipmentModelBuilder()
            .AddSpoolEvents(Activated, Deactivated, Failure, enabledByDefault: false)
            .Build();

        Assert.Equal(new GemSpoolEvents(Activated, Deactivated, Failure), model.SpoolEvents);
        Assert.Equal<uint[]>([Activated, Deactivated, Failure], [.. model.Events.Keys.Order()]);
        Assert.False(model.IsEventEnabled(Activated));
        Assert.Null(new GemEquipmentModelBuilder().Build().SpoolEvents);

        Assert.Throws<ArgumentException>(static () => new GemEquipmentModelBuilder().AddSpoolEvents(1, 2, 1));
        Assert.Throws<InvalidOperationException>(static () => new GemEquipmentModelBuilder()
            .AddSpoolEvents(1, 2, 3)
            .AddSpoolEvents(4, 5, 6));
    }

    // ----------------------------------------------------------------- the host, by hand

    /// <summary>A machine that had a host and has lost it.</summary>
    private static async Task<GemLink> LostAsync(
        Action<GemEquipmentModelBuilder> model,
        IGemSpool? spool = null,
        Action<GemOptions>? configure = null)
    {
        var link = GemLink.Start(model, configure, spool: spool ?? new GemInMemorySpool());
        await link.OpenAsync();
        await link.DeselectAsync();
        await WaitForAsync(link, GemSpoolState.Active);

        return link;
    }

    private static async Task TriggerAsync(GemLink link, uint eventId, bool isSent)
        => Assert.Equal(isSent, await link.Equipment.TriggerEventAsync(eventId, GemLink.Token).AsTask().WaitAsync(TimeSpan.FromSeconds(5), GemLink.Token));

    private static async Task AskAsync(GemLink link, GemSpooledDataRequest request)
    {
        using var reply = await link.RequestAsync(new SecsMessage(6, 23) { Item = SecsItem.U1((byte)request) });
        Assert.Equal((6, 24), (reply.S, reply.F));
        Assert.Equal((byte)GemSpooledDataAcknowledgement.Accepted, reply.Item!.FirstValueOrDefault<byte>());
    }

    private static async Task AssertEventsAsync(GemLink link, params uint[] expected)
    {
        foreach (var eventId in expected)
        {
            using var report = await link.ReceiveAsync();
            Assert.Equal((6, 11, eventId), (report.S, report.F, EventOf(report)));
        }
    }

    /// <summary>Keeps whoever logs a line waiting in it.</summary>
    private sealed class WaitingLogger(string line, ManualResetEventSlim going) : ILogger<GemEquipment>
    {
        public ManualResetEventSlim Reached { get; } = new();

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
            => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (formatter(state, exception).Contains(line, StringComparison.Ordinal))
            {
                Reached.Set();
                going.Wait(TimeSpan.FromSeconds(10));
            }
        }
    }

    /// <summary>The next thing the machine sends is the answer to this, so it had sent nothing else.</summary>
    private static async Task AssertQuietAsync(GemLink link)
    {
        await Task.Delay(TimeSpan.FromMilliseconds(20), GemLink.Token);
        using var answer = await link.RequestAsync(new SecsMessage(1, 1));
        Assert.Equal((1, 2), (answer.S, answer.F));
    }

    private static Task WaitForAsync(GemLink link, GemSpoolState state)
        => GemLink.WaitUntilAsync(() => link.Equipment.SpoolState == state, $"the spool to be {state}");

    private static uint EventOf(SecsMessage report) => report.Item![1].FirstValueOrDefault<uint>();

    private static (int Actual, int Total, int Discarded) Counts(GemLink link)
        => (link.Equipment.SpoolCountActual, link.Equipment.SpoolCountTotal, link.Equipment.SpoolCountDiscarded);

    /// <summary>Takes everything out of a spool, for a machine whose link does not come back.</summary>
    private static async Task<uint[]> DrainAsync(GemInMemorySpool spool)
    {
        List<uint> events = [];

        while (await spool.TryPeekAsync(GemLink.Token) is { } held)
        {
            using var report = held.ToMessage();
            events.Add(EventOf(report));
            await spool.RemoveHeadAsync(GemLink.Token);
        }

        return [.. events];
    }

    /// <summary>A spool on a disk that fails, or that loses what it held.</summary>
    private sealed class FaultySpool : IGemSpool
    {
        private readonly GemInMemorySpool _inner = new();

        public bool IsBroken { get; set; }

        public bool IsLost { get; set; }

        public GemSpoolOverflowPolicy Overflow
        {
            get => _inner.Overflow;
            set => _inner.Overflow = value;
        }

        public ValueTask<int> CountAsync(CancellationToken cancellationToken) => _inner.CountAsync(cancellationToken);

        public ValueTask<bool> TryAppendAsync(GemSpooledMessage message, CancellationToken cancellationToken)
            => IsBroken ? throw new IOException("the disk is full") : _inner.TryAppendAsync(message, cancellationToken);

        public ValueTask<GemSpooledMessage?> TryPeekAsync(CancellationToken cancellationToken)
            => IsLost ? ValueTask.FromResult<GemSpooledMessage?>(null) : _inner.TryPeekAsync(cancellationToken);

        public ValueTask<bool> RemoveHeadAsync(CancellationToken cancellationToken) => _inner.RemoveHeadAsync(cancellationToken);

        public ValueTask PurgeAsync(CancellationToken cancellationToken) => _inner.PurgeAsync(cancellationToken);
    }
}
