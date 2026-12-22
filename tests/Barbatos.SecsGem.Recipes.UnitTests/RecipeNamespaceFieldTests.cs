// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Recipes.UnitTests;

/// <summary>A namespace this end cannot read is refused, not read as the unnamed one.</summary>
/// <remarks>
/// A machine with one unnamed namespace is an ordinary machine, so the empty string is a real place
/// to delete from, copy into or rename in - and an <c>RCPSPEC</c> nobody could read used to name it.
/// </remarks>
public sealed class RecipeNamespaceFieldTests
{
    private static RecipeInMemoryStore Store()
    {
        var store = new RecipeInMemoryStore();

        store.AddNamespace(string.Empty);
        store.AddNamespace("PROD");
        store.Add(string.Empty, "ETCH-7", new byte[] { 1 });
        store.Add("PROD", "ETCH-7", new byte[] { 2 });
        store.Add("PROD", "7", new byte[] { 3 });
        store.SetNamespaceAttribute(string.Empty, "OWNER", SecsItem.A("fab"));

        return store;
    }

    /// <summary>Items that are there and hold no word. Several numbers are not one of them.</summary>
    private static SecsItem Shape(string shape) => shape switch
    {
        "a list" => SecsItem.L(SecsItem.A("X"), SecsItem.A("Y")),
        "a float" => SecsItem.F4(1.5f),
        "a negative number" => SecsItem.I4(-1),
        "several numbers" => SecsItem.U4(7, 8),
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    private static async Task<SecsItem> AskAsync(
        RecipePair pair, byte stream, byte function, CancellationToken token, params SecsItem[] fields)
    {
        using var primary = new SecsMessage(stream, function, replyExpected: true) { Item = SecsItem.L(fields) };
        using var reply = await pair.HostLink.SendAsync(primary, token);

        return SecsItem.Decode(reply.Item!.ToByteArray());
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a list")]
    [InlineData("a float")]
    [InlineData("a negative number")]
    [InlineData("several numbers")]
    public async Task A_namespace_that_is_not_a_word_reaches_no_recipe(string shape)
    {
        var token = TestContext.Current.CancellationToken;
        var store = Store();
        await using var pair = RecipePair.Start(store: store);
        await pair.OpenAsync();

        // One row of each reader: the two-item body, the copy's destination, and the namespace
        // attribute, whose reply has no code and says no with a value of nothing.
        var deleted = await AskAsync(pair, 15, 13, token, Shape(shape), SecsItem.A("ETCH-7"));
        var copied = await AskAsync(
            pair, 15, 21, token, SecsItem.A("PROD"), SecsItem.A("7"), Shape(shape), SecsItem.A("COPY"));
        var asked = await AskAsync(pair, 15, 51, token, Shape(shape), SecsItem.A("OWNER"));

        Assert.Equal((byte)RecipeAcknowledgement.Rejected, deleted.FirstValueOrDefault<byte>());
        Assert.Equal((byte)RecipeAcknowledgement.Rejected, copied.FirstValueOrDefault<byte>());
        Assert.Equal(0, asked[1].Count);
        Assert.NotNull(store.Find(string.Empty, "ETCH-7"));
        Assert.Null(store.Find(string.Empty, "COPY"));
    }

    [Fact(Timeout = 15_000)]
    public async Task Several_numbers_are_not_the_recipe_the_first_of_them_names()
    {
        var token = TestContext.Current.CancellationToken;
        var store = Store();
        await using var pair = RecipePair.Start(store: store);
        await pair.OpenAsync();

        var refused = await AskAsync(pair, 15, 13, token, SecsItem.A("PROD"), SecsItem.U4(7, 8));

        Assert.Equal((byte)RecipeAcknowledgement.Rejected, refused.FirstValueOrDefault<byte>());
        Assert.NotNull(store.Find("PROD", "7"));

        // One number is still the digits it is written with.
        var deleted = await AskAsync(pair, 15, 13, token, SecsItem.A("PROD"), SecsItem.U4(7));

        Assert.Equal((byte)RecipeAcknowledgement.Accepted, deleted.FirstValueOrDefault<byte>());
        Assert.Null(store.Find("PROD", "7"));
    }

    [Theory(Timeout = 15_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_senders_own_empty_namespace_is_the_unnamed_one(bool text)
    {
        var token = TestContext.Current.CancellationToken;
        var store = Store();
        await using var pair = RecipePair.Start(store: store);
        await pair.OpenAsync();

        SecsItem Empty() => text ? SecsItem.A(string.Empty) : SecsItem.L();

        var asked = await AskAsync(pair, 15, 51, token, Empty(), SecsItem.A("OWNER"));
        var copied = await AskAsync(
            pair, 15, 21, token, SecsItem.A("PROD"), SecsItem.A("7"), Empty(), SecsItem.A("COPY"));
        var deleted = await AskAsync(pair, 15, 13, token, Empty(), SecsItem.A("ETCH-7"));

        Assert.Equal("fab", asked[1].GetString());
        Assert.Equal((byte)RecipeAcknowledgement.Accepted, copied.FirstValueOrDefault<byte>());
        Assert.Equal((byte)RecipeAcknowledgement.Accepted, deleted.FirstValueOrDefault<byte>());
        Assert.NotNull(store.Find(string.Empty, "COPY"));
        Assert.Null(store.Find(string.Empty, "ETCH-7"));
    }
}
