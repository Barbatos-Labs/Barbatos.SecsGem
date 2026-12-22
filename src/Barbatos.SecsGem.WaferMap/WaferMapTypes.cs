// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.WaferMap;

/// <summary>What the material identifier of a map names - <c>IDTYP</c>.</summary>
/// <remarks>
/// 3 to 63 are reserved. A message with one of them is refused: a map kept under a kind of
/// identifier this end does not know is a map nobody will find.
/// </remarks>
public enum WaferMapIdType : byte
{
    /// <summary>A wafer.</summary>
    WaferId = 0,

    /// <summary>The cassette the wafer is in.</summary>
    WaferCassetteId = 1,

    /// <summary>A film frame.</summary>
    FilmFrameId = 2,
}

/// <summary>How a map is laid out - <c>MAPFT</c>.</summary>
public enum WaferMapFormat : byte
{
    /// <summary>Row by row, or column by column - S12F7 and S12F14.</summary>
    Rows = 0,

    /// <summary>One run of bins from a starting position - S12F9 and S12F16.</summary>
    Array = 1,

    /// <summary>A position and its bins, repeated - S12F11 and S12F18.</summary>
    Coordinates = 2,
}

/// <summary>Where position (0, 0) is on the wafer - <c>ORLOC</c>.</summary>
public enum WaferMapOrigin : byte
{
    /// <summary>The die in the centre of the wafer.</summary>
    CenterDie = 0,

    /// <summary>The upper right corner.</summary>
    UpperRight = 1,

    /// <summary>The upper left corner.</summary>
    UpperLeft = 2,

    /// <summary>The lower left corner.</summary>
    LowerLeft = 3,

    /// <summary>The lower right corner.</summary>
    LowerRight = 4,
}

/// <summary>Which way the die are worked through - <c>PRAXI</c>.</summary>
/// <remarks>
/// It says whether an entry of a map in <see cref="WaferMapFormat.Rows"/> is a row or a column, and
/// where the first one is.
/// </remarks>
public enum WaferMapProcessAxis : byte
{
    /// <summary>By rows from the top, X increasing.</summary>
    RowsFromTopIncreasing = 0,

    /// <summary>By rows from the top, X decreasing.</summary>
    RowsFromTopDecreasing = 1,

    /// <summary>By rows from the bottom, X increasing.</summary>
    RowsFromBottomIncreasing = 2,

    /// <summary>By rows from the bottom, X decreasing.</summary>
    RowsFromBottomDecreasing = 3,

    /// <summary>By columns from the left, Y increasing.</summary>
    ColumnsFromLeftIncreasing = 4,

    /// <summary>By columns from the left, Y decreasing.</summary>
    ColumnsFromLeftDecreasing = 5,

    /// <summary>By columns from the right, Y increasing.</summary>
    ColumnsFromRightIncreasing = 6,

    /// <summary>By columns from the right, Y decreasing.</summary>
    ColumnsFromRightDecreasing = 7,
}

/// <summary>How bin codes travel - as numbers, or as characters.</summary>
/// <remarks>
/// <para>
/// Not an item of its own: <c>BINLT</c>, <c>BCEQU</c> and <c>NULBC</c> may each be <c>U1</c> or
/// <c>A</c>, and which one a machine takes is in its manual. The bins are bytes here either way, so
/// the character <c>'1'</c> is the bin 49 and not the bin 1.
/// </para>
/// <para>
/// A map that arrives remembers which it was, so one kept and handed back goes out as it came.
/// </para>
/// </remarks>
public enum WaferMapBinFormat
{
    /// <summary>Numbers, <c>U1</c>.</summary>
    Number,

    /// <summary>Characters, <c>A</c>. A bin over 127 has none and cannot be sent this way.</summary>
    Text,
}

/// <summary>The answer to map setup data - <c>SDACK</c>.</summary>
/// <remarks>
/// Every code from 1 to 63 is an error and none has a name, so there are two members here rather
/// than sixty-four. The code that arrived is logged when it is neither 0 nor 1.
/// </remarks>
public enum WaferMapSetupAcknowledgement : byte
{
    /// <summary>Received.</summary>
    Accepted = 0,

    /// <summary>An error, and the setup was not taken.</summary>
    Rejected = 1,
}

/// <summary>The answer to map data - <c>MDACK</c>.</summary>
public enum WaferMapDataAcknowledgement : byte
{
    /// <summary>The map was received.</summary>
    Accepted = 0,

    /// <summary>The map could not be read.</summary>
    FormatError = 1,

    /// <summary>The host knows no material by that identifier.</summary>
    NoIdMatch = 2,

    /// <summary>The map was discarded.</summary>
    Discarded = 3,

    /// <summary>Some other refusal: 4 to 63 are reserved. The code that arrived is logged.</summary>
    Other = 4,
}

/// <summary>The answer to a map transmit inquire - <c>GRNT1</c>.</summary>
public enum WaferMapTransmitGrant : byte
{
    /// <summary>Send it.</summary>
    Granted = 0,

    /// <summary>Busy; ask again later.</summary>
    Busy = 1,

    /// <summary>There is no space for it.</summary>
    NoSpace = 2,

    /// <summary>The map is too large.</summary>
    MapTooLarge = 3,

    /// <summary>There is already a map under that identifier.</summary>
    DuplicateId = 4,

    /// <summary>The host knows no material by that identifier.</summary>
    MaterialNotFound = 5,

    /// <summary>The host does not take that map format.</summary>
    UnknownFormat = 6,

    /// <summary>Some other refusal: 7 to 63 are reserved. The code that arrived is logged.</summary>
    Other = 7,
}

/// <summary>Whether coordinate data is wanted with its bins - <c>SDBIN</c>.</summary>
public enum WaferMapBinSelection : byte
{
    /// <summary>With the bins.</summary>
    WithBins = 0,

    /// <summary>The positions alone.</summary>
    WithoutBins = 1,
}

/// <summary>What is wrong with a map - <c>MAPER</c>.</summary>
/// <remarks>Every code is an error. There is none for a map that arrived correctly.</remarks>
public enum WaferMapError : byte
{
    /// <summary>The identifier was not found.</summary>
    IdNotFound = 0,

    /// <summary>The data is not valid.</summary>
    InvalidData = 1,

    /// <summary>The format is wrong.</summary>
    FormatError = 2,

    /// <summary>Some other error: 3 to 63 are reserved. The code that arrived is logged.</summary>
    Other = 3,
}

/// <summary>A position on a wafer, in the map's own coordinates.</summary>
/// <param name="X">The column.</param>
/// <param name="Y">The row.</param>
/// <remarks>
/// A value type, because two positions naming the same die are the same position and a map may hold
/// seventy thousand of them. Every position is written as <c>I4</c>.
/// </remarks>
public readonly record struct WaferMapPosition(int X, int Y);

/// <summary>A wafer map's setup: how to read the map that goes with it.</summary>
/// <remarks>
/// <para>
/// One type for S12F1 and S12F4, which carry nearly the same thing in opposite directions:
/// </para>
/// <code>
/// S12F1  equipment to host   MID IDTYP FNLOC FFROT ORLOC RPSEL REFP DUTMS XDIES YDIES ROWCT COLCT NULBC PRDCT PRAXI
/// S12F4  host to equipment   MID IDTYP FNLOC       ORLOC RPSEL REFP DUTMS XDIES YDIES ROWCT COLCT PRDCT BCEQU NULBC MLCL
/// </code>
/// <para>
/// So <see cref="FilmFrameRotation"/> and <see cref="ProcessAxis"/> travel only on S12F1, and
/// <see cref="BinCodeEquivalents"/> and <see cref="MessageLength"/> only on S12F4.
/// </para>
/// <para>
/// <strong><see langword="null"/> is "not given".</strong> It is sent as an item with nothing in it,
/// and a field that arrives that way, or that the message has no place for, is
/// <see langword="null"/> here. Nought is a real value in most of these.
/// </para>
/// </remarks>
public sealed class WaferMapSetup
{
    /// <summary>The material this map belongs to - <c>MID</c>.</summary>
    public required string MaterialId { get; init; }

    /// <summary>What <see cref="MaterialId"/> names - <c>IDTYP</c>.</summary>
    public WaferMapIdType IdType { get; init; }

    /// <summary>Where the flat or notch is, in degrees clockwise from the bottom - <c>FNLOC</c>.</summary>
    public ushort? FlatNotchLocation { get; init; }

    /// <summary>How far the film frame is turned, in degrees clockwise from the bottom - <c>FFROT</c>. S12F1 only.</summary>
    public ushort? FilmFrameRotation { get; init; }

    /// <summary>Where position (0, 0) is - <c>ORLOC</c>.</summary>
    public WaferMapOrigin? Origin { get; init; }

    /// <summary>Which reference point is selected - <c>RPSEL</c>.</summary>
    /// <remarks>The sources have no table for it, so it stays a number.</remarks>
    public byte? ReferencePointSelection { get; init; }

    /// <summary>The reference points that tie the map to the wafer - <c>REFP</c>.</summary>
    public IReadOnlyList<WaferMapPosition> ReferencePoints { get; init; } = [];

    /// <summary>The unit <see cref="DieSizeX"/> and <see cref="DieSizeY"/> are in - <c>DUTMS</c>.</summary>
    public string DieUnits { get; init; } = string.Empty;

    /// <summary>The die's size along X, in <see cref="DieUnits"/> - <c>XDIES</c>.</summary>
    /// <remarks>A whole number up to 4294967295 is written as <c>U4</c> and anything else as <c>F8</c>, both of which the item allows.</remarks>
    public double? DieSizeX { get; init; }

    /// <summary>The die's size along Y, in <see cref="DieUnits"/> - <c>YDIES</c>.</summary>
    /// <remarks>Written as <see cref="DieSizeX"/> is.</remarks>
    public double? DieSizeY { get; init; }

    /// <summary>How many rows the map has - <c>ROWCT</c>.</summary>
    public uint? RowCount { get; init; }

    /// <summary>How many columns the map has - <c>COLCT</c>.</summary>
    public uint? ColumnCount { get; init; }

    /// <summary>The bin that means "no die here" - <c>NULBC</c>.</summary>
    public byte? NullBinCode { get; init; }

    /// <summary>How many die there are to process - <c>PRDCT</c>.</summary>
    public uint? ProcessDieCount { get; init; }

    /// <summary>Which way the die are worked through - <c>PRAXI</c>. S12F1 only.</summary>
    public WaferMapProcessAxis? ProcessAxis { get; init; }

    /// <summary>The bin codes that count as equivalent - <c>BCEQU</c>. S12F4 only.</summary>
    public ReadOnlyMemory<byte> BinCodeEquivalents { get; init; }

    /// <summary>How long the message with the map will be - <c>MLCL</c>. S12F4 only.</summary>
    public uint? MessageLength { get; init; }

    /// <summary>How <see cref="NullBinCode"/> and <see cref="BinCodeEquivalents"/> travel.</summary>
    public WaferMapBinFormat BinFormat { get; init; }
}

/// <summary>What the equipment asks for when it wants a map's setup - S12F3.</summary>
/// <remarks>
/// The equipment says how it will read the map, so the host can answer with one laid out that way.
/// <see langword="null"/> is "not given", as in <see cref="WaferMapSetup"/>.
/// </remarks>
public sealed class WaferMapSetupRequest
{
    /// <summary>The material whose map is wanted - <c>MID</c>.</summary>
    public required string MaterialId { get; init; }

    /// <summary>What <see cref="MaterialId"/> names - <c>IDTYP</c>.</summary>
    public WaferMapIdType IdType { get; init; }

    /// <summary>The map format wanted - <c>MAPFT</c>.</summary>
    public WaferMapFormat? MapFormat { get; init; }

    /// <summary>Where the flat or notch is, in degrees clockwise from the bottom - <c>FNLOC</c>.</summary>
    public ushort? FlatNotchLocation { get; init; }

    /// <summary>How far the film frame is turned, in degrees clockwise from the bottom - <c>FFROT</c>.</summary>
    public ushort? FilmFrameRotation { get; init; }

    /// <summary>Where position (0, 0) is - <c>ORLOC</c>.</summary>
    public WaferMapOrigin? Origin { get; init; }

    /// <summary>Which way the die are worked through - <c>PRAXI</c>.</summary>
    public WaferMapProcessAxis? ProcessAxis { get; init; }

    /// <summary>The bin codes that count as equivalent - <c>BCEQU</c>.</summary>
    public ReadOnlyMemory<byte> BinCodeEquivalents { get; init; }

    /// <summary>The bin that means "no die here" - <c>NULBC</c>.</summary>
    public byte? NullBinCode { get; init; }

    /// <summary>How <see cref="NullBinCode"/> and <see cref="BinCodeEquivalents"/> travel.</summary>
    public WaferMapBinFormat BinFormat { get; init; }
}

/// <summary>What the equipment asks before it sends a map - S12F5.</summary>
/// <remarks>
/// The size is in the inquire on purpose: the map of a quarter of a million die is a large message,
/// and this is the host's chance to say no before it arrives.
/// </remarks>
public sealed class WaferMapTransmitInquiry
{
    /// <summary>The material whose map is about to be sent - <c>MID</c>.</summary>
    public required string MaterialId { get; init; }

    /// <summary>What <see cref="MaterialId"/> names - <c>IDTYP</c>.</summary>
    public WaferMapIdType IdType { get; init; }

    /// <summary>The map format - <c>MAPFT</c>.</summary>
    public WaferMapFormat? MapFormat { get; init; }

    /// <summary>How long the message with the map will be - <c>MLCL</c>.</summary>
    /// <remarks>Of the message and not a count of die. The sources give no unit; S7F1's length is in bytes.</remarks>
    public uint? MessageLength { get; init; }
}

/// <summary>What the equipment asks for when it wants map data - S12F13, S12F15 and S12F17.</summary>
public sealed class WaferMapDataRequest
{
    /// <summary>The material whose map is wanted - <c>MID</c>.</summary>
    public required string MaterialId { get; init; }

    /// <summary>What <see cref="MaterialId"/> names - <c>IDTYP</c>.</summary>
    public WaferMapIdType IdType { get; init; }

    /// <summary>Whether the bins are wanted - <c>SDBIN</c>. S12F17 only.</summary>
    public WaferMapBinSelection BinSelection { get; init; }
}

/// <summary>One row or column of a map - <c>RSINF</c> and its bins.</summary>
/// <remarks>
/// Which of the two it is, the message does not say: <see cref="WaferMapSetup.ProcessAxis"/> does.
/// </remarks>
public sealed class WaferMapRow
{
    /// <summary>Where the first bin sits.</summary>
    public required WaferMapPosition Start { get; init; }

    /// <summary>Whether the bins run towards smaller coordinates.</summary>
    /// <remarks>
    /// The third number of <c>RSINF</c>: negative is decreasing, positive is increasing and nought is
    /// not allowed. Only the sign means anything, so 1 and -1 are what this writes and any other
    /// number is read by its sign.
    /// </remarks>
    public bool IsDecreasing { get; init; }

    /// <summary>The bins, from <see cref="Start"/> on - <c>BINLT</c>.</summary>
    public ReadOnlyMemory<byte> Bins { get; init; }
}

/// <summary>A map row by row, or column by column - S12F7 and S12F14.</summary>
public sealed class WaferMapRowData
{
    /// <summary>The material this map belongs to - <c>MID</c>.</summary>
    public required string MaterialId { get; init; }

    /// <summary>What <see cref="MaterialId"/> names - <c>IDTYP</c>.</summary>
    public WaferMapIdType IdType { get; init; }

    /// <summary>The rows, in the order they were sent.</summary>
    public IReadOnlyList<WaferMapRow> Rows { get; init; } = [];

    /// <summary>How the bins travel.</summary>
    public WaferMapBinFormat BinFormat { get; init; }
}

/// <summary>A map as one run of bins - S12F9 and S12F16.</summary>
/// <remarks>
/// The smallest of the three and the least forgiving: there is one starting position and then every
/// bin in order, so both ends have to know the row and column counts and the process axis already.
/// </remarks>
public sealed class WaferMapArrayData
{
    /// <summary>The material this map belongs to - <c>MID</c>.</summary>
    public required string MaterialId { get; init; }

    /// <summary>What <see cref="MaterialId"/> names - <c>IDTYP</c>.</summary>
    public WaferMapIdType IdType { get; init; }

    /// <summary>Where the first bin sits - <c>STRP</c>.</summary>
    public WaferMapPosition Start { get; init; }

    /// <summary>Every bin, in order from <see cref="Start"/> - <c>BINLT</c>.</summary>
    public ReadOnlyMemory<byte> Bins { get; init; }

    /// <summary>How the bins travel.</summary>
    public WaferMapBinFormat BinFormat { get; init; }
}

/// <summary>A position and its bins - <c>XYPOS</c> and <c>BINLT</c>.</summary>
public sealed class WaferMapPoint
{
    /// <summary>Where the first bin sits - <c>XYPOS</c>.</summary>
    public required WaferMapPosition Position { get; init; }

    /// <summary>The bins from <see cref="Position"/> on - <c>BINLT</c>.</summary>
    /// <remarks>
    /// Usually one. Empty in the answer to a request for <see cref="WaferMapBinSelection.WithoutBins"/>.
    /// The sources print a list of bins here and do not say which way a longer one runs.
    /// </remarks>
    public ReadOnlyMemory<byte> Bins { get; init; }
}

/// <summary>A map as positions - S12F11 and S12F18.</summary>
/// <remarks>The only format that can leave a die out, so a map of forty good die is forty entries.</remarks>
public sealed class WaferMapPointData
{
    /// <summary>The material this map belongs to - <c>MID</c>.</summary>
    public required string MaterialId { get; init; }

    /// <summary>What <see cref="MaterialId"/> names - <c>IDTYP</c>.</summary>
    public WaferMapIdType IdType { get; init; }

    /// <summary>The positions and their bins, in the order they were sent.</summary>
    public IReadOnlyList<WaferMapPoint> Points { get; init; } = [];

    /// <summary>How the bins travel.</summary>
    public WaferMapBinFormat BinFormat { get; init; }
}

/// <summary>A map error report that arrived - S12F19.</summary>
public sealed class WaferMapErrorEventArgs : EventArgs
{
    /// <summary>What is wrong - <c>MAPER</c>.</summary>
    public required WaferMapError Error { get; init; }

    /// <summary>Where in the data the trouble is - <c>DATLC</c>, or <see langword="null"/> when the sender gave no place.</summary>
    public required byte? Location { get; init; }
}
