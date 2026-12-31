// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>A scenario as whoever goes through it needs it: what leads where, without looking for it.</summary>
internal sealed class ScenarioMap
{
    private readonly NodeCatalog _catalog;
    private readonly bool _isDrawn;
    private readonly Dictionary<Id<Node>, Node> _nodes;
    private readonly Dictionary<PortRef, Edge> _outOf = [];
    private readonly Dictionary<PortRef, Edge> _into = [];
    private readonly ILookup<Id<Node>, Id<Node>> _before;
    private readonly ConcurrentDictionary<(Id<Node> Target, Id<Node>? Without), HashSet<Id<Node>>> _reaching = [];

    /// <param name="scenario">The scenario.</param>
    /// <param name="catalog">The types of nodes.</param>
    /// <param name="isDrawn">Whether somebody can find its nodes in the project. What is done by hand is no step of it.</param>
    public ScenarioMap(Scenario scenario, NodeCatalog catalog, bool isDrawn = true)
    {
        (_catalog, _isDrawn) = (catalog, isDrawn);
        _nodes = scenario.Nodes.DistinctBy(node => node.Id).ToDictionary(node => node.Id);
        Scenario = scenario;

        // A port that takes one edge has the first of them. A project that a merge left with two is refused
        // before it gets here.
        foreach (var edge in scenario.Edges)
        {
            _outOf.TryAdd(edge.From, edge);
            _into.TryAdd(edge.To, edge);
        }

        _before = scenario.Edges.Where(IsFlow).ToLookup(edge => edge.To.Node, edge => edge.From.Node);
    }

    public Scenario Scenario { get; }

    public Node Find(Id<Node> id)
        => _nodes.GetValueOrDefault(id) ?? throw new NodeFailedException(IssueKinds.NotFound.At(new IssueLocation { Scenario = Scenario.Id }, ("what", $"node {id}")));

    public NodeType TypeOf(Node node)
        => _catalog.Find(node.Type) is { } type && node.TypeVersion >= 1 && node.TypeVersion <= type.Version
            ? type
            : throw new NodeFailedException(IssueKinds.UnknownType.At(Where(node), ("type", node.Type), ("version", node.TypeVersion.Invariant())));

    public IssueLocation Where(Node node) => _isDrawn ? new() { Scenario = Scenario.Id, Node = node.Id } : new() { Endpoint = node.Endpoint };

    /// <summary>Gets the node that an output leads to.</summary>
    public Id<Node>? After(Node node, string port) => _outOf.GetValueOrDefault(new PortRef(node.Id, port))?.To.Node;

    /// <summary>Gets the output that an input comes from.</summary>
    public PortRef? Source(Node node, string port) => _into.GetValueOrDefault(new PortRef(node.Id, port))?.From;

    /// <summary>Asks whether an output that has a value is joined to a node of a kind.</summary>
    public bool Feeds(Node node, string port, string type)
        => Scenario.Edges.Any(edge => edge.From.Node == node.Id && edge.From.Port == port && _nodes.GetValueOrDefault(edge.To.Node) is { IsDisabled: false } next && next.Type == type);

    /// <summary>Asks whether a way at one node can still come to another.</summary>
    /// <param name="from">Where the way is.</param>
    /// <param name="to">The other.</param>
    /// <param name="without">A node that ways do not go through, because they end there.</param>
    public bool Reaches(Id<Node> from, Id<Node> to, Id<Node>? without) => _reaching.GetOrAdd((to, without), Reaching).Contains(from);

    private HashSet<Id<Node>> Reaching((Id<Node> Target, Id<Node>? Without) key)
    {
        var found = new HashSet<Id<Node>> { key.Target };
        var next = new Stack<Id<Node>>(found);

        while (next.TryPop(out var id))
        {
            foreach (var before in _before[id])
            {
                if (before != key.Without && found.Add(before))
                {
                    next.Push(before);
                }
            }
        }

        return found;
    }

    private bool IsFlow(Edge edge)
        => _nodes.GetValueOrDefault(edge.To.Node) is { } node && _catalog.FindPort(node, edge.To.Port, PortDirection.Input) is { Kind: PortKind.Flow };
}
