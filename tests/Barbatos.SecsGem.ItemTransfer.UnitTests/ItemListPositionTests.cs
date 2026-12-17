// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ItemTransfer.UnitTests;

/// <summary>
/// S21F3's <c>ATTRID</c> list is as long as the host sent it.
/// </summary>
/// <remarks>
/// The empty list asks for every attribute the item has, which is stream 14's reading of the same
/// item - so a reader that dropped a name it read as empty, or ignored a bare name where a list of
/// one was expected, turned a request for one attribute into a request for all of them.
/// </remarks>
public class ItemListPositionTests
{
    private static ItemPair WithOneItem()
    {
        var pair = ItemPair.Start();

        pair.RightStore.Add(
            new Item { Id = "LOG-1", Type = "log", Length = 1 },
            attributes:
            [
                new ItemAttribute { Name = "Capture", Value = SecsItem.A("2026-12-17") },
                new ItemAttribute { Name = "Tool", Value = SecsItem.A("PM1") },
            ]);

        return pair;
    }

    private static SecsMessage Request(SecsItem attributes)
        => new(21, 3, replyExpected: true)
        {
            Name = "ItemAttributesRequest",
            Item = SecsItem.L(SecsItem.A("LOG-1").Named("ITEMID"), attributes),
        };

    [Theory]
    [InlineData("zero-length")]
    [InlineData("spaces")]
    public async Task An_empty_name_in_a_list_of_one_asks_for_no_attribute_rather_than_every_one(string shape)
    {
        await using var pair = WithOneItem();
        await pair.OpenAsync();

        using var primary = Request(SecsItem.L(shape == "spaces" ? SecsItem.A("     ") : SecsItem.A(string.Empty)));
        using var reply = await pair.LeftLink.SendAsync(primary, ItemPair.Token);

        // The item is there, so the reply names it, with no attribute: none is called nothing. It
        // used to carry both.
        Assert.Equal(4, reply.F);
        Assert.Equal(2, reply.Item!.Count);
        Assert.Equal(0, reply.Item[1].Count);
    }

    [Fact]
    public async Task A_bare_name_is_a_list_of_one_and_not_the_empty_list()
    {
        await using var pair = WithOneItem();
        await pair.OpenAsync();

        using var primary = Request(SecsItem.A("Tool"));
        using var reply = await pair.LeftLink.SendAsync(primary, ItemPair.Token);

        var only = Assert.Single(reply.Item![1].Items.ToArray());
        Assert.Equal("Tool", only[0].GetString().TrimEnd());
    }

    [Fact]
    public async Task The_hosts_own_empty_list_still_asks_for_every_attribute()
    {
        await using var pair = WithOneItem();
        await pair.OpenAsync();

        using var primary = Request(SecsItem.L());
        using var reply = await pair.LeftLink.SendAsync(primary, ItemPair.Token);

        Assert.Equal(2, reply.Item![1].Count);
    }
}
