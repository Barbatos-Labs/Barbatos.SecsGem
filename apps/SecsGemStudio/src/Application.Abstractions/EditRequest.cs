// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Validation;

namespace Barbatos.SecsGemStudio.Editing;

/// <summary>Whose change it is.</summary>
/// <param name="IsAgent">Whether an agent made it, and not somebody at the window.</param>
/// <param name="Name">What the agent calls itself.</param>
public sealed record EditOrigin(bool IsAgent, string Name)
{
    /// <summary>Gets whoever sits at the window.</summary>
    public static EditOrigin User { get; } = new(IsAgent: false, string.Empty);

    /// <summary>Makes the origin of what an agent changes.</summary>
    public static EditOrigin Agent(string name) => new(IsAgent: true, name);
}

/// <summary>Some changes that belong together: all of them are made, or none, and one step takes them back.</summary>
/// <param name="Edits">The changes, each made to what the one before left.</param>
public sealed record EditRequest(ValueList<ProjectEdit> Edits)
{
    /// <summary>Gets what the history calls it, or nothing for the window to find words.</summary>
    public string? Label { get; init; }

    /// <summary>Gets whose it is.</summary>
    public EditOrigin Origin { get; init; } = EditOrigin.User;

    /// <summary>Gets the revision it was made for, or nothing if it holds for any.</summary>
    /// <remarks>An agent has to say it, because the project may have changed while the agent was thinking.</remarks>
    public long? BaseRevision { get; init; }

    /// <summary>Gets the customer whose project the changes were made in, or nothing for that of all.</summary>
    /// <remarks>
    /// They are then changes to <see cref="ProjectState.For">what that customer has</see>. What can be different
    /// for one is: numbers, names of commands, model and version, who talks for a machine, what a link is set up
    /// with, the fields of a step and whether it is passed over. All the rest is changed for everybody.
    /// </remarks>
    public Id<CustomerProfile>? Customer { get; init; }

    /// <summary>Gets a value indicating whether to say what would come of it and leave the project alone.</summary>
    public bool IsDryRun { get; init; }
}

/// <summary>What became of a request.</summary>
public enum EditOutcome
{
    /// <summary>It was made.</summary>
    Applied,

    /// <summary>The project was like that already.</summary>
    Unchanged,

    /// <summary>It was not made, and nothing of it was.</summary>
    Refused,

    /// <summary>It would have been made.</summary>
    WouldApply,
}

/// <summary>What became of a request, and why.</summary>
public sealed record EditResult
{
    /// <summary>Gets what became of it.</summary>
    public required EditOutcome Outcome { get; init; }

    /// <summary>Gets the revision the project is at now.</summary>
    public required long Revision { get; init; }

    /// <summary>Gets why it was refused.</summary>
    public Issue? Refusal { get; init; }

    /// <summary>Gets which of the changes was refused, counted from zero.</summary>
    public int? RefusedEdit { get; init; }

    /// <summary>Gets the project as it is now, or as it would be.</summary>
    /// <remarks>Of a request that was refused it is the project as it was, and nothing if none is open.</remarks>
    public SimulationProject? Project { get; init; }
}

/// <summary>The one way in which a project is changed.</summary>
/// <remarks>
/// Any thread may call. The requests are made one after the other, and who is told of them is told in
/// that order.
/// </remarks>
public interface IProjectCommandBus
{
    /// <summary>Makes some changes, or says why not.</summary>
    EditResult Apply(EditRequest request);

    /// <summary>Takes the last step back.</summary>
    EditResult Undo();

    /// <summary>Makes the step again that was taken back last.</summary>
    EditResult Redo();
}
