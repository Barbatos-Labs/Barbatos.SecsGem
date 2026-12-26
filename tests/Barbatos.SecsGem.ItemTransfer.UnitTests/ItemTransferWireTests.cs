// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.ItemTransfer.UnitTests;

/// <summary>What each end makes of a body another library wrote.</summary>
public sealed class ItemTransferWireTests
{
    private static SecsItem Program => SecsItem.A(Items.Program);

    private static SecsItem No => SecsItem.Boolean(true);

    // ------------------------------------------------------------------ requests

    public static TheoryData<byte, string, SecsItem?, ItemAcknowledgement> Unreadable => new()
    {
        { 1, "nothing", null, ItemAcknowledgement.Unspecified },
        { 1, "a field short", SecsItem.L(Program, SecsItem.A("A"), SecsItem.U4(1)), ItemAcknowledgement.Unspecified },
        { 1, "a field over", SecsItem.L(Program, SecsItem.A("A"), SecsItem.U4(1), SecsItem.A("V"), SecsItem.A("")), ItemAcknowledgement.Unspecified },
        { 1, "a type that is no text", SecsItem.L(No, SecsItem.A("A"), SecsItem.U4(1), SecsItem.A("V")), ItemAcknowledgement.InvalidType },
        { 1, "a type that is a number", SecsItem.L(SecsItem.U4(1), SecsItem.A("A"), SecsItem.U4(1), SecsItem.A("V")), ItemAcknowledgement.InvalidType },
        { 1, "an identifier that is no name", SecsItem.L(Program, No, SecsItem.U4(1), SecsItem.A("V")), ItemAcknowledgement.InvalidId },
        { 1, "an identifier of two numbers", SecsItem.L(Program, SecsItem.U4(1, 2), SecsItem.U4(1), SecsItem.A("V")), ItemAcknowledgement.InvalidId },
        { 1, "a length nobody gave", SecsItem.L(Program, SecsItem.A("A"), SecsItem.U4(), SecsItem.A("V")), ItemAcknowledgement.Unspecified },
        { 1, "a length below nought", SecsItem.L(Program, SecsItem.A("A"), SecsItem.I4(-1), SecsItem.A("V")), ItemAcknowledgement.Unspecified },
        { 1, "a version that is no text", SecsItem.L(Program, SecsItem.A("A"), SecsItem.U4(1), No), ItemAcknowledgement.InvalidVersion },
        { 3, "no parts at all", SecsItem.L(Program, SecsItem.A("A"), SecsItem.U4(1), SecsItem.A("V")), ItemAcknowledgement.Unspecified },
        { 3, "a part outside a list", SecsItem.L(Program, SecsItem.A("A"), SecsItem.U4(1), SecsItem.A("V"), SecsItem.B(1)), ItemAcknowledgement.InvalidPart },
        { 3, "a part that is numbers", SecsItem.L(Program, SecsItem.A("A"), SecsItem.U4(1), SecsItem.A("V"), SecsItem.L(SecsItem.B(1), SecsItem.U4(1))), ItemAcknowledgement.InvalidPart },
        { 3, "fewer bytes than it says", SecsItem.L(Program, SecsItem.A("A"), SecsItem.U4(2), SecsItem.A("V"), SecsItem.L(SecsItem.B(1))), ItemAcknowledgement.InvalidContent },
        { 3, "more bytes than it says", SecsItem.L(Program, SecsItem.A("A"), SecsItem.U4(0), SecsItem.A("V"), SecsItem.L(SecsItem.B(1))), ItemAcknowledgement.InvalidContent },
        { 13, "a count nobody gave", SecsItem.L(Program, SecsItem.A("A"), SecsItem.U4(1), SecsItem.A("V"), SecsItem.U4()), ItemAcknowledgement.InvalidPart },
        { 13, "a count past U4", SecsItem.L(Program, SecsItem.A("A"), SecsItem.U4(1), SecsItem.A("V"), SecsItem.U8(1UL << 32)), ItemAcknowledgement.InvalidPart },
        { 17, "nothing", null, ItemAcknowledgement.Unspecified },
        { 17, "an identifier that is no name", SecsItem.L(Program, No, SecsItem.U4(1), SecsItem.A("V"), SecsItem.U4(1), SecsItem.U4(1), SecsItem.U4(1), SecsItem.B(1)), ItemAcknowledgement.InvalidId },
        { 17, "an index nobody gave", SecsItem.L(Program, SecsItem.A("A"), SecsItem.U4(1), SecsItem.A("V"), SecsItem.U4(), SecsItem.U4(1), SecsItem.U4(1), SecsItem.B(1)), ItemAcknowledgement.InvalidPart },
    };

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Unreadable))]
    public async Task A_request_nobody_can_read_is_refused_with_the_code_of_the_field(byte function, string what, SecsItem? body, ItemAcknowledgement code)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync();

        var reply = await pair.AckAsync(function, body, token);

        Assert.True(reply.Acknowledgement == code, $"{what}: {reply}");
        Assert.NotEmpty(reply.Error);
        Assert.Empty((await pair.MachineStore.ListAsync(Items.Program, token)).Items);
        Assert.Single(pair.MachineLog.From(LogLevel.Warning));
    }

    [Theory(Timeout = 15_000)]
    [InlineData(5)]
    [InlineData(15)]
    public async Task A_refused_request_is_addressed_with_what_could_be_read_of_it(byte function)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync();

        using var nothing = await pair.SendAsync(function, null, token);
        using var noType = await pair.SendAsync(function, SecsItem.L(No, SecsItem.A("A")), token);
        using var noId = await pair.SendAsync(function, SecsItem.L(Program, No), token);
        using var unknown = await pair.SendAsync(function, SecsItem.L(Program, SecsItem.U4(42)), token);

        Assert.Equal((13, "", ""), Read(nothing));
        Assert.Equal((1, "", ""), Read(noType));
        Assert.Equal((2, Items.Program, ""), Read(noId));
        Assert.Equal((8, Items.Program, "42"), Read(unknown));
        Assert.DoesNotContain(pair.Witness.Mismatches, line => !line.StartsWith($"S21F{function}:", StringComparison.Ordinal));

        static (byte Code, string Type, string Id) Read(SecsMessage reply)
        {
            Assert.Equal(7, reply.Item!.Count);

            return (reply.Item[0].FirstValue<byte>(), reply.Item[2].GetString(), reply.Item[3].GetString());
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_delete_with_an_entry_nobody_can_read_deletes_nothing()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup { MachineStore = Items.Store(Items.Of("A", "1"), Items.Of("7", "2")) });

        // Left out, the first would make the list empty, and an empty list is every item.
        foreach (var (body, code) in new[]
        {
            (SecsItem.L(Program, SecsItem.L(No)), ItemAcknowledgement.InvalidId),
            (SecsItem.L(Program, SecsItem.L(SecsItem.A("A"), No)), ItemAcknowledgement.InvalidId),
            (SecsItem.L(Program, SecsItem.A("A")), ItemAcknowledgement.InvalidId),
            (SecsItem.L(No, SecsItem.L()), ItemAcknowledgement.InvalidType),
            (SecsItem.L(Program), ItemAcknowledgement.InvalidType),
            (Program, ItemAcknowledgement.InvalidType),
        })
        {
            using var reply = await pair.SendAsync(11, body, token);

            Assert.Equal((byte)code, reply.Item![0].FirstValue<byte>());
            Assert.Equal(3, reply.Item.Count);
            Assert.Equal(0, reply.Item[2].Count);
        }

        Assert.Equal(2, (await pair.MachineStore.ListAsync(Items.Program, token)).Items.Count);

        // A number is its digits.
        using var good = await pair.SendAsync(11, SecsItem.L(Program, SecsItem.L(SecsItem.U4(7))), token);

        Assert.Equal(0, good.Item![0].FirstValue<byte>());
        Assert.Equal("A", Assert.Single((await pair.MachineStore.ListAsync(Items.Program, token)).Items).Id);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_other_lists_keep_the_place_of_what_nobody_can_read()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync();

        using var support = await pair.SendAsync(19, SecsItem.L(No, Program), token);

        Assert.Equal(2, support.Item!.Count);
        Assert.Equal((byte)ItemAcknowledgement.InvalidType, support.Item[0][0].FirstValue<byte>());
        Assert.Equal(0u, support.Item[0][3].FirstValue<uint>());
        Assert.Equal(0x1FFu, support.Item[1][3].FirstValue<uint>());

        // A type by itself is not a list of none, which would have asked for every one.
        using var bare = await pair.SendAsync(19, Program, token);

        Assert.Equal(1, bare.Item!.Count);
        Assert.Equal((byte)ItemAcknowledgement.InvalidType, bare.Item[0][0].FirstValue<byte>());

        using var listing = await pair.SendAsync(7, SecsItem.L(Program), token);

        Assert.Equal((byte)ItemAcknowledgement.InvalidType, listing.Item![0].FirstValue<byte>());
        Assert.Equal(4, listing.Item.Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_part_is_bytes_or_text_and_text_is_a_byte_to_a_character()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync();

        var reply = await pair.AckAsync(
            3,
            SecsItem.L(Program, SecsItem.U2(7), SecsItem.U8(5), SecsItem.A(""), SecsItem.L(SecsItem.A("a\u00FF\0"), SecsItem.B(), SecsItem.A(""), SecsItem.B(1, 2))),
            token);

        Assert.True(reply.IsAccepted, reply.Error);
        Assert.Equal([(byte)'a', 0xFF, 0, 1, 2], (await pair.MachineStore.GetAsync(Items.Program, "7", token)).Item!.Content.Bytes());
    }

    [Fact(Timeout = 15_000)]
    public async Task What_is_sent_without_asking_for_an_answer_still_happens()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup { MachineStore = Items.Store(Items.Of("OLD", "1")) });

        await PostAsync(3, SecsItem.L(Program, SecsItem.A("A"), SecsItem.U4(1), SecsItem.A("V"), SecsItem.L(SecsItem.B(1))));
        await PostAsync(11, SecsItem.L(Program, SecsItem.L(SecsItem.A("OLD"))));

        // An item nobody waits for is not sent, whole or in parts.
        await PostAsync(5, SecsItem.L(Program, SecsItem.A("A")));
        await PostAsync(15, SecsItem.L(Program, SecsItem.A("A")));

        Assert.Equal("A", Assert.Single((await pair.Host.ListAsync(Items.Program, token)).Items).Id);
        Assert.DoesNotContain(pair.Witness.Seen, static seen => seen.Function is 4 or 6 or 12 or 16 or 17);
        Assert.Empty(pair.MachineLog.From(LogLevel.Warning));

        async Task PostAsync(byte function, SecsItem body)
        {
            using var primary = new SecsMessage(21, function, replyExpected: false) { Item = body };

            await pair.HostLink.PostAsync(primary, token);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_does_not_answer_a_delete()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup { HostStore = Items.Store(Items.Of("A", "1")) });

        using (var primary = new SecsMessage(21, 11, replyExpected: false) { Item = SecsItem.L(Program, SecsItem.L()) })
        {
            await pair.MachineLink.PostAsync(primary, token);
        }

        Assert.Single((await pair.Machine.ListAsync(Items.Program, token)).Items);
        Assert.Equal(9, ItemTransferPeer.HandledMessages(ItemTransferRole.Host).Count);
        Assert.Equal(10, ItemTransferPeer.HandledMessages(ItemTransferRole.Equipment).Count);
        Assert.DoesNotContain(((byte)21, (byte)11), ItemTransferPeer.HandledMessages(ItemTransferRole.Host));
        Assert.Throws<ArgumentOutOfRangeException>("role", static () => ItemTransferPeer.HandledMessages((ItemTransferRole)2));
    }

    // ------------------------------------------------------------------ replies

    private static SecsItem Yes => SecsItem.B(0);

    private static SecsItem Quiet => SecsItem.A(string.Empty);

    public static TheoryData<string, SecsItem?> BadAcknowledgements => new()
    {
        { "nothing", null },
        { "a bare code", SecsItem.B(0) },
        { "a code alone", SecsItem.L(SecsItem.B(0)) },
        { "a code nobody gave", SecsItem.L(SecsItem.B(), Quiet) },
        { "two codes", SecsItem.L(SecsItem.B(0, 0), Quiet) },
        { "a code that is text", SecsItem.L(SecsItem.A("0"), Quiet) },
        { "words that are a list", SecsItem.L(Yes, SecsItem.L()) },
    };

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(BadAcknowledgements))]
    public async Task An_answer_nobody_can_read_is_not_a_yes(string what, SecsItem? body)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenScriptedAsync(() => body);
        var item = Items.Of("A", "1");

        Assert.NotNull(what);
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.InquireAsync(item.Description, token));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.SendAsync(item, token));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.SendInPartsAsync(item, token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_code_without_a_name_is_a_refusal_and_is_logged()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenScriptedAsync(static () => SecsItem.L(SecsItem.U1(63), SecsItem.U4(17)));

        var reply = await pair.Host.InquireAsync(Items.Of("A", "1").Description, token);

        Assert.Equal(ItemReply.Refused(ItemAcknowledgement.Unspecified, "17"), reply);
        Assert.Contains("63", Assert.Single(pair.HostLog.From(LogLevel.Warning)), StringComparison.Ordinal);
    }

    public static TheoryData<string, SecsItem?> BadItems => new()
    {
        { "nothing", null },
        { "a field short", SecsItem.L(Yes, Quiet, Program, SecsItem.A("A"), SecsItem.U4(1), SecsItem.A("V")) },
        { "another type", SecsItem.L(Yes, Quiet, SecsItem.A("OTHER"), SecsItem.A("A"), SecsItem.U4(1), SecsItem.A("V"), SecsItem.L(SecsItem.B(1))) },
        { "another item", SecsItem.L(Yes, Quiet, Program, SecsItem.A("B"), SecsItem.U4(1), SecsItem.A("V"), SecsItem.L(SecsItem.B(1))) },
        { "an item with no name", SecsItem.L(Yes, Quiet, Program, SecsItem.A(""), SecsItem.U4(1), SecsItem.A("V"), SecsItem.L(SecsItem.B(1))) },
        { "a length nobody gave", SecsItem.L(Yes, Quiet, Program, SecsItem.A("A"), SecsItem.U4(), SecsItem.A("V"), SecsItem.L(SecsItem.B(1))) },
        { "fewer bytes than it says", SecsItem.L(Yes, Quiet, Program, SecsItem.A("A"), SecsItem.U4(2), SecsItem.A("V"), SecsItem.L(SecsItem.B(1))) },
        { "a part that is a number", SecsItem.L(Yes, Quiet, Program, SecsItem.A("A"), SecsItem.U4(1), SecsItem.A("V"), SecsItem.L(SecsItem.U4(1))) },
        { "a refusal about another item", SecsItem.L(SecsItem.B(8), Quiet, Program, SecsItem.A("B"), SecsItem.U4(0), SecsItem.A(""), SecsItem.L()) },
    };

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(BadItems))]
    public async Task An_item_that_is_not_the_one_asked_for_is_not_given_back(string what, SecsItem? body)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenScriptedAsync(() => body);

        Assert.NotNull(what);
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.RequestAsync(Items.Program, "A", token));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.RequestInPartsAsync(Items.Program, "A", token));

        // And nothing is left waiting for it.
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.RequestInPartsAsync(Items.Program, "A", token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_padded_echo_is_the_same_item_and_a_refusal_may_leave_the_names_out()
    {
        var token = TestContext.Current.CancellationToken;
        await using var padded = await ItemPair.OpenScriptedAsync(static () => SecsItem.L(
            Yes, Quiet, Program, SecsItem.A("A   "), SecsItem.U1(1), SecsItem.A("V"), SecsItem.L(SecsItem.A("x"))));

        Assert.Equal("A", (await padded.Host.RequestAsync(Items.Program, "A", token)).Item!.Id);

        await using var refusing = await ItemPair.OpenScriptedAsync(static () => SecsItem.L(
            SecsItem.B(7), SecsItem.A("not you"), Quiet, Quiet, SecsItem.U4(), Quiet, SecsItem.L()));

        var refusal = await refusing.Host.RequestAsync(Items.Program, "A", token);

        Assert.False(refusal.IsAccepted);
        Assert.Equal(ItemAcknowledgement.PermissionDenied, refusal.Acknowledgement);
        Assert.Equal("not you", refusal.Error);
        Assert.Equal(ItemAcknowledgement.PermissionDenied, (await refusing.Host.RequestInPartsAsync(Items.Program, "A", token)).Acknowledgement);
    }

    public static TheoryData<byte, string, SecsItem?> BadListings => new()
    {
        { 7, "nothing", null },
        { 7, "another type", SecsItem.L(Yes, Quiet, SecsItem.A("OTHER"), SecsItem.L()) },
        { 7, "no type", SecsItem.L(Yes, Quiet, Quiet, SecsItem.L()) },
        { 7, "items outside a list", SecsItem.L(Yes, Quiet, Program, SecsItem.A("A")) },
        { 7, "an entry short of its version", SecsItem.L(Yes, Quiet, Program, SecsItem.L(SecsItem.L(SecsItem.A("A"), SecsItem.U4(1)))) },
        { 7, "an entry with no name", SecsItem.L(Yes, Quiet, Program, SecsItem.L(SecsItem.L(No, SecsItem.U4(1), SecsItem.A("V")))) },
        { 7, "an entry whose length is text", SecsItem.L(Yes, Quiet, Program, SecsItem.L(SecsItem.L(SecsItem.A("A"), SecsItem.A("1"), SecsItem.A("V")))) },
        { 9, "nothing", null },
        { 9, "a type that is a number", SecsItem.L(Yes, Quiet, SecsItem.L(Program, SecsItem.U4(1))) },
        { 9, "a type outside a list", SecsItem.L(Yes, Quiet, Program) },
        { 11, "nothing", null },
        { 11, "another type", SecsItem.L(Yes, SecsItem.A("OTHER"), SecsItem.L()) },
        { 11, "failures outside a list", SecsItem.L(Yes, Program, SecsItem.A("A")) },
        { 11, "a failure with no name", SecsItem.L(Yes, Program, SecsItem.L(SecsItem.L(No, SecsItem.B(8), Quiet))) },
        { 11, "a failure with no code", SecsItem.L(Yes, Program, SecsItem.L(SecsItem.L(SecsItem.A("A"), SecsItem.B(), Quiet))) },
        { 19, "nothing", null },
        { 19, "an entry outside a list", SecsItem.L(Program) },
        { 19, "an entry with no type", SecsItem.L(SecsItem.L(Yes, Quiet, No, SecsItem.U4(1))) },
        { 19, "an entry whose bits nobody gave", SecsItem.L(SecsItem.L(Yes, Quiet, Program, SecsItem.U4())) },
    };

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(BadListings))]
    public async Task A_listing_is_whole_or_it_is_not_given_back(byte function, string what, SecsItem? body)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenScriptedAsync(() => body);

        Assert.NotNull(what);
        await Assert.ThrowsAsync<SecsException>(async () =>
        {
            switch (function)
            {
                case 7:
                    await pair.Host.ListAsync(Items.Program, token);
                    break;
                case 9:
                    await pair.Host.ListTypesAsync(token);
                    break;
                case 11:
                    await pair.Host.DeleteAsync(Items.Program, ["A"], token);
                    break;
                default:
                    await pair.Host.GetSupportAsync([Items.Program], token);
                    break;
            }
        });
    }

    [Fact(Timeout = 15_000)]
    public async Task A_delete_answered_yes_that_names_a_failure_is_not_a_yes()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenScriptedAsync(static () => SecsItem.L(
            Yes, Program, SecsItem.L(SecsItem.L(SecsItem.A("A"), SecsItem.U1(5), SecsItem.A("in use")))));

        var deletion = await pair.Host.DeleteAsync(Items.Program, ["A"], token);

        Assert.False(deletion.IsAccepted);
        Assert.Equal(new ItemFailure { Id = "A", Acknowledgement = ItemAcknowledgement.Busy, Error = "in use" }, Assert.Single(deletion.Failures));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_length_takes_eight_bytes_only_when_it_has_to()
    {
        var token = TestContext.Current.CancellationToken;
        List<(SecsFormat Format, ulong Value)> sent = [];
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup
        {
            Script = (_, body) =>
            {
                var length = body![2];
                sent.Add((length.Format, length.Format is SecsFormat.U8 ? length.FirstValue<ulong>() : length.FirstValue<uint>()));

                return SecsItem.L(Yes, Quiet);
            },
        });

        foreach (var length in new[] { 0ul, uint.MaxValue, 1ul << 32 })
        {
            await pair.Host.InquireAsync(new ItemDescription { Type = Items.Program, Id = "A", Length = length }, token);
        }

        Assert.Equal([(SecsFormat.U4, 0ul), (SecsFormat.U4, uint.MaxValue), (SecsFormat.U8, 1ul << 32)], sent);
    }
}
