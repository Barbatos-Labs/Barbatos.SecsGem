// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Presentation.Graph;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>What keys do in the drawing, and what one move of the mouse does to several things.</summary>
public sealed class KeyTests
{
    [Fact(Timeout = 15_000)]
    public Task AnArrowMovesWhatIsSelected() => Desk.SampleAsync(desk =>
    {
        Assert.False(desk.Graph.Nudge(10, 0));
        desk.Graph.EndNudge();
        Assert.False(desk.Shell.UndoCommand.CanExecute(null));

        Select(desk, "hello", "online");
        var (hello, online, connect) = (desk.Node("hello").Location, desk.Node("online").Location, desk.Node("connect").Location);

        // However long somebody holds it, it is one change.
        Assert.True(desk.Graph.Nudge(10, 0));
        Assert.True(desk.Graph.Nudge(10, 0));
        Assert.True(desk.Graph.Nudge(0, -50));
        Assert.Equal(new CanvasPoint(hello.X + 20, hello.Y - 50), desk.Node("hello").Location);
        Assert.Equal(hello, desk.Scenario.FindNode(new("hello"))!.Position);
        desk.Graph.EndNudge();
        Assert.Equal(new CanvasPoint(hello.X + 20, hello.Y - 50), desk.Scenario.FindNode(new("hello"))!.Position);
        Assert.Equal(new CanvasPoint(online.X + 20, online.Y - 50), desk.Scenario.FindNode(new("online"))!.Position);
        Assert.Equal(connect, desk.Node("connect").Location);
        desk.Graph.EndNudge();

        // The next one begins from there.
        desk.Graph.Nudge(10, 0);
        desk.Graph.EndNudge();
        Assert.Equal(new CanvasPoint(hello.X + 30, hello.Y - 50), desk.Node("hello").Location);
        desk.Shell.UndoCommand.Execute(null);
        desk.Shell.UndoCommand.Execute(null);
        Assert.Equal((hello, false), (desk.Node("hello").Location, desk.Shell.UndoCommand.CanExecute(null)));
        return Task.CompletedTask;
    });

    [Fact(Timeout = 15_000)]
    public Task AFrameMovesWithAllThatIsInIt() => Desk.SampleAsync(desk =>
    {
        var frame = desk.Graph.Groups[0];
        var places = frame.Nodes.ToDictionary(node => node.Id, node => node.Location);
        desk.Graph.Select(frame);
        desk.Graph.Nudge(0, 10);
        desk.Graph.Nudge(0, 10);
        desk.Graph.EndNudge();
        Assert.All(places, place => Assert.Equal(new CanvasPoint(place.Value.X, place.Value.Y + 20), desk.Scenario.FindNode(place.Key)!.Position));
        desk.Shell.UndoCommand.Execute(null);
        Assert.All(places, place => Assert.Equal(place.Value, desk.Node(place.Key.Value).Location));
        return Task.CompletedTask;
    });

    [Fact(Timeout = 15_000)]
    public Task WithCtrlAnArrowGoesToTheStepBesideIt() => Desk.EmptyAsync(async desk =>
    {
        await desk.Shell.NewCommand.ExecuteAsync(null);

        // Beside the one where it begins: two in a row, one below, and one far to the right that is much lower.
        foreach (var (x, y) in new[] { (300, 20), (600, 0), (20, 200), (320, 900) })
        {
            desk.Graph.Add(desk.Type("check.log"), new CanvasPoint(x, y), parameters: [new Field("text", $"{x}")]);
        }

        desk.Selection.Select(null);
        desk.Graph.Go(1, 0);
        var first = Selected(desk);
        Assert.Equal(desk.Graph.Nodes.Min(node => node.Location.X), first.X);

        Select(desk, "start");
        Assert.Equal((300, 20), Go(1, 0));
        Assert.Equal((600, 0), Go(1, 0));
        Assert.Equal((600, 0), Go(1, 0));
        Assert.Equal((300, 20), Go(-1, 0));
        Assert.Equal((0, 0), Go(-1, 0));
        Assert.Equal((20, 200), Go(0, 1));
        Assert.Equal((320, 900), Go(0, 1));

        // What is far above and only a little to the right is not beside it.
        Assert.Equal((320, 900), Go(1, 0));

        // Straight above is one that is farther.
        Assert.Equal((300, 20), Go(0, -1));

        (double, double) Go(int x, int y)
        {
            desk.Graph.Go(x, y);
            return Selected(desk);
        }
    });

    [Fact(Timeout = 15_000)]
    public Task WhatIsFoldedUpIsNoStepBeside() => Desk.SampleAsync(desk =>
    {
        var frame = desk.Graph.Groups[0];
        frame.IsCollapsed = true;
        var hidden = desk.Graph.Nodes.Where(node => node.IsHidden).ToHashSet();
        Assert.NotEmpty(hidden);
        desk.Selection.Select(null);

        foreach (var (x, y) in Enumerable.Repeat(new[] { (-1, 0), (0, -1), (1, 0), (0, 1), (1, 0) }, 8).SelectMany(way => way))
        {
            desk.Graph.Go(x, y);
            Assert.DoesNotContain(Assert.Single(desk.Graph.Nodes, node => node.IsSelected), hidden);
        }

        return Task.CompletedTask;
    });

    [Fact(Timeout = 15_000)]
    public Task TheNextScenarioIsOneKeyAway() => Desk.SampleAsync(desk =>
    {
        var first = desk.Scenario.Id;
        Assert.False(desk.Graph.HasSeveral);
        desk.Graph.NextScenarioCommand.Execute(null);
        Assert.Equal(first, desk.Scenario.Id);

        desk.Tree.AddScenarioCommand.Execute(null);
        var second = desk.Scenario.Id;
        desk.Tree.AddScenarioCommand.Execute(null);
        var third = desk.Scenario.Id;

        desk.Graph.NextScenarioCommand.Execute(null);
        Assert.Equal((first, new SelectedScenario(first)), (desk.Scenario.Id, desk.Selection.Current));
        desk.Graph.NextScenarioCommand.Execute(null);
        Assert.Equal(second, desk.Scenario.Id);
        desk.Graph.ScenarioBeforeCommand.Execute(null);
        desk.Graph.ScenarioBeforeCommand.Execute(null);
        Assert.Equal(third, desk.Scenario.Id);
        return Task.CompletedTask;
    });

    [Fact(Timeout = 15_000)]
    public Task LinesThatAreCutTogetherComeBackTogether() => Desk.SampleAsync(desk =>
    {
        var before = desk.Graph.Edges.Count;
        var lines = desk.Graph.Edges.Take(3).ToList();
        desk.Graph.BeginCutCommand.Execute(null);
        lines.ForEach(line => desk.Graph.RemoveEdgeCommand.Execute(line));
        Assert.Equal(before, desk.Graph.Edges.Count);
        desk.Graph.EndCutCommand.Execute(null);
        Assert.Equal(before - 3, desk.Graph.Edges.Count);
        desk.Shell.UndoCommand.Execute(null);
        Assert.Equal((before, false), (desk.Graph.Edges.Count, desk.Shell.UndoCommand.CanExecute(null)));

        // A knife that goes through nothing changes nothing, and one line alone goes as before.
        desk.Graph.BeginCutCommand.Execute(null);
        desk.Graph.EndCutCommand.Execute(null);
        Assert.False(desk.Shell.UndoCommand.CanExecute(null));
        desk.Graph.RemoveEdgeCommand.Execute(desk.Graph.Edges[0]);
        Assert.Equal(before - 1, desk.Graph.Edges.Count);
        return Task.CompletedTask;
    });

    [Fact(Timeout = 15_000)]
    public Task WhatIsBehindMakesRoom() => Desk.SampleAsync(desk =>
    {
        // Of a frame that is folded up some steps are behind the line, and nobody sees which.
        var frame = desk.Graph.Groups.First(frame => frame.Nodes.Count > 1);
        frame.IsCollapsed = true;
        var (inside, outside) = (frame.Nodes[0], desk.Graph.Nodes.First(node => node.Frame is not null && node.Frame != frame));
        var (kept, from) = (inside.Location, outside.Location);
        inside.Location = new CanvasPoint(kept.X + 100, kept.Y);
        outside.Location = new CanvasPoint(from.X + 100, from.Y);
        desk.Graph.EndPush();
        Assert.Equal((kept, new CanvasPoint(from.X + 100, from.Y)), (desk.Scenario.FindNode(inside.Id)!.Position, desk.Scenario.FindNode(outside.Id)!.Position));
        Assert.Equal(kept, inside.Location);
        Assert.Contains("make room", desk.Shell.UndoText, StringComparison.Ordinal);

        // All of it goes along.
        foreach (var node in frame.Nodes)
        {
            node.Location = new CanvasPoint(node.Location.X + 100, node.Location.Y);
        }

        desk.Graph.EndPush();
        Assert.Equal(kept.X + 100, desk.Scenario.FindNode(inside.Id)!.Position.X);
        return Task.CompletedTask;
    });

    [Fact(Timeout = 15_000)]
    public Task ANoteAndAStepGoWhereThereIsRoom() => Desk.SampleAsync(desk =>
    {
        desk.Selection.Select(null);
        var bottom = desk.Graph.Nodes.Max(node => node.Area.Bottom);
        desk.Graph.NoteNextCommand.Execute(null);
        var note = desk.Graph.Notes.Single(note => note.IsWriting);
        Assert.Null(note.Step);
        Assert.True(note.Location.Y > bottom);

        Select(desk, "hello");
        desk.Graph.NoteNextCommand.Execute(null);
        Assert.Contains(desk.Graph.Notes, note => note.IsWriting && note.Step == desk.Node("hello"));

        // Behind the step that is selected, and otherwise below everything.
        CanvasPoint? asked = null;
        desk.Graph.SearchWanted += (_, e) => asked = e.At;
        Select(desk, "hello");
        desk.Graph.AskNextCommand.Execute(null);
        Assert.Equal(desk.Node("hello").Location, asked);
        desk.Selection.Select(null);
        desk.Graph.AskNextCommand.Execute(null);
        Assert.True(asked!.Value.Y > bottom);
        return Task.CompletedTask;
    });

    private static void Select(Desk desk, params string[] steps) => desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [.. steps.Select(step => new Id<Node>(step))]));

    private static (double X, double Y) Selected(Desk desk)
    {
        var at = Assert.Single(desk.Graph.Nodes, node => node.IsSelected).Location;
        return (at.X, at.Y);
    }
}
