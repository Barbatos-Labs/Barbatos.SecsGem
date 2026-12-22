// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ProcessJobs;

/// <summary>One job, as S16F20 lists it.</summary>
public sealed class ProcessJobStatus
{
    /// <summary>Which job - <c>PRJOBID</c>.</summary>
    public required string ProcessJobId { get; init; }

    /// <summary>Where it is, or <see langword="null"/> for a code that has no name - <c>PRSTATE</c>.</summary>
    public required ProcessJobState? State { get; init; }

    /// <summary>The code as it arrived, or <see langword="null"/> when it could not be read.</summary>
    public required byte? StateCode { get; init; }
}

/// <summary>The answer to a multi-block inquiry - <c>GRANT</c>.</summary>
public enum ProcessJobGrant : byte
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

/// <summary>What a job has reached - <c>PRJOBMILESTONE</c>.</summary>
public enum ProcessJobMilestone : byte
{
    /// <summary>The machine is setting it up.</summary>
    Setup = 1,

    /// <summary>It is processing.</summary>
    Processing = 2,

    /// <summary>Its processing is complete.</summary>
    ProcessingComplete = 3,

    /// <summary>The job is complete.</summary>
    Complete = 4,

    /// <summary>It is waiting for a host to start it.</summary>
    WaitingForStart = 5,
}

/// <summary>What happened to a job, beside its milestones - <c>PREVENTID</c>.</summary>
public enum ProcessJobEvent : byte
{
    /// <summary>It is waiting for material.</summary>
    WaitingForMaterial = 1,

    /// <summary>Its state changed.</summary>
    StateChange = 2,
}

/// <summary>One variable of an S16F9 report - <c>VID</c> and <c>V</c>.</summary>
public sealed class ProcessJobVariable
{
    private readonly byte[] _value;

    /// <summary>Names a variable and copies its value.</summary>
    /// <param name="variableId"><c>VID</c>.</param>
    /// <param name="value"><c>V</c>, of any format. Copied: it stays the caller's.</param>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    public ProcessJobVariable(uint variableId, SecsItem value)
        : this((uint?)variableId, value)
    {
    }

    internal ProcessJobVariable(uint? variableId, SecsItem value)
    {
        ArgumentNullException.ThrowIfNull(value);

        VariableId = variableId;
        _value = value.ToByteArray();
    }

    /// <summary>
    /// Gets <c>VID</c>, or <see langword="null"/> for one a host received and could not read as a number.
    /// </summary>
    public uint? VariableId { get; }

    /// <summary>Makes an item of the value.</summary>
    /// <returns>A new item, which the caller disposes.</returns>
    public SecsItem CreateValue() => SecsItem.Decode(_value);
}

/// <summary>A job reached a milestone - S16F7.</summary>
public sealed class ProcessJobAlertEventArgs : EventArgs
{
    /// <summary>When, in UTC - <c>TIMESTAMP</c>. <see langword="null"/> when it could not be read.</summary>
    public required DateTime? At { get; init; }

    /// <summary>Which job - <c>PRJOBID</c>.</summary>
    public required string ProcessJobId { get; init; }

    /// <summary>What it reached, or <see langword="null"/> for a code that has no name.</summary>
    public required ProcessJobMilestone? Milestone { get; init; }

    /// <summary>The code as it arrived - <c>PRJOBMILESTONE</c>.</summary>
    public required uint MilestoneCode { get; init; }

    /// <summary>Whether it got there well - <c>ACKA</c>.</summary>
    public required bool IsSuccessful { get; init; }

    /// <summary>What was wrong, when it did not.</summary>
    public IReadOnlyList<ServiceError> Errors { get; init; } = [];
}

/// <summary>Something happened to a job - S16F9.</summary>
public sealed class ProcessJobEventEventArgs : EventArgs
{
    /// <summary>When, in UTC - <c>TIMESTAMP</c>. <see langword="null"/> when it could not be read.</summary>
    public required DateTime? At { get; init; }

    /// <summary>Which job - <c>PRJOBID</c>.</summary>
    public required string ProcessJobId { get; init; }

    /// <summary>What happened, or <see langword="null"/> for a code that has no name.</summary>
    public required ProcessJobEvent? Event { get; init; }

    /// <summary>The code as it arrived - <c>PREVENTID</c>.</summary>
    public required uint EventCode { get; init; }

    /// <summary>What the machine reported with it.</summary>
    public IReadOnlyList<ProcessJobVariable> Variables { get; init; } = [];
}
