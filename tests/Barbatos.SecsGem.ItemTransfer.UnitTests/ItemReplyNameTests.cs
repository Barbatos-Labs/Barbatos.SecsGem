// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ItemTransfer.UnitTests;

/// <summary>Attributes under an <c>ITEMID</c> nobody can read are no answer about any item.</summary>
public sealed class ItemReplyNameTests
{
    private static async Task<ItemPair> AnsweringAsync(Func<SecsItem> name)
    {
        var pair = ItemPair.Start(answerRight: _ => new SecsMessage(21, 4, replyExpected: false)
        {
            Item = SecsItem.L(name(), SecsItem.L(SecsItem.L(SecsItem.A("REV"), SecsItem.A("B")))),
        });

        await pair.OpenAsync();
        return pair;
    }

    [Fact(Timeout = 15_000)]
    public async Task An_identifier_that_is_not_a_word_is_no_answer_and_nothing_is_read()
    {
        var token = TestContext.Current.CancellationToken;
        var read = 0;

        foreach (var shape in new Func<SecsItem>[]
        {
            () => SecsItem.L(SecsItem.A("RECIPE-A")), () => SecsItem.F4(1.5f), () => SecsItem.U4(7, 8),
        })
        {
            await using var pair = await AnsweringAsync(shape);

            await Assert.ThrowsAsync<SecsException>(async () => await pair.Left.AttributesAsync(
                new ItemAttributeRequest { ItemId = "RECIPE-A" }, _ => read++, token));
        }

        Assert.Equal(0, read);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_empty_identifier_and_a_padded_one_are_still_read()
    {
        var token = TestContext.Current.CancellationToken;

        foreach (var shape in new Func<SecsItem>[] { () => SecsItem.L(), () => SecsItem.A(string.Empty), () => SecsItem.A("RECIPE-A  ") })
        {
            await using var pair = await AnsweringAsync(shape);

            Assert.Equal(1, await pair.Left.AttributesAsync(
                new ItemAttributeRequest { ItemId = "RECIPE-A " }, attributes => attributes.Count, token));
        }
    }
}
