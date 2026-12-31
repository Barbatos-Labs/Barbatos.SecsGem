// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;

namespace Barbatos.SecsGemStudio.Mcp;

/// <summary>Finds places on the canvas for nodes that an agent has made. It does not see the canvas, so it is not asked.</summary>
internal static class ScenarioLayout
{
    private const double Column = 290;
    private const double Row = 250;
    private const double Between = 90;
    private const double Gap = 20;

    /// <summary>Gives them places: from left to right as they follow each other, and what has nothing to do with them below.</summary>
    /// <param name="scenario">The scenario with the new nodes.</param>
    /// <param name="unplaced">The new ones. All others stay where they are.</param>
    public static IReadOnlyDictionary<Id<Node>, CanvasPoint> Place(Scenario scenario, IReadOnlySet<Id<Node>> unplaced)
    {
        var places = new Dictionary<Id<Node>, CanvasPoint>();
        var nodes = scenario.Nodes.Select(node => node.Id).Where(unplaced.Contains).ToList();
        var follows = scenario.Edges
            .Where(edge => unplaced.Contains(edge.From.Node) && unplaced.Contains(edge.To.Node))
            .ToLookup(edge => edge.From.Node, edge => edge.To.Node);
        var depths = Depths(nodes, follows);

        // Under what is there already.
        var others = scenario.Nodes.Where(node => !unplaced.Contains(node.Id)).ToList();
        var top = others.Count == 0 ? 0 : others.Max(node => node.Position.Y) + Row + Between;
        var left = others.Count == 0 ? 0 : others.Min(node => node.Position.X);

        foreach (var part in Parts(nodes, follows))
        {
            var taken = new HashSet<(int Column, int Row)>();

            foreach (var node in part.OrderBy(node => depths[node]))
            {
                // In the row of what it comes after, if nobody is there.
                var before = part.Find(other => places.ContainsKey(other) && follows[other].Contains(node));
                var row = places.TryGetValue(before, out var place) ? (int)Math.Round((place.Y - top) / Row) : 0;

                while (!taken.Add((depths[node], row)))
                {
                    row++;
                }

                places[node] = new CanvasPoint(left + (depths[node] * Column), top + (row * Row));
            }

            top += ((taken.Max(cell => cell.Row) + 1) * Row) + Between;
        }

        return places;
    }

    /// <summary>Gives notes places: one about a node over it, and all others in a row over everything.</summary>
    /// <param name="scenario">The scenario with the new notes, and with all nodes where they stay.</param>
    /// <param name="unplaced">The new ones. All others stay where they are.</param>
    public static IEnumerable<Note> Place(Scenario scenario, IReadOnlySet<Id<Note>> unplaced)
    {
        var placed = scenario.Notes.Where(note => !unplaced.Contains(note.Id)).ToList();
        var top = scenario.Nodes.Select(node => node.Position.Y).DefaultIfEmpty(0).Min() - Between;
        var left = scenario.Nodes.Select(node => node.Position.X).DefaultIfEmpty(0).Min();

        foreach (var note in scenario.Notes.Where(note => unplaced.Contains(note.Id)))
        {
            var (x, y) = note.Node is { } about && scenario.FindNode(about) is { } node ? (node.Position.X, node.Position.Y - Gap - note.Height) : (left, top - note.Height);

            // To the right of whichever is there already.
            while (placed.Find(other => x < other.Position.X + other.Width && other.Position.X < x + note.Width && y < other.Position.Y + other.Height && other.Position.Y < y + note.Height) is { } taken)
            {
                x = taken.Position.X + taken.Width + Gap;
            }

            var there = note with { Position = new CanvasPoint(x, y) };
            placed.Add(there);
            yield return there;
        }
    }

    /// <summary>Counts how many steps there are at most before each. A way back does not count.</summary>
    private static Dictionary<Id<Node>, int> Depths(List<Id<Node>> nodes, ILookup<Id<Node>, Id<Node>> follows)
    {
        var depths = nodes.ToDictionary(node => node, _ => 0);
        var order = new List<Id<Node>>();
        var seen = new HashSet<Id<Node>>();
        nodes.ForEach(Visit);

        // Backwards it is the order in which they follow each other. What is before its own source there leads back.
        order.Reverse();
        var at = order.Index().ToDictionary(node => node.Item, node => node.Index);

        foreach (var node in order)
        {
            foreach (var next in follows[node].Where(next => at[next] > at[node]))
            {
                depths[next] = Math.Max(depths[next], depths[node] + 1);
            }
        }

        return depths;

        void Visit(Id<Node> first)
        {
            // Not by calling itself: a scenario may have thousands of steps in a line.
            var open = new Stack<(Id<Node> Node, bool IsDone)>([(first, false)]);

            while (open.TryPop(out var next))
            {
                if (next.IsDone)
                {
                    order.Add(next.Node);
                }
                else if (seen.Add(next.Node))
                {
                    open.Push((next.Node, true));

                    foreach (var after in follows[next.Node])
                    {
                        open.Push((after, false));
                    }
                }
            }
        }
    }

    /// <summary>Puts those together that have to do with each other.</summary>
    private static IEnumerable<List<Id<Node>>> Parts(List<Id<Node>> nodes, ILookup<Id<Node>, Id<Node>> follows)
    {
        var joined = nodes.ToDictionary(node => node, _ => new List<Id<Node>>());

        foreach (var from in nodes)
        {
            foreach (var to in follows[from])
            {
                joined[from].Add(to);
                joined[to].Add(from);
            }
        }

        var seen = new HashSet<Id<Node>>();

        foreach (var first in nodes)
        {
            var part = new HashSet<Id<Node>>();
            var open = new Stack<Id<Node>>([first]);

            while (open.TryPop(out var node))
            {
                if (seen.Add(node))
                {
                    part.Add(node);
                    joined[node].ForEach(open.Push);
                }
            }

            if (part.Count > 0)
            {
                yield return nodes.FindAll(part.Contains);
            }
        }
    }
}
