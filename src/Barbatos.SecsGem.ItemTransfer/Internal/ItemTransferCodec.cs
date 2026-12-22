// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;

namespace Barbatos.SecsGem.ItemTransfer;

/// <summary>
/// Every stream 21 body this package sends or reads, in one place.
/// </summary>
/// <remarks>
/// <para>
/// One end goes through this class, and that end is both ends: every row of stream 21 is marked as
/// travelling either way, so the same class writes a request and reads one.
/// </para>
/// <para>
/// <strong>What the provenance is.</strong> Not one of stream 21's twenty rows is a definition. Of
/// the eighteen item names it uses, seven are defined - and the split across the pairs is sharp
/// enough to have decided what this package implements:
/// </para>
/// <code>
/// ITEMID     A     defined, and named by no other stream - stream 21's own vocabulary
/// ITEMTYPE   A     defined, likewise
/// ATTRID     A     defined, and E39's - streams 1, 14 and 21 name it
/// ATTRDATA   L     defined, and E39's likewise
/// DATAID     U4    defined, and named by seven streams
/// LENGTH     U4    defined, and named by eight
/// GRANT      B     defined, four codes and a reserved range
/// ITEMDATA   --    undefined, named by stream 21 alone - carried as the encoded item
/// ACKC21     --    undefined, as are ABTACK and DELACK: zero is accepted, off 41 of 42 siblings
/// </code>
/// <para>
/// <strong>Three pairs need no inference at all</strong> - the directory, the attributes and the
/// transfer request - which is the first time in this repository that a stream has split that
/// cleanly. The attributes body follows <strong>S14F2's nesting</strong> rather than one this
/// package invented, because <c>ATTRID</c> and <c>ATTRDATA</c> are stream 14's items and
/// <c>Barbatos.SecsGem.Objects</c> already writes them that way.
/// </para>
/// <para>
/// <strong>What is left out, and the measurement.</strong> S21F13/F14, the transfer status, turns
/// on <c>XFRSTAT</c>, a status with no family to read it off - the blocked transfer itself, S21F9
/// to S21F12, is served off this stream's own <c>ITEM</c> family, below. S21F19/F20, the
/// transfer complete, needs <c>CHKSUM</c> and <c>XFRACK</c>, both undefined - and a checksum is
/// the one value carrying it opaquely does not rescue, because what two ends have to agree on is
/// the algorithm and the span, and the reference gives neither of those for any of the three
/// spellings it lists.
/// </para>
/// <para>
/// <strong>Nesting is the one thing a flat item list cannot pin down</strong>, so the readers are
/// more generous than the writers.
/// </para>
/// </remarks>
internal static class ItemTransferCodec
{
    // ------------------------------------------------------------------ the directory

    /// <summary>S21F1 - a bare <c>ITEMTYPE</c>. Empty asks for every kind.</summary>
    internal static SecsItem DirectoryRequestBody(string itemType)
        => SecsItem.A(itemType).Named("ITEMTYPE");

    /// <summary>Reads S21F1, descending into a list of one.</summary>
    internal static bool TryReadDirectoryRequest(SecsItem? item, out string itemType)
    {
        itemType = string.Empty;

        if (item is null)
        {
            return false;
        }

        if (item.IsList)
        {
            // A zero-length list is a machine asking for everything without an item to say it
            // with, which is the same question as an empty ITEMTYPE.
            return item.Count == 0 || (item.Count == 1 && TryReadDirectoryRequest(item.Items[0], out itemType));
        }

        // Empty asks for every kind, so a type that is there and is not a word is not that.
        return TryReadWord(item, out itemType);
    }

    /// <summary>S21F2 - <c>L,n { L,3 { ITEMID, ITEMTYPE, LENGTH } }</c>.</summary>
    internal static SecsItem DirectoryBody(IReadOnlyList<Item>? items)
    {
        if (items is null || items.Count == 0)
        {
            return SecsItem.L();
        }

        var entries = new SecsItem[items.Count];

        for (var i = 0; i < items.Count; i++)
        {
            entries[i] = SecsItem.L(
                SecsItem.A(items[i].Id).Named("ITEMID"),
                SecsItem.A(items[i].Type).Named("ITEMTYPE"),
                (items[i].Length is { } length ? SecsItem.U4(length) : SecsItem.U4()).Named("LENGTH"));
        }

        return SecsItem.L(entries);
    }

    /// <summary>Reads S21F2, nested or flat.</summary>
    /// <returns><see langword="false"/> when an entry is short, or names no item.</returns>
    /// <remarks>
    /// <strong>A directory of n is n, or no answer.</strong> An entry with no identifier used to be
    /// dropped, because an item nobody can name is not an item. Nor is a listing without it the
    /// listing the other end sent: what is missing from a directory is what that end does not have,
    /// and a peer sends it again. The length is a different matter - it is reported, so one that
    /// cannot be read is <see langword="null"/> and the entry stays.
    /// </remarks>
    internal static bool TryReadDirectory(SecsItem? body, out List<Item> items)
    {
        items = [];

        if (body is null || body.Count == 0)
        {
            return true;
        }

        if (Entries(body, 3) is not { } entries)
        {
            return false;
        }

        foreach (var entry in entries)
        {
            var id = Word(entry[0]);

            if (id.Length == 0)
            {
                items = [];
                return false;
            }

            items.Add(new Item
            {
                Id = id,
                Type = Word(entry[1]),
                Length = TryReadU4(entry[2], out var length) ? length : null,
            });
        }

        return true;
    }

    // ----------------------------------------------------------------- the attributes

    /// <summary>S21F3 - <c>L,2 { ITEMID, L,n { ATTRID } }</c>.</summary>
    internal static SecsItem AttributeRequestBody(ItemAttributeRequest request)
    {
        var names = new SecsItem[request.Attributes.Count];

        for (var i = 0; i < request.Attributes.Count; i++)
        {
            names[i] = SecsItem.A(request.Attributes[i]).Named("ATTRID");
        }

        return SecsItem.L(
            SecsItem.A(request.ItemId).Named("ITEMID"),
            SecsItem.L(names));
    }

    /// <summary>Reads S21F3.</summary>
    /// <remarks>
    /// <strong>Every <c>ATTRID</c> the host sent is one name asked for</strong>, including one that
    /// reads empty - a zero-length or padded <c>A</c>, or a list where a name should be - which
    /// names an attribute nothing has. Those used to be dropped, and so was a bare <c>ATTRID</c>
    /// where a list of one was expected, and either way a request for one attribute could come
    /// out as the empty list: which is every attribute the item has, stream 14's reading of the
    /// same item. Only the host's own zero-length list, or no list at all, means every.
    /// </remarks>
    internal static bool TryReadAttributeRequest(SecsItem? body, out ItemAttributeRequest? request)
    {
        request = null;

        if (body is null || !body.IsList || body.Count == 0)
        {
            return false;
        }

        var itemId = Word(body.Items[0]);

        if (itemId.Length == 0)
        {
            return false;
        }

        List<string> names = [];

        if (body.Count > 1)
        {
            var requested = body.Items[1];

            if (!requested.IsList)
            {
                // A bare name where a list of one was expected - the tolerance every list reader
                // in this package has.
                names.Add(Word(requested));
            }
            else
            {
                foreach (var name in requested.Items)
                {
                    names.Add(Word(name));
                }
            }
        }

        request = new ItemAttributeRequest { ItemId = itemId, Attributes = names };
        return true;
    }

    /// <summary>S21F4 - <c>L,2 { ITEMID, L,n { L,2 { ATTRID, ATTRDATA } } }</c>.</summary>
    /// <remarks>
    /// <para>
    /// The nesting is S14F2's, because <c>ATTRID</c> and <c>ATTRDATA</c> are stream 14's items and
    /// <c>Barbatos.SecsGem.Objects</c> writes them that way. A flat item list cannot say this, so
    /// the shape comes from the stream that owns the vocabulary rather than from here.
    /// </para>
    /// <para>
    /// <strong>Every value is copied in, because an item handed to a message becomes that
    /// message's.</strong> A store hands back its own item - <c>ItemInMemoryStore</c> keeps the one
    /// its caller built - and a reply is disposed once it has been sent, which disposes its
    /// children: an attribute past <see cref="SecsCodecOptions.PooledPayloadThreshold"/> would have
    /// had its buffer handed back to the pool after the first S21F3 and lent out again before the
    /// second. This package's own remarks described that hazard for four chapters and left it to
    /// the caller, which was never a lifetime a caller could honour - the reply is the library's.
    /// </para>
    /// <para>
    /// <strong>The copy is here rather than in the two stores shipped with this package</strong>
    /// because <see cref="IItemStore"/> is public: a store an application writes cannot be made to
    /// keep bytes, and this is the one place every store's answer passes through on its way to a
    /// message.
    /// </para>
    /// <para>
    /// It stayed invisible until a sweep went looking, for the reason the same defect in
    /// <c>Barbatos.SecsGem.Recipes</c> did: <strong>text never borrows.</strong> An <c>A[n]</c>
    /// decodes into a string that owns nothing, and every test of this pair set text.
    /// </para>
    /// </remarks>
    internal static SecsItem AttributeBody(string itemId, IReadOnlyList<ItemAttribute>? attributes)
    {
        var entries = new SecsItem[attributes?.Count ?? 0];

        for (var i = 0; i < entries.Length; i++)
        {
            entries[i] = SecsItem.L(
                SecsItem.A(attributes![i].Name).Named("ATTRID"),
                SecsItem.Decode(attributes[i].Value.ToByteArray()).Named("ATTRDATA"));
        }

        return SecsItem.L(
            SecsItem.A(itemId).Named("ITEMID"),
            SecsItem.L(entries));
    }

    /// <summary>Reads S21F4.</summary>
    /// <returns>
    /// <see langword="false"/> when it is not an attribute list, or an attribute in it has no name
    /// or no value. It used to be left out, and an attribute missing from the answer is one the
    /// item does not have - <c>Barbatos.SecsGem.Objects</c> refuses the same two items the same way.
    /// </returns>
    internal static bool TryReadAttributes(
        SecsItem? body,
        out string itemId,
        out List<(string Name, SecsItem Value)> attributes)
    {
        itemId = string.Empty;
        attributes = [];

        if (body is null || !body.IsList || body.Count == 0)
        {
            return false;
        }

        if (!TryReadWord(body.Items[0], out itemId))
        {
            return false;
        }

        if (body.Count == 1 || body.Items[1].Count == 0)
        {
            return true;
        }

        if (Entries(body.Items[1], 2) is not { } entries)
        {
            return false;
        }

        foreach (var entry in entries)
        {
            var name = Word(entry[0]);

            if (name.Length == 0)
            {
                attributes = [];
                return false;
            }

            attributes.Add((name, entry[1]));
        }

        return true;
    }

    // ------------------------------------------------------------------ the transfer

    /// <summary>S21F5 - <c>L,3 { ITEMID, DATAID, LENGTH }</c>.</summary>
    internal static SecsItem TransferRequestBody(ItemTransferRequest request)
        => SecsItem.L(
            SecsItem.A(request.ItemId).Named("ITEMID"),
            SecsItem.U4(request.DataId).Named("DATAID"),
            SecsItem.U4(request.Length).Named("LENGTH"));

    /// <summary>Reads S21F5. A body short of its length reads as a length of zero.</summary>
    internal static bool TryReadTransferRequest(SecsItem? body, out ItemTransferRequest? request)
    {
        request = null;

        if (body is null || !body.IsList || body.Count < 2)
        {
            return false;
        }

        var itemId = Word(body.Items[0]);

        if (itemId.Length == 0)
        {
            return false;
        }

        // A correlation number and a length that are there are read as themselves or refuse the
        // request: nought is a correlation number, and a length nobody declared is not nought.
        var length = 0u;

        if (!TryReadU4(body.Items[1], out var dataId) || (body.Count > 2 && !TryReadU4(body.Items[2], out length)))
        {
            return false;
        }

        request = new ItemTransferRequest
        {
            ItemId = itemId,
            DataId = dataId,
            Length = length,
        };

        return true;
    }

    /// <summary>S21F7 - <c>L,3 { ITEMID, DATAID, ITEMDATA }</c>.</summary>
    /// <remarks>
    /// The same three-item shape stream 13's S13F3 has - an identifier, a correlation number and a
    /// payload - which is a coincidence of design rather than a route: both payloads are undefined,
    /// so neither stream can read a format off the other.
    /// </remarks>
    internal static SecsItem DataBody(string itemId, uint dataId, SecsItem? data)
        => SecsItem.L(
            SecsItem.A(itemId).Named("ITEMID"),
            SecsItem.U4(dataId).Named("DATAID"),
            (data ?? SecsItem.L()).Named("ITEMDATA"));

    /// <summary>Reads S21F7.</summary>
    /// <remarks>
    /// Exactly three items, and deliberately no tolerance for two: the second of two could be the
    /// correlation number or the data, and <c>ITEMDATA</c> has no format to tell them apart by.
    /// </remarks>
    internal static bool TryReadData(
        SecsItem? body,
        out string itemId,
        out uint dataId,
        out ItemPayload? data)
    {
        itemId = string.Empty;
        dataId = 0;
        data = null;

        if (body is null || !body.IsList || body.Count < 3)
        {
            return false;
        }

        itemId = Word(body.Items[0]);

        if (itemId.Length == 0)
        {
            return false;
        }

        if (!TryReadU4(body.Items[1], out dataId))
        {
            return false;
        }

        data = ItemPayload.From(body.Items[2]);

        return true;
    }

    /// <summary>S21F15 - <c>L,2 { ITEMID, DATAID }</c>.</summary>
    /// <summary>S21F9 - <c>L,3 { ITEMID, DATAID, BLKSIZE }</c>.</summary>
    /// <remarks>
    /// <para>
    /// <strong>Every name in the blocked half reads off this stream's own family, and that is why
    /// the pair could be served.</strong> The reference refuses to define <c>BLKNUM</c>,
    /// <c>BLKEND</c>, <c>BLKSIZE</c> or <c>BLKACK</c> - but it <em>does</em> define seven
    /// <c>ITEM*</c> items that describe exactly this transfer and that <strong>no row names</strong>:
    /// <c>ITEMPART</c> a <c>B</c>, <c>ITEMPARTLENGTH</c> a <c>U4[1]</c>, <c>ITEMPARTCOUNT</c> and
    /// <c>ITEMINDEX</c> and <c>ITEMLENGTH</c> <c>U4</c>s, <c>ITEMACK</c> a <c>B[1]</c>, and
    /// <c>ITEMERROR</c> a <c>U1</c>. So <c>BLKSIZE</c> is <c>ITEMPARTLENGTH</c> and
    /// <c>BLKNUM</c> is <c>ITEMINDEX</c>, by the route <c>SPACEAVAIL</c> reads off
    /// <c>RMSPACE</c> and <c>CJID</c> read off <c>CTLJOBID</c>.
    /// </para>
    /// <para>
    /// <strong>Streams 8 and 13 have no such family</strong>: the whole of stream 8's <c>CP*</c>
    /// vocabulary is <c>CPNAME</c> and <c>CPVAL</c>, two remote-command parameters, and stream 13's
    /// <c>DS*</c> is an identifier, a name and a period. That kept their blocked halves out for nine
    /// chapters as a <strong>shared gap</strong>, and it was a sentence about a stream where the gap
    /// is an item: <c>BLKNUM</c> is one entry three streams name, so the <c>U4</c> read here is the
    /// reading wherever it is named. <c>Barbatos.SecsGem.ControlPrograms</c> writes S8F7's, S8F9's
    /// and S8F10's that way, and <c>BLKEND</c> as the <c>BOOLEAN</c> this codec writes.
    /// </para>
    /// </remarks>
    internal static SecsItem BlockRequestBody(ItemBlockRequest request)
        => SecsItem.L(
            SecsItem.A(request.ItemId).Named("ITEMID"),
            SecsItem.U4(request.DataId).Named("DATAID"),
            SecsItem.U4(request.BlockSize).Named("BLKSIZE"));

    /// <summary>Reads S21F9.</summary>
    /// <returns>Whether an identifier was there.</returns>
    internal static bool TryReadBlockRequest(SecsItem? body, out ItemBlockRequest? request)
    {
        request = null;

        if (body is null || !body.IsList || body.Count < 2)
        {
            return false;
        }

        var itemId = Word(body.Items[0]);

        if (itemId.Length == 0)
        {
            return false;
        }

        if (!TryReadU4(body.Items[1], out var dataId))
        {
            return false;
        }

        // The size is the one number here that is only ordered - a receiver grants it or less - so
        // it is read by UInt32, whose clamp keeps that comparison.
        request = new ItemBlockRequest
        {
            ItemId = itemId,
            DataId = dataId,
            BlockSize = body.Count > 2 ? UInt32(body.Items[2]) : 0,
        };

        return true;
    }

    /// <summary>S21F10 - <c>L,2 { GRANT, BLKSIZE }</c>.</summary>
    /// <remarks>
    /// The size is echoed because the grant may reduce it: a receiver that cannot take blocks of
    /// the size offered says so here rather than refusing the transfer, which is the one thing
    /// this row adds over S21F6 and the reason it carries a second item at all.
    /// </remarks>
    internal static SecsItem BlockGrantBody(byte grant, uint blockSize)
        => SecsItem.L(
            SecsItem.B(grant).Named("GRANT"),
            SecsItem.U4(blockSize).Named("BLKSIZE"));

    /// <summary>Reads S21F10.</summary>
    /// <returns>Whether a code was there.</returns>
    internal static bool TryReadBlockGrant(SecsItem? body, out byte grant, out uint blockSize)
    {
        grant = 0;
        blockSize = 0;

        if (body is null || !body.IsList || body.Count < 1)
        {
            return false;
        }

        if (ReadCode(body.Items[0]) is not { } code)
        {
            return false;
        }

        grant = code;
        blockSize = body.Count > 1 ? UInt32(body.Items[1]) : 0;

        return true;
    }

    /// <summary>S21F11 - <c>L,4 { ITEMID, BLKNUM, BLKEND, ITEMDATA }</c>.</summary>
    /// <remarks>
    /// <c>BLKEND</c> is a <strong>flag</strong>, and the reference's own word for a flag is a
    /// <c>BOOLEAN</c> - fifteen times out of fifteen, which is what let stream 15's two flags in
    /// one chapter earlier. The alternative reading, a count the receiver measures against
    /// <c>ITEMPARTCOUNT</c>, needs a row that carries one and there is none.
    /// </remarks>
    internal static SecsItem BlockBody(string itemId, uint blockNumber, bool last, SecsItem? data)
        => SecsItem.L(
            SecsItem.A(itemId).Named("ITEMID"),
            SecsItem.U4(blockNumber).Named("BLKNUM"),
            SecsItem.Boolean(last).Named("BLKEND"),
            (data ?? SecsItem.L()).Named("ITEMDATA"));

    /// <summary>Reads S21F11.</summary>
    /// <returns>Whether the identifier, the number and the flag were all there.</returns>
    /// <remarks>
    /// <para>
    /// The flag has to be a <c>BOOLEAN</c> to be read at all, for the reason S15F41's is: an item
    /// of some other format is a body this end cannot use, and S21F12 has a <c>BLKACK</c> to say
    /// so with.
    /// </para>
    /// <para>
    /// <strong>The payload is copied</strong>, as S21F7's is: a store keeps what it is given, and a
    /// block of <see cref="SecsCodecOptions.PooledPayloadThreshold"/> bytes or more arrives in a
    /// buffer the codec hands back when the message is disposed.
    /// </para>
    /// </remarks>
    internal static bool TryReadBlock(
        SecsItem? body,
        out string itemId,
        out uint blockNumber,
        out bool last,
        out ItemPayload? data)
    {
        itemId = string.Empty;
        blockNumber = 0;
        last = false;
        data = null;

        if (body is null || !body.IsList || body.Count < 3)
        {
            return false;
        }

        itemId = Word(body.Items[0]);

        if (itemId.Length == 0)
        {
            return false;
        }

        var flag = body.Items[2];

        if (flag.IsList || flag.Format != SecsFormat.Boolean || flag.Count == 0)
        {
            return false;
        }

        if (!TryReadU4(body.Items[1], out blockNumber))
        {
            return false;
        }

        last = flag.GetSpan<bool>()[0];
        data = body.Count > 3 ? ItemPayload.From(body.Items[3]) : ItemPayload.From(SecsItem.L());

        return true;
    }

    /// <summary>S21F12 - <c>L,2 { BLKNUM, BLKACK }</c>.</summary>
    /// <remarks>
    /// The number is echoed, which is the only correlation a blocked send has: a sender that sent
    /// block seven and is told about block six knows the receiver is behind. <c>BLKACK</c> has no
    /// table, so zero is accepted - read off the 41 of the reference's 42 tabled <c>*ACK</c> items
    /// that say so, and corroborated by this family's own <c>ITEMACK</c>, a defined <c>B[1]</c>
    /// that no row names.
    /// </remarks>
    internal static SecsItem BlockAcknowledgeBody(uint blockNumber, byte code)
        => SecsItem.L(
            SecsItem.U4(blockNumber).Named("BLKNUM"),
            SecsItem.B(code).Named("BLKACK"));

    /// <summary>Reads S21F12.</summary>
    /// <returns>Whether both items were there, and the number was one a <c>U4</c> holds.</returns>
    internal static bool TryReadBlockAcknowledge(SecsItem? body, out uint blockNumber, out byte code)
    {
        blockNumber = 0;
        code = 0;

        if (body is null || !body.IsList || body.Count < 2)
        {
            return false;
        }

        if (ReadCode(body.Items[1]) is not { } acknowledgement)
        {
            return false;
        }

        if (!TryReadU4(body.Items[0], out blockNumber))
        {
            return false;
        }

        code = acknowledgement;

        return true;
    }

    internal static SecsItem AbortBody(string itemId, uint dataId)

        => SecsItem.L(
            SecsItem.A(itemId).Named("ITEMID"),
            SecsItem.U4(dataId).Named("DATAID"));

    /// <summary>Reads S21F15. A bare identifier reads as a correlation number of zero; one that is there is read as itself or refuses.</summary>
    internal static bool TryReadAbort(SecsItem? body, out string itemId, out uint dataId)
    {
        itemId = string.Empty;
        dataId = 0;

        if (body is null)
        {
            return false;
        }

        if (!body.IsList)
        {
            itemId = Word(body);
            return itemId.Length > 0;
        }

        if (body.Count == 0)
        {
            return false;
        }

        itemId = Word(body.Items[0]);

        if (itemId.Length == 0)
        {
            return false;
        }

        return body.Count == 1 || TryReadU4(body.Items[1], out dataId);
    }

    /// <summary>S21F17 - a bare <c>ITEMID</c>.</summary>
    internal static SecsItem ItemIdBody(string itemId) => SecsItem.A(itemId).Named("ITEMID");

    /// <summary>Reads a bare <c>ITEMID</c>, descending into a list of one.</summary>
    internal static bool TryReadItemId(SecsItem? item, out string itemId)
    {
        itemId = string.Empty;

        if (item is null)
        {
            return false;
        }

        if (item.IsList)
        {
            return item.Count == 1 && TryReadItemId(item.Items[0], out itemId);
        }

        itemId = Word(item);
        return itemId.Length > 0;
    }

    // --------------------------------------------------------- acknowledgement codes

    /// <summary>Writes a one-item acknowledgement body.</summary>
    internal static SecsItem CodeBody(byte code, string name) => SecsItem.B(code).Named(name);

    /// <summary>Reads an acknowledgement code, descending into a list of one if that is what arrived.</summary>
    /// <returns>The code, or <see langword="null"/> when there is none to read.</returns>
    internal static byte? ReadCode(SecsItem? item)
    {
        if (item is null)
        {
            return null;
        }

        if (item.IsList)
        {
            return item.Count == 1 ? ReadCode(item.Items[0]) : null;
        }

        if (item.Count == 0)
        {
            return null;
        }

        if (item.Format is SecsFormat.Binary or SecsFormat.U1)
        {
            return item.FirstValueOrDefault<byte>();
        }

        return TryReadUnsigned(item, out var value) && value <= byte.MaxValue ? (byte)value : null;
    }

    // ------------------------------------------------------------------- the pieces

    /// <summary>Reads the repeating entries of a multi-entry body, nested or flat.</summary>
    /// <returns>The entries, or <see langword="null"/> when the body does not hold a whole number of them.</returns>
    /// <remarks>
    /// Three shapes: a list of entries, which is what this library writes; one bare entry, which is
    /// a machine with one item not bothering to wrap it; and a flat run of fields. An entry short
    /// of its width, or a flat run with fields left over, is not read at all: dropping it reported
    /// a shorter list than the one sent, and padding it would invent a field.
    /// </remarks>
    private static List<SecsItem[]>? Entries(SecsItem body, int width)
    {
        List<SecsItem[]> entries = [];

        if (!body.IsList)
        {
            return null;
        }

        if (body.Items[0].IsList)
        {
            foreach (var entry in body.Items)
            {
                if (!entry.IsList || entry.Count < width)
                {
                    return null;
                }

                entries.Add([.. entry.Items[..width]]);
            }

            return entries;
        }

        if (body.Count % width != 0)
        {
            return null;
        }

        for (var i = 0; i < body.Count; i += width)
        {
            entries.Add([.. body.Items[i..(i + width)]]);
        }

        return entries;
    }

    /// <summary>Reads a text field, taking a number as the digits it is written with.</summary>
    private static string Word(SecsItem item)
    {
        if (item.IsList || item.Count == 0)
        {
            return string.Empty;
        }

        return item.Format.IsText()
            ? item.GetString().TrimEnd()
            : item.Count == 1 && TryReadUnsigned(item, out var value)
                ? value.ToString(CultureInfo.InvariantCulture)
                : string.Empty;
    }

    /// <summary>Reads a text field that may be empty, refusing one that is there and is not a word.</summary>
    private static bool TryReadWord(SecsItem item, out string word)
    {
        word = Word(item);

        return word.Length > 0 || item.Count == 0 || item.Format.IsText();
    }

    /// <summary>Reads a number that is only ordered, clamping one no <c>U4</c> holds.</summary>
    /// <remarks>
    /// <para>
    /// <strong>A clamp keeps order and loses identity</strong>, so this is for the number whose
    /// identity nothing here depends on: a block size, which a receiver grants or reduces and a
    /// sender compares with what it offered - both comparisons a clamp keeps. The length beside an
    /// item in S21F2's directory shared this helper while it could not say it had not been read,
    /// and is <see langword="null"/> now where it was clamped or nought.
    /// </para>
    /// <para>
    /// Every other number in the twelve rows - a correlation number, a declared length, a block
    /// number - is matched, and goes through <see cref="TryReadU4"/>.
    /// </para>
    /// </remarks>
    private static uint UInt32(SecsItem item)
        => TryReadUnsigned(item, out var value) ? (uint)Math.Min(value, uint.MaxValue) : 0;

    /// <summary>Reads a correlation number, a declared length or a block number.</summary>
    /// <param name="item">The item.</param>
    /// <param name="value">The number.</param>
    /// <returns>Whether there was a number a <c>U4</c> holds.</returns>
    /// <remarks>
    /// One no <c>U4</c> holds is not read at all. It used to be clamped onto 4294967295, under a
    /// rule every E5 package here stated - that refusing the message would hide which item the
    /// sender's bug was about - and the clamp named another instead: a block 4294967296 was stored
    /// as block 4294967295, and a correlation number that wide was granted as a different one. A
    /// refusal keeps the sender's number in the trace, where the bug is.
    /// </remarks>
    private static bool TryReadU4(SecsItem item, out uint value)
    {
        value = 0;

        if (!TryReadUnsigned(item, out var wide) || wide > uint.MaxValue)
        {
            return false;
        }

        value = (uint)wide;
        return true;
    }

    /// <summary>Reads an unsigned field in whatever numeric format arrived.</summary>
    /// <remarks>
    /// Narrowed by <see cref="TryReadU4"/>, <see cref="UInt32"/> and <see cref="ReadCode"/>, which
    /// say what a value too wide for its field means.
    /// </remarks>
    private static bool TryReadUnsigned(SecsItem item, out ulong value)
    {
        value = 0;

        if (item.IsList || item.Count == 0)
        {
            return false;
        }

        switch (item.Format)
        {
            case SecsFormat.Binary:
            case SecsFormat.U1:
                value = item.FirstValueOrDefault<byte>();
                return true;
            case SecsFormat.U2:
                value = item.FirstValueOrDefault<ushort>();
                return true;
            case SecsFormat.U4:
                value = item.FirstValueOrDefault<uint>();
                return true;
            case SecsFormat.U8:
                value = item.FirstValueOrDefault<ulong>();
                return true;
            case SecsFormat.I1:
                return NonNegative(item.FirstValueOrDefault<sbyte>(), out value);
            case SecsFormat.I2:
                return NonNegative(item.FirstValueOrDefault<short>(), out value);
            case SecsFormat.I4:
                return NonNegative(item.FirstValueOrDefault<int>(), out value);
            case SecsFormat.I8:
                return NonNegative(item.FirstValueOrDefault<long>(), out value);
            default:
                return false;
        }
    }

    private static bool NonNegative(long signed, out ulong value)
    {
        value = signed < 0 ? 0 : (ulong)signed;
        return signed >= 0;
    }
}
