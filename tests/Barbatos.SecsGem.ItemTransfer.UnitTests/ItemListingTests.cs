// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ItemTransfer.UnitTests;

/// <summary>
/// A directory of n is n, or no answer. What a host does with one is compare it with its own, and
/// an item missing from it is one the machine does not have - so an entry this end could not read,
/// left out, was a claim the machine never made.
/// </summary>
public sealed class ItemListingTests
{
    [Theory(Timeout = 15_000)]
    [InlineData("a blank name")]
    [InlineData("an empty name")]
    [InlineData("a short entry")]
    [InlineData("an entry that is not a list")]
    [InlineData("a flat run with a field left over")]
    [InlineData("a flat run with a blank name")]
    [InlineData("a word")]
    public async Task An_entry_that_names_no_item_is_no_answer(string shape)
    {
        var token = TestContext.Current.CancellationToken;

        static SecsItem Row(string id) => SecsItem.L(SecsItem.A(id), SecsItem.A("log"), SecsItem.U4(1));

        await using var pair = ItemPair.Start(answerRight: _ => new SecsMessage(21, 2, replyExpected: false)
        {
            Item = shape switch
            {
                "a blank name" => SecsItem.L(Row("A"), Row("   ")),
                "an empty name" => SecsItem.L(Row("A"), Row(string.Empty)),
                "a short entry" => SecsItem.L(Row("A"), SecsItem.L(SecsItem.A("B"), SecsItem.A("log"))),
                "an entry that is not a list" => SecsItem.L(Row("A"), SecsItem.A("B")),
                "a flat run with a field left over" =>
                    SecsItem.L(SecsItem.A("A"), SecsItem.A("log"), SecsItem.U4(1), SecsItem.A("B")),
                "a flat run with a blank name" => SecsItem.L(SecsItem.A("  "), SecsItem.A("log"), SecsItem.U4(1)),
                _ => SecsItem.A("not a directory at all"),
            },
        });

        await pair.OpenAsync();

        var thrown = await Assert.ThrowsAsync<SecsException>(async () => await pair.Left.ListAsync(cancellationToken: token));

        Assert.Contains("S21F2", thrown.Message, StringComparison.Ordinal);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("no name")]
    [InlineData("no value")]
    [InlineData("not a pair")]
    [InlineData("a flat run with a name left over")]
    [InlineData("a word")]
    public async Task An_attribute_with_no_name_or_no_value_is_no_answer(string shape)
    {
        var token = TestContext.Current.CancellationToken;
        var called = false;

        static SecsItem Pair(string name) => SecsItem.L(SecsItem.A(name), SecsItem.F8(1.5d));

        await using var pair = ItemPair.Start(answerRight: _ => new SecsMessage(21, 4, replyExpected: false)
        {
            Item = SecsItem.L(SecsItem.A("ITEM"), shape switch
            {
                "no name" => SecsItem.L(Pair("Operator"), Pair(string.Empty)),
                "no value" => SecsItem.L(Pair("Operator"), SecsItem.L(SecsItem.A("Temperature"))),
                "not a pair" => SecsItem.L(Pair("Operator"), SecsItem.A("Temperature")),
                "a flat run with a name left over" =>
                    SecsItem.L(SecsItem.A("Operator"), SecsItem.A("AO"), SecsItem.A("Temperature")),
                _ => SecsItem.A("none"),
            }),
        });

        await pair.OpenAsync();

        // An attribute left out of the answer is one the item does not have.
        var thrown = await Assert.ThrowsAsync<SecsException>(async () => await pair.Left.AttributesAsync(
            new ItemAttributeRequest { ItemId = "ITEM" },
            attributes => called = true,
            token));

        Assert.Contains("S21F4", thrown.Message, StringComparison.Ordinal);
        Assert.False(called);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_reply_with_nothing_in_it_is_an_end_with_none()
    {
        SecsItem? body = null;

        await using var pair = ItemPair.Start(answerRight: transaction => new SecsMessage(21, (byte)(transaction.F + 1), replyExpected: false)
        {
            Item = transaction.F == 1 ? body : SecsItem.L(SecsItem.A("ITEM"), SecsItem.L()),
        });

        await pair.OpenAsync();
        var token = TestContext.Current.CancellationToken;

        Assert.Empty(await pair.Left.ListAsync(cancellationToken: token));

        body = SecsItem.L();
        Assert.Empty(await pair.Left.ListAsync(cancellationToken: token));

        Assert.Equal(0, await pair.Left.AttributesAsync(
            new ItemAttributeRequest { ItemId = "ITEM" },
            attributes => attributes.Count,
            token));
    }
}
