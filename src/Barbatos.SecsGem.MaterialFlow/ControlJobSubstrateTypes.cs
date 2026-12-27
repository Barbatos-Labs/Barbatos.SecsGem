// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.MaterialFlow;

/// <summary>Where the wafers of a control job were sent.</summary>
public sealed class ControlJobSubstrateResult
{
    /// <summary>Whether there was a job, and a wafer where one was named. What became of each wafer is beside it.</summary>
    public required bool IsAccepted { get; init; }

    /// <summary>Why not. Empty when it was.</summary>
    public string Reason { get; init; } = string.Empty;

    /// <summary>Which job.</summary>
    public required string ControlJobId { get; init; }

    /// <summary>The wafers that were given a destination, and the location it is.</summary>
    public IReadOnlyDictionary<string, string> Destinations { get; init; }
        = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>The wafers whose destination the host has left open.</summary>
    /// <remarks>
    /// E94 calls an output that names a source and no destination incomplete, and the host says the rest later.
    /// The destination such a wafer has already is left as it is, and is not the host's word.
    /// </remarks>
    public IReadOnlyList<string> Undecided { get; init; } = [];

    /// <summary>The wafers the job sends somewhere and nobody is tracking.</summary>
    /// <remarks>A carrier's own name stands here for one that was named without slots and has no wafer yet.</remarks>
    public IReadOnlyList<string> Missing { get; init; } = [];

    /// <summary>The wafers that could not be sent where the host wants them, and why.</summary>
    public IReadOnlyDictionary<string, string> Refused { get; init; }
        = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Gets how many wafers were given a destination.</summary>
    public int Count => Destinations.Count;

    internal static ControlJobSubstrateResult Denied(string controlJobId, string reason)
        => new() { IsAccepted = false, ControlJobId = controlJobId, Reason = reason };
}

/// <summary>The wafers of a control job were sent somewhere.</summary>
public sealed class ControlJobSubstrateEventArgs : EventArgs
{
    /// <summary>What happened.</summary>
    public required ControlJobSubstrateResult Result { get; init; }
}
