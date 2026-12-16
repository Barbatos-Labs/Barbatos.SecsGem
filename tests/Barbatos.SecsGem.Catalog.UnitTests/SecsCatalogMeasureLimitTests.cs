// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Catalog.UnitTests;

/// <summary>
/// What the measures can and cannot decide, measured once rather than per stream.
/// </summary>
/// <remarks>
/// <para>
/// Three chapters produced three new measures in a row - the rival spellings' used-definition
/// flag, the tail-divergent twin, and the question of which end writes an undefined field and
/// which end reads it - and each was applied to the one stream that produced it. This file is the
/// sweep that applied all three to every refusal left in the repository, and its findings are
/// about the measures rather than about any stream.
/// </para>
/// <para>
/// <strong>The headline is that two of the three do not scale into verdicts.</strong> The
/// tail-divergent twin pairs a used name with any definition sharing a long stem, and most of those
/// pairs are family members rather than rival spellings - so it marks a place to look and settles
/// nothing. The producer-and-reader question does decide, and it decides more than the stream it
/// came from: it is why no blocked transfer is implemented here, which had been argued from an
/// item count.
/// </para>
/// </remarks>
public class SecsCatalogMeasureLimitTests
{
    private static SecsStreamInfo Stream(byte number)
    {
        Assert.True(SecsCatalog.TryGetStream(number, out var stream), $"S{number}");
        return stream!;
    }

    private static SecsDataItemInfo Item(string name)
    {
        Assert.True(SecsCatalog.TryGetDataItem(name, out var item), name);
        return item!;
    }

    [Fact]
    public void The_tail_divergent_twin_is_a_flag_and_not_a_reading()
    {
        // Run mechanically over every undefined name, the twin measure reports ten pairs and would
        // call a format "agreed" whenever the candidates share one. That is how it reads the
        // recipe attribute rows: RCPATTRNAME and RCPATTRVAL both have RCPATTRID and RCPATTRDATA as
        // twins, and all four names are an A[n], so the measure says the format is settled.
        foreach (var name in (string[])["RCPATTRID", "RCPATTRDATA"])
        {
            Assert.Equal("A", Item(name).FormatToken);
            Assert.True(Item(name).IsNamedByNoMessage, name);
        }

        Assert.False(SecsCatalog.TryGetDataItem("RCPATTRNAME", out _));
        Assert.False(SecsCatalog.TryGetDataItem("RCPATTRVAL", out _));

        // And the pairing is nonsense in half of those cases, which is the finding: RCPATTRVAL
        // against RCPATTRID pairs a VALUE with an IDENTIFIER, and RCPATTRNAME against RCPATTRDATA
        // pairs a NAME with DATA. A long shared stem says the two names are in one family, not
        // that either is a spelling of the other - so a twin cannot be read the way a rival can,
        // where RCPIDNEW really is RCPNEWID's letters in another order.
        //
        // The rival measure's own relations are textual and exact, which is why they can be read:
        var rename = Assert.Single(
            SecsCatalog.Provenance.RivalSpellings,
            rival => rival is { UsedName: "RCPIDNEW", DefinedName: "RCPNEWID" });

        Assert.Equal(SecsNameRelation.Anagram, rename.Relation);
        Assert.Equal(
            string.Concat("RCPIDNEW".Order()),
            string.Concat(rename.DefinedName.Order()));
    }

    [Fact]
    public void An_undefined_field_is_safe_to_carry_only_where_its_writer_reads_it_back()
    {
        var twenty = Stream(20).Messages.ToDictionary(message => message.Function);
        var fifteen = Stream(15).Messages.ToDictionary(message => message.Function);

        // Stream 20's lock is stream 15's lock, and the measure that let stream 15's in says so:
        // the machine mints a token in the reply and reads the same token back in the next
        // primary, so nothing in between needs to know what it is.
        Assert.Equal<string[]>(["RMACK", "LOCKID"], [.. twenty[22].DataItems]);
        Assert.Equal<string[]>(["RCPSPEC", "RCPID", "LOCKID"], [.. twenty[23].DataItems]);
        Assert.Equal<string[]>(["RMACK", "RCPLOCKID"], [.. fifteen[24].DataItems]);
        Assert.Equal<string[]>(["RCPSPEC", "RCPID", "RCPLOCKID"], [.. fifteen[25].DataItems]);

        // And stream 20's carries one field more: an OWNERID the HOST writes. This comment used to
        // say the machine has to read it, that it failed the test the token passes, and that the
        // same field kept S15F49's owner out. Both rows are served now, on the test's own words:
        // the question is which end must READ the field. Nothing in the reference reads S15F49's
        // owner back, and S20F26 reads S20F21's back to a host - so in both cases the end that
        // reads it is an end that writes it, and the machine only keeps the item.
        Assert.Equal<string[]>(["RCPSPEC", "RCPID", "OWNERID"], [.. twenty[21].DataItems]);
        Assert.Equal<string[]>(["RCPSPEC", "RCPID"], [.. fifteen[23].DataItems]);

        foreach (var name in (string[])["LOCKID", "OWNERID", "RCPLOCKID"])
        {
            Assert.False(SecsCatalog.TryGetDataItem(name, out _), name);
        }
    }

    [Fact]
    public void Which_is_also_why_the_blocked_transfers_were_refused_and_why_that_was_not_the_reason()
    {
        // The standing refusal of every blocked transfer was argued from a count: all seven of the
        // catalogue's block-transfer items are undefined. True, and the same is true of a lock
        // token. What separates them is the direction - and what that sentence never asked is
        // whether the field's format could be READ, because a field whose format reads needs no
        // opacity. Three of the five rows below are served now for exactly that: S21F9 and S21F11
        // off stream 21's ITEM family, and S8F9 because BLKNUM is one item and that family's
        // reading of it is the reference's, not stream 21's. See SecsCatalogRefusalPartitionTests.
        var rows = new (byte Stream, byte Function, string Name)[]
        {
            (8, 7, "BLKNUM"),
            (8, 9, "BLKNUM"),
            (13, 9, "BLKNUM"),
            (21, 9, "BLKSIZE"),
            (21, 11, "BLKNUM"),
        };

        foreach (var (stream, function, name) in rows)
        {
            var row = Assert.Single(Stream(stream).Messages, message => message.Function == function);

            Assert.Contains(name, row.DataItems);
            Assert.False(SecsCatalog.TryGetDataItem(name, out _), name);

            // Every one is in a PRIMARY, which is the point: a block number is written by the end
            // that is sending and read by the end that is receiving, so it is the one thing an
            // opaque field cannot be - a value the other end has to understand. A lock token never
            // leaves the hand that wrote it.
            Assert.True(row.IsPrimary, $"S{stream}F{function}");
        }

        // And the one blocked row whose payload travels the other way fails for the same reason
        // read backwards: S21F19's CHKSUM is a value the receiver must COMPUTE and compare, so
        // carrying it untouched is useless rather than lossless.
        var complete = Assert.Single(Stream(21).Messages, message => message.Function == 19);

        Assert.Contains("CHKSUM", complete.DataItems);
    }

    [Fact]
    public void Every_refusal_left_in_three_streams_is_one_the_item_measures_are_silent_on()
    {
        // The other end of the sweep: these rows have no undefined item at all, so nothing the
        // dictionary can say will decide them. There are five, in three streams, and after the
        // chapter that retired the stream-level measure each is refused on a name or on a firmer
        // row - both of which are about the row itself:
        //
        //   S7F21                a name whose OBJECT has no second instance anywhere - two of the
        //                        reference's 524 rows say Reference and they are this pair - and a
        //                        reply that is nothing but an acknowledgement, so serving it would
        //                        answer "done" to an instruction nobody defined
        //   S17F9, S17F13        the trace request and the trace reset, both of which S2F23 does -
        //                        the reference's definition where these are its illustrations, and
        //                        S2F24 answers with six codes where S17F14 would add free text
        //   S20F17, S20F33       the delete and the namespace create this repository already serves
        //                        at S15F13 and S15F15, item for item
        //
        // S20F15 used to sit beside them, readable without being gap-free and refused because its
        // atomicity was said to be invisible behind RMACK's single refusal code - which is as true
        // of the rename and the copy served at S15F19 and S15F21. It is served.
        //
        // Two earlier rows were refused on a SHAPE and both have since been served, so that kind
        // of reason is gone from the gap-free rows: S6F25 by asking why its sibling's body exceeds
        // its record, and S7F35 by asking which item its own row names where its siblings' do not.
        //
        // Stream 7 is the extreme case and the reason the rule exists: ALL TWENTY-TWO of its
        // pairs are gap-free, so "every item in this row is defined" was true of all six of its
        // refusals and discriminated none of them.
        Assert.Equal(22, Stream(7).Messages.Count(message => message.IsPrimary));
        Assert.Equal(22, CleanPairs(7).Count());

        // Stream 6 has seven and every one is served now. S6F25 was the last out and the figure
        // is why: S6F27 beside it has the identical item list and was already served, so nothing
        // the dictionary says could separate them and the shape had to decide.
        Assert.Equal<byte[]>([1, 3, 5, 15, 19, 25, 27], [.. CleanPairs(6)]);

        // Streams 17 and 20 have two each and all four are refused because a row this repository
        // already answers does the same job - which is about these rows and not about their
        // streams, and is what replaced the routing-table reading.
        Assert.Equal<byte[]>([9, 13], [.. CleanPairs(17)]);
        Assert.Equal<byte[]>([17, 33], [.. CleanPairs(20)]);

        // And stream 1's twelve, every one of which is served now that S1F9 is in: it was the
        // last gap-free row in the repository refused on an item at all.
        Assert.Equal<byte[]>([1, 3, 5, 7, 9, 11, 13, 15, 17, 19, 21, 23], [.. CleanPairs(1)]);
    }

    private static IEnumerable<byte> CleanPairs(byte number)
    {
        var stream = Stream(number);
        var byFunction = stream.Messages.ToDictionary(message => message.Function);

        return stream.Messages
            .Where(message => message.IsPrimary
                && message.ReplyFunction is { } reply
                && byFunction.ContainsKey(reply)
                && message.DataItems.Concat(byFunction[reply].DataItems)
                    .All(name => SecsCatalog.TryGetDataItem(name, out _)))
            .Select(message => message.Function);
    }
}
