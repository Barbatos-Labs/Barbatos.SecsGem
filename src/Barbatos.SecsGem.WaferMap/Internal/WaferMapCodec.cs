// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Numerics;

namespace Barbatos.SecsGem.WaferMap;

/// <summary>
/// Every stream 12 body, written and read in one place.
/// </summary>
/// <remarks>
/// <para>
/// The two ends of a wafer map conversation read and write the same nineteen bodies from opposite
/// directions, and the only way to be sure they agree is for there to be one copy of each. Both
/// <see cref="WaferMapEquipment"/> and <see cref="WaferMapHost"/> go through this class, so a
/// change to a body is a change to both ends or it does not compile.
/// </para>
/// <para>
/// <strong>What is firm and what is inferred.</strong> The item lists come from the catalogue
/// shipped in this repository, which flags S12F1 and S12F19 as a representative subset and the
/// other seventeen functions as definitions. What a flat item list cannot express is nesting, and
/// four bodies need it: S12F7, S12F11, S12F14 and S12F18 each carry a repeating pair - a row
/// descriptor and its bins, or a coordinate and its bins - and a body with one <c>RSINF</c> beside
/// one <c>BINLT</c> could describe exactly one row, which is not a map. So those four are written
/// as a list of two-element entries:
/// </para>
/// <code>
/// S12F7   L,3 { MID, IDTYP, L,n { L,2 { RSINF, BINLT } } }      map data type 1
/// S12F9   L,4 { MID, IDTYP, STRP, BINLT }                       map data type 2
/// S12F11  L,3 { MID, IDTYP, L,n { L,2 { XYPOS, BINLT } } }      map data type 3
/// S12F14  as S12F7      S12F16  as S12F9      S12F18  as S12F11
/// </code>
/// <para>
/// The readers do not insist on it. A body whose third element is a bare <c>RSINF</c> followed by a
/// bare <c>BINLT</c> - the flat shape, one row - reads as a map of one row rather than as a format
/// error, because a machine that sends it is not wrong about anything that matters. If a vendor
/// turns out to nest differently again, this file is the only one to change.
/// </para>
/// <para>
/// <strong>Formats are read tolerantly and written exactly.</strong> Writing follows the
/// catalogue - <c>MID</c> as <c>A</c>, <c>ROWCT</c> as <c>U2</c>, <c>BINLT</c> as <c>B</c>, and so
/// on - because a receiver is entitled to the format the standard names. Reading accepts any
/// numeric format for a numeric field and either <c>B</c> or <c>U1</c> for bins, because a map
/// refused over <c>U2</c> where <c>U4</c> was expected is a wafer nobody can probe.
/// </para>
/// <para>
/// <strong>The format is what is tolerated, never the value.</strong> A field that is there and
/// cannot be read as itself refuses the body, and only a zero-length one keeps its default. Until
/// that was so a number too wide arrived as its field's maximum and a word as nought, and nought
/// in this stream is <em>map correctly received</em>.
/// </para>
/// </remarks>
internal static class WaferMapCodec
{
    // ---------------------------------------------------------------- setup data

    /// <summary>S12F1 - Map Setup Data Send.</summary>
    internal static SecsItem SetupSendBody(WaferMapSetup setup)
        => SecsItem.L(
            SecsItem.A(setup.MaterialId).Named("MID"),
            SecsItem.U1((byte)setup.IdType).Named("IDTYP"),
            SecsItem.U1(setup.FirstLocation).Named("FNLOC"),
            (setup.FlatRotation is { } rotation ? SecsItem.U2(rotation) : SecsItem.U2()).Named("FFROT"),
            SecsItem.U1(setup.OriginLocation).Named("ORLOC"),
            SecsItem.U1(setup.ReportPointSelection).Named("RPSEL"),
            ReferencePoints(setup.ReferencePoints),
            SecsItem.A(setup.DieUnits).Named("DUTMS"),
            SecsItem.U2(setup.DieSizeX).Named("XDIES"),
            SecsItem.U2(setup.DieSizeY).Named("YDIES"),
            SecsItem.U2(setup.RowCount).Named("ROWCT"),
            SecsItem.U4(setup.ColumnCount).Named("COLCT"),
            SecsItem.A(setup.NullBinCode.ToString()).Named("NULBC"),
            SecsItem.A(setup.ProductId).Named("PRDCT"),
            (setup.ProcessAxis is { } axis ? SecsItem.U1(axis) : SecsItem.U1()).Named("PRAXI"));

    /// <summary>Reads S12F1.</summary>
    internal static bool TryReadSetupSend(SecsItem? body, out WaferMapSetup? setup)
    {
        setup = null;

        if (body is null || !body.IsList || body.Count < 15)
        {
            return false;
        }

        var items = body.Items;

        if (!TryReadText(items[0], out var materialId)
            || !TryReadIdType(items[1], out var idType)
            || !TryReadByte(items[2], out var firstLocation)
            || !TryReadUInt16(items[3], out var flatRotation)
            || !TryReadByte(items[4], out var originLocation)
            || !TryReadByte(items[5], out var reportPointSelection)
            || ReadReferencePoints(items[6]) is not { } referencePoints
            || !TryReadText(items[7], out var dieUnits)
            || !TryReadUInt16(items[8], out var dieSizeX)
            || !TryReadUInt16(items[9], out var dieSizeY)
            || !TryReadUInt16(items[10], out var rowCount)
            || !TryReadUInt32(items[11], out var columnCount)
            || !TryReadCharacter(items[12], out var nullBinCode)
            || !TryReadText(items[13], out var productId)
            || !TryReadByte(items[14], out var processAxis))
        {
            return false;
        }

        setup = new WaferMapSetup
        {
            MaterialId = materialId,
            IdType = idType,
            FirstLocation = firstLocation ?? 0,
            FlatRotation = flatRotation,
            OriginLocation = originLocation ?? 0,
            ReportPointSelection = reportPointSelection ?? 0,
            ReferencePoints = referencePoints,
            DieUnits = dieUnits,
            DieSizeX = dieSizeX ?? 0,
            DieSizeY = dieSizeY ?? 0,
            RowCount = rowCount ?? 0,
            ColumnCount = columnCount ?? 0,
            NullBinCode = nullBinCode,
            ProductId = productId,
            ProcessAxis = processAxis,
        };

        return true;
    }

    /// <summary>S12F3 - Map Setup Data Request.</summary>
    internal static SecsItem SetupRequestBody(WaferMapSetupRequest request)
        => SecsItem.L(
            SecsItem.A(request.MaterialId).Named("MID"),
            SecsItem.U1((byte)request.IdType).Named("IDTYP"),
            SecsItem.A(request.MapFormat).Named("MAPFT"),
            SecsItem.U1(request.FirstLocation).Named("FNLOC"),
            SecsItem.U2(request.FlatRotation).Named("FFROT"),
            SecsItem.U1(request.OriginLocation).Named("ORLOC"),
            SecsItem.U1(request.ProcessAxis).Named("PRAXI"),
            SecsItem.B(request.BinCodeEquivalents.ToArray()).Named("BCEQU"),
            SecsItem.A(request.NullBinCode.ToString()).Named("NULBC"));

    /// <summary>Reads S12F3.</summary>
    internal static bool TryReadSetupRequest(SecsItem? body, out WaferMapSetupRequest? request)
    {
        request = null;

        if (body is null || !body.IsList || body.Count < 9)
        {
            return false;
        }

        var items = body.Items;

        if (!TryReadText(items[0], out var materialId)
            || !TryReadIdType(items[1], out var idType)
            || !TryReadText(items[2], out var mapFormat)
            || !TryReadByte(items[3], out var firstLocation)
            || !TryReadUInt16(items[4], out var flatRotation)
            || !TryReadByte(items[5], out var originLocation)
            || !TryReadByte(items[6], out var processAxis)
            || !TryReadBins(items[7], out var binCodeEquivalents)
            || !TryReadCharacter(items[8], out var nullBinCode))
        {
            return false;
        }

        request = new WaferMapSetupRequest
        {
            MaterialId = materialId,
            IdType = idType,
            MapFormat = mapFormat,
            FirstLocation = firstLocation ?? 0,
            FlatRotation = flatRotation ?? 0,
            OriginLocation = originLocation ?? 0,
            ProcessAxis = processAxis ?? 0,
            BinCodeEquivalents = binCodeEquivalents,
            NullBinCode = nullBinCode,
        };

        return true;
    }

    /// <summary>S12F4 - Map Setup Data. A zero-length list is E5 saying there is no map.</summary>
    internal static SecsItem SetupBody(WaferMapSetup? setup)
        => setup is null
            ? SecsItem.L()
            : SecsItem.L(
                SecsItem.A(setup.MaterialId).Named("MID"),
                SecsItem.U1((byte)setup.IdType).Named("IDTYP"),
                SecsItem.U1(setup.FirstLocation).Named("FNLOC"),
                SecsItem.U1(setup.OriginLocation).Named("ORLOC"),
                SecsItem.U1(setup.ReportPointSelection).Named("RPSEL"),
                ReferencePoints(setup.ReferencePoints),
                SecsItem.A(setup.DieUnits).Named("DUTMS"),
                SecsItem.U2(setup.DieSizeX).Named("XDIES"),
                SecsItem.U2(setup.DieSizeY).Named("YDIES"),
                SecsItem.U2(setup.RowCount).Named("ROWCT"),
                SecsItem.U4(setup.ColumnCount).Named("COLCT"),
                SecsItem.A(setup.ProductId).Named("PRDCT"),
                SecsItem.B(setup.BinCodeEquivalents.ToArray()).Named("BCEQU"),
                SecsItem.A(setup.NullBinCode.ToString()).Named("NULBC"),
                (setup.MapLocationCount is { } locations ? SecsItem.U4(locations) : SecsItem.U4()).Named("MLCL"));

    /// <summary>Reads S12F4. <see langword="true"/> with a <see langword="null"/> setup is "no map for that material".</summary>
    internal static bool TryReadSetup(SecsItem? body, out WaferMapSetup? setup)
    {
        setup = null;

        if (body is null || !body.IsList)
        {
            return false;
        }

        if (body.Count == 0)
        {
            return true;
        }

        if (body.Count < 15)
        {
            return false;
        }

        var items = body.Items;

        if (!TryReadText(items[0], out var materialId)
            || !TryReadIdType(items[1], out var idType)
            || !TryReadByte(items[2], out var firstLocation)
            || !TryReadByte(items[3], out var originLocation)
            || !TryReadByte(items[4], out var reportPointSelection)
            || ReadReferencePoints(items[5]) is not { } referencePoints
            || !TryReadText(items[6], out var dieUnits)
            || !TryReadUInt16(items[7], out var dieSizeX)
            || !TryReadUInt16(items[8], out var dieSizeY)
            || !TryReadUInt16(items[9], out var rowCount)
            || !TryReadUInt32(items[10], out var columnCount)
            || !TryReadText(items[11], out var productId)
            || !TryReadBins(items[12], out var binCodeEquivalents)
            || !TryReadCharacter(items[13], out var nullBinCode)
            || !TryReadUInt32(items[14], out var mapLocationCount))
        {
            return false;
        }

        setup = new WaferMapSetup
        {
            MaterialId = materialId,
            IdType = idType,
            FirstLocation = firstLocation ?? 0,
            OriginLocation = originLocation ?? 0,
            ReportPointSelection = reportPointSelection ?? 0,
            ReferencePoints = referencePoints,
            DieUnits = dieUnits,
            DieSizeX = dieSizeX ?? 0,
            DieSizeY = dieSizeY ?? 0,
            RowCount = rowCount ?? 0,
            ColumnCount = columnCount ?? 0,
            ProductId = productId,
            BinCodeEquivalents = binCodeEquivalents,
            NullBinCode = nullBinCode,
            MapLocationCount = mapLocationCount,
        };

        return true;
    }

    // ------------------------------------------------------------ the handshake

    /// <summary>S12F5 - Map Transmit Inquire.</summary>
    internal static SecsItem TransmitInquiryBody(WaferMapTransmitInquiry inquiry)
        => SecsItem.L(
            SecsItem.A(inquiry.MaterialId).Named("MID"),
            SecsItem.U1((byte)inquiry.IdType).Named("IDTYP"),
            SecsItem.A(inquiry.MapFormat).Named("MAPFT"),
            SecsItem.U4(inquiry.MapLocationCount).Named("MLCL"));

    /// <summary>Reads S12F5.</summary>
    /// <param name="body">The message body.</param>
    /// <param name="inquiry">What is about to be sent.</param>
    /// <param name="refusal">
    /// What to answer when it cannot be read: <c>GRNT1</c> 3, "invalid MID/IDTYP", when it is the
    /// material that could not be, and the first of the codes E5 leaves for another error when it
    /// is the format or the size - which says no without blaming a material that read perfectly.
    /// </param>
    /// <remarks>
    /// <c>MLCL</c> is the one number of this stream that keeps a clamp, because it is the one that
    /// is only ever <em>ordered</em>: a host compares it with the room it has, and every count from
    /// 4294967295 up comes out of that comparison the same way. One it cannot read at all is
    /// refused, where it used to be nought - a map that fits anywhere.
    /// </remarks>
    internal static bool TryReadTransmitInquiry(
        SecsItem? body,
        out WaferMapTransmitInquiry? inquiry,
        out WaferMapTransmitGrant refusal)
    {
        inquiry = null;
        refusal = WaferMapTransmitGrant.InvalidMaterial;

        if (body is null || !body.IsList || body.Count < 4)
        {
            return false;
        }

        var items = body.Items;

        if (!TryReadText(items[0], out var materialId) || !TryReadIdType(items[1], out var idType))
        {
            return false;
        }

        if (!TryReadText(items[2], out var mapFormat) || !TryReadField(items[3], ulong.MaxValue, out var locations))
        {
            refusal = WaferMapTransmitGrant.Other;
            return false;
        }

        inquiry = new WaferMapTransmitInquiry
        {
            MaterialId = materialId,
            IdType = idType,
            MapFormat = mapFormat,
            MapLocationCount = (uint)Math.Min(locations ?? 0, uint.MaxValue),
        };

        return true;
    }

    // ------------------------------------------------------------- map data out

    /// <summary>S12F7 and S12F14 - map data type 1.</summary>
    internal static SecsItem RowDataBody(WaferMapRowData? data)
    {
        if (data is null)
        {
            return SecsItem.L();
        }

        var entries = new SecsItem[data.Rows.Count];

        for (var i = 0; i < data.Rows.Count; i++)
        {
            var row = data.Rows[i];

            entries[i] = SecsItem.L(
                SecsItem.I2(
                    Narrow(row.Row, nameof(WaferMapRow.Row)),
                    Narrow(row.StartColumn, nameof(WaferMapRow.StartColumn)),
                    Narrow(row.Increment, nameof(WaferMapRow.Increment))).Named("RSINF"),
                SecsItem.B(row.Bins.ToArray()).Named("BINLT"));
        }

        return SecsItem.L(
            SecsItem.A(data.MaterialId).Named("MID"),
            SecsItem.U1((byte)data.IdType).Named("IDTYP"),
            SecsItem.L(entries));
    }

    /// <summary>Reads S12F7 and S12F14.</summary>
    internal static bool TryReadRowData(SecsItem? body, out WaferMapRowData? data)
    {
        data = null;

        if (body is null || !body.IsList)
        {
            return false;
        }

        if (body.Count == 0)
        {
            return true;
        }

        if (body.Count < 3)
        {
            return false;
        }

        var items = body.Items;
        List<WaferMapRow> rows = [];

        if (!TryReadText(items[0], out var materialId)
            || !TryReadIdType(items[1], out var idType)
            || Entries(items, 2) is not { } entries)
        {
            return false;
        }

        foreach (var entry in entries)
        {
            if (!TryReadRow(entry.First, entry.Second, out var row) || row is null)
            {
                return false;
            }

            rows.Add(row);
        }

        data = new WaferMapRowData
        {
            MaterialId = materialId,
            IdType = idType,
            Rows = rows,
        };

        return true;
    }

    /// <summary>S12F9 and S12F16 - map data type 2.</summary>
    internal static SecsItem ArrayDataBody(WaferMapArrayData? data)
        => data is null
            ? SecsItem.L()
            : SecsItem.L(
                SecsItem.A(data.MaterialId).Named("MID"),
                SecsItem.U1((byte)data.IdType).Named("IDTYP"),
                Coordinate(data.Start, "STRP"),
                SecsItem.B(data.Bins.ToArray()).Named("BINLT"));

    /// <summary>Reads S12F9 and S12F16.</summary>
    internal static bool TryReadArrayData(SecsItem? body, out WaferMapArrayData? data)
    {
        data = null;

        if (body is null || !body.IsList)
        {
            return false;
        }

        if (body.Count == 0)
        {
            return true;
        }

        if (body.Count < 4)
        {
            return false;
        }

        var items = body.Items;

        if (!TryReadText(items[0], out var materialId)
            || !TryReadIdType(items[1], out var idType)
            || !TryReadCoordinate(items[2], out var start)
            || !TryReadBins(items[3], out var bins))
        {
            return false;
        }

        data = new WaferMapArrayData
        {
            MaterialId = materialId,
            IdType = idType,
            Start = start,
            Bins = bins,
        };

        return true;
    }

    /// <summary>S12F11 and S12F18 - map data type 3.</summary>
    internal static SecsItem PointDataBody(WaferMapPointData? data)
    {
        if (data is null)
        {
            return SecsItem.L();
        }

        var entries = new SecsItem[data.Points.Count];

        for (var i = 0; i < data.Points.Count; i++)
        {
            var point = data.Points[i];

            entries[i] = SecsItem.L(
                Coordinate(point.Position, "XYPOS"),
                SecsItem.B(point.Bins.ToArray()).Named("BINLT"));
        }

        return SecsItem.L(
            SecsItem.A(data.MaterialId).Named("MID"),
            SecsItem.U1((byte)data.IdType).Named("IDTYP"),
            SecsItem.L(entries));
    }

    /// <summary>Reads S12F11 and S12F18.</summary>
    internal static bool TryReadPointData(SecsItem? body, out WaferMapPointData? data)
    {
        data = null;

        if (body is null || !body.IsList)
        {
            return false;
        }

        if (body.Count == 0)
        {
            return true;
        }

        if (body.Count < 3)
        {
            return false;
        }

        var items = body.Items;
        List<WaferMapPoint> points = [];

        if (!TryReadText(items[0], out var materialId)
            || !TryReadIdType(items[1], out var idType)
            || Entries(items, 2) is not { } entries)
        {
            return false;
        }

        foreach (var entry in entries)
        {
            if (!TryReadCoordinate(entry.First, out var position) || !TryReadBins(entry.Second, out var bins))
            {
                return false;
            }

            points.Add(new WaferMapPoint { Position = position, Bins = bins });
        }

        data = new WaferMapPointData
        {
            MaterialId = materialId,
            IdType = idType,
            Points = points,
        };

        return true;
    }

    // -------------------------------------------------------------- map data in

    /// <summary>S12F13, S12F15 and S12F17 - a request for map data.</summary>
    /// <param name="request">What is wanted.</param>
    /// <param name="withBinSelection">S12F17 carries <c>SDBIN</c>; the other two do not.</param>
    internal static SecsItem DataRequestBody(WaferMapDataRequest request, bool withBinSelection)
    {
        var material = SecsItem.A(request.MaterialId).Named("MID");
        var idType = SecsItem.U1((byte)request.IdType).Named("IDTYP");

        return withBinSelection
            ? SecsItem.L(material, idType, SecsItem.B((byte)request.BinSelection).Named("SDBIN"))
            : SecsItem.L(material, idType);
    }

    /// <summary>Reads S12F13, S12F15 and S12F17.</summary>
    /// <param name="body">The message body.</param>
    /// <param name="withBinSelection">S12F17 carries <c>SDBIN</c>; the other two do not, and a third item there is not read.</param>
    /// <param name="request">What is wanted.</param>
    /// <remarks>
    /// An <c>SDBIN</c> left out keeps its default, the whole map. One that is there and is neither
    /// of the two codes E5 defines is a question this end did not understand, and it used to be
    /// answered as though the whole map had been asked for.
    /// </remarks>
    internal static bool TryReadDataRequest(SecsItem? body, bool withBinSelection, out WaferMapDataRequest? request)
    {
        request = null;

        if (body is null || !body.IsList || body.Count < 2)
        {
            return false;
        }

        var items = body.Items;
        byte? selection = null;

        if (!TryReadText(items[0], out var materialId)
            || !TryReadIdType(items[1], out var idType)
            || (withBinSelection && items.Length > 2 && !TryReadByte(items[2], out selection))
            || selection > (byte)WaferMapBinSelection.NonNullOnly)
        {
            return false;
        }

        request = new WaferMapDataRequest
        {
            MaterialId = materialId,
            IdType = idType,
            BinSelection = (WaferMapBinSelection)(selection ?? 0),
        };

        return true;
    }

    // ------------------------------------------------------------ error reports

    /// <summary>S12F19 - Map Error Report Send.</summary>
    internal static SecsItem ErrorReportBody(WaferMapError error, byte location)
        => SecsItem.L(
            SecsItem.B((byte)error).Named("MAPER"),
            SecsItem.U1(location).Named("DATLC"));

    /// <summary>Reads S12F19.</summary>
    /// <remarks>
    /// <strong><c>MAPER</c> has to be there.</strong> Its nought is <em>map correctly received</em>,
    /// so a report whose code could not be read used to be raised as a confirmation - the one
    /// message of this stream that turned a complaint into its opposite. A <c>DATLC</c> with
    /// nothing in it is a report that gives no location, and stays nought.
    /// </remarks>
    internal static bool TryReadErrorReport(SecsItem? body, out WaferMapError error, out byte location)
    {
        error = WaferMapError.ReceivedCorrectly;
        location = 0;

        if (body is null || !body.IsList || body.Count < 2)
        {
            return false;
        }

        if (!TryReadByte(body.Items[0], out var code)
            || code is null or > (byte)WaferMapError.NoCarrierAtLocation
            || !TryReadByte(body.Items[1], out var where))
        {
            return false;
        }

        error = (WaferMapError)code.Value;
        location = where ?? 0;

        return true;
    }

    // ---------------------------------------------------- acknowledgement codes

    /// <summary>Writes a one-item acknowledgement body - <c>SDACK</c>, <c>GRNT1</c> or <c>MDACK</c>.</summary>
    internal static SecsItem CodeBody(byte code, string name) => SecsItem.B(code).Named(name);

    /// <summary>Reads an acknowledgement code, descending into a list of one if that is what arrived.</summary>
    /// <returns>The code, or <see langword="null"/> when there is none to read.</returns>
    /// <remarks>
    /// The descent is not generosity for its own sake. E5 writes these replies as a single item and
    /// most equipment sends one, but a <c>L,1</c> wrapper is common enough in the field that
    /// refusing it would mean reporting a perfectly good acknowledgement as a protocol failure.
    /// </remarks>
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

    // --------------------------------------------------------------- the pieces

    /// <summary>Reads the repeating entries of a map data body, flat or nested.</summary>
    /// <param name="items">The body.</param>
    /// <param name="index">Where the entries start - always 2, after <c>MID</c> and <c>IDTYP</c>.</param>
    /// <returns>
    /// The entries, each a descriptor and its bins - or <see langword="null"/> when an element is
    /// neither a pair nor half of one.
    /// </returns>
    /// <remarks>
    /// <para>
    /// Three shapes arrive in practice and all three are accepted: a list of two-element lists,
    /// which is what this library writes; a list of pairs flattened into one list; and the pairs
    /// left bare in the body. See the remarks on this class for why.
    /// </para>
    /// <para>
    /// <strong>A map of n entries is n.</strong> An element that was neither - a list of one, or a
    /// descriptor left without its bins at the end of a flattened run - used to be skipped, so a
    /// map arrived a row or a point short and was accepted whole, where a row whose descriptor
    /// could not be read already refused it. The map is the die a machine will or will not
    /// process; one short of what was sent is refused like one that cannot be read. Two more ways
    /// to be short were still open: pairs left bare in the body were read as one entry however many
    /// there were, and a third item inside an entry was dropped without a word.
    /// </para>
    /// </remarks>
    private static List<(SecsItem First, SecsItem Second)>? Entries(ReadOnlySpan<SecsItem> items, int index)
    {
        List<(SecsItem, SecsItem)> entries = [];

        if (!items[index].IsList)
        {
            // Flat: MID, IDTYP, then <descriptor>, <bins> as many times as the map has entries. A
            // descriptor with no bins after it is half an entry, and half is not a map of none.
            if ((items.Length - index) % 2 != 0)
            {
                return null;
            }

            for (var i = index; i < items.Length; i += 2)
            {
                entries.Add((items[i], items[i + 1]));
            }

            return entries;
        }

        var list = items[index];

        for (var i = 0; i < list.Count; i++)
        {
            var element = list.Items[i];

            if (element is { IsList: true, Count: 2 })
            {
                entries.Add((element.Items[0], element.Items[1]));
                continue;
            }

            // A flattened list of pairs: descriptor, bins, descriptor, bins.
            if (!element.IsList && i + 1 < list.Count)
            {
                entries.Add((element, list.Items[i + 1]));
                i++;
                continue;
            }

            return null;
        }

        return entries;
    }

    private static bool TryReadRow(SecsItem descriptor, SecsItem bins, out WaferMapRow? row)
    {
        row = null;

        Span<int> values = stackalloc int[3];

        if (!TryReadSigned(descriptor, values) || !TryReadBins(bins, out var read))
        {
            return false;
        }

        row = new WaferMapRow
        {
            Row = values[0],
            StartColumn = values[1],
            Increment = values[2],
            Bins = read,
        };

        return true;
    }

    private static SecsItem Coordinate(WaferMapPosition position, string name)
        => SecsItem.I2(
            Narrow(position.X, nameof(WaferMapPosition.X)),
            Narrow(position.Y, nameof(WaferMapPosition.Y))).Named(name);

    private static bool TryReadCoordinate(SecsItem item, out WaferMapPosition position)
    {
        position = default;

        Span<int> values = stackalloc int[2];

        if (!TryReadSigned(item, values))
        {
            return false;
        }

        position = new WaferMapPosition(values[0], values[1]);
        return true;
    }

    private static SecsItem ReferencePoints(IReadOnlyList<WaferMapPosition> points)
    {
        var items = new SecsItem[points.Count];

        for (var i = 0; i < points.Count; i++)
        {
            items[i] = SecsItem.I4(points[i].X, points[i].Y).Named("REFP");
        }

        return SecsItem.L(items);
    }

    /// <summary>Reads the reference points, one item to a point or several.</summary>
    /// <returns>Every point that was sent, or <see langword="null"/> when one of them cannot be read.</returns>
    /// <remarks>
    /// The points are what ties a map to the wafer under it, so the list is whole or it is nothing:
    /// a point that could not be read used to be left out, and a map aligned on two points where
    /// three were sent is aligned wrong and looks right.
    /// </remarks>
    private static List<WaferMapPosition>? ReadReferencePoints(SecsItem item)
    {
        List<WaferMapPosition> points = [];

        if (!item.IsList)
        {
            return TryAddReferencePoints(item, points) ? points : null;
        }

        foreach (var element in item.Items)
        {
            if (element.Count == 0 || !TryAddReferencePoints(element, points))
            {
                return null;
            }
        }

        return points;
    }

    /// <summary>Reads one item of ordinates, X and Y in turn.</summary>
    /// <remarks>
    /// REFP is I4[2] per point, so 2n values are n points - written by more than one host and cheap
    /// to accept. The buffer is an array rather than a stackalloc because its size comes off the
    /// wire, and a sender claiming forty thousand ordinates would otherwise take the stack with it.
    /// </remarks>
    private static bool TryAddReferencePoints(SecsItem item, List<WaferMapPosition> points)
    {
        if (item.IsList || item.Count % 2 != 0)
        {
            return false;
        }

        var values = new int[item.Count];

        if (values.Length > 0 && !TryReadSigned(item, values))
        {
            return false;
        }

        for (var i = 0; i < values.Length; i += 2)
        {
            points.Add(new WaferMapPosition(values[i], values[i + 1]));
        }

        return true;
    }

    /// <summary>Narrows a coordinate to the <c>I2</c> that map data travels as.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value does not fit, which would otherwise wrap a die to the far side of the wafer.</exception>
    private static short Narrow(int value, string name)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, short.MaxValue, name);
        ArgumentOutOfRangeException.ThrowIfLessThan(value, short.MinValue, name);

        return (short)value;
    }

    /// <summary>Copies bins out of a pooled item, accepting either format E5 allows for them.</summary>
    /// <returns><see langword="false"/> when the item is there and is not bins - a wider number, or text.</returns>
    /// <remarks>
    /// The copy is the point. An item belongs to its message and a message is returned to the pool
    /// when the transaction ends, so a map that outlives the handler cannot hold the item's memory.
    /// And bins in a format this end does not read are not a row with no bins, which is what they
    /// used to arrive as: every die of the row gone from a map that was accepted.
    /// </remarks>
    private static bool TryReadBins(SecsItem item, out ReadOnlyMemory<byte> bins)
    {
        bins = ReadOnlyMemory<byte>.Empty;

        if (item.IsList)
        {
            return false;
        }

        if (item.Count == 0)
        {
            return true;
        }

        if (item.Format is not (SecsFormat.Binary or SecsFormat.U1))
        {
            return false;
        }

        bins = item.GetSpan<byte>().ToArray();
        return true;
    }

    /// <summary>Reads a text field: empty when it has nothing in it, and unread when it is not text.</summary>
    private static bool TryReadText(SecsItem item, out string text)
    {
        text = string.Empty;

        if (item.IsList || (item.Count > 0 && !item.Format.IsText()))
        {
            return false;
        }

        if (item.Count > 0)
        {
            text = item.GetString().TrimEnd();
        }

        return true;
    }

    /// <summary>Reads <c>NULBC</c>, which E5 carries as one character and some machines as a number.</summary>
    /// <remarks>
    /// It is compared with bins, and a bin is a byte - so a number no byte holds is no bin's value,
    /// and two characters are not one. Read as the space that means nothing was said, or as the
    /// first of the two, either would have every null die on the map counted as a real one.
    /// </remarks>
    private static bool TryReadCharacter(SecsItem item, out char character)
    {
        character = ' ';

        if (item.Format.IsText())
        {
            if (!TryReadText(item, out var text) || text.Length > 1)
            {
                return false;
            }

            character = text.Length == 0 ? ' ' : text[0];
            return true;
        }

        if (!TryReadByte(item, out var value))
        {
            return false;
        }

        character = value is { } code ? (char)code : ' ';
        return true;
    }

    /// <summary>Reads <c>IDTYP</c>, refusing a code that is not one of E5's three.</summary>
    private static bool TryReadIdType(SecsItem item, out WaferMapIdType idType)
    {
        idType = WaferMapIdType.None;

        if (!TryReadByte(item, out var code) || code > (byte)WaferMapIdType.WaferIdAndOrientation)
        {
            return false;
        }

        idType = (WaferMapIdType)(code ?? 0);
        return true;
    }

    private static bool TryReadByte(SecsItem item, out byte? value)
    {
        var read = TryReadField(item, byte.MaxValue, out var wide);

        value = (byte?)wide;
        return read;
    }

    private static bool TryReadUInt16(SecsItem item, out ushort? value)
    {
        var read = TryReadField(item, ushort.MaxValue, out var wide);

        value = (ushort?)wide;
        return read;
    }

    private static bool TryReadUInt32(SecsItem item, out uint? value)
    {
        var read = TryReadField(item, uint.MaxValue, out var wide);

        value = (uint?)wide;
        return read;
    }

    /// <summary>Reads a numeric field as itself, or not at all.</summary>
    /// <param name="item">The field.</param>
    /// <param name="limit">The largest value the field holds.</param>
    /// <param name="value">The value, or <see langword="null"/> when the field has nothing in it.</param>
    /// <returns><see langword="false"/> when something is there and it is not a number the field holds.</returns>
    /// <remarks>
    /// <para>
    /// <strong>This used to clamp, and the reason given was that a machine sending a row count of
    /// four billion "has a bug a refused map will not help anybody find" - the clamp being visible
    /// in the data.</strong> It is not visible: 65535 rows is a row count, and nothing about it says
    /// that nobody sent it. A refusal is what leaves the sender's number in the trace, and the host
    /// that answers one keeps running - it answers <c>SDACK</c> 1, and there is no exception in the
    /// middle of anything.
    /// </para>
    /// <para>
    /// Nor are these only counts. A rotation, a die size, an origin and a bin code each
    /// <em>names</em> something, and the nearest number the field holds names something else.
    /// </para>
    /// </remarks>
    private static bool TryReadField(SecsItem item, ulong limit, out ulong? value)
    {
        value = null;

        if (!item.IsList && item.Count == 0)
        {
            return true;
        }

        if (!TryReadUnsigned(item, out var wide) || wide > limit)
        {
            return false;
        }

        value = wide;
        return true;
    }

    /// <summary>Reads an unsigned field in whatever numeric format arrived.</summary>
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

    /// <summary>Reads a signed coordinate field, which unlike a count is meaningful below zero.</summary>
    /// <returns><see langword="false"/> when the item does not hold exactly that many numbers an <see cref="int"/> can.</returns>
    /// <remarks>
    /// Every numeric format, because a coordinate is a number whichever one it travels in - and as
    /// itself, because it names a die: one past the end of an <see cref="int"/> used to come back as
    /// 2147483647, and an item with an ordinate too many as though the last had not been sent.
    /// </remarks>
    private static bool TryReadSigned(SecsItem item, Span<int> values)
    {
        if (item.IsList || item.Count != values.Length)
        {
            return false;
        }

        return item.Format switch
        {
            SecsFormat.I1 => TryNarrow(item.GetSpan<sbyte>(), values),
            SecsFormat.I2 => TryNarrow(item.GetSpan<short>(), values),
            SecsFormat.I4 => TryNarrow(item.GetSpan<int>(), values),
            SecsFormat.I8 => TryNarrow(item.GetSpan<long>(), values),
            SecsFormat.Binary or SecsFormat.U1 => TryNarrow(item.GetSpan<byte>(), values),
            SecsFormat.U2 => TryNarrow(item.GetSpan<ushort>(), values),
            SecsFormat.U4 => TryNarrow(item.GetSpan<uint>(), values),
            SecsFormat.U8 => TryNarrow(item.GetSpan<ulong>(), values),
            _ => false,
        };

        static bool TryNarrow<T>(ReadOnlySpan<T> source, Span<int> values)
            where T : INumberBase<T>
        {
            for (var i = 0; i < values.Length; i++)
            {
                // Saturating only as far as a long, which no int is confused with.
                var wide = long.CreateSaturating(source[i]);

                if (wide is < int.MinValue or > int.MaxValue)
                {
                    return false;
                }

                values[i] = (int)wide;
            }

            return true;
        }
    }
}
