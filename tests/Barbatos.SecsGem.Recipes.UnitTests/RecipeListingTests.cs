// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Recipes.UnitTests;

/// <summary>
/// A directory of n is n, or no answer. What a host does with one is compare it with its own, and
/// a recipe missing from it is one the machine does not have - so an entry this end could not read,
/// left out, was a claim the machine never made.
/// </summary>
public sealed class RecipeListingTests
{
    [Theory(Timeout = 15_000)]
    [InlineData("a blank name")]
    [InlineData("an empty name")]
    [InlineData("a wrapped blank")]
    [InlineData("a list of two")]
    [InlineData("a number of three values")]
    public async Task A_namespace_with_no_name_is_no_answer(string shape)
    {
        var token = TestContext.Current.CancellationToken;

        await using var pair = RecipePair.Start(answerEquipment: _ => new SecsMessage(15, 2, replyExpected: false)
        {
            Item = SecsItem.L(SecsItem.A("DEV"), shape switch
            {
                "a blank name" => SecsItem.A("   "),
                "an empty name" => SecsItem.A(string.Empty),
                "a wrapped blank" => SecsItem.L(SecsItem.A("   ")),
                "a list of two" => SecsItem.L(SecsItem.A("A"), SecsItem.A("B")),
                _ => SecsItem.U4(7, 8, 9),
            }),
        });

        await pair.OpenAsync();

        // A namespace the list leaves out is one the machine does not have, and a host creates it.
        var thrown = await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.ListNamespacesAsync(token));

        Assert.Contains("S15F2", thrown.Message, StringComparison.Ordinal);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a blank name")]
    [InlineData("an empty name")]
    [InlineData("a number of three values")]
    [InlineData("an empty entry")]
    [InlineData("an entry that is not a list")]
    [InlineData("a word")]
    public async Task An_entry_that_names_no_recipe_is_no_answer_in_any_of_the_three_directories(string shape)
    {
        var token = TestContext.Current.CancellationToken;

        await using var pair = RecipePair.Start(answerEquipment: transaction => new SecsMessage(transaction.S, 4, replyExpected: false)
        {
            Item = shape switch
            {
                "a blank name" => SecsItem.L(SecsItem.L(SecsItem.A("ETCH-7")), SecsItem.L(SecsItem.A("   "))),
                "an empty name" => SecsItem.L(SecsItem.L(SecsItem.A("ETCH-7")), SecsItem.L(SecsItem.A(string.Empty))),
                "a number of three values" => SecsItem.L(SecsItem.L(SecsItem.A("ETCH-7")), SecsItem.L(SecsItem.U4(7, 8, 9))),
                "an empty entry" => SecsItem.L(SecsItem.L(SecsItem.A("ETCH-7")), SecsItem.L()),
                "an entry that is not a list" => SecsItem.L(SecsItem.L(SecsItem.A("ETCH-7")), SecsItem.A("CLEAN-1")),
                _ => SecsItem.A("not a directory"),
            },
        });

        await pair.OpenAsync();

        Assert.Contains("S15F4", (await Assert.ThrowsAsync<SecsException>(async () =>
            await pair.Host.RequestDirectoryAsync("DEV", token))).Message, StringComparison.Ordinal);
        Assert.Contains("S20F4", (await Assert.ThrowsAsync<SecsException>(async () =>
            await pair.Host.RequestDirectoryWithLocksAsync("DEV", token))).Message, StringComparison.Ordinal);
        Assert.Contains("S19F4", (await Assert.ThrowsAsync<SecsException>(async () =>
            await pair.Host.RequestDirectoryWithTimesAsync("DEV", token))).Message, StringComparison.Ordinal);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("no name")]
    [InlineData("no value")]
    [InlineData("not a pair")]
    [InlineData("a word")]
    public async Task An_attribute_with_no_name_or_no_value_is_no_answer(string shape)
    {
        var token = TestContext.Current.CancellationToken;

        SecsItem Attributes()
        {
            var whole = SecsItem.L(SecsItem.A("Chamber"), SecsItem.A("A"));

            return shape switch
            {
                "no name" => SecsItem.L(whole, SecsItem.L(SecsItem.A(" "), SecsItem.A("B"))),
                "no value" => SecsItem.L(whole, SecsItem.L(SecsItem.A("Pressure"))),
                "not a pair" => SecsItem.L(whole, SecsItem.A("Pressure")),
                _ => SecsItem.A("none"),
            };
        }

        await using var pair = RecipePair.Start(answerEquipment: transaction => new SecsMessage(transaction.S, 4, replyExpected: false)
        {
            Item = SecsItem.L(transaction.S == 15
                ? SecsItem.L(SecsItem.A("ETCH-7"), SecsItem.L(), SecsItem.U4(18), Attributes())
                : SecsItem.L(SecsItem.A("ETCH-7"), SecsItem.L(), SecsItem.U4(18), SecsItem.Boolean(false), Attributes())),
        });

        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.RequestDirectoryAsync("DEV", token));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.RequestDirectoryWithLocksAsync("DEV", token));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("none")]
    [InlineData("an empty list")]
    [InlineData("an empty item")]
    public async Task A_reply_with_nothing_in_it_is_a_machine_with_none(string shape)
    {
        await using var pair = RecipePair.Start(answerEquipment: transaction => new SecsMessage(
            transaction.S,
            (byte)(transaction.F + 1),
            replyExpected: false)
        {
            Item = shape switch { "none" => null, "an empty list" => SecsItem.L(), _ => SecsItem.A(string.Empty) },
        });

        await pair.OpenAsync();
        var token = TestContext.Current.CancellationToken;

        Assert.Empty(await pair.Host.ListNamespacesAsync(token));
        Assert.Empty(await pair.Host.RequestDirectoryAsync("DEV", token));
        Assert.Empty(await pair.Host.RequestDirectoryWithLocksAsync("DEV", token));
        Assert.Empty(await pair.Host.RequestDirectoryWithTimesAsync("DEV", token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_verdict_keeps_every_name_it_came_with_and_one_sent_bare()
    {
        var bare = false;

        await using var pair = RecipePair.Start(answerEquipment: _ => new SecsMessage(15, 44, replyExpected: false)
        {
            Item = SecsItem.L(
                SecsItem.B(1),
                bare ? SecsItem.A("PRESSURE") : SecsItem.L(SecsItem.A("PRESSURE"), SecsItem.L(), SecsItem.A("FLOW"))),
        });

        await pair.OpenAsync();
        var token = TestContext.Current.CancellationToken;

        // Three faults found is not two. Which one the second was, this end cannot say.
        Assert.Equal<string>(
            ["PRESSURE", string.Empty, "FLOW"],
            (await pair.Host.ValidateAsync("DEV", "ETCH-7", token)).AttributeNames);

        bare = true;
        Assert.Equal<string>(["PRESSURE"], (await pair.Host.ValidateAsync("DEV", "ETCH-7", token)).AttributeNames);
    }
}
