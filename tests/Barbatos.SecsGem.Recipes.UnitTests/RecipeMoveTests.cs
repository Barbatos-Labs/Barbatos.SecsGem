// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Recipes.UnitTests;

/// <summary>
/// S20F15/F16 - the rename that moves, served once its reason was found to refuse two rows already
/// served.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Refused because what it adds over a copy and a delete is atomicity, and <c>RMACK</c> has
/// one refusal code</strong>, so "a host told Rejected cannot learn whether the source survived".
/// S15F20 and S15F22 are that same one code, and a host told Rejected there learns that nothing
/// changed only because the store renames or copies in one step. So the guarantee was always the
/// store's, and the test that matters most here is the one that shows it is visible on the wire:
/// a locked recipe moved with S15F21 and S15F13 ends up as two recipes, and moved with S20F15 is
/// refused and stays one.
/// </para>
/// <para>
/// And the store's one step was then checked for what it leaves behind when the disk refuses it,
/// which is where this chapter found a defect in the rename it shares a method with: a refused
/// record write left the attributes, the owner, the version and the flag filed under a name the
/// disk never got.
/// </para>
/// </remarks>
public class RecipeMoveTests
{
    private static readonly byte[] Body = Encoding.ASCII.GetBytes("STEP 1: pump down\nSTEP 2: etch 40s\n");
    private static readonly byte[] Other = Encoding.ASCII.GetBytes("STEP 1: vent\n");

    private static CancellationToken Token => RecipePair.Token;

    private static RecipeDownloadRequest Request(string space, string id, byte[] body)
        => new() { Namespace = space, Id = id, Length = (uint)body.Length };

    // ----------------------------------------------------- what a host gets for it

    [Fact(Timeout = 15_000)]
    public async Task A_move_puts_the_recipe_under_its_new_name_in_the_other_namespace_and_takes_everything_with_it()
    {
        await using var pair = RecipePair.Start();

        pair.Store.AddNamespace("PROD");
        pair.Store.AddNamespace("DEV");
        await pair.OpenAsync();

        await pair.Host.DownloadAsync("PROD", "ETCH-7", RecipeVersion.FromText("2.0.1"), Body, Token);

        using (var chamber = SecsItem.A("CH-A"))
        {
            Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.SetAttributeAsync("PROD", "ETCH-7", "CHAMBER", chamber, Token));
        }

        using (var owner = SecsItem.A("process-eng"))
        {
            Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.SetOwnerAsync("PROD", "ETCH-7", owner, Token));
        }

        Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.SetAutoSelectAsync("PROD", "ETCH-7", true, Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.SelectAsync("PROD", "ETCH-7", Token));

        Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.MoveAsync("PROD", "ETCH-7", "DEV", "ETCH-8", Token));

        // Gone from where it was, and every fact about it went with it - what travels at a rename.
        Assert.Empty(await pair.Host.RequestDirectoryAsync("PROD", Token));
        Assert.Null(pair.Store.Find("PROD", "ETCH-7"));
        Assert.Null(pair.Store.Owner("PROD", "ETCH-7"));
        Assert.Null(pair.Store.Version("PROD", "ETCH-7"));
        Assert.False(pair.Store.IsAutomatic("PROD", "ETCH-7"));

        var entry = Assert.Single(await pair.Host.RequestDirectoryAsync("DEV", Token));

        Assert.Equal("ETCH-8", entry.Id);
        Assert.Equal((uint)Body.Length, entry.Length);
        Assert.Equal("2.0.1", entry.Version!.Decode()!.GetString());
        Assert.Equal("CHAMBER", Assert.Single(entry.Attributes).Name);

        Assert.Equal("process-eng", pair.Store.Owner("DEV", "ETCH-8")!.GetString());
        Assert.True(pair.Store.IsAutomatic("DEV", "ETCH-8"));

        // The selection follows the recipe, as it does at a rename: the machine is still set up to
        // run the same bytes.
        Assert.Equal(("DEV", "ETCH-8"), (pair.Store.Selected!.Namespace, pair.Store.Selected.Id));
        Assert.Equal("ETCH-8", (await pair.Host.RequestCurrentRecipeAsync("DEV", Token))!.Value.RecipeId);

        var (uploaded, recipe) = await pair.Host.UploadAsync("DEV", "ETCH-8", RecipeVersion.FromText("2.0.1"), Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, uploaded);
        Assert.Equal(Body, recipe!.Body.ToArray());

        Assert.Contains(((byte)20, (byte)15), pair.Asked);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_locked_recipe_moved_by_copy_and_delete_becomes_two_and_moved_by_S20F15_stays_one()
    {
        // The row's whole case, on the wire. Stream 15's way round is two transactions with two
        // answers, and a lock splits them: the copy is a read and goes through, the delete is a
        // change and does not. Stream 20's is one answer, and Rejected leaves the machine as it was.
        await using var pair = RecipePair.Start();

        pair.Store.AddNamespace("DEV");
        pair.Store.Add("PROD", "ETCH-7", Body);
        await pair.OpenAsync();

        var (locked, token) = await pair.Host.LockAsync("PROD", "ETCH-7", Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, locked);

        Assert.Equal(RecipeAcknowledgement.Rejected, await pair.Host.MoveAsync("PROD", "ETCH-7", "DEV", "ETCH-8", Token));
        Assert.Empty(await pair.Host.RequestDirectoryAsync("DEV", Token));
        Assert.Single(await pair.Host.RequestDirectoryAsync("PROD", Token));

        Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.CopyAsync("PROD", "ETCH-7", "DEV", "ETCH-8", Token));
        Assert.Equal(RecipeAcknowledgement.Rejected, await pair.Host.DeleteAsync("PROD", "ETCH-7", Token));

        // Two recipes where the host meant one - the state S20F15 cannot leave behind.
        Assert.Single(await pair.Host.RequestDirectoryAsync("DEV", Token));
        Assert.Single(await pair.Host.RequestDirectoryAsync("PROD", Token));

        // And once the lock is released the move goes through.
        Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.UnlockAsync("PROD", "ETCH-7", token!, Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.MoveAsync("PROD", "ETCH-7", "DEV", "ETCH-9", Token));
        Assert.Empty(await pair.Host.RequestDirectoryAsync("PROD", Token));
        Assert.Equal(2, (await pair.Host.RequestDirectoryAsync("DEV", Token)).Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task Every_refused_move_leaves_the_machine_as_it_was()
    {
        await using var pair = RecipePair.Start();

        pair.Store.AddNamespace("DEV");
        pair.Store.Add("PROD", "ETCH-7", Body);
        pair.Store.Add("DEV", "ETCH-8", Other);
        pair.Store.SetVersion("PROD", "ETCH-7", RecipeVersion.FromText("2.0.1"));
        await pair.OpenAsync();

        // A taken name - including the one it already has - a namespace S15F15 never created, a
        // recipe that is not there, and no name at all, which the codec refuses before the store.
        Assert.Equal(RecipeAcknowledgement.Rejected, await pair.Host.MoveAsync("PROD", "ETCH-7", "DEV", "ETCH-8", Token));
        Assert.Equal(RecipeAcknowledgement.Rejected, await pair.Host.MoveAsync("PROD", "ETCH-7", "PROD", "ETCH-7", Token));
        Assert.Equal(RecipeAcknowledgement.Rejected, await pair.Host.MoveAsync("PROD", "ETCH-7", "ARCHIVE", "ETCH-7", Token));
        Assert.Equal(RecipeAcknowledgement.Rejected, await pair.Host.MoveAsync("PROD", "ETCH-9", "DEV", "ETCH-9", Token));
        Assert.Equal(RecipeAcknowledgement.Rejected, await pair.Host.MoveAsync("PROD", "ETCH-7", "DEV", string.Empty, Token));

        Assert.Equal(Body, pair.Store.Find("PROD", "ETCH-7")!.Body.ToArray());
        Assert.Equal(Other, pair.Store.Find("DEV", "ETCH-8")!.Body.ToArray());
        Assert.Equal("2.0.1", pair.Store.Version("PROD", "ETCH-7")!.Decode()!.GetString());
        Assert.Null(pair.Store.Version("DEV", "ETCH-8"));
        Assert.False(pair.Store.HasNamespace("ARCHIVE"));
        Assert.Equal(2, pair.Store.Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_store_called_directly_refuses_a_move_or_a_rename_to_no_name()
    {
        // The codec refuses an empty identifier before the store sees it, so the wire cannot reach
        // this rule - which is exactly why it is asserted here: an application calling the store
        // has no codec in front of it, and a recipe filed under no name could never be asked for.
        var store = new RecipeInMemoryStore();

        store.AddNamespace("DEV");
        store.Add("PROD", "ETCH-7", Body);

        Assert.Equal(RecipeAcknowledgement.Rejected, await store.MoveAsync("PROD", "ETCH-7", "DEV", string.Empty, Token));
        Assert.Equal(RecipeAcknowledgement.Rejected, await store.RenameAsync("PROD", "ETCH-7", string.Empty, Token));

        Assert.Equal(Body, store.Find("PROD", "ETCH-7")!.Body.ToArray());
        Assert.Null(store.Find("DEV", string.Empty));
        Assert.Null(store.Find("PROD", string.Empty));
        Assert.Equal(1, store.Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_move_that_stays_in_its_namespace_is_the_rename()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ETCH-7", Body);
        pair.Store.SetVersion("PROD", "ETCH-7", RecipeVersion.FromText("2.0.1"));
        await pair.OpenAsync();

        Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.SelectAsync("PROD", "ETCH-7", Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.MoveAsync("PROD", "ETCH-7", "PROD", "ETCH-8", Token));

        Assert.Equal("ETCH-8", Assert.Single(await pair.Host.RequestDirectoryAsync("PROD", Token)).Id);
        Assert.Equal("2.0.1", pair.Store.Version("PROD", "ETCH-8")!.Decode()!.GetString());
        Assert.Equal("ETCH-8", pair.Store.Selected!.Id);

        // And the rename answers to the same rules, because it is the same method: a lock refuses
        // both, and both refuse a taken name.
        pair.Store.Add("PROD", "ETCH-9", Other);

        Assert.Equal(RecipeAcknowledgement.Rejected, await pair.Host.RenameAsync("PROD", "ETCH-8", "ETCH-9", Token));
        Assert.Equal(RecipeAcknowledgement.Rejected, await pair.Host.MoveAsync("PROD", "ETCH-8", "PROD", "ETCH-9", Token));

        var (locked, _) = await pair.Host.LockAsync("PROD", "ETCH-8", Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, locked);
        Assert.Equal(RecipeAcknowledgement.Rejected, await pair.Host.RenameAsync("PROD", "ETCH-8", "ETCH-10", Token));
        Assert.Equal(RecipeAcknowledgement.Rejected, await pair.Host.MoveAsync("PROD", "ETCH-8", "PROD", "ETCH-10", Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_move_forgets_a_grant_for_the_old_name()
    {
        await using var pair = RecipePair.Start();

        pair.Store.AddNamespace("DEV");
        pair.Store.Add("PROD", "ETCH-7", Body);
        await pair.OpenAsync();

        // A grant to overwrite PROD/ETCH-7 names a recipe that is about to be somewhere else, so a
        // send arriving after the move must not land under the old name as if nothing had happened.
        Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.RequestDownloadAsync(Request("PROD", "ETCH-7", Other), Token));
        Assert.Equal(1, pair.Store.GrantedCount);

        Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.MoveAsync("PROD", "ETCH-7", "DEV", "ETCH-7", Token));

        Assert.Equal(0, pair.Store.GrantedCount);
        Assert.Equal(RecipeAcknowledgement.Rejected, await pair.Host.SendAsync("PROD", "ETCH-7", Other, Token));
        Assert.Null(pair.Store.Find("PROD", "ETCH-7"));
    }

    // ----------------------------------------------------- the wire

    [Fact(Timeout = 15_000)]
    public async Task The_request_is_S15F21s_body_under_stream_20s_number()
    {
        var seen = new System.Collections.Concurrent.ConcurrentQueue<string[]>();

        await using var pair = RecipePair.Start(answerEquipment: transaction =>
        {
            var body = transaction.Message.Item!;
            var items = new string[body.Count];

            for (var index = 0; index < body.Count; index++)
            {
                items[index] = $"{body.Items[index].Format}:{body.Items[index].GetString()}";
            }

            seen.Enqueue(items);

            return new SecsMessage(20, 16, replyExpected: false) { Item = SecsItem.B(0) };
        });

        await pair.OpenAsync();

        Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.MoveAsync("PROD", "ETCH-7", "DEV", "ETCH-8", Token));

        // Source then destination, each pair in the order RCPSPEC and RCPID always come in.
        Assert.Equal<string[]>(["ASCII:PROD", "ASCII:ETCH-7", "ASCII:DEV", "ASCII:ETCH-8"], Assert.Single(seen));
        Assert.Equal<(byte, byte)[]>([(20, 15)], [.. pair.Asked]);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_reply_is_S20F16_and_carries_one_RMACK()
    {
        await using var pair = RecipePair.Start();

        pair.Store.AddNamespace("DEV");
        pair.Store.Add("PROD", "ETCH-7", Body);
        await pair.OpenAsync();

        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(20, 15, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("PROD"), SecsItem.A("ETCH-7"), SecsItem.A("DEV"), SecsItem.A("ETCH-8")),
            },
            Token);

        Assert.Equal(20, reply.S);
        Assert.Equal(16, reply.F);
        Assert.Equal(SecsFormat.Binary, reply.Item!.Format);
        Assert.Equal(1, reply.Item.Count);
        Assert.Equal((byte)RecipeAcknowledgement.Accepted, reply.Item.FirstValueOrDefault<byte>());
        Assert.NotNull(pair.Store.Find("DEV", "ETCH-8"));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_rename_of_stream_15s_shape_under_S20F15_is_refused_rather_than_misread()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ETCH-7", Body);
        await pair.OpenAsync();

        // S15F19's three items under S20F15's number: read as a move, its third item would be a
        // destination namespace and there would be no name at all.
        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(20, 15, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("PROD"), SecsItem.A("ETCH-7"), SecsItem.A("ETCH-8")),
            },
            Token);

        Assert.Equal(20, reply.S);
        Assert.Equal(16, reply.F);
        Assert.Equal((byte)RecipeAcknowledgement.Rejected, reply.Item!.FirstValueOrDefault<byte>());
        Assert.NotNull(pair.Store.Find("PROD", "ETCH-7"));

        await RecipePair.WaitUntilAsync(
            () => pair.EquipmentLog.From(LogLevel.Warning).Count >= 1,
            "the refusal to be logged");

        Assert.Contains(
            pair.EquipmentLog.From(LogLevel.Warning),
            line => line.Contains("S20F15 arrived with a body this end could not read", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_move_with_no_acknowledgement_throws()
    {
        await using var pair = RecipePair.Start(answerEquipment: _ => new SecsMessage(20, 16, replyExpected: false)
        {
            Item = SecsItem.L(),
        });

        await pair.OpenAsync();

        var thrown = await Assert.ThrowsAsync<SecsException>(
            () => pair.Host.MoveAsync("PROD", "ETCH-7", "DEV", "ETCH-8", Token).AsTask());

        Assert.Contains("S20F16", thrown.Message, StringComparison.Ordinal);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_store_written_before_the_row_was_served_refuses_it()
    {
        var store = new StreamFifteenStore();

        await using var pair = RecipePair.Start(store: store);
        await pair.OpenAsync();

        // The default refuses, and Rejected is the one answer a store that does not implement the
        // move can give honestly: it means nothing changed, which is true.
        Assert.Equal(RecipeAcknowledgement.Rejected, await pair.Host.MoveAsync("PROD", "ETCH-7", "DEV", "ETCH-8", Token));
        Assert.Equal(0, store.Calls);
    }

    // ----------------------------------------------------- on a disk

    [Fact(Timeout = 15_000)]
    public async Task A_file_store_moves_with_one_rewrite_and_a_restart_finds_it_moved()
    {
        using var temporary = new TempDirectory();

        var store = new RecipeFileStore(temporary.Path);
        var version = RecipeVersion.FromText("2.0.1");

        await SeedAsync(store, version);

        Assert.Equal(RecipeAcknowledgement.Accepted, await store.MoveAsync("PROD", "ETCH-7", "DEV", "ETCH-8", Token));

        // One record before and one after: the file was rewritten in place, never copied, so no
        // interruption could have left two.
        Assert.Single(Directory.GetFiles(temporary.Path, "*" + RecipeFileStore.RecordExtension));

        foreach (var reading in new[] { store, new RecipeFileStore(temporary.Path) })
        {
            Assert.Equal(1, reading.Count);
            Assert.Equal(RecipeAcknowledgement.Rejected, (await reading.LoadAsync("PROD", "ETCH-7", Token)).Acknowledgement);

            var (acknowledgement, body) = await reading.LoadAsync("DEV", "ETCH-8", version, Token);

            Assert.Equal(RecipeAcknowledgement.Accepted, acknowledgement);
            Assert.Equal(Body, body.ToArray());
            Assert.Equal("CH-A", (await reading.GetAttributeAsync("DEV", "ETCH-8", "CHAMBER", Token))!.GetString());
            Assert.Equal("process-eng", reading.Owner("DEV", "ETCH-8")!.GetString());
            Assert.True(reading.IsAutomatic("DEV", "ETCH-8"));
            Assert.Equal(("DEV", "ETCH-8"), reading.SelectedId!.Value);
            Assert.Null(reading.Owner("PROD", "ETCH-7"));
            Assert.Empty((await reading.ListRecipesAsync("PROD", Token))!);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_file_store_refuses_what_the_in_memory_store_refuses_and_writes_nothing()
    {
        using var temporary = new TempDirectory();

        var store = new RecipeFileStore(temporary.Path);

        await SeedAsync(store, RecipeVersion.FromText("2.0.1"));

        var (locked, token) = await store.LockAsync("PROD", "ETCH-7", Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, locked);
        Assert.Equal(RecipeAcknowledgement.Rejected, await store.MoveAsync("PROD", "ETCH-7", "DEV", "ETCH-8", Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.UnlockAsync("PROD", "ETCH-7", token!, Token));

        Assert.Equal(RecipeAcknowledgement.Rejected, await store.MoveAsync("PROD", "ETCH-7", "ARCHIVE", "ETCH-8", Token));
        Assert.Equal(RecipeAcknowledgement.Rejected, await store.MoveAsync("PROD", "ETCH-7", "PROD", "ETCH-7", Token));
        Assert.Equal(RecipeAcknowledgement.Rejected, await store.MoveAsync("PROD", "ETCH-7", "DEV", string.Empty, Token));

        var reopened = new RecipeFileStore(temporary.Path);

        Assert.False(reopened.HasNamespace("ARCHIVE"));
        Assert.Equal(RecipeAcknowledgement.Accepted, (await reopened.LoadAsync("PROD", "ETCH-7", Token)).Acknowledgement);
        Assert.Equal("process-eng", reopened.Owner("PROD", "ETCH-7")!.GetString());
        Assert.Empty((await reopened.ListRecipesAsync("DEV", Token))!);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_file_store_move_forgets_a_grant_for_the_old_name()
    {
        using var temporary = new TempDirectory();

        var store = new RecipeFileStore(temporary.Path);

        await SeedAsync(store, RecipeVersion.FromText("2.0.1"));

        // A grant is not written down, so a restart would end it anyway; a running store has to
        // end it itself, or a send arriving after the move lands under the old name as a new
        // recipe nobody asked for.
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.RequestDownloadAsync(Request("PROD", "ETCH-7", Other), Token));
        Assert.Equal(1, store.GrantedCount);

        Assert.Equal(RecipeAcknowledgement.Accepted, await store.MoveAsync("PROD", "ETCH-7", "DEV", "ETCH-7", Token));

        Assert.Equal(0, store.GrantedCount);
        Assert.Equal(RecipeAcknowledgement.Rejected, await store.SaveAsync("PROD", "ETCH-7", Other, Token));
        Assert.Empty((await store.ListRecipesAsync("PROD", Token))!);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_file_store_whose_record_write_is_refused_puts_the_moved_index_back()
    {
        using var temporary = new TempDirectory();

        var store = new RecipeFileStore(temporary.Path);

        await SeedAsync(store, RecipeVersion.FromText("2.0.1"));

        // The disk refuses the record write in its own terms: a directory where the temporary file
        // has to go. That refuses an administrator too, which a read-only directory does not.
        var record = Assert.Single(Directory.GetFiles(temporary.Path, "*" + RecipeFileStore.RecordExtension));
        var blocker = Directory.CreateDirectory(record + RecipeFileStore.PartialExtension);

        var thrown = await Record.ExceptionAsync(() => store.MoveAsync("PROD", "ETCH-7", "DEV", "ETCH-8", Token).AsTask());

        Assert.True(thrown is IOException or UnauthorizedAccessException, $"expected the disk's refusal, got {thrown}");

        // The record still says PROD/ETCH-7, so the index must too - every fact the move had
        // already carried across in memory comes back to the recipe that still exists.
        Assert.Equal(RecipeAcknowledgement.Accepted, (await store.LoadAsync("PROD", "ETCH-7", Token)).Acknowledgement);
        Assert.Equal("CH-A", (await store.GetAttributeAsync("PROD", "ETCH-7", "CHAMBER", Token))!.GetString());
        Assert.Equal("process-eng", store.Owner("PROD", "ETCH-7")!.GetString());
        Assert.Equal("2.0.1", store.Version("PROD", "ETCH-7")!.Decode()!.GetString());
        Assert.True(store.IsAutomatic("PROD", "ETCH-7"));
        Assert.Equal(("PROD", "ETCH-7"), store.SelectedId!.Value);

        Assert.Null(await store.GetAttributeAsync("DEV", "ETCH-8", "CHAMBER", Token));
        Assert.Null(store.Owner("DEV", "ETCH-8"));
        Assert.Null(store.Version("DEV", "ETCH-8"));
        Assert.False(store.IsAutomatic("DEV", "ETCH-8"));
        Assert.Empty((await store.ListRecipesAsync("DEV", Token))!);

        // And the host, which got no reply, asks again once the disk will take it.
        blocker.Delete();

        Assert.Equal(RecipeAcknowledgement.Accepted, await store.MoveAsync("PROD", "ETCH-7", "DEV", "ETCH-8", Token));
        Assert.Equal("CH-A", (await new RecipeFileStore(temporary.Path).GetAttributeAsync("DEV", "ETCH-8", "CHAMBER", Token))!.GetString());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_file_store_whose_side_file_write_is_refused_keeps_the_recipe_where_its_record_is()
    {
        using var temporary = new TempDirectory();

        var store = new RecipeFileStore(temporary.Path);

        await SeedAsync(store, RecipeVersion.FromText("2.0.1"));

        // The record write goes through and the owners file, the first side file, does not.
        var blocker = Directory.CreateDirectory(
            Path.Combine(temporary.Path, RecipeFileStore.OwnersFile + RecipeFileStore.PartialExtension));

        var thrown = await Record.ExceptionAsync(() => store.MoveAsync("PROD", "ETCH-7", "DEV", "ETCH-8", Token).AsTask());

        Assert.True(thrown is IOException or UnauthorizedAccessException, $"expected the disk's refusal, got {thrown}");

        // The record on the disk now says DEV/ETCH-8, so the running store and a restart have to
        // agree on that - and they disagreed while the index moved only after the side files.
        Assert.Equal("ETCH-8", Assert.Single((await store.ListRecipesAsync("DEV", Token))!).Id);
        Assert.Empty((await store.ListRecipesAsync("PROD", Token))!);

        blocker.Delete();

        var reopened = new RecipeFileStore(temporary.Path);

        Assert.Equal("ETCH-8", Assert.Single((await reopened.ListRecipesAsync("DEV", Token))!).Id);
        Assert.Empty((await reopened.ListRecipesAsync("PROD", Token))!);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_file_store_serves_the_row_end_to_end()
    {
        using var temporary = new TempDirectory();

        var store = new RecipeFileStore(temporary.Path);

        Assert.Equal(RecipeAcknowledgement.Accepted, await store.CreateNamespaceAsync("PROD", Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.CreateNamespaceAsync("DEV", Token));

        await using (var pair = RecipePair.Start(store: store))
        {
            await pair.OpenAsync();

            await pair.Host.DownloadAsync("PROD", "ETCH-7", Body, Token);

            Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.MoveAsync("PROD", "ETCH-7", "DEV", "ETCH-8", Token));
            Assert.Equal(RecipeAcknowledgement.Rejected, await pair.Host.MoveAsync("PROD", "ETCH-7", "DEV", "ETCH-9", Token));
        }

        var reopened = new RecipeFileStore(temporary.Path);
        var (acknowledgement, body) = await reopened.LoadAsync("DEV", "ETCH-8", Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, acknowledgement);
        Assert.Equal(Body, body.ToArray());
    }

    // PROD/ETCH-7 with a version, an attribute, an owner, the auto-select flag and the selection,
    // and an empty DEV to move it into: everything a move has to carry.
    private static async Task SeedAsync(RecipeFileStore store, RecipeVersion version)
    {
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.CreateNamespaceAsync("PROD", Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.CreateNamespaceAsync("DEV", Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.RequestDownloadAsync(Request("PROD", "ETCH-7", Body), version, Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.SaveAsync("PROD", "ETCH-7", version, Body, Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.SetAttributeAsync("PROD", "ETCH-7", "CHAMBER", SecsItem.A("CH-A"), Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.SetOwnerAsync("PROD", "ETCH-7", SecsItem.A("process-eng"), Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.SetAutoSelectAsync("PROD", "ETCH-7", true, Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.SelectAsync("PROD", "ETCH-7", Token));
    }

    /// <summary>An application's store from before stream 20 was served: stream 15 and nothing else.</summary>
    private sealed class StreamFifteenStore : IRecipeStore
    {
        public int Calls { get; private set; }

        public ValueTask<IReadOnlyList<string>> ListNamespacesAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<string>>(["PROD", "DEV"]);

        public ValueTask<RecipeAcknowledgement> CreateNamespaceAsync(string recipeNamespace, CancellationToken cancellationToken)
            => Called();

        public ValueTask<RecipeAcknowledgement> DeleteNamespaceAsync(string recipeNamespace, CancellationToken cancellationToken)
            => Called();

        public ValueTask<RecipeAcknowledgement> RequestDownloadAsync(RecipeDownloadRequest request, CancellationToken cancellationToken)
            => Called();

        public ValueTask<RecipeAcknowledgement> SaveAsync(string recipeNamespace, string recipeId, ReadOnlyMemory<byte> body, CancellationToken cancellationToken)
            => Called();

        public ValueTask<(RecipeAcknowledgement Acknowledgement, ReadOnlyMemory<byte> Body)> LoadAsync(string recipeNamespace, string recipeId, CancellationToken cancellationToken)
            => ValueTask.FromResult((RecipeAcknowledgement.Accepted, new ReadOnlyMemory<byte>(Body)));

        // A store that meant to support stream 15's way round would answer these two; the point is
        // that the move does not fall back on them.
        public ValueTask<RecipeAcknowledgement> DeleteAsync(string recipeNamespace, string recipeId, CancellationToken cancellationToken)
            => Called();

        public ValueTask<RecipeAcknowledgement> SelectAsync(string recipeNamespace, string recipeId, CancellationToken cancellationToken)
            => Called();

        public ValueTask<RecipeAcknowledgement> AbortAsync(string recipeNamespace, string recipeId, CancellationToken cancellationToken)
            => Called();

        private ValueTask<RecipeAcknowledgement> Called()
        {
            Calls++;
            return ValueTask.FromResult(RecipeAcknowledgement.Accepted);
        }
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
                // A test that cannot clean up after itself should not fail for it.
            }
        }
    }
}
