// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>The form of every time the equipment sends, which a host sets with TimeFormat.</summary>
public sealed class GemTimeFormatTests
{
    private const uint Format = 300;

    private static void Declare(GemEquipmentModelBuilder builder)
        => builder
            .AddStandardConstant(Format, GemStandardConstant.TimeFormat, defaultValue: static () => SecsItem.U1(1))
            .AddStandardVariable(1, GemStandardVariable.Clock)
            .AddStandardVariable(2, GemStandardVariable.SpoolStartTime)
            .AddStandardVariable(3, GemStandardVariable.SpoolFullTime)
            .AddStatusVariable(4, "Pressure", static () => SecsItem.U1(7))
            .AddEvent(10, "First");

    [Theory(Timeout = 15_000)]
    [InlineData(0, SecsTimeFormat.Characters12)]
    [InlineData(1, SecsTimeFormat.Characters16)]
    [InlineData(2, SecsTimeFormat.Extended)]
    public async Task Every_time_it_sends_has_the_form_the_host_asked_for(byte value, SecsTimeFormat format)
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(
            Declare,
            static options => options.SpoolCapacity = 1,
            spool: new GemInMemorySpool(1),
            traces: true);
        await link.OpenAsync();
        await SetAsync(link, SecsItem.U4(value));
        Assert.Equal(format, link.Options.TimeFormat);

        using (var read = await link.RequestAsync(new SecsMessage(2, 13) { Item = SecsItem.L(SecsItem.U4(Format)) }))
        {
            Assert.Equal(SecsItem.L(SecsItem.U1(value)), read.Item);
        }

        // Its clock, asked for and as a variable. The spool has never been anything, and that has no form.
        var now = SecsItem.A(SecsTime.Format(link.Clock.GetUtcNow(), format));
        using (var time = await link.RequestAsync(new SecsMessage(2, 17)))
        {
            Assert.Equal(now, time.Item);
        }

        Assert.Equal(SecsItem.L(now, SecsItem.A(string.Empty), SecsItem.A(string.Empty)), await VariablesAsync(link));

        // An exception.
        var posting = link.Equipment.PostExceptionAsync("E-1", "ALARM", "text", GemLink.Token).AsTask();
        using (var exception = await link.ReceiveAsync())
        {
            Assert.Equal((5, 9), (exception.S, exception.F));
            Assert.Equal(now, exception.Item![0]);
        }

        Assert.True(await posting);

        // A trace of one sample.
        using (var traced = await link.RequestAsync(new SecsMessage(2, 23)
        {
            Item = SecsItem.L(SecsItem.U4(1), SecsItem.A("000001"), SecsItem.U4(1), SecsItem.U4(1), SecsItem.L(SecsItem.U4(4))),
        }))
        {
            Assert.Equal((byte)0, traced.Item!.FirstValueOrDefault<byte>());
        }

        link.Clock.Advance(TimeSpan.FromSeconds(1));
        using (var trace = await link.ReceiveAsync())
        {
            Assert.Equal((6, 1), (trace.S, trace.F));
            Assert.Equal(SecsItem.A(SecsTime.Format(link.Clock.GetUtcNow(), format)), trace.Item![2]);
        }

        // And the spool, once it has started and filled.
        await link.DeselectAsync();
        await GemLink.WaitUntilAsync(() => link.Equipment.SpoolState == GemSpoolState.Active, "the spool");
        await link.Equipment.TriggerEventAsync(10, GemLink.Token);
        await link.Equipment.TriggerEventAsync(10, GemLink.Token);
        var later = SecsItem.A(SecsTime.Format(link.Clock.GetUtcNow(), format));
        Assert.Equal((later, later), (link.Equipment.Model.Variables[2].Read(), link.Equipment.Model.Variables[3].Read()));
    }

    [Fact(Timeout = 15_000)]
    public async Task Sixteen_characters_until_a_host_says_otherwise_and_nothing_but_the_three()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Declare);
        await link.OpenAsync();
        Assert.Equal(SecsTimeFormat.Characters16, link.Options.TimeFormat);

        foreach (var value in new[] { SecsItem.U1(3), SecsItem.U4(256), SecsItem.I1(-1), SecsItem.Boolean(true), SecsItem.A("two"), SecsItem.U1(1, 2), SecsItem.L() })
        {
            using var refused = await link.RequestAsync(Setting(value));
            Assert.Equal((byte)GemEquipmentConstantAcknowledgement.OutOfRange, refused.Item!.FirstValueOrDefault<byte>());
        }

        Assert.Equal(SecsTimeFormat.Characters16, link.Options.TimeFormat);

        using var names = await link.RequestAsync(new SecsMessage(2, 29) { Item = SecsItem.L() });
        Assert.Equal(
            SecsItem.L(SecsItem.L(
                SecsItem.U4(Format), SecsItem.A("TimeFormat"), SecsItem.U1(0), SecsItem.U1(2), SecsItem.U1(1), SecsItem.A(string.Empty))),
            names.Item);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("300102030405", "2030-01-02T03:04:05.000Z")]
    [InlineData("2030010203040506", "2030-01-02T03:04:05.060Z")]
    [InlineData("2030-01-02T03:04:05.067Z", "2030-01-02T03:04:05.067Z")]
    [InlineData("2030-01-02T10:04:05.067+07:00", "2030-01-02T03:04:05.067Z")]
    public async Task A_host_sets_the_clock_in_any_of_them(string text, string expected)
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = GemLink.Start(Declare, static options => options.TimeFormat = SecsTimeFormat.Extended);
        await link.OpenAsync();

        using var set = await link.RequestAsync(new SecsMessage(2, 31) { Item = SecsItem.A(text) });
        Assert.Equal((byte)GemTimeAcknowledgement.Accepted, set.Item!.FirstValueOrDefault<byte>());
        using var time = await link.RequestAsync(new SecsMessage(2, 17));
        Assert.Equal(expected, time.Item!.GetString());
    }

    [Fact(Timeout = 15_000)]
    public async Task This_librarys_host_reads_all_three()
    {
        _ = TestContext.Current.CancellationToken;

        foreach (var format in Enum.GetValues<SecsTimeFormat>())
        {
            await using var pair = GemPair.Start(Declare, options => options.TimeFormat = format);
            await pair.OpenAsync();

            Assert.True(SecsTime.TryParse(SecsTime.Format(pair.Clock.GetUtcNow(), format), out var expected));
            Assert.Equal(expected, await pair.Host.ReadClockAsync(GemPair.Token));
        }
    }

    [Theory]
    [InlineData(SecsTimeFormat.Characters12, null)]
    [InlineData((SecsTimeFormat)3, "TimeFormat is 3, and a time has one of three forms.")]
    public void A_form_there_is_none_of_is_refused_on_start(SecsTimeFormat format, string? failure)
        => Assert.Equal(failure, new GemOptionsValidator().Validate(null, new GemOptions { TimeFormat = format }).FailureMessage);

    private static async Task<SecsItem?> VariablesAsync(GemLink link)
    {
        // Not disposed: the values are text, which owns nothing.
        var values = await link.RequestAsync(new SecsMessage(1, 3) { Item = SecsItem.L(SecsItem.U4(1), SecsItem.U4(2), SecsItem.U4(3)) });

        return values.Item;
    }

    private static SecsMessage Setting(SecsItem value) => new(2, 15) { Item = SecsItem.L(SecsItem.L(SecsItem.U4(Format), value)) };

    private static async Task SetAsync(GemLink link, SecsItem value)
    {
        using var set = await link.RequestAsync(Setting(value));
        Assert.Equal((byte)GemEquipmentConstantAcknowledgement.Accepted, set.Item!.FirstValueOrDefault<byte>());
    }
}
