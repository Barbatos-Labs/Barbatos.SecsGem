// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ProcessJobs;

/// <summary>One process job, as something that can be written down and read back.</summary>
/// <remarks>
/// A faithful record: the state the job really had when it was captured, including the ones
/// <see cref="ProcessJobManager.Restore"/> will not claim again. Plain properties with <c>init</c>
/// accessors and no constructor, so a serializer the application already uses round-trips it
/// without this package depending on one.
/// </remarks>
public sealed class ProcessJobSnapshot
{
    /// <summary>What the job is called.</summary>
    public required string ProcessJobId { get; init; }

    /// <summary>Where it was in its life.</summary>
    public ProcessJobState State { get; init; }

    /// <summary>Where a resume would have put it back, or <see langword="null"/> while it was not paused.</summary>
    public ProcessJobState? PausedFrom { get; init; }

    /// <summary>How it ended, or <see langword="null"/> while it had not.</summary>
    public ProcessJobCompletion? Completion { get; init; }

    /// <summary>The recipe it runs.</summary>
    public string RecipeId { get; init; } = string.Empty;

    /// <summary>Whether the recipe runs with variable tuning.</summary>
    public ProcessJobRecipeMethod RecipeMethod { get; init; } = ProcessJobRecipeMethod.RecipeOnly;

    /// <summary>Whether it starts itself once its material is ready.</summary>
    public bool StartsAutomatically { get; init; } = true;

    /// <summary>The events that pause it.</summary>
    public IReadOnlyList<uint> PauseEventIds { get; init; } = [];

    /// <summary>What its material is counted in.</summary>
    public ProcessJobMaterialFormat MaterialFormat { get; init; } = ProcessJobMaterialFormat.Substrates;

    /// <summary>The carriers it is for, when that is what its material is counted in.</summary>
    public IReadOnlyList<ProcessJobCarrier> Carriers { get; init; } = [];

    /// <summary>The names of its material, when it is counted in anything else.</summary>
    public IReadOnlyList<string> MaterialIds { get; init; } = [];

    /// <summary>The recipe variables a host set.</summary>
    public IReadOnlyList<ProcessJobParameterSnapshot> Parameters { get; init; } = [];
}

/// <summary>One recipe variable of a <see cref="ProcessJobSnapshot"/>.</summary>
public sealed class ProcessJobParameterSnapshot
{
    /// <summary>What it is called.</summary>
    public required string Name { get; init; }

    /// <summary>Its value, as one encoded item: the format is part of the value.</summary>
    public required ReadOnlyMemory<byte> Value { get; init; }
}

/// <summary>Everything <see cref="ProcessJobManager"/> holds, as one value.</summary>
public sealed class ProcessJobManagerSnapshot
{
    /// <summary>The jobs.</summary>
    public IReadOnlyList<ProcessJobSnapshot> Jobs { get; init; } = [];

    /// <summary>The queue, in order.</summary>
    public IReadOnlyList<string> Queue { get; init; } = [];

    /// <summary>The order material is worked through in. A host set it, so it comes back.</summary>
    public ProcessJobMaterialOrder MaterialOrder { get; init; } = ProcessJobMaterialOrder.ArrivalSequence;

    /// <summary>How many jobs the machine has named itself, so that no name is given twice.</summary>
    public uint NamedJobs { get; init; }
}

/// <summary>What came back from a snapshot, and what a restarted machine was not allowed to claim.</summary>
public sealed class ProcessJobRestoreReport
{
    /// <summary>Whether the snapshot was applied at all.</summary>
    /// <remarks><see langword="false"/> only when nothing was attempted - a manager that already has jobs.</remarks>
    public required bool IsAccepted { get; init; }

    /// <summary>Why nothing was attempted. Empty when something was.</summary>
    public string Reason { get; init; } = string.Empty;

    /// <summary>The jobs that came back.</summary>
    public IReadOnlyList<string> Restored { get; init; } = [];

    /// <summary>What was not restored as recorded, and why. Keyed by process job identifier.</summary>
    public IReadOnlyDictionary<string, string> Adjusted { get; init; }
        = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Gets how many jobs came back.</summary>
    public int Count => Restored.Count;

    internal static ProcessJobRestoreReport Denied(string reason)
        => new() { IsAccepted = false, Reason = reason };
}
