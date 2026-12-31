// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Floor;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Machines;
using Barbatos.SecsGemStudio.Presentation.Menus;
using Barbatos.SecsGemStudio.Presentation.Projects;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Running;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>What there is to choose from when somebody clicks with the button on the right, and what becomes of it.</summary>
public sealed class MenuTests
{
    private static readonly Id<Endpoint> Etcher = new("etch-01");
    private static readonly CanvasPoint Here = new(200, 1500);

    [Fact(Timeout = 15_000)]
    public Task TheMenuOfAStepIsAboutThatStep() => Desk.SampleAsync(desk =>
    {
        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [new("start"), new("connect")]));
        var menu = desk.On(desk.Node("report"));

        // It was not one of those that are selected, so it is alone now.
        Assert.Equal(new SelectedNodes(desk.Scenario.Id, [new("report")]), desk.Selection.Current);
        Assert.Equal(
            [
                "Do it now", "-", "Add a step after it…", "Write a note about it", "-", "Run to here", "Breakpoint", "-", "About the machine", "Pass it over", "-",
                "Duplicate", "Copy", "Take it out of the frame", "Select all that comes after it", "-", "Delete, and close the gap", "Delete",
            ],
            Titles(menu));

        // Nothing runs, and the line says that instead of missing.
        Assert.Equal((false, "only while a scenario runs"), (menu[0].IsEnabled, menu[0].Detail));
        Assert.Equal([("ETCH-01", true)], menu.Single(entry => entry.Title == "About the machine").Children.Select(machine => (machine.Title, machine.IsChecked)));

        Do(menu, "Pass it over");
        Assert.True(desk.Node("report").IsDisabled);
        menu = desk.On(desk.Node("report"));
        Assert.True(menu.Single(entry => entry.Title == "Pass it over").IsChecked);
        Do(menu, "Pass it over");
        Assert.False(desk.Node("report").IsDisabled);

        // Another machine for it is chosen here, as long as no line says which one it is.
        desk.Tree.AddMachineCommand.Execute(null);
        var other = desk.Project.Project!.Endpoints[^1];
        Do(desk.On(desk.Node("report")), "About the machine", other.Name);
        Assert.Equal(other.Id, desk.Scenario.FindNode(new("report"))!.Endpoint);
        desk.Graph.Add(desk.Type("data.endpoint"), new CanvasPoint(0, 2000));
        desk.Project.Apply("edit.connect", new Connect(desk.Scenario.Id, new Edge(new(desk.Scenario.Nodes[^1].Id, "machine"), new(new("report"), "machine"))));
        Assert.DoesNotContain("About the machine", Titles(desk.On(desk.Node("report"))));
        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [new("report"), new("send")]));
        Do(desk.On(desk.Node("send")), "About the machine", other.Name);
        Do(desk.On(desk.Node("send")), "About the machine", "ETCH-01");
        Assert.Equal((Etcher, other.Id), (desk.Scenario.FindNode(new("send"))!.Endpoint, desk.Scenario.FindNode(new("report"))!.Endpoint));

        // A step that ends its way has nothing after it, and one that begins it nothing that could be joined.
        Assert.DoesNotContain("Add a step after it…", Titles(desk.On(desk.Node("passed"))));
        Assert.DoesNotContain("Delete, and close the gap", Titles(desk.On(desk.Node("start"))));
        Assert.DoesNotContain("About the machine", Titles(desk.On(desk.Node("start"))));
        Assert.DoesNotContain("Do it now", Titles(desk.On(desk.Node("start"))));
    });

    [Fact(Timeout = 15_000)]
    public Task AStepComesAfterTheOneThatWasClickedOn() => Desk.SampleAsync(desk =>
    {
        CanvasPoint? at = null;
        desk.Graph.SearchWanted += (_, e) => at = e.At;
        Do(desk.On(desk.Node("etch")), "Add a step after it…");

        // Only what a line goes through, because there is a step behind it that the way goes on to.
        Assert.Equal(desk.Node("etch").Location, at);
        Assert.Contains("flow.delay", desk.Graph.QuickSearch.Items.Select(item => item.Type.Key));
        Assert.DoesNotContain("check.pass", desk.Graph.QuickSearch.Items.Select(item => item.Type.Key));

        var added = desk.Graph.Answer(desk.Type("check.log"), default)!;
        Assert.Equal((Next(desk, "etch"), Next(desk, added.Id.Value)), (added.Id.Value, "say-ended"));

        // Where nothing comes after it, a way may end as well.
        Do(desk.On(desk.Node("say-ended")), "Add a step after it…");
        Assert.Contains("check.pass", desk.Graph.QuickSearch.Items.Select(item => item.Type.Key));

        // The search that the key opens asks for anything again.
        desk.Graph.Ask();
        Assert.Null(at);
        Assert.Equal(Here, desk.Graph.Answer(desk.Type("check.log"), Here)!.Location);
    });

    [Fact(Timeout = 15_000)]
    public Task TheGapThatAStepLeavesIsClosed() => Desk.SampleAsync(desk =>
    {
        var before = desk.Scenario;
        Do(desk.On(desk.Node("report")), "Delete, and close the gap");
        Assert.Equal("link-events", Next(desk, "online"));
        Assert.Null(desk.Scenario.FindNode(new("report")));

        // Two that follow each other leave one gap, and it takes one step to have them back.
        desk.Shell.UndoCommand.Execute(null);
        Assert.Equal(before, desk.Scenario);
        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [new("report"), new("link-events")]));
        Do(desk.On(desk.Node("report")), "Delete, and close the gap");
        Assert.Equal("enable", Next(desk, "online"));
        desk.Shell.UndoCommand.Execute(null);
        Assert.Equal(before, desk.Scenario);

        // Only the way goes on. What a step gave to others is gone with it.
        Do(desk.On(desk.Node("same-lot")), "Delete, and close the gap");
        Assert.Contains(desk.Scenario.Edges, edge => $"{edge.From}" == "ended.received" && $"{edge.To}" == "passed.in");
        Assert.DoesNotContain(desk.Scenario.Edges, edge => edge.From.Node.Value == "reported-lot");
    });

    [Fact(Timeout = 15_000)]
    public Task ACopyLiesBelowAndCoversNothing() => Desk.SampleAsync(desk =>
    {
        desk.Graph.AddNote(default, desk.Node("commanded"))!.EndWriting(isKept: false);
        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [new("commanded"), new("warm-up")]) { Notes = [new("note")] });
        Do(desk.On(desk.Node("warm-up")), "Duplicate");

        var copies = desk.Scenario.Nodes.Where(node => desk.Node(node.Id.Value).IsSelected).ToList();
        Assert.Equal(["equipment.on-command", "flow.delay"], copies.Select(copy => copy.Type).Order());
        Assert.Equal(copies[1].Id.Value, Next(desk, copies[0].Id.Value));
        Assert.Equal(copies[0].Id, desk.Scenario.Notes[^1].Node);

        var areas = desk.Graph.Items.Select(item => item.Area).ToList();
        Assert.DoesNotContain(areas, area => areas.Any(other => other != area && other.AwayFrom(area) == 0));
        Assert.Equal(desk.Node("commanded").Location.X, copies[0].Position.X);
    });

    [Fact(Timeout = 15_000)]
    public Task AFrameHasAMenuOfItsOwn() => Desk.SampleAsync(desk =>
    {
        var frame = desk.Graph.Groups.Single(frame => frame.Id.Value == "alarm");
        var menu = desk.On(frame);
        Assert.Equal(new SelectedGroup(desk.Scenario.Id, frame.Id), desk.Selection.Current);
        Assert.Equal(
            ["Rename", "Colour", "Fold it up", "-", "Select what is in it", "Duplicate", "Copy", "-", "Take the frame away, and leave the steps", "Delete it with its steps"],
            Titles(menu));

        Do(menu, "Colour", "Green");
        Assert.Equal(CanvasColour.Green, frame.Colour);
        Assert.Equal(["Green"], Children(desk.On(frame), "Colour").Where(colour => colour.IsChecked).Select(colour => colour.Title));

        Do(desk.On(frame), "Fold it up");
        Assert.Contains("Open it", Titles(desk.On(frame)));
        Do(desk.On(frame), "Open it");

        Do(desk.On(frame), "Select what is in it");
        Assert.Equal(["alarm", "stop"], desk.Graph.Nodes.Where(node => node.IsSelected).Select(node => node.Id.Value));

        // A copy of the frame has copies of its steps in it.
        Do(desk.On(frame), "Duplicate");
        Assert.Equal((5, 2), (desk.Scenario.Groups.Count, desk.Scenario.Groups[^1].Nodes.Count));
        desk.Shell.UndoCommand.Execute(null);

        var steps = desk.Scenario.Nodes.Count;
        Do(desk.On(frame), "Delete it with its steps");
        Assert.Equal((steps - 2, 3), (desk.Scenario.Nodes.Count, desk.Scenario.Groups.Count));
        desk.Shell.UndoCommand.Execute(null);
        Assert.Equal((steps, 4), (desk.Scenario.Nodes.Count, desk.Scenario.Groups.Count));
    });

    [Fact(Timeout = 15_000)]
    public Task AStepLeavesItsFrame() => Desk.SampleAsync(desk =>
    {
        Do(desk.On(desk.Node("alarm")), "Take it out of the frame");
        Assert.Equal(["stop"], Frame("alarm")!.Nodes.Select(node => node.Value));

        // With the last one the frame goes, because it would be nowhere.
        Do(desk.On(desk.Node("stop")), "Take it out of the frame");
        Assert.Null(Frame("alarm"));
        Assert.Contains("Put a frame around", Titles(desk.On(desk.Node("stop"))));

        NodeGroup? Frame(string id) => desk.Scenario.Groups.Find(group => group.Id.Value == id);
    });

    [Fact(Timeout = 15_000)]
    public Task AllThatComesAfterAStepIsSelected() => Desk.SampleAsync(desk =>
    {
        Do(desk.On(desk.Node("same-lot")), "Select all that comes after it");
        Assert.Equal(["passed", "same-lot"], Selected());

        // A way that leads back to where it began comes to an end all the same.
        desk.Project.Apply("edit.connect", new Connect(desk.Scenario.Id, new Edge(new(new("say-ended"), "next"), new(new("warm-up"), "in"))));
        Do(desk.On(desk.Node("etch")), "Select all that comes after it");
        Assert.Equal(["etch", "say-ended", "say-started", "warm-up"], Selected());

        IEnumerable<string> Selected() => desk.Graph.Nodes.Where(node => node.IsSelected).Select(node => node.Id.Value).Order();
    });

    [Fact(Timeout = 15_000)]
    public Task SeveralArePutInLine() => Desk.SampleAsync(desk =>
    {
        Move(desk, ("warm-up", 100, 2000), ("say-started", 130, 2150), ("etch", 90, 2900));
        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [new("warm-up"), new("say-started"), new("etch")]));
        var menu = desk.On(desk.Node("etch"));
        Assert.Equal(["Put in line", "-", "Put a frame around", "Take it out of the frame", "-", "Breakpoint", "-", "About the machine", "Pass it over", "-", "Duplicate", "Copy", "-", "Delete, and close the gap", "Delete"], Titles(menu));

        Do(menu, "Put in line", "Left sides below each other");
        Assert.Equal([90, 90, 90], Places().Select(place => place.X));

        // It is one edit, however many were moved by it.
        desk.Shell.UndoCommand.Execute(null);
        Assert.Equal([100, 130, 90], Places().Select(place => place.X));

        // The first and the last stay where they are.
        Do(desk.On(desk.Node("etch")), "Put in line", "As much room between them, top to bottom");
        Assert.Equal((2000d, 2900d), (Places()[0].Y, Places()[2].Y));
        var (one, two) = (desk.Node("say-started").Area.Y - desk.Node("warm-up").Area.Bottom, desk.Node("etch").Area.Y - desk.Node("say-started").Area.Bottom);
        Assert.InRange(one - two, -20, 20);

        // Without room there is some.
        Move(desk, ("warm-up", 100, 2000), ("say-started", 100, 2010), ("etch", 100, 2020));
        Do(desk.On(desk.Node("etch")), "Put in line", "As much room between them, top to bottom");
        Assert.True(desk.Node("say-started").Area.Y >= desk.Node("warm-up").Area.Bottom + 10);

        List<CanvasPoint> Places() => [.. new[] { "warm-up", "say-started", "etch" }.Select(id => desk.Scenario.FindNode(new(id))!.Position)];
    });

    [Fact(Timeout = 15_000)]
    public Task ALineAndAPortTakeAStep() => Desk.SampleAsync(desk =>
    {
        var line = desk.Graph.Edges.Single(edge => edge.Source.Node.Id.Value == "warm-up");
        var menu = desk.On(line);
        Assert.Same(line, desk.Graph.SelectedLine);
        Assert.Equal(["Put a step in between…", "-", "Go to “Delay”", "Go to “Trigger event”", "-", "Delete"], Titles(menu));

        Do(menu, "Put a step in between…");
        var added = desk.Graph.Answer(desk.Type("check.log"), default)!;
        Assert.Equal((added.Id.Value, "say-started"), (Next(desk, "warm-up"), Next(desk, added.Id.Value)));

        // What goes over a line for a value is no way, and nothing can happen in between.
        Assert.DoesNotContain("Put a step in between…", Titles(desk.On(desk.Graph.Edges.Single(edge => edge.Source.Node.Id.Value == "body"))));

        var port = desk.Node("ended").Outputs.Single(port => port.Reference.Port == "message");
        menu = desk.On(port);
        Do(menu, "Add a step here…");
        Assert.Contains("message.reply", desk.Graph.QuickSearch.Items.Select(item => item.Type.Key));
        Do(menu, "Remove its lines");
        Assert.DoesNotContain(desk.Scenario.Edges, edge => edge.From == port.Reference);
        Assert.Equal(["Add a step here…"], Titles(desk.On(port)));

        Do(desk.On(desk.Graph.Edges.Single(edge => edge.Source.Node.Id.Value == "etch")), "Go to “Trigger event”");
        Assert.True(desk.Node("say-ended").IsSelected);
    });

    [Fact(Timeout = 15_000)]
    public Task TheCanvasItselfHasAMenu() => Desk.SampleAsync(desk =>
    {
        var menu = desk.On(null);
        Assert.Equal(["Add a step…", "Put a note here", "-", "Paste here", "Select all", "Show everything", "-", "Run"], Titles(menu));
        Assert.False(menu.Single(entry => entry.Title == "Paste here").IsEnabled);

        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [new("warm-up"), new("say-started")]));
        desk.Graph.CopyCommand.Execute(null);
        var apart = desk.Node("say-started").Location.X - desk.Node("warm-up").Location.X;
        Do(desk.On(null), "Paste here");
        var pasted = desk.Scenario.Nodes.Where(node => desk.Node(node.Id.Value).IsSelected).Select(node => node.Position).ToList();
        Assert.Equal([Here, new CanvasPoint(Here.X + apart, Here.Y)], pasted);

        Do(desk.On(null), "Put a note here");
        Assert.Equal((Here, null), (desk.Scenario.Notes[^1].Position, desk.Scenario.Notes[^1].Node));
        desk.Graph.Notes[^1].EndWriting(isKept: false);

        CanvasPoint? at = null;
        desk.Graph.SearchWanted += (_, e) => at = e.At;
        Do(desk.On(null), "Add a step…");
        Assert.Equal(Here, at);
    });

    [Fact(Timeout = 15_000)]
    public Task ANoteHasAMenu() => Desk.SampleAsync(desk =>
    {
        var note = desk.Graph.AddNote(new CanvasPoint(0, 1400))!;
        note.Draft = "text";
        note.EndWriting(isKept: true);
        Assert.Equal(["Write", "Colour", "Tie it to the nearest step", "-", "Duplicate", "Copy", "-", "Delete"], Titles(desk.On(note)));

        Do(desk.On(note), "Tie it to the nearest step");
        Assert.True(note.IsTied);
        Assert.Contains("Take it off its step", Titles(desk.On(note)));

        // Several notes get their colour together, and what is no note keeps what it has.
        desk.Graph.AddNote(new CanvasPoint(600, 1400))!.EndWriting(isKept: true);
        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [new("start")]) { Notes = [.. desk.Scenario.Notes.Select(note => note.Id)] });
        var before = desk.Session.Current!.Revision;
        Do(desk.On(note), "Colour", "Blue");
        Assert.All(desk.Scenario.Notes, note => Assert.Equal(CanvasColour.Blue, note.Colour));
        Assert.Equal(before + 1, desk.Session.Current!.Revision);

        Do(desk.On(note), "Delete");
        Assert.Empty(desk.Scenario.Notes);
    });

    [Fact(Timeout = 15_000)]
    public Task AScenarioIsRenamedAndDuplicated() => Desk.SampleAsync(desk =>
    {
        var pages = Pages(desk);
        var row = desk.Tree.Scenarios[0];
        var original = desk.Scenario;
        Assert.Equal(["Run", "-", "Rename", "Duplicate", "-", "Delete"], Titles(desk.Menu<ProjectMenu>(row)));

        Do(desk.Menu<ProjectMenu>(row), "Rename");
        Assert.Equal((true, "Lot Start"), (row.IsWriting, row.Draft));
        Assert.Equal([StudioPage.Project], pages);

        // Without a name there is none, and what somebody gives up changes nothing.
        row.Draft = "  ";
        row.EndWriting(isKept: true);
        Assert.Equal((false, "Lot Start", null), (row.IsWriting, row.Name, desk.Notice.Text));
        row.BeginWriting();
        row.Draft = "Another";
        row.EndWriting(isKept: false);
        Assert.Equal("Lot Start", row.Name);
        row.BeginWriting();
        row.Draft = " Start of a lot ";
        row.EndWriting(isKept: true);
        Assert.Equal(("Start of a lot", "Start of a lot"), (row.Name, desk.Scenario.Name));
        desk.Shell.UndoCommand.Execute(null);

        Do(desk.Menu<ProjectMenu>(row), "Duplicate");
        Assert.Equal(["Lot Start", "Lot Start 2"], desk.Tree.Scenarios.Select(row => row.Name));
        Assert.Equal(original with { Id = desk.Scenario.Id, Name = "Lot Start 2" }, desk.Scenario);
        Assert.NotEqual(original.Id, desk.Scenario.Id);

        // The other one is not on the canvas now, so there is more to do with it.
        var menu = desk.Menu<ProjectMenu>(row);
        Assert.Equal(["Show it", "Run", "-", "Call it from “Lot Start 2”", "-", "Rename", "Duplicate", "-", "Delete"], Titles(menu));
        Do(menu, "Call it from “Lot Start 2”");
        Assert.Equal(("flow.scenario", (ParameterValue)original.Id.Value), (desk.Scenario.Nodes[^1].Type, desk.Scenario.Nodes[^1]["scenario"]));
        Do(menu, "Show it");
        Assert.Equal((original.Id, StudioPage.Scenario), (desk.Scenario.Id, pages[^1]));

        Do(desk.Menu<ProjectMenu>(desk.Tree.Scenarios[1]), "Delete");
        Assert.Equal(["Lot Start"], desk.Tree.Scenarios.Select(row => row.Name));
        Do(desk.Menu<ProjectMenu>(null), "Add a scenario");
        Assert.Equal(2, desk.Tree.Scenarios.Count);
    });

    [Fact(Timeout = 15_000)]
    public Task AMachineIsDuplicatedWithItsLink() => Desk.SampleAsync(desk =>
    {
        var project = desk.Project.Project!;
        desk.Project.Apply("edit.link", new ChangeLink(project.Links[0] with { Transport = new TcpTransport { Address = "127.0.0.1", Port = 5000 } }));
        desk.Project.Apply("edit.rename", new ChangeEndpoint(project.FindEndpoint(Etcher)! with { Name = "ETCH-01" }));

        Do(desk.Menu<ProjectMenu>(desk.Tree.RowOf(new SelectedEndpoint(Etcher))), "Duplicate");
        Do(desk.Menu<ProjectMenu>(desk.Tree.RowOf(new SelectedEndpoint(Etcher))), "Duplicate");
        project = desk.Project.Project!;

        Assert.Equal(["MES", "ETCH-01", "ETCH-02", "ETCH-03"], project.Endpoints.Select(endpoint => endpoint.Name));
        Assert.All(project.Endpoints.Skip(1), machine => Assert.Equal(project.FindEndpoint(Etcher)!.Definition, machine.Definition));
        Assert.Equal(4, project.Endpoints.Select(endpoint => endpoint.Placement).Distinct().Count());

        // Two that listen at one port would be one too many.
        Assert.Equal([5000, 5001, 5002], project.Links.Select(link => ((TcpTransport)link.Transport).Port));
        Assert.Equal(project.Endpoints.Skip(1).Select(machine => machine.Id), project.Links.Select(link => link.Equipment.Endpoint));
        Assert.Equal(new SelectedEndpoint(project.Endpoints[^1].Id), desk.Selection.Current);

        Do(desk.Menu<ProjectMenu>(desk.Tree.Endpoints[^1]), "Delete");
        Assert.Equal((3, 2), (desk.Project.Project!.Endpoints.Count, desk.Project.Project!.Links.Count));
        Do(desk.Menu<ProjectMenu>(desk.Tree.Links[^1]), "Delete");
        Assert.Equal((3, 1), (desk.Project.Project!.Endpoints.Count, desk.Project.Project!.Links.Count));

        // There is one host, and with nothing that would be another one.
        Assert.Equal(["Go to it on the floor", "-", "Rename", "-", "Delete"], Titles(desk.Menu<ProjectMenu>(desk.Tree.Endpoints[0])));
    });

    [Fact(Timeout = 15_000)]
    public Task AMachineLeadsToWhereElseItIs() => Desk.SampleAsync(desk =>
    {
        var pages = Pages(desk);
        desk.Floor.Resize(800, 600);
        var menu = desk.Menu<ProjectMenu>(desk.Tree.RowOf(new SelectedEndpoint(Etcher)));
        Assert.Equal(["Do something by hand", "-", "What it has: events, alarms, commands", "Go to it on the floor", "Put it into “Lot Start”", "-", "Rename", "Duplicate", "-", "Delete"], Titles(menu));
        Assert.Equal((false, "only while a scenario runs"), (menu[0].IsEnabled, menu[0].Detail));

        Do(menu, "What it has: events, alarms, commands");
        Assert.Equal((StudioPage.Machine, "ETCH-01"), (pages.Single(), desk.Machine.Name));
        Do(menu, "Go to it on the floor");
        Assert.True(desk.Floor.IsMoving);
        Do(menu, "Put it into “Lot Start”");
        Assert.Equal(("data.endpoint", Etcher), (desk.Scenario.Nodes[^1].Type, desk.Scenario.Nodes[^1].Endpoint));
    });

    /// <summary>While something runs somebody has a hand in it, wherever they see the machine.</summary>
    [Fact(Timeout = 15_000)]
    public Task AMachineThatRunsTakesSomethingByHand() => SeeingTests.RunningAsync(async (desk, run) =>
    {
        var row = desk.Tree.RowOf(new SelectedEndpoint(Etcher));
        var menu = desk.Menu<ProjectMenu>(row);
        Assert.Equal(["Trigger an event", "Set or clear an alarm", "Send a command", "Make something go wrong"], Titles(menu)[..4]);
        Assert.Equal([("ProcessStart", "101"), ("ProcessEnd", "102")], Children(menu, "Trigger an event").Select(entry => (entry.Title, entry.Detail)));
        Assert.Equal(5, Children(menu, "Make something go wrong").Count);

        // The value goes along that the scenario has under that name.
        Do(menu, "Trigger an event", "ProcessEnd");
        var deed = Assert.Single(run.Deeds);
        Assert.Equal(("equipment.trigger-event", Etcher, (ParameterValue)102), (deed.Type, deed.Endpoint, deed["event"]));
        Assert.Equal(new VariableValue("lot"), ((GroupValue)((ListValue)deed["values"]!).Items[0])["value"]);

        Do(menu, "Send a command", "START");
        Assert.Equal(("host.send-command", (ParameterValue)"START"), (run.Deeds[^1].Type, run.Deeds[^1]["command"]));
        Do(menu, "Make something go wrong", "Cut the cable");
        Assert.Equal(("fault.cut-cable", Etcher), (run.Deeds[^1].Type, run.Deeds[^1].Endpoint));

        // An alarm that is set can be cleared, and only that.
        Do(menu, "Set or clear an alarm", "Chamber door open");
        Assert.Equal(("equipment.set-alarm", (ParameterValue)9000), (run.Deeds[^1].Type, run.Deeds[^1]["alarm"]));
        await SeeingTests.HappensAsync(desk, run, 1, stamp => new AlarmChanged(stamp, Etcher, 9000, true));
        menu = desk.Menu<ProjectMenu>(row);
        Assert.True(Children(menu, "Set or clear an alarm").Single().IsChecked);
        Do(menu, "Set or clear an alarm", "Chamber door open");
        Assert.Equal("equipment.clear-alarm", run.Deeds[^1].Type);
        await SeeingTests.HappensAsync(desk, run, 2, stamp => new AlarmChanged(stamp, Etcher, 9000, false));
        Assert.False(Children(desk.Menu<ProjectMenu>(row), "Set or clear an alarm").Single().IsChecked);

        // The link has what can go wrong on it, and the step what it does itself.
        Assert.Equal(5, desk.Menu<ProjectMenu>(desk.Tree.Links[0]).TakeWhile(entry => entry != MenuEntry.Line).Count());
        Do(desk.On(desk.Node("send")), "Do it now");
        Assert.Equal(("host.send-command", Etcher), (run.Deeds[^1].Type, run.Deeds[^1].Endpoint));

        // What does not work says why.
        run.Result = new DeedResult(null, Domain.Validation.IssueKinds.NothingRuns.At(Domain.Validation.IssueLocation.Project));
        Do(menu, "Make something go wrong", "Cut the cable");
        await Desk.UntilAsync(() => desk.Notice.Text is not null);
        Assert.StartsWith("Cut the cable: not done. ", desk.Notice.Text, StringComparison.Ordinal);
    });

    [Fact(Timeout = 15_000)]
    public Task WhatStudioDoesNotPlayItDoesNotDoByHand() => SeeingTests.RunningAsync(
        (desk, _) =>
        {
            var menu = desk.Menu<ProjectMenu>(desk.Tree.RowOf(new SelectedEndpoint(Etcher)));
            Assert.Equal(["Send a command", "Make something go wrong"], Titles(menu)[..2]);

            desk.Selection.Select(new SelectedEndpoint(Etcher));
            var part = desk.Menu<MachineMenu>(desk.Machine.Events.Rows[0]);
            Assert.Equal(("Trigger it now", "it is outside Studio", false), (part[0].Title, part[0].Detail, part[0].IsEnabled));

            // Another one that the scenario says nothing about is not connected.
            var other = desk.Tree.Endpoints[^1];
            Assert.Equal(("Do something by hand", "it has no part in this run"), (desk.Menu<ProjectMenu>(other)[0].Title, desk.Menu<ProjectMenu>(other)[0].Detail));
            return Task.CompletedTask;
        },
        desk =>
        {
            desk.Tree.AddMachineCommand.Execute(null);
            desk.Project.Apply("edit.outside", new ChangeEndpoint(desk.Project.Project!.FindEndpoint(Etcher)! with { Drive = EndpointDrive.External }));
        });

    [Fact(Timeout = 15_000)]
    public Task ARowOfTheMachineHasAMenu() => Desk.SampleAsync(desk =>
    {
        var events = desk.Machine.Events;
        var menu = desk.Menu<MachineMenu>(events.Rows[0]);
        Assert.Equal(["Trigger it now", "-", "Put it into the scenario", "-", "Duplicate", "Add a row", "-", "Delete"], Titles(menu));
        Assert.False(menu[0].IsEnabled);

        Do(menu, "Put it into the scenario", "Trigger event");
        Assert.Equal(("equipment.trigger-event", (ParameterValue)101), (desk.Scenario.Nodes[^1].Type, desk.Scenario.Nodes[^1]["event"]));

        // The number names it, so a copy has another one, and all else is the same.
        Do(menu, "Duplicate");
        var all = desk.Project.Project!.FindEndpoint(Etcher)!.Definition.Events;
        Assert.Equal([101u, 102u, 103u], all.Select(item => item.Id));
        Assert.Equal(all[0] with { Id = 103 }, all[2]);

        Do(desk.Menu<MachineMenu>(events.Rows[0]), "Delete");
        Assert.Equal([102u, 103u], desk.Project.Project!.FindEndpoint(Etcher)!.Definition.Events.Select(item => item.Id));

        // A command is found by its name, and beside the rows there is only one thing to do.
        Do(desk.Menu<MachineMenu>(desk.Machine.Commands.Rows[0]), "Duplicate");
        Assert.Equal(["START", "STOP", "COMMAND3"], desk.Project.Project!.FindEndpoint(Etcher)!.Definition.Commands.Select(command => command.Name));
        Do(desk.Menu<MachineMenu>(desk.Machine.Alarms), "Add a row");
        Assert.Equal(2, desk.Machine.Alarms.Rows.Count);

        // What is not written to its end yet cannot be copied, and can go.
        ((EventRow)events.Rows[0]).Id = "x";
        menu = desk.Menu<MachineMenu>(events.Rows[0]);
        Assert.Equal(["Duplicate", "Add a row", "-", "Delete"], Titles(menu));
        Assert.False(menu[0].IsEnabled);
    });

    /// <summary>What somebody has added since the run began is not in the machine that runs.</summary>
    [Fact(Timeout = 15_000)]
    public Task ANewEventHappensFromTheNextRunOn() => SeeingTests.RunningAsync((desk, run) =>
    {
        Do(desk.Menu<MachineMenu>(desk.Machine.Events.Rows[1]), "Trigger it now");
        Assert.Equal((ParameterValue)102, run.Deeds.Single()["event"]);
        Do(desk.Menu<MachineMenu>(desk.Machine.Alarms.Rows[0]), "Set it now");
        Do(desk.Menu<MachineMenu>(desk.Machine.Commands.Rows[1]), "Send it now");
        Assert.Equal(["equipment.trigger-event", "equipment.set-alarm", "host.send-command"], run.Deeds.Select(deed => deed.Type));

        Do(desk.Menu<MachineMenu>(desk.Machine.Events.Rows[1]), "Duplicate");
        var added = desk.Menu<MachineMenu>(desk.Machine.Events.Rows[2])[0];
        Assert.Equal((false, "from the next run on"), (added.IsEnabled, added.Detail));
        return Task.CompletedTask;
    });

    [Fact(Timeout = 15_000)]
    public Task ALineOfTheTraceHasAMenu() => Desk.SampleAsync(async desk =>
    {
        desk.Trace.ShowsSteps = true;
        desk.Run.StartCommand.Execute(null);
        await Desk.UntilAsync(() => desk.Run.IsRunning);
        await desk.FinishAsync();

        var pages = Pages(desk);
        var command = desk.Trace.Rows.First(row => row.Name == "S2F41");
        var menu = desk.Menu<TraceMenu>(command);
        Assert.Equal(
            ["Go to “Send remote command”", "Put it into the scenario", "-", "Keep it in the project", "Look it up in the messages", "-", "Copy", "-", "Only “S2F41”", "Only “MES”"],
            Titles(menu));

        Do(menu, "Go to “Send remote command”");
        Assert.True(desk.Node("send").IsSelected);
        Assert.Equal(StudioPage.Scenario, pages[^1]);

        Do(menu, "Copy", "As SML");
        Assert.StartsWith("'S2F41' W", desk.Clipboard.Text, StringComparison.Ordinal);
        Do(menu, "Copy", "As JSON");
        using (var json = System.Text.Json.JsonDocument.Parse(desk.Clipboard.Text!))
        {
            Assert.Equal((2, 41), (json.RootElement.GetProperty("s").GetInt32(), json.RootElement.GetProperty("f").GetInt32()));
        }

        Do(menu, "Copy", "The line");
        Assert.Equal(["MES", "ETCH-01", "S2F41"], desk.Clipboard.Text!.Split('\t')[1..4]);
        desk.Clipboard.IsHeld = true;
        Do(menu, "Copy", "The line");
        Assert.Equal("Another program holds the clipboard. Please try again.", desk.Notice.Text);
        desk.Clipboard.IsHeld = false;

        Do(menu, "Keep it in the project");
        Assert.Equal(("s2f41", StudioPage.Messages), (desk.Messages.SelectedKept, pages[^1]));
        Assert.Contains("LOT-001", desk.Messages.Sml, StringComparison.Ordinal);
        desk.Messages.Search = "s6";
        Do(menu, "Look it up in the messages");
        Assert.Equal("S2F41", desk.Messages.Selected?.Key);

        Do(menu, "Only “S2F41”");
        Assert.All(desk.Trace.Rows, row => Assert.Equal("S2F41", row.Name));
        Assert.DoesNotContain("Only “S2F41”", Titles(desk.Menu<TraceMenu>(desk.Trace.Rows[0])));
        Do(desk.Menu<TraceMenu>(null), "Show all lines again");
        Assert.Contains(desk.Trace.Rows, row => row.Name == "S6F11");

        Do(desk.Menu<TraceMenu>(null), "Copy all lines");
        Assert.Equal(desk.Trace.Rows.Count, desk.Clipboard.Text!.Split(Environment.NewLine).Length);

        // A step is no message. It can be copied as it stands there.
        var step = desk.Trace.Rows.First(row => row.Kind == TraceKind.Step);
        Assert.Equal(["Go to “Start”", "-", "Copy the line"], Titles(desk.Menu<TraceMenu>(step)));
    });

    [Fact(Timeout = 15_000)]
    public Task TheTraceExplainsACodeAndHasAnOrder() => SeeingTests.RunningAsync(async (desk, run) =>
    {
        var issue = Domain.Validation.IssueKinds.NothingRuns.At(Domain.Validation.IssueLocation.Project);
        await SeeingTests.HappensAsync(desk, run, 1, stamp => new IssueNoted(stamp, issue));
        await SeeingTests.HappensAsync(desk, run, 2, stamp => new RunEnded(stamp, new RunResult(RunOutcome.Failed, issue)));

        foreach (var row in desk.Trace.Rows.ToList())
        {
            Do(desk.Menu<TraceMenu>(row), "What SGS3016 means");
        }

        Assert.Equal([("en-US", "codes/SGS3016"), ("en-US", "codes/SGS3016")], desk.Help.Pages);

        var time = desk.Menu<TraceMenu>(TraceColumn.Time);
        Assert.Equal((true, false), (time[0].IsChecked, time[1].IsChecked));
        Assert.Equal(6, time.Count);
        Do(time, "What came last is first");
        Assert.Equal((TraceColumn.Time, true), (desk.Trace.SortedBy, desk.Trace.IsDescending));
        Assert.Equal(TraceKind.Failed, desk.Trace.Rows[0].Kind);

        // Chosen twice it stays, and does not turn round as with a click on the head.
        Do(time, "What came last is first");
        Assert.True(desk.Trace.IsDescending);
        Assert.Equal(2, desk.Menu<TraceMenu>(TraceColumn.Name).Count);
    });

    [Fact(Timeout = 15_000)]
    public Task AMessageHasAMenu() => Desk.SampleAsync(desk =>
    {
        desk.Messages.LookUp(2, 41);
        var menu = desk.Menu<MessagesMenu>(desk.Messages.Selected);
        Assert.Equal(["Put it into the scenario", "-", "Keep it in the project", "Copy as SML"], Titles(menu));
        Do(menu, "Copy as SML");
        Assert.StartsWith("'S2F41' W", desk.Clipboard.Text, StringComparison.Ordinal);
        Do(menu, "Keep it in the project");

        var kept = desk.Messages.Kept.Single();
        Children(desk.Menu<MessagesMenu>(kept), "Put it into the scenario")[0].Do!();
        var step = desk.Scenario.Nodes[^1];
        Assert.Equal((ParameterValue)"s2f41", step["template"]);

        // The step that speaks of it does so by its new name.
        Do(desk.Menu<MessagesMenu>(kept), "Rename");
        kept.Draft = "Start of a lot";
        kept.EndWriting(isKept: true);
        Assert.Equal(("start-of-a-lot", (ParameterValue)"start-of-a-lot"), (desk.Messages.Kept.Single().Name, desk.Scenario.FindNode(step.Id)!["template"]));
        Assert.Equal("start-of-a-lot", desk.Messages.SelectedKept);

        Do(desk.Menu<MessagesMenu>(desk.Messages.Kept.Single()), "Delete");
        Assert.Empty(desk.Messages.Kept);
        Assert.Empty(desk.Menu<MessagesMenu>(null));
    });

    [Fact(Timeout = 15_000)]
    public Task AnIssueLeadsToWhereItIs() => Desk.SampleAsync(async desk =>
    {
        var pages = Pages(desk);
        desk.Graph.Add(desk.Type("host.wait-for-event"), Here);
        var added = desk.Scenario.Nodes[^1].Id;
        await Desk.UntilAsync(() => !desk.Issues.IsClean);
        desk.Selection.Select(null);

        var row = desk.Issues.Rows[0];
        Do(desk.Menu<IssuesMenu>(row), "Show where it is");
        Assert.Equal((new SelectedNodes(desk.Scenario.Id, [added]), StudioPage.Scenario), (desk.Selection.Current, pages.Single()));
        Do(desk.Menu<IssuesMenu>(row), $"What {row.Code} means");
        Assert.Equal($"codes/{row.Code}", desk.Help.Pages.Single().Page);
        Do(desk.Menu<IssuesMenu>(row), "Copy the line");
        Assert.StartsWith($"{row.Code}: ", desk.Clipboard.Text, StringComparison.Ordinal);
        Assert.Empty(desk.Menu<IssuesMenu>(null));
    });

    [Fact(Timeout = 15_000)]
    public Task TheFloorHasAMenuForWhatIsThere() => Desk.SampleAsync(desk =>
    {
        desk.Floor.Resize(800, 600);
        var station = desk.Floor.Stations[1].Area.Centre;
        desk.Floor.PickAt(desk.Floor.Camera.Project(station.X, 0, station.Z));
        Assert.Equal(new SelectedEndpoint(Etcher), desk.Selection.Current);
        Assert.Equal(Titles(desk.Menu<ProjectMenu>(desk.Tree.RowOf(new SelectedEndpoint(Etcher)))), Titles(desk.Menu<FloorMenu>(null)));

        // Beside everybody is where a new one goes.
        desk.Floor.PickAt(new ScreenPoint(30, 570));
        Assert.Null(desk.Selection.Current);
        var menu = desk.Menu<FloorMenu>(null);
        Assert.Equal(["Add a machine here", "-", "Put the machines in rows", "Show everything", "-", "Follow the messages", "Look at the run again, message by message"], Titles(menu));
        Do(menu, "Add a machine here");
        var added = desk.Project.Project!.Endpoints[^1].Placement;
        var spot = desk.Floor.Spot!.Value;
        Assert.InRange(Math.Abs(added.X - spot.X) + Math.Abs(added.Z - spot.Z), 0, 1);

        desk.Selection.Select(null);
        Do(desk.Menu<FloorMenu>(null), "Follow the messages");
        Assert.True(desk.Floor.IsFollowing);
        Assert.False(desk.Menu<FloorMenu>(null)[^1].IsEnabled);
    });

    [Fact(Timeout = 15_000)]
    public Task AKindOfStepGoesIntoTheScenario() => Desk.SampleAsync(desk =>
    {
        var pages = Pages(desk);
        Do(desk.Menu<PaletteMenu>(desk.Palette.Items.First(item => item.Type.Key == "check.log")), "Put it into the scenario");
        Assert.Equal(("check.log", StudioPage.Scenario), (desk.Scenario.Nodes[^1].Type, pages.Single()));
    });

    /// <summary>Without a project there is nothing to do, and nothing that would fail.</summary>
    [Fact(Timeout = 15_000)]
    public Task WithoutAProjectThereIsNoMenu() => Desk.EmptyAsync(desk =>
    {
        Assert.Empty(desk.On(null));
        Assert.Empty(desk.Menu<ProjectMenu>(null));
        Assert.Empty(desk.Menu<FloorMenu>(null));
        Assert.Empty(desk.Menu<PaletteMenu>(desk.Palette.Items[0]));
        Assert.Empty(desk.Menu<MachineMenu>(desk.Machine.Events));
        return Task.CompletedTask;
    });

    internal static List<string> Titles(IReadOnlyList<MenuEntry> menu) => [.. menu.Select(entry => ReferenceEquals(entry, MenuEntry.Line) ? "-" : entry.Title)];

    private static IReadOnlyList<MenuEntry> Children(IReadOnlyList<MenuEntry> menu, string title) => menu.Single(entry => entry.Title == title).Children;

    /// <summary>Chooses a line by what it says, and by what the line says that opens it.</summary>
    internal static void Do(IReadOnlyList<MenuEntry> menu, params string[] titles)
    {
        foreach (var title in titles[..^1])
        {
            menu = Children(menu, title);
        }

        var line = menu.Single(entry => entry.Title == titles[^1]);
        Assert.NotNull(line.Do);
        line.Do();
    }

    private static List<StudioPage> Pages(Desk desk)
    {
        List<StudioPage> shown = [];
        desk.Get<StudioPages>().Wanted += (_, e) => shown.Add(e.Page);
        return shown;
    }

    /// <summary>Gives the step that the way goes on to.</summary>
    private static string? Next(Desk desk, string step)
        => desk.Graph.Edges.FirstOrDefault(edge => edge.Source.Node.Id.Value == step && edge.Source.Reference.Port is "next" or "done")?.Target.Node.Id.Value;

    private static void Move(Desk desk, params (string Id, double X, double Y)[] places)
        => desk.Project.Apply("edit.move", new MoveNodes(desk.Scenario.Id, [.. places.Select(place => new NodeMove(new(place.Id), new CanvasPoint(place.X, place.Y)))]));
}
