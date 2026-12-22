// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ItemTransfer.UnitTests;

/// <summary>An <c>ITEMTYPE</c> this end cannot read is not the empty one, which asks for every type.</summary>
public sealed class ItemNameFieldTests
{
    /// <summary>Items that are there and hold no word. Several numbers are not one of them.</summary>
    private static SecsItem Shape(string shape) => shape switch
    {
        "a list" => SecsItem.L(SecsItem.A("X"), SecsItem.A("Y")),
        "a float" => SecsItem.F4(1.5f),
        "a negative number" => SecsItem.I4(-1),
        "several numbers" => SecsItem.U4(7, 8),
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    private static ItemPair TwoTypes()
    {
        var pair = ItemPair.Start();

        pair.RightStore.Add(new Item { Id = "7", Type = "log", Length = 1 });
        pair.RightStore.Add(new Item { Id = "MAP-1", Type = "map", Length = 1 });

        return pair;
    }

    private static async Task<SecsItem> AskAsync(ItemPair pair, byte function, SecsItem body, CancellationToken token)
    {
        using var primary = new SecsMessage(21, function, replyExpected: true) { Item = body };
        using var reply = await pair.LeftLink.SendAsync(primary, token);

        return SecsItem.Decode(reply.Item!.ToByteArray());
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a list")]
    [InlineData("a float")]
    [InlineData("a negative number")]
    [InlineData("several numbers")]
    public async Task A_type_that_is_not_a_word_lists_nothing(string shape)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = TwoTypes();
        await pair.OpenAsync();

        Assert.Equal(0, (await AskAsync(pair, 1, Shape(shape), token)).Count);
        Assert.Equal(1, (await AskAsync(pair, 1, SecsItem.A("log"), token)).Count);
        Assert.Equal(2, (await AskAsync(pair, 1, SecsItem.A(string.Empty), token)).Count);
        Assert.Equal(2, (await AskAsync(pair, 1, SecsItem.U4(), token)).Count);
        Assert.Equal(2, (await AskAsync(pair, 1, SecsItem.L(), token)).Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task Several_numbers_are_not_the_item_the_first_of_them_names()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = TwoTypes();
        await pair.OpenAsync();

        var refused = await AskAsync(pair, 17, SecsItem.U4(7, 8), token);

        Assert.NotEqual(0, refused.FirstValueOrDefault<byte>());
        Assert.Equal(2, pair.RightStore.Count);

        var deleted = await AskAsync(pair, 17, SecsItem.U4(7), token);

        Assert.Equal(0, deleted.FirstValueOrDefault<byte>());
        Assert.Equal(1, pair.RightStore.Count);
    }
}
