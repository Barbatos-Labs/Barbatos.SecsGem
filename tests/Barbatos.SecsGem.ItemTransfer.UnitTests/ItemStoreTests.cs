// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ItemTransfer.UnitTests;

/// <summary>What the two stores have in common, asked of each.</summary>
public sealed class ItemStoreTests
{
    public static TheoryData<bool> Both => [false, true];

    [Theory]
    [MemberData(nameof(Both))]
    public async Task An_item_that_is_saved_is_listed_given_back_and_deleted(bool onDisk)
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var store = Make(onDisk, directory);

        Assert.True((await store.SaveAsync(Items.Of("B", "second"), token)).IsAccepted);
        Assert.True((await store.SaveAsync(Items.Of("A", "first", version: ""), token)).IsAccepted);

        var listing = await store.ListAsync(Items.Program, token);

        Assert.True(listing.IsAccepted);
        Assert.Equal([Items.Of("A", "first", version: "").Description, Items.Of("B", "second").Description], listing.Items);

        var found = await store.GetAsync(Items.Program, "B", token);

        Assert.True(found.IsAccepted);
        Assert.Equal("second", found.Item.Content.Text());
        Assert.Equal("2026122612000000", found.Item.Version);

        Assert.True((await store.DeleteAsync(Items.Program, ["A"], token)).IsAccepted);
        Assert.Equal("B", Assert.Single((await store.ListAsync(Items.Program, token)).Items).Id);
        Assert.Equal(ItemAcknowledgement.UnknownItem, (await store.GetAsync(Items.Program, "A", token)).Acknowledgement);
    }

    [Theory]
    [MemberData(nameof(Both))]
    public async Task The_same_name_again_replaces_the_item(bool onDisk)
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var store = Make(onDisk, directory);

        await store.SaveAsync(Items.Of("A", "old and long"), token);
        await store.SaveAsync(Items.Of("A", "new", version: "2"), token);

        Assert.Equal(Items.Of("A", "new", version: "2").Description, Assert.Single((await store.ListAsync(Items.Program, token)).Items));
        Assert.Equal("new", (await store.GetAsync(Items.Program, "A", token)).Item!.Content.Text());
    }

    [Theory]
    [MemberData(nameof(Both))]
    public async Task A_name_is_compared_letter_for_letter_and_belongs_to_its_type(bool onDisk)
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var store = Make(onDisk, directory);

        await Put(store, Items.Of("A", "program"));
        await Put(store, Items.Of("a", "another program"));
        await Put(store, Items.Of("A", "manual", Items.Manual));
        await Put(store, Items.Of("ONLY-A-MANUAL", "manual", Items.Manual));

        Assert.Equal("program", (await store.GetAsync(Items.Program, "A", token)).Item!.Content.Text());
        Assert.Equal("another program", (await store.GetAsync(Items.Program, "a", token)).Item!.Content.Text());
        Assert.Equal("manual", (await store.GetAsync(Items.Manual, "A", token)).Item!.Content.Text());
        Assert.Equal(["A", "a"], (await store.ListAsync(Items.Program, token)).Items.Select(static item => item.Id));

        Assert.True((await store.DeleteAsync(Items.Program, null, token)).IsAccepted);
        Assert.Empty((await store.ListAsync(Items.Program, token)).Items);
        Assert.Equal(2, (await store.ListAsync(Items.Manual, token)).Items.Count);
    }

    [Theory]
    [MemberData(nameof(Both))]
    public async Task A_type_nobody_gave_the_store_is_refused_everywhere(bool onDisk)
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var store = Make(onDisk, directory);
        var stranger = Items.Of("A", "x", type: Items.Program.ToLowerInvariant());

        Assert.Equal(Items.Types, await store.GetTypesAsync(token));
        Assert.Equal(ItemAcknowledgement.InvalidType, (await store.ListAsync(stranger.Type, token)).Acknowledgement);
        Assert.Equal(ItemAcknowledgement.InvalidType, (await store.InquireAsync(stranger.Description, token)).Acknowledgement);
        Assert.Equal(ItemAcknowledgement.InvalidType, (await store.SaveAsync(stranger, token)).Acknowledgement);
        Assert.Equal(ItemAcknowledgement.InvalidType, (await store.GetAsync(stranger.Type, "A", token)).Acknowledgement);
        Assert.Equal(ItemAcknowledgement.InvalidType, (await store.DeleteAsync(stranger.Type, null, token)).Acknowledgement);
    }

    [Theory]
    [MemberData(nameof(Both))]
    public async Task A_read_only_type_is_written_by_the_application_alone(bool onDisk)
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var store = Make(onDisk, directory);
        var manual = Items.Of("GEM.pdf", "manual", Items.Manual);

        Assert.Equal(ItemAcknowledgement.PermissionDenied, (await store.InquireAsync(manual.Description, token)).Acknowledgement);
        Assert.Equal(ItemAcknowledgement.PermissionDenied, (await store.SaveAsync(manual, token)).Acknowledgement);
        Assert.Empty((await store.ListAsync(Items.Manual, token)).Items);

        await Put(store, manual);

        Assert.Equal(ItemAcknowledgement.PermissionDenied, (await store.DeleteAsync(Items.Manual, null, token)).Acknowledgement);
        Assert.True((await store.GetAsync(Items.Manual, "GEM.pdf", token)).IsAccepted);
    }

    [Theory]
    [MemberData(nameof(Both))]
    public async Task There_is_a_limit_to_how_many_and_how_large(bool onDisk)
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var store = Make(onDisk, directory, maximumItems: 2, maximumLength: 5);

        Assert.Equal(ItemAcknowledgement.TooLarge, (await store.InquireAsync(Items.Of("A", "123456").Description, token)).Acknowledgement);
        Assert.Equal(ItemAcknowledgement.TooLarge, (await store.SaveAsync(Items.Of("A", "123456"), token)).Acknowledgement);
        Assert.True((await store.SaveAsync(Items.Of("A", "12345"), token)).IsAccepted);
        Assert.True((await store.SaveAsync(Items.Of("B", "1"), token)).IsAccepted);
        Assert.Equal(ItemAcknowledgement.TooManyItems, (await store.InquireAsync(Items.Of("C", "1").Description, token)).Acknowledgement);
        Assert.Equal(ItemAcknowledgement.TooManyItems, (await store.SaveAsync(Items.Of("C", "1"), token)).Acknowledgement);

        // One that is there already is no more than there were.
        Assert.True((await store.InquireAsync(Items.Of("A", "2").Description, token)).IsAccepted);
        Assert.True((await store.SaveAsync(Items.Of("A", "2"), token)).IsAccepted);
    }

    [Theory]
    [MemberData(nameof(Both))]
    public async Task A_delete_says_what_is_not_there_and_deletes_the_rest(bool onDisk)
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var store = Make(onDisk, directory);

        await Put(store, Items.Of("A", "1"));
        await Put(store, Items.Of("B", "2"));

        var deletion = await store.DeleteAsync(Items.Program, ["A", "GONE", "A"], token);

        Assert.False(deletion.IsAccepted);
        Assert.Equal(ItemAcknowledgement.UnknownItem, deletion.Acknowledgement);
        Assert.Equal("GONE", Assert.Single(deletion.Failures).Id);
        Assert.Equal("B", Assert.Single((await store.ListAsync(Items.Program, token)).Items).Id);

        // None is none. Only null is every one.
        Assert.True((await store.DeleteAsync(Items.Program, [], token)).IsAccepted);
        Assert.Single((await store.ListAsync(Items.Program, token)).Items);
    }

    [Fact]
    public void The_code_of_a_delete_is_the_one_its_failures_share()
    {
        var gone = new ItemFailure { Id = "A", Acknowledgement = ItemAcknowledgement.UnknownItem };
        var busy = new ItemFailure { Id = "B", Acknowledgement = ItemAcknowledgement.Busy };

        Assert.True(ItemDeletion.From([]).IsAccepted);
        Assert.Equal(ItemAcknowledgement.UnknownItem, ItemDeletion.From([gone, gone]).Acknowledgement);
        Assert.Equal(ItemAcknowledgement.Unspecified, ItemDeletion.From([gone, busy]).Acknowledgement);
        Assert.False(new ItemDeletion { Failures = [gone] }.IsAccepted);
        Assert.Throws<ArgumentNullException>("failures", static () => ItemDeletion.From(null!));
    }

    [Fact]
    public void A_store_is_not_made_of_nonsense()
    {
        Assert.Throws<ArgumentNullException>("types", static () => new ItemInMemoryStore(null!));
        Assert.Throws<ArgumentNullException>("types", static () => new ItemInMemoryStore([null!]));
        Assert.Throws<ArgumentException>("types", static () => new ItemInMemoryStore(ItemType.Writable("X"), ItemType.ReadOnly("X")));
        Assert.Throws<ArgumentOutOfRangeException>("value", static () => new ItemInMemoryStore(Items.Types) { MaximumItems = 0 });
        Assert.Throws<ArgumentOutOfRangeException>("value", static () => new ItemInMemoryStore(Items.Types) { MaximumLength = 0 });
        Assert.Throws<ArgumentNullException>("name", static () => ItemType.Writable(null!));
        Assert.Throws<ArgumentNullException>("name", static () => ItemType.ReadOnly(null!));
        Assert.Equal(1_000, new ItemInMemoryStore(Items.Types).MaximumItems);
        Assert.Equal(128 * 1024 * 1024, new ItemInMemoryStore(Items.Types).MaximumLength);
        Assert.Equal(1, Items.Store(Items.Of("A", "1")).Count);
    }

    private static IItemStore Make(bool onDisk, TemporaryDirectory directory, int maximumItems = 1_000, int maximumLength = 1_000)
        => onDisk
            ? new ItemFileStore(directory.Path, Items.Types) { MaximumItems = maximumItems, MaximumLength = maximumLength }
            : new ItemInMemoryStore(Items.Types) { MaximumItems = maximumItems, MaximumLength = maximumLength };

    private static async Task Put(IItemStore store, Item item)
        => Assert.True((store is ItemFileStore file
            ? await file.PutAsync(item, TestContext.Current.CancellationToken)
            : ((ItemInMemoryStore)store).Put(item)).IsAccepted);
}
