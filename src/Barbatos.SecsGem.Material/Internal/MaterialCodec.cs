// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;

namespace Barbatos.SecsGem.Material;

/// <summary>
/// Every stream 3 body this package sends or reads, in one place.
/// </summary>
/// <remarks>
/// <para>
/// Both ends go through this class, so a change to a body is a change to both ends or it does not
/// compile. That matters more here than anywhere else in this repository, because of what the
/// provenance is.
/// </para>
/// <para>
/// <strong>Not one row of stream 3 is firm.</strong> The catalogue shipped in this repository
/// carries a flag for entries its source marks as a representative subset rather than a
/// definition, and for stream 3 it is set on all thirty-six rows - where stream 12, for
/// comparison, has seventeen of nineteen firm. Five of the item names stream 3 uses have no
/// dictionary entry at all. So the bodies below are read off the item lists and the formats of the
/// items that <em>are</em> defined, and they are a careful reading rather than a quotation. Two
/// fields had to be inferred outright:
/// </para>
/// <code>
/// DESTLOC      written U4[1], as LOC is - it is a location, and the two sit side by side in S3F35
/// MATLSTATUS   written B[1], as every other single-byte field in this stream is
/// </code>
/// <para>
/// Both are read out of any numeric format, so a machine that disagrees about the format is still
/// understood; it is only what this library <em>writes</em> that the inference decides. If a
/// machine turns out to disagree, this file is the only one to change.
/// </para>
/// <para>
/// <strong>The multi-entry bodies.</strong> S3F2 and S3F4 report on material, plural: a machine
/// with four cassettes answers S3F1 with four of something. An item list cannot say whether that
/// is a list of three-element entries or a flat run, so they are written as
/// <c>L,n { L,3 { ... } }</c> and read three ways - that, a flat list of fields repeated, and a
/// single bare entry. The same tolerance stream 12 needed, for the same reason.
/// </para>
/// </remarks>
internal static class MaterialCodec
{
    // --------------------------------------------------------------- the host asks

    /// <summary>S3F2 - Material Status Data.</summary>
    internal static SecsItem StatusBody(IReadOnlyList<MaterialStatus> material)
    {
        var entries = new SecsItem[material.Count];

        for (var i = 0; i < material.Count; i++)
        {
            entries[i] = SecsItem.L(
                SecsItem.A(material[i].MaterialId).Named("MID"),
                SecsItem.U4(material[i].Location).Named("LOC"),
                (material[i].Quantity is { } quantity ? SecsItem.B(quantity) : SecsItem.B()).Named("QUA"));
        }

        return SecsItem.L(entries);
    }

    /// <summary>Reads S3F2.</summary>
    /// <remarks>
    /// <strong>A list of n is n, or no answer</strong>: an entry short of its three fields, a flat
    /// run with fields left over, or a <c>LOC</c> that is not a number a <c>U4</c> holds fails the
    /// whole reply, where each used to be dropped or read as location nought or 4294967295 - a
    /// machine reported as holding less material than it listed, or holding it somewhere else.
    /// <c>QUA</c> is a reported number and costs the entry nothing; see <see cref="ReportedByte"/>.
    /// </remarks>
    internal static bool TryReadStatus(SecsItem? body, out List<MaterialStatus> material)
    {
        material = [];

        if (body is null || Entries(body, 3) is not { } entries)
        {
            return false;
        }

        foreach (var entry in entries)
        {
            if (!TryReadText(entry[0], out var materialId) || !TryReadU4(entry[1], out var location))
            {
                material = [];
                return false;
            }

            material.Add(new MaterialStatus
            {
                MaterialId = materialId,
                Location = location,
                Quantity = ReportedByte(entry[2]),
            });
        }

        return true;
    }

    /// <summary>S3F4 - Time to Completion Data.</summary>
    internal static SecsItem CompletionBody(IReadOnlyList<MaterialCompletion> material)
    {
        var entries = new SecsItem[material.Count];

        for (var i = 0; i < material.Count; i++)
        {
            entries[i] = SecsItem.L(
                SecsItem.A(material[i].MaterialId).Named("MID"),
                SecsItem.U4(material[i].Location).Named("LOC"),
                U4OrNone(material[i].TimeToCompletion).Named("TTC"));
        }

        return SecsItem.L(entries);
    }

    /// <summary>Reads S3F4.</summary>
    /// <remarks>
    /// The same rule as <see cref="TryReadStatus"/>: every entry, or no answer. <c>TTC</c> is a
    /// reported number and costs the entry nothing; see <see cref="ReportedU4"/>.
    /// </remarks>
    internal static bool TryReadCompletion(SecsItem? body, out List<MaterialCompletion> material)
    {
        material = [];

        if (body is null || Entries(body, 3) is not { } entries)
        {
            return false;
        }

        foreach (var entry in entries)
        {
            if (!TryReadText(entry[0], out var materialId) || !TryReadU4(entry[1], out var location))
            {
                material = [];
                return false;
            }

            material.Add(new MaterialCompletion
            {
                MaterialId = materialId,
                Location = location,
                TimeToCompletion = ReportedU4(entry[2]),
            });
        }

        return true;
    }

    /// <summary>S3F9 - Material Location Request. One bare <c>MID</c>, not a list.</summary>
    internal static SecsItem MaterialIdBody(string materialId) => SecsItem.A(materialId).Named("MID");

    /// <summary>Reads a bare <c>MID</c>, descending into a list of one if that is what arrived.</summary>
    internal static string? TryReadMaterialId(SecsItem? item)
    {
        if (item is null)
        {
            return null;
        }

        if (item.IsList)
        {
            return item.Count == 1 ? TryReadMaterialId(item.Items[0]) : null;
        }

        return item.Format.IsText() ? Text(item) : null;
    }

    /// <summary>S3F5, S3F7, S3F10 - material and where it is.</summary>
    internal static SecsItem LocationBody(MaterialLocation material)
        => SecsItem.L(
            SecsItem.A(material.MaterialId).Named("MID"),
            SecsItem.U4(material.Location).Named("LOC"));

    /// <summary>Reads S3F5, S3F7 and S3F10. A zero-length list means "no such material".</summary>
    internal static bool TryReadLocation(SecsItem? body, out MaterialLocation? material)
    {
        material = null;

        if (body is null || !body.IsList)
        {
            return false;
        }

        if (body.Count == 0)
        {
            return true;
        }

        if (body.Count < 2
            || !TryReadText(body.Items[0], out var materialId)
            || !TryReadU4(body.Items[1], out var location))
        {
            return false;
        }

        material = new MaterialLocation
        {
            MaterialId = materialId,
            Location = location,
        };

        return true;
    }

    /// <summary>S3F11 - Material Transfer Request.</summary>
    internal static SecsItem TransferBody(MaterialTransfer transfer)
        => SecsItem.L(
            SecsItem.A(transfer.MaterialId).Named("MID"),
            SecsItem.U4(transfer.Destination).Named("DESTLOC"));

    /// <summary>Reads S3F11.</summary>
    internal static bool TryReadTransfer(SecsItem? body, out MaterialTransfer? transfer)
    {
        transfer = null;

        if (body is null
            || !body.IsList
            || body.Count < 2
            || !TryReadText(body.Items[0], out var materialId)
            || !TryReadU4(body.Items[1], out var destination))
        {
            return false;
        }

        transfer = new MaterialTransfer
        {
            MaterialId = materialId,
            Destination = destination,
        };

        return true;
    }

    /// <summary>S3F13 - Material Status Change Send.</summary>
    internal static SecsItem StatusChangeBody(MaterialStatusChange change)
        => SecsItem.L(
            SecsItem.A(change.MaterialId).Named("MID"),
            SecsItem.U4(change.Location).Named("LOC"),
            SecsItem.B(change.Status).Named("MATLSTATUS"));

    /// <summary>Reads S3F13.</summary>
    internal static bool TryReadStatusChange(SecsItem? body, out MaterialStatusChange? change)
    {
        change = null;

        if (body is null
            || !body.IsList
            || body.Count < 3
            || !TryReadText(body.Items[0], out var materialId)
            || !TryReadU4(body.Items[1], out var location)
            || !TryReadByte(body.Items[2], out var status))
        {
            return false;
        }

        change = new MaterialStatusChange
        {
            MaterialId = materialId,
            Location = location,
            Status = status,
        };

        return true;
    }

    /// <summary>S3F35 - Material Movement Event Report Send.</summary>
    internal static SecsItem MovementBody(MaterialMovement movement)
        => SecsItem.L(
            SecsItem.A(movement.MaterialId).Named("MID"),
            SecsItem.U4(movement.Location).Named("LOC"),
            SecsItem.U4(movement.Destination).Named("DESTLOC"));

    /// <summary>Reads S3F35.</summary>
    internal static bool TryReadMovement(SecsItem? body, out MaterialMovement? movement)
    {
        movement = null;

        if (body is null
            || !body.IsList
            || body.Count < 3
            || !TryReadText(body.Items[0], out var materialId)
            || !TryReadU4(body.Items[1], out var location)
            || !TryReadU4(body.Items[2], out var destination))
        {
            return false;
        }

        movement = new MaterialMovement
        {
            MaterialId = materialId,
            Location = location,
            Destination = destination,
        };

        return true;
    }

    /// <summary>S3F15 - Materials Multi-block Inquire. One bare <c>DATAID</c>.</summary>
    /// <summary>S4F1, F3, F5, F7, F9, F11, F13, F15 and F17 - all nine carry the same two items.</summary>
    /// <param name="portId">Which port - <c>PTN</c>.</param>
    /// <param name="materialId">Which piece of material - <c>MID</c>.</param>
    /// <returns>The body.</returns>
    /// <remarks>
    /// <para>
    /// Nothing inferred: <c>PTN</c> is a <c>U1[1]</c> and <c>MID</c> an <c>A[n]</c> in the
    /// dictionary, and every item name in all 27 rows of stream 4 is defined - which is true of no
    /// other stream this package or its siblings touch. What the source does not mark as a
    /// definition is any of the rows, exactly as for stream 3, so the <em>shape</em> is read off
    /// the item list: two items in the order the catalogue lists them.
    /// </para>
    /// <para>
    /// A port here is written as a port and not as a zero-length item for "no port", unlike S3F17
    /// in the carrier half: every one of these nine messages is <em>about</em> a port, so there is
    /// no absent one to express.
    /// </para>
    /// </remarks>
    internal static SecsItem HandoffBody(byte portId, string materialId)
        => SecsItem.L(
            SecsItem.U1(portId).Named("PTN"),
            SecsItem.A(materialId).Named("MID"));

    /// <summary>Reads any of the nine handoff primaries.</summary>
    /// <param name="body">The body.</param>
    /// <param name="portId">Which port it is about.</param>
    /// <param name="materialId">Which piece of material, or empty.</param>
    /// <returns><see langword="true"/> when the body was one this reader understands.</returns>
    /// <remarks>
    /// A bare <c>PTN</c> with no material reads as a port and an empty identifier, because a
    /// handoff step is about a port first: a machine that names the port and leaves the material
    /// out has still said which interlock it means, and dropping the message would stall a
    /// handshake over an item E5 does not say is required. A material that is there and is not text
    /// is another matter: the sender named one, and this end does not know which. <strong>A port no byte holds is not
    /// read</strong>: <c>PTN</c> is a <c>U1</c>, and clamping one onto 255 named another port's
    /// interlock.
    /// </remarks>
    internal static bool TryReadHandoff(SecsItem? body, out byte portId, out string materialId)
    {
        portId = 0;
        materialId = string.Empty;

        if (body is null)
        {
            return false;
        }

        if (!body.IsList)
        {
            return TryReadByte(body, out portId);
        }

        if (body.Count == 0 || !TryReadByte(body.Items[0], out portId))
        {
            return false;
        }

        return body.Count == 1 || TryReadText(body.Items[1], out materialId);
    }

    internal static SecsItem DataIdBody(uint dataId) => SecsItem.U4(dataId).Named("DATAID");

    /// <summary>Reads a bare <c>DATAID</c>, refusing one no <c>U4</c> holds.</summary>
    internal static uint? TryReadDataId(SecsItem? item)
    {
        if (item is null)
        {
            return null;
        }

        if (item.IsList)
        {
            return item.Count == 1 ? TryReadDataId(item.Items[0]) : null;
        }

        return TryReadU4(item, out var value) ? value : null;
    }

    // --------------------------------------------------------- acknowledgement codes

    /// <summary>Writes a one-item acknowledgement body - <c>ACKC3</c> or <c>GRANT</c>.</summary>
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
    /// <param name="body">The body.</param>
    /// <param name="width">How many fields an entry has.</param>
    /// <returns>
    /// The entries, each exactly <paramref name="width"/> items wide, or <see langword="null"/>
    /// when one of them is not.
    /// </returns>
    /// <remarks>
    /// Three shapes are accepted: a list of entries, which is what this library writes; one bare
    /// entry, which is a machine with one piece of material not bothering to wrap it; and a flat
    /// run of fields, which is a machine that wrapped nothing at all. An entry short of
    /// <paramref name="width"/> fields, or a flat run with fields left over, is not read at all -
    /// it used to be dropped, which reported less material than the machine listed, and padding it
    /// would invent a location of nought and put material on a load port.
    /// </remarks>
    private static List<SecsItem[]>? Entries(SecsItem body, int width)
    {
        List<SecsItem[]> entries = [];

        if (!body.IsList)
        {
            return null;
        }

        if (body.Count == 0)
        {
            return entries;
        }

        // A list of lists: the normal shape.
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

        // Bare fields: one entry, or several laid end to end - and nothing left over.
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

    private static string Text(SecsItem item)
        => item.Format.IsText() && item.Count > 0 ? item.GetString().TrimEnd() : string.Empty;

    /// <summary>Reads a name that may be empty, refusing an item that is there and is not text.</summary>
    /// <remarks>
    /// Empty is a value a sender may write - a machine that has not read a wafer's identifier says
    /// so with one - so a <c>MID</c> sent as a number used to arrive as material nobody had
    /// identified, and to be moved, reported lost or handed over as that.
    /// </remarks>
    private static bool TryReadText(SecsItem item, out string text)
    {
        text = Text(item);

        return item.Count == 0 || item.Format.IsText();
    }

    /// <summary>Reads a field that is a byte, refusing one no byte holds.</summary>
    private static bool TryReadByte(SecsItem item, out byte value)
    {
        value = 0;

        if (!TryReadUnsigned(item, out var wide) || wide > byte.MaxValue)
        {
            return false;
        }

        value = (byte)wide;
        return true;
    }

    /// <summary>Reads a field that is a <c>U4</c>, refusing one no <c>U4</c> holds.</summary>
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

    /// <summary>Reads a <em>reported</em> byte - <c>QUA</c> - or <see langword="null"/> when it is not one.</summary>
    /// <remarks>
    /// <strong>Reported, so it neither refuses the body nor pretends.</strong> A number handed to
    /// the caller and neither matched nor ordered by this end says nothing about which material the
    /// entry is for, so one that is missing or cannot be read costs the caller that number and not
    /// the reply. It used to be nought, or 255 for a quantity of three hundred, because the property
    /// was a plain <c>byte</c> that could not say anything else.
    /// </remarks>
    private static byte? ReportedByte(SecsItem item)
        => TryReadUnsigned(item, out var value) && value <= byte.MaxValue ? (byte)value : null;

    /// <summary>Reads a <em>reported</em> <c>U4</c> - <c>TTC</c>, <c>ERRCODE</c> - or <see langword="null"/>.</summary>
    /// <remarks>See <see cref="ReportedByte"/>.</remarks>
    private static uint? ReportedU4(SecsItem item) => TryReadU4(item, out var value) ? value : null;

    /// <summary>Writes a reported <c>U4</c>, or a zero-length one when there is nothing to report.</summary>
    private static SecsItem U4OrNone(uint? value) => value is { } known ? SecsItem.U4(known) : SecsItem.U4();

    /// <summary>Reads an unsigned field in whatever numeric format arrived.</summary>
    /// <remarks>
    /// <strong>Tolerant of the format, and never of the value.</strong> A location, a destination,
    /// a port, a status, a <c>DATAID</c> and a step index are each <em>matched</em>: the number
    /// names something. So a value too large for its field is not read, where it used to be
    /// clamped onto the field's maximum because "dropping the message would hide which material the
    /// bug is about" - the sentence every other codec in this repository copied, and the one that
    /// defeats itself: the clamp did not hide the material, it put it somewhere else. A refusal
    /// leaves the sender's own number in the trace, where the bug is.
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
            case SecsFormat.ASCII:
            case SecsFormat.JIS8:
                return ulong.TryParse(item.GetString().Trim(), CultureInfo.InvariantCulture, out value);
            default:
                return false;
        }

        static bool NonNegative(long candidate, out ulong value)
        {
            value = candidate < 0 ? 0 : (ulong)candidate;
            return candidate >= 0;
        }
    }

    // ----------------------------------------------------------------- the handoff protocol

    /// <summary>Writes S4F27's body: the nine items that describe a link.</summary>
    /// <remarks>
    /// Positional, like every other body in this stream, because the reference gives the row an
    /// item list and no names on the wire. <c>TRROLE</c> goes out as the table's own word rather
    /// than as a number - it is an <c>A</c>, and SOURCE and DESTINATION are what the table says.
    /// </remarks>
    internal static SecsItem HandoffLinkBody(MaterialHandoffLink link) => SecsItem.L(
        SecsItem.A(link.EquipmentName).Named("EQNAME"),
        SecsItem.A(link.Link).Named("TRLINK"),
        SecsItem.A(link.ObjectName).Named("TROBJNAME"),
        SecsItem.A(link.ObjectType).Named("TROBJTYPE"),
        SecsItem.A(link.Port).Named("TRPORT"),
        SecsItem.A(RoleWord(link.Role)).Named("TRROLE"),
        SecsItem.A(link.PartnerName).Named("TRPTNR"),
        SecsItem.A(link.PartnerPort).Named("TRPTPORT"),
        SecsItem.A(link.Location).Named("TRLOCATION"));

    /// <summary>Writes S4F19's body: a DATAID, a job name, and S4F27's link block without EQNAME.</summary>
    /// <param name="request">The job.</param>
    /// <returns>Ten items.</returns>
    /// <remarks>
    /// The link block is <see cref="HandoffLinkBody"/>'s, in the same order and minus its first
    /// item - which is the whole of the difference between the two rows, and the reason this body
    /// needed no guessing.
    /// </remarks>
    internal static SecsItem TransferJobBody(MaterialTransferJobRequest request) => SecsItem.L(
        SecsItem.U4(request.DataId).Named("DATAID"),
        SecsItem.A(request.JobName).Named("TRJOBNAME"),
        SecsItem.A(request.Link.Link).Named("TRLINK"),
        SecsItem.A(request.Link.ObjectName).Named("TROBJNAME"),
        SecsItem.A(request.Link.ObjectType).Named("TROBJTYPE"),
        SecsItem.A(request.Link.Port).Named("TRPORT"),
        SecsItem.A(RoleWord(request.Link.Role)).Named("TRROLE"),
        SecsItem.A(request.Link.PartnerName).Named("TRPTNR"),
        SecsItem.A(request.Link.PartnerPort).Named("TRPTPORT"),
        SecsItem.A(request.Link.Location).Named("TRLOCATION"));

    /// <summary>Reads S4F19's body.</summary>
    /// <param name="body">The item.</param>
    /// <param name="request">The job.</param>
    /// <returns>
    /// <see langword="false"/> when the body is not ten items, names no link, or carries a
    /// <c>DATAID</c> that is not a number a <c>U4</c> holds.
    /// </returns>
    /// <remarks>
    /// A job with no <c>TRLINK</c> is refused for the reason <see cref="TryReadHandoffLink"/> gives:
    /// every later message addresses the link by that string. A job with no <c>TRJOBNAME</c> is
    /// allowed, because S4F20 mints the identifier everything afterwards uses. The <c>DATAID</c> is
    /// matched - it ties the job to the S4F25 inquire before it - so one this end cannot read is
    /// refused rather than read as nought or clamped onto another job's number.
    /// </remarks>
    internal static bool TryReadTransferJob(SecsItem? body, out MaterialTransferJobRequest? request)
    {
        request = null;

        if (body is not { IsList: true, Count: 10 })
        {
            return false;
        }

        var link = Text(body[2]);

        if (link.Length == 0
            || !TryReadU4(body[0], out var dataId)
            || !TryReadText(body[1], out var jobName)
            || !TryReadText(body[3], out var objectName)
            || !TryReadText(body[4], out var objectType)
            || !TryReadText(body[5], out var port)
            || !TryReadText(body[6], out var role)
            || !TryReadText(body[7], out var partnerName)
            || !TryReadText(body[8], out var partnerPort)
            || !TryReadText(body[9], out var location))
        {
            return false;
        }

        request = new MaterialTransferJobRequest
        {
            DataId = dataId,
            JobName = jobName,
            Link = new MaterialHandoffLink
            {
                Link = link,
                ObjectName = objectName,
                ObjectType = objectType,
                Port = port,
                Role = ReadRole(role),
                PartnerName = partnerName,
                PartnerPort = partnerPort,
                Location = location,
            },
        };

        return true;
    }

    /// <summary>Writes S4F20's body: the job identifier, then the verdict.</summary>
    internal static SecsItem TransferJobResultBody(string jobId, MaterialTransferJobResult result) => SecsItem.L(
        SecsItem.A(jobId).Named("TRJOBID"),
        SecsItem.A(result.Acknowledgement).Named("TRACK"),
        U4OrNone(result.ErrorCode).Named("ERRCODE"),
        SecsItem.A(result.ErrorText).Named("ERRTEXT"));

    /// <summary>Writes S4F22's body: the verdict, with no identifier because the command named one.</summary>
    internal static SecsItem TransferJobCommandResultBody(MaterialTransferJobResult result) => SecsItem.L(
        SecsItem.A(result.Acknowledgement).Named("TRACK"),
        U4OrNone(result.ErrorCode).Named("ERRCODE"),
        SecsItem.A(result.ErrorText).Named("ERRTEXT"));

    /// <summary>Reads the three items S4F20 and S4F22 share.</summary>
    /// <param name="body">The reply body.</param>
    /// <param name="offset">0 for S4F22, 1 for S4F20, which carries a TRJOBID first.</param>
    /// <returns>The verdict.</returns>
    /// <remarks>
    /// <c>TRACK</c> comes back as the text it is, and so does <c>ERRCODE</c> - see
    /// <see cref="MaterialTransferJobResult"/> for why neither is a verdict. <c>ERRCODE</c> is a
    /// reported number; see <see cref="ReportedU4"/>.
    /// </remarks>
    internal static MaterialTransferJobResult ReadTransferJobResult(SecsItem body, int offset) => new(
        Text(body[offset]),
        ReportedU4(body[offset + 1]),
        Text(body[offset + 2]));

    /// <summary>Writes S4F21's body: a job, a command name and its parameters.</summary>
    /// <remarks>
    /// <see cref="HandoffCommandBody"/>'s shape without the <c>MCINDEX</c>, which S4F29 has and
    /// S4F21 does not - a command on a job addresses the job, where a command on a handoff
    /// addresses one step of it.
    /// </remarks>
    internal static SecsItem TransferJobCommandBody(
        string jobId,
        string command,
        IReadOnlyList<(string Name, string Value)> parameters)
    {
        var pairs = new SecsItem[parameters.Count];

        for (var i = 0; i < parameters.Count; i++)
        {
            pairs[i] = SecsItem.L(
                SecsItem.A(parameters[i].Name).Named("CPNAME"),
                SecsItem.A(parameters[i].Value).Named("CPVAL"));
        }

        return SecsItem.L(
            SecsItem.A(jobId).Named("TRJOBID"),
            SecsItem.A(command).Named("TRCMDNAME"),
            SecsItem.L(pairs));
    }

    /// <summary>Reads S4F21's body.</summary>
    /// <param name="body">The item.</param>
    /// <param name="jobId">TRJOBID.</param>
    /// <param name="command">TRCMDNAME.</param>
    /// <param name="parameters">The CPNAME and CPVAL pairs, which may be empty.</param>
    /// <returns>
    /// <see langword="false"/> when the body is not three items, names no job, or carries a
    /// parameter that is not a pair of text items.
    /// </returns>
    /// <remarks>
    /// <strong>A list of n parameters is n, and a command runs with what the host sent or not at
    /// all</strong> - chapter 99's rule, which this reader was missed by. An entry that was not a
    /// pair used to be dropped and a name or value that was not text read as the empty string, so
    /// <see cref="MaterialTransferJobs.AnswerCommand"/> ran the command with less than the host
    /// sent. A parameter list that is not a list at all used to read as none.
    /// </remarks>
    internal static bool TryReadTransferJobCommand(
        SecsItem? body,
        out string jobId,
        out string command,
        out IReadOnlyList<(string Name, string Value)> parameters)
    {
        jobId = string.Empty;
        command = string.Empty;
        parameters = [];

        if (body is not { IsList: true, Count: 3 })
        {
            return false;
        }

        jobId = Text(body[0]);

        if (jobId.Length == 0)
        {
            return false;
        }

        if (!TryReadText(body[1], out command) || !TryReadParameters(body[2], out var pairs))
        {
            return false;
        }

        parameters = pairs;
        return true;
    }

    /// <summary>Reads a <c>CPNAME</c> and <c>CPVAL</c> list, every entry a pair of text items or none.</summary>
    /// <remarks>
    /// Both items are <c>A</c> in the dictionary and neither is inferred, so what is not text is
    /// not read - the reading <c>Barbatos.SecsGem.Subsystems</c> gives S18F1's identical list. A
    /// repeated name is kept twice, because the list carries both and the handler decides.
    /// </remarks>
    private static bool TryReadParameters(SecsItem list, out List<(string Name, string Value)> parameters)
    {
        parameters = [];

        if (!list.IsList)
        {
            return false;
        }

        foreach (var entry in list.Items)
        {
            if (entry is not { IsList: true, Count: 2 }
                || !IsText(entry[0])
                || !IsText(entry[1]))
            {
                parameters = [];
                return false;
            }

            parameters.Add((Text(entry[0]), Text(entry[1])));
        }

        return true;

        static bool IsText(SecsItem item) => !item.IsList && item.Format.IsText();
    }

    /// <summary>Reads S4F20's <c>TRJOBID</c>, refusing one that is there and is not text.</summary>
    internal static bool TryReadJobId(SecsItem item, out string jobId) => TryReadText(item, out jobId);

    /// <summary>Reads an unsigned item of any width for a caller outside this class.</summary>
    /// <remarks>
    /// The caller is S4F25, whose two numbers this end treats differently - a <c>DATAID</c> it
    /// matches and a <c>DATALENGTH</c> it only orders - so it is handed the number as it arrived
    /// and decides.
    /// </remarks>
    internal static bool TryReadUnsignedOf(SecsItem item, out ulong value) => TryReadUnsigned(item, out value);

    /// <summary>Writes S4F23's body: a job, its state, and a reason when there is one.</summary>
    internal static SecsItem TransferJobAlertBody(
        string jobId,
        string jobName,
        MaterialTransferJobState state,
        uint errorCode,
        string errorText) => SecsItem.L(
        SecsItem.A(jobId).Named("TRJOBID"),
        SecsItem.A(jobName).Named("TRJOBNAME"),
        SecsItem.U1((byte)state).Named("TRJOBMS"),
        SecsItem.U4(errorCode).Named("ERRCODE"),
        SecsItem.A(errorText).Named("ERRTEXT"));

    /// <summary>Reads S4F23's body.</summary>
    /// <param name="body">The item.</param>
    /// <param name="alert">The alert.</param>
    /// <returns><see langword="false"/> when the body is not five items, names no job, or carries a state the reference does not.</returns>
    /// <remarks>
    /// <strong>A state outside the table is a refusal, not a fold.</strong> <c>TRJOBMS</c> reserves
    /// nothing - six codes and nothing above - so there is no catch-all member to put a seventh on,
    /// and inventing one would report a state the machine never claimed.
    /// </remarks>
    internal static bool TryReadTransferJobAlert(SecsItem? body, out MaterialTransferJobAlertEventArgs? alert)
    {
        alert = null;

        if (body is not { IsList: true, Count: 5 })
        {
            return false;
        }

        var jobId = Text(body[0]);

        if (jobId.Length == 0 || !TryReadUnsigned(body[2], out var state) || state > (ulong)MaterialTransferJobState.Cancelled)
        {
            return false;
        }

        alert = new MaterialTransferJobAlertEventArgs
        {
            JobId = jobId,
            JobName = Text(body[1]),
            State = (MaterialTransferJobState)state,
            ErrorCode = ReportedU4(body[3]),
            ErrorText = Text(body[4]),
        };

        return true;
    }

    /// <summary>Reads S4F27's body.</summary>
    /// <param name="body">The item.</param>
    /// <param name="link">The link.</param>
    /// <returns><see langword="false"/> when the body is not nine items, or names no link.</returns>
    /// <remarks>
    /// A link with no <c>TRLINK</c> is refused rather than kept under an empty name: every later
    /// message in the protocol addresses a link by that string, so one without it could never be
    /// acted on and keeping it would put an unusable entry in an application's table.
    /// </remarks>
    internal static bool TryReadHandoffLink(SecsItem? body, out MaterialHandoffLink? link)
    {
        link = null;

        if (body is not { IsList: true, Count: 9 })
        {
            return false;
        }

        var name = Text(body[1]);

        if (name.Length == 0
            || !TryReadText(body[0], out var equipmentName)
            || !TryReadText(body[2], out var objectName)
            || !TryReadText(body[3], out var objectType)
            || !TryReadText(body[4], out var port)
            || !TryReadText(body[5], out var role)
            || !TryReadText(body[6], out var partnerName)
            || !TryReadText(body[7], out var partnerPort)
            || !TryReadText(body[8], out var location))
        {
            return false;
        }

        link = new MaterialHandoffLink
        {
            Link = name,
            EquipmentName = equipmentName,
            ObjectName = objectName,
            ObjectType = objectType,
            Port = port,
            Role = ReadRole(role),
            PartnerName = partnerName,
            PartnerPort = partnerPort,
            Location = location,
        };

        return true;
    }

    /// <summary>Writes S4F29's body: a link, an index, a command name and its parameters.</summary>
    internal static SecsItem HandoffCommandBody(
        string link,
        uint index,
        string command,
        IReadOnlyList<(string Name, string Value)> parameters)
    {
        var pairs = new SecsItem[parameters.Count];

        for (var i = 0; i < parameters.Count; i++)
        {
            pairs[i] = SecsItem.L(
                SecsItem.A(parameters[i].Name).Named("CPNAME"),
                SecsItem.A(parameters[i].Value).Named("CPVAL"));
        }

        return SecsItem.L(
            SecsItem.A(link).Named("TRLINK"),
            SecsItem.U4(index).Named("MCINDEX"),
            SecsItem.A(command).Named("HOCMDNAME"),
            SecsItem.L(pairs));
    }

    /// <summary>Writes the body of S4F31: a link, an index and an acknowledgement.</summary>
    internal static SecsItem HandoffCompleteBody(string link, uint index, byte code) => SecsItem.L(
        SecsItem.A(link).Named("TRLINK"),
        SecsItem.U4(index).Named("MCINDEX"),
        SecsItem.B(code).Named("HOACK"));

    /// <summary>Writes the body of S4F33: a link, an acknowledgement and a reason.</summary>
    internal static SecsItem HandoffVerifiedBody(string link, byte code, uint errorCode, string errorText)
        => SecsItem.L(
            SecsItem.A(link).Named("TRLINK"),
            SecsItem.B(code).Named("HOACK"),
            SecsItem.U4(errorCode).Named("ERRCODE"),
            SecsItem.A(errorText).Named("ERRTEXT"));

    /// <summary>Writes the body of S4F35 and S4F39: a link alone.</summary>
    /// <remarks>
    /// A one-item list rather than the bare <c>TRLINK</c>, which is a choice and worth saying: the
    /// reference gives these rows an item list of one, and every other row in the protocol is a
    /// list. A reader here accepts either, because a machine sending the bare item is doing the
    /// sensible thing with an ambiguous row.
    /// </remarks>
    internal static SecsItem HandoffLinkOnlyBody(string link)
        => SecsItem.L(SecsItem.A(link).Named("TRLINK"));

    /// <summary>Writes the body of S4F37 and S4F41: a link and an acknowledgement.</summary>
    internal static SecsItem HandoffAnswerBody(string link, byte code, string item) => SecsItem.L(
        SecsItem.A(link).Named("TRLINK"),
        SecsItem.B(code).Named(item));

    /// <summary>Reads whichever of the seven per-link bodies arrived.</summary>
    /// <param name="notice">Which row it is, which decides the shape expected.</param>
    /// <param name="body">The item.</param>
    /// <param name="link">The link name.</param>
    /// <param name="index">MCINDEX, or zero.</param>
    /// <param name="command">HOCMDNAME, or empty.</param>
    /// <param name="parameters">The CPNAME and CPVAL pairs, or empty.</param>
    /// <param name="code">The acknowledgement byte, or zero for the three rows that carry none.</param>
    /// <param name="errorCode">ERRCODE, or zero.</param>
    /// <param name="errorText">ERRTEXT, or empty.</param>
    /// <returns>
    /// <see langword="false"/> when the body names no link, carries a field this end cannot read,
    /// or is one of the four acknowledgement rows and carries no acknowledgement it can read.
    /// </returns>
    /// <remarks>
    /// <para>
    /// One reader for four shapes, switching on the function the way the writers are switched by
    /// the caller. A missing index or a missing reason leaves a step that still says which link it
    /// is about and which step it is, so either may be absent.
    /// </para>
    /// <para>
    /// <strong>What is there is read as itself, or the notice is not read.</strong> An
    /// <c>MCINDEX</c> that is text or wider than a <c>U4</c> used to read as step nought or step
    /// 4294967295, a parameter that was not a pair was dropped, and an acknowledgement that was
    /// missing or unreadable read as nought - <em>accepted</em>, on the four rows whose whole point
    /// is the acknowledgement. Each would have been raised as a step the other end never reported.
    /// <c>ERRCODE</c> is a reported number, so it is the exception; see <see cref="ReportedU4"/>.
    /// </para>
    /// </remarks>
    internal static bool TryReadHandoffNotice(
        MaterialHandoffNotice notice,
        SecsItem? body,
        out string link,
        out uint index,
        out string command,
        out List<(string Name, string Value)> parameters,
        out byte code,
        out uint? errorCode,
        out string errorText)
    {
        link = string.Empty;
        index = 0;
        command = string.Empty;
        parameters = [];
        code = 0;
        errorCode = null;
        errorText = string.Empty;

        if (body is null)
        {
            return false;
        }

        // S4F35 and S4F39 carry one item, so a machine that sent the bare TRLINK rather than a
        // list of one is read rather than refused: the row is a list of one and the two encodings
        // are indistinguishable in intent.
        var items = body.IsList ? body : SecsItem.L(body);

        if (items.Count == 0)
        {
            return false;
        }

        link = Text(items[0]);

        if (link.Length == 0)
        {
            return false;
        }

        switch (notice)
        {
            case MaterialHandoffNotice.Command:
                if ((items.Count >= 2 && !TryReadU4(items[1], out index))
                    || (items.Count >= 3 && !TryReadText(items[2], out command))
                    || (items.Count >= 4 && !TryReadParameters(items[3], out parameters)))
                {
                    return false;
                }

                break;

            case MaterialHandoffNotice.CommandComplete:
                if (items.Count < 3 || !TryReadU4(items[1], out index) || ReadCode(items[2]) is not { } completed)
                {
                    return false;
                }

                code = completed;
                break;

            case MaterialHandoffNotice.Verified:
                if (items.Count < 2 || ReadCode(items[1]) is not { } verified)
                {
                    return false;
                }

                code = verified;
                errorCode = items.Count >= 3 ? ReportedU4(items[2]) : null;
                errorText = items.Count >= 4 ? Text(items[3]) : string.Empty;
                break;

            case MaterialHandoffNotice.CancelReadyAcknowledge or MaterialHandoffNotice.HaltAcknowledge:
                if (items.Count < 2 || ReadCode(items[1]) is not { } answered)
                {
                    return false;
                }

                code = answered;
                break;

            default:
                break;
        }

        return true;
    }

    /// <summary>The word <c>TRROLE</c> carries for a role.</summary>
    /// <remarks>
    /// <see cref="MaterialHandoffRole.Other"/> goes out as an empty string rather than as the word
    /// "Other", which no table names: a role this end cannot name is a role it does not state.
    /// </remarks>
    private static string RoleWord(MaterialHandoffRole role) => role switch
    {
        MaterialHandoffRole.Source => "SOURCE",
        MaterialHandoffRole.Destination => "DESTINATION",
        _ => string.Empty,
    };

    /// <summary>Reads <c>TRROLE</c>, ordinal and case-sensitive.</summary>
    /// <remarks>
    /// Ordinal because the table's words are identifiers on a wire, which is the comparison this
    /// repository uses everywhere but for a stream's prose name. A machine sending "source" in
    /// lower case is not sending the word the table names, and reading it anyway would be deciding
    /// which side is holding the material on the strength of a guess.
    /// </remarks>
    private static MaterialHandoffRole ReadRole(string word) => word switch
    {
        "SOURCE" => MaterialHandoffRole.Source,
        "DESTINATION" => MaterialHandoffRole.Destination,
        _ => MaterialHandoffRole.Other,
    };
}
