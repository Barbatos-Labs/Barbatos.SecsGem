// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Validation;

namespace Barbatos.SecsGemStudio.Editing;

/// <summary>One step of the history.</summary>
/// <param name="Label">What it is called, or nothing.</param>
/// <param name="Origin">Whose it was.</param>
/// <param name="Before">The project before it.</param>
/// <param name="After">The project after it.</param>
public sealed record HistoryEntry(string? Label, EditOrigin Origin, SimulationProject Before, SimulationProject After);

/// <summary>The open project at one moment. It never changes, so any thread may keep it.</summary>
public sealed class ProjectState
{
    private readonly Lazy<ValueList<Issue>> _issues;

    /// <summary>Makes one.</summary>
    /// <param name="project">The project.</param>
    /// <param name="revision">Its revision.</param>
    /// <param name="validate">Finds what is wrong with it. It is called once, when somebody asks.</param>
    public ProjectState(SimulationProject project, long revision, Func<SimulationProject, ValueList<Issue>> validate)
    {
        Project = project;
        Revision = revision;
        _issues = new Lazy<ValueList<Issue>>(() => validate(project));
    }

    /// <summary>Gets the project.</summary>
    public SimulationProject Project { get; }

    /// <summary>Gets a number that goes up with every change, taking one back included.</summary>
    /// <remarks>
    /// It belongs to this Studio while it runs and not to the project: it is not saved, and it does not begin
    /// again with another project. An agent that comes back with an old one is always told so.
    /// </remarks>
    public long Revision { get; }

    /// <summary>Gets where it is saved, or nothing if it never was.</summary>
    public string? Location { get; init; }

    /// <summary>Gets a value indicating whether what is saved there is another.</summary>
    public required bool IsDirty { get; init; }

    /// <summary>Gets the steps that can be taken back. The last one goes first.</summary>
    public required IReadOnlyList<HistoryEntry> Undo { get; init; }

    /// <summary>Gets the steps that can be made again. The last one goes first.</summary>
    public required IReadOnlyList<HistoryEntry> Redo { get; init; }

    /// <summary>Gets what is wrong with it.</summary>
    /// <remarks>
    /// Whoever asks first waits for it, about 20 ms with 200 nodes and 150 ms with 1,000. A window asks from
    /// another thread than its own.
    /// </remarks>
    public ValueList<Issue> Issues => _issues.Value;
}

/// <summary>Why the open project is another.</summary>
public enum ProjectChangeKind
{
    /// <summary>A project was opened, or a new one was begun.</summary>
    Opened,

    /// <summary>Somebody changed it.</summary>
    Edited,

    /// <summary>A step was taken back.</summary>
    Undone,

    /// <summary>A step was made again.</summary>
    Redone,

    /// <summary>It was saved. The project is the same.</summary>
    Saved,

    /// <summary>It was closed.</summary>
    Closed,
}

/// <summary>What changed.</summary>
/// <param name="kind">Why.</param>
/// <param name="before">What was open before.</param>
/// <param name="after">What is open now.</param>
/// <param name="step">The step that was made, or taken back.</param>
public sealed class ProjectChangedEventArgs(ProjectChangeKind kind, ProjectState? before, ProjectState? after, HistoryEntry? step) : EventArgs
{
    /// <summary>Gets why.</summary>
    public ProjectChangeKind Kind => kind;

    /// <summary>Gets what was open before.</summary>
    public ProjectState? Before => before;

    /// <summary>Gets what is open now.</summary>
    public ProjectState? After => after;

    /// <summary>Gets the step that was made, or taken back.</summary>
    public HistoryEntry? Step => step;
}

/// <summary>The project that is open.</summary>
public interface IProjectSession
{
    /// <summary>Tells of each change, one after the other and in their order.</summary>
    /// <remarks>
    /// It comes on the thread of somebody who made a change, not always the one it tells of, and with no lock
    /// held. By then the open project may have moved on: go by what the event brings.
    /// </remarks>
    event EventHandler<ProjectChangedEventArgs>? Changed;

    /// <summary>Gets the project, or nothing if none is open.</summary>
    ProjectState? Current { get; }

    /// <summary>Begins a project. What was open is closed, saved or not.</summary>
    /// <exception cref="ArgumentException">The name is none.</exception>
    ProjectState New(string name);

    /// <summary>Begins with something that is there already, such as a sample. It is another project, and saved nowhere yet.</summary>
    /// <param name="sample">What to begin with. Its identifier is not taken over.</param>
    /// <returns>The state of it.</returns>
    ProjectState New(SimulationProject sample);

    /// <summary>Opens a project. What was open stays open if this fails.</summary>
    /// <exception cref="ProjectFormatException">What is there cannot be read as a project.</exception>
    Task<ProjectState> OpenAsync(string location, CancellationToken cancellationToken = default);

    /// <summary>Saves the project as it is at this moment.</summary>
    /// <param name="location">Where, or nothing for where it was.</param>
    /// <param name="overwrite">Whether to go over what somebody else wrote there.</param>
    /// <param name="cancellationToken">Stops it. What was written by then stays written.</param>
    /// <exception cref="ProjectConflictException">Somebody else wrote there, and nothing was saved.</exception>
    /// <exception cref="InvalidOperationException">No project is open, or it never had a place.</exception>
    Task SaveAsync(string? location = null, bool overwrite = false, CancellationToken cancellationToken = default);

    /// <summary>Closes the project, saved or not.</summary>
    void Close();
}
