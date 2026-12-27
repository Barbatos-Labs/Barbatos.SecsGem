// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.ControlJobs;
using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.ProcessJobs;

namespace Barbatos.SecsGem.MaterialFlow;

/// <summary>What a fab decides about a control job and its process jobs.</summary>
public sealed class ControlJobProcessOptions
{
    /// <summary>What becomes of the process jobs that have not started, when a command did not say.</summary>
    /// <remarks>
    /// Default <see cref="ControlJobAction.SaveJobs"/>, which a host can still undo: a process job that was
    /// kept can be dequeued, and one that was removed has to be sent again.
    /// </remarks>
    public ControlJobAction ActionWhenUnsaid { get; set; } = ControlJobAction.SaveJobs;

    /// <summary>Whether the material of a process job is ready for it, or <see langword="null"/> when it always is.</summary>
    /// <remarks>
    /// Asked by <see cref="ControlJobProcessBridge.BeginNext"/>, outside every lock. E94 keeps a process job
    /// that is for a carrier waiting until the identifier and the slot map of that carrier have been
    /// verified. <c>AddControlJobProcessBridge</c> puts that rule here when nobody set another and the
    /// container has a carrier manager.
    /// </remarks>
    public Func<ProcessJob, bool>? MaterialIsReady { get; set; }
}

/// <summary>What the bridge did for one control job.</summary>
public sealed class ControlJobProcessResult
{
    /// <summary>Whether the control job allowed it.</summary>
    /// <remarks>A process job that refused does not make this <see langword="false"/>. It is in <see cref="Refused"/>.</remarks>
    public required bool IsAccepted { get; init; }

    /// <summary>What was wrong, or <see langword="null"/> when accepted.</summary>
    public ServiceError? Error { get; init; }

    /// <summary>Why not, in words. Empty when accepted.</summary>
    public string Reason => Error?.Text ?? string.Empty;

    /// <summary>Which control job.</summary>
    public required string ControlJobId { get; init; }

    /// <summary>The process jobs that were moved or removed, in the order the control job lists them.</summary>
    public IReadOnlyList<string> ProcessJobs { get; init; } = [];

    /// <summary>The process jobs that were not, and why.</summary>
    public IReadOnlyDictionary<string, string> Refused { get; init; }
        = new Dictionary<string, string>(StringComparer.Ordinal);

    internal static ControlJobProcessResult Denied(string controlJobId, uint code, string reason)
        => Denied(controlJobId, new ServiceError(code, reason));

    internal static ControlJobProcessResult Denied(string controlJobId, ServiceError? error)
        => new() { IsAccepted = false, ControlJobId = controlJobId, Error = error };
}
