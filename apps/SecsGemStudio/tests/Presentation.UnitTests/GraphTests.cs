// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>What somebody does on the canvas, and what becomes of the project.</summary>
public sealed class GraphTests
{
    [Fact(Timeout = 15_000)]
    public Task TheCanvasShowsTheScenario() => Desk.SampleAsync(desk =>
    {
        Assert.Equal("Lot Start", desk.Scenario.Name);
        Assert.Equal(desk.Scenario.Nodes.Select(node => node.Id), desk.Graph.Nodes.Select(node => node.Id));
        Assert.Equal(desk.Scenario.Edges, desk.Graph.Edges.Select(edge => edge.Model));
        Assert.Equal(4, desk.Graph.Groups.Count);
        Assert.False(desk.Graph.IsNearlyEmpty);

        Assert.Equal("Send remote command", desk.Node("send").Title);
        Assert.Equal("ETCH-01", desk.Node("send").Machine);
        Assert.All(desk.Node("send").Inputs, port => Assert.Equal(port.Definition.Name == "in", port.IsConnected));
    });

    [Fact(Timeout = 15_000)]
    public Task AStepIsAddedAfterTheOneThatIsSelected() => Desk.SampleAsync(desk =>
    {
        var stop = desk.Node("stop");
        Select(desk, "stop");
        var added = desk.Graph.AddNext(desk.Type("check.log"))!;

        Assert.Equal("log", added.Id.Value);
        Assert.Contains(new Edge(new PortRef(stop.Id, "done"), new PortRef(added.Id, "in")), desk.Scenario.Edges);
        Assert.True(added.Location.X > stop.Location.X);
        Assert.Equal(stop.Location.Y, added.Location.Y);

        // It is the selected one now, so the next goes after it.
        Assert.Equal([added], desk.Graph.Nodes.Where(node => node.IsSelected));
        var next = desk.Graph.AddNext(desk.Type("check.pass"))!;
        Assert.Contains(new Edge(new PortRef(added.Id, "next"), new PortRef(next.Id, "in")), desk.Scenario.Edges);
    });

    [Fact(Timeout = 15_000)]
    public Task WithOneMachineThereIsNothingToAsk() => Desk.SampleAsync(desk =>
    {
        Assert.Equal("ETCH-01", desk.Graph.Add(desk.Type("host.are-you-there"), new CanvasPoint(0, 2000))!.Machine);

        desk.Tree.AddMachineCommand.Execute(null);
        Assert.Null(desk.Graph.Add(desk.Type("host.are-you-there"), new CanvasPoint(300, 2000))!.Model.Endpoint);
    });

    /// <summary>A flow output takes one line. Drawing another moves it, which is what somebody means by it.</summary>
    [Fact(Timeout = 15_000)]
    public Task ANewLineGoesInThePlaceOfTheOld() => Desk.SampleAsync(desk =>
    {
        var before = desk.Session.Current!.Revision;
        Draw(desk, Port(desk, "hello", "done"), Port(desk, "report", "in"));

        Assert.DoesNotContain(desk.Scenario.Edges, edge => edge.To == new PortRef(new("online"), "in"));
        Assert.Single(desk.Scenario.Edges, edge => edge.From == new PortRef(new("hello"), "done"));
        Assert.Equal(before + 1, desk.Session.Current!.Revision);

        // One line drawn is one step back.
        desk.Shell.UndoCommand.Execute(null);
        Assert.Contains(desk.Scenario.Edges, edge => edge.To == new PortRef(new("online"), "in"));
    });

    [Fact(Timeout = 15_000)]
    public Task ALineCanBeDrawnFromEitherEnd() => Desk.SampleAsync(desk =>
    {
        var log = desk.Graph.Add(desk.Type("check.log"), new CanvasPoint(0, 2000))!;
        Draw(desk, log.Inputs.Single(port => port.Definition.Name == "in"), Port(desk, "stop", "done"));
        Assert.Contains(new Edge(new PortRef(new("stop"), "done"), new PortRef(log.Id, "in")), desk.Scenario.Edges);
    });

    [Fact(Timeout = 15_000)]
    public Task WhatDoesNotGoTogetherIsSaidWhileTheLineIsDrawn() => Desk.SampleAsync(desk =>
    {
        var pending = desk.Graph.Pending;
        pending.Source = Port(desk, "ended", "message");

        pending.Over = Port(desk, "same-lot", "left");
        Assert.Equal("Message does not go into Value.", pending.Refusal);

        pending.Over = Port(desk, "send", "refused");
        Assert.Equal(desk.Texts["graph.two-outputs"], pending.Refusal);

        // The place is taken, and that is no reason: the line that has it goes.
        pending.Over = Port(desk, "body", "message");
        Assert.Null(pending.Refusal);

        var before = desk.Session.Current!.Revision;
        Draw(desk, Port(desk, "ended", "message"), Port(desk, "same-lot", "left"));
        Assert.Equal(before, desk.Session.Current!.Revision);
        Assert.Equal("Message does not go into Value.", desk.Notice.Text);
    });

    [Fact(Timeout = 15_000)]
    public Task ALineLetGoOnTheCanvasAsksForAStep() => Desk.SampleAsync(desk =>
    {
        var wanted = 0;
        desk.Graph.SearchWanted += (_, _) => wanted++;
        var from = Port(desk, "ended", "message");
        desk.Graph.EndLineCommand.Execute((from, (object?)null));

        Assert.Equal(1, wanted);

        // Only what takes a message, whatever else there is.
        Assert.Equal(["data.body", "message.reply"], desk.Graph.QuickSearch.Items.Select(item => item.Type.Key).Order(StringComparer.Ordinal));

        // What is chosen goes where the line was let go, and the line goes to it.
        var added = desk.Graph.Answer(desk.Type("message.reply"), new CanvasPoint(50, 900))!;
        Assert.Equal(new CanvasPoint(50, 900), added.Location);
        Assert.Contains(desk.Scenario.Edges, edge => edge.From == from.Reference && edge.To.Node == added.Id);
    });

    [Fact(Timeout = 15_000)]
    public Task ADragIsOneEdit() => Desk.SampleAsync(desk =>
    {
        var before = desk.Session.Current!.Revision;
        desk.Node("start").Location = new CanvasPoint(10, 20);
        desk.Node("connect").Location = new CanvasPoint(300, 20);
        Assert.Equal(before, desk.Session.Current!.Revision);

        desk.Graph.EndMove();
        Assert.Equal(before + 1, desk.Session.Current!.Revision);
        Assert.Equal(new CanvasPoint(10, 20), desk.Scenario.FindNode(new("start"))!.Position);

        desk.Shell.UndoCommand.Execute(null);
        Assert.Equal(new CanvasPoint(0, 0), desk.Node("start").Location);
    });

    /// <summary>An agent, or a second window one day, changes the project while somebody drags.</summary>
    [Fact(Timeout = 15_000)]
    public Task AnEditFromElsewhereLeavesTheSelection() => Desk.SampleAsync(desk =>
    {
        Select(desk, "send");
        var shown = desk.Node("send");
        var send = shown.Model;

        desk.Project.Apply("edit.comment", new Barbatos.SecsGemStudio.Editing.ChangeNode(desk.Scenario.Id, send with { Comment = "changed" }));

        Assert.Same(shown, desk.Node("send"));
        Assert.Equal("changed", shown.Comment);
        Assert.True(shown.IsSelected);
    });

    [Fact(Timeout = 15_000)]
    public Task ACopyKeepsItsLinesAndTakesNoName() => Desk.SampleAsync(desk =>
    {
        Select(desk, "alarm", "stop");
        desk.Graph.CopyCommand.Execute(null);
        desk.Graph.PasteCommand.Execute(null);

        var alarm = Pasted("host.on-alarm");
        var stop = Pasted("host.send-command");
        Assert.Contains(new Edge(new PortRef(alarm.Id, "next"), new PortRef(stop.Id, "in")), desk.Scenario.Edges);
        Assert.Equal(desk.Node("alarm").Model.Parameters, alarm.Model.Parameters);
        Assert.NotEqual(desk.Node("alarm").Location, alarm.Location);

        // The copies are selected, so that they can be dragged away or removed at once.
        var count = desk.Graph.Nodes.Count;
        desk.Graph.DeleteCommand.Execute(null);
        Assert.Equal(count - 2, desk.Graph.Nodes.Count);
        Assert.Contains(desk.Graph.Nodes, node => node.Id.Value == "alarm");

        NodeViewModel Pasted(string type) => desk.Graph.Nodes.Single(node => node.IsSelected && node.Model.Type == type);
    });

    [Fact(Timeout = 15_000)]
    public Task AFrameGoesAroundItsSteps() => Desk.SampleAsync(desk =>
    {
        desk.Node("alarm").Extent = desk.Node("stop").Extent = new CanvasPoint(200, 100);
        var frame = desk.Graph.Groups.Single(group => group.Title == "If there is an alarm");

        Assert.True(frame.Area.X < desk.Node("alarm").Location.X);
        Assert.True(frame.Area.Y < desk.Node("alarm").Location.Y);
        Assert.True(frame.Area.Right > desk.Node("stop").Location.X + 200);

        // It follows a step that is being dragged, before anybody lets go.
        var before = frame.Area.Width;
        desk.Node("stop").Location = new CanvasPoint(desk.Node("stop").Location.X + 100, desk.Node("stop").Location.Y);
        Assert.Equal(before + 100, frame.Area.Width);
    });

    [Fact(Timeout = 15_000)]
    public Task TheSearchKnowsNamesAndMessages() => Desk.SampleAsync(
        desk =>
        {
            desk.Palette.Search = "gui lenh";
            Assert.Contains("host.send-command", desk.Palette.Items.Select(item => item.Type.Key));

            desk.Palette.Search = "s2f41";
            Assert.Contains("host.send-command", desk.Palette.Items.Select(item => item.Type.Key));

            desk.Palette.Search = "không có gì như vậy";
            Assert.Empty(desk.Palette.Items);
        },
        "vi-VN");

    /// <summary>What the canvas shows of a run: which step it is at, and which way it went.</summary>
    [Fact(Timeout = 30_000)]
    public Task ARunIsSeenOnTheCanvas() => Desk.SampleAsync(async desk =>
    {
        desk.Run.StartCommand.Execute(null);
        await desk.PassAsync(() => desk.Node("ended").Activity == NodeActivity.Waiting);

        Assert.Equal(NodeActivity.Done, desk.Node("send").Activity);
        await desk.FinishAsync();

        Assert.Equal(NodeActivity.Done, desk.Node("passed").Activity);
        Assert.Equal(NodeActivity.None, desk.Node("refused").Activity);
        Assert.True(Edge("send.done").IsTaken);
        Assert.False(Edge("send.refused").IsTaken);

        // The next run begins with a clean canvas.
        desk.Run.StepCommand.Execute(null);
        await Desk.UntilAsync(() => desk.Node("passed").Activity == NodeActivity.None);
        desk.Run.StopCommand.Execute(null);
        await desk.FinishAsync();

        EdgeViewModel Edge(string from) => desk.Graph.Edges.Single(edge => $"{edge.Model.From.Node}.{edge.Model.From.Port}" == from);
    });

    private static void Select(Desk desk, params string[] nodes)
        => desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [.. nodes.Select(node => new Id<Node>(node))]));

    private static PortViewModel Port(Desk desk, string node, string port)
        => desk.Node(node) is var found ? found.Inputs.Concat(found.Outputs).Single(candidate => candidate.Definition.Name == port) : null!;

    private static void Draw(Desk desk, PortViewModel from, PortViewModel to) => desk.Graph.EndLineCommand.Execute(((object)from, (object)to));
}
