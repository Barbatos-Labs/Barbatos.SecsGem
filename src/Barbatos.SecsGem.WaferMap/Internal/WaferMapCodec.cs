// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Numerics;

namespace Barbatos.SecsGem.WaferMap;

/// <summary>Every stream 12 body, written and read in one place.</summary>
/// <remarks>
/// <para>
/// Both ends go through this class, so a change to a body is a change to both or it does not
/// compile. That also means the two agree with each other whatever is written here, so
/// <c>WaferMapAgainstTheCatalogueTests</c> holds each body against its row.
/// </para>
/// <para>
/// <strong>The number format is what is tolerated, never the value.</strong> Writing uses the
/// formats the items list. Reading takes a number in any numeric format, and bins as <c>B</c> beside
/// <c>U1</c> and <c>A</c>. A field that is there and cannot be read as itself refuses the body, and
/// one with nothing in it was not given: nought is a real value in most of these.
/// </para>
/// </remarks>
internal static class WaferMapCodec
{
    // ---------------------------------------------------------------- setup data

    /// <summary>S12F1 - Map Setup Data Send.</summary>
    internal static SecsItem SetupSendBody(WaferMapSetup setup)
        => SecsItem.L(
            SecsItem.A(setup.MaterialId).Named("MID"),
            SecsItem.B((byte)setup.IdType).Named("IDTYP"),
            Angle(setup.FlatNotchLocation, "FNLOC"),
            Angle(setup.FilmFrameRotation, "FFROT"),
            Code((byte?)setup.Origin, "ORLOC"),
            (setup.ReferencePointSelection is { } selection ? SecsItem.U1(selection) : SecsItem.U1()).Named("RPSEL"),
            ReferencePoints(setup.ReferencePoints),
            SecsItem.A(setup.DieUnits).Named("DUTMS"),
            Size(setup.DieSizeX, "XDIES"),
            Size(setup.DieSizeY, "YDIES"),
            Count(setup.RowCount, "ROWCT"),
            Count(setup.ColumnCount, "COLCT"),
            NullBin(setup.NullBinCode, setup.BinFormat),
            Count(setup.ProcessDieCount, "PRDCT"),
            Code((byte?)setup.ProcessAxis, "PRAXI"));

    /// <summary>Reads S12F1.</summary>
    internal static bool TryReadSetupSend(SecsItem? body, out WaferMapSetup? setup)
    {
        setup = null;

        if (body is not { IsList: true, Count: 15 })
        {
            return false;
        }

        var items = body.Items;

        if (!TryReadText(items[0], out var materialId)
            || !TryReadIdType(items[1], out var idType)
            || !TryReadUInt16(items[2], out var flatNotchLocation)
            || !TryReadUInt16(items[3], out var filmFrameRotation)
            || !TryReadCode(items[4], (byte)WaferMapOrigin.LowerRight, out var origin)
            || !TryReadCode(items[5], byte.MaxValue, out var referencePointSelection)
            || ReadReferencePoints(items[6]) is not { } referencePoints
            || !TryReadText(items[7], out var dieUnits)
            || !TryReadSize(items[8], out var dieSizeX)
            || !TryReadSize(items[9], out var dieSizeY)
            || !TryReadUInt32(items[10], out var rowCount)
            || !TryReadUInt32(items[11], out var columnCount)
            || !TryReadNullBin(items[12], out var nullBinCode)
            || !TryReadUInt32(items[13], out var processDieCount)
            || !TryReadCode(items[14], (byte)WaferMapProcessAxis.ColumnsFromRightDecreasing, out var processAxis))
        {
            return false;
        }

        setup = new WaferMapSetup
        {
            MaterialId = materialId,
            IdType = idType,
            FlatNotchLocation = flatNotchLocation,
            FilmFrameRotation = filmFrameRotation,
            Origin = (WaferMapOrigin?)origin,
            ReferencePointSelection = referencePointSelection,
            ReferencePoints = referencePoints,
            DieUnits = dieUnits,
            DieSizeX = dieSizeX,
            DieSizeY = dieSizeY,
            RowCount = rowCount,
            ColumnCount = columnCount,
            NullBinCode = nullBinCode,
            ProcessDieCount = processDieCount,
            ProcessAxis = (WaferMapProcessAxis?)processAxis,
            BinFormat = FormatOf([items[12]]),
        };

        return true;
    }

    /// <summary>S12F3 - Map Setup Data Request.</summary>
    internal static SecsItem SetupRequestBody(WaferMapSetupRequest request)
        => SecsItem.L(
            SecsItem.A(request.MaterialId).Named("MID"),
            SecsItem.B((byte)request.IdType).Named("IDTYP"),
            Code((byte?)request.MapFormat, "MAPFT"),
            Angle(request.FlatNotchLocation, "FNLOC"),
            Angle(request.FilmFrameRotation, "FFROT"),
            Code((byte?)request.Origin, "ORLOC"),
            Code((byte?)request.ProcessAxis, "PRAXI"),
            Bins(request.BinCodeEquivalents, request.BinFormat, "BCEQU"),
            NullBin(request.NullBinCode, request.BinFormat));

    /// <summary>Reads S12F3.</summary>
    internal static bool TryReadSetupRequest(SecsItem? body, out WaferMapSetupRequest? request)
    {
        request = null;

        if (body is not { IsList: true, Count: 9 })
        {
            return false;
        }

        var items = body.Items;

        if (!TryReadText(items[0], out var materialId)
            || !TryReadIdType(items[1], out var idType)
            || !TryReadCode(items[2], (byte)WaferMapFormat.Coordinates, out var mapFormat)
            || !TryReadUInt16(items[3], out var flatNotchLocation)
            || !TryReadUInt16(items[4], out var filmFrameRotation)
            || !TryReadCode(items[5], (byte)WaferMapOrigin.LowerRight, out var origin)
            || !TryReadCode(items[6], (byte)WaferMapProcessAxis.ColumnsFromRightDecreasing, out var processAxis)
            || !TryReadBins(items[7], out var binCodeEquivalents)
            || !TryReadNullBin(items[8], out var nullBinCode))
        {
            return false;
        }

        request = new WaferMapSetupRequest
        {
            MaterialId = materialId,
            IdType = idType,
            MapFormat = (WaferMapFormat?)mapFormat,
            FlatNotchLocation = flatNotchLocation,
            FilmFrameRotation = filmFrameRotation,
            Origin = (WaferMapOrigin?)origin,
            ProcessAxis = (WaferMapProcessAxis?)processAxis,
            BinCodeEquivalents = binCodeEquivalents,
            NullBinCode = nullBinCode,
            BinFormat = FormatOf([items[7], items[8]]),
        };

        return true;
    }

    /// <summary>S12F4 - Map Setup Data. A zero-length list is this library saying there is none.</summary>
    internal static SecsItem SetupBody(WaferMapSetup? setup)
        => setup is null
            ? SecsItem.L()
            : SecsItem.L(
                SecsItem.A(setup.MaterialId).Named("MID"),
                SecsItem.B((byte)setup.IdType).Named("IDTYP"),
                Angle(setup.FlatNotchLocation, "FNLOC"),
                Code((byte?)setup.Origin, "ORLOC"),
                (setup.ReferencePointSelection is { } selection ? SecsItem.U1(selection) : SecsItem.U1()).Named("RPSEL"),
                ReferencePoints(setup.ReferencePoints),
                SecsItem.A(setup.DieUnits).Named("DUTMS"),
                Size(setup.DieSizeX, "XDIES"),
                Size(setup.DieSizeY, "YDIES"),
                Count(setup.RowCount, "ROWCT"),
                Count(setup.ColumnCount, "COLCT"),
                Count(setup.ProcessDieCount, "PRDCT"),
                Bins(setup.BinCodeEquivalents, setup.BinFormat, "BCEQU"),
                NullBin(setup.NullBinCode, setup.BinFormat),
                Count(setup.MessageLength, "MLCL"));

    /// <summary>Reads S12F4. <see langword="true"/> with a <see langword="null"/> setup is "none for that material".</summary>
    internal static bool TryReadSetup(SecsItem? body, out WaferMapSetup? setup)
    {
        setup = null;

        if (body is { IsList: true, Count: 0 })
        {
            return true;
        }

        if (body is not { IsList: true, Count: 15 })
        {
            return false;
        }

        var items = body.Items;

        if (!TryReadText(items[0], out var materialId)
            || !TryReadIdType(items[1], out var idType)
            || !TryReadUInt16(items[2], out var flatNotchLocation)
            || !TryReadCode(items[3], (byte)WaferMapOrigin.LowerRight, out var origin)
            || !TryReadCode(items[4], byte.MaxValue, out var referencePointSelection)
            || ReadReferencePoints(items[5]) is not { } referencePoints
            || !TryReadText(items[6], out var dieUnits)
            || !TryReadSize(items[7], out var dieSizeX)
            || !TryReadSize(items[8], out var dieSizeY)
            || !TryReadUInt32(items[9], out var rowCount)
            || !TryReadUInt32(items[10], out var columnCount)
            || !TryReadUInt32(items[11], out var processDieCount)
            || !TryReadBins(items[12], out var binCodeEquivalents)
            || !TryReadNullBin(items[13], out var nullBinCode)
            || !TryReadUInt32(items[14], out var messageLength))
        {
            return false;
        }

        setup = new WaferMapSetup
        {
            MaterialId = materialId,
            IdType = idType,
            FlatNotchLocation = flatNotchLocation,
            Origin = (WaferMapOrigin?)origin,
            ReferencePointSelection = referencePointSelection,
            ReferencePoints = referencePoints,
            DieUnits = dieUnits,
            DieSizeX = dieSizeX,
            DieSizeY = dieSizeY,
            RowCount = rowCount,
            ColumnCount = columnCount,
            ProcessDieCount = processDieCount,
            BinCodeEquivalents = binCodeEquivalents,
            NullBinCode = nullBinCode,
            MessageLength = messageLength,
            BinFormat = FormatOf([items[12], items[13]]),
        };

        return true;
    }

    // ------------------------------------------------------------ the handshake

    /// <summary>S12F5 - Map Transmit Inquire.</summary>
    internal static SecsItem TransmitInquiryBody(WaferMapTransmitInquiry inquiry)
        => SecsItem.L(
            SecsItem.A(inquiry.MaterialId).Named("MID"),
            SecsItem.B((byte)inquiry.IdType).Named("IDTYP"),
            Code((byte?)inquiry.MapFormat, "MAPFT"),
            Count(inquiry.MessageLength, "MLCL"));

    /// <summary>Reads S12F5.</summary>
    /// <param name="body">The message body.</param>
    /// <param name="inquiry">What is about to be sent.</param>
    /// <param name="refusal">What to answer when it cannot be read: the grant that names the field.</param>
    /// <remarks>
    /// <c>MLCL</c> is the one number of this stream that is clamped, because it is only ever compared
    /// with the room a host has, and any length past a <c>U4</c> is past that room.
    /// </remarks>
    internal static bool TryReadTransmitInquiry(
        SecsItem? body,
        out WaferMapTransmitInquiry? inquiry,
        out WaferMapTransmitGrant refusal)
    {
        inquiry = null;
        refusal = WaferMapTransmitGrant.MaterialNotFound;

        if (body is not { IsList: true, Count: 4 }
            || !TryReadText(body.Items[0], out var materialId)
            || !TryReadIdType(body.Items[1], out var idType))
        {
            return false;
        }

        if (!TryReadCode(body.Items[2], (byte)WaferMapFormat.Coordinates, out var mapFormat))
        {
            refusal = WaferMapTransmitGrant.UnknownFormat;
            return false;
        }

        if (!TryReadField(body.Items[3], ulong.MaxValue, out var length))
        {
            refusal = WaferMapTransmitGrant.NoSpace;
            return false;
        }

        inquiry = new WaferMapTransmitInquiry
        {
            MaterialId = materialId,
            IdType = idType,
            MapFormat = (WaferMapFormat?)mapFormat,
            MessageLength = length is { } given ? (uint)Math.Min(given, uint.MaxValue) : null,
        };

        return true;
    }

    // ----------------------------------------------------------------- map data

    /// <summary>S12F7 and S12F14 - by rows or columns.</summary>
    internal static SecsItem RowDataBody(WaferMapRowData? data)
        => data is null
            ? SecsItem.L()
            : SecsItem.L(
                SecsItem.A(data.MaterialId).Named("MID"),
                SecsItem.B((byte)data.IdType).Named("IDTYP"),
                SecsItem.L([.. data.Rows.Select(row => SecsItem.L(
                    SecsItem.I4(row.Start.X, row.Start.Y, row.IsDecreasing ? -1 : 1).Named("RSINF"),
                    Bins(row.Bins, data.BinFormat, "BINLT")))]));

    /// <summary>Reads S12F7 and S12F14. <see langword="true"/> with <see langword="null"/> is "no map".</summary>
    internal static bool TryReadRowData(SecsItem? body, out WaferMapRowData? data)
    {
        data = null;

        if (body is { IsList: true, Count: 0 })
        {
            return true;
        }

        if (body is not { IsList: true, Count: 3 }
            || !TryReadText(body.Items[0], out var materialId)
            || !TryReadIdType(body.Items[1], out var idType)
            || !body.Items[2].IsList)
        {
            return false;
        }

        List<WaferMapRow> rows = [];
        List<SecsItem> bins = [];
        Span<int> start = stackalloc int[3];

        foreach (var entry in body.Items[2].Items)
        {
            // Nought is no direction, and a row that runs nowhere is every bin on one die.
            if (entry is not { IsList: true, Count: 2 }
                || !TryReadSigned(entry.Items[0], start)
                || start[2] == 0
                || !TryReadBins(entry.Items[1], out var read))
            {
                return false;
            }

            bins.Add(entry.Items[1]);
            rows.Add(new WaferMapRow
            {
                Start = new WaferMapPosition(start[0], start[1]),
                IsDecreasing = start[2] < 0,
                Bins = read,
            });
        }

        data = new WaferMapRowData { MaterialId = materialId, IdType = idType, Rows = rows, BinFormat = FormatOf(bins) };
        return true;
    }

    /// <summary>S12F9 and S12F16 - one run of bins.</summary>
    internal static SecsItem ArrayDataBody(WaferMapArrayData? data)
        => data is null
            ? SecsItem.L()
            : SecsItem.L(
                SecsItem.A(data.MaterialId).Named("MID"),
                SecsItem.B((byte)data.IdType).Named("IDTYP"),
                SecsItem.I4(data.Start.X, data.Start.Y).Named("STRP"),
                Bins(data.Bins, data.BinFormat, "BINLT"));

    /// <summary>Reads S12F9 and S12F16. <see langword="true"/> with <see langword="null"/> is "no map".</summary>
    internal static bool TryReadArrayData(SecsItem? body, out WaferMapArrayData? data)
    {
        data = null;

        if (body is { IsList: true, Count: 0 })
        {
            return true;
        }

        if (body is not { IsList: true, Count: 4 }
            || !TryReadText(body.Items[0], out var materialId)
            || !TryReadIdType(body.Items[1], out var idType)
            || !TryReadPosition(body.Items[2], out var start)
            || !TryReadBins(body.Items[3], out var bins))
        {
            return false;
        }

        data = new WaferMapArrayData
        {
            MaterialId = materialId,
            IdType = idType,
            Start = start,
            Bins = bins,
            BinFormat = FormatOf([body.Items[3]]),
        };

        return true;
    }

    /// <summary>S12F11 and S12F18 - positions.</summary>
    internal static SecsItem PointDataBody(WaferMapPointData? data)
        => data is null
            ? SecsItem.L()
            : SecsItem.L(
                SecsItem.A(data.MaterialId).Named("MID"),
                SecsItem.B((byte)data.IdType).Named("IDTYP"),
                SecsItem.L([.. data.Points.Select(point => SecsItem.L(
                    SecsItem.I4(point.Position.X, point.Position.Y).Named("XYPOS"),
                    Bins(point.Bins, data.BinFormat, "BINLT")))]));

    /// <summary>Reads S12F11 and S12F18. <see langword="true"/> with <see langword="null"/> is "no map".</summary>
    internal static bool TryReadPointData(SecsItem? body, out WaferMapPointData? data)
    {
        data = null;

        if (body is { IsList: true, Count: 0 })
        {
            return true;
        }

        if (body is not { IsList: true, Count: 3 }
            || !TryReadText(body.Items[0], out var materialId)
            || !TryReadIdType(body.Items[1], out var idType)
            || !body.Items[2].IsList)
        {
            return false;
        }

        List<WaferMapPoint> points = [];
        List<SecsItem> bins = [];

        foreach (var entry in body.Items[2].Items)
        {
            if (entry is not { IsList: true, Count: 2 }
                || !TryReadPosition(entry.Items[0], out var position)
                || !TryReadBins(entry.Items[1], out var read))
            {
                return false;
            }

            bins.Add(entry.Items[1]);
            points.Add(new WaferMapPoint { Position = position, Bins = read });
        }

        data = new WaferMapPointData { MaterialId = materialId, IdType = idType, Points = points, BinFormat = FormatOf(bins) };
        return true;
    }

    /// <summary>S12F13, S12F15 and S12F17 - a request for map data.</summary>
    /// <param name="request">What is wanted.</param>
    /// <param name="withBinSelection">S12F17 carries <c>SDBIN</c>; the other two do not.</param>
    internal static SecsItem DataRequestBody(WaferMapDataRequest request, bool withBinSelection)
    {
        var material = SecsItem.A(request.MaterialId).Named("MID");
        var idType = SecsItem.B((byte)request.IdType).Named("IDTYP");

        return withBinSelection
            ? SecsItem.L(material, idType, SecsItem.B((byte)request.BinSelection).Named("SDBIN"))
            : SecsItem.L(material, idType);
    }

    /// <summary>Reads S12F13, S12F15 and S12F17.</summary>
    /// <param name="body">The message body.</param>
    /// <param name="withBinSelection">S12F17 carries <c>SDBIN</c>; the other two do not.</param>
    /// <param name="request">What is wanted.</param>
    internal static bool TryReadDataRequest(SecsItem? body, bool withBinSelection, out WaferMapDataRequest? request)
    {
        request = null;
        byte? selection = null;

        if (body is not { IsList: true }
            || body.Count != (withBinSelection ? 3 : 2)
            || !TryReadText(body.Items[0], out var materialId)
            || !TryReadIdType(body.Items[1], out var idType)
            || (withBinSelection && !TryReadCode(body.Items[2], (byte)WaferMapBinSelection.WithoutBins, out selection)))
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
    internal static SecsItem ErrorReportBody(WaferMapError error, byte? location)
        => SecsItem.L(
            SecsItem.B((byte)error).Named("MAPER"),
            (location is { } place ? SecsItem.U1(place) : SecsItem.U1()).Named("DATLC"));

    /// <summary>Reads S12F19.</summary>
    /// <param name="body">The message body.</param>
    /// <param name="code"><c>MAPER</c> as it arrived. It has to be there: nought is "not found" and not "nothing said".</param>
    /// <param name="location"><c>DATLC</c>, or <see langword="null"/> when there is nothing in it.</param>
    internal static bool TryReadErrorReport(SecsItem? body, out byte code, out byte? location)
    {
        code = 0;
        location = null;

        if (body is not { IsList: true, Count: 2 }
            || !TryReadCode(body.Items[0], byte.MaxValue, out var read)
            || read is not { } error
            || !TryReadCode(body.Items[1], byte.MaxValue, out location))
        {
            return false;
        }

        code = error;
        return true;
    }

    // ---------------------------------------------------- acknowledgement codes

    /// <summary>Writes a one-item acknowledgement body - <c>SDACK</c>, <c>GRNT1</c> or <c>MDACK</c>.</summary>
    internal static SecsItem CodeBody(byte code, string name) => SecsItem.B(code).Named(name);

    /// <summary>Reads an acknowledgement code, descending into a list of one if that is what arrived.</summary>
    /// <returns>The code, or <see langword="null"/> when there is none to read.</returns>
    /// <remarks>
    /// These replies are a single item. An <c>L,1</c> round it is common enough in the field that
    /// refusing it would report a perfectly good acknowledgement as a protocol failure.
    /// </remarks>
    internal static byte? ReadCode(SecsItem? item)
    {
        if (item is { IsList: true })
        {
            return item.Count == 1 ? ReadCode(item.Items[0]) : null;
        }

        return item is not null && TryReadCode(item, byte.MaxValue, out var code) ? code : null;
    }

    // -------------------------------------------------------- writing one field

    private static SecsItem Angle(ushort? degrees, string name)
        => (degrees is { } given ? SecsItem.U2(given) : SecsItem.U2()).Named(name);

    private static SecsItem Code(byte? code, string name)
        => (code is { } given ? SecsItem.B(given) : SecsItem.B()).Named(name);

    private static SecsItem Count(uint? count, string name)
        => (count is { } given ? SecsItem.U4(given) : SecsItem.U4()).Named(name);

    /// <exception cref="ArgumentOutOfRangeException">The size is below nought, or is not a number at all.</exception>
    private static SecsItem Size(double? size, string name)
    {
        if (size is not { } given)
        {
            return SecsItem.U4().Named(name);
        }

        if (!double.IsFinite(given) || given < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(size), given, $"{name} is the size of a die.");
        }

        return (given <= uint.MaxValue && double.IsInteger(given) ? SecsItem.U4((uint)given) : SecsItem.F8(given)).Named(name);
    }

    private static SecsItem NullBin(byte? bin, WaferMapBinFormat format)
        => Bins(bin is { } given ? new[] { given } : ReadOnlyMemory<byte>.Empty, format, "NULBC");

    /// <exception cref="ArgumentOutOfRangeException">A bin has no character to travel as.</exception>
    private static SecsItem Bins(ReadOnlyMemory<byte> bins, WaferMapBinFormat format, string name)
    {
        if (format != WaferMapBinFormat.Text)
        {
            return SecsItem.U1(bins.ToArray()).Named(name);
        }

        foreach (var bin in bins.Span)
        {
            // The codec would write it as a question mark, which is a bin of its own.
            ArgumentOutOfRangeException.ThrowIfGreaterThan(bin, (byte)127, name);
        }

        return SecsItem.A(string.Create(bins.Length, bins, static (text, source) =>
        {
            for (var i = 0; i < text.Length; i++)
            {
                text[i] = (char)source.Span[i];
            }
        })).Named(name);
    }

    private static SecsItem ReferencePoints(IReadOnlyList<WaferMapPosition> points)
        => SecsItem.L([.. points.Select(static point => SecsItem.I4(point.X, point.Y).Named("REFP"))]);

    // -------------------------------------------------------- reading one field

    /// <summary>Reads the reference points, all of them or none.</summary>
    /// <remarks>A map aligned on two points where three were sent is aligned wrong and looks right.</remarks>
    private static List<WaferMapPosition>? ReadReferencePoints(SecsItem item)
    {
        if (!item.IsList)
        {
            return null;
        }

        List<WaferMapPosition> points = [];

        foreach (var element in item.Items)
        {
            if (!TryReadPosition(element, out var point))
            {
                return null;
            }

            points.Add(point);
        }

        return points;
    }

    private static bool TryReadPosition(SecsItem item, out WaferMapPosition position)
    {
        Span<int> values = stackalloc int[2];
        var read = TryReadSigned(item, values);

        position = read ? new WaferMapPosition(values[0], values[1]) : default;
        return read;
    }

    /// <summary>Copies bins out of an item, numbers or characters.</summary>
    /// <returns><see langword="false"/> when the item is there and is not bins.</returns>
    /// <remarks>
    /// The copy is the point: an item goes back to the pool with its message, and a map outlives the
    /// handler. Nothing is trimmed, because a space is a bin and is often the one that means no die.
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

        if (item.Format is SecsFormat.Binary or SecsFormat.U1)
        {
            bins = item.GetSpan<byte>().ToArray();
            return true;
        }

        if (item.Format != SecsFormat.ASCII)
        {
            return false;
        }

        var text = item.GetString();
        var read = new byte[text.Length];

        for (var i = 0; i < read.Length; i++)
        {
            if (text[i] > byte.MaxValue)
            {
                return false;
            }

            read[i] = (byte)text[i];
        }

        bins = read;
        return true;
    }

    /// <summary>Reads <c>NULBC</c>: one bin, or none.</summary>
    private static bool TryReadNullBin(SecsItem item, out byte? bin)
    {
        bin = null;

        if (!TryReadBins(item, out var bins) || bins.Length > 1)
        {
            return false;
        }

        bin = bins.IsEmpty ? null : bins.Span[0];
        return true;
    }

    /// <summary>Whether the bins came as characters. A map with some of each goes back as numbers, which hold both.</summary>
    private static WaferMapBinFormat FormatOf(IReadOnlyList<SecsItem> bins)
    {
        var format = WaferMapBinFormat.Number;

        foreach (var item in bins)
        {
            if (item.Count == 0)
            {
                continue;
            }

            if (item.Format != SecsFormat.ASCII)
            {
                return WaferMapBinFormat.Number;
            }

            format = WaferMapBinFormat.Text;
        }

        return format;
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

    /// <summary>Reads <c>IDTYP</c>. One with nothing in it is a wafer identifier, which is what 0 means.</summary>
    private static bool TryReadIdType(SecsItem item, out WaferMapIdType idType)
    {
        var read = TryReadCode(item, (byte)WaferMapIdType.FilmFrameId, out var code);

        idType = (WaferMapIdType)(code ?? 0);
        return read;
    }

    /// <summary>Reads a one-byte code, refusing one past the last that has a name.</summary>
    /// <remarks>
    /// Two codes are not one, so the item has to hold exactly one or nothing. And a reserved code in
    /// a setup has no nearest neighbour: a map read from the wrong corner is another map.
    /// </remarks>
    private static bool TryReadCode(SecsItem item, byte last, out byte? code)
    {
        code = null;

        if (item.Count > 1 && !item.Format.IsText())
        {
            return false;
        }

        var read = TryReadField(item, last, out var wide);

        code = (byte?)wide;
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

    /// <summary>Reads the size of a die, which unlike the counts may be a fraction.</summary>
    private static bool TryReadSize(SecsItem item, out double? size)
    {
        if (item.Count > 0 && item.Format is SecsFormat.F4 or SecsFormat.F8)
        {
            var value = item.Format == SecsFormat.F4 ? item.FirstValueOrDefault<float>() : item.FirstValueOrDefault<double>();

            size = value;
            return double.IsFinite(value) && value >= 0;
        }

        var read = TryReadField(item, ulong.MaxValue, out var whole);

        size = whole;
        return read;
    }

    /// <summary>Reads a numeric field as itself, or not at all.</summary>
    /// <param name="item">The field.</param>
    /// <param name="limit">The largest value the field holds.</param>
    /// <param name="value">The value, or <see langword="null"/> when the field has nothing in it.</param>
    /// <returns><see langword="false"/> when something is there and it is not a number the field holds.</returns>
    /// <remarks>
    /// Never clamped. 65535 rows is a row count, and nothing about it would say that nobody sent it.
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
