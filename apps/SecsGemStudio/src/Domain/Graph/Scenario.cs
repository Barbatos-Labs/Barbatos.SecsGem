// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Validation;

namespace Barbatos.SecsGemStudio.Domain.Graph;

/// <summary>What happens between a host and its machines, as a graph.</summary>
public sealed record Scenario
{
    /// <summary>Gets what names it.</summary>
    public required Id<Scenario> Id { get; init; }

    /// <summary>Gets what people call it.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the values it keeps while it runs.</summary>
    public ValueList<ScenarioVariable> Variables { get; init; } = [];

    /// <summary>Gets its nodes.</summary>
    public ValueList<Node> Nodes { get; init; } = [];

    /// <summary>Gets what joins them.</summary>
    public ValueList<Edge> Edges { get; init; } = [];

    /// <summary>Gets the groups.</summary>
    public ValueList<NodeGroup> Groups { get; init; } = [];

    /// <summary>Gets what somebody wrote beside its nodes.</summary>
    public ValueList<Note> Notes { get; init; } = [];

    /// <summary>Looks for a node.</summary>
    public Node? FindNode(Id<Node> id) => Nodes.Find(node => node.Id == id);

    /// <summary>Finds the machine that a node is about: the one that is joined to it goes before its own.</summary>
    public Id<Endpoint>? MachineOf(Node node)
        => Edges.Find(edge => edge.To == new PortRef(node.Id, NodeType.MachinePort)) is { } edge ? FindNode(edge.From.Node)?.Endpoint : node.Endpoint;

    /// <summary>Says why two ports cannot be joined.</summary>
    /// <returns>The reason, or nothing if they can be.</returns>
    /// <remarks>A window asks this while somebody is still drawing, so the answer is there before the button is up.</remarks>
    public Issue? WhyNotJoin(Edge edge, NodeCatalog catalog)
    {
        var where = new IssueLocation { Scenario = Id };

        if (FindNode(edge.From.Node) is not { } from)
        {
            return IssueKinds.NotFound.At(where, ("what", $"node {edge.From.Node}"));
        }

        if (FindNode(edge.To.Node) is not { } to)
        {
            return IssueKinds.NotFound.At(where, ("what", $"node {edge.To.Node}"));
        }

        if (from.Id == to.Id)
        {
            return IssueKinds.JoinedToItself.At(where with { Node = from.Id });
        }

        if (catalog.FindPort(from, edge.From.Port, PortDirection.Output) is not { } output)
        {
            return IssueKinds.NoSuchPort.At(where with { Node = from.Id, Member = edge.From.Port }, ("type", from.Type), ("port", edge.From.Port), ("direction", "output"));
        }

        if (catalog.FindPort(to, edge.To.Port, PortDirection.Input) is not { } input)
        {
            return IssueKinds.NoSuchPort.At(where with { Node = to.Id, Member = edge.To.Port }, ("type", to.Type), ("port", edge.To.Port), ("direction", "input"));
        }

        if (output.Kind != input.Kind)
        {
            return IssueKinds.KindsDiffer.At(where with { Node = to.Id, Member = input.Name }, ("from", output.Kind.ToString()), ("to", input.Kind.ToString()));
        }

        if (Edges.Find(existing => (!output.TakesMany && existing.From == edge.From) || (!input.TakesMany && existing.To == edge.To) || existing == edge) is { } taken)
        {
            return IssueKinds.PortTaken.At(where with { Node = to.Id, Member = input.Name }, ("edge", taken.ToString()));
        }

        return LeadsBack(edge, catalog) ? IssueKinds.GoesInACircle.At(where with { Node = to.Id, Member = input.Name }) : null;
    }

    /// <summary>Takes nodes out of their groups.</summary>
    /// <remarks>A group is where its nodes are. One that loses the last of them would be nowhere, and nobody could find it to throw it away.</remarks>
    /// <param name="nodes">The nodes.</param>
    /// <param name="butOf">A group that stays as it is, or null.</param>
    public Scenario Ungrouped(IReadOnlySet<Id<Node>> nodes, Id<NodeGroup>? butOf = null) => this with
    {
        Groups = Groups
            .RemoveAll(group => group.Id != butOf && group.Nodes.Count > 0 && group.Nodes.All(nodes.Contains))
            .Map(group => group.Id != butOf && group.Nodes.Any(nodes.Contains) ? group with { Nodes = group.Nodes.RemoveAll(nodes.Contains) } : group),
    };

    /// <summary>Takes nodes out, with the edges at them and their places in groups.</summary>
    public Scenario RemoveNodes(IReadOnlySet<Id<Node>> nodes) => Ungrouped(nodes) with
    {
        Nodes = Nodes.RemoveAll(node => nodes.Contains(node.Id)),
        Edges = Edges.RemoveAll(edge => nodes.Contains(edge.From.Node) || nodes.Contains(edge.To.Node)),

        // What somebody wrote about a node may be worth more than the node was.
        Notes = Notes.Map(note => note.Node is { } node && nodes.Contains(node) ? note with { Node = null } : note),
    };

    /// <summary>Puts a node in the place of the one with the same identifier.</summary>
    /// <remarks>
    /// The ports of some nodes come from their fields. An edge at a port that is no longer there goes with it,
    /// in the same step, so that taking the step back brings both back. What this Studio does not know stays
    /// as it is.
    /// </remarks>
    public Scenario ReplaceNode(Node node, NodeCatalog catalog)
    {
        var changed = this with { Nodes = Nodes.Map(existing => existing.Id == node.Id ? node : existing) };

        return catalog.Find(node.Type) is null ? changed : changed with
        {
            Edges = Edges.RemoveAll(edge =>
                (edge.From.Node == node.Id && catalog.FindPort(node, edge.From.Port, PortDirection.Output) is null)
                || (edge.To.Node == node.Id && catalog.FindPort(node, edge.To.Port, PortDirection.Input) is null)),
        };
    }

    /// <summary>
    /// Asks whether a value would have to be known to find itself. Through a step that is no circle: what comes
    /// out of a step is what it was when the step ran.
    /// </summary>
    private bool LeadsBack(Edge edge, NodeCatalog catalog)
    {
        var seen = new HashSet<Id<Node>>();
        var next = new Stack<Id<Node>>([edge.To.Node]);

        while (next.TryPop(out var id))
        {
            if (!seen.Add(id) || FindNode(id) is not { } node || catalog.Find(node.Type)?.PortsOf(node).Find(port => port.Kind == PortKind.Flow) is not null)
            {
                continue;
            }

            if (id == edge.From.Node)
            {
                return true;
            }

            foreach (var onward in Edges)
            {
                if (onward.From.Node == id)
                {
                    next.Push(onward.To.Node);
                }
            }
        }

        return false;
    }
}
