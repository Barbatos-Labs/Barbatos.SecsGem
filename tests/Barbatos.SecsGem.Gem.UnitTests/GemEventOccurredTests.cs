// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>What the machine itself hears of its collection events.</summary>
public sealed class GemEventOccurredTests
{
    private const uint Done = 40;
    private const uint AlarmSet = 41;
    private const uint AlarmCleared = 42;
    private const uint Offline = 43;
    private const uint Local = 44;
    private const uint Remote = 45;
    private const uint SpoolBegan = 46;
    private const uint SpoolEnded = 47;
    private const uint SpoolFailed = 48;
    private const uint Broken = 49;
    private const uint Missing = 99;
    private const uint Level = 1;
    private const uint Unreadable = 2;

    private static uint _level;

    private static void Model(GemEquipmentModelBuilder builder)
        => builder
            .AddStatusVariable(Level, "Level", static () => SecsItem.U4(Volatile.Read(ref _level)))
            .AddStatusVariable(Unreadable, "Unreadable", static () => throw new InvalidOperationException("no such sensor"))
            .AddReport(1, Level)
            .AddReport(2, Unreadable)
            .AddEvent(Done, "Done", [Level])
            .AddEvent(AlarmSet, "AlarmSet")
            .AddEvent(AlarmCleared, "AlarmCleared")
            .AddEvent(Broken, "Broken", [Unreadable])
            .AddAlarm(new GemAlarm { Id = 7, Text = "Overheated", SetEventId = AlarmSet, ClearEventId = AlarmCleared })
            .AddControlStateEvents(Offline, Local, Remote, enabledByDefault: false)
            .AddSpoolEvents(SpoolBegan, SpoolEnded, SpoolFailed, enabledByDefault: false);

    [Fact(Timeout = 15_000)]
    public async Task An_event_is_heard_whether_or_not_the_host_is_told()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model);
        var heard = Listen(link);

        // Nobody is there.
        Assert.False(await link.Equipment.TriggerEventAsync(Done, GemLink.Token));
        Assert.Equal<uint[]>([Done], Take(heard));

        await link.OpenAsync();
        await GemLink.WaitUntilAsync(() => heard.Contains(Remote) || heard.Contains(Local), "the control state");
        heard.Clear();
        await EnableAsync(link, false);

        // The host does not want any of them, and they happen.
        Assert.False(await link.Equipment.TriggerEventAsync(Done, GemLink.Token));
        Assert.False(await link.Equipment.SendDiscreteVariableDataAsync(Done, GemLink.Token));
        Assert.False(await link.Equipment.SendDiscreteVariableDataAsync(new GemDiscreteData(Done, []), GemLink.Token));
        Assert.Equal<uint[]>([Done, Done, Done], Take(heard));

        // One that the machine does not have is no event.
        Assert.False(await link.Equipment.TriggerEventAsync(Missing, GemLink.Token));
        Assert.Empty(heard);
    }

    [Fact(Timeout = 15_000)]
    public async Task It_is_heard_before_the_host_answers_and_after_the_values_are_read()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model, static options => options.EventReportsExpectReply = true);

        await OpenAsync(link);
        await EnableAsync(link, false);
        await EnableAsync(link, true, Done);
        await DefineAsync(link);
        Volatile.Write(ref _level, 5);

        var heard = Listen(link, static _ => Volatile.Write(ref _level, 6));
        var reporting = link.Equipment.TriggerEventAsync(Done, GemLink.Token).AsTask();

        // The host has the report and has said nothing yet.
        using var report = await link.ReadAsync();
        Assert.Equal<uint[]>([Done], Take(heard));
        Assert.False(reporting.IsCompleted);
        Assert.Equal(5u, report.Data!.Item![2][0][1][0].FirstValueOrDefault<uint>());

        await link.AnswerAsync(report, 12);
        Assert.True(await reporting);
        Assert.Empty(heard);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_handler_that_throws_is_none_of_the_hosts_business()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model, static options => options.EventReportsExpectReply = false);

        await OpenAsync(link);
        await EnableAsync(link, false);
        await EnableAsync(link, true, Done);
        link.Equipment.EventOccurred += static (_, _) => throw new InvalidOperationException("the recipe is gone");

        Assert.True(await link.Equipment.TriggerEventAsync(Done, GemLink.Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_event_whose_report_cannot_be_made_has_happened()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model);

        await OpenAsync(link);
        await EnableAsync(link, false);
        await EnableAsync(link, true, Broken);
        await DefineAsync(link);

        var heard = Listen(link);

        await Record.ExceptionAsync(() => link.Equipment.TriggerEventAsync(Broken, new CancellationToken(canceled: true)).AsTask());
        Assert.Equal<uint[]>([Broken], Take(heard));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_alarm_has_an_event_with_nobody_to_tell()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model);
        var heard = Listen(link);

        await link.Equipment.SetAlarmAsync(7, GemLink.Token);
        await link.Equipment.ClearAlarmAsync(7, GemLink.Token);
        Assert.Equal<uint[]>([AlarmSet, AlarmCleared], Take(heard));
    }

    [Fact(Timeout = 15_000)]
    public async Task The_ones_the_machine_has_by_itself_are_heard_too()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Model, spool: new GemInMemorySpool());
        var heard = Listen(link);

        await link.OpenAsync();
        await EnableAsync(link, false);
        await GemLink.WaitUntilAsync(() => link.Equipment.IsOnline && (heard.Contains(Remote) || heard.Contains(Local)), "the control state");
        heard.Clear();

        // The host goes away, so the machine starts to keep what it has to say.
        await link.DeselectAsync();
        await GemLink.WaitUntilAsync(() => heard.Contains(SpoolBegan), "the spool to begin");
        Assert.Single(heard, static one => one == SpoolBegan);

        // And off-line it says nothing, and has events all the same.
        Assert.True(link.Equipment.GoOffline());
        await GemLink.WaitUntilAsync(() => heard.Contains(Offline), "the machine to be off-line");
        Assert.Single(heard, static one => one == Offline);

        // The host comes back to a machine that is off-line and kept nothing, and that is the end of it.
        await link.OpenAsync();
        await GemLink.WaitUntilAsync(() => heard.Contains(SpoolEnded), "the spool to end");
        Assert.Single(heard, static one => one == SpoolEnded);
    }

    // ----------------------------------------------------------------- the pieces

    /// <summary>Opens the link and waits for the event that this has: the machine is on-line a moment after the host is.</summary>
    /// <remarks>Whoever listens only after that hears what the test does, and nothing that was on its way.</remarks>
    private static async Task OpenAsync(GemLink link)
    {
        var heard = Listen(link);

        await link.OpenAsync();
        await GemLink.WaitUntilAsync(() => heard.Contains(Remote) || heard.Contains(Local), "the control state");
    }

    private static ConcurrentQueue<uint> Listen(GemLink link, Action<uint>? then = null)
    {
        ConcurrentQueue<uint> heard = new();

        link.Equipment.EventOccurred += (_, args) =>
        {
            heard.Enqueue(args.EventId);
            then?.Invoke(args.EventId);
        };

        return heard;
    }

    private static uint[] Take(ConcurrentQueue<uint> heard)
    {
        uint[] all = [.. heard];

        heard.Clear();
        return all;
    }

    private static async Task EnableAsync(GemLink link, bool isEnabled, params uint[] eventIds)
    {
        using var reply = await link.RequestAsync(new SecsMessage(2, 37)
        {
            Item = SecsItem.L(SecsItem.Boolean(isEnabled), SecsItem.L([.. eventIds.Select(static one => SecsItem.U4(one))])),
        });
        Assert.Equal((byte)0, reply.Item!.FirstValueOrDefault<byte>());
    }

    private static async Task DefineAsync(GemLink link)
    {
        using var reply = await link.RequestAsync(new SecsMessage(2, 35)
        {
            Item = SecsItem.L(SecsItem.U4(1), SecsItem.L(
                SecsItem.L(SecsItem.U4(Done), SecsItem.L(SecsItem.U4(1))),
                SecsItem.L(SecsItem.U4(Broken), SecsItem.L(SecsItem.U4(2))))),
        });
        Assert.Equal((byte)0, reply.Item!.FirstValueOrDefault<byte>());
    }
}
