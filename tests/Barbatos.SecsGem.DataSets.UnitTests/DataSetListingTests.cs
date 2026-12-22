// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.DataSets.UnitTests;

/// <summary>
/// A directory of n is n, or no answer. What a host does with one is compare it with its own, and
/// a data set missing from it is one the machine does not have - so an entry this end could not read,
/// left out, was a claim the machine never made.
/// </summary>
public sealed class DataSetListingTests
{
    [Theory(Timeout = 15_000)]
    [InlineData("text")]
    [InlineData("one past any U4")]
    [InlineData("a negative number")]
    [InlineData("no value")]
    [InlineData("a wrapped word")]
    [InlineData("a list of two")]
    [InlineData("a U8 of two, one past any U4")]
    [InlineData("a signed item of two")]
    public async Task An_entry_with_no_identifier_is_no_answer(string shape)
    {
        var token = TestContext.Current.CancellationToken;

        SecsItem Entry() => shape switch
        {
            "text" => SecsItem.A("three"),
            "one past any U4" => SecsItem.U8((ulong)uint.MaxValue + 1),
            "a negative number" => SecsItem.I4(-3),
            "no value" => SecsItem.U4(),
            "a wrapped word" => SecsItem.L(SecsItem.A("three")),
            "a list of two" => SecsItem.L(SecsItem.U4(3), SecsItem.U4(4)),
            "a U8 of two, one past any U4" => SecsItem.U8(3, (ulong)uint.MaxValue + 1),
            _ => SecsItem.I4(3, 4),
        };

        await using var pair = DataSetPair.Start(answer: _ => new SecsMessage(13, 12, replyExpected: false)
        {
            Item = SecsItem.L(SecsItem.U4(1), Entry(), SecsItem.U4(5)),
        });

        await pair.OpenAsync();

        var thrown = await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.ListAsync(token));

        Assert.Contains("S13F12", thrown.Message, StringComparison.Ordinal);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(SecsFormat.U1)]
    [InlineData(SecsFormat.U2)]
    [InlineData(SecsFormat.U4)]
    [InlineData(SecsFormat.U8)]
    public async Task Every_identifier_in_one_item_is_read_in_any_unsigned_width(SecsFormat format)
    {
        // Only a U4 was, so a machine that packed them into a U2 was one with no data sets.
        SecsItem All() => format switch
        {
            SecsFormat.U1 => SecsItem.U1(3, 4, 5),
            SecsFormat.U2 => SecsItem.U2(3, 4, 5),
            SecsFormat.U4 => SecsItem.U4(3, 4, 5),
            _ => SecsItem.U8(3, 4, 5),
        };

        var nested = false;

        await using var pair = DataSetPair.Start(answer: _ => new SecsMessage(13, 12, replyExpected: false)
        {
            Item = nested ? SecsItem.L(SecsItem.U4(1), All()) : All(),
        });

        await pair.OpenAsync();
        var token = TestContext.Current.CancellationToken;

        Assert.Equal<uint>([3, 4, 5], await pair.Host.ListAsync(token));

        nested = true;
        Assert.Equal<uint>([1, 3, 4, 5], await pair.Host.ListAsync(token));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("none")]
    [InlineData("an empty list")]
    [InlineData("an empty item")]
    public async Task A_reply_with_nothing_in_it_is_a_machine_with_none(string shape)
    {
        await using var pair = DataSetPair.Start(answer: _ => new SecsMessage(13, 12, replyExpected: false)
        {
            Item = shape switch { "none" => null, "an empty list" => SecsItem.L(), _ => SecsItem.U4() },
        });

        await pair.OpenAsync();

        Assert.Empty(await pair.Host.ListAsync(TestContext.Current.CancellationToken));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_bare_word_is_not_a_machine_with_none()
    {
        await using var pair = DataSetPair.Start(answer: _ => new SecsMessage(13, 12, replyExpected: false)
        {
            Item = SecsItem.A("NONE"),
        });

        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(async () =>
            await pair.Host.ListAsync(TestContext.Current.CancellationToken));
    }
}
