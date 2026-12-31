// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Editing;

/// <summary>Gives a project away as one file, where the person at the window says.</summary>
/// <remarks>What a customer has is their business. So a file with it is never written without a person who has chosen where.</remarks>
public interface IPackageExport
{
    /// <summary>Asks where it goes, and writes it there.</summary>
    /// <param name="state">The project, as whoever gets it is to have it.</param>
    /// <param name="agent">The agent that wants it, or null if it is the person themselves.</param>
    /// <returns>The file, or null if there is none. If it could not be written, the person has been told why.</returns>
    Task<string?> ExportAsync(ProjectState state, string? agent = null);
}
