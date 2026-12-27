// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>A machine that asks its host for the time - S2F17 from the equipment.</summary>
public sealed class GemClockTests
{
    private static readonly DateTime Earlier = new(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc);

    [Theory(Timeout = 15_000)]
    [InlineData("2031020304050678", 678)]
    [InlineData("20310203040506", 600)]
    [InlineData("310203040506", 600)]
    public async Task The_answer_is_the_machines_time(string time, int hundredths)
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = await MovedAsync();

        var asking = link.Equipment.SynchronizeClockAsync(GemLink.Token).AsTask();
        using var question = await link.ReceiveAsync(body: SecsItem.A(time));

        Assert.Equal((2, 17), (question.S, question.F));
        Assert.Null(question.Item);
        Assert.True(await asking);
        Assert.Equal(new DateTime(2031, 2, 3, 4, 5, 0, DateTimeKind.Utc).AddMilliseconds(hundredths * 10), link.Equipment.Now);

        // An offset, so it goes on from there, and it is what the host is told in its turn.
        link.Clock.Advance(TimeSpan.FromSeconds(1));
        using var told = await link.RequestAsync(new SecsMessage(2, 17));
        Assert.Equal(time.Length == 16 ? "2031020304050778" : "2031020304050700", told.Item!.GetString());
    }

    [Theory(Timeout = 15_000)]
    [InlineData("empty")]
    [InlineData("text")]
    [InlineData("a number")]
    [InlineData("a list")]
    public async Task An_answer_without_a_time_leaves_the_clock(string shape)
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = await MovedAsync();

        var asking = link.Equipment.SynchronizeClockAsync(GemLink.Token).AsTask();
        using var question = await link.ReceiveAsync(body: shape switch
        {
            "empty" => SecsItem.A(string.Empty),
            "text" => SecsItem.A("half past nine"),
            "a number" => SecsItem.U8(2_031_020_304_050_678),
            _ => SecsItem.L(SecsItem.A("2031020304050678")),
        });

        Assert.False(await asking);
        Assert.Equal(Earlier, link.Equipment.Now);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_off_line_machine_does_not_ask()
    {
        _ = TestContext.Current.CancellationToken;
        await using var link = await MovedAsync();
        Assert.True(link.Equipment.GoOffline());

        Assert.False(await link.Equipment.SynchronizeClockAsync(GemLink.Token).AsTask().WaitAsync(TimeSpan.FromSeconds(5), GemLink.Token));
        Assert.Equal(Earlier, link.Equipment.Now);
    }

    /// <summary>A machine whose clock a host has moved, so that every answer has something to change.</summary>
    private static async Task<GemLink> MovedAsync()
    {
        var link = GemLink.Start();
        await link.OpenAsync();
        using var set = await link.RequestAsync(new SecsMessage(2, 31) { Item = SecsItem.A("20200102030405") });
        Assert.Equal((byte)GemTimeAcknowledgement.Accepted, set.Item!.FirstValueOrDefault<byte>());

        return link;
    }
}
