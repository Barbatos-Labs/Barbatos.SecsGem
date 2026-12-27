// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Recipes.UnitTests;

/// <summary>What a machine keeps, in memory and in a directory.</summary>
public sealed class RecipeStoreTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Recipes_are_kept_replaced_and_deleted(bool isDurable)
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        using var store = isDurable ? new RecipeStore(directory.Path) : new RecipeStore();
        var recipe = Make.Recipe("PROD>B>", "one", new RecipeAttribute("Author", "me"), new RecipeAttribute("Steps", SecsItem.L(SecsItem.U1(1))));

        var taken = await store.DownloadAsync(recipe, mayOverwrite: false, token);
        Assert.Equal(("B", true), (taken.RecipeId, taken.Reply.IsSuccessful));
        await store.DownloadAsync(new Recipe { Specification = "A", Body = RecipeBody.From([9]) }, false, token);

        Assert.Equal(["A", "PROD>B>"], await store.ListAsync(token));
        Assert.Equal("PROD>B> [Author=me,Steps=L1] text 6F6E65", (await store.FindAsync("B", token))!.Print());
        Assert.Equal("A [] bytes 09", (await store.UploadAsync("A ", token)).Recipe!.Print());

        // Whole specifications: the last bracket may be left out, and another namespace is another recipe.
        Assert.NotNull(await store.FindAsync("PROD>B", token));
        Assert.Null(await store.FindAsync("DEV>B>", token));
        Assert.Equal("CannotPerform: 3 There is no recipe DEV>B>.", (await store.UploadAsync("DEV>B> ", token)).Reply.ToString());

        var again = await store.DownloadAsync(Make.Recipe("DEV>B>", "two"), false, token);
        Assert.Equal(("B", "CannotPerform: 11 There is a recipe B already."), (again.RecipeId, again.Reply.ToString()));
        Assert.Equal("one", (await store.FindAsync("B", token))!.Body.GetText());

        Assert.True((await store.DownloadAsync(Make.Recipe("DEV>B>", "two"), true, token)).Reply.IsSuccessful);
        Assert.Equal(["A", "DEV>B>"], await store.ListAsync(token));
        Assert.Equal("two", (await store.FindAsync("B", token))!.Body.GetText());

        var some = await store.RemoveAsync("", RecipeRemoval.Delete, ["B", "C"], token);
        Assert.Equal("PerformedWithErrors: 3 There is no recipe C.", some.ToString());
        Assert.Equal("CannotPerform: 3 There is no recipe B.; 3 There is no recipe C.", (await store.RemoveAsync("", RecipeRemoval.Delete, ["B", "C"], token)).ToString());
        Assert.Equal(["A"], await store.ListAsync(token));

        Assert.Equal("CannotPerform: 13 No recipe is named.", (await store.RemoveAsync("", RecipeRemoval.Delete, [], token)).ToString());
        Assert.Equal(["A"], await store.ListAsync(token));
        Assert.Equal(isDurable ? Path.GetFullPath(directory.Path) : null, store.Directory);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Selecting_is_all_or_nothing_and_adds_to_what_is_selected(bool isDurable)
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        using var store = isDurable ? new RecipeStore(directory.Path) : new RecipeStore();

        foreach (var id in new[] { "A", "PROD>B>", "C" })
        {
            await store.DownloadAsync(Make.Recipe(id), false, token);
        }

        Assert.Equal(
            "CannotPerform: 3 There is no recipe X.; 12 Recipe A is named twice.",
            (await store.SelectAsync("", [Make.Selection("A"), Make.Selection("X"), Make.Selection("A ")], token)).ToString());
        Assert.Empty(store.Selected);
        Assert.Equal("CannotPerform: 13 No recipe is named.", (await store.SelectAsync("", [], token)).ToString());

        Assert.True((await store.SelectAsync("", [Make.Selection("PROD>B", new RecipeParameter("T", SecsItem.U1(5)))], token)).IsSuccessful);
        var before = store.Selected;
        Assert.True((await store.SelectAsync("", [Make.Selection("A")], token)).IsSuccessful);
        Assert.Equal(["B(T=U1:5)"], before.Select(static one => one.Print()));
        Assert.Equal(["B(T=U1:5)", "A()"], store.Selected.Select(static one => one.Print()));

        await store.SelectAsync("", [Make.Selection("B", new RecipeParameter("T", SecsItem.U1(6)))], token);
        Assert.Equal(["A()", "B(T=U1:6)"], store.Selected.Select(static one => one.Print()));

        // What is in use stays as it is.
        Assert.Equal("CannotPerform: 28 Recipe B is selected.", (await store.DownloadAsync(Make.Recipe("B", "new"), true, token)).Reply.ToString());
        Assert.Equal("CannotPerform: 28 Recipe B is selected.", (await store.RemoveAsync("", RecipeRemoval.Delete, ["B"], token)).ToString());
        Assert.Equal("step 1", (await store.FindAsync("B", token))!.Body.GetText());

        Assert.Equal(
            "PerformedWithErrors: 17 Recipe C is not selected.; 3 There is no recipe X.",
            (await store.RemoveAsync("", RecipeRemoval.Deselect, ["PROD>B>", "C", "X"], token)).ToString());
        Assert.Equal(["A()"], store.Selected.Select(static one => one.Print()));
        Assert.True((await store.RemoveAsync("", RecipeRemoval.Delete, ["B"], token)).IsSuccessful);
        Assert.Equal(2, (await store.ListAsync(token)).Count);
    }

    [Fact]
    public async Task The_machine_has_a_say_in_what_is_selected()
    {
        var token = TestContext.Current.CancellationToken;
        List<string> asked = [];
        using var store = new RecipeStore
        {
            SelectionCheck = (recipe, parameters, _) =>
            {
                asked.Add($"{recipe.Print()} {parameters.Count}");

                return ValueTask.FromResult<IReadOnlyList<ServiceError>>(recipe.Id == "B" ? [new ServiceError(47, "Too hot.")] : []);
            },
        };

        await store.DownloadAsync(Make.Recipe("A", "a"), false, token);
        await store.DownloadAsync(Make.Recipe("B", "b"), false, token);

        Assert.Equal("CannotPerform: 47 Too hot.", (await store.SelectAsync("", [Make.Selection("A"), Make.Selection("B", new RecipeParameter("T", "9"))], token)).ToString());
        Assert.Equal(["A [] text 61 0", "B [] text 62 1"], asked);
        Assert.Empty(store.Selected);
        Assert.True((await store.SelectAsync("", [Make.Selection("A")], token)).IsSuccessful);
    }

    [Fact]
    public async Task Verifying_takes_a_verifier_and_one_recipe()
    {
        var token = TestContext.Current.CancellationToken;
        using var without = new RecipeStore();
        Assert.Equal("CannotPerform: 14 Recipes are not verified here.", (await without.VerifyAsync(Request("A"), token)).Reply.ToString());

        using var store = new RecipeStore
        {
            Executor = "E1",
            Verifier = static (recipe, _) => ValueTask.FromResult<IReadOnlyList<ServiceError>>(recipe.Body.Length > 3 ? [new ServiceError(9, "Too long.")] : []),
        };
        await store.DownloadAsync(Make.Recipe("A", "ab"), false, token);
        await store.DownloadAsync(Make.Recipe("B", "abcd"), false, token);

        var good = await store.VerifyAsync(Request("A"), token);
        Assert.Equal(("A", 0u, "Successful"), (good.RecipeId, good.LinkId, good.Reply.ToString()));

        var bad = await store.VerifyAsync(Request("B"), token);
        Assert.Equal(("B", "PerformedWithErrors: 9 Too long."), (bad.RecipeId, bad.Reply.ToString()));

        Assert.Equal("CannotPerform: 3 There is no recipe C.", (await store.VerifyAsync(Request("C"), token)).Reply.ToString());
        Assert.Equal("CannotPerform: 12 Recipes are verified one at a time here.", (await store.VerifyAsync(Request("A", "B"), token)).Reply.ToString());
        Assert.Equal("CannotPerform: 12 Recipes are verified one at a time here.", (await store.VerifyAsync(Request(), token)).Reply.ToString());

        static RecipeVerifyRequest Request(params string[] ids) => new() { OperationId = 4, Executor = "E1", RecipeIds = ids };
    }

    [Fact]
    public async Task A_request_for_another_executor_is_refused()
    {
        var token = TestContext.Current.CancellationToken;
        using var store = new RecipeStore { Executor = "E1" };
        await store.DownloadAsync(Make.Recipe("A"), false, token);

        const string Refused = "CannotPerform: 1 There is no recipe executor E2.";

        Assert.Equal(Refused, (await store.VerifyAsync(new RecipeVerifyRequest { Executor = "E2", RecipeIds = ["A"] }, token)).Reply.ToString());
        Assert.Equal(Refused, (await store.SelectAsync("E2", [Make.Selection("A")], token)).ToString());
        Assert.Equal(Refused, (await store.RemoveAsync("E2", RecipeRemoval.Delete, ["A"], token)).ToString());
        Assert.True((await store.SelectAsync("E1  ", [Make.Selection("A")], token)).IsSuccessful);
        Assert.True((await store.RemoveAsync("E1", RecipeRemoval.Deselect, ["A"], token)).IsSuccessful);
    }

    [Fact]
    public async Task There_is_a_limit_to_how_many_and_how_long()
    {
        var token = TestContext.Current.CancellationToken;
        using var store = new RecipeStore { MaximumRecipes = 2, MaximumLength = 4 };

        Assert.Equal("CannotPerform: 47 A recipe can have 4 bytes, and this one has 5.", (await store.DownloadAsync(Make.Recipe("A", "abcde"), false, token)).Reply.ToString());
        Assert.True((await store.DownloadAsync(Make.Recipe("A", "abcd"), false, token)).Reply.IsSuccessful);
        Assert.True((await store.DownloadAsync(Make.Recipe("B", "a"), false, token)).Reply.IsSuccessful);
        Assert.Equal("CannotPerform: 32769 There are 2 recipes and no room for another.", (await store.DownloadAsync(Make.Recipe("C", "a"), false, token)).Reply.ToString());
        Assert.True((await store.DownloadAsync(Make.Recipe("B", "b"), true, token)).Reply.IsSuccessful);

        Assert.Throws<ArgumentOutOfRangeException>(static () => new RecipeStore { MaximumRecipes = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(static () => new RecipeStore { MaximumLength = 0 });

        using var plain = new RecipeStore();
        Assert.Equal((1000, 128 * 1024 * 1024), (plain.MaximumRecipes, plain.MaximumLength));
    }

    // ------------------------------------------------------------------ a directory

    [Fact]
    public async Task Everything_is_there_again_after_a_restart()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var bytes = Make.Pattern(200_000);

        using (var store = new RecipeStore(directory.Path))
        {
            await store.DownloadAsync(new Recipe { Specification = "PROD>B>", Attributes = [new RecipeAttribute("Steps", SecsItem.L(SecsItem.U1(1)))], Body = RecipeBody.From(bytes) }, false, token);
            await store.DownloadAsync(Make.Recipe("A", "caf\u00E9"), false, token);
            await store.DownloadAsync(Make.Recipe("", "nameless"), false, token);
            await store.DownloadAsync(new Recipe { Specification = "E", Body = RecipeBody.Empty }, false, token);
            await store.DownloadAsync(Make.Recipe("gone"), false, token);
            await store.RemoveAsync("", RecipeRemoval.Delete, ["gone"], token);
            await store.SelectAsync(
                "",
                [Make.Selection("B", new RecipeParameter("T", SecsItem.U1(5)), new RecipeParameter("U", SecsItem.U1(6))), Make.Selection("A"), Make.Selection("")],
                token);
        }

        var log = new RecordingLogger<RecipeStore>();
        using var again = new RecipeStore(directory.Path, log);

        Assert.Equal(["", "A", "PROD>B>", "E"], await again.ListAsync(token));
        Assert.Equal(["B(T=U1:5;U=U1:6)", "A()", "()"], again.Selected.Select(static one => one.Print()));
        Assert.Empty(log.Entries);

        var found = (await again.FindAsync("B", token))!;
        Assert.Equal("Steps=L1", found.Attributes.Print());
        Assert.False(found.Body.IsText);
        Assert.True(found.Body.Bytes().AsSpan().SequenceEqual(bytes));
        Assert.All(found.Body.Chunks, static chunk => Assert.True(chunk.Length < 85_000));
        Assert.Equal((true, "caf\u00E9"), ((await again.FindAsync("A", token))!.Body.IsText, (await again.FindAsync("A", token))!.Body.GetText()));
        Assert.Equal(0, (await again.FindAsync("E", token))!.Body.Length);

        // The next one does not take the place of one that is there.
        await again.DownloadAsync(Make.Recipe("new"), false, token);
        Assert.Equal(5, (await again.ListAsync(token)).Count);
        Assert.Equal(5, Files(directory).Length);
    }

    [Fact]
    public async Task A_name_from_the_host_is_no_part_of_a_path()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        using var store = new RecipeStore(directory.Path);

        await store.DownloadAsync(Make.Recipe("../../etc/passwd"), false, token);
        await store.DownloadAsync(Make.Recipe("../../etc/passwd", "again"), true, token);

        Assert.All(Assert.Single(Files(directory)), static character => Assert.True(char.IsAsciiDigit(character) || ".recipe".Contains(character, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task A_file_that_is_no_recipe_is_left_alone_and_its_number_is_not_used_again()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();

        using (var store = new RecipeStore(directory.Path))
        {
            await store.DownloadAsync(Make.Recipe("A"), false, token);
            await store.DownloadAsync(Make.Recipe("B"), false, token);
            await store.SelectAsync("", [Make.Selection("B"), Make.Selection("A")], token);
        }

        var spoiled = Path.Combine(directory.Path, Files(directory)[1]);
        var bytes = await File.ReadAllBytesAsync(spoiled, token);
        await File.WriteAllBytesAsync(spoiled, bytes[..^1], token);

        var log = new RecordingLogger<RecipeStore>();
        using var again = new RecipeStore(directory.Path, log);

        Assert.Equal(["A"], await again.ListAsync(token));
        Assert.Equal(["A()"], again.Selected.Select(static one => one.Print()));
        Assert.Contains(log.From(LogLevel.Warning), static line => line.EndsWith("was left alone.", StringComparison.Ordinal));
        Assert.Contains("Recipe B was selected and is not here. It is no longer selected.", log.From(LogLevel.Warning));

        await again.DownloadAsync(Make.Recipe("C"), false, token);
        Assert.Equal(3, Files(directory).Length);
        Assert.Equal(bytes.Length - 1, new FileInfo(spoiled).Length);
    }

    [Fact]
    public async Task What_a_power_cut_leaves_is_no_recipe()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();

        using (var store = new RecipeStore(directory.Path))
        {
            await store.DownloadAsync(Make.Recipe("PROD>A>", "one", new RecipeAttribute("Author", "me")), false, token);
        }

        // A file cut at any length. The mechanism is the one that every durable store here has.
        var whole = await File.ReadAllBytesAsync(Path.Combine(directory.Path, Files(directory)[0]), token);

        for (var length = 0; length < whole.Length; length++)
        {
            var name = (length + 1).ToString("D19", null) + RecipeStore.RecordExtension;
            await File.WriteAllBytesAsync(Path.Combine(directory.Path, name), whole[..length], token);
        }

        // One of another layout, which is what the files of the earlier version are.
        var other = whole.ToArray();
        other[whole.AsSpan().IndexOf("recipe-2"u8)] = (byte)'R';
        await File.WriteAllBytesAsync(Path.Combine(directory.Path, "0000000000000005000" + RecipeStore.RecordExtension), other, token);

        // And one whose name is no number, and one that was being written.
        await File.WriteAllBytesAsync(Path.Combine(directory.Path, "copy" + RecipeStore.RecordExtension), whole, token);
        var half = Path.Combine(directory.Path, "0000000000000009999" + RecipeStore.RecordExtension + ".writing");
        await File.WriteAllBytesAsync(half, whole, token);

        using var again = new RecipeStore(directory.Path);

        Assert.Equal(["PROD>A>"], await again.ListAsync(token));
        Assert.Equal("PROD>A> [Author=me] text 6F6E65", (await again.FindAsync("A", token))!.Print());
        Assert.False(File.Exists(half));
        Assert.Equal(whole.Length + 3, Files(directory).Length);
    }

    [Fact]
    public async Task Of_two_files_with_one_recipe_the_newer_counts()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        using var other = new TemporaryDirectory();

        using (var one = new RecipeStore(directory.Path))
        using (var two = new RecipeStore(other.Path))
        {
            await one.DownloadAsync(Make.Recipe("A", "old"), false, token);
            await two.DownloadAsync(Make.Recipe("X"), false, token);
            await two.DownloadAsync(Make.Recipe("A", "new"), false, token);
        }

        File.Copy(Path.Combine(other.Path, Files(other)[1]), Path.Combine(directory.Path, Files(other)[1]));

        var log = new RecordingLogger<RecipeStore>();
        using var again = new RecipeStore(directory.Path, log);

        Assert.Equal("new", (await again.FindAsync("A", token))!.Body.GetText());
        Assert.Single(Files(directory));
        Assert.StartsWith("Two files are recipe A.", Assert.Single(log.From(LogLevel.Warning)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task What_the_disk_refuses_did_not_happen()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "recipes");
        using var store = new RecipeStore(path);
        await store.DownloadAsync(Make.Recipe("A", "one"), false, token);
        await store.SelectAsync("", [Make.Selection("A")], token);

        // A directory that is not there takes no file, on any platform.
        Directory.Move(path, path + "-away");

        await Assert.ThrowsAnyAsync<IOException>(async () => await store.DownloadAsync(Make.Recipe("B"), false, token));
        await Assert.ThrowsAnyAsync<IOException>(async () => await store.RemoveAsync("", RecipeRemoval.Deselect, ["A"], token));

        Assert.Equal(["A"], await store.ListAsync(token));
        Assert.Equal(["A()"], store.Selected.Select(static one => one.Print()));

        Directory.Move(path + "-away", path);
        Assert.True((await store.DownloadAsync(Make.Recipe("B"), false, token)).Reply.IsSuccessful);
        Assert.Equal(2, Directory.GetFiles(path, "*" + RecipeStore.RecordExtension).Length);
    }

    [Fact]
    public async Task What_was_selected_is_read_as_far_as_it_goes()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();

        using (var store = new RecipeStore(directory.Path))
        {
            await store.DownloadAsync(Make.Recipe("A"), false, token);
            await store.DownloadAsync(Make.Recipe("B"), false, token);
            await store.SelectAsync("", [Make.Selection("A"), Make.Selection("B", new RecipeParameter("T", "a value"))], token);
        }

        var path = Path.Combine(directory.Path, "selected");
        var bytes = await File.ReadAllBytesAsync(path, token);
        await File.WriteAllBytesAsync(path, bytes[..^1], token);

        var log = new RecordingLogger<RecipeStore>();
        using var again = new RecipeStore(directory.Path, log);

        Assert.Equal(["A()"], again.Selected.Select(static one => one.Print()));
        Assert.Contains("What was selected could be read only in part: 1 recipe(s).", log.From(LogLevel.Warning));
    }

    [Fact]
    public async Task A_recipe_the_disk_will_not_let_go_is_still_there()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        using var store = new RecipeStore(directory.Path);
        await store.DownloadAsync(Make.Recipe("A"), false, token);

        using var refusal = Refusal.OfDeleting(Path.Combine(directory.Path, Files(directory)[0]));

        if (!refusal.IsInForce)
        {
            Assert.Skip("This platform deletes the file whatever it is told.");
        }

        Assert.Equal("CannotPerform: 32770 Recipe A could not be deleted from the disk.", (await store.RemoveAsync("", RecipeRemoval.Delete, ["A"], token)).ToString());
        Assert.Equal(["A"], await store.ListAsync(token));
    }

    [Fact]
    public async Task Null_arguments_throw()
    {
        var token = TestContext.Current.CancellationToken;
        using var store = new RecipeStore();

        await Assert.ThrowsAsync<ArgumentNullException>("recipe", async () => await store.DownloadAsync(null!, true, token));
        await Assert.ThrowsAsync<ArgumentNullException>("recipe", async () => await store.FindAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>("request", async () => await store.VerifyAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>("executor", async () => await store.SelectAsync(null!, [], token));
        await Assert.ThrowsAsync<ArgumentNullException>("selections", async () => await store.SelectAsync("", null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>("recipeIds", async () => await store.RemoveAsync("", RecipeRemoval.Delete, null!, token));
    }

    private static string[] Files(TemporaryDirectory directory)
        => [.. Directory.GetFiles(directory.Path, "*" + RecipeStore.RecordExtension).Select(static path => Path.GetFileName(path)).Order(StringComparer.Ordinal)];
}
