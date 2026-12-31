// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;

namespace Barbatos.SecsGemStudio.Editing;

/// <summary>What a project was where it is kept, when this Studio last read or wrote it there.</summary>
/// <remarks>
/// With it a store can tell that somebody else changed something in the meantime, by hand or with git, and
/// what is its own to take away. What is in it is the store's: whoever holds it only gives it back.
/// </remarks>
public abstract class ProjectStamp
{
    /// <summary>Gets where that is, in the one way in which the store writes it.</summary>
    public abstract string Location { get; }
}

/// <summary>A project as it was read.</summary>
/// <param name="Project">The project.</param>
/// <param name="Stamp">What it was where it is kept.</param>
public sealed record StoredProject(SimulationProject Project, ProjectStamp Stamp);

/// <summary>Keeps projects.</summary>
public interface IProjectStore
{
    /// <summary>The file that makes a folder a project.</summary>
    const string FileName = "project.json";

    /// <summary>Reads a project.</summary>
    /// <exception cref="ProjectFormatException">What is there cannot be read as a project.</exception>
    Task<StoredProject> LoadAsync(string location, CancellationToken cancellationToken = default);

    /// <summary>Writes a project.</summary>
    /// <param name="project">The project.</param>
    /// <param name="location">Where.</param>
    /// <param name="stamp">What it was when it was last read or written, there or elsewhere, or nothing if it never was.</param>
    /// <param name="overwrite">Whether to go over what somebody else wrote there.</param>
    /// <param name="cancellationToken">Stops it. What was written by then stays written.</param>
    /// <returns>What it is now. It may be the one that was given, brought up to date.</returns>
    /// <exception cref="ProjectConflictException">Somebody else wrote there, and nothing was saved.</exception>
    Task<ProjectStamp> SaveAsync(
        SimulationProject project,
        string location,
        ProjectStamp? stamp,
        bool overwrite = false,
        CancellationToken cancellationToken = default);
}

/// <summary>One reason why files cannot be read as a project.</summary>
/// <param name="File">Its path in the project.</param>
/// <param name="Message">What is wrong with it.</param>
public sealed record FileProblem(string File, string Message)
{
    /// <inheritdoc/>
    public override string ToString() => $"{File}: {Message}";
}

/// <summary>What is there cannot be read as a project.</summary>
/// <param name="problems">All that is wrong, and not only the first of it.</param>
public sealed class ProjectFormatException(ValueList<FileProblem> problems)
    : Exception($"This cannot be read as a project. {string.Join(" ", problems)}")
{
    /// <summary>Gets all that is wrong.</summary>
    public ValueList<FileProblem> Problems => problems;
}

/// <summary>Somebody else wrote what this would have written over.</summary>
/// <param name="files">The files, by their paths in the project.</param>
public sealed class ProjectConflictException(ValueList<string> files)
    : Exception($"Somebody else changed this since it was read, and nothing was saved: {string.Join(", ", files)}.")
{
    /// <summary>Gets the files.</summary>
    public ValueList<string> Files => files;
}
