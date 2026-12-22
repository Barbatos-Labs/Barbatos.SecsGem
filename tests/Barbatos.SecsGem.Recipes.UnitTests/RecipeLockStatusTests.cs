// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers;
using System.Text;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Recipes.UnitTests;

/// <summary>
/// Stream 20's three lock rows - the lock status S20F25, the owned lock S20F21 and the directory
/// with a lock column S20F3 - driven end to end.
/// </summary>
/// <remarks>
/// <para>
/// <strong>All three turned on one item, <c>RCPLOCK</c></strong>, which the reference never
/// defines. S20F25 was refused because a lock state nobody defines cannot tell locked from
/// unlocked - the sentence <c>RCPEXIST</c> and <c>AUTOSEL</c> were refused on until the reference's
/// fifteen <c>BOOLEAN</c>s were counted, every one a yes-or-no flag and three of them the RCP
/// family's own. A lock state is a flag, so it is a <c>BOOLEAN</c> off that family.
/// </para>
/// <para>
/// The other two had been filed as duplicates of S15F23 and S15F3, each because what it added was
/// read back only by a row refused itself. With S20F25 served, both additions are columns a host
/// can read, and an addition a host can read means the stream 15 row does <em>less</em>. S20F23,
/// the unlock, is S15F25 item for item and stays out - a lock taken here is released there, which
/// <see cref="The_token_the_status_hands_back_releases_a_lock_whose_token_was_lost"/> drives.
/// </para>
/// </remarks>
public sealed class RecipeLockStatusTests
{
    private static readonly byte[] Body = Encoding.ASCII.GetBytes("STEP 1: pump down\n");

    private static CancellationToken Token => RecipePair.Token;

    // -------------------------------------------------------------- the status

    [Fact(Timeout = 15_000)]
    public async Task A_lock_taken_with_an_owner_reports_that_owner_and_the_token_it_was_taken_with()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ETCH-7", Body);

        await pair.OpenAsync();

        var (acknowledgement, token) = await pair.Host.LockAsync("PROD", "ETCH-7", SecsItem.A("mes-7"), Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, acknowledgement);
        Assert.NotNull(token);
        Assert.Equal(1, pair.Store.LockedCount);

        var status = await pair.Host.RequestLockStatusAsync("PROD", "ETCH-7", Token);

        Assert.NotNull(status);
        Assert.True(status!.IsLocked);
        Assert.Equal("mes-7", status.Owner!.GetString());
        Assert.True(token!.Matches(status.Token));

        // The same lock S15F23 takes, under the same rules: a locked recipe is not deleted.
        Assert.Equal(RecipeAcknowledgement.Rejected, await pair.Host.DeleteAsync("PROD", "ETCH-7", Token));

        // Released at S15F25, because S20F23 is that row item for item and is not served.
        Assert.Equal(RecipeAcknowledgement.Accepted, await pair.Host.UnlockAsync("PROD", "ETCH-7", token, Token));

        var after = await pair.Host.RequestLockStatusAsync("PROD", "ETCH-7", Token);

        Assert.False(after!.IsLocked);
        Assert.Null(after.Owner);
        Assert.Null(after.Token);

        status.Owner.Dispose();
    }

    [Fact(Timeout = 15_000)]
    public async Task A_lock_taken_at_S15F23_is_locked_and_names_nobody()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ETCH-7", Body);

        await pair.OpenAsync();

        var (_, token) = await pair.Host.LockAsync("PROD", "ETCH-7", Token);
        var status = await pair.Host.RequestLockStatusAsync("PROD", "ETCH-7", Token);

        Assert.True(status!.IsLocked);
        Assert.Null(status.Owner);
        Assert.True(token!.Matches(status.Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task The_token_the_status_hands_back_releases_a_lock_whose_token_was_lost()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ETCH-7", Body);

        await pair.OpenAsync();

        // The host takes a lock and forgets the token - a restart is enough. Stream 15 has no row
        // that asks which recipes are locked, so this used to be a recipe locked until somebody
        // walked over to the machine.
        _ = await pair.Host.LockAsync("PROD", "ETCH-7", SecsItem.A("mes-7"), Token);

        var status = await pair.Host.RequestLockStatusAsync("PROD", "ETCH-7", Token);

        Assert.Equal("mes-7", status!.Owner!.GetString());

        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            await pair.Host.UnlockAsync("PROD", "ETCH-7", status.Token!, Token));

        Assert.False(pair.Store.IsLocked("PROD", "ETCH-7"));

        status.Owner.Dispose();
    }

    [Fact(Timeout = 15_000)]
    public async Task A_recipe_that_is_not_there_is_an_empty_body_and_one_that_is_not_locked_is_false()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ETCH-7", Body);

        await pair.OpenAsync();

        Assert.Null(await pair.Host.RequestLockStatusAsync("PROD", "NOBODY", Token));

        Assert.Contains(
            pair.EquipmentLog.From(LogLevel.Warning),
            line => line.Contains("S20F25 asked about PROD/NOBODY", StringComparison.Ordinal));

        // Read off the wire, because the host reads both of these through one method and the
        // difference is the point: no acknowledgement item, so "no such recipe" is the zero-length
        // body, and a recipe that is there and not locked is three items and a false.
        using var missing = await pair.HostLink.SendAsync(
            new SecsMessage(20, 25, replyExpected: true) { Item = Name("PROD", "NOBODY") },
            Token);

        Assert.True(missing.Item is { IsList: true, Count: 0 });

        using var unlocked = await pair.HostLink.SendAsync(
            new SecsMessage(20, 25, replyExpected: true) { Item = Name("PROD", "ETCH-7") },
            Token);

        Assert.Equal(20, unlocked.S);
        Assert.Equal(26, unlocked.F);
        Assert.Equal(3, unlocked.Item!.Count);
        Assert.Equal(SecsFormat.Boolean, unlocked.Item.Items[0].Format);
        Assert.False(unlocked.Item.Items[0].GetSpan<bool>()[0]);
        Assert.True(unlocked.Item.Items[1] is { IsList: true, Count: 0 });
        Assert.True(unlocked.Item.Items[2] is { IsList: true, Count: 0 });
    }

    [Fact(Timeout = 15_000)]
    public async Task The_lock_state_goes_out_as_a_boolean_with_the_owner_and_the_token_beside_it()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ETCH-7", Body);

        await pair.OpenAsync();

        var (_, token) = await pair.Host.LockAsync("PROD", "ETCH-7", SecsItem.A("mes-7"), Token);

        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(20, 25, replyExpected: true) { Item = Name("PROD", "ETCH-7") },
            Token);

        // RCPLOCK, OWNERID, LOCKID - flat, three items, the order the reference records.
        Assert.Equal(3, reply.Item!.Count);
        Assert.Equal(SecsFormat.Boolean, reply.Item.Items[0].Format);
        Assert.True(reply.Item.Items[0].GetSpan<bool>()[0]);
        Assert.Equal("mes-7", reply.Item.Items[1].GetString());
        Assert.True(token!.Matches(RecipeLockToken.From(reply.Item.Items[2])));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_lock_state_that_is_not_a_boolean_is_not_read_as_one()
    {
        // A machine of somebody else's that sent the flag as a U1. The row's whole content is the
        // lock state, and reading a 1 as "locked" would be choosing a meaning for a number - the
        // thing a BOOLEAN read off the family is there to avoid.
        await using var pair = RecipePair.Start(answerEquipment: _ => new SecsMessage(20, 26, replyExpected: false)
        {
            Item = SecsItem.L(
                SecsItem.U1(1).Named("RCPLOCK"),
                SecsItem.A("mes-7").Named("OWNERID"),
                SecsItem.A("LOCK-1").Named("LOCKID")),
        });

        await pair.OpenAsync();

        // Nor is it a recipe the machine does not have, which is what null says.
        var thrown = await Assert.ThrowsAsync<SecsException>(
            async () => await pair.Host.RequestLockStatusAsync("PROD", "ETCH-7", Token));

        Assert.Contains("RCPLOCK", thrown.Message, StringComparison.Ordinal);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_store_that_says_a_recipe_is_unlocked_and_hands_back_a_token_does_not_put_it_on_the_wire()
    {
        await using var pair = RecipePair.Start(store: new LeakyStatusStore());

        await pair.OpenAsync();

        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(20, 25, replyExpected: true) { Item = Name("PROD", "ETCH-7") },
            Token);

        // Read off the wire, as S15F24's refusal is: the owner and the token go out only with a
        // lock, the way S15F24's token goes out only with an acceptance.
        Assert.False(reply.Item!.Items[0].GetSpan<bool>()[0]);
        Assert.True(reply.Item.Items[1] is { IsList: true, Count: 0 });
        Assert.True(reply.Item.Items[2] is { IsList: true, Count: 0 });
    }

    // -------------------------------------------------------------- the owned lock

    [Fact(Timeout = 15_000)]
    public async Task An_owned_lock_is_refused_for_a_missing_recipe_and_for_one_already_locked()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ETCH-7", Body);

        await pair.OpenAsync();

        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            (await pair.Host.LockAsync("PROD", "NOBODY", SecsItem.A("mes-7"), Token)).Acknowledgement);

        Assert.Equal(
            RecipeAcknowledgement.Accepted,
            (await pair.Host.LockAsync("PROD", "ETCH-7", SecsItem.A("mes-7"), Token)).Acknowledgement);

        // A second owner is refused and the first one stands: an acceptance would tell this asker
        // it had just taken a lock somebody else holds.
        var (second, token) = await pair.Host.LockAsync("PROD", "ETCH-7", SecsItem.A("mes-8"), Token);

        Assert.Equal(RecipeAcknowledgement.Rejected, second);
        Assert.Null(token);

        // And an anonymous lock on top of it too.
        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            (await pair.Host.LockAsync("PROD", "ETCH-7", Token)).Acknowledgement);

        var status = await pair.Host.RequestLockStatusAsync("PROD", "ETCH-7", Token);

        Assert.Equal("mes-7", status!.Owner!.GetString());
        Assert.Equal(1, pair.Store.LockedCount);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_owner_is_whatever_item_the_host_sent()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ETCH-7", Body);
        pair.Store.Add("PROD", "ETCH-8", Body);

        await pair.OpenAsync();

        // OWNERID is undefined and this library picks no reading of it: text goes in as text and
        // a list goes in as a list, because a host writes it and only a host reads it back.
        await pair.Host.LockAsync("PROD", "ETCH-7", SecsItem.A("mes-7"), Token);
        await pair.Host.LockAsync("PROD", "ETCH-8", SecsItem.L(SecsItem.A("mes"), SecsItem.U4(7)), Token);

        var text = await pair.Host.RequestLockStatusAsync("PROD", "ETCH-7", Token);
        var list = await pair.Host.RequestLockStatusAsync("PROD", "ETCH-8", Token);

        Assert.Equal(SecsFormat.ASCII, text!.Owner!.Format);
        Assert.Equal(SecsFormat.List, list!.Owner!.Format);
        Assert.Equal(2, list.Owner.Count);
        Assert.Equal(7u, list.Owner.Items[1].FirstValueOrDefault<uint>());
    }

    [Fact(Timeout = 15_000)]
    public async Task The_owned_lock_reply_is_S15F24s_body_under_stream_20s_spelling()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ETCH-7", Body);

        await pair.OpenAsync();

        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(20, 21, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("PROD"), SecsItem.A("ETCH-7"), SecsItem.A("mes-7")),
            },
            Token);

        // A code and then the token, S15F24's two items. The spelling - LOCKID for RCPLOCKID - is
        // a label on this end's item and never crosses the wire: a SECS-II body is positional.
        Assert.Equal(20, reply.S);
        Assert.Equal(22, reply.F);
        Assert.Equal(2, reply.Item!.Count);
        Assert.Equal(0, reply.Item.Items[0].FirstValueOrDefault<byte>());
        Assert.Equal("LOCK-1", reply.Item.Items[1].GetString());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_store_that_refuses_an_owned_lock_and_mints_a_token_anyway_does_not_put_it_on_the_wire()
    {
        await using var pair = RecipePair.Start(store: new ContraryOwnedStore());

        await pair.OpenAsync();

        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(20, 21, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("PROD"), SecsItem.A("ETCH-7"), SecsItem.A("mes-7")),
            },
            Token);

        Assert.Equal(1, reply.Item!.Items[0].FirstValueOrDefault<byte>());
        Assert.True(reply.Item.Items[1] is { IsList: true, Count: 0 });
    }

    [Fact(Timeout = 15_000)]
    public async Task A_store_that_accepts_an_owned_lock_and_mints_no_token_is_logged_at_both_ends()
    {
        await using var pair = RecipePair.Start(store: new AgreeableOwnedStore());

        await pair.OpenAsync();

        var (acknowledgement, token) = await pair.Host.LockAsync("PROD", "ETCH-7", SecsItem.A("mes-7"), Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, acknowledgement);
        Assert.Null(token);

        Assert.Contains(
            pair.EquipmentLog.From(LogLevel.Warning),
            line => line.Contains("accepted S20F21", StringComparison.Ordinal)
                && line.Contains("minted no token", StringComparison.Ordinal));

        Assert.Contains(
            pair.HostLog.From(LogLevel.Warning),
            line => line.Contains("no LOCKID", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_owned_lock_reply_with_no_acknowledgement_throws()
    {
        await using var pair = RecipePair.Start(answerEquipment: _ => new SecsMessage(20, 22, replyExpected: false)
        {
            Item = SecsItem.L(SecsItem.B().Named("RMACK")),
        });

        await pair.OpenAsync();

        var thrown = await Assert.ThrowsAsync<SecsException>(
            async () => await pair.Host.LockAsync("PROD", "ETCH-7", SecsItem.A("mes-7"), Token));

        Assert.Contains("S20F22", thrown.Message, StringComparison.Ordinal);
    }

    // -------------------------------------------------------------- whose item it is

    [Fact(Timeout = 20_000)]
    public async Task An_owner_larger_than_the_codecs_pool_threshold_survives_the_message_it_came_in()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ONE", Body);
        pair.Store.Add("PROD", "TWO", Body);

        await pair.OpenAsync();

        // A B[n] over the pooling threshold, because text cannot fail this - and it arrives at the
        // machine through the codec, which is what makes the arriving item a pooled one. Two of
        // them, because one hides in the returning thread's own slot of the pool.
        using (var one = SecsItem.B(Filled(0xA1)))
        using (var two = SecsItem.B(Filled(0xB2)))
        {
            await pair.Host.LockAsync("PROD", "ONE", one, Token);
            await pair.Host.LockAsync("PROD", "TWO", two, Token);
        }

        Churn();

        var first = await pair.Store.GetLockStatusAsync("PROD", "ONE", Token);
        var second = await pair.Store.GetLockStatusAsync("PROD", "TWO", Token);

        Assert.Equal(4096, first!.Owner!.Count);
        Assert.All(first.Owner.GetSpan<byte>().ToArray(), b => Assert.Equal(0xA1, b));
        Assert.All(second!.Owner!.GetSpan<byte>().ToArray(), b => Assert.Equal(0xB2, b));
    }

    [Fact(Timeout = 20_000)]
    public async Task An_owner_the_status_reply_carried_is_still_the_stores_afterwards()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ONE", Body);
        pair.Store.Add("PROD", "TWO", Body);

        await pair.OpenAsync();

        using (var one = SecsItem.B(Filled(0xC3)))
        using (var two = SecsItem.B(Filled(0xD4)))
        {
            await pair.Host.LockAsync("PROD", "ONE", one, Token);
            await pair.Host.LockAsync("PROD", "TWO", two, Token);
        }

        // The in-memory store holds the ITEM, so a reply that took it straight onto the wire would
        // hand the store's buffer back to the pool with the message - and the next exchange would
        // rent it and write its own frame into it. Two status replies, then a churn.
        using ((await pair.Host.RequestLockStatusAsync("PROD", "ONE", Token))!.Owner)
        using ((await pair.Host.RequestLockStatusAsync("PROD", "TWO", Token))!.Owner)
        {
        }

        Churn();

        var first = await pair.Store.GetLockStatusAsync("PROD", "ONE", Token);
        var second = await pair.Store.GetLockStatusAsync("PROD", "TWO", Token);

        Assert.All(first!.Owner!.GetSpan<byte>().ToArray(), b => Assert.Equal(0xC3, b));
        Assert.All(second!.Owner!.GetSpan<byte>().ToArray(), b => Assert.Equal(0xD4, b));
    }

    [Fact(Timeout = 20_000)]
    public async Task An_owner_the_host_reads_outlives_the_reply_it_came_in()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ONE", Body);
        pair.Store.Add("PROD", "TWO", Body);

        await pair.OpenAsync();

        using (var one = SecsItem.B(Filled(0xE5)))
        using (var two = SecsItem.B(Filled(0xF6)))
        {
            await pair.Host.LockAsync("PROD", "ONE", one, Token);
            await pair.Host.LockAsync("PROD", "TWO", two, Token);
        }

        // RecipeHost disposes the reply before it returns, so an owner handed back borrowed would
        // already be in the pool by the time the caller saw it.
        var first = await pair.Host.RequestLockStatusAsync("PROD", "ONE", Token);
        var second = await pair.Host.RequestLockStatusAsync("PROD", "TWO", Token);

        Churn();

        Assert.All(first!.Owner!.GetSpan<byte>().ToArray(), b => Assert.Equal(0xE5, b));
        Assert.All(second!.Owner!.GetSpan<byte>().ToArray(), b => Assert.Equal(0xF6, b));

        first.Owner.Dispose();
        second.Owner.Dispose();
    }

    // -------------------------------------------------------------- the directory

    [Fact(Timeout = 15_000)]
    public async Task The_stream_20_directory_is_the_stream_15_directory_with_a_lock_column()
    {
        await using var pair = RecipePair.Start();

        pair.Store.Add("PROD", "ETCH-7", Body);
        pair.Store.Add("PROD", "ETCH-8", Body);
        pair.Store.SetVersion("PROD", "ETCH-8", RecipeVersion.FromText("2.0.1"));

        await pair.OpenAsync();

        await pair.Host.LockAsync("PROD", "ETCH-8", SecsItem.A("mes-7"), Token);

        var locked = await pair.Host.RequestDirectoryWithLocksAsync("PROD", Token);

        Assert.Equal(["ETCH-7", "ETCH-8"], locked.Select(entry => entry.Id));
        Assert.Equal([false, true], locked.Select(entry => entry.IsLocked));
        Assert.Equal("2.0.1", locked[1].Version?.ToString());
        Assert.Equal((uint)Body.Length, locked[1].Length);

        // Stream 15's has no such column, so its entries say nothing about a lock.
        var plain = await pair.Host.RequestDirectoryAsync("PROD", Token);

        Assert.All(plain, entry => Assert.Null(entry.IsLocked));

        // And on the wire: five items an entry where S15F4 has four, RCPLOCK fourth and a BOOLEAN.
        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(20, 3, replyExpected: true) { Item = SecsItem.A("PROD") },
            Token);

        Assert.Equal(20, reply.S);
        Assert.Equal(4, reply.F);

        var row = reply.Item!.Items[1];

        Assert.Equal(5, row.Count);
        Assert.Equal(SecsFormat.Boolean, row.Items[3].Format);
        Assert.True(row.Items[3].GetSpan<bool>()[0]);
        Assert.True(row.Items[4].IsList);

        using var fifteen = await pair.HostLink.SendAsync(
            new SecsMessage(15, 3, replyExpected: true) { Item = SecsItem.A("PROD") },
            Token);

        Assert.Equal(4, fifteen.Item!.Items[1].Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_store_that_does_not_say_whether_a_recipe_is_locked_sends_a_zero_length_flag()
    {
        await using var pair = RecipePair.Start(store: new SilentDirectoryStore());

        await pair.OpenAsync();

        var entries = await pair.Host.RequestDirectoryWithLocksAsync("PROD", Token);

        // Not false: a flag nobody set is a machine that did not say.
        Assert.Null(Assert.Single(entries).IsLocked);
        Assert.Equal("ETCH-7", entries[0].Id);

        Assert.Contains(
            pair.EquipmentLog.From(LogLevel.Warning),
            line => line.Contains("said nothing about the lock on 1 recipe(s)", StringComparison.Ordinal));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_lock_column_in_some_other_format_is_not_read_as_a_lock()
    {
        await using var pair = RecipePair.Start(answerEquipment: _ => new SecsMessage(20, 4, replyExpected: false)
        {
            Item = SecsItem.L(
                SecsItem.L(
                    SecsItem.A("ETCH-7"),
                    SecsItem.L(),
                    SecsItem.U4(18),
                    SecsItem.U1(1),
                    SecsItem.L(SecsItem.L(SecsItem.A("DAYS"), SecsItem.A("3"))))),
        });

        await pair.OpenAsync();

        var entry = Assert.Single(await pair.Host.RequestDirectoryWithLocksAsync("PROD", Token));

        // The lock column is unread and the attributes are still where S20F4 puts them, fifth.
        Assert.Null(entry.IsLocked);
        Assert.Equal(18u, entry.Length);
        Assert.Equal("DAYS", Assert.Single(entry.Attributes).Name);
    }

    // -------------------------------------------------------------- stores that predate the rows

    [Fact(Timeout = 15_000)]
    public async Task A_store_written_before_these_rows_refuses_the_owned_lock_and_reports_no_status()
    {
        await using var pair = RecipePair.Start(store: new MinimalStore());

        await pair.OpenAsync();

        // The two new members are defaults on the interface, so a store written before this
        // chapter compiles and answers: the owned lock refuses with S20F22's one refusal code,
        // and the status is the zero-length body S20F26 says no with.
        Assert.Equal(
            RecipeAcknowledgement.Rejected,
            (await pair.Host.LockAsync("PROD", "ETCH-7", SecsItem.A("mes-7"), Token)).Acknowledgement);

        Assert.Null(await pair.Host.RequestLockStatusAsync("PROD", "ETCH-7", Token));
        Assert.Empty(await pair.Host.RequestDirectoryWithLocksAsync("PROD", Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_body_none_of_the_three_can_read_is_answered_the_way_each_reply_allows()
    {
        await using var pair = RecipePair.Start();

        await pair.OpenAsync();

        // S20F22 has an RMACK, so it refuses - with no token.
        using var lockReply = await pair.HostLink.SendAsync(
            new SecsMessage(20, 21, replyExpected: true) { Item = SecsItem.A("not a list") },
            Token);

        Assert.Equal((byte)RecipeAcknowledgement.Rejected, lockReply.Item!.Items[0].FirstValueOrDefault<byte>());
        Assert.True(lockReply.Item.Items[1] is { IsList: true, Count: 0 });

        // S20F26 and S20F4 have none, so each is the zero-length body.
        using var statusReply = await pair.HostLink.SendAsync(
            new SecsMessage(20, 25, replyExpected: true) { Item = SecsItem.A("not a list") },
            Token);

        Assert.True(statusReply.Item is { IsList: true, Count: 0 });

        using var directoryReply = await pair.HostLink.SendAsync(
            new SecsMessage(20, 3, replyExpected: true) { Item = SecsItem.L() },
            Token);

        Assert.True(directoryReply.Item is { IsList: true, Count: 0 });

        var warnings = pair.EquipmentLog.From(LogLevel.Warning);

        Assert.Contains(warnings, line => line.Contains("S20F21 arrived with a body", StringComparison.Ordinal));
        Assert.Contains(warnings, line => line.Contains("S20F25 arrived with a body", StringComparison.Ordinal));
        Assert.Contains(warnings, line => line.Contains("S20F3 arrived with a body", StringComparison.Ordinal));
    }

    // -------------------------------------------------------------- on a disk

    [Fact(Timeout = 15_000)]
    public async Task A_file_store_brings_a_lock_back_with_its_owner_and_lists_it_as_locked()
    {
        using var temporary = new TempDirectory();

        var store = new RecipeFileStore(temporary.Path);

        Assert.Equal(RecipeAcknowledgement.Accepted, await store.CreateNamespaceAsync("PROD", Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.RequestDownloadAsync(Request("PROD", "ETCH-7"), Token));
        Assert.Equal(RecipeAcknowledgement.Accepted, await store.SaveAsync("PROD", "ETCH-7", Body, Token));

        using var owner = SecsItem.A("mes-7");

        var (acknowledgement, token) = await store.LockAsync("PROD", "ETCH-7", owner, Token);

        Assert.Equal(RecipeAcknowledgement.Accepted, acknowledgement);

        // What a host told the machine comes back: the lock, and who took it.
        var reopened = new RecipeFileStore(temporary.Path);
        var status = await reopened.GetLockStatusAsync("PROD", "ETCH-7", Token);

        Assert.True(status!.IsLocked);
        Assert.Equal("mes-7", status.Owner!.GetString());
        Assert.True(token!.Matches(status.Token));
        Assert.True(Assert.Single((await reopened.ListRecipesAsync("PROD", Token))!).IsLocked);

        status.Owner.Dispose();

        // And the token from before the restart releases it, owner and all.
        Assert.Equal(RecipeAcknowledgement.Accepted, await reopened.UnlockAsync("PROD", "ETCH-7", token, Token));

        var third = new RecipeFileStore(temporary.Path);

        Assert.False((await third.GetLockStatusAsync("PROD", "ETCH-7", Token))!.IsLocked);
        Assert.False(Assert.Single((await third.ListRecipesAsync("PROD", Token))!).IsLocked);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_owner_left_behind_by_another_lock_is_never_attached_to_a_new_one()
    {
        using var temporary = new TempDirectory();

        var store = new RecipeFileStore(temporary.Path);

        await store.CreateNamespaceAsync("PROD", Token);
        await store.RequestDownloadAsync(Request("PROD", "ETCH-7"), Token);
        await store.SaveAsync("PROD", "ETCH-7", Body, Token);

        using var owner = SecsItem.A("mes-7");

        var (_, first) = await store.LockAsync("PROD", "ETCH-7", owner, Token);

        // Two files cannot be written in one step. Keep the owners file as it stood while that
        // lock was held, release the lock, take an anonymous one, and put the old owners file
        // back: the shape an interruption between the two writes can leave on a disk.
        var owners = Path.Combine(temporary.Path, RecipeFileStore.LockOwnersFile);
        var stale = await File.ReadAllBytesAsync(owners, Token);

        await store.UnlockAsync("PROD", "ETCH-7", first!, Token);

        var (_, second) = await store.LockAsync("PROD", "ETCH-7", Token);

        await File.WriteAllBytesAsync(owners, stale, Token);

        // The owner names the FIRST lock's token, so it attaches to nothing: an owner keyed by the
        // recipe alone would come back as the owner of a lock S20F21 never took.
        var reopened = new RecipeFileStore(temporary.Path);
        var status = await reopened.GetLockStatusAsync("PROD", "ETCH-7", Token);

        Assert.True(status!.IsLocked);
        Assert.True(second!.Matches(status.Token));
        Assert.Null(status.Owner);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_owner_left_behind_is_cleared_before_a_later_process_mints_its_token_again()
    {
        using var temporary = new TempDirectory();

        var store = new RecipeFileStore(temporary.Path);

        await store.CreateNamespaceAsync("PROD", Token);
        await store.RequestDownloadAsync(Request("PROD", "ETCH-7"), Token);
        await store.SaveAsync("PROD", "ETCH-7", Body, Token);

        using var owner = SecsItem.A("mes-7");

        var (_, first) = await store.LockAsync("PROD", "ETCH-7", owner, Token);

        // The shape a lock whose own write failed leaves: its owner on the disk, written first,
        // and no lock beside it.
        var owners = Path.Combine(temporary.Path, RecipeFileStore.LockOwnersFile);
        var stale = await File.ReadAllBytesAsync(owners, Token);

        await store.UnlockAsync("PROD", "ETCH-7", first!, Token);
        await File.WriteAllBytesAsync(owners, stale, Token);

        // A later process starts its counter again, so its first lock on this recipe is minted
        // with the very token that owner names - the premise, asserted rather than assumed.
        var later = new RecipeFileStore(temporary.Path);
        var (_, second) = await later.LockAsync("PROD", "ETCH-7", Token);

        Assert.True(first!.Matches(second));

        // An anonymous lock, so nobody named an owner - and the one on the disk must not come back
        // as if S20F21 had.
        var reopened = new RecipeFileStore(temporary.Path);
        var status = await reopened.GetLockStatusAsync("PROD", "ETCH-7", Token);

        Assert.True(status!.IsLocked);
        Assert.Null(status.Owner);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_directory_an_earlier_version_wrote_brings_its_locks_back_with_no_owner()
    {
        using var temporary = new TempDirectory();

        var store = new RecipeFileStore(temporary.Path);

        await store.CreateNamespaceAsync("PROD", Token);
        await store.RequestDownloadAsync(Request("PROD", "ETCH-7"), Token);
        await store.SaveAsync("PROD", "ETCH-7", Body, Token);

        var (_, token) = await store.LockAsync("PROD", "ETCH-7", Token);

        // An anonymous lock writes no owners file at all, which is the shape every directory an
        // earlier version of this library wrote is in.
        Assert.False(File.Exists(Path.Combine(temporary.Path, RecipeFileStore.LockOwnersFile)));

        var reopened = new RecipeFileStore(temporary.Path);
        var status = await reopened.GetLockStatusAsync("PROD", "ETCH-7", Token);

        Assert.True(status!.IsLocked);
        Assert.Null(status.Owner);
        Assert.True(token!.Matches(status.Token));
    }

    [Fact(Timeout = 15_000)]
    public async Task Forgetting_every_lock_forgets_their_owners_too()
    {
        using var temporary = new TempDirectory();

        var store = new RecipeFileStore(temporary.Path);

        await store.CreateNamespaceAsync("PROD", Token);
        await store.RequestDownloadAsync(Request("PROD", "ETCH-7"), Token);
        await store.SaveAsync("PROD", "ETCH-7", Body, Token);

        using var owner = SecsItem.A("mes-7");

        await store.LockAsync("PROD", "ETCH-7", owner, Token);

        Assert.Equal(1, await store.ForgetLocksAsync(Token));

        var reopened = new RecipeFileStore(temporary.Path);

        Assert.False((await reopened.GetLockStatusAsync("PROD", "ETCH-7", Token))!.IsLocked);

        // The owners file is rewritten with nothing in it - a file of entries with no entries is
        // no bytes - rather than left holding an owner no lock has. Harmless either way, because
        // an owner names its lock's token; tidy because a directory should say what is true.
        Assert.Equal(0, new FileInfo(Path.Combine(temporary.Path, RecipeFileStore.LockOwnersFile)).Length);
    }

    // -------------------------------------------------------------- for a log

    [Fact(Timeout = 15_000)]
    public void A_lock_status_describes_itself_for_a_log_without_the_token()
    {
        Assert.Equal("not locked", new RecipeLockStatus { IsLocked = false }.ToString());
        Assert.Equal("locked", new RecipeLockStatus { IsLocked = true, Token = RecipeLockToken.FromText("LOCK-1") }.ToString());

        using var owner = SecsItem.A("mes-7");

        Assert.Equal("locked by ASCII[5]", new RecipeLockStatus { IsLocked = true, Owner = owner }.ToString());

        Assert.Equal(
            "ETCH-7 (18 bytes, 0 attribute(s), locked)",
            new RecipeDirectoryEntry { Id = "ETCH-7", Length = 18, IsLocked = true }.ToString());

        Assert.Equal(
            "ETCH-7 (18 bytes, 0 attribute(s))",
            new RecipeDirectoryEntry { Id = "ETCH-7", Length = 18, IsLocked = false }.ToString());
    }

    // -------------------------------------------------------------- the pieces

    private static SecsItem Name(string recipeNamespace, string recipeId)
        => SecsItem.L(SecsItem.A(recipeNamespace).Named("RCPSPEC"), SecsItem.A(recipeId).Named("RCPID"));

    private static RecipeDownloadRequest Request(string recipeNamespace, string recipeId)
        => new() { Namespace = recipeNamespace, Id = recipeId, Length = (uint)Body.Length };

    private static byte[] Filled(byte value)
    {
        var bytes = new byte[4096];

        bytes.AsSpan().Fill(value);

        return bytes;
    }

    // Rents and returns enough buffers of the right size class to overwrite anything the codec
    // handed back, so a borrowed view shows as corruption rather than as a value that happens to
    // still be there.
    private static void Churn()
    {
        List<byte[]> rented = [];

        for (var i = 0; i < 64; i++)
        {
            var buffer = ArrayPool<byte>.Shared.Rent(4096);

            buffer.AsSpan().Fill((byte)'z');
            rented.Add(buffer);
        }

        foreach (var buffer in rented)
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>A store with only the members the interface has no default for.</summary>
    private class MinimalStore : IRecipeStore
    {
        public ValueTask<IReadOnlyList<string>> ListNamespacesAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<string>>(["PROD"]);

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

    /// <summary>Refuses an owned lock and mints a token anyway, which the equipment must not send.</summary>
    private sealed class ContraryOwnedStore : MinimalStore, IRecipeStore
    {
        public ValueTask<(RecipeAcknowledgement Acknowledgement, RecipeLockToken? Token)> LockAsync(
            string recipeNamespace,
            string recipeId,
            SecsItem owner,
            CancellationToken cancellationToken)
            => ValueTask.FromResult<(RecipeAcknowledgement, RecipeLockToken?)>(
                (RecipeAcknowledgement.Rejected, RecipeLockToken.FromText("LOCK-X")));
    }

    /// <summary>Accepts an owned lock and mints nothing, which the contract forbids.</summary>
    private sealed class AgreeableOwnedStore : MinimalStore, IRecipeStore
    {
        public ValueTask<(RecipeAcknowledgement Acknowledgement, RecipeLockToken? Token)> LockAsync(
            string recipeNamespace,
            string recipeId,
            SecsItem owner,
            CancellationToken cancellationToken)
            => ValueTask.FromResult<(RecipeAcknowledgement, RecipeLockToken?)>((RecipeAcknowledgement.Accepted, null));
    }

    /// <summary>Says a recipe is not locked and hands back an owner and a token anyway.</summary>
    private sealed class LeakyStatusStore : MinimalStore, IRecipeStore
    {
        public ValueTask<RecipeLockStatus?> GetLockStatusAsync(
            string recipeNamespace,
            string recipeId,
            CancellationToken cancellationToken)
            => ValueTask.FromResult<RecipeLockStatus?>(new RecipeLockStatus
            {
                IsLocked = false,
                Owner = SecsItem.A("mes-7"),
                Token = RecipeLockToken.FromText("LOCK-X"),
            });
    }

    /// <summary>Lists a recipe and says nothing about its lock.</summary>
    private sealed class SilentDirectoryStore : MinimalStore, IRecipeStore
    {
        public ValueTask<IReadOnlyList<RecipeDirectoryEntry>?> ListRecipesAsync(
            string recipeNamespace,
            CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<RecipeDirectoryEntry>?>(
                [new RecipeDirectoryEntry { Id = "ETCH-7", Length = (uint)Body.Length }]);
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
