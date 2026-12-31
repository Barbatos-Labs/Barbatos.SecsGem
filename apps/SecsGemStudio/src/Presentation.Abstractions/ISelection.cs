// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;

namespace Barbatos.SecsGemStudio.Presentation;

/// <summary>What somebody has selected.</summary>
public abstract record Selected
{
    private protected Selected()
    {
    }
}

/// <summary>A machine or a host.</summary>
public sealed record SelectedEndpoint(Id<Endpoint> Endpoint) : Selected;

/// <summary>A link.</summary>
public sealed record SelectedLink(Id<Link> Link) : Selected;

/// <summary>A scenario.</summary>
public sealed record SelectedScenario(Id<Scenario> Scenario) : Selected;

/// <summary>Steps of a scenario.</summary>
public sealed record SelectedNodes(Id<Scenario> Scenario, ValueList<Id<Node>> Nodes) : Selected
{
    /// <summary>Gets the notes that are selected with them, or alone.</summary>
    public ValueList<Id<Note>> Notes { get; init; } = [];
}

/// <summary>A frame around some steps of a scenario.</summary>
public sealed record SelectedGroup(Id<Scenario> Scenario, Id<NodeGroup> Group) : Selected;

/// <summary>A line between two steps of a scenario.</summary>
public sealed record SelectedEdge(Id<Scenario> Scenario, Edge Edge) : Selected;

/// <summary>A line of the trace, with the step that it came from and the link that it went over.</summary>
public sealed record SelectedEvent(long Sequence, Id<Scenario>? Scenario, Id<Node>? Node, Id<Link>? Link) : Selected;

/// <summary>What is selected, wherever it was. Every part of the window shows the same.</summary>
public interface ISelection
{
    /// <summary>Occurs when something else is selected.</summary>
    event EventHandler? Changed;

    /// <summary>Gets what it is, or null.</summary>
    Selected? Current { get; }

    /// <summary>Selects something else.</summary>
    void Select(Selected? selected);
}
