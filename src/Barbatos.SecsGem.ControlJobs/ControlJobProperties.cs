// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.ControlJobs.Internal;

namespace Barbatos.SecsGem.ControlJobs;

/// <summary>In what order a control job starts its process jobs - E94's <c>ProcessOrderMgmt</c>.</summary>
public enum ControlJobProcessOrder : byte
{
    /// <summary>In the order their material arrives.</summary>
    Arrival = 1,

    /// <summary>In whatever order the machine finds best.</summary>
    Optimize = 2,

    /// <summary>In the order the job lists them.</summary>
    List = 3,
}

/// <summary>What a host says about a control job, when it creates one or changes one.</summary>
/// <remarks>
/// <see langword="null"/> is what was not said: a job being created takes the default, and a job being
/// changed keeps what it has. An empty list is said, and means none.
/// </remarks>
public sealed class ControlJobProperties
{
    /// <summary>The process jobs it runs, each with its rules - <c>ProcessingCtrlSpec</c>.</summary>
    public IReadOnlyList<ControlJobProcessing>? Processing { get; init; }

    /// <summary>The carriers its material comes in - <c>CarrierInputSpec</c>.</summary>
    public IReadOnlyList<string>? Carriers { get; init; }

    /// <summary>Who starts it once its material is ready - <c>StartMethod</c>. Automatic unless said.</summary>
    public ControlJobStartMethod? StartMethod { get; init; }

    /// <summary>In what order its process jobs start - <c>ProcessOrderMgmt</c>. As listed unless said.</summary>
    public ControlJobProcessOrder? ProcessOrder { get; init; }

    /// <summary>Which slots the material goes to afterwards - <c>MtrlOutSpec</c>.</summary>
    /// <remarks>None is each piece going back where it came from.</remarks>
    public IReadOnlyList<ControlJobMaterialMove>? MaterialOutput { get; init; }

    /// <summary>Where material goes by what became of it - <c>MtrlOutByStatus</c>.</summary>
    public IReadOnlyList<ControlJobStatusOutput>? MaterialOutputByStatus { get; init; }

    /// <summary>The collection events that pause it - <c>PauseEvent</c>.</summary>
    public IReadOnlyList<uint>? PauseEventIds { get; init; }

    /// <summary>The data collection plan to use while it runs - <c>DataCollectionPlan</c>.</summary>
    public string? DataCollectionPlan { get; init; }
}

/// <summary>One process job of a control job, and the rules it runs under.</summary>
public sealed class ControlJobProcessing
{
    /// <summary>Names a process job and its rules.</summary>
    /// <param name="processJobId">The process job.</param>
    /// <param name="controlRules">What decides whether and when it runs, if anything does.</param>
    /// <param name="outputRules">What decides the status of its material, if anything does.</param>
    /// <exception cref="ArgumentException"><paramref name="processJobId"/> is empty.</exception>
    /// <remarks>
    /// The process job need not exist: this package has none, and a host may send the two in either order.
    /// A machine that wants it there says so in <see cref="ControlJobManager.CheckProperties"/>.
    /// </remarks>
    public ControlJobProcessing(
        string processJobId,
        IReadOnlyList<ControlJobControlRule>? controlRules = null,
        IReadOnlyList<ControlJobOutputRule>? outputRules = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(processJobId);

        ProcessJobId = processJobId;
        ControlRules = controlRules is null ? [] : [.. controlRules];
        OutputRules = outputRules is null ? [] : [.. outputRules];
    }

    /// <summary>Gets the process job - <c>PRJobID</c>.</summary>
    public string ProcessJobId { get; }

    /// <summary>Gets its control rules.</summary>
    public IReadOnlyList<ControlJobControlRule> ControlRules { get; }

    /// <summary>Gets its output rules.</summary>
    public IReadOnlyList<ControlJobOutputRule> OutputRules { get; }

    /// <inheritdoc/>
    public override string ToString() => ProcessJobId;
}

/// <summary>One rule about running a process job: a name and a value.</summary>
/// <remarks>
/// The names are a machine's own, and nothing here acts on one. The value is held as bytes, so it
/// outlives the message it came in and goes back out in the format it had.
/// </remarks>
public sealed class ControlJobControlRule
{
    /// <summary>What it is called - <c>RuleName</c>.</summary>
    public required string Name { get; init; }

    /// <summary>Its value, as one encoded item: the format is part of the value.</summary>
    public required ReadOnlyMemory<byte> Value { get; init; }

    /// <summary>Names a rule and copies its value.</summary>
    /// <param name="name">What it is called.</param>
    /// <param name="value">What it is. Copied, so the item is still the caller's.</param>
    /// <returns>The rule.</returns>
    /// <exception cref="ArgumentException">The name is empty, or the value is a list, which it never is.</exception>
    public static ControlJobControlRule Of(string name, SecsItem value)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);

        return new ControlJobControlRule { Name = name, Value = ControlJobAttributes.Encode(value) };
    }

    /// <summary>Creates the value as an item.</summary>
    /// <returns>A new item, which is the caller's to dispose.</returns>
    public SecsItem CreateValue() => SecsItem.Decode(Value);
}

/// <summary>One rule about the material a process job puts out: a status, and the value that decides it.</summary>
/// <remarks>The statuses are a machine's own numbers, and nothing here acts on one.</remarks>
public sealed class ControlJobOutputRule
{
    /// <summary>The status it is about - <c>MaterialStatus</c>.</summary>
    public required byte MaterialStatus { get; init; }

    /// <summary>The value that decides it, as one encoded item: the format is part of the value.</summary>
    public required ReadOnlyMemory<byte> Value { get; init; }

    /// <summary>Makes a rule and copies its value.</summary>
    /// <param name="materialStatus">The status it is about.</param>
    /// <param name="value">The value that decides it. Copied, so the item is still the caller's.</param>
    /// <returns>The rule.</returns>
    /// <exception cref="ArgumentException">The value is a list, which it never is.</exception>
    public static ControlJobOutputRule Of(byte materialStatus, SecsItem value)
        => new() { MaterialStatus = materialStatus, Value = ControlJobAttributes.Encode(value) };

    /// <summary>Creates the value as an item.</summary>
    /// <returns>A new item, which is the caller's to dispose.</returns>
    public SecsItem CreateValue() => SecsItem.Decode(Value);
}

/// <summary>Some slots of one carrier.</summary>
public sealed class ControlJobSlots
{
    /// <summary>Names a carrier and slots of it.</summary>
    /// <param name="carrierId">The carrier.</param>
    /// <param name="slots">The slots, counting from one. None is any slot of it.</param>
    /// <exception cref="ArgumentException"><paramref name="carrierId"/> is empty.</exception>
    public ControlJobSlots(string carrierId, IReadOnlyList<byte>? slots = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(carrierId);

        CarrierId = carrierId;
        Slots = slots is null ? [] : [.. slots];
    }

    /// <summary>Gets the carrier - <c>CarrierID</c>.</summary>
    public string CarrierId { get; }

    /// <summary>Gets the slots. Empty for any slot of it.</summary>
    public IReadOnlyList<byte> Slots { get; }

    /// <inheritdoc/>
    public override string ToString() => Slots.Count == 0 ? CarrierId : $"{CarrierId}[{string.Join(',', Slots)}]";
}

/// <summary>Where material comes from, and where it goes once it is processed.</summary>
/// <remarks>
/// Slot for slot, in order. Either side may be <see langword="null"/>, which one of the two manuals this
/// comes from allows and neither explains, so it is kept as said.
/// </remarks>
public sealed class ControlJobMaterialMove
{
    /// <summary>Joins two sets of slots.</summary>
    /// <param name="source">Where it comes from.</param>
    /// <param name="destination">Where it goes.</param>
    public ControlJobMaterialMove(ControlJobSlots? source, ControlJobSlots? destination)
    {
        Source = source;
        Destination = destination;
    }

    /// <summary>Gets where it comes from, or <see langword="null"/> when that was left empty.</summary>
    public ControlJobSlots? Source { get; }

    /// <summary>Gets where it goes, or <see langword="null"/> when that was left empty.</summary>
    public ControlJobSlots? Destination { get; }

    /// <inheritdoc/>
    public override string ToString() => $"{Source} -> {Destination}";
}

/// <summary>Where material of one status goes.</summary>
public sealed class ControlJobStatusOutput
{
    /// <summary>Sends a status somewhere.</summary>
    /// <param name="materialStatus">The status.</param>
    /// <param name="destination">Where material that has it goes.</param>
    public ControlJobStatusOutput(byte materialStatus, ControlJobSlots? destination)
    {
        MaterialStatus = materialStatus;
        Destination = destination;
    }

    /// <summary>Gets the status - <c>MaterialStatus</c>, a number of the machine's own.</summary>
    public byte MaterialStatus { get; }

    /// <summary>Gets where it goes, or <see langword="null"/> when that was left empty.</summary>
    public ControlJobSlots? Destination { get; }

    /// <inheritdoc/>
    public override string ToString() => $"{MaterialStatus} -> {Destination}";
}
