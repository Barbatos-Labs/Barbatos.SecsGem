// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Recipes.UnitTests;

/// <summary>
/// S15F39/F40 - how much recipe a namespace can still take, and how much it can hold.
/// </summary>
/// <remarks>
/// <para>
/// Refused for a chapter's worth of re-reads because <c>SPACEAVAIL</c> and <c>SPACETOTAL</c> have
/// a format - the RM family's unused <c>RMSPACE</c>, a <c>U4</c> - and no unit, and a host does
/// arithmetic with them. The arithmetic is the answer: a host compares the space left with the
/// <c>LENGTH</c> it is about to declare at S15F5, and this package has read that one as a byte
/// count of <c>PPBODY</c> since S15F5 was served. So both figures count bytes of recipe body, and
/// the reference draws the same line in the same family - its unused <c>RMGRNT</c> refuses a
/// download with "insufficient space".
/// </para>
/// <para>
/// What makes the unit more than a remark is that it can be tested on the wire: a download that
/// declares no more than the space reported is granted, because a grant reserves its length against
/// the namespace until the recipe arrives, and every row that adds bytes to a namespace - the
/// grant, the copy, a move into it - is checked against the same figure.
/// </para>
/// </remarks>
public class RecipeNamespaceSpaceTests
{
    private static readonly byte[] Body = Encoding.ASCII.GetBytes("STEP 1: ETCH 40s");

    private static CancellationToken Token => RecipePair.Token;

    // ------------------------------------------------------------------------------- the row

    [Fact(Timeout = 15_000)]
    public async Task S15F39_reports_the_capacity_less_what_is_held_and_what_is_granted()
    {
        var store = new RecipeInMemoryStore { NamespaceCapacity = 100 };

        store.Add("DEV", "ETCH-7", Body);

        await using var pair = RecipePair.Start(store: store);
        await pair.OpenAsync();

        var space = await pair.Host.RequestSpaceAsync("DEV", Token);

        Assert.Equal(100u - (uint)Body.Length, space!.Available);
        Assert.Equal(100u, space.Total);

        // A grant is a promise of space, so it comes off before the recipe arrives.
        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            await store.RequestDownloadAsync(new RecipeDownloadRequest { Namespace = "DEV", Id = "ETCH-8", Length = 30 }, Token));

        space = await pair.Host.RequestSpaceAsync("DEV", Token);

        Assert.Equal(100u - (uint)Body.Length - 30u, space!.Available);
        Assert.Equal(100u, space.Total);
        Assert.Equal<(byte, byte)[]>([(15, 39), (15, 39)], [.. pair.Asked]);

        // What a log line says, which the package README quotes.
        Assert.Equal("54 of 100 bytes free", space.ToString());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_download_no_larger_than_the_space_reported_is_granted_and_one_byte_more_is_not()
    {
        foreach (var (extra, expected) in new[] { (0, RecipeAcknowledgement.Accepted), (1, RecipeAcknowledgement.Rejected) })
        {
            var store = new RecipeInMemoryStore { NamespaceCapacity = 100 };

            store.Add("DEV", "ETCH-7", Body);
            store.Add("PROD", "ETCH-1", new byte[90]);

            await using var pair = RecipePair.Start(store: store);
            await pair.OpenAsync();

            var space = await pair.Host.RequestSpaceAsync("DEV", Token);
            var recipe = new byte[space!.Available + extra];

            var (grant, acknowledgement) = await pair.Host.DownloadAsync("DEV", "ETCH-8", recipe, Token);

            Assert.Equal(expected, grant);

            if (expected == RecipeAcknowledgement.Accepted)
            {
                // The whole namespace taken, by the figure the host was given and no other.
                Assert.Equal(RecipeAcknowledgement.Accepted, acknowledgement);
                Assert.Equal(0u, (await pair.Host.RequestSpaceAsync("DEV", Token))!.Available);
            }
            else
            {
                Assert.Null(acknowledgement);
                Assert.Null(store.Find("DEV", "ETCH-8"));
            }

            // Counted per namespace: PROD's ninety bytes are no part of DEV's budget.
            Assert.Equal(10u, (await pair.Host.RequestSpaceAsync("PROD", Token))!.Available);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_second_grant_for_one_recipe_replaces_its_own_reservation_and_nobody_elses()
    {
        var store = new RecipeInMemoryStore { NamespaceCapacity = 100 };

        store.AddNamespace("DEV");

        Assert.Equal(RecipeAcknowledgement.Accepted, await Grant(store, "ETCH-7", 60));

        // Ninety would not fit beside the sixty - but the sixty is this grant's own, and goes.
        Assert.Equal(RecipeAcknowledgement.Accepted, await Grant(store, "ETCH-7", 90));
        Assert.Equal(10u, (await store.GetSpaceAsync("DEV", Token))!.Available);
        Assert.Equal(RecipeAcknowledgement.Rejected, await Grant(store, "ETCH-8", 20));
        Assert.Equal(RecipeAcknowledgement.Accepted, await Grant(store, "ETCH-8", 10));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_copy_or_a_move_that_would_not_fit_is_refused_and_a_rename_is_not()
    {
        var store = new RecipeInMemoryStore { NamespaceCapacity = (uint)Body.Length + 4 };

        store.Add("DEV", "ETCH-7", Body);
        store.Add("PROD", "ETCH-1", Body);

        await using var pair = RecipePair.Start(store: store);
        await pair.OpenAsync();

        Assert.Equal(RecipeAcknowledgement.Rejected, await pair.Host.CopyAsync("DEV", "ETCH-7", "PROD", "ETCH-7", Token));
        Assert.Equal(RecipeAcknowledgement.Rejected, await pair.Host.CopyAsync("DEV", "ETCH-7", "DEV", "ETCH-9", Token));
        Assert.Equal(RecipeAcknowledgement.Rejected, await pair.Host.MoveAsync("DEV", "ETCH-7", "PROD", "ETCH-7", Token));

        // Refused means nothing changed, RMACK having one refusal code.
        Assert.NotNull(store.Find("DEV", "ETCH-7"));
        Assert.Null(store.Find("PROD", "ETCH-7"));
        Assert.Null(store.Find("DEV", "ETCH-9"));

        // A rename leaves the namespace holding what it held, and a move into room is a move.
        Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.RenameAsync("DEV", "ETCH-7", "ETCH-8", Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.DeleteAsync("PROD", "ETCH-1", Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.MoveAsync("DEV", "ETCH-8", "PROD", "ETCH-8", Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task The_reply_is_two_U4s_in_SPACEAVAIL_then_SPACETOTAL_order()
    {
        var store = new RecipeInMemoryStore { NamespaceCapacity = 4096 };

        store.Add("DEV", "ETCH-7", Body);

        await using var pair = RecipePair.Start(store: store);
        await pair.OpenAsync();

        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(15, 39, replyExpected: true) { Item = SecsItem.A("DEV") },
            Token);

        Assert.Equal(15, reply.S);
        Assert.Equal(40, reply.F);

        var items = reply.Item!.Items.ToArray();

        Assert.Equal(2, items.Length);
        Assert.All(items, item => Assert.Equal(SecsFormat.U4, item.Format));
        Assert.Equal(4096u - (uint)Body.Length, items[0].FirstValueOrDefault<uint>());
        Assert.Equal(4096u, items[1].FirstValueOrDefault<uint>());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_namespace_filled_past_its_capacity_by_the_application_has_none_left_rather_than_less()
    {
        var store = new RecipeInMemoryStore { NamespaceCapacity = 10 };

        // Add is the application's door and is not checked, so this is the one way to overfill.
        store.Add("DEV", "ETCH-7", Body);

        var space = await store.GetSpaceAsync("DEV", Token);

        Assert.Equal(0u, space!.Available);
        Assert.Equal(10u, space.Total);
    }

    // --------------------------------------------------------------- what this end cannot say

    [Fact(Timeout = 15_000)]
    public async Task No_capacity_means_no_limit_and_an_empty_reply_that_says_so()
    {
        await using var pair = RecipePair.Start();

        pair.Store.AddNamespace("DEV");
        await pair.OpenAsync();

        Assert.Null(pair.Store.NamespaceCapacity);
        Assert.Null(await pair.Host.RequestSpaceAsync("DEV", Token));

        // And nothing is refused for space: a recipe the size of MaximumLength still goes in.
        var (grant, acknowledgement) = await pair.Host.DownloadAsync(
            "DEV",
            "ETCH-7",
            new byte[pair.Store.MaximumLength],
            Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, grant);
        Assert.Equal(RecipeAcknowledgement.Accepted, acknowledgement);

        await RecipePair.WaitUntilAsync(
            () => pair.EquipmentLog.From(LogLevel.Warning).Count >= 1,
            "the silence to be logged");

        Assert.Contains(
            pair.EquipmentLog.From(LogLevel.Warning),
            line => line.Contains("S15F39 asked for the space of namespace DEV and the store reported none", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_namespace_the_store_does_not_have_is_an_empty_body()
    {
        var store = new RecipeInMemoryStore { NamespaceCapacity = 100 };

        await using var pair = RecipePair.Start(store: store);
        await pair.OpenAsync();

        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(15, 39, replyExpected: true) { Item = SecsItem.A("NOWHERE") },
            Token);

        Assert.True(reply.Item!.IsList);
        Assert.Equal(0, reply.Item.Count);

        await RecipePair.WaitUntilAsync(
            () => pair.EquipmentLog.From(LogLevel.Warning).Count >= 1,
            "the missing namespace to be logged");

        Assert.Contains(
            pair.EquipmentLog.From(LogLevel.Warning),
            line => line.Contains("S15F39 asked for the space of namespace NOWHERE", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_request_that_is_not_a_namespace_is_an_empty_body_and_a_warning()
    {
        var store = new RecipeInMemoryStore { NamespaceCapacity = 100 };

        store.Add("DEV", "ETCH-7", Body);

        await using var pair = RecipePair.Start(store: store);
        await pair.OpenAsync();

        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(15, 39, replyExpected: true) { Item = SecsItem.L(SecsItem.A("DEV"), SecsItem.A("ETCH-7")) },
            Token);

        Assert.Equal(40, reply.F);
        Assert.Equal(0, reply.Item!.Count);

        await RecipePair.WaitUntilAsync(
            () => pair.EquipmentLog.From(LogLevel.Warning).Count >= 1,
            "the refusal to be logged");

        Assert.Contains(
            pair.EquipmentLog.From(LogLevel.Warning),
            line => line.Contains("S15F39 arrived with a body this end could not read", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task The_host_reads_any_unsigned_format_and_logs_a_body_that_is_not_two_numbers()
    {
        var answers = new Queue<SecsItem>(
        [
            SecsItem.L(SecsItem.U2((ushort)300), SecsItem.U8(5_000_000_000UL)),
            SecsItem.L(SecsItem.U8(6_000_000_000UL), SecsItem.U8(7_000_000_000UL)),
            SecsItem.L(SecsItem.A("plenty"), SecsItem.U4(100u)),
            SecsItem.L(),
        ]);

        await using var pair = RecipePair.Start(answerEquipment: _ => new SecsMessage(15, 40, replyExpected: false)
        {
            Item = answers.Dequeue(),
        });

        await pair.OpenAsync();

        // A wider format is the same figure, clamped to the U4 the row's format is read off.
        var wide = await pair.Host.RequestSpaceAsync("DEV", Token);

        Assert.Equal(300u, wide!.Available);
        Assert.Equal(uint.MaxValue, wide.Total);

        // Both columns, and not wrapped round: five gigabytes free is more than a U4 holds, not
        // seven hundred megabytes.
        var wider = await pair.Host.RequestSpaceAsync("DEV", Token);

        Assert.Equal(uint.MaxValue, wider!.Available);
        Assert.Equal(uint.MaxValue, wider.Total);

        // Prose is not a number and is not guessed at; silence is not an error.
        Assert.Null(await pair.Host.RequestSpaceAsync("DEV", Token));
        Assert.Null(await pair.Host.RequestSpaceAsync("DEV", Token));

        await RecipePair.WaitUntilAsync(
            () => pair.HostLog.From(LogLevel.Warning).Count >= 1,
            "the unreadable body to be logged");

        var warnings = pair.HostLog.From(LogLevel.Warning);

        Assert.Single(warnings);
        Assert.Contains("S15F40 carried a body that is not two numbers", warnings[0], StringComparison.Ordinal);
    }

    // ---------------------------------------------------------------------- the file store

    [Fact(Timeout = 15_000)]
    public async Task A_file_store_keeps_the_same_account_and_a_restart_gives_back_what_a_grant_reserved()
    {
        using var temporary = new TempDirectory();

        var store = new RecipeFileStore(temporary.Path) { NamespaceCapacity = 100 };

        await SeedAsync(store, "DEV", "ETCH-7");

        Assert.Equal(RecipeAcknowledgement.Accepted, await Grant(store, "ETCH-8", 50));
        Assert.Equal(RecipeAcknowledgement.Rejected, await Grant(store, "ETCH-9", 35));
        Assert.Equal(34u, (await store.GetSpaceAsync("DEV", Token))!.Available);

        // A grant is a transaction in flight, so a restart ends it and its reservation with it. The
        // capacity is configuration and comes back from whoever sets it; the body is on the disk.
        var reopened = new RecipeFileStore(temporary.Path) { NamespaceCapacity = 100 };
        var space = await reopened.GetSpaceAsync("DEV", Token);

        Assert.Equal(84u, space!.Available);
        Assert.Equal(100u, space.Total);
        Assert.Null(await new RecipeFileStore(temporary.Path).GetSpaceAsync("DEV", Token));
        Assert.Null(await reopened.GetSpaceAsync("NOWHERE", Token));

        // And a machine that comes back with less capacity than it holds has none left rather than
        // a figure below zero: the capacity is configuration, and configuration can shrink.
        var shrunk = await new RecipeFileStore(temporary.Path) { NamespaceCapacity = 10 }.GetSpaceAsync("DEV", Token);

        Assert.Equal(0u, shrunk!.Available);
        Assert.Equal(10u, shrunk.Total);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_file_store_refuses_a_copy_or_a_move_that_would_not_fit()
    {
        using var temporary = new TempDirectory();

        var store = new RecipeFileStore(temporary.Path);

        await SeedAsync(store, "DEV", "ETCH-7");
        await SeedAsync(store, "PROD", "ETCH-1");

        store.NamespaceCapacity = (uint)Body.Length + 4;

        Assert.Equal(RecipeAcknowledgement.Rejected, await store.CopyAsync("DEV", "ETCH-7", "PROD", "ETCH-7", Token));
        Assert.Equal(RecipeAcknowledgement.Rejected, await store.CopyAsync("DEV", "ETCH-7", "DEV", "ETCH-9", Token));
        Assert.Equal(RecipeAcknowledgement.Rejected, await store.MoveAsync("DEV", "ETCH-7", "PROD", "ETCH-7", Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.RenameAsync("DEV", "ETCH-7", "ETCH-8", Token));

        // And a grant that would overfill one, at the file store's own door.
        Assert.Equal(RecipeAcknowledgement.Rejected, await Grant(store, "ETCH-9", 5));
        Assert.Equal(RecipeAcknowledgement.Accepted, await Grant(store, "ETCH-9", 4));

        var reopened = new RecipeFileStore(temporary.Path);

        Assert.Equal(["ETCH-8"], (await reopened.ListRecipesAsync("DEV", Token))!.Select(entry => entry.Id));
        Assert.Equal(["ETCH-1"], (await reopened.ListRecipesAsync("PROD", Token))!.Select(entry => entry.Id));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_file_store_serves_the_row_end_to_end()
    {
        using var temporary = new TempDirectory();

        var store = new RecipeFileStore(temporary.Path) { NamespaceCapacity = 1024 };

        await SeedAsync(store, "DEV", "ETCH-7");

        await using var pair = RecipePair.Start(store: store);
        await pair.OpenAsync();

        var space = await pair.Host.RequestSpaceAsync("DEV", Token);

        Assert.Equal(1024u - (uint)Body.Length, space!.Available);
        Assert.Equal(1024u, space.Total);
    }

    // ---------------------------------------------------------------------------- helpers

    private static ValueTask<RecipeAcknowledgement> Grant(IRecipeStore store, string id, uint length)
        => store.RequestDownloadAsync(new RecipeDownloadRequest { Namespace = "DEV", Id = id, Length = length }, Token);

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
