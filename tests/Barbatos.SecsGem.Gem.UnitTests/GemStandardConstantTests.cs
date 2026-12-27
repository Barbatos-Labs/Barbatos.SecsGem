// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>The equipment constants GEM names, which a host sets and the equipment obeys.</summary>
public sealed class GemStandardConstantTests
{
    private const uint Timeout = 201;
    private const uint Transmit = 202;
    private const uint OverWrite = 203;
    private const uint Spooling = 204;
    private const uint WBitS5 = 205;
    private const uint WBitS6 = 206;
    private const uint Own = 207;

    private static void Declare(GemEquipmentModelBuilder builder)
        => builder
            .AddStandardConstant(Timeout, GemStandardConstant.EstablishCommunicationsTimeout, defaultValue: static () => SecsItem.U2(20))
            .AddStandardConstant(Transmit, GemStandardConstant.MaxSpoolTransmit)
            .AddStandardConstant(OverWrite, GemStandardConstant.OverWriteSpool)
            .AddStandardConstant(Spooling, GemStandardConstant.SpoolEnabled, "ConfigSpool")
            .AddStandardConstant(WBitS5, GemStandardConstant.WBitS5)
            .AddStandardConstant(WBitS6, GemStandardConstant.WBitS6)
            .AddConstant(new GemEquipmentConstant
            {
                Id = Own,
                Name = "Own",
                Read = static () => SecsItem.U4(7),
                Write = static item => item.FirstValueOrDefault<uint>() == 7,
            })
            .AddEvent(10, "First")
            .AddEvent(11, "Second")
            .AddEvent(12, "Third")
            .AddEvent(13, "Fourth")
            .AddAlarm(new GemAlarm { Id = 900, Text = "Pressure" });

    // ----------------------------------------------------------------- read and set

    [Fact(Timeout = 15_000)]
    public async Task Each_is_read_from_what_the_machine_was_given()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Declare, static options => options.MaxSpoolTransmit = 250, spool: new GemInMemorySpool());
        await link.OpenAsync();

        using var values = await link.RequestAsync(new SecsMessage(2, 13)
        {
            Item = SecsItem.L([.. new[] { Timeout, Transmit, OverWrite, Spooling, WBitS5, WBitS6 }.Select(static id => SecsItem.U4(id))]),
        });
        Assert.Equal(
            SecsItem.L(SecsItem.U2(30), SecsItem.U4(250), SecsItem.Boolean(false), SecsItem.Boolean(true), SecsItem.Boolean(true), SecsItem.Boolean(true)),
            values.Item);

        using var names = await link.RequestAsync(new SecsMessage(2, 29) { Item = SecsItem.L() });
        Assert.Equal(
            SecsItem.L(
                Named(Timeout, "EstablishCommunicationsTimeout", SecsItem.U2(1), SecsItem.U2(65_535), SecsItem.U2(20), "s"),
                Named(Transmit, "MaxSpoolTransmit", SecsItem.U4(0), SecsItem.U4(2_147_483_647), SecsItem.A(string.Empty)),
                Named(OverWrite, "OverWriteSpool", SecsItem.Boolean(false), SecsItem.Boolean(true), SecsItem.A(string.Empty)),
                Named(Spooling, "ConfigSpool", SecsItem.Boolean(false), SecsItem.Boolean(true), SecsItem.A(string.Empty)),
                Named(WBitS5, "WBitS5", SecsItem.Boolean(false), SecsItem.Boolean(true), SecsItem.A(string.Empty)),
                Named(WBitS6, "WBitS6", SecsItem.Boolean(false), SecsItem.Boolean(true), SecsItem.A(string.Empty)),
                Named(Own, "Own", SecsItem.A(string.Empty), SecsItem.A(string.Empty), SecsItem.A(string.Empty))),
            names.Item);
    }

    [Fact(Timeout = 15_000)]
    public async Task Setting_one_changes_the_option_and_the_spool()
    {
        _ = TestContext.Current.CancellationToken;
        var spool = new GemInMemorySpool();
        await using var link = GemLink.Start(Declare, spool: spool);
        await link.OpenAsync();
        var options = link.Options;

        await SetAsync(link, Timeout, SecsItem.U2(5));
        Assert.Equal(TimeSpan.FromSeconds(5), options.EstablishCommunicationsRetryInterval);
        await SetAsync(link, Transmit, SecsItem.U4(2));
        Assert.Equal(2, options.MaxSpoolTransmit);
        await SetAsync(link, OverWrite, SecsItem.Boolean(true));
        Assert.Equal((GemSpoolOverflowPolicy.DiscardOldest, GemSpoolOverflowPolicy.DiscardOldest), (options.SpoolOverflow, spool.Overflow));
        await SetAsync(link, OverWrite, SecsItem.U1(0));
        Assert.Equal((GemSpoolOverflowPolicy.DiscardNewest, GemSpoolOverflowPolicy.DiscardNewest), (options.SpoolOverflow, spool.Overflow));
        await SetAsync(link, Spooling, SecsItem.U1(0));
        Assert.False(options.SpoolingEnabled);
        Assert.False(link.Equipment.IsSpooling);
        await SetAsync(link, Spooling, SecsItem.U1(1));
        Assert.True(link.Equipment.IsSpooling);
        await SetAsync(link, WBitS5, SecsItem.Boolean(false));
        Assert.Equal((false, true), (options.AlarmReportsExpectReply, options.EventReportsExpectReply));
        await SetAsync(link, WBitS6, SecsItem.Boolean(false));
        Assert.Equal((false, false), (options.AlarmReportsExpectReply, options.EventReportsExpectReply));
    }

    [Fact(Timeout = 15_000)]
    public async Task What_it_cannot_be_is_refused_and_changes_nothing()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Declare, spool: new GemInMemorySpool());
        await link.OpenAsync();

        foreach (var (id, value) in new (uint, SecsItem)[]
        {
            (Timeout, SecsItem.U2(0)),
            (Timeout, SecsItem.U4(65_536)),
            (Timeout, SecsItem.Boolean(true)),
            (Timeout, SecsItem.I2(-1)),
            (Transmit, SecsItem.U4(2_147_483_648)),
            (Transmit, SecsItem.U8(4_294_967_297)),
            (Transmit, SecsItem.Boolean(true)),
            (OverWrite, SecsItem.U1(2)),
            (Spooling, SecsItem.L()),
            (WBitS5, SecsItem.Boolean(true, false)),
            (WBitS6, SecsItem.A("no")),
        })
        {
            Assert.Equal(GemEquipmentConstantAcknowledgement.OutOfRange, await TrySetAsync(link, (id, value)));
        }

        // The machine's own constant can only be tried, and it comes last: what is in front of it goes back.
        Assert.Equal(GemEquipmentConstantAcknowledgement.OutOfRange, await TrySetAsync(link, (Timeout, SecsItem.U2(5)), (WBitS6, SecsItem.U1(0)), (Own, SecsItem.U4(8))));

        var options = link.Options;
        Assert.Equal((TimeSpan.FromSeconds(30), 0), (options.EstablishCommunicationsRetryInterval, options.MaxSpoolTransmit));
        Assert.True(options is { SpoolingEnabled: true, AlarmReportsExpectReply: true, EventReportsExpectReply: true, SpoolOverflow: GemSpoolOverflowPolicy.DiscardNewest });
    }

    [Theory]
    [InlineData(0.2, 1)]
    [InlineData(2.5, 3)]
    [InlineData(86_400, 65_535)]
    public async Task An_interval_no_U2_of_seconds_holds_is_reported_as_the_nearest(double seconds, ushort expected)
    {
        await using var link = GemLink.Start(Declare, options => options.EstablishCommunicationsRetryInterval = TimeSpan.FromSeconds(seconds), spool: new GemInMemorySpool());

        Assert.Equal(SecsItem.U2(expected), link.Equipment.Model.Constants[Timeout].Read());
    }

    // ----------------------------------------------------------------- what they do

    [Fact(Timeout = 15_000)]
    public async Task The_next_wait_for_a_host_is_as_long_as_the_host_said()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Declare, spool: new GemInMemorySpool());
        await link.OpenAsync();
        await SetAsync(link, Timeout, SecsItem.U2(4));
        await link.DeselectAsync();
        await link.SelectAsync();
        using var denied = await link.EstablishAsync(GemCommunicationAcknowledgement.Denied);
        await GemLink.WaitUntilAsync(() => link.Equipment.CommunicationState == GemCommunicationState.WaitingToRetry, "the wait");

        var next = link.ReadAsync();
        link.Clock.Advance(TimeSpan.FromSeconds(3.9));
        await Task.Delay(20, GemLink.Token);
        Assert.False(next.IsCompleted);
        link.Clock.Advance(TimeSpan.FromSeconds(0.1));
        using var again = await next;
        Assert.Equal((1, 13), (again.Data!.S, again.Data.F));
    }

    [Fact(Timeout = 15_000)]
    public async Task The_W_bits_are_those_of_the_next_report()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Declare, spool: new GemInMemorySpool());
        await link.OpenAsync();
        await SetAsync(link, WBitS5, SecsItem.U1(0));
        await SetAsync(link, WBitS6, SecsItem.U1(0));

        Assert.True(await link.Equipment.SetAlarmAsync(900, GemLink.Token));
        using var alarm = await link.ReceiveAsync();
        Assert.Equal((5, 1, false), (alarm.S, alarm.F, alarm.ReplyExpected));
        Assert.True(await link.Equipment.TriggerEventAsync(10, GemLink.Token));
        using var report = await link.ReceiveAsync();
        Assert.Equal((6, 11, false), (report.S, report.F, report.ReplyExpected));
    }

    [Fact(Timeout = 15_000)]
    public async Task One_S6F23_sends_as_many_as_the_host_said()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = await LostAsync(new GemInMemorySpool());
        await TriggerAsync(link, 10);
        await TriggerAsync(link, 11);
        await TriggerAsync(link, 12);
        await link.OpenAsync();
        await SetAsync(link, Transmit, SecsItem.U4(2));

        await TransmitAsync(link);
        await AssertEventsAsync(link, 10, 11);
        await GemLink.WaitUntilAsync(() => link.Equipment.SpoolCountActual == 1, "one to be left");
        await Task.Delay(20, GemLink.Token);
        using var still = await link.RequestAsync(new SecsMessage(1, 1));
        Assert.Equal((1, 2), (still.S, still.F));

        await SetAsync(link, Transmit, SecsItem.U4(0));
        await TransmitAsync(link);
        await AssertEventsAsync(link, 12);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_full_spool_takes_the_newest_once_the_host_wants_them()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = await LostAsync(new GemInMemorySpool(capacity: 2));
        await TriggerAsync(link, 10);
        await TriggerAsync(link, 11);
        await TriggerAsync(link, 12);
        Assert.Equal((2, 3, 1), Counts(link));
        await link.OpenAsync();

        await SetAsync(link, OverWrite, SecsItem.Boolean(true));
        await TriggerAsync(link, 13);
        Assert.Equal((2, 4, 2), Counts(link));

        // And back again: this one finds no room.
        await SetAsync(link, OverWrite, SecsItem.Boolean(false));
        await TriggerAsync(link, 10);
        Assert.Equal((2, 5, 3), Counts(link));
        await TransmitAsync(link);
        await AssertEventsAsync(link, 11, 13);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Room_that_a_transmit_made_is_used_when_the_host_wants_the_newest(bool overwrites)
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = await LostAsync(new GemInMemorySpool(capacity: 2));
        await TriggerAsync(link, 10);
        await TriggerAsync(link, 11);
        await TriggerAsync(link, 12);
        await link.OpenAsync();
        await SetAsync(link, Transmit, SecsItem.U4(1));
        await TransmitAsync(link);
        await AssertEventsAsync(link, 10);
        await GemLink.WaitUntilAsync(() => link.Equipment.SpoolCountActual == 1, "one to be left");

        await SetAsync(link, OverWrite, SecsItem.Boolean(overwrites));
        await TriggerAsync(link, 13);
        Assert.Equal(overwrites ? 2 : 1, link.Equipment.SpoolCountActual);
    }

    // ----------------------------------------------------------------- switching it off

    [Fact(Timeout = 15_000)]
    public async Task A_spool_that_has_started_goes_on_until_it_is_empty()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = await LostAsync(new GemInMemorySpool());
        await TriggerAsync(link, 10);
        await link.OpenAsync();
        await SetAsync(link, Spooling, SecsItem.Boolean(false));
        Assert.Equal(GemSpoolState.Active, link.Equipment.SpoolState);

        // Behind the first, and not in front of it. Nor is it lost if the host goes again.
        await TriggerAsync(link, 11);
        await link.DeselectAsync();
        await TriggerAsync(link, 12);
        Assert.Equal((3, 3, 0), Counts(link));

        await link.OpenAsync();
        await TransmitAsync(link);
        await AssertEventsAsync(link, 10, 11, 12);
        await WaitForAsync(link, GemSpoolState.Inactive);

        // That was the last of it.
        await link.DeselectAsync();
        await GemLink.WaitUntilAsync(() => link.Equipment.CommunicationState != GemCommunicationState.Communicating, "the host to be gone");
        await TriggerAsync(link, 13);
        Assert.Equal((GemSpoolState.Inactive, 0), (link.Equipment.SpoolState, link.Equipment.SpoolCountActual));
    }

    [Fact(Timeout = 15_000)]
    public async Task Switched_on_by_the_host_it_starts_when_that_host_is_lost()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Declare, static options => options.SpoolingEnabled = false, spool: new GemInMemorySpool());
        await link.OpenAsync();
        await SetAsync(link, Spooling, SecsItem.Boolean(true));
        await link.DeselectAsync();
        await WaitForAsync(link, GemSpoolState.Active);
        await TriggerAsync(link, 10);
        Assert.Equal(1, link.Equipment.SpoolCountActual);
    }

    // ----------------------------------------------------------------- telling the application

    [Fact(Timeout = 15_000)]
    public async Task The_application_hears_which_were_set_before_the_host_is_answered()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Declare, spool: new GemInMemorySpool());
        List<string> heard = [];
        link.Equipment.ConstantsChanged += (sender, change) =>
        {
            Assert.Same(link.Equipment, sender);
            heard.Add($"{string.Join(',', change.ConstantIds)}: {link.Options.MaxSpoolTransmit}");
        };
        await link.OpenAsync();

        Assert.Equal(
            GemEquipmentConstantAcknowledgement.Accepted,
            await TrySetAsync(link, (Transmit, SecsItem.U4(2)), (Own, SecsItem.U4(7)), (Transmit, SecsItem.U4(3))));
        Assert.Equal<string[]>([$"{Transmit},{Own}: 3"], [.. heard]);

        Assert.Equal(GemEquipmentConstantAcknowledgement.OutOfRange, await TrySetAsync(link, (Transmit, SecsItem.U4(4)), (Own, SecsItem.U4(8))));
        Assert.Equal(GemEquipmentConstantAcknowledgement.UnknownConstant, await TrySetAsync(link, (Transmit, SecsItem.U4(4)), (999, SecsItem.U4(8))));
        Assert.Equal(GemEquipmentConstantAcknowledgement.Accepted, await TrySetAsync(link));
        Assert.Single(heard);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_application_that_throws_does_not_make_it_a_refusal()
    {
        _ = TestContext.Current.CancellationToken;
        var log = new RecordingLogger<GemEquipment>();
        await using var link = GemLink.Start(Declare, spool: new GemInMemorySpool(), logger: log);
        link.Equipment.ConstantsChanged += static (_, _) => throw new IOException("the disk is full");
        await link.OpenAsync();

        await SetAsync(link, Transmit, SecsItem.U4(2));
        Assert.Equal(2, link.Options.MaxSpoolTransmit);
        Assert.Contains(log.From(LogLevel.Error), static line => line.Contains("A handler of ConstantsChanged threw", StringComparison.Ordinal));
    }

    [Fact]
    public void The_event_says_which()
    {
        Assert.Equal<uint[]>([1, 2], [.. new GemConstantsChangedEventArgs([1, 2]).ConstantIds]);
        Assert.Throws<ArgumentNullException>(static () => new GemConstantsChangedEventArgs(null!));
    }

    // ----------------------------------------------------------------- declaring them

    [Fact]
    public void One_that_is_none_of_them_is_refused_and_so_is_a_number_that_is_taken()
    {
        var builder = new GemEquipmentModelBuilder().AddStandardConstant(1, GemStandardConstant.WBitS5);

        Assert.Throws<ArgumentOutOfRangeException>(() => builder.AddStandardConstant(2, (GemStandardConstant)99));
        Assert.Throws<ArgumentException>(() => builder.AddStandardConstant(1, GemStandardConstant.WBitS6));
        Assert.Throws<InvalidOperationException>(() => builder.Build().Constants[1].Read());
    }

    [Theory]
    [InlineData(GemStandardConstant.EstablishCommunicationsTimeout, true)]
    [InlineData(GemStandardConstant.MaxSpoolTransmit, false)]
    [InlineData(GemStandardConstant.OverWriteSpool, false)]
    [InlineData(GemStandardConstant.SpoolEnabled, false)]
    [InlineData(GemStandardConstant.WBitS5, true)]
    [InlineData(GemStandardConstant.WBitS6, true)]
    [InlineData(GemStandardConstant.TimeFormat, true)]
    public async Task A_machine_without_a_spool_has_nothing_to_set_on_one(GemStandardConstant constant, bool isFine)
    {
        if (isFine)
        {
            await using var link = GemLink.Start(builder => builder.AddStandardConstant(1, constant));
            Assert.NotNull(link.Equipment.Model.Constants[1].Read());
            return;
        }

        var refusal = Assert.Throws<ArgumentException>(() => GemLink.Start(builder => builder.AddStandardConstant(1, constant)));
        Assert.Contains(constant.ToString(), refusal.Message, StringComparison.Ordinal);
    }

    // ----------------------------------------------------------------- the host, by hand

    private static SecsItem Named(uint id, string name, SecsItem minimum, SecsItem maximum, SecsItem standard, string units = "")
        => SecsItem.L(SecsItem.U4(id), SecsItem.A(name), minimum, maximum, standard, SecsItem.A(units));

    private static async Task SetAsync(GemLink link, uint id, SecsItem value)
        => Assert.Equal(GemEquipmentConstantAcknowledgement.Accepted, await TrySetAsync(link, (id, value)));

    private static async Task<GemEquipmentConstantAcknowledgement> TrySetAsync(GemLink link, params (uint Id, SecsItem Value)[] values)
    {
        using var reply = await link.RequestAsync(new SecsMessage(2, 15)
        {
            Item = SecsItem.L([.. values.Select(static one => SecsItem.L(SecsItem.U4(one.Id), one.Value))]),
        });
        Assert.Equal((2, 16), (reply.S, reply.F));

        return (GemEquipmentConstantAcknowledgement)reply.Item!.FirstValueOrDefault<byte>();
    }

    /// <summary>A machine that had a host and has lost it.</summary>
    private static async Task<GemLink> LostAsync(IGemSpool spool)
    {
        var link = GemLink.Start(Declare, spool: spool);
        await link.OpenAsync();
        await link.DeselectAsync();
        await WaitForAsync(link, GemSpoolState.Active);

        return link;
    }

    /// <summary>An event that does not get to the host now.</summary>
    private static async Task TriggerAsync(GemLink link, uint eventId)
        => Assert.False(await link.Equipment.TriggerEventAsync(eventId, GemLink.Token).AsTask().WaitAsync(TimeSpan.FromSeconds(5), GemLink.Token));

    private static async Task TransmitAsync(GemLink link)
    {
        using var reply = await link.RequestAsync(new SecsMessage(6, 23) { Item = SecsItem.U1(0) });
        Assert.Equal((byte)GemSpooledDataAcknowledgement.Accepted, reply.Item!.FirstValueOrDefault<byte>());
    }

    private static async Task AssertEventsAsync(GemLink link, params uint[] expected)
    {
        foreach (var eventId in expected)
        {
            using var report = await link.ReceiveAsync();
            Assert.Equal((6, 11, eventId), (report.S, report.F, report.Item![1].FirstValueOrDefault<uint>()));
        }
    }

    private static Task WaitForAsync(GemLink link, GemSpoolState state)
        => GemLink.WaitUntilAsync(() => link.Equipment.SpoolState == state, $"the spool to be {state}");

    private static (int Actual, int Total, int Discarded) Counts(GemLink link)
        => (link.Equipment.SpoolCountActual, link.Equipment.SpoolCountTotal, link.Equipment.SpoolCountDiscarded);
}
