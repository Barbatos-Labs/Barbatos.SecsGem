// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text;

namespace Barbatos.SecsGem.Recipes.UnitTests;

/// <summary>
/// The nine pairs whose every field is defined, through a real host and a real equipment over one
/// link. The four that carry an undefined name are in <c>RecipeMutationTests</c>.
/// </summary>
public class RecipeTests
{
    private static readonly byte[] Body = Encoding.ASCII.GetBytes("STEP 1: pump down\nSTEP 2: etch 40s\n");

    [Fact(Timeout = 15_000)]
    public async Task The_namespaces_come_back_in_order()
    {
        await using var pair = RecipePair.Start();
        pair.Store.AddNamespace("PROD");
        pair.Store.AddNamespace("DEV");

        await pair.OpenAsync();

        // Ordered so a host can diff two answers. The identifiers are the two ends' own business -
        // RCPSPEC has no vocabulary in the reference at all.
        Assert.Equal<string[]>(
            ["DEV", "PROD"],
            [.. await pair.Host.ListNamespacesAsync(RecipePair.Token)]);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_machine_with_no_namespaces_answers_with_none()
    {
        await using var pair = RecipePair.Start();
        await pair.OpenAsync();

        Assert.Empty(await pair.Host.ListNamespacesAsync(RecipePair.Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_namespace_is_created_and_deleted()
    {
        await using var pair = RecipePair.Start();
        await pair.OpenAsync();

        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            await pair.Host.CreateNamespaceAsync("PROD", RecipePair.Token));

        Assert.True(pair.Store.HasNamespace("PROD"));

        // Creating one twice is refused, because a host that got an acceptance would believe it
        // had an empty namespace and the next thing it does may be to fill one that is not.
        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            await pair.Host.CreateNamespaceAsync("PROD", RecipePair.Token));

        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            await pair.Host.DeleteNamespaceAsync("PROD", RecipePair.Token));

        Assert.False(pair.Store.HasNamespace("PROD"));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_namespace_that_still_holds_recipes_is_not_deleted()
    {
        await using var pair = RecipePair.Start();
        pair.Store.Add("PROD", "ETCH-7", Body);

        await pair.OpenAsync();

        // The guard that matters most in this package: S15F17 names no recipe, so one message
        // could take a whole directory with it. This store's choice, not E5's - S15F18 has one
        // refusal code and no way to explain itself, so the host has to delete the recipes first.
        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            await pair.Host.DeleteNamespaceAsync("PROD", RecipePair.Token));

        Assert.NotNull(pair.Store.Find("PROD", "ETCH-7"));

        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            await pair.Host.DeleteAsync("PROD", "ETCH-7", RecipePair.Token));

        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            await pair.Host.DeleteNamespaceAsync("PROD", RecipePair.Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_recipe_crosses_unchanged_once_it_has_been_granted()
    {
        await using var pair = RecipePair.Start();
        pair.Store.AddNamespace("PROD");

        await pair.OpenAsync();

        var grant = await pair.Host.RequestDownloadAsync(
            new RecipeDownloadRequest { Namespace = "PROD", Id = "ETCH-7", Length = (uint)Body.Length },
            RecipePair.Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, grant);
        Assert.Equal(1, pair.Store.GrantedCount);

        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            await pair.Host.SendAsync("PROD", "ETCH-7", Body, RecipePair.Token));

        // Plain bytes, and the same bytes. PPBODY is stream 7's own defined B, so a recipe is the
        // shape a control program is and not the shape a data set or a transferred item is.
        var held = pair.Store.Find("PROD", "ETCH-7");

        Assert.NotNull(held);
        Assert.Equal<byte[]>(Body, [.. held!.Body.Span]);
        Assert.Equal(0, pair.Store.GrantedCount);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_two_transactions_can_be_run_as_one()
    {
        await using var pair = RecipePair.Start();
        pair.Store.AddNamespace("PROD");

        await pair.OpenAsync();

        var (grant, acknowledgement) = await pair.Host.DownloadAsync("PROD", "ETCH-7", Body, RecipePair.Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, grant);
        Assert.Equal(RecipeAcknowledgement.Accepted, acknowledgement);
        Assert.NotNull(pair.Store.Find("PROD", "ETCH-7"));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_refused_grant_means_there_is_no_second_acknowledgement()
    {
        await using var pair = RecipePair.Start();
        await pair.OpenAsync();

        // No namespace, so the request is refused - and there was no S15F7, so there is no second
        // RMACK to report. Null rather than a guess at one.
        var (grant, acknowledgement) = await pair.Host.DownloadAsync("NOPE", "ETCH-7", Body, RecipePair.Token);

        Assert.Equal(RecipeAcknowledgement.Rejected, grant);
        Assert.Null(acknowledgement);
        Assert.Equal(0, pair.Store.Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_recipe_for_a_namespace_that_is_not_there_is_refused()
    {
        await using var pair = RecipePair.Start();
        await pair.OpenAsync();

        // Stream 15 is the only stream of the four transfer streams here with a two-level space,
        // so it is the only one that can refuse for this reason at all.
        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            await pair.Host.RequestDownloadAsync(
                new RecipeDownloadRequest { Namespace = "NOPE", Id = "ETCH-7", Length = 4 },
                RecipePair.Token));

        Assert.Equal(0, pair.Store.GrantedCount);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_send_nobody_granted_is_refused()
    {
        await using var pair = RecipePair.Start();
        pair.Store.AddNamespace("PROD");

        await pair.OpenAsync();

        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            await pair.Host.SendAsync("PROD", "ETCH-7", Body, RecipePair.Token));

        Assert.Equal(0, pair.Store.Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_recipe_that_is_not_the_length_it_declared_is_refused()
    {
        await using var pair = RecipePair.Start();
        pair.Store.AddNamespace("PROD");

        await pair.OpenAsync();

        await pair.Host.RequestDownloadAsync(
            new RecipeDownloadRequest { Namespace = "PROD", Id = "ETCH-7", Length = 4 },
            RecipePair.Token);

        // The check streams 13 and 21 cannot make: PPBODY is a B and therefore has a byte count,
        // where DSDATA and ITEMDATA have no format to measure. Barbatos.SecsGem.ControlPrograms
        // makes the same check for the same reason.
        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            await pair.Host.SendAsync("PROD", "ETCH-7", Body, RecipePair.Token));

        Assert.Equal(0, pair.Store.Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_recipe_larger_than_the_store_takes_is_refused_before_it_is_sent()
    {
        await using var pair = RecipePair.Start();
        pair.Store.AddNamespace("PROD");
        pair.Store.MaximumLength = 8;

        await pair.OpenAsync();

        // Which is the whole point of S15F5 existing: refused on the declared length, before the
        // bytes cross. MaximumLength is a limit on one recipe and not a space, so S15F40 does not
        // report it - RecipeNamespaceSpaceTests is where the space a host can ask about is driven.
        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            await pair.Host.RequestDownloadAsync(
                new RecipeDownloadRequest { Namespace = "PROD", Id = "ETCH-7", Length = 4096 },
                RecipePair.Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_recipe_comes_back_with_an_acknowledgement_of_its_own()
    {
        await using var pair = RecipePair.Start();
        pair.Store.Add("PROD", "ETCH-7", Body);

        await pair.OpenAsync();

        var (acknowledgement, recipe) = await pair.Host.UploadAsync("PROD", "ETCH-7", RecipePair.Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, acknowledgement);
        Assert.NotNull(recipe);
        Assert.Equal<byte[]>(Body, [.. recipe!.Body.Span]);
        Assert.Equal("PROD/ETCH-7 (35 bytes)", recipe.ToString());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_recipe_the_machine_has_not_got_is_refused_and_not_guessed_at()
    {
        await using var pair = RecipePair.Start();
        await pair.OpenAsync();

        // The contrast with stream 8 that earns this package its upload: S8F6 carries no code, so
        // a control program the machine does not have looks exactly like a present one with an
        // empty body - and Barbatos.SecsGem.ControlPrograms has to advise asking the revision
        // first. S15F10 carries RMACK and PPBODY together, so the machine simply says no.
        var (acknowledgement, recipe) = await pair.Host.UploadAsync("PROD", "NOPE", RecipePair.Token);

        Assert.Equal(RecipeAcknowledgement.Rejected, acknowledgement);
        Assert.Null(recipe);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_recipe_is_selected_and_the_selection_survives_the_reply()
    {
        await using var pair = RecipePair.Start();
        pair.Store.Add("PROD", "ETCH-7", Body);

        await pair.OpenAsync();

        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            await pair.Host.SelectAsync("PROD", "ETCH-7", RecipePair.Token));

        Assert.Equal("ETCH-7", pair.Store.Selected?.Id);

        // Selecting is not running. Stream 15 has no message that starts a process, and S15F33 -
        // which would say whether one is running - is out, because RCPSTATE is undefined while the
        // dictionary's own RCPSTAT goes unused by any message.
        Assert.Equal(1, pair.Store.Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task Selecting_a_recipe_that_is_not_there_is_refused()
    {
        await using var pair = RecipePair.Start();
        await pair.OpenAsync();

        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            await pair.Host.SelectAsync("PROD", "NOPE", RecipePair.Token));

        Assert.Null(pair.Store.Selected);
    }

    [Fact(Timeout = 15_000)]
    public async Task Deleting_the_selected_recipe_leaves_nothing_selected()
    {
        await using var pair = RecipePair.Start();
        pair.Store.Add("PROD", "ETCH-7", Body);

        await pair.OpenAsync();

        await pair.Host.SelectAsync("PROD", "ETCH-7", RecipePair.Token);

        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            await pair.Host.DeleteAsync("PROD", "ETCH-7", RecipePair.Token));

        // Because a host reading Selected afterwards would otherwise be told the machine is set up
        // to run something it no longer has.
        Assert.Null(pair.Store.Selected);
    }

    [Fact(Timeout = 15_000)]
    public async Task Deleting_a_recipe_twice_is_refused_the_second_time()
    {
        await using var pair = RecipePair.Start();
        pair.Store.Add("PROD", "ETCH-7", Body);

        await pair.OpenAsync();

        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            await pair.Host.DeleteAsync("PROD", "ETCH-7", RecipePair.Token));

        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            await pair.Host.DeleteAsync("PROD", "ETCH-7", RecipePair.Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_abort_forgets_the_grant_and_keeps_what_is_stored()
    {
        await using var pair = RecipePair.Start();
        pair.Store.Add("PROD", "ETCH-7", Body);

        await pair.OpenAsync();

        await pair.Host.RequestDownloadAsync(
            new RecipeDownloadRequest { Namespace = "PROD", Id = "ETCH-7", Length = 4 },
            RecipePair.Token);

        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            await pair.Host.AbortAsync("PROD", "ETCH-7", RecipePair.Token));

        // Aborting is not deleting: S15F13 deletes a recipe and S15F17 deletes a namespace, and an
        // abort that did either would be doing their job.
        Assert.Equal(0, pair.Store.GrantedCount);
        Assert.NotNull(pair.Store.Find("PROD", "ETCH-7"));

        // And the transfer it forgot can no longer be completed.
        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            await pair.Host.SendAsync("PROD", "ETCH-7", new byte[4], RecipePair.Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_abort_with_nothing_in_flight_is_refused()
    {
        await using var pair = RecipePair.Start();
        await pair.OpenAsync();

        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            await pair.Host.AbortAsync("PROD", "ETCH-7", RecipePair.Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task The_host_sends_every_primary_the_equipment_declares()
    {
        await using var pair = RecipePair.Start();
        pair.Store.Add("PROD", "ETCH-7", Body);

        await pair.OpenAsync();

        await pair.Host.ListNamespacesAsync(RecipePair.Token);
        await pair.Host.CreateNamespaceAsync("DEV", RecipePair.Token);
        await pair.Host.RequestDownloadAsync(
            new RecipeDownloadRequest { Namespace = "DEV", Id = "NEW", Length = (uint)Body.Length },
            RecipePair.Token);
        await pair.Host.SendAsync("DEV", "NEW", Body, RecipePair.Token);
        await pair.Host.UploadAsync("PROD", "ETCH-7", RecipePair.Token);
        await pair.Host.SelectAsync("PROD", "ETCH-7", RecipePair.Token);
        await pair.Host.AbortAsync("PROD", "ETCH-7", RecipePair.Token);
        await pair.Host.DeleteAsync("PROD", "ETCH-7", RecipePair.Token);

        // The four that carry an undefined name, sent at a recipe that is now gone - the point
        // here is which function went out, and a refusal goes out over the same primary.
        await pair.Host.RenameAsync("PROD", "ETCH-7", "ETCH-8", RecipePair.Token);
        await pair.Host.CopyAsync("PROD", "ETCH-7", "PROD", "ETCH-9", RecipePair.Token);
        await pair.Host.LockAsync("PROD", "ETCH-7", RecipePair.Token);
        await pair.Host.UnlockAsync(
            "PROD",
            "ETCH-7",
            RecipeLockToken.FromText("LOCK-1"),
            RecipePair.Token);

        // The read-back, which is the one row here whose reply carries no acknowledgement at all.
        await pair.Host.RequestCurrentRecipeAsync("PROD", RecipePair.Token);

        // The attribute pair, whose own behaviour is driven in RecipeAttributeTests: here it is only
        // that nothing the equipment declares is unreachable from a host using this library.
        await pair.Host.SetAttributeAsync("PROD", "ETCH-7", "OWNER", SecsItem.A("days"), RecipePair.Token);
        await pair.Host.RequestAttributeAsync("PROD", "ETCH-7", "OWNER", RecipePair.Token);
        await pair.Host.RequestDirectoryAsync("PROD", RecipePair.Token);

        // The two the producer-and-reader re-read let in. Both are sent at a recipe that is gone,
        // for the reason the four above are: what is asserted here is which function went out.
        await pair.Host.SetOwnerAsync("PROD", "ETCH-7", SecsItem.A("mes-7"), RecipePair.Token);
        await pair.Host.RequestNamespaceAttributeAsync("PROD", "DESCRIPTION", RecipePair.Token);

        // And the two flags, read off the fifteen BOOLEANs the reference defines.
        await pair.Host.RequestExistenceAsync("PROD", "ETCH-7", RecipePair.Token);
        await pair.Host.SetAutoSelectAsync("PROD", "ETCH-7", automatic: true, RecipePair.Token);

        // And the validate, whose verdict is the machine's own: this store has no validator, so it
        // answers not confirmed, and what is asserted here is that it was asked.
        await pair.Host.ValidateAsync("PROD", "ETCH-7", RecipePair.Token);

        // And the namespace space, which this store keeps no account of - no capacity was given -
        // so the reply is empty, and what is asserted here is that it was asked.
        await pair.Host.RequestSpaceAsync("PROD", RecipePair.Token);

        // And stream 20's download, the one that sets a version - sent into DEV, which is still
        // there, so the grant and the send both go out.
        await pair.Host.DownloadAsync("DEV", "VERSIONED", RecipeVersion.FromText("2.0.1"), Body, RecipePair.Token);

        // And stream 20's lock rows, which went in on RCPLOCK read as a BOOLEAN: the directory
        // with a lock column, the lock that names an owner, and the status that reads both back.
        await pair.Host.RequestDirectoryWithLocksAsync("DEV", RecipePair.Token);
        await pair.Host.LockAsync("DEV", "VERSIONED", SecsItem.A("mes-7"), RecipePair.Token);
        await pair.Host.RequestLockStatusAsync("DEV", "VERSIONED", RecipePair.Token);

        // And stream 20's upload by version, which went in when its reason was found to refuse
        // S20F9 as well: the version named is the one the download above set, so it answers.
        await pair.Host.UploadAsync("DEV", "VERSIONED", RecipeVersion.FromText("2.0.1"), RecipePair.Token);

        // And stream 20's rename that moves, which went in when its reason was found to refuse
        // S15F19 and S15F21 as well. Sent at the recipe the lock above holds, so it is refused -
        // and what is asserted here is which function went out.
        await pair.Host.MoveAsync("DEV", "VERSIONED", "DEV", "MOVED", RecipePair.Token);

        // And stream 19's directory, the first row of that stream served here, which went in when
        // its time per recipe was found to be an addition no served row reports.
        await pair.Host.RequestDirectoryWithTimesAsync("DEV", RecipePair.Token);

        await pair.Host.DeleteNamespaceAsync("PROD", RecipePair.Token);

        // "Every" asserted rather than claimed: thirty primaries declared, every one of them
        // sent, and the host half declares none of its own.
        Assert.Equal(
            [.. RecipeEquipment.HandledMessages.Order()],
            pair.Asked.Distinct().Order());
    }

    [Fact(Timeout = 15_000)]
    public void The_equipment_declares_twenty_three_of_stream_15s_pairs_seven_of_stream_20s_and_one_of_stream_19s()
    {
        Assert.Equal(31, RecipeEquipment.HandledMessages.Count);

        // Nine whose primary and reply are made entirely of defined items and fourteen that each
        // carry a name the reference never defines - and each of those fourteen is here for where
        // the name sits, which is the whole of this package's reasoning. Three extend a defined
        // name two positions earlier in the same body (the rename and the copy); two are a token
        // this end mints and reads back (the lock and the unlock); four are values a SECS-II item
        // carries the format of (the attribute pair, the namespace attribute and the owner);
        // RCPVER is a label carried untouched (the current recipe and the directory, whose nesting
        // is S7F36's); and two are FLAGS, read as BOOLEANs off the fifteen the reference defines -
        // the existence question and the auto-select. The thirteenth is the validate, whose VALACK
        // reads the same byte off its defined anagram VLAACK at S2F46 and off the tabled *ACK
        // family, and whose rules are the machine's own. The fourteenth is the namespace space,
        // whose two figures are RMSPACE's U4 in LENGTH's unit - the figure a host compares them
        // with - and which both stores make true by reserving every grant against them. The
        // figures are measured in SecsCatalogStream15Tests.
        Assert.Equal<byte[]>(
            [1, 3, 5, 7, 9, 13, 15, 17, 19, 21, 23, 25, 27, 29, 31, 35, 37, 39, 41, 43, 49, 51, 53],
            [.. RecipeEquipment.HandledMessages.Where(pair => pair.Stream == 15).Select(pair => pair.Function)]);

        // And seven of stream 20's seventeen. The grant and the send of the only download in the
        // reference that sets a version beside a body and names a defined namespace - nothing of
        // stream 19, whose one such row is S19F7 and names its namespace with an undefined RCPNS.
        // The upload by version, refused because S20F14 does not echo the version, which S20F10
        // does not either: the store binds the version at both. The rename that moves, refused
        // because RMACK cannot say how far a refused move got - which S15F20 and S15F22 cannot
        // either, and the store moves in one step or not at all. And the three lock rows, which
        // turned on RCPLOCK: a flag, so a BOOLEAN off the RCP family, which is what made S20F21's
        // owner and S20F3's column additions a host can read. S20F23, the unlock, is S15F25 item
        // for item and stays out.
        Assert.Equal<(byte, byte)[]>(
            [(20, 3), (20, 9), (20, 11), (20, 13), (20, 15), (20, 21), (20, 25)],
            [.. RecipeEquipment.HandledMessages.Where(pair => pair.Stream == 20)]);

        // And one of stream 19's ten: the directory, whose S19F4 carries a TIME per recipe that
        // S15F4 does not. RCPNS stands where RCPSPEC does and RCPREV where RCPVER does, so the
        // only new thing on the wire is the time - which is why the row is here and the other
        // nine are not: six are rows this package answers under another number, one carries a
        // checksum nothing defines, and two turn on a recipe state nothing defines.
        Assert.Equal<(byte, byte)[]>(
            [(19, 3)],
            [.. RecipeEquipment.HandledMessages.Where(pair => pair.Stream == 19)]);

        // And the host declares nothing at all, because stream 15 runs one way.
        Assert.Empty(RecipeHost.HandledMessages);
    }

    [Fact(Timeout = 15_000)]
    public void The_acknowledgement_is_quoted_rather_than_inferred()
    {
        // Three members, and the third is honest here where ItemAcknowledgement's absence of one
        // was honest there: RMACK has a table, and that table names a reserved range, so a code
        // this library cannot interpret is a distinction the source makes.
        Assert.Equal(3, Enum.GetValues<RecipeAcknowledgement>().Length);
        Assert.Equal(0, (byte)RecipeAcknowledgement.Accepted);
        Assert.Equal(1, (byte)RecipeAcknowledgement.Rejected);

        // Two, because that is where the reserved range starts - not an arbitrary sentinel.
        Assert.Equal(2, (byte)RecipeAcknowledgement.Other);
    }

    [Fact(Timeout = 15_000)]
    public void A_recipe_describes_itself_for_a_log()
    {
        Assert.Equal(
            "PROD/ETCH-7 (35 bytes)",
            new Recipe { Namespace = "PROD", Id = "ETCH-7", Body = Body }.ToString());

        // "bytes" is honest here, unlike in stream 21's Item: PPBODY is a B, so the body has a
        // byte count the reference accounts for.
        Assert.True(new Recipe { Namespace = "PROD", Id = "ETCH-7" }.IsEmpty);
    }

    [Fact(Timeout = 15_000)]
    public void A_download_request_describes_itself_for_a_log()
    {
        Assert.Equal(
            "PROD/ETCH-7, 35 bytes declared",
            new RecipeDownloadRequest { Namespace = "PROD", Id = "ETCH-7", Length = 35 }.ToString());
    }
}
