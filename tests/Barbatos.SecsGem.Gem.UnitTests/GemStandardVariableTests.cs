// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>The status variables GEM names, which an application only numbers.</summary>
public sealed class GemStandardVariableTests
{
    private const uint Clock = 101;
    private const uint Control = 102;
    private const uint Previous = 103;
    private const uint AlarmsEnabled = 104;
    private const uint AlarmsSet = 105;
    private const uint EventsEnabled = 106;
    private const uint Actual = 107;
    private const uint Total = 108;
    private const uint Started = 109;
    private const uint Filled = 110;
    private const uint Model = 111;
    private const uint Revision = 112;

    private static void Declare(GemEquipmentModelBuilder builder)
        => builder
            .AddStandardVariable(Clock, GemStandardVariable.Clock)
            .AddStandardVariable(Control, GemStandardVariable.ControlState)
            .AddStandardVariable(Previous, GemStandardVariable.PreviousControlState)
            .AddStandardVariable(AlarmsEnabled, GemStandardVariable.AlarmsEnabled)
            .AddStandardVariable(AlarmsSet, GemStandardVariable.AlarmsSet)
            .AddStandardVariable(EventsEnabled, GemStandardVariable.EventsEnabled)
            .AddStandardVariable(Actual, GemStandardVariable.SpoolCountActual)
            .AddStandardVariable(Total, GemStandardVariable.SpoolCountTotal)
            .AddStandardVariable(Started, GemStandardVariable.SpoolStartTime)
            .AddStandardVariable(Filled, GemStandardVariable.SpoolFullTime)
            .AddStandardVariable(Model, GemStandardVariable.ModelName)
            .AddStandardVariable(Revision, GemStandardVariable.SoftwareRevision)
            .AddEvent(11, "Second")
            .AddEvent(10, "First")
            .AddEvent(12, "Third", enabledByDefault: false)
            .AddAlarm(new GemAlarm { Id = 901, Text = "Flow" })
            .AddAlarm(new GemAlarm { Id = 900, Text = "Pressure" })
            .AddAlarm(new GemAlarm { Id = 5_000_000_000, Text = "Far", EnabledByDefault = false });

    [Fact(Timeout = 15_000)]
    public async Task Every_one_of_them_is_read_with_the_format_GEM_s_manuals_print()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Declare);
        await link.OpenAsync();

        using var all = await ReadAsync(link, Clock, Control, Previous, AlarmsEnabled, AlarmsSet, EventsEnabled, Actual, Total, Started, Filled, Model, Revision);
        var values = all.Item!;
        Assert.Equal(12, values.Count);
        Assert.Equal(SecsItem.A(link.Equipment.Now.ToString("yyyyMMddHHmmssff", System.Globalization.CultureInfo.InvariantCulture)), values[0]);
        Assert.Equal(SecsItem.U1(5), values[1]);
        Assert.Equal(SecsItem.U1(0), values[2]);
        Assert.Equal(SecsItem.L(SecsItem.U4(900), SecsItem.U4(901)), values[3]);
        Assert.Equal(SecsItem.L(), values[4]);
        Assert.Equal(SecsItem.L(SecsItem.U4(10), SecsItem.U4(11)), values[5]);
        Assert.Equal(SecsItem.U4(0), values[6]);
        Assert.Equal(SecsItem.U4(0), values[7]);
        Assert.Equal(SecsItem.A(string.Empty), values[8]);
        Assert.Equal(SecsItem.A(string.Empty), values[9]);
        Assert.Equal(SecsItem.A("BRBTOS"), values[10]);
        Assert.Equal(SecsItem.A("0.1.0"), values[11]);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_namelist_has_the_names_GEM_has_or_the_machine_s()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(static builder =>
        {
            Declare(builder);
            builder.AddStandardVariable(120, GemStandardVariable.Clock, "Time");
        });
        await link.OpenAsync();

        using var reply = await link.RequestAsync(new SecsMessage(1, 11) { Item = SecsItem.L() });
        Assert.Equal<string[]>(
            [
                "Clock", "ControlState", "PreviousControlState", "AlarmsEnabled", "AlarmsSet", "EventsEnabled",
                "SpoolCountActual", "SpoolCountTotal", "SpoolStartTime", "SpoolFullTime", "MDLN", "SOFTREV", "Time",
            ],
            [.. Enumerable.Range(0, reply.Item!.Count).Select(at => reply.Item[at][1].GetString())]);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_control_state_comes_with_the_one_before()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Declare);
        await link.OpenAsync();
        Assert.Null(link.Equipment.PreviousControlState);

        // On-line again by way of the attempt, which is a state like the others.
        Assert.True(link.Equipment.GoOffline());
        Assert.Equal(GemControlState.OnlineRemote, link.Equipment.PreviousControlState);
        Assert.True(await link.GoOnlineAsync(remote: false));
        await AssertAsync(link, (Control, SecsItem.U1(4)), (Previous, SecsItem.U1(2)));

        // A change to where it is already is none.
        Assert.True(await link.Equipment.GoOnlineAsync(remote: true, GemLink.Token));
        await AssertAsync(link, (Control, SecsItem.U1(5)), (Previous, SecsItem.U1(4)));
        await link.Equipment.GoOnlineAsync(remote: true, GemLink.Token);
        await AssertAsync(link, (Control, SecsItem.U1(5)), (Previous, SecsItem.U1(4)));
    }

    [Fact(Timeout = 15_000)]
    public async Task The_lists_follow_what_the_host_and_the_machine_do()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Declare);
        await link.OpenAsync();
        using var disabled = await link.RequestAsync(new SecsMessage(5, 3) { Item = SecsItem.L(SecsItem.B(0), SecsItem.U4(901)) });
        using var enabled = await link.RequestAsync(new SecsMessage(5, 3) { Item = SecsItem.L(SecsItem.B(0x80), SecsItem.U8(5_000_000_000)) });
        using var third = await link.RequestAsync(new SecsMessage(2, 37)
        {
            Item = SecsItem.L(SecsItem.Boolean(true), SecsItem.L(SecsItem.U4(12))),
        });
        await link.Equipment.SetAlarmAsync(901, GemLink.Token);
        var telling = link.Equipment.SetAlarmAsync(900, GemLink.Token).AsTask();
        using var alarm = await link.ReceiveAsync();
        await telling;

        // Set is what is happening, whether or not the host wants to hear of it.
        await AssertAsync(
            link,
            (AlarmsEnabled, SecsItem.L(SecsItem.U4(900), SecsItem.U8(5_000_000_000))),
            (AlarmsSet, SecsItem.L(SecsItem.U4(900), SecsItem.U4(901))),
            (EventsEnabled, SecsItem.L(SecsItem.U4(10), SecsItem.U4(11), SecsItem.U4(12))));

        await link.Equipment.ClearAlarmAsync(901, GemLink.Token);
        await AssertAsync(link, (AlarmsSet, SecsItem.L(SecsItem.U4(900))));
    }

    [Fact(Timeout = 15_000)]
    public async Task The_spool_is_readable_after_it_ended()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Declare, spool: new GemInMemorySpool(capacity: 1));
        await link.OpenAsync();
        await link.DeselectAsync();
        await GemLink.WaitUntilAsync(() => link.Equipment.SpoolState == GemSpoolState.Active, "the spool to be active");
        var started = link.Equipment.Now;
        link.Clock.Advance(TimeSpan.FromSeconds(1));
        await link.Equipment.TriggerEventAsync(10, GemLink.Token);
        link.Clock.Advance(TimeSpan.FromSeconds(2));
        await link.Equipment.TriggerEventAsync(11, GemLink.Token);
        var filled = link.Equipment.Now;
        link.Clock.Advance(TimeSpan.FromSeconds(3));

        await link.OpenAsync();
        await AssertAsync(
            link,
            (Actual, SecsItem.U4(1)),
            (Total, SecsItem.U4(2)),
            (Started, GemTime(started)),
            (Filled, GemTime(filled)));

        using var purged = await link.RequestAsync(new SecsMessage(6, 23) { Item = SecsItem.U1(1) });
        Assert.Null(link.Equipment.SpoolStartTime);
        await AssertAsync(
            link,
            (Actual, SecsItem.U4(0)),
            (Total, SecsItem.U4(2)),
            (Started, GemTime(started)),
            (Filled, GemTime(filled)));
    }

    [Fact(Timeout = 15_000)]
    public async Task The_times_of_the_spool_are_by_the_clock_the_host_set()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Declare, spool: new GemInMemorySpool());
        await link.OpenAsync();
        await link.DeselectAsync();
        await GemLink.WaitUntilAsync(() => link.Equipment.SpoolState == GemSpoolState.Active, "the spool to be active");
        link.Clock.Advance(TimeSpan.FromSeconds(5));

        await link.OpenAsync();
        using var set = await link.RequestAsync(new SecsMessage(2, 31) { Item = SecsItem.A("2031050412000000") });
        Assert.Equal(0, set.Item!.FirstValueOrDefault<byte>());
        await AssertAsync(link, (Clock, SecsItem.A("2031050412000000")), (Started, SecsItem.A("2031050411595500")));

        // The first day there is, which has nothing before it.
        using var first = await link.RequestAsync(new SecsMessage(2, 31) { Item = SecsItem.A("0001010100000000") });
        await AssertAsync(link, (Clock, SecsItem.A("0001010100000000")), (Started, SecsItem.A("0001010100000000")));
    }

    [Fact(Timeout = 15_000)]
    public async Task What_was_held_before_a_restart_says_when_it_began()
    {
        var token = TestContext.Current.CancellationToken;
        var spool = new GemInMemorySpool();
        using (var held = new SecsMessage(6, 11, replyExpected: true) { Item = SecsItem.L(SecsItem.U4(1), SecsItem.U4(10), SecsItem.L()) })
        {
            await spool.TryAppendAsync(GemSpooledMessage.From(held, new DateTimeOffset(2026, 1, 2, 5, 4, 5, TimeSpan.FromHours(2))), token);
        }

        await using var link = GemLink.Start(Declare, spool: spool);
        await link.OpenAsync();
        await AssertAsync(link, (Started, SecsItem.A("2026010203040500")), (Actual, SecsItem.U4(1)));
    }

    [Fact(Timeout = 15_000)]
    public async Task They_go_into_a_report_like_any_other()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(
            static builder =>
            {
                Declare(builder);
                builder.AddSpoolEvents(1, 2, 3).AddReport(5, Actual, Total, Control);
            },
            static options => options.ResetLinkStateOnDisconnect = false,
            spool: new GemInMemorySpool());
        await link.OpenAsync();
        using var linked = await link.RequestAsync(new SecsMessage(2, 35)
        {
            Item = SecsItem.L(SecsItem.U4(1), SecsItem.L(SecsItem.L(SecsItem.U4(2), SecsItem.L(SecsItem.U4(5))))),
        });
        await link.DeselectAsync();
        await GemLink.WaitUntilAsync(() => link.Equipment.SpoolCountActual == 1, "the first event to be held");
        await link.Equipment.TriggerEventAsync(10, GemLink.Token);
        await link.OpenAsync();

        using var asked = await link.RequestAsync(new SecsMessage(6, 23) { Item = SecsItem.U1(0) });
        using var began = await link.ReceiveAsync();
        using var first = await link.ReceiveAsync();
        using var ended = await link.ReceiveAsync();
        Assert.Equal(2u, ended.Item![1].FirstValueOrDefault<uint>());
        Assert.Equal(SecsItem.L(SecsItem.U4(0), SecsItem.U4(2), SecsItem.U1(5)), ended.Item[2][0][1]);
    }

    [Fact]
    public void A_model_nobody_has_been_given_cannot_be_read()
    {
        var model = new GemEquipmentModelBuilder().AddStandardVariable(1, GemStandardVariable.Clock).Build();

        Assert.Equal(GemVariableKind.Status, model.Variables[1].Kind);
        Assert.Contains("GemEquipment", Assert.Throws<InvalidOperationException>(() => model.Variables[1].Read()).Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(static () => new GemEquipmentModelBuilder()
            .AddStandardVariable(1, GemStandardVariable.Clock)
            .AddStandardVariable(1, GemStandardVariable.ControlState));
        Assert.Throws<ArgumentOutOfRangeException>(static () => new GemEquipmentModelBuilder().AddStandardVariable(1, (GemStandardVariable)99));
    }

    private static SecsItem GemTime(DateTime time)
        => SecsItem.A(time.ToString("yyyyMMddHHmmssff", System.Globalization.CultureInfo.InvariantCulture));

    private static Task<SecsMessage> ReadAsync(GemLink link, params uint[] ids)
        => link.RequestAsync(new SecsMessage(1, 3) { Item = SecsItem.L([.. ids.Select(static id => SecsItem.U4(id))]) });

    private static async Task AssertAsync(GemLink link, params (uint Id, SecsItem Value)[] expected)
    {
        using var reply = await ReadAsync(link, [.. expected.Select(static one => one.Id)]);
        Assert.Equal(SecsItem.L([.. expected.Select(static one => one.Value)]), reply.Item);
    }
}
