// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text;

namespace Barbatos.SecsGem.ControlPrograms;

/// <summary>
/// Every stream 8 body this package sends or reads, in one place.
/// </summary>
/// <remarks>
/// <para>
/// Both ends go through this class, so a change to a body is a change to both ends or it does not
/// compile.
/// </para>
/// <para>
/// <strong>What the provenance is.</strong> Four of stream 8's sixteen rows are definitions and
/// twelve are a representative subset - and the split is not arbitrary. S8F1 to S8F4 are the
/// <em>boot</em> program, which carries no identifier because there is one of it, and those four
/// are exactly the four the reference documented. Everything that names a <c>CPID</c> is
/// representative.
/// </para>
/// <code>
/// LENGTH    U4    defined
/// GRANT     B[1]  defined, four codes and a reserved range - and S8F2 is the one firm row of the
///                 seven messages in the catalogue that name GRANT
/// SOFTREV   A[20] defined
/// CPID      --    undefined - written A, where PPID sits in the same design and is an A[120]
/// CPBODY    --    undefined - written B, where PPBODY sits in the same design and is a B
/// ACKC8     --    undefined, and with no table either: zero is accepted because all eight defined
///                 ACKCn items say so, and nothing names anything above it
/// BLKNUM    --    undefined everywhere - written U4, as S21F11 writes it off ITEMINDEX, because
///                 it is one item named by streams 8, 13 and 21
/// BLKEND    --    undefined everywhere - written BOOLEAN, as S21F11 writes it, the reference's
///                 own word for a flag fifteen times out of fifteen
/// </code>
/// <para>
/// <strong>Both halves of the blocked transfer are here, and neither was decided by the block
/// number.</strong> "Every block-transfer item is undefined" kept S8F7 to S8F10 out, on the ground
/// that stream 8 has no family to read a block vocabulary off where stream 21 has its <c>ITEM</c>
/// family - but an item name is the reference's, not a stream's, and once S21F11 was served the
/// format of <c>BLKNUM</c> had been read for every row that names it. So the request, S8F9, went in
/// first. The send, S8F7, carries no <c>BLKEND</c>, and that kept it out one chapter longer, until
/// the question was asked the other way round: of the reference's four messages that carry a
/// block, <c>BLKEND</c> is named by exactly the two whose receiver was never told a
/// <c>LENGTH</c> - S8F10 and S21F11 - and by neither of the two whose receiver was - S8F7 after
/// S8F1, S13F9 after S13F1. A declared length is an end given in advance, so the block that brings
/// what has arrived to the granted length is the last one.
/// </para>
/// <para>
/// <strong>Nesting is the one thing a flat item list cannot pin down</strong>, so the readers are
/// more generous than the writers: each body is written one way and read in every shape a machine
/// might plausibly send it in.
/// </para>
/// </remarks>
internal static class ControlProgramCodec
{
    /// <summary>What <c>SOFTREV</c> is capped at in the dictionary.</summary>
    private const int RevisionLength = 20;

    /// <summary>What <c>PPID</c> is capped at, and the length this package writes a <c>CPID</c> to.</summary>
    private const int IdLength = 120;

    // ------------------------------------------------------------- the boot program

    /// <summary>S8F1 - a bare <c>LENGTH</c>.</summary>
    internal static SecsItem InquireBody(uint length) => SecsItem.U4(length).Named("LENGTH");

    /// <summary>Reads S8F1, descending into a list of one.</summary>
    internal static bool TryReadInquire(SecsItem? item, out uint length)
    {
        length = 0;

        if (item is null)
        {
            return false;
        }

        if (item.IsList)
        {
            return item.Count == 1 && TryReadInquire(item.Items[0], out length);
        }

        return TryReadU4(item, out length);
    }

    /// <summary>S8F3 - a bare <c>CPBODY</c>, with no identifier at all.</summary>
    /// <remarks>
    /// The shape is E5's and it is worth a second look: the <em>send</em> cannot name what it
    /// sends, while the <em>request</em> three functions later must. S8F1 does not name it either -
    /// it carries only a length. So the boot program is anonymous by design, because a machine has
    /// one of it.
    /// </remarks>
    internal static SecsItem BodyItem(ReadOnlyMemory<byte> body)
        => SecsItem.B(body.ToArray()).Named("CPBODY");

    /// <summary>Reads S8F3 - a bare <c>CPBODY</c>.</summary>
    /// <param name="item">The body.</param>
    /// <param name="body">Its bytes, copied.</param>
    /// <returns><see langword="false"/> when the item carries no bytes this end can take.</returns>
    /// <remarks>
    /// A zero-length program reads as <see langword="true"/> with nothing in it, because a host is
    /// entitled to send nothing and an <c>ACKC8</c> is the place to object - while a <em>list</em>
    /// reads as <see langword="false"/>, since S8F3's body is one item and a list is a machine
    /// sending some other message.
    /// </remarks>
    internal static bool TryReadProgramBody(SecsItem? item, out ReadOnlyMemory<byte> body)
    {
        body = default;

        if (item is null || item.IsList)
        {
            return false;
        }

        if (item.Count == 0)
        {
            return true;
        }

        if (!item.Format.IsText() && item.Format is not SecsFormat.Binary)
        {
            return false;
        }

        body = Bytes(item);
        return true;
    }

    // ------------------------------------------------------- named control programs

    /// <summary>S8F5, S8F13 and S8F15 - a bare <c>CPID</c>.</summary>
    internal static SecsItem IdBody(string controlProgramId)
        => SecsItem.A(Truncate(controlProgramId, IdLength)).Named("CPID");

    /// <summary>The name <see cref="IdBody"/> sends, as this end reads it back: cut to the field and unpadded.</summary>
    internal static string AsAsked(string controlProgramId) => Truncate(controlProgramId, IdLength).TrimEnd();

    /// <summary>Reads a bare <c>CPID</c>, descending into a list of one.</summary>
    /// <returns>Whether a name was there - one that is not empty once its padding is trimmed.</returns>
    /// <remarks>
    /// <strong>A name that is nothing but padding is no name.</strong> Text is read with trailing
    /// padding trimmed, because <c>CPID</c> sits in <c>PPID</c>'s slot and <c>PPID</c> is an
    /// <c>A[120]</c> that a host writing fixed-width fields pads. So a <c>CPID</c> of spaces trimmed
    /// to the empty identifier - which is the boot program's slot in both shipped stores - and S8F5
    /// handed the firmware to any host that sent one, while this package's own README called the
    /// boot program write-only over the wire. The rule is here, once, for every row that reads a
    /// <c>CPID</c>: S8F5, S8F9, S8F13, S8F15 and the directory.
    /// </remarks>
    internal static bool TryReadId(SecsItem? item, out string controlProgramId)
    {
        controlProgramId = string.Empty;

        if (item is null)
        {
            return false;
        }

        if (item.IsList)
        {
            return item.Count == 1 && TryReadId(item.Items[0], out controlProgramId);
        }

        if (item.Count == 0)
        {
            return false;
        }

        controlProgramId = Word(item);
        return controlProgramId.Length > 0;
    }

    /// <summary>S8F6 - <c>L,2 { CPID, CPBODY }</c>.</summary>
    /// <param name="controlProgramId">The identifier, echoed from the request.</param>
    /// <param name="body">
    /// The program. Empty writes a zero-length <c>B</c>, which is how S8F6 says the machine has no
    /// such program - the reply has no acknowledgement code to say it with.
    /// </param>
    internal static SecsItem ProgramBody(string controlProgramId, ReadOnlyMemory<byte> body)
        => SecsItem.L(
            IdBody(controlProgramId),
            BodyItem(body));

    /// <summary>Reads S8F6.</summary>
    internal static bool TryReadProgram(SecsItem? body, out string controlProgramId, out ReadOnlyMemory<byte> program)
    {
        controlProgramId = string.Empty;
        program = default;

        if (body is null || !body.IsList || body.Count < 2)
        {
            return false;
        }

        // Empty is "no such program" here, so a body in no format this end reads is not that.
        return TryReadWord(body.Items[0], out controlProgramId)
            && (body.Items[1].Count == 0 || TryReadProgramBody(body.Items[1], out program));
    }

    /// <summary>S8F9 - <c>L,2 { CPID, BLKNUM }</c>.</summary>
    internal static SecsItem BlockRequestBody(string controlProgramId, uint blockNumber)
        => SecsItem.L(
            IdBody(controlProgramId),
            SecsItem.U4(blockNumber).Named("BLKNUM"));

    /// <summary>Reads S8F9.</summary>
    /// <returns>Whether an identifier and a number were both there.</returns>
    /// <remarks>
    /// The number is read in whatever unsigned format arrived, and one no <c>U4</c> holds is no
    /// block at all, as a negative one is - see <see cref="TryReadU4"/>. An empty identifier is refused as
    /// S8F5's is - by <see cref="TryReadId"/>, which refuses one of spaces too - because the boot
    /// program has no name a host can ask with.
    /// </remarks>
    internal static bool TryReadBlockRequest(SecsItem? body, out string controlProgramId, out uint blockNumber)
    {
        controlProgramId = string.Empty;
        blockNumber = 0;

        if (body is null || !body.IsList || body.Count != 2)
        {
            return false;
        }

        if (!TryReadId(body.Items[0], out controlProgramId))
        {
            return false;
        }

        return TryReadU4(body.Items[1], out blockNumber);
    }

    /// <summary>S8F7 - <c>L,3 { CPID, BLKNUM, CPBODY }</c>.</summary>
    /// <remarks>
    /// S8F10's order without the end, because the end of a send was declared before the first block:
    /// it is the <c>LENGTH</c> the grant was given for. The number is a <c>U4</c> and the body a
    /// <c>B</c>, the formats S8F9 and S8F3 already write.
    /// </remarks>
    internal static SecsItem SendBlockBody(string controlProgramId, uint blockNumber, ReadOnlyMemory<byte> body)
        => SecsItem.L(
            IdBody(controlProgramId),
            SecsItem.U4(blockNumber).Named("BLKNUM"),
            BodyItem(body));

    /// <summary>Reads S8F7.</summary>
    /// <returns>Whether an identifier, a number and a body this end can take bytes out of were all there.</returns>
    /// <remarks>
    /// <para>
    /// The identifier goes through <see cref="TryReadId"/>, so one that trims to nothing is refused
    /// here as it is at S8F5: the boot program is sent by S8F3, where it needs no name, and a block
    /// of "no program" is not a block of it.
    /// </para>
    /// <para>
    /// The body is read by <see cref="TryReadProgramBody"/>, S8F3's own reader, so the two sends
    /// take bytes out of an item by one rule: a <c>B</c> as itself, text as its characters, an
    /// empty item as an empty block - and a list as no body at all, refused rather than stored as
    /// nothing. The bytes are copied, because the store keeps them past this message.
    /// </para>
    /// </remarks>
    internal static bool TryReadSendBlock(
        SecsItem? body,
        out string controlProgramId,
        out uint blockNumber,
        out ReadOnlyMemory<byte> block)
    {
        controlProgramId = string.Empty;
        blockNumber = 0;
        block = default;

        if (body is null || !body.IsList || body.Count != 3)
        {
            return false;
        }

        if (!TryReadId(body.Items[0], out controlProgramId))
        {
            return false;
        }

        if (!TryReadU4(body.Items[1], out var number))
        {
            return false;
        }

        if (!TryReadProgramBody(body.Items[2], out block))
        {
            return false;
        }

        blockNumber = number;
        return true;
    }

    /// <summary>S8F10 - <c>L,4 { CPID, BLKNUM, BLKEND, CPBODY }</c>.</summary>
    /// <remarks>
    /// S21F11's order and S21F11's formats, with a program where that row has an item: the number a
    /// <c>U4</c> and the end a <c>BOOLEAN</c>, because they are the same two items.
    /// </remarks>
    internal static SecsItem BlockBody(string controlProgramId, uint blockNumber, bool last, ReadOnlyMemory<byte> body)
        => SecsItem.L(
            IdBody(controlProgramId),
            SecsItem.U4(blockNumber).Named("BLKNUM"),
            SecsItem.Boolean(last).Named("BLKEND"),
            BodyItem(body));

    /// <summary>Reads S8F10.</summary>
    /// <returns>Whether the four fields were there and the flag was a <c>BOOLEAN</c>.</returns>
    /// <remarks>
    /// The flag has to be a <c>BOOLEAN</c> to be read at all, which is S21F11's rule for the same
    /// item: a host that misread "more to come" as "that was the last" would stop half way through
    /// a program, and one that misread it the other way would never stop. The bytes are copied, as
    /// S8F6's are.
    /// </remarks>
    internal static bool TryReadBlock(
        SecsItem? body,
        out string controlProgramId,
        out uint blockNumber,
        out bool last,
        out ReadOnlyMemory<byte> block)
    {
        controlProgramId = string.Empty;
        blockNumber = 0;
        last = false;
        block = default;

        if (body is null || !body.IsList || body.Count < 4)
        {
            return false;
        }

        var flag = body.Items[2];

        if (flag.IsList || flag.Format != SecsFormat.Boolean || flag.Count == 0)
        {
            return false;
        }

        if (!TryReadWord(body.Items[0], out controlProgramId) || !TryReadU4(body.Items[1], out var number))
        {
            return false;
        }

        blockNumber = number;
        last = flag.FirstValueOrDefault<bool>();

        // A block in no format this end reads is not an empty one: a host appends what it is given
        // and asks for the next, so the program would come out with a hole in it.
        return body.Items[3].Count == 0 || TryReadProgramBody(body.Items[3], out block);
    }

    /// <summary>Finds block <paramref name="blockNumber"/> of a program, counting from <see cref="ControlProgramBlock.FirstNumber"/>.</summary>
    /// <param name="length">How long the program is, in bytes.</param>
    /// <param name="blockSize">How long a block is, in bytes.</param>
    /// <param name="blockNumber">Which block.</param>
    /// <param name="offset">Where it starts.</param>
    /// <param name="count">How long it is.</param>
    /// <param name="last">Whether it is the last.</param>
    /// <returns><see langword="false"/> when the program has no such block.</returns>
    /// <remarks>
    /// Shared by both stores so the two cannot cut a program differently. An empty program has one
    /// block, empty and last: a host that asks for the first block of a program that exists must be
    /// told it has the whole of it, and a zero-length body is the answer for a program that does
    /// not.
    /// </remarks>
    internal static bool TrySlice(long length, int blockSize, uint blockNumber, out long offset, out int count, out bool last)
    {
        offset = 0;
        count = 0;
        last = false;

        if (blockNumber < ControlProgramBlock.FirstNumber || blockSize < 1)
        {
            return false;
        }

        // Signed arithmetic on purpose: in uint the subtraction below the base would wrap round to
        // a number past any program's end and refuse by accident, which leaves the guard above
        // decorative - a negative control removing it found nothing until this was a long.
        var index = (long)blockNumber - ControlProgramBlock.FirstNumber;
        var blocks = length == 0 ? 1 : (length + blockSize - 1) / blockSize;

        if (index >= blocks)
        {
            return false;
        }

        offset = index * blockSize;
        count = (int)Math.Min(blockSize, length - offset);
        last = index == blocks - 1;

        return true;
    }

    /// <summary>S8F12 - <c>L,n { CPID }</c>.</summary>
    /// <remarks>
    /// Written as a list of items, the way every repeating body in this stack is. Stream 7's
    /// directory - S7F8 - has the identical shape, which is one more place the two designs agree.
    /// </remarks>
    internal static SecsItem DirectoryBody(IReadOnlyList<string>? controlProgramIds)
    {
        if (controlProgramIds is null || controlProgramIds.Count == 0)
        {
            return SecsItem.L();
        }

        var items = new SecsItem[controlProgramIds.Count];

        for (var i = 0; i < controlProgramIds.Count; i++)
        {
            items[i] = IdBody(controlProgramIds[i]);
        }

        return SecsItem.L(items);
    }

    /// <summary>Reads S8F12, nested or flat.</summary>
    /// <returns><see langword="false"/> when an entry names no program this end can read.</returns>
    /// <remarks>
    /// <para>
    /// Three shapes: a list of identifiers, which is what this library writes; a list of lists of
    /// one, which is a machine that wrapped each of them; and a bare identifier, which is a machine
    /// with one program that did not bother with a list.
    /// </para>
    /// <para>
    /// <strong>A directory of n is n, or no answer.</strong> An entry with no name in it used to be
    /// skipped, because an empty identifier is the boot program here and a directory that claimed
    /// one would be saying something E5 does not. That is a reason not to read it as empty, and it
    /// is not a reason to report a shorter directory: a program the listing leaves out is a program
    /// the machine does not hold, and a host sends it again. A number holding several values is not
    /// a name either: only the first of them used to be read, which is the same shorter list.
    /// </para>
    /// </remarks>
    internal static bool TryReadDirectory(SecsItem? body, out List<string> controlProgramIds)
    {
        controlProgramIds = [];

        if (body is null || body.Count == 0)
        {
            return true;
        }

        foreach (var entry in body.IsList ? body.Items : [body])
        {
            var named = entry is { IsList: true, Count: 1 } ? entry.Items[0] : entry;

            if ((!named.Format.IsText() && named.Count > 1) || !TryReadId(named, out var id))
            {
                controlProgramIds = [];
                return false;
            }

            controlProgramIds.Add(id);
        }

        return true;
    }

    /// <summary>S8F16 - <c>L,2 { CPID, SOFTREV }</c>.</summary>
    internal static SecsItem RevisionBody(string controlProgramId, string revision)
        => SecsItem.L(
            IdBody(controlProgramId),
            SecsItem.A(Truncate(revision, RevisionLength)).Named("SOFTREV"));

    /// <summary>Reads S8F16.</summary>
    internal static bool TryReadRevision(SecsItem? body, out string controlProgramId, out string revision)
    {
        controlProgramId = string.Empty;
        revision = string.Empty;

        if (body is null || !body.IsList || body.Count < 2)
        {
            return false;
        }

        // Empty is "no such program" here, so a revision in no format this end reads is not that.
        return TryReadWord(body.Items[0], out controlProgramId) && TryReadWord(body.Items[1], out revision);
    }

    // --------------------------------------------------------- acknowledgement codes

    /// <summary>Writes a one-item acknowledgement body - <c>GRANT</c> or <c>ACKC8</c>.</summary>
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

    /// <summary>Reads a <c>CPBODY</c> out of whatever item carried it, copying the bytes.</summary>
    /// <remarks>
    /// <para>
    /// <strong>The copy is the point.</strong> An item decoded off the wire borrows pooled memory
    /// and is released when its message is disposed, so a store that kept the span would be holding
    /// a buffer the next message is about to write into. Stream 13 met the same problem and needed
    /// a whole type for it, because its payload has no format; here the format is known, so a
    /// <c>byte[]</c> is the whole of the answer.
    /// </para>
    /// <para>
    /// A <c>B</c> is read as itself, which is what this package writes. A text item is read as its
    /// characters - a machine that sends firmware as <c>A</c> is unusual but is still saying
    /// something, and refusing it would throw away a program over its envelope. A list carries no
    /// program and reads as empty.
    /// </para>
    /// </remarks>
    private static ReadOnlyMemory<byte> Bytes(SecsItem item)
    {
        if (item.IsList || item.Count == 0)
        {
            return default;
        }

        if (item.Format is SecsFormat.Binary && item.TryGetSpan<byte>(out var bytes))
        {
            return bytes.ToArray();
        }

        return item.Format.IsText()
            ? Encoding.ASCII.GetBytes(item.GetString())
            : default;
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
                ? value.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : string.Empty;
    }

    /// <summary>Reads a text field that may be empty, refusing one that is there and is not a word.</summary>
    private static bool TryReadWord(SecsItem item, out string word)
    {
        word = Word(item);

        return word.Length > 0 || item.Count == 0 || item.Format.IsText();
    }

    private static string Truncate(string? value, int length)
        => value is null ? string.Empty : value.Length <= length ? value : value[..length];

    /// <summary>Reads a length or a block number, in whatever unsigned format arrived.</summary>
    /// <param name="item">The item.</param>
    /// <param name="value">The number.</param>
    /// <returns>Whether there was a number a <c>U4</c> holds.</returns>
    /// <remarks>
    /// <para>
    /// The numbers in the rows this package implements are a length, a code and a block number.
    /// A code is read by <see cref="ReadCode"/>, which refuses one no byte holds; the other two
    /// are <c>U4</c>s, and one no <c>U4</c> holds is not read at all.
    /// </para>
    /// <para>
    /// Both used to be clamped onto 4294967295, under a rule every E5 package here stated - that
    /// refusing the message would hide which program the sender's bug was about. <strong>A clamp
    /// keeps order and loses identity</strong>, and neither number here is only ordered: a block
    /// number names one block, so S8F9's block 4294967296 was answered with block 4294967295; and a
    /// length is the end S8F7's last block is recognised by, so a declared length was replaced with
    /// one the host never sent. A refusal is what keeps the sender's number in the trace.
    /// </para>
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
    /// Never as a number on its own: <see cref="TryReadU4"/> and <see cref="ReadCode"/> narrow it
    /// and say what a value too wide for its field means, and <see cref="Word"/> takes its digits.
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
