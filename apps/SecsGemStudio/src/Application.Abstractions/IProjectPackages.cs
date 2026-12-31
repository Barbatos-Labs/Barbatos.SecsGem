// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;

namespace Barbatos.SecsGemStudio.Editing;

/// <summary>Makes one file of a project, for somebody else to open.</summary>
/// <remarks>
/// It is for giving away, and a folder is for working in. So it is read into a project of its own, which has no
/// place yet, and nothing is saved back into it.
/// </remarks>
public interface IProjectPackages
{
    /// <summary>What the name of such a file ends with.</summary>
    const string Extension = ".sgspkg";

    /// <summary>Writes a project into a file. One that is there is replaced.</summary>
    /// <param name="project">The project, as whoever gets it has it. Its customers are left out, whoever they are. What somebody wrote about one in a comment is not.</param>
    /// <param name="file">The file.</param>
    /// <param name="cancellationToken">Stops it. The file is then as it was.</param>
    Task WriteAsync(SimulationProject project, string file, CancellationToken cancellationToken = default);

    /// <summary>Reads a project out of a file.</summary>
    /// <exception cref="ProjectFormatException">It cannot be read as a project.</exception>
    Task<SimulationProject> ReadAsync(string file, CancellationToken cancellationToken = default);
}
