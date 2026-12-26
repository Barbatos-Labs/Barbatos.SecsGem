// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Subsystems;

/// <summary>How a request ended, and nothing more: the answer to a write or a command.</summary>
public sealed class SubsystemReply
{
    /// <summary>Gets how it ended - <c>SSACK</c>.</summary>
    public required SubsystemResult Result { get; init; }

    /// <summary>Gets what the subsystem says about itself - <c>STATUS</c>.</summary>
    public SubsystemStatus Status { get; init; } = SubsystemStatus.None;

    /// <summary>Gets a value indicating whether it was done.</summary>
    public bool IsNormal => Result is SubsystemResult.Normal;

    /// <summary>Says that it was done.</summary>
    /// <param name="status">What the subsystem says about itself. <see langword="null"/> is nothing.</param>
    /// <returns>The answer.</returns>
    public static SubsystemReply Done(SubsystemStatus? status = null)
        => new() { Result = SubsystemResult.Normal, Status = status ?? SubsystemStatus.None };

    /// <summary>Says that it was not.</summary>
    /// <param name="result">Why.</param>
    /// <returns>The answer, with no status, which is how a reader sends one.</returns>
    public static SubsystemReply Refused(SubsystemResult result) => new() { Result = result };

    /// <inheritdoc/>
    public override string ToString() => Status.Values.Count == 0 ? $"{Result}" : $"{Result} ({Status})";
}

/// <summary>One attribute, and the value to write to it.</summary>
public sealed class SubsystemAttribute
{
    /// <summary>Gets which attribute - <c>ATTRID</c>.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the value - <c>ATTRDATA</c>, in any format.</summary>
    /// <remarks>
    /// Sent, it belongs to the message and is disposed with it. Received, it belongs to the transaction: copy
    /// what is kept.
    /// </remarks>
    public required SecsItem Value { get; init; }

    /// <summary>Makes an attribute whose value is text, as nearly every one of a carrier ID reader's is.</summary>
    /// <param name="name">Which attribute.</param>
    /// <param name="value">The value.</param>
    /// <returns>The attribute.</returns>
    public static SubsystemAttribute Of(string name, string value) => new() { Name = name, Value = SecsItem.A(value) };
}

/// <summary>The values of the attributes that were asked for: what the machine answers S18F1 with.</summary>
public sealed class SubsystemAttributeValues
{
    /// <summary>Gets how it ended - <c>SSACK</c>.</summary>
    public required SubsystemResult Result { get; init; }

    /// <summary>Gets the values, in the order the attributes were asked for - <c>ATTRDATA</c>.</summary>
    /// <remarks>
    /// The place is the only name a value has, so there is one for each attribute that was asked for. They
    /// belong to the reply once they are returned, so make them for it: an item that is kept and returned
    /// twice is disposed after the first.
    /// </remarks>
    public IReadOnlyList<SecsItem> Values { get; init; } = [];

    /// <summary>Gets what the subsystem says about itself - <c>STATUS</c>.</summary>
    public SubsystemStatus Status { get; init; } = SubsystemStatus.None;
}

/// <summary>Which part of a tag's data is meant.</summary>
public sealed class SubsystemDataRequest
{
    /// <summary>Gets which head - <c>TARGETID</c>.</summary>
    public required string TargetId { get; init; }

    /// <summary>Gets which segment - <c>DATASEG</c>. <strong>Empty is all of them.</strong></summary>
    /// <remarks>Names are the reader's own. Some readers take an offset into the data here.</remarks>
    public string Segment { get; init; } = string.Empty;

    /// <summary>Gets how many bytes - <c>DATALENGTH</c>. <see langword="null"/> leaves it out, which is all of the segment.</summary>
    public uint? Length { get; init; }
}

/// <summary>Data to put on a tag.</summary>
public sealed class SubsystemDataWrite
{
    /// <summary>Gets which head - <c>TARGETID</c>.</summary>
    public required string TargetId { get; init; }

    /// <summary>Gets which segment - <c>DATASEG</c>. <strong>Empty is all of them.</strong></summary>
    public string Segment { get; init; } = string.Empty;

    /// <summary>Gets how many bytes - <c>DATALENGTH</c>. <see langword="null"/> leaves it out, which is all of the segment.</summary>
    public uint? Length { get; init; }

    /// <summary>Gets the bytes - <c>DATA</c>.</summary>
    /// <remarks>A text item on the wire, one character to a byte, and any byte may be in it.</remarks>
    public required ReadOnlyMemory<byte> Data { get; init; }
}

/// <summary>What was on a tag.</summary>
public sealed class SubsystemData
{
    /// <summary>Gets how it ended - <c>SSACK</c>.</summary>
    public required SubsystemResult Result { get; init; }

    /// <summary>Gets the bytes - <c>DATA</c>. Empty when it did not end normally.</summary>
    public ReadOnlyMemory<byte> Data { get; init; }

    /// <summary>Gets what the subsystem says about itself - <c>STATUS</c>.</summary>
    public SubsystemStatus Status { get; init; } = SubsystemStatus.None;
}

/// <summary>The identifier that was read: a carrier's from its tag, or a wafer's from its code.</summary>
public sealed class SubsystemIdentifier
{
    /// <summary>Gets how it ended - <c>SSACK</c>.</summary>
    public required SubsystemResult Result { get; init; }

    /// <summary>Gets the identifier - <c>MID</c>. Empty when it did not end normally.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Gets what the subsystem says about itself - <c>STATUS</c>.</summary>
    public SubsystemStatus Status { get; init; } = SubsystemStatus.None;
}

/// <summary>The identifier read from a 2D code, and what state the code itself is in.</summary>
public sealed class SubsystemCodeCondition
{
    /// <summary>Gets how it ended - <c>SSACK</c>.</summary>
    public required SubsystemResult Result { get; init; }

    /// <summary>Gets the identifier - <c>MID</c>. Empty when it did not end normally.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Gets what the subsystem says about itself - <c>STATUS</c>.</summary>
    public SubsystemStatus Status { get; init; } = SubsystemStatus.None;

    /// <summary>Gets what is known about the code - the list of <c>CONDITION</c>.</summary>
    /// <remarks>Text, and no source here says what any of it means or in what order it comes.</remarks>
    public IReadOnlyList<string> Conditions { get; init; } = [];
}

/// <summary>A command to a subsystem.</summary>
/// <remarks>
/// The four that have a method here are the ones a carrier ID reader takes. <c>SSCMD</c> is any text, so a
/// subsystem may have others.
/// </remarks>
public sealed class SubsystemCommand
{
    /// <summary>The name of the command that changes state.</summary>
    public const string ChangeStateName = "ChangeState";

    /// <summary>The name of the command that only asks for the status.</summary>
    public const string GetStatusName = "GetStatus";

    /// <summary>The name of the command that has the subsystem check itself.</summary>
    public const string PerformDiagnosticsName = "PerformDiagnostics";

    /// <summary>The name of the command that starts the subsystem again.</summary>
    public const string ResetName = "Reset";

    /// <summary>The state in which a subsystem works, for <see cref="ChangeState"/>.</summary>
    public const string Operating = "OP";

    /// <summary>The state in which a subsystem is maintained, for <see cref="ChangeState"/>.</summary>
    public const string Maintenance = "MT";

    /// <summary>Gets which subsystem, or which head of it - <c>TARGETID</c>.</summary>
    public required string TargetId { get; init; }

    /// <summary>Gets which command - <c>SSCMD</c>.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the parameters - <c>CPVAL</c>. The place is the only name one has.</summary>
    /// <remarks>
    /// Sent, they belong to the message and are disposed with it. Received, they belong to the transaction:
    /// copy what is kept.
    /// </remarks>
    public IReadOnlyList<SecsItem> Parameters { get; init; } = [];

    /// <summary>Makes a command that changes state.</summary>
    /// <param name="targetId">Which subsystem.</param>
    /// <param name="state"><see cref="Operating"/>, <see cref="Maintenance"/>, or one of the subsystem's own.</param>
    /// <returns>The command.</returns>
    public static SubsystemCommand ChangeState(string targetId, string state)
        => new() { TargetId = targetId, Name = ChangeStateName, Parameters = [SecsItem.A(state)] };

    /// <summary>Makes a command that only asks for the status.</summary>
    /// <param name="targetId">Which subsystem, or which head of it.</param>
    /// <returns>The command.</returns>
    public static SubsystemCommand GetStatus(string targetId) => new() { TargetId = targetId, Name = GetStatusName };

    /// <summary>Makes a command that has the subsystem check itself.</summary>
    /// <param name="targetId">Which subsystem, or which head of it.</param>
    /// <returns>The command.</returns>
    public static SubsystemCommand PerformDiagnostics(string targetId)
        => new() { TargetId = targetId, Name = PerformDiagnosticsName };

    /// <summary>Makes a command that starts the subsystem again.</summary>
    /// <param name="targetId">Which subsystem.</param>
    /// <returns>The command.</returns>
    public static SubsystemCommand Reset(string targetId) => new() { TargetId = targetId, Name = ResetName };
}
