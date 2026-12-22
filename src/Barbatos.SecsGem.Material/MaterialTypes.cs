// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Material;

/// <summary>What material is counted in - <c>MF</c>.</summary>
/// <remarks>
/// <c>MF</c> may also be text, for units this table does not have. That is the <c>Units</c> beside every
/// property of this type.
/// </remarks>
public enum MaterialFormat : byte
{
    /// <summary>Wafers.</summary>
    Wafers = 1,

    /// <summary>Cassettes.</summary>
    Cassettes = 2,

    /// <summary>Die, or chips.</summary>
    Die = 3,

    /// <summary>Boats.</summary>
    Boats = 4,

    /// <summary>Ingots.</summary>
    Ingots = 5,

    /// <summary>Leadframes.</summary>
    Leadframes = 6,

    /// <summary>Lots.</summary>
    Lots = 7,

    /// <summary>Magazines.</summary>
    Magazines = 8,

    /// <summary>Packages.</summary>
    Packages = 9,

    /// <summary>Plates.</summary>
    Plates = 10,

    /// <summary>Tubes.</summary>
    Tubes = 11,

    /// <summary>Waterframes.</summary>
    Waterframes = 12,

    /// <summary>Carriers.</summary>
    Carriers = 13,

    /// <summary>Substrates.</summary>
    Substrates = 14,

    /// <summary>Any code from 15 up. Those to 63 are reserved.</summary>
    /// <remarks>Read, and not one to send.</remarks>
    Other = 15,
}

/// <summary>The answer to what a machine says of its material - <c>ACKC3</c>.</summary>
public enum MaterialAcknowledgement : byte
{
    /// <summary>Accepted.</summary>
    Accepted = 0,

    /// <summary>Not accepted. Every code from 1 up says so, and none says why.</summary>
    Denied = 1,
}

/// <summary>The answer to a multi-block inquiry - <c>GRANT</c>.</summary>
public enum MaterialGrant : byte
{
    /// <summary>Send it.</summary>
    Granted = 0,

    /// <summary>Busy: try again.</summary>
    Busy = 1,

    /// <summary>There is no space for it.</summary>
    NoSpace = 2,

    /// <summary>That <c>DATAID</c> is already in use.</summary>
    DuplicateDataId = 3,

    /// <summary>A code from 4 up, which is reserved and says nothing this library can read.</summary>
    Other = 4,
}

/// <summary>What a host answers when a machine asks what the material at a port is called - <c>MIDRA</c>.</summary>
public enum MaterialIdRequestAcknowledgement : byte
{
    /// <summary>The name is in the answer. An empty one says that there is none.</summary>
    Accepted = 0,

    /// <summary>The host will not say.</summary>
    Rejected = 1,

    /// <summary>Not yet: the name will come by itself, in S3F13.</summary>
    WillBeSent = 2,

    /// <summary>A code from 3 up, which is reserved.</summary>
    Other = 3,
}

/// <summary>What a machine answers when a host names the material at a port - <c>MIDAC</c>.</summary>
public enum MaterialIdAcknowledgement : byte
{
    /// <summary>Taken.</summary>
    Accepted = 0,

    /// <summary>There is no such port.</summary>
    InvalidPort = 1,

    /// <summary>There is nothing at that port.</summary>
    MaterialNotPresent = 2,

    /// <summary>A code from 3 up, which no table has.</summary>
    /// <remarks>Read, and not one to send.</remarks>
    Other = 3,
}

/// <summary>What a machine holds - S3F2.</summary>
public sealed class MaterialStatus
{
    /// <summary>Gets what the quantities count, or <see langword="null"/> when <see cref="Units"/> says it or nothing does.</summary>
    public MaterialFormat? Format { get; init; }

    /// <summary>Gets what the quantities count, in words, for units <see cref="MaterialFormat"/> does not have.</summary>
    public string Units { get; init; } = string.Empty;

    /// <summary>Gets what is held, place by place. Empty for a machine that holds nothing.</summary>
    public IReadOnlyList<MaterialAtLocation> Material { get; init; } = [];
}

/// <summary>What is at one place - <c>LOC</c>, <c>QUA</c> and <c>MID</c>.</summary>
public sealed class MaterialAtLocation
{
    /// <summary>Gets where it is - <c>LOC</c>. What the number stands for is the machine's to say.</summary>
    public required byte Location { get; init; }

    /// <summary>Gets how many there are - <c>QUA</c>, one byte. <see langword="null"/> when it was not given or not read.</summary>
    public byte? Quantity { get; init; }

    /// <summary>Gets what it is called - <c>MID</c>. Empty when it has no name.</summary>
    public string MaterialId { get; init; } = string.Empty;
}

/// <summary>How long a machine still needs - S3F4.</summary>
public sealed class MaterialCompletion
{
    /// <summary>Gets what the quantities count, or <see langword="null"/> when <see cref="Units"/> says it or nothing does.</summary>
    public MaterialFormat? Format { get; init; }

    /// <summary>Gets what the quantities count, in words, for units <see cref="MaterialFormat"/> does not have.</summary>
    public string Units { get; init; } = string.Empty;

    /// <summary>Gets what is being worked on.</summary>
    public IReadOnlyList<MaterialRemaining> Material { get; init; } = [];
}

/// <summary>How long one piece of material still needs - <c>TTC</c>, <c>QUA</c> and <c>MID</c>.</summary>
public sealed class MaterialRemaining
{
    /// <summary>Gets how long until it is done - <c>TTC</c>. <see langword="null"/> when it was not given or not read.</summary>
    /// <remarks>
    /// A number and not a <see cref="TimeSpan"/>: no source gives it a unit. One of them guesses at
    /// seconds, and says that it is a guess.
    /// </remarks>
    public uint? TimeToCompletion { get; init; }

    /// <summary>Gets how many there are - <c>QUA</c>, one byte. <see langword="null"/> when it was not given or not read.</summary>
    public byte? Quantity { get; init; }

    /// <summary>Gets what it is called - <c>MID</c>. Empty when it has no name.</summary>
    public string MaterialId { get; init; } = string.Empty;
}

/// <summary>Material that turned up or went missing - S3F5 and S3F7.</summary>
public sealed class MaterialCount
{
    /// <summary>Gets what the quantity counts, or <see langword="null"/> when <see cref="Units"/> says it or nothing does.</summary>
    public MaterialFormat? Format { get; init; }

    /// <summary>Gets what the quantity counts, in words, for units <see cref="MaterialFormat"/> does not have.</summary>
    public string Units { get; init; } = string.Empty;

    /// <summary>Gets how many - <c>QUA</c>. <see langword="null"/> when it was not given.</summary>
    public byte? Quantity { get; init; }

    /// <summary>Gets what it is called - <c>MID</c>. Empty when it has no name.</summary>
    /// <remarks>
    /// Only for material that went missing. S3F5 has no place for a name: what turned up is what nobody
    /// expected, and a machine that wants to know what it is asks, with S3F11.
    /// </remarks>
    public string MaterialId { get; init; } = string.Empty;
}

/// <summary>What the material at a port is called, as a host answers it - S3F12.</summary>
public sealed class MaterialIdAnswer
{
    /// <summary>Gets whether the host says it - <c>MIDRA</c>.</summary>
    public required MaterialIdRequestAcknowledgement Acknowledgement { get; init; }

    /// <summary>Gets the name - <c>MID</c>. Empty when there is none, and whenever the host did not accept.</summary>
    /// <remarks>With any other answer than <see cref="MaterialIdRequestAcknowledgement.Accepted"/> what is in its place means nothing.</remarks>
    public string MaterialId { get; init; } = string.Empty;
}

/// <summary>Material that turned up, or went missing.</summary>
public sealed class MaterialCountEventArgs : EventArgs
{
    /// <summary>Gets what the machine said.</summary>
    public required MaterialCount Material { get; init; }

    /// <summary>Gets or sets what goes back as <c>ACKC3</c>.</summary>
    public MaterialAcknowledgement Acknowledgement { get; set; } = MaterialAcknowledgement.Accepted;
}

/// <summary>Two names for one piece of material - S3F9.</summary>
public sealed class MaterialEquatedEventArgs : EventArgs
{
    /// <summary>Gets what it is called - <c>MID</c>.</summary>
    public required string MaterialId { get; init; }

    /// <summary>Gets what it is called as well - <c>EMID</c>.</summary>
    public required string EquivalentMaterialId { get; init; }

    /// <summary>Gets or sets what goes back as <c>ACKC3</c>.</summary>
    public MaterialAcknowledgement Acknowledgement { get; set; } = MaterialAcknowledgement.Accepted;
}
