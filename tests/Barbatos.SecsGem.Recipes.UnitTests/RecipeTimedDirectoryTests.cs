// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text;
using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Barbatos.SecsGem.Recipes.UnitTests;

/// <summary>
/// S19F3/F4 - the one row of stream 19 this package answers: a recipe directory with a time per
/// recipe.
/// </summary>
/// <remarks>
/// <para>
/// It was refused as a duplicate of S15F3 until its body was diffed against S15F4: <c>RCPNS</c>
/// stands in <c>RCPSPEC</c>'s slot and <c>RCPREV</c> in <c>RCPVER</c>'s, and what is left is
/// <c>TIME</c>, a defined <c>A[16]</c> - the same item GEM's clock row carries - which no served
/// row reports for a recipe. An addition a host can read means the cited row does less, so the
/// citation fell.
/// </para>
/// <para>
/// The time is when the body the version describes was stored: set by every send and by the
/// in-memory store's <c>Add</c>, carried by a rename, a move and a copy as the version is, left
/// alone by everything that is not a body, and gone with the recipe.
/// </para>
/// </remarks>
public class RecipeTimedDirectoryTests
{
    private static readonly byte[] Body = Encoding.ASCII.GetBytes("STEP 1: ETCH 40s");

    // On a hundredth of a second, because that is as fine as TIME's sixteen characters go: a
    // moment between two of them would come back rounded and the comparison would be about that.
    private static readonly DateTimeOffset Morning = new(2026, 12, 16, 9, 30, 15, 250, TimeSpan.Zero);

    private static CancellationToken Token => RecipePair.Token;

    // ------------------------------------------------------------------------------- the row

    [Fact(Timeout = 15_000)]
    public async Task S19F3_lists_each_recipe_with_its_version_and_when_it_was_stored()
    {
        var clock = new FakeTimeProvider(Morning);
        var store = new RecipeInMemoryStore(clock);

        store.Add("DEV", "ETCH-7", Body);
        clock.Advance(TimeSpan.FromMinutes(5));
        store.Add("DEV", "ETCH-8", Body);
        Assert.True(store.SetVersion("DEV", "ETCH-8", RecipeVersion.FromText("2.0.1")));

        await using var pair = RecipePair.Start(store: store);
        await pair.OpenAsync();

        var entries = await pair.Host.RequestDirectoryWithTimesAsync("DEV", Token);

        Assert.Equal(["ETCH-7", "ETCH-8"], entries.Select(entry => entry.Id).Order(StringComparer.Ordinal));

        var first = entries.Single(entry => entry.Id == "ETCH-7");
        var second = entries.Single(entry => entry.Id == "ETCH-8");

        Assert.Null(first.Version);
        Assert.Equal(Morning, first.StoredAt);
        Assert.Equal("2.0.1", second.Version!.Decode()!.GetString());
        Assert.Equal(Morning.AddMinutes(5), second.StoredAt);
        Assert.Equal<(byte, byte)[]>([(19, 3)], [.. pair.Asked]);

        // What a log line says, which the package README quotes.
        Assert.Equal("ETCH-8 (2.0.1, 2026-12-16 09:35:15 UTC)", second.ToString());
        Assert.Equal("ETCH-7 (no version, 2026-12-16 09:30:15 UTC)", first.ToString());
        Assert.Equal(
            "ETCH-9 (no version, stored at an unknown time)",
            new RecipeTimedDirectoryEntry { Id = "ETCH-9" }.ToString());
    }

    [Fact(Timeout = 15_000)]
    public async Task S15F3_still_says_nothing_about_when()
    {
        var store = new RecipeInMemoryStore(new FakeTimeProvider(Morning));

        store.Add("DEV", "ETCH-7", Body);

        await using var pair = RecipePair.Start(store: store);
        await pair.OpenAsync();

        // The store fills the time in for both rows; only S19F4 has a column to put it in.
        Assert.Equal(Morning, Assert.Single((await store.ListRecipesAsync("DEV", Token))!).StoredAt);
        Assert.Null(Assert.Single(await pair.Host.RequestDirectoryAsync("DEV", Token)).StoredAt);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_time_travels_with_a_rename_a_move_and_a_copy()
    {
        var clock = new FakeTimeProvider(Morning);
        var store = new RecipeInMemoryStore(clock);

        store.Add("PROD", "ETCH-7", Body);
        store.AddNamespace("DEV");

        await using var pair = RecipePair.Start(store: store);
        await pair.OpenAsync();

        // An hour between each, so a store that stamped the destination now would be an hour out
        // at the first step and further out at every one after.
        clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.RenameAsync("PROD", "ETCH-7", "ETCH-8", Token));
        clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.CopyAsync("PROD", "ETCH-8", "PROD", "ETCH-9", Token));
        clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.MoveAsync("PROD", "ETCH-9", "DEV", "ETCH-10", Token));

        var production = await pair.Host.RequestDirectoryWithTimesAsync("PROD", Token);
        var development = await pair.Host.RequestDirectoryWithTimesAsync("DEV", Token);

        Assert.Equal(Morning, Assert.Single(production).StoredAt);
        Assert.Equal("ETCH-8", Assert.Single(production).Id);
        Assert.Equal(Morning, Assert.Single(development).StoredAt);
        Assert.Equal("ETCH-10", Assert.Single(development).Id);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_send_stores_a_new_time_and_an_attribute_does_not()
    {
        var clock = new FakeTimeProvider(Morning);
        var store = new RecipeInMemoryStore(clock);

        store.Add("DEV", "ETCH-7", Body);

        await using var pair = RecipePair.Start(store: store);
        await pair.OpenAsync();

        clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            await pair.Host.SetAttributeAsync("DEV", "ETCH-7", "CHAMBER", SecsItem.A("CH-A"), Token));
        Assert.True(store.SetVersion("DEV", "ETCH-7", RecipeVersion.FromText("2.0.1")));

        // Neither is a body, so neither moves the time.
        Assert.Equal(Morning, Assert.Single(await pair.Host.RequestDirectoryWithTimesAsync("DEV", Token)).StoredAt);

        clock.Advance(TimeSpan.FromHours(1));

        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            await pair.Host.RequestDownloadAsync(
                new RecipeDownloadRequest { Namespace = "DEV", Id = "ETCH-7", Length = (uint)Body.Length },
                Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.SendAsync("DEV", "ETCH-7", Body, Token));

        Assert.Equal(
            Morning.AddHours(2),
            Assert.Single(await pair.Host.RequestDirectoryWithTimesAsync("DEV", Token)).StoredAt);
    }

    // -------------------------------------------------------------------------- the wire

    [Fact(Timeout = 15_000)]
    public async Task The_reply_is_S15F4s_nesting_with_stream_19s_three_columns()
    {
        var store = new RecipeInMemoryStore(new FakeTimeProvider(Morning));

        store.Add("DEV", "ETCH-7", Body);
        store.Add("DEV", "ETCH-8", Body);
        Assert.True(store.SetVersion("DEV", "ETCH-8", RecipeVersion.FromText("2.0.1")));

        await using var pair = RecipePair.Start(store: store);
        await pair.OpenAsync();

        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(19, 3, replyExpected: true) { Item = SecsItem.A("DEV") },
            Token);

        Assert.Equal(19, reply.S);
        Assert.Equal(4, reply.F);
        Assert.True(reply.Item!.IsList);
        Assert.Equal(2, reply.Item.Count);

        var rows = reply.Item.Items.ToArray().OrderBy(row => row.Items[0].GetString(), StringComparer.Ordinal).ToArray();

        foreach (var row in rows)
        {
            Assert.True(row.IsList);
            Assert.Equal(3, row.Count);
            Assert.Equal(SecsFormat.ASCII, row.Items[0].Format);

            // UTC, in the sixteen characters GEM's clock row writes.
            Assert.Equal(SecsFormat.ASCII, row.Items[2].Format);
            Assert.Equal("2026121609301525", row.Items[2].GetString());
        }

        // No version is the zero-length item S15F4 writes in that column; a version is the item
        // it was set as.
        Assert.Equal("ETCH-7", rows[0].Items[0].GetString());
        Assert.True(rows[0].Items[1].IsList);
        Assert.Equal(0, rows[0].Items[1].Count);
        Assert.Equal("ETCH-8", rows[1].Items[0].GetString());
        Assert.Equal(SecsFormat.ASCII, rows[1].Items[1].Format);
        Assert.Equal("2.0.1", rows[1].Items[1].GetString());
    }

    [Fact(Timeout = 15_000)]
    public async Task The_request_is_the_namespace_as_text_under_stream_19s_number()
    {
        var seen = new System.Collections.Concurrent.ConcurrentQueue<string>();

        await using var pair = RecipePair.Start(answerEquipment: transaction =>
        {
            seen.Enqueue($"{transaction.Message.Item!.Format}:{transaction.Message.Item.GetString()}");

            return new SecsMessage(19, 4, replyExpected: false) { Item = SecsItem.L() };
        });

        await pair.OpenAsync();

        Assert.Empty(await pair.Host.RequestDirectoryWithTimesAsync("DEV", Token));
        Assert.Equal("ASCII:DEV", Assert.Single(seen));
        Assert.Equal<(byte, byte)[]>([(19, 3)], [.. pair.Asked]);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_time_in_another_stores_offset_goes_out_as_UTC()
    {
        // Seven hours east of Greenwich and the same instant as the morning above.
        await using var pair = RecipePair.Start(store: new ListingStore(
            new RecipeDirectoryEntry { Id = "ETCH-7", StoredAt = new DateTimeOffset(2026, 12, 16, 16, 30, 15, 250, TimeSpan.FromHours(7)) }));

        await pair.OpenAsync();

        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(19, 3, replyExpected: true) { Item = SecsItem.A("DEV") },
            Token);

        Assert.Equal("2026121609301525", Assert.Single(reply.Item!.Items.ToArray()).Items[2].GetString());
    }

    // --------------------------------------------------------------- what this end cannot say

    [Fact(Timeout = 15_000)]
    public async Task A_store_that_does_not_say_when_sends_a_zero_length_time_and_says_so()
    {
        await using var pair = RecipePair.Start(store: new ListingStore(
            new RecipeDirectoryEntry { Id = "ETCH-7" },
            new RecipeDirectoryEntry { Id = "ETCH-8", StoredAt = Morning }));

        await pair.OpenAsync();

        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(19, 3, replyExpected: true) { Item = SecsItem.A("DEV") },
            Token);

        var rows = reply.Item!.Items;

        // An A because TIME is defined as one, where an undefined column goes out as an empty list.
        Assert.Equal(SecsFormat.ASCII, rows[0].Items[2].Format);
        Assert.Equal(0, rows[0].Items[2].Count);
        Assert.Equal("2026121609301525", rows[1].Items[2].GetString());

        await RecipePair.WaitUntilAsync(
            () => pair.EquipmentLog.From(LogLevel.Warning).Count >= 1,
            "the silence to be logged");

        Assert.Contains(
            pair.EquipmentLog.From(LogLevel.Warning),
            line => line.Contains("said nothing about when 1 recipe(s) were stored", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_namespace_the_store_does_not_have_is_an_empty_body_and_a_warning()
    {
        await using var pair = RecipePair.Start();

        await pair.OpenAsync();

        Assert.Empty(await pair.Host.RequestDirectoryWithTimesAsync("NOWHERE", Token));

        await RecipePair.WaitUntilAsync(
            () => pair.EquipmentLog.From(LogLevel.Warning).Count >= 1,
            "the missing namespace to be logged");

        Assert.Contains(
            pair.EquipmentLog.From(LogLevel.Warning),
            line => line.Contains("S19F3 asked for namespace NOWHERE, which this store does not have", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_request_that_is_not_a_namespace_is_an_empty_body_and_a_warning()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("DEV", "ETCH-7", Body);
        await pair.OpenAsync();

        // A recipe's body rather than a namespace's. A list of ONE would be read, as at S15F3,
        // because that is what S15F15 and S15F17 carry.
        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(19, 3, replyExpected: true) { Item = SecsItem.L(SecsItem.A("DEV"), SecsItem.A("ETCH-7")) },
            Token);

        Assert.Equal(19, reply.S);
        Assert.Equal(4, reply.F);
        Assert.True(reply.Item!.IsList);
        Assert.Equal(0, reply.Item.Count);

        await RecipePair.WaitUntilAsync(
            () => pair.EquipmentLog.From(LogLevel.Warning).Count >= 1,
            "the refusal to be logged");

        Assert.Contains(
            pair.EquipmentLog.From(LogLevel.Warning),
            line => line.Contains("S19F3 arrived with a body this end could not read", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task The_host_reads_GEMs_three_lengths_and_nothing_else()
    {
        await using var pair = RecipePair.Start(answerEquipment: _ => new SecsMessage(19, 4, replyExpected: false)
        {
            Item = SecsItem.L(
                SecsItem.L(SecsItem.A("SIXTEEN"), SecsItem.L(), SecsItem.A("2026121609301525")),
                SecsItem.L(SecsItem.A("FOURTEEN"), SecsItem.L(), SecsItem.A("20261216093015")),
                SecsItem.L(SecsItem.A("TWELVE"), SecsItem.L(), SecsItem.A("261216093015")),
                SecsItem.L(SecsItem.A("SAID-NOTHING"), SecsItem.L(), SecsItem.A(string.Empty)),
                SecsItem.L(SecsItem.A("PROSE"), SecsItem.L(), SecsItem.A("this morning")),
                SecsItem.L(SecsItem.A("NUMBER"), SecsItem.L(), SecsItem.U4(20261216u)),
                SecsItem.L(SecsItem.A("SHORT"), SecsItem.U4(7u))),
        });

        await pair.OpenAsync();

        var entries = (await pair.Host.RequestDirectoryWithTimesAsync("DEV", Token)).ToDictionary(entry => entry.Id);

        var minute = new DateTimeOffset(2026, 12, 16, 9, 30, 15, TimeSpan.Zero);

        Assert.Equal(Morning, entries["SIXTEEN"].StoredAt);
        Assert.Equal(minute, entries["FOURTEEN"].StoredAt);
        Assert.Equal(minute, entries["TWELVE"].StoredAt);

        // Silence is not an error; prose and a number in a text column are, and neither is guessed at.
        Assert.Null(entries["SAID-NOTHING"].StoredAt);
        Assert.Null(entries["PROSE"].StoredAt);
        Assert.Null(entries["NUMBER"].StoredAt);

        // An entry with fewer columns is read for what it has, as at S15F4.
        Assert.Null(entries["SHORT"].StoredAt);
        Assert.Equal(7u, entries["SHORT"].Version!.Decode()!.FirstValueOrDefault<uint>());

        await RecipePair.WaitUntilAsync(
            () => pair.HostLog.From(LogLevel.Warning).Count >= 1,
            "the unreadable times to be logged");

        Assert.Contains(
            pair.HostLog.From(LogLevel.Warning),
            line => line.Contains("S19F4 carried 2 TIME value(s) in no form this end reads", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_entry_with_no_name_is_dropped_and_counted()
    {
        await using var pair = RecipePair.Start(answerEquipment: _ => new SecsMessage(19, 4, replyExpected: false)
        {
            Item = SecsItem.L(
                SecsItem.L(SecsItem.A(string.Empty), SecsItem.L(), SecsItem.A("2026121609301525")),
                SecsItem.L(SecsItem.A("ETCH-7"), SecsItem.L(), SecsItem.A("2026121609301525"))),
        });

        await pair.OpenAsync();

        Assert.Equal("ETCH-7", Assert.Single(await pair.Host.RequestDirectoryWithTimesAsync("DEV", Token)).Id);

        await RecipePair.WaitUntilAsync(
            () => pair.HostLog.From(LogLevel.Warning).Count >= 1,
            "the nameless entry to be logged");

        Assert.Contains(
            pair.HostLog.From(LogLevel.Warning),
            line => line.Contains("S19F4 carried 2 entries and 1 of them named a recipe", StringComparison.Ordinal));
    }

    // ---------------------------------------------------------------------- the file store

    [Fact(Timeout = 15_000)]
    public async Task A_file_store_remembers_when_across_a_restart()
    {
        using var temporary = new TempDirectory();

        var clock = new FakeTimeProvider(Morning);

        await SeedAsync(new RecipeFileStore(temporary.Path, clock), "DEV", "ETCH-7");

        // A restart an hour later reports the send, not the restart.
        clock.Advance(TimeSpan.FromHours(1));

        var reopened = new RecipeFileStore(temporary.Path, clock);

        Assert.Equal(Morning, Assert.Single((await reopened.ListRecipesAsync("DEV", Token))!).StoredAt);
        Assert.True(File.Exists(Path.Combine(temporary.Path, RecipeFileStore.TimesFile)));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_file_store_sets_the_time_on_every_send_and_carries_it_on_a_rename()
    {
        using var temporary = new TempDirectory();

        var clock = new FakeTimeProvider(Morning);
        var store = new RecipeFileStore(temporary.Path, clock);

        await SeedAsync(store, "DEV", "ETCH-7");
        clock.Advance(TimeSpan.FromHours(1));
        await SeedAsync(store, "DEV", "ETCH-7");
        clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.RenameAsync("DEV", "ETCH-7", "ETCH-8", Token));
        clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.CopyAsync("DEV", "ETCH-8", "DEV", "ETCH-9", Token));

        var reopened = new RecipeFileStore(temporary.Path, clock);

        Assert.All((await reopened.ListRecipesAsync("DEV", Token))!, entry => Assert.Equal(Morning.AddHours(1), entry.StoredAt));
        Assert.Equal(2, (await reopened.ListRecipesAsync("DEV", Token))!.Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_directory_written_before_times_were_kept_reports_none_rather_than_the_restart()
    {
        using var temporary = new TempDirectory();

        await SeedAsync(new RecipeFileStore(temporary.Path, new FakeTimeProvider(Morning)), "DEV", "ETCH-7");

        // What an earlier version of this library left: the recipe and no times file.
        File.Delete(Path.Combine(temporary.Path, RecipeFileStore.TimesFile));

        var reopened = new RecipeFileStore(temporary.Path, new FakeTimeProvider(Morning.AddDays(1)));

        Assert.Null(Assert.Single((await reopened.ListRecipesAsync("DEV", Token))!).StoredAt);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_time_naming_a_recipe_that_is_gone_is_not_inherited_by_the_next_to_take_the_name()
    {
        using var temporary = new TempDirectory();

        var times = Path.Combine(temporary.Path, RecipeFileStore.TimesFile);
        var clock = new FakeTimeProvider(Morning);
        var store = new RecipeFileStore(temporary.Path, clock);

        // A times file naming ETCH-8 and nothing else, kept aside.
        await SeedAsync(store, "DEV", "ETCH-8");
        var stale = File.ReadAllBytes(times);

        clock.Advance(TimeSpan.FromHours(1));
        await SeedAsync(store, "DEV", "ETCH-7");
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.DeleteAsync("DEV", "ETCH-8", Token));

        // Put back: the disk now holds ETCH-7 with no time and a time for an ETCH-8 that is gone.
        File.WriteAllBytes(times, stale);

        var reopened = new RecipeFileStore(temporary.Path, clock);

        Assert.Equal(RecipeAcknowledgement.Accepted, await reopened.RenameAsync("DEV", "ETCH-7", "ETCH-8", Token));

        // A store that adopted the stale entry would now report ETCH-7's rename as stored the
        // morning ETCH-8 was - a moment that belongs to a different body.
        Assert.Null(Assert.Single((await reopened.ListRecipesAsync("DEV", Token))!).StoredAt);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_refused_times_write_puts_the_old_time_back()
    {
        using var temporary = new TempDirectory();

        var clock = new FakeTimeProvider(Morning);
        var store = new RecipeFileStore(temporary.Path, clock);

        await SeedAsync(store, "DEV", "ETCH-7");
        clock.Advance(TimeSpan.FromHours(1));

        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            await store.RequestDownloadAsync(
                new RecipeDownloadRequest { Namespace = "DEV", Id = "ETCH-7", Length = (uint)Body.Length },
                Token));

        // The disk refuses the times file in its own terms: a directory where its temporary goes.
        var blocker = Directory.CreateDirectory(
            Path.Combine(temporary.Path, RecipeFileStore.TimesFile + RecipeFileStore.PartialExtension));

        var thrown = await Record.ExceptionAsync(() => store.SaveAsync("DEV", "ETCH-7", Body, Token).AsTask());

        Assert.True(thrown is IOException or UnauthorizedAccessException, $"expected the disk's refusal, got {thrown}");

        // The running store and a restart agree, and both say what the file says.
        Assert.Equal(Morning, Assert.Single((await store.ListRecipesAsync("DEV", Token))!).StoredAt);

        blocker.Delete();

        Assert.Equal(
            Morning,
            Assert.Single((await new RecipeFileStore(temporary.Path, clock).ListRecipesAsync("DEV", Token))!).StoredAt);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_file_store_serves_the_row_end_to_end()
    {
        using var temporary = new TempDirectory();

        var store = new RecipeFileStore(temporary.Path, new FakeTimeProvider(Morning));

        await SeedAsync(store, "DEV", "ETCH-7");

        await using var pair = RecipePair.Start(store: store);
        await pair.OpenAsync();

        var entry = Assert.Single(await pair.Host.RequestDirectoryWithTimesAsync("DEV", Token));

        Assert.Equal("ETCH-7", entry.Id);
        Assert.Equal(Morning, entry.StoredAt);
    }

    // ---------------------------------------------------------------------------- hosting

    [Fact(Timeout = 15_000)]
    public async Task Both_stores_take_the_containers_clock()
    {
        using var temporary = new TempDirectory();

        var clock = new FakeTimeProvider(Morning);

        await using (var memory = BuildEquipment(clock, builder => builder.AddRecipeEquipment()))
        {
            var store = Assert.IsType<RecipeInMemoryStore>(memory.GetRequiredService<IRecipeStore>());

            store.Add("DEV", "ETCH-7", Body);

            Assert.Equal(Morning, Assert.Single((await store.ListRecipesAsync("DEV", Token))!).StoredAt);
        }

        await using (var file = BuildEquipment(clock, builder => builder.AddRecipeFileEquipment(temporary.Path)))
        {
            var store = Assert.IsType<RecipeFileStore>(file.GetRequiredService<IRecipeStore>());

            await SeedAsync(store, "DEV", "ETCH-7");

            Assert.Equal(Morning, Assert.Single((await store.ListRecipesAsync("DEV", Token))!).StoredAt);
        }
    }

    // ---------------------------------------------------------------------------- helpers

    private static ServiceProvider BuildEquipment(TimeProvider clock, Action<ISecsGemBuilder> recipes)
    {
        var services = new ServiceCollection();

        services.AddSingleton(clock);

        var builder = services
            .AddSecsGem(configure: link =>
            {
                link.DeviceId = 7;
                link.Mode = HsmsConnectionMode.Passive;
            })
            .UseInMemoryTransport(isActive: false);

        recipes(builder);

        return services.BuildServiceProvider();
    }

    /// <summary>Puts a recipe in the way a host would, because the file store has no back door.</summary>
    private static async Task SeedAsync(RecipeFileStore store, string space, string id)
    {
        if (!store.HasNamespace(space))
        {
            Assert.Equal(RecipeAcknowledgement.Accepted, await store.CreateNamespaceAsync(space, Token));
        }

        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            await store.RequestDownloadAsync(
                new RecipeDownloadRequest { Namespace = space, Id = id, Length = (uint)Body.Length },
                Token));

        Assert.Equal(RecipeAcknowledgement.Accepted, await store.SaveAsync(space, id, Body, Token));
    }

    // ------------------------------------------------------------ the length that is reported

    [Theory(Timeout = 15_000)]
    [InlineData("one past the largest", null)]
    [InlineData("a word", null)]
    [InlineData("nothing in it", null)]
    [InlineData("the largest", uint.MaxValue)]
    [InlineData("nought", 0u)]
    public async Task A_listed_length_is_itself_or_not_given_in_either_directory(string shape, uint? expected)
    {
        SecsItem Number() => shape switch
        {
            "one past the largest" => SecsItem.U8((ulong)uint.MaxValue + 1),
            "a word" => SecsItem.A("four"),
            "nothing in it" => SecsItem.U4(),
            "the largest" => SecsItem.U8(uint.MaxValue),
            _ => SecsItem.U1(0),
        };

        await using var pair = RecipePair.Start(answerEquipment: transaction => new SecsMessage(transaction.S, 4, replyExpected: false)
        {
            Item = SecsItem.L(transaction.S == 15
                ? SecsItem.L(SecsItem.A("ETCH-7"), SecsItem.A("rev-3"), Number(), SecsItem.L())
                : SecsItem.L(SecsItem.A("ETCH-7"), SecsItem.A("rev-3"), Number(), SecsItem.Boolean(true), SecsItem.L())),
        });

        await pair.OpenAsync();
        var token = TestContext.Current.CancellationToken;

        // The recipe is listed either way: which one it is does not depend on how long it is.
        var plain = Assert.Single(await pair.Host.RequestDirectoryAsync("DEV", token));
        var locks = Assert.Single(await pair.Host.RequestDirectoryWithLocksAsync("DEV", token));

        Assert.Equal(("ETCH-7", expected), (plain.Id, plain.Length));
        Assert.Equal(("ETCH-7", expected), (locks.Id, locks.Length));
        Assert.Contains(expected is { } length ? $"({length} bytes," : "(no length given,", plain.ToString(), StringComparison.Ordinal);
        Assert.Contains(expected is { } same ? $"({same} bytes," : "(no length given,", locks.ToString(), StringComparison.Ordinal);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(null)]
    [InlineData(0u)]
    public async Task A_store_that_keeps_no_lengths_sends_none_in_either_directory(uint? length)
    {
        await using var pair = RecipePair.Start(store: new ListingStore(new RecipeDirectoryEntry { Id = "ETCH-7", Length = length }));
        await pair.OpenAsync();
        var token = TestContext.Current.CancellationToken;

        foreach (var stream in (byte[])[15, 20])
        {
            using var primary = new SecsMessage(stream, 3, replyExpected: true) { Item = SecsItem.A("DEV") };
            using var reply = await pair.HostLink.SendAsync(primary, token);

            Assert.Equal(length is { } known ? SecsItem.U4(known) : SecsItem.U4(), reply.Item![0][2]);
        }
    }

    /// <summary>A store whose only answer is a fixed listing, for what the shipped two never say.</summary>
    private sealed class ListingStore(params RecipeDirectoryEntry[] entries) : IRecipeStore
    {
        public ValueTask<IReadOnlyList<RecipeDirectoryEntry>?> ListRecipesAsync(string recipeNamespace, CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<RecipeDirectoryEntry>?>(entries);

        public ValueTask<IReadOnlyList<string>> ListNamespacesAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<string>>(["DEV"]);

        public ValueTask<RecipeAcknowledgement> CreateNamespaceAsync(string recipeNamespace, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

        public ValueTask<RecipeAcknowledgement> DeleteNamespaceAsync(string recipeNamespace, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

        public ValueTask<RecipeAcknowledgement> RequestDownloadAsync(RecipeDownloadRequest request, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

        public ValueTask<RecipeAcknowledgement> SaveAsync(string recipeNamespace, string recipeId, ReadOnlyMemory<byte> body, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

        public ValueTask<(RecipeAcknowledgement Acknowledgement, ReadOnlyMemory<byte> Body)> LoadAsync(string recipeNamespace, string recipeId, CancellationToken cancellationToken)
            => ValueTask.FromResult((RecipeAcknowledgement.Rejected, default(ReadOnlyMemory<byte>)));

        public ValueTask<RecipeAcknowledgement> DeleteAsync(string recipeNamespace, string recipeId, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

        public ValueTask<RecipeAcknowledgement> SelectAsync(string recipeNamespace, string recipeId, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Rejected);

        public ValueTask<RecipeAcknowledgement> AbortAsync(string recipeNamespace, string recipeId, CancellationToken cancellationToken)
            => ValueTask.FromResult(RecipeAcknowledgement.Rejected);
    }

    private sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
            => Path = Directory.CreateDirectory(System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "barbatos-recipes-" + Guid.NewGuid().ToString("N"))).FullName;

        public string Path { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A temporary directory is not worth failing a test over.
            }
        }
    }
}
