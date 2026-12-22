// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Recipes.UnitTests;

/// <summary>
/// Null is the machine saying it does not have the thing, and a caller acts on it. So it comes from
/// the one body that says so, a zero-length one, and never from a body this end could not read.
/// </summary>
public sealed class RecipeNothingTests
{
    private static async Task<object?> FetchAsync(string row, SecsItem? body)
    {
        var token = TestContext.Current.CancellationToken;

        await using var pair = RecipePair.Start(answerEquipment: transaction =>
            new SecsMessage(transaction.S, (byte)(transaction.F + 1), replyExpected: false) { Item = body });

        await pair.OpenAsync();

        var host = pair.Host;

        return row switch
        {
            "S15F28" => await host.RequestAttributeAsync("PROD", "ETCH-7", "OWNER", token),
            "S15F36" => await host.RequestCurrentRecipeAsync("PROD", token),
            "S15F38" => await host.RequestExistenceAsync("PROD", "ETCH-7", token) ? true : null,
            "S15F40" => await host.RequestSpaceAsync("PROD", token),
            "S15F52" => await host.RequestNamespaceAttributeAsync("PROD", "OWNER", token),
            "S20F26" => await host.RequestLockStatusAsync("PROD", "ETCH-7", token),
            _ => throw new ArgumentOutOfRangeException(nameof(row), row, "No such fetch."),
        };
    }

    [Theory(Timeout = 15_000)]
    [InlineData("S15F28")]
    [InlineData("S15F36")]
    [InlineData("S15F38")]
    [InlineData("S15F40")]
    [InlineData("S15F52")]
    [InlineData("S20F26")]
    public async Task A_reply_with_nothing_in_it_is_a_machine_without_the_thing(string row)
    {
        _ = TestContext.Current.CancellationToken;

        Assert.Null(await FetchAsync(row, null));
        Assert.Null(await FetchAsync(row, SecsItem.L()));
        Assert.Null(await FetchAsync(row, SecsItem.A(string.Empty)));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("S15F28")]
    [InlineData("S15F36")]
    [InlineData("S15F38")]
    [InlineData("S15F40")]
    [InlineData("S15F52")]
    [InlineData("S20F26")]
    public async Task A_reply_this_host_cannot_read_is_not_a_machine_without_the_thing(string row)
    {
        _ = TestContext.Current.CancellationToken;

        foreach (var body in new[] { SecsItem.I4(-7), SecsItem.L(SecsItem.L(SecsItem.A("A"), SecsItem.A("B"))) })
        {
            var thrown = await Assert.ThrowsAsync<SecsException>(() => FetchAsync(row, body));

            Assert.Contains(row, thrown.Message, StringComparison.Ordinal);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_selected_recipe_named_by_a_number_has_the_name_the_directory_gives_it()
    {
        _ = TestContext.Current.CancellationToken;

        var selected = Assert.IsType<(string RecipeId, RecipeVersion? Version)>(
            await FetchAsync("S15F36", SecsItem.L(SecsItem.U4(7), SecsItem.L())));

        Assert.Equal("7", selected.RecipeId);

        await Assert.ThrowsAsync<SecsException>(
            () => FetchAsync("S15F36", SecsItem.L(SecsItem.U4(7, 8), SecsItem.L())));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_acceptance_with_no_recipe_beside_it_is_not_an_empty_recipe_and_a_refusal_stands_alone()
    {
        var token = TestContext.Current.CancellationToken;
        SecsItem body = SecsItem.L();

        await using var pair = RecipePair.Start(answerEquipment: transaction =>
            new SecsMessage(transaction.S, (byte)(transaction.F + 1), replyExpected: false) { Item = body });

        await pair.OpenAsync();

        var version = RecipeVersion.From(SecsItem.A("2"));

        foreach (var build in new Func<SecsItem>[]
        {
            () => SecsItem.L(SecsItem.B(0)),
            () => SecsItem.L(SecsItem.B(0), SecsItem.L()),
            () => SecsItem.L(SecsItem.B(0), SecsItem.U4(7)),
        })
        {
            body = build();
            await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.UploadAsync("PROD", "ETCH-7", token));

            body = build();
            await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.UploadAsync("PROD", "ETCH-7", version, token));
        }

        // The refusal is the answer, whatever a machine puts where the recipe would have been.
        foreach (var build in new Func<SecsItem>[]
        {
            () => SecsItem.L(SecsItem.B(1)),
            () => SecsItem.L(SecsItem.B(1), SecsItem.L()),
        })
        {
            body = build();

            var (acknowledgement, recipe) = await pair.Host.UploadAsync("PROD", "ETCH-7", token);

            Assert.Equal(RecipeAcknowledgement.Rejected, acknowledgement);
            Assert.Null(recipe);
        }
    }

    [Theory(Timeout = 15_000)]
    [InlineData("S15F28")]
    [InlineData("S15F52")]
    public async Task Another_attributes_value_is_not_the_one_that_was_asked_for(string row)
    {
        _ = TestContext.Current.CancellationToken;

        // The value came back with no name beside it, so a host read one attribute as another.
        var thrown = await Assert.ThrowsAsync<SecsException>(
            () => FetchAsync(row, SecsItem.L(SecsItem.A("STATE"), SecsItem.A("HELD"))));

        Assert.Contains("'STATE'", thrown.Message, StringComparison.Ordinal);
        Assert.Contains("'OWNER'", thrown.Message, StringComparison.Ordinal);
        Assert.Contains(row, thrown.Message, StringComparison.Ordinal);

        await Assert.ThrowsAsync<SecsException>(() => FetchAsync(row, SecsItem.L(SecsItem.A("STATE"), SecsItem.L())));
        await Assert.ThrowsAsync<SecsException>(() => FetchAsync(row, SecsItem.L(SecsItem.F4(1.5f), SecsItem.A("HELD"))));

        foreach (var name in new Func<SecsItem>[] { () => SecsItem.A("OWNER  "), () => SecsItem.A(string.Empty), () => SecsItem.L() })
        {
            using var value = Assert.IsAssignableFrom<SecsItem>(
                await FetchAsync(row, SecsItem.L(name(), SecsItem.A("LINE-1"))));

            Assert.Equal("LINE-1", value.GetString());
        }
    }
}
