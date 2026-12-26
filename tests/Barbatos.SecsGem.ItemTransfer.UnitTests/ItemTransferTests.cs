// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Catalog;
using Barbatos.SecsGem.Hsms;

namespace Barbatos.SecsGem.ItemTransfer.UnitTests;

/// <summary>What the two ends of stream 21 do for each other.</summary>
public sealed class ItemTransferTests
{
    [Fact(Timeout = 15_000)]
    public async Task Everything_that_crosses_is_what_the_catalogue_prints()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup
        {
            HostStore = Items.Store(Items.Of("H", "from the host")),
            MachineStore = Items.Store(Items.Of("M", "from the machine"), Items.Of("GEM.pdf", "manual", Items.Manual)),
        });

        foreach (var (asking, theirs) in new[] { (pair.Host, "M"), (pair.Machine, "H") })
        {
            await asking.ListTypesAsync(token);
            await asking.ListAsync(Items.Program, token);
            await asking.GetSupportAsync([Items.Program, "OTHER"], token);
            await asking.InquireAsync(Items.Of("N", "new").Description, token);
            await asking.SendAsync(Items.Of("N", "new"), token);
            await asking.RequestAsync(Items.Program, theirs, token);
            await asking.SendInPartsAsync(Items.Of("P", "in parts"), token);
            await asking.RequestInPartsAsync(Items.Program, theirs, token);

            // And each refusal, whose words are a field too.
            await asking.ListTypesAsync(token);
            await asking.ListAsync("OTHER", token);
            await asking.InquireAsync(Items.Of("N", "new", "OTHER").Description, token);
            await asking.SendAsync(Items.Of("N", "new", "OTHER"), token);
            await asking.RequestAsync(Items.Program, "GONE", token);
            await asking.SendInPartsAsync(Items.Of("P", "in parts", "OTHER"), token);
            await asking.RequestInPartsAsync(Items.Program, "GONE", token);
        }

        await pair.Host.DeleteAsync(Items.Program, ["N", "GONE"], token);
        await pair.AckAsync(17, Part("NOBODY", "x"), token);

        Assert.Equal(Enumerable.Range(1, 20), pair.Witness.Seen.Select(static seen => (int)seen.Function).Distinct().Order());
        Assert.Empty(pair.Witness.Mismatches);

        // S21F10 has words for a refusal, and an end that has a store has none to give.
        Assert.Equal(["S21F10 ITEMERROR"], pair.Witness.NeverFilled);
        Assert.Empty(pair.Witness.EmptyInAnotherFormat);
    }

    [Fact]
    public void The_codes_are_the_items_own()
    {
        Assert.True(SecsCatalog.TryGetDataItem("ITEMACK", out var codes));
        Assert.Equal(
            codes!.Codes.Select(static code => byte.Parse(code.Value, System.Globalization.CultureInfo.InvariantCulture)).Order(),
            Enum.GetValues<ItemAcknowledgement>().Select(static code => (byte)code).Order());

        Assert.True(SecsCatalog.TryGetDataItem("ITEMTYPESUPPORT", out var bits));
        Assert.Equal(9, bits!.Codes.Count);

        // By name and in the order of the functions, because their order in the enum is that of their values.
        ItemMessages[] named =
        [
            ItemMessages.Inquire,
            ItemMessages.Send,
            ItemMessages.Request,
            ItemMessages.List,
            ItemMessages.ListTypes,
            ItemMessages.Delete,
            ItemMessages.InquireInParts,
            ItemMessages.RequestInParts,
            ItemMessages.SendPart,
        ];

        Assert.Equal(Enum.GetValues<ItemMessages>().Length, named.Length + 1);

        for (var bit = 0; bit < 9; bit++)
        {
            var function = bits.Codes[bit].Meaning.Split(' ')[0];

            Assert.Equal(1u << bit, (uint)named[bit]);
            Assert.Equal($"S21F{(bit * 2) + 1}", function);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task An_item_goes_whole_and_comes_back_whole()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync();
        var item = Items.Large("RECIPE-7", ItemContent.ChunkSize + 100);

        Assert.True((await pair.Host.InquireAsync(item.Description, token)).IsAccepted);
        Assert.True((await pair.Host.SendAsync(item, token)).IsAccepted);
        Assert.Equal(item.Description, Assert.Single((await pair.Host.ListAsync(Items.Program, token)).Items));

        var back = await pair.Host.RequestAsync(Items.Program, "RECIPE-7", token);

        Assert.True(back.IsAccepted);
        Assert.Equal(item.Description, back.Item.Description);
        Assert.Equal(item.Content.Bytes(), back.Item.Content.Bytes());
    }

    [Fact(Timeout = 15_000)]
    public async Task Either_end_may_ask_and_an_item_of_nothing_is_an_item()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup { HostStore = Items.Store(Items.Of("H", string.Empty)) });

        Assert.Equal([Items.Program, Items.Manual], (await pair.Machine.ListTypesAsync(token)).Types);

        var whole = await pair.Machine.RequestAsync(Items.Program, "H", token);
        var parts = await pair.Machine.RequestInPartsAsync(Items.Program, "H", token);

        Assert.True(whole.IsAccepted);
        Assert.Equal(0, whole.Item.Content.Length);
        Assert.True(parts.IsAccepted);
        Assert.Equal(whole.Item.Description, parts.Item.Description);

        Assert.True((await pair.Machine.SendAsync(Items.Of("E", string.Empty), token)).IsAccepted);
        Assert.True((await pair.Machine.SendInPartsAsync(Items.Of("F", string.Empty), token)).IsAccepted);
        Assert.Equal(["E", "F", "H"], (await pair.HostStore.ListAsync(Items.Program, token)).Items.Select(static item => item.Id));
    }

    [Fact(Timeout = 15_000)]
    public async Task What_each_type_can_do_depends_on_the_end_and_on_the_type()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync();
        const ItemMessages Reading = ItemMessages.Request | ItemMessages.List | ItemMessages.ListTypes | ItemMessages.RequestInParts;
        const ItemMessages All = (ItemMessages)0x1FF;

        var machine = await pair.Host.GetSupportAsync([], token);

        Assert.Equal([Items.Program, Items.Manual], machine.Select(static one => one.Type));
        Assert.Equal([All, Reading], machine.Select(static one => one.Messages));
        Assert.All(machine, static one => Assert.True(one.IsAccepted));

        // A host does not answer a delete.
        Assert.Equal(All & ~ItemMessages.Delete, (await pair.Machine.GetSupportAsync([Items.Program], token))[0].Messages);

        var asked = await pair.Host.GetSupportAsync(["OTHER", Items.Manual], token);

        Assert.Equal(["OTHER", Items.Manual], asked.Select(static one => one.Type));
        Assert.Equal(ItemAcknowledgement.InvalidType, asked[0].Acknowledgement);
        Assert.NotEmpty(asked[0].Error);
        Assert.Equal(ItemMessages.None, asked[0].Messages);
        Assert.Equal(Reading, asked[1].Messages);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_deletes_some_items_or_every_one_and_never_the_second_by_accident()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup
        {
            MachineStore = Items.Store(Items.Of("A", "1"), Items.Of("B", "2"), Items.Of("C", "3")),
        });

        await Assert.ThrowsAsync<ArgumentException>("ids", async () => await pair.Host.DeleteAsync(Items.Program, [], token));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await pair.Machine.DeleteAsync(Items.Program, ["A"], token));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await pair.Machine.DeleteAllAsync(Items.Program, token));

        var some = await pair.Host.DeleteAsync(Items.Program, ["A", "GONE"], token);

        Assert.False(some.IsAccepted);
        Assert.Equal(ItemAcknowledgement.UnknownItem, some.Acknowledgement);
        Assert.Equal("GONE", Assert.Single(some.Failures).Id);
        Assert.Equal(ItemAcknowledgement.UnknownItem, some.Failures[0].Acknowledgement);
        Assert.NotEmpty(some.Failures[0].Error);
        Assert.Equal(["B", "C"], (await pair.Host.ListAsync(Items.Program, token)).Items.Select(static item => item.Id));

        Assert.True((await pair.Host.DeleteAllAsync(Items.Program, token)).IsAccepted);
        Assert.Empty((await pair.Host.ListAsync(Items.Program, token)).Items);
        Assert.Equal(ItemAcknowledgement.PermissionDenied, (await pair.Host.DeleteAllAsync(Items.Manual, token)).Acknowledgement);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_item_no_message_has_room_for_is_refused_and_not_sent()
    {
        var token = TestContext.Current.CancellationToken;
        var item = Items.Large("BIG", 5_000);
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup
        {
            MaxMessageLength = 4_000,
            MachineStore = Items.Store(item),
            HostOptions = new ItemTransferOptions { PartSize = 1_024 },
            MachineOptions = new ItemTransferOptions { PartSize = 1_024 },
        });

        var inquiry = await pair.Host.InquireAsync(item.Description, token);
        var request = await pair.Host.RequestAsync(Items.Program, "BIG", token);

        Assert.Equal(ItemAcknowledgement.TooLarge, inquiry.Acknowledgement);
        Assert.Contains("S21F13", inquiry.Error, StringComparison.Ordinal);
        Assert.Equal(ItemAcknowledgement.TooLarge, request.Acknowledgement);
        Assert.Contains("S21F15", request.Error, StringComparison.Ordinal);
        Assert.Null(request.Item);

        // In parts it goes both ways.
        Assert.Equal(item.Content.Bytes(), (await pair.Host.RequestInPartsAsync(Items.Program, "BIG", token)).Item!.Content.Bytes());
        Assert.True((await pair.Host.SendInPartsAsync(item with { Id = "BIG-2" }, token)).IsAccepted);
        Assert.Equal(item.Content.Bytes(), (await pair.MachineStore.GetAsync(Items.Program, "BIG-2", token)).Item!.Content.Bytes());
    }

    [Theory(Timeout = 15_000)]
    [InlineData(3_000, true)]
    [InlineData(3_900, false)]
    public async Task What_a_whole_item_may_be_leaves_room_for_the_rest_of_the_message(int length, bool fits)
    {
        var token = TestContext.Current.CancellationToken;
        var item = Items.Large("BIG", length);
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup { MaxMessageLength = 4_000, MachineStore = Items.Store(item) });

        Assert.Equal(fits, (await pair.Host.InquireAsync(item.Description, token)).IsAccepted);
        Assert.Equal(fits, (await pair.Host.RequestAsync(Items.Program, "BIG", token)).IsAccepted);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_store_that_throws_is_a_refusal_and_not_a_silence()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup { MachineStore = new BrokenStore() });
        var item = Items.Of("A", "1");

        Assert.Equal(ItemAcknowledgement.Unspecified, (await pair.Host.ListTypesAsync(token)).Acknowledgement);
        Assert.Equal(ItemAcknowledgement.Unspecified, (await pair.Host.ListAsync(Items.Program, token)).Acknowledgement);
        Assert.Equal(ItemAcknowledgement.Unspecified, Assert.Single(await pair.Host.GetSupportAsync([], token)).Acknowledgement);
        Assert.Equal(ItemAcknowledgement.Unspecified, (await pair.Host.SendAsync(item, token)).Acknowledgement);
        Assert.Equal(ItemAcknowledgement.Unspecified, (await pair.Host.RequestAsync(Items.Program, "A", token)).Acknowledgement);
        Assert.Equal(ItemAcknowledgement.Unspecified, (await pair.Host.RequestInPartsAsync(Items.Program, "A", token)).Acknowledgement);
        Assert.Equal(ItemAcknowledgement.Unspecified, (await pair.Host.DeleteAllAsync(Items.Program, token)).Acknowledgement);

        // It said yes to the question, took every part, and could not keep the item.
        Assert.True((await pair.Host.InquireAsync(item.Description, token)).IsAccepted);
        Assert.Equal(ItemAcknowledgement.Unspecified, (await pair.Host.SendInPartsAsync(item, token)).Acknowledgement);

        Assert.Empty(pair.Witness.Mismatches);
        Assert.Equal(8, pair.MachineLog.From(Microsoft.Extensions.Logging.LogLevel.Error).Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_refusal_says_no_more_than_the_item_has_room_for()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync();

        Assert.Equal(1024, (await pair.Host.RequestAsync(new string('T', 2_000), "A", token)).Error.Length);
    }

    [Fact(Timeout = 15_000)]
    public async Task What_makes_no_sense_throws_before_anything_is_sent()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync();

        await Assert.ThrowsAsync<ArgumentNullException>("type", async () => await pair.Host.ListAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>("types", async () => await pair.Host.GetSupportAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>("item", async () => await pair.Host.InquireAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>("item", async () => await pair.Host.SendAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>("item", async () => await pair.Host.SendInPartsAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>("type", async () => await pair.Host.RequestAsync(null!, "A", token));
        await Assert.ThrowsAsync<ArgumentNullException>("id", async () => await pair.Host.RequestAsync(Items.Program, null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>("type", async () => await pair.Host.RequestInPartsAsync(null!, "A", token));
        await Assert.ThrowsAsync<ArgumentNullException>("id", async () => await pair.Host.RequestInPartsAsync(Items.Program, null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>("type", async () => await pair.Host.DeleteAllAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>("ids", async () => await pair.Host.DeleteAsync(Items.Program, null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>("transaction", async () => await pair.Host.HandleAsync(null!, token));
        Assert.Throws<ArgumentNullException>("connection", () => new ItemTransferPeer(ItemTransferRole.Host, null!, pair.HostStore));
        Assert.Throws<ArgumentNullException>("store", () => new ItemTransferPeer(ItemTransferRole.Host, pair.HostLink, null!));
        Assert.Throws<ArgumentOutOfRangeException>("role", () => new ItemTransferPeer((ItemTransferRole)2, pair.HostLink, pair.HostStore));
        Assert.Empty(pair.Witness.Seen);
    }

    [Fact]
    public void The_options_take_what_makes_sense()
    {
        var options = new ItemTransferOptions();

        Assert.Equal(ItemContent.ChunkSize, options.PartSize);
        Assert.True(options.SendsMarkers);
        Assert.Throws<ArgumentOutOfRangeException>("value", () => options.PartSize = 0);
        Assert.Throws<ArgumentOutOfRangeException>("value", () => options.PartSize = ItemContent.ChunkSize + 1);
        Assert.Throws<ArgumentOutOfRangeException>("value", () => options.MaximumRetries = -1);
        Assert.Throws<ArgumentOutOfRangeException>("value", () => options.RetryDelay = TimeSpan.FromTicks(-1));
        Assert.Throws<ArgumentOutOfRangeException>("value", () => options.PartTimeout = TimeSpan.Zero);
        Assert.Throws<ArgumentOutOfRangeException>("value", () => options.MaximumArriving = 0);
    }

    internal static SecsItem Part(string id, string bytes, uint index = 1, uint count = 1, uint? length = null, uint? itemLength = null)
        => SecsItem.L(
            SecsItem.A(Items.Program),
            SecsItem.A(id),
            SecsItem.U4(itemLength ?? (uint)bytes.Length),
            SecsItem.A("V"),
            SecsItem.U4(index),
            SecsItem.U4(count),
            SecsItem.U4(length ?? (uint)bytes.Length),
            SecsItem.B(Encoding.Latin1.GetBytes(bytes)));

    /// <summary>A store that says yes to a question and fails at everything else.</summary>
    private sealed class BrokenStore : IItemStore
    {
        public ValueTask<IReadOnlyList<ItemType>> GetTypesAsync(CancellationToken cancellationToken) => throw new IOException("types");

        public ValueTask<ItemListing> ListAsync(string type, CancellationToken cancellationToken) => throw new IOException("list");

        public ValueTask<ItemReply> InquireAsync(ItemDescription item, CancellationToken cancellationToken) => ValueTask.FromResult(ItemReply.Accepted);

        public ValueTask<ItemReply> SaveAsync(Item item, CancellationToken cancellationToken) => throw new IOException("save");

        // Cancelled, and not by the link: that is a failure like any other.
        public ValueTask<ItemData> GetAsync(string type, string id, CancellationToken cancellationToken) => throw new OperationCanceledException("get");

        public ValueTask<ItemDeletion> DeleteAsync(string type, IReadOnlyList<string>? ids, CancellationToken cancellationToken) => throw new IOException("delete");
    }
}
