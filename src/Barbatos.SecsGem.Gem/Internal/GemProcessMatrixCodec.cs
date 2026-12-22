// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem;

/// <summary>The list S7F10, S7F11 and S7F13 carry: a PPID and its MIDs, for each program.</summary>
internal static class GemProcessMatrixCodec
{
    /// <summary>Writes the body.</summary>
    internal static SecsItem Write(IReadOnlyList<GemProcessMatrixEntry> entries)
        => SecsItem.L([.. entries.Select(static entry => SecsItem.L(
            SecsItem.A(entry.ProgramId).Named("PPID"),
            SecsItem.L([.. entry.Materials.Select(static material => SecsItem.A(material).Named("MID"))])))]);

    /// <summary>Reads the body.</summary>
    /// <param name="body">The inbound body.</param>
    /// <returns>The entries, or <see langword="null"/> when any of them cannot be read.</returns>
    /// <remarks>
    /// All of it or nothing. An entry left out of S7F13 is one the host believes is gone, and one
    /// left out of S7F10 looks like material with no program. A MID may also be binary, which this
    /// does not read: there is no text it is sure to be.
    /// </remarks>
    internal static IReadOnlyList<GemProcessMatrixEntry>? Read(SecsItem? body)
    {
        if (body is not { IsList: true })
        {
            return null;
        }

        var entries = new GemProcessMatrixEntry[body.Count];

        for (var i = 0; i < entries.Length; i++)
        {
            if (body[i] is not { IsList: true, Count: 2 } entry
                || !GemItems.TryReadText(entry[0], out var program)
                || !entry[1].IsList)
            {
                return null;
            }

            var materials = new string[entry[1].Count];

            for (var j = 0; j < materials.Length; j++)
            {
                if (!GemItems.TryReadText(entry[1][j], out materials[j]))
                {
                    return null;
                }
            }

            entries[i] = new GemProcessMatrixEntry(program, materials);
        }

        return entries;
    }
}
