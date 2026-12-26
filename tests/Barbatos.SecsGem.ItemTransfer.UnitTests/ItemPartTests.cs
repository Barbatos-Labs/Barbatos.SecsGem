// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;
using static Barbatos.SecsGem.ItemTransfer.UnitTests.ItemTransferTests;

namespace Barbatos.SecsGem.ItemTransfer.UnitTests;

/// <summary>An item in parts: the order they come in, and every way it can stop.</summary>
public sealed class ItemPartTests
{
    [Theory(Timeout = 15_000)]
    [InlineData(1, 10, 10)]
    [InlineData(3, 10, 4)]
    [InlineData(5, 10, 2)]
    [InlineData(9, 10, 2)]
    [InlineData(10, 10, 1)]
    [InlineData(40_000, 200_000, 5)]
    public async Task An_item_arrives_whole_whatever_the_size_of_a_part(int partSize, int length, int parts)
    {
        var token = TestContext.Current.CancellationToken;
        var options = new ItemTransferOptions { PartSize = partSize };
        var item = Items.Large("A", length);
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup { HostOptions = options, MachineOptions = options, HostStore = Items.Store(item) });

        Assert.True((await pair.Host.SendInPartsAsync(item, token)).IsAccepted);

        // The parts, and the 0 that says there are no more.
        Assert.Equal(parts + 1, pair.Witness.Seen.Count(static seen => seen.Function == 17));

        var kept = (await pair.MachineStore.GetAsync(Items.Program, "A", token)).Item!;

        Assert.Equal(item.Content.Bytes(), kept.Content.Bytes());
        Assert.Equal(item.Description, kept.Description);
        Assert.Equal(item.Content.Bytes(), (await pair.Machine.RequestInPartsAsync(Items.Program, "A", token)).Item!.Content.Bytes());
    }

    [Fact(Timeout = 15_000)]
    public async Task An_item_asked_for_goes_to_who_asked_and_not_into_the_store()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup { MachineStore = Items.Store(Items.Of("M", "manual", Items.Manual)) });

        // Read only at this end as well, which is no reason not to have it.
        Assert.Equal("manual", (await pair.Host.RequestInPartsAsync(Items.Manual, "M", token)).Item!.Content.Text());
        Assert.Empty((await pair.HostStore.ListAsync(Items.Manual, token)).Items);
    }

    [Fact(Timeout = 15_000)]
    public async Task Nothing_is_sent_after_a_refusal_of_the_question()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync();

        Assert.Equal(ItemAcknowledgement.PermissionDenied, (await pair.Host.SendInPartsAsync(Items.Of("M", "x", Items.Manual), token)).Acknowledgement);
        Assert.Equal(ItemAcknowledgement.UnknownItem, (await pair.Host.RequestInPartsAsync(Items.Program, "GONE", token)).Acknowledgement);
        Assert.DoesNotContain(pair.Witness.Seen, static seen => seen.Function == 17);

        // And the place that was kept for the item is free.
        Assert.Equal(ItemAcknowledgement.UnknownItem, (await pair.Host.RequestInPartsAsync(Items.Program, "GONE", token)).Acknowledgement);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_markers_can_be_turned_off()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup { HostOptions = new ItemTransferOptions { SendsMarkers = false } });

        Assert.True((await pair.Host.SendInPartsAsync(Items.Of("A", "x"), token)).IsAccepted);
        Assert.Equal(1, pair.Witness.Seen.Count(static seen => seen.Function == 17));
        Assert.True((await pair.MachineStore.GetAsync(Items.Program, "A", token)).IsAccepted);

        // Nothing is one part with nothing in it. In no parts it would never have arrived.
        Assert.True((await pair.Host.SendInPartsAsync(Items.Of("E", string.Empty), token)).IsAccepted);
        Assert.Equal(2, pair.Witness.Seen.Count(static seen => seen.Function == 17));
        Assert.True((await pair.MachineStore.GetAsync(Items.Program, "E", token)).IsAccepted);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_part_nobody_agreed_to_is_refused()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync();

        Assert.Equal(ItemAcknowledgement.PermissionDenied, (await pair.AckAsync(17, Part("A", "x"), token)).Acknowledgement);
        Assert.Equal(ItemAcknowledgement.PermissionDenied, (await pair.AckAsync(17, Part("A", "", index: 0), token)).Acknowledgement);

        // There is nothing to give up, and saying so again does no harm.
        Assert.Equal(ItemAcknowledgement.Accepted, (await pair.AckAsync(17, Part("A", "", index: uint.MaxValue), token)).Acknowledgement);
        Assert.Empty((await pair.MachineStore.ListAsync(Items.Program, token)).Items);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_part_that_comes_twice_is_one_part()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync();

        await AgreeAsync(pair, "A", length: 6, count: 3, token);

        Assert.True((await pair.AckAsync(17, Part("A", "ab", 1, 3, itemLength: 6), token)).IsAccepted);
        Assert.True((await pair.AckAsync(17, Part("A", "ab", 1, 3, itemLength: 6), token)).IsAccepted);
        Assert.True((await pair.AckAsync(17, Part("A", "cd", 2, 3, itemLength: 6), token)).IsAccepted);
        Assert.True((await pair.AckAsync(17, Part("A", "ef", 3, 3, itemLength: 6), token)).IsAccepted);

        // The last one again, and the end of it twice: the item is kept already.
        Assert.True((await pair.AckAsync(17, Part("A", "ef", 3, 3, itemLength: 6), token)).IsAccepted);
        Assert.True((await pair.AckAsync(17, Part("A", "", 0, 3, itemLength: 6), token)).IsAccepted);
        Assert.True((await pair.AckAsync(17, Part("A", "", 0, 3, itemLength: 6), token)).IsAccepted);
        Assert.Equal("abcdef", (await pair.MachineStore.GetAsync(Items.Program, "A", token)).Item!.Content.Text());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_part_that_comes_twice_is_known_by_all_its_bytes()
    {
        const int Size = 50_000;
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync();

        await AgreeAsync(pair, "A", length: 4 * Size, count: 4, token);

        // The third lies across two of the pieces this end keeps bytes in, and neither is the first.
        foreach (var (index, letter) in new[] { (1u, 'a'), (2u, 'b'), (3u, 'c'), (3u, 'c'), (4u, 'd') })
        {
            var reply = await pair.AckAsync(17, Part("A", new string(letter, Size), index, 4, itemLength: 4 * Size), token);

            Assert.True(reply.IsAccepted, $"{index}: {reply}");
        }

        Assert.Equal(4 * Size, (await pair.MachineStore.GetAsync(Items.Program, "A", token)).Item!.Content.Length);
    }

    [Fact(Timeout = 15_000)]
    public async Task What_became_of_an_item_is_what_its_end_is_answered_with()
    {
        var token = TestContext.Current.CancellationToken;
        var store = new ItemInMemoryStore(Items.Types) { MaximumItems = 1 };
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup { MachineStore = store });

        await AgreeAsync(pair, "A", length: 1, count: 1, token);
        store.Put(Items.Of("B", "was quicker"));

        Assert.Equal(ItemAcknowledgement.TooManyItems, (await pair.AckAsync(17, Part("A", "x"), token)).Acknowledgement);
        Assert.Equal(ItemAcknowledgement.TooManyItems, (await pair.AckAsync(17, Part("A", "", index: 0, itemLength: 1), token)).Acknowledgement);

        // A second try that goes well is what is remembered then.
        await store.DeleteAsync(Items.Program, null, token);
        await AgreeAsync(pair, "A", length: 1, count: 1, token);

        Assert.True((await pair.AckAsync(17, Part("A", "x"), token)).IsAccepted);
        Assert.True((await pair.AckAsync(17, Part("A", "", index: 0, itemLength: 1), token)).IsAccepted);
    }

    public static TheoryData<string, SecsItem, ItemAcknowledgement> Wrong => new()
    {
        { "a part left out", Part("A", "ef", 3, 3, itemLength: 6), ItemAcknowledgement.InvalidPart },
        { "the end before the parts", Part("A", "", 0, 3, itemLength: 6), ItemAcknowledgement.InvalidPart },
        { "the same number and other bytes", Part("A", "xy", 1, 3, itemLength: 6), ItemAcknowledgement.InvalidPart },
        { "the same number and fewer bytes", Part("A", "b", 1, 3, itemLength: 6), ItemAcknowledgement.InvalidPart },
        { "another number of parts", Part("A", "cd", 2, 4, itemLength: 6), ItemAcknowledgement.InvalidPart },
        { "another length of item", Part("A", "cd", 2, 3, itemLength: 7), ItemAcknowledgement.InvalidPart },
        { "a length that is not the part's", Part("A", "cd", 2, 3, length: 3, itemLength: 6), ItemAcknowledgement.InvalidPart },
        { "more bytes than the item has", Part("A", "cdefg", 2, 3, itemLength: 6), ItemAcknowledgement.InvalidContent },
    };

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Wrong))]
    public async Task A_wrong_part_ends_the_transfer(string what, SecsItem part, ItemAcknowledgement code)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync();

        await AgreeAsync(pair, "A", length: 6, count: 3, token);
        Assert.True((await pair.AckAsync(17, Part("A", "ab", 1, 3, itemLength: 6), token)).IsAccepted);

        var refusal = await pair.AckAsync(17, part, token);

        Assert.True(refusal.Acknowledgement == code, $"{what}: {refusal}");
        Assert.NotEmpty(refusal.Error);

        // The right one is too late.
        Assert.Equal(ItemAcknowledgement.PermissionDenied, (await pair.AckAsync(17, Part("A", "cd", 2, 3, itemLength: 6), token)).Acknowledgement);
        Assert.Empty((await pair.MachineStore.ListAsync(Items.Program, token)).Items);
    }

    [Fact(Timeout = 15_000)]
    public async Task Fewer_bytes_than_the_item_has_are_not_the_item()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync();

        await AgreeAsync(pair, "A", length: 6, count: 2, token);

        Assert.True((await pair.AckAsync(17, Part("A", "ab", 1, 2, itemLength: 6), token)).IsAccepted);
        Assert.Equal(ItemAcknowledgement.InvalidContent, (await pair.AckAsync(17, Part("A", "cde", 2, 2, itemLength: 6), token)).Acknowledgement);
        Assert.Empty((await pair.MachineStore.ListAsync(Items.Program, token)).Items);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_item_of_no_parts_is_its_end_alone()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync();

        Assert.Equal(ItemAcknowledgement.InvalidPart, (await pair.AckAsync(13, Agreement("A", 1, 0), token)).Acknowledgement);

        await AgreeAsync(pair, "A", length: 0, count: 0, token);

        Assert.True((await pair.AckAsync(17, Part("A", "", 0, 0), token)).IsAccepted);
        Assert.Equal(0, (await pair.MachineStore.GetAsync(Items.Program, "A", token)).Item!.Content.Length);
    }

    [Fact(Timeout = 15_000)]
    public async Task Asking_again_begins_again()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync();

        await AgreeAsync(pair, "A", length: 4, count: 2, token);
        Assert.True((await pair.AckAsync(17, Part("A", "ab", 1, 2, itemLength: 4), token)).IsAccepted);
        await AgreeAsync(pair, "A", length: 4, count: 2, token);
        Assert.True((await pair.AckAsync(17, Part("A", "AB", 1, 2, itemLength: 4), token)).IsAccepted);
        Assert.True((await pair.AckAsync(17, Part("A", "CD", 2, 2, itemLength: 4), token)).IsAccepted);
        Assert.Equal("ABCD", (await pair.MachineStore.GetAsync(Items.Program, "A", token)).Item!.Content.Text());
    }

    [Fact(Timeout = 15_000)]
    public async Task Only_so_many_arrive_at_a_time_and_one_that_stopped_makes_room()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup
        {
            MachineOptions = new ItemTransferOptions { MaximumArriving = 2, PartTimeout = TimeSpan.FromSeconds(30) },
        });

        await AgreeAsync(pair, "A", length: 4, count: 2, token);
        await AgreeAsync(pair, "B", length: 4, count: 2, token);

        Assert.Equal(ItemAcknowledgement.Busy, (await pair.AckAsync(13, Agreement("C", 4, 2), token)).Acknowledgement);

        // One of the two is heard from, and the other is not.
        pair.Clock.Advance(TimeSpan.FromSeconds(20));
        Assert.True((await pair.AckAsync(17, Part("B", "ab", 1, 2, itemLength: 4), token)).IsAccepted);
        pair.Clock.Advance(TimeSpan.FromSeconds(10));

        await AgreeAsync(pair, "C", length: 4, count: 2, token);

        Assert.Equal(ItemAcknowledgement.PermissionDenied, (await pair.AckAsync(17, Part("A", "ab", 1, 2, itemLength: 4), token)).Acknowledgement);
        Assert.True((await pair.AckAsync(17, Part("B", "cd", 2, 2, itemLength: 4), token)).IsAccepted);

        // The one that is whole made room as well.
        await AgreeAsync(pair, "D", length: 4, count: 2, token);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_part_the_other_end_wants_again_is_sent_again_and_not_for_ever()
    {
        var token = TestContext.Current.CancellationToken;
        var again = 2;
        List<uint> indexes = [];
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup
        {
            HostOptions = new ItemTransferOptions { PartSize = 1, MaximumRetries = 2, RetryDelay = TimeSpan.FromSeconds(5) },
            Script = (function, body) =>
            {
                if (function == 17)
                {
                    lock (indexes)
                    {
                        indexes.Add(body![4].FirstValue<uint>());
                    }
                }

                return function == 17 && body![4].FirstValue<uint>() == 2 && Interlocked.Decrement(ref again) >= 0 ? Ack(32) : Ack(0);
            },
        });

        var sending = pair.Host.SendInPartsAsync(Items.Of("A", "ab"), token).AsTask();

        await RunClockAsync(pair, sending);

        Assert.True((await sending).IsAccepted);
        Assert.Equal([1u, 2, 2, 2, 0], indexes);

        Volatile.Write(ref again, 100);
        indexes.Clear();
        sending = pair.Host.SendInPartsAsync(Items.Of("A", "ab"), token).AsTask();

        await RunClockAsync(pair, sending);

        Assert.Equal(ItemAcknowledgement.TryAgain, (await sending).Acknowledgement);
        Assert.Equal([1u, 2, 2, 2, uint.MaxValue], indexes);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_refused_part_is_the_last_and_the_other_end_is_told(bool sendsMarkers)
    {
        var token = TestContext.Current.CancellationToken;
        List<uint> indexes = [];
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup
        {
            HostOptions = new ItemTransferOptions { PartSize = 1, SendsMarkers = sendsMarkers },
            Script = (function, body) =>
            {
                if (function != 17)
                {
                    return Ack(0);
                }

                var index = body![4].FirstValue<uint>();
                indexes.Add(index);

                return index == 2 ? Ack(11, "full") : Ack(0);
            },
        });

        var reply = await pair.Host.SendInPartsAsync(Items.Of("A", "abc"), token);

        Assert.Equal(ItemReply.Refused(ItemAcknowledgement.NoSpace, "full"), reply);
        Assert.Equal(sendsMarkers ? [1u, 2, uint.MaxValue] : [1u, 2], indexes);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_answer_to_the_end_is_the_answer()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup
        {
            Script = static (function, body) => function == 17 && body![4].FirstValue<uint>() == 0 ? Ack(9, "not a program") : Ack(0),
        });

        Assert.Equal(ItemAcknowledgement.InvalidContent, (await pair.Host.SendInPartsAsync(Items.Of("A", "abc"), token)).Acknowledgement);
    }

    [Fact(Timeout = 15_000)]
    public async Task Cancelling_tells_the_other_end()
    {
        var token = TestContext.Current.CancellationToken;
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(token);
        List<uint> indexes = [];
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup
        {
            HostOptions = new ItemTransferOptions { PartSize = 1 },
            Script = (function, body) =>
            {
                if (function == 17)
                {
                    lock (indexes)
                    {
                        indexes.Add(body![4].FirstValue<uint>());
                    }

                    cancel.Cancel();
                }

                return Ack(0);
            },
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await pair.Host.SendInPartsAsync(Items.Of("A", "abc"), cancel.Token));
        await ItemPair.WaitUntilAsync(() => Read().Contains(uint.MaxValue), "the other end to be told");

        Assert.Equal(1u, Read()[0]);

        uint[] Read()
        {
            lock (indexes)
            {
                return [.. indexes];
            }
        }
    }

    // ------------------------------------------------------------------ an item this end asked for

    [Fact(Timeout = 15_000)]
    public async Task One_that_never_comes_is_given_up_and_can_be_asked_for_again()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup
        {
            HostOptions = new ItemTransferOptions { PartTimeout = TimeSpan.FromSeconds(30) },
            Script = static (_, _) => Grant("A", 4, 2),
        });

        var asking = pair.Host.RequestInPartsAsync(Items.Program, "A", token).AsTask();
        await ItemPair.WaitUntilAsync(() => pair.Witness.Seen.Any(static seen => seen.Function == 16), "the grant");

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await pair.Host.RequestInPartsAsync(Items.Program, "A", token));

        // A part is a reason to wait again. Real time passes too, so that the grant has been read.
        await PartAsync(pair, "ab", 1);
        pair.Clock.Advance(TimeSpan.FromSeconds(29));
        await PartAsync(pair, "ab", 1);
        pair.Clock.Advance(TimeSpan.FromSeconds(29));
        await Task.Delay(50, token);
        Assert.False(asking.IsCompleted);

        await RunClockAsync(pair, asking);
        await Assert.ThrowsAsync<TimeoutException>(async () => await asking);

        asking = pair.Host.RequestInPartsAsync(Items.Program, "A", token).AsTask();
        await ItemPair.WaitUntilAsync(() => pair.Witness.Seen.Count(static seen => seen.Function == 16) == 2, "the second grant");
        await PartAsync(pair, "ab", 1);
        await PartAsync(pair, "cd", 2);

        Assert.Equal("abcd", (await asking).Item!.Content.Text());

        // The end that follows is answered yes, though the item went to nobody's store.
        await PartAsync(pair, "", 0);
    }

    [Fact(Timeout = 15_000)]
    public async Task One_the_other_end_gives_up_or_breaks_is_no_item()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup { Script = static (_, _) => Grant("A", 4, 2) });

        foreach (var (last, words) in new[]
        {
            (Part("A", "", uint.MaxValue, 2, itemLength: 4), "gave up"),
            (Part("A", "cd", 3, 2, itemLength: 4), "Part 3"),
            (Part("A", "cd", 2, 2, length: 9, itemLength: 4), "could not be read"),
        })
        {
            var asking = pair.Host.RequestInPartsAsync(Items.Program, "A", token).AsTask();

            await ItemPair.WaitUntilAsync(() => asking.IsCompleted || pair.Witness.Seen.Last().Function == 16, "the grant");
            await PartAsync(pair, "ab", 1);

            using var primary = new SecsMessage(21, 17, replyExpected: true) { Item = last };
            using var reply = await pair.MachineLink.SendAsync(primary, token);

            Assert.Contains(words, (await Assert.ThrowsAsync<SecsException>(async () => await asking)).Message, StringComparison.Ordinal);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task Parts_that_are_not_what_was_promised_are_no_item()
    {
        var token = TestContext.Current.CancellationToken;
        await using var other = await ItemPair.OpenAsync(new ItemPair.Setup { Script = static (_, _) => Grant("A", 4, 2) });

        var asking = other.Host.RequestInPartsAsync(Items.Program, "A", token).AsTask();
        await ItemPair.WaitUntilAsync(() => other.Witness.Seen.Any(static seen => seen.Function == 16), "the grant");

        using var primary = new SecsMessage(21, 17, replyExpected: true) { Item = Part("A", "abc", 1, 2, itemLength: 5) };
        using var reply = await other.MachineLink.SendAsync(primary, token);

        await Assert.ThrowsAsync<SecsException>(async () => await asking);

        await using var none = await ItemPair.OpenAsync(new ItemPair.Setup { Script = static (_, _) => Grant("A", 4, 0) });
        await Assert.ThrowsAsync<SecsException>(async () => await none.Host.RequestInPartsAsync(Items.Program, "A", token));

        await using var empty = await ItemPair.OpenAsync(new ItemPair.Setup { Script = static (_, _) => Grant("A", 0, 0) });
        Assert.Equal(0, (await empty.Host.RequestInPartsAsync(Items.Program, "A", token)).Item!.Content.Length);
    }

    [Fact(Timeout = 15_000)]
    public async Task One_on_its_way_is_not_sent_twice_nor_offered()
    {
        var token = TestContext.Current.CancellationToken;
        var item = Items.Of("A", "abcd");
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup
        {
            MachineStore = Items.Store(item),
            MachineOptions = new ItemTransferOptions { PartSize = 1, SendsMarkers = false },
        });

        // Asked for by hand, so that this end takes no part and the first one is refused.
        using (var granted = await pair.SendAsync(15, SecsItem.L(SecsItem.A(Items.Program), SecsItem.A("A")), token))
        {
            Assert.Equal(4u, granted.Item![6].FirstValue<uint>());
        }

        await ItemPair.WaitUntilAsync(() => pair.MachineLog.From(LogLevel.Warning).Any(static line => line.Contains("refused it", StringComparison.Ordinal)), "the refusal to be logged");

        // Then it is not on its way any more. The log is written just before, so this may take a moment.
        ItemData? data = null;
        await ItemPair.WaitUntilAsync(() => (data = pair.Host.RequestInPartsAsync(Items.Program, "A", token).AsTask().GetAwaiter().GetResult()).IsAccepted, "the item");
        Assert.Equal("abcd", data!.Item!.Content.Text());
    }

    [Fact(Timeout = 15_000)]
    public async Task While_an_item_goes_the_same_one_is_busy_and_everything_else_is_answered()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await ItemPair.OpenAsync(new ItemPair.Setup
        {
            MachineStore = Items.Store(Items.Of("A", "ab")),
            MachineOptions = new ItemTransferOptions { PartSize = 1, RetryDelay = TimeSpan.FromHours(1) },
            HostStore = new SlowStore(),
        });

        var asking = pair.Machine.SendInPartsAsync(Items.Of("S", "s"), token).AsTask();
        await ItemPair.WaitUntilAsync(() => ((SlowStore)pair.HostStore).IsSaving, "the host to be held");

        // The host's handler is held, so the parts of A wait for it, and the machine goes on answering.
        using (var granted = await pair.SendAsync(15, SecsItem.L(SecsItem.A(Items.Program), SecsItem.A("A")), token))
        {
            Assert.Equal(0, granted.Item![0].FirstValue<byte>());
        }

        using (var busy = await pair.SendAsync(15, SecsItem.L(SecsItem.A(Items.Program), SecsItem.A("A")), token))
        {
            Assert.Equal((byte)ItemAcknowledgement.Busy, busy.Item![0].FirstValue<byte>());
        }

        Assert.Single((await pair.Host.ListAsync(Items.Program, token)).Items);

        ((SlowStore)pair.HostStore).Go();
        Assert.True((await asking).IsAccepted);
    }

    private static async Task AgreeAsync(ItemPair pair, string id, uint length, uint count, CancellationToken token)
        => Assert.Equal(ItemReply.Accepted, await pair.AckAsync(13, Agreement(id, length, count), token));

    private static SecsItem Agreement(string id, uint length, uint count)
        => SecsItem.L(SecsItem.A(Items.Program), SecsItem.A(id), SecsItem.U4(length), SecsItem.A("V"), SecsItem.U4(count));

    private static SecsItem Ack(byte code, string error = "") => SecsItem.L(SecsItem.B(code), SecsItem.A(error));

    private static SecsItem Grant(string id, uint length, uint count)
        => SecsItem.L(
            SecsItem.B(0),
            SecsItem.A(string.Empty),
            SecsItem.A(Items.Program),
            SecsItem.A(id),
            SecsItem.U4(length),
            SecsItem.A("V"),
            SecsItem.U4(count));

    /// <summary>Has the machine send the host a part of the item A, which has four bytes in two parts.</summary>
    private static async Task PartAsync(ItemPair pair, string bytes, uint index)
    {
        using var primary = new SecsMessage(21, 17, replyExpected: true) { Item = Part("A", bytes, index, 2, itemLength: 4) };
        using var reply = await pair.MachineLink.SendAsync(primary, TestContext.Current.CancellationToken);

        Assert.Equal(0, reply.Item![0].FirstValue<byte>());
    }

    /// <summary>Moves the clock until something is done, because when it starts to wait cannot be seen.</summary>
    private static Task RunClockAsync(ItemPair pair, Task what)
        => ItemPair.WaitUntilAsync(
            () =>
            {
                pair.Clock.Advance(TimeSpan.FromMilliseconds(500));

                return what.IsCompleted;
            },
            "the clock to be enough");

    /// <summary>A store that holds whoever saves until it is told to go on.</summary>
    private sealed class SlowStore : IItemStore
    {
        private readonly ItemInMemoryStore _inner = Items.Store();
        private readonly TaskCompletionSource _go = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private volatile bool _isSaving;

        public bool IsSaving => _isSaving;

        public void Go() => _go.SetResult();

        public ValueTask<IReadOnlyList<ItemType>> GetTypesAsync(CancellationToken cancellationToken) => _inner.GetTypesAsync(cancellationToken);

        public ValueTask<ItemListing> ListAsync(string type, CancellationToken cancellationToken) => _inner.ListAsync(type, cancellationToken);

        public ValueTask<ItemReply> InquireAsync(ItemDescription item, CancellationToken cancellationToken) => _inner.InquireAsync(item, cancellationToken);

        public async ValueTask<ItemReply> SaveAsync(Item item, CancellationToken cancellationToken)
        {
            _isSaving = true;
            await _go.Task;

            return await _inner.SaveAsync(item, cancellationToken);
        }

        public ValueTask<ItemData> GetAsync(string type, string id, CancellationToken cancellationToken) => _inner.GetAsync(type, id, cancellationToken);

        public ValueTask<ItemDeletion> DeleteAsync(string type, IReadOnlyList<string>? ids, CancellationToken cancellationToken) => _inner.DeleteAsync(type, ids, cancellationToken);
    }
}
