// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem;

/// <summary>What is in a matrix, and the rules both matrices in this package follow.</summary>
/// <remarks>
/// It is never changed: an update answers with a new one. So a refused message leaves nothing half
/// done, and a write the disk refuses leaves the old one in use.
/// </remarks>
internal sealed class GemProcessMatrixMap
{
    private readonly Dictionary<string, string> _programs;

    private GemProcessMatrixMap(Dictionary<string, string> programs) => _programs = programs;

    /// <summary>A matrix with nothing in it.</summary>
    internal static GemProcessMatrixMap Empty { get; } = new(new Dictionary<string, string>(StringComparer.Ordinal));

    /// <summary>How many materials there are.</summary>
    internal int Count => _programs.Count;

    /// <summary>The program for a material.</summary>
    internal string? Find(string material) => _programs.GetValueOrDefault(material);

    /// <summary>Every program with its material, both in ordinal order.</summary>
    internal IReadOnlyList<GemProcessMatrixEntry> Entries() =>
    [
        .. _programs
            .GroupBy(static pair => pair.Value, static pair => pair.Key, StringComparer.Ordinal)
            .OrderBy(static group => group.Key, StringComparer.Ordinal)
            .Select(static group => new GemProcessMatrixEntry(group.Key, [.. group.Order(StringComparer.Ordinal)])),
    ];

    /// <summary>S7F11: adds entries, and moves a material that has another program.</summary>
    internal GemProcessProgramAcknowledgement Update(
        IReadOnlyList<GemProcessMatrixEntry> entries,
        int capacity,
        out GemProcessMatrixMap updated)
    {
        updated = this;

        if (!NamesMaterial(entries))
        {
            return GemProcessProgramAcknowledgement.LengthError;
        }

        Dictionary<string, string> named = new(StringComparer.Ordinal);
        Dictionary<string, string> programs = new(_programs, StringComparer.Ordinal);

        foreach (var entry in entries)
        {
            foreach (var material in entry.Materials)
            {
                // Two programs for one material in one message: either could be the one meant.
                if (!named.TryAdd(material, entry.ProgramId)
                    && !string.Equals(named[material], entry.ProgramId, StringComparison.Ordinal))
                {
                    return GemProcessProgramAcknowledgement.PermissionNotGranted;
                }

                programs[material] = entry.ProgramId;
            }
        }

        if (programs.Count > capacity && programs.Count > _programs.Count)
        {
            return GemProcessProgramAcknowledgement.MatrixOverflow;
        }

        updated = new GemProcessMatrixMap(programs);
        return GemProcessProgramAcknowledgement.Accepted;
    }

    /// <summary>S7F13: takes entries out, all of them or none.</summary>
    internal GemProcessProgramAcknowledgement Delete(
        IReadOnlyList<GemProcessMatrixEntry> entries,
        out GemProcessMatrixMap updated)
    {
        updated = this;

        if (!NamesMaterial(entries))
        {
            return GemProcessProgramAcknowledgement.LengthError;
        }

        Dictionary<string, string> programs = new(_programs, StringComparer.Ordinal);

        foreach (var entry in entries)
        {
            foreach (var material in entry.Materials)
            {
                // Against what was there before the message, so naming one twice is no error.
                if (!string.Equals(Find(material), entry.ProgramId, StringComparison.Ordinal))
                {
                    return GemProcessProgramAcknowledgement.NotFound;
                }

                programs.Remove(material);
            }
        }

        updated = new GemProcessMatrixMap(programs);
        return GemProcessProgramAcknowledgement.Accepted;
    }

    // An empty message or an entry with no material could mean nothing or everything, and no source
    // says which. An empty name is one S7F7 could never be asked about.
    private static bool NamesMaterial(IReadOnlyList<GemProcessMatrixEntry> entries)
        => entries.Count > 0 && entries.All(static entry =>
            entry.ProgramId.Length > 0
            && entry.Materials.Count > 0
            && entry.Materials.All(static material => material.Length > 0));
}
