// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Dragging;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Machines;
using Barbatos.SecsGemStudio.Presentation.Menus;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>What becomes of something that somebody drags out of a list, by where it is let go.</summary>
public sealed class DroppingTests
{
    private static readonly Id<Endpoint> Etcher = new("etch-01");
    private static readonly CanvasPoint Nowhere = new(3000, 3000);

    /// <summary>One thing is something else for the host than for the machine, so somebody is asked, and all that is known is filled in.</summary>
    [Fact(Timeout = 15_000)]
    public Task AnEventBecomesAStepWithAllThatIsKnownInIt() => Desk.SampleAsync(desk =>
    {
        var started = Row(desk.Machine.Events, 0);
        Assert.Equal("CEID 101 ProcessStart", started.Title);

        var aim = desk.Graph.Aim(started, Nowhere, null, 10);
        Assert.Equal("A new step here", aim.Text);
        Assert.Equal(["Wait for event", "Trigger event", "On event", "Enable events", "Link event reports"], aim.Ways.Select(way => way.Title));

        aim.Ways[1].Do!();
        var trigger = desk.Scenario.Nodes[^1];
        Assert.Equal(("equipment.trigger-event", Etcher, Nowhere), (trigger.Type, trigger.Endpoint, trigger.Position));
        Assert.Equal((ParameterValue)101, trigger["event"]);

        // The value of the event is called as a variable of the scenario is, so that is what goes into it.
        var value = Assert.IsType<GroupValue>(Assert.Single(Assert.IsType<ListValue>(trigger["values"]).Items));
        Assert.Equal(((ParameterValue)"LotId", new VariableValue("lot")), (value["name"], value["value"]));

        desk.Shell.UndoCommand.Execute(null);
        Assert.DoesNotContain(desk.Scenario.Nodes, node => node.Id == trigger.Id);

        // A value that is there only while its event is reported cannot be read. All that is left for it is a report.
        Assert.Equal(["host.define-reports", "host.read-status", "host.start-trace"], Kinds(desk, Row(desk.Machine.Variables, 0)).Order());
        Assert.Equal(["host.define-reports"], Kinds(desk, Row(desk.Machine.Variables, 1)));
    });

    [Fact(Timeout = 15_000)]
    public Task WhatFitsIntoAStepGoesIntoIt() => Desk.SampleAsync(desk =>
    {
        // A list gets longer, and nobody is asked for that.
        var pressure = Row(desk.Machine.Variables, 0);
        var read = desk.Graph.Add(desk.Type("host.read-status"), Nowhere, null, new Field("variables", new ListValue([])))!;
        var aim = desk.Graph.Aim(pressure, read.Location, null, 0);
        Assert.Equal("“Read status” gets VID 1001 ChamberPressure too", Assert.Single(aim.Ways).Title);
        Assert.Equal(aim.Text, aim.Ways[0].Title);
        Assert.True(read.IsAimedAt);
        aim.Ways[0].Do!();
        Assert.Equal(new ListValue([1001]), Of(desk, read.Id)["variables"]);

        // It has that one now, so the next one is a step after it.
        Assert.Equal("A new step after “Read status”", desk.Graph.Aim(pressure, read.Location, null, 0).Text);

        // A report has its variables inside, and what is there already is not there twice.
        var constant = Row(desk.Machine.Constants, 0);
        Assert.DoesNotContain(desk.Graph.Aim(constant, desk.Node("report").Location, null, 0).Ways, way => way.Title.Contains("Report 10", StringComparison.Ordinal));
        Assert.DoesNotContain(desk.Graph.Aim(pressure, desk.Node("report").Location, null, 0).Ways, way => way.Title.Contains("Report 10", StringComparison.Ordinal));
        desk.Project.Apply("edit.parameter", new ChangeNode(desk.Scenario.Id, desk.Node("report").Model.With("reports", new ListValue([Report(10, 2001), Report(11, 2001)]))));
        aim = desk.Graph.Aim(pressure, desk.Node("report").Location, null, 0);
        Assert.Equal(["Report 10 of “Define reports” gets VID 1001 ChamberPressure", "Report 11 of “Define reports” gets VID 1001 ChamberPressure"], aim.Ways.Select(way => way.Title));
        Assert.Equal("Into “Define reports”", aim.Text);
        aim.Ways[1].Do!();
        Assert.Equal(new ListValue([Report(10, 2001), Report(11, 2001, 1001)]), desk.Node("report").Model["reports"]);
    });

    /// <summary>What was in a field is lost if something else goes into it. So there is something to choose.</summary>
    [Fact(Timeout = 15_000)]
    public Task AFieldThatHasSomethingAsksFirst() => Desk.SampleAsync(desk =>
    {
        var started = Row(desk.Machine.Events, 0);
        var aim = desk.Graph.Aim(started, desk.Node("ended").Location, null, 0);

        Assert.Equal("Into “Wait for event”", aim.Text);
        Assert.Equal("Event (CEID) of “Wait for event” becomes CEID 101 ProcessStart", aim.Ways[0].Title);
        Assert.Equal("Wait for event", aim.Ways[1].Title);

        aim.Ways[0].Do!();
        Assert.Equal((ParameterValue)101, desk.Node("ended").Model["event"]);
        Assert.Equal((ParameterValue)60, desk.Node("ended").Model["seconds"]);

        // And a field that nothing is in takes it at once.
        var wait = desk.Graph.Add(desk.Type("host.wait-for-event"), Nowhere)!;
        aim = desk.Graph.Aim(started, wait.Location, null, 0);
        Assert.Single(aim.Ways);
        aim.Ways[0].Do!();
        Assert.Equal((ParameterValue)101, Of(desk, wait.Id)["event"]);
    });

    /// <summary>What another machine has is not what this step is about, even if the number is the same.</summary>
    [Fact(Timeout = 15_000)]
    public Task AStepTakesOnlyWhatItsMachineHas() => Desk.SampleAsync(desk =>
    {
        desk.Tree.AddMachineCommand.Execute(null);
        var other = desk.Session.Current!.Project.Endpoints[^1].Id;
        desk.Project.Apply("edit.machine-data", new ChangeEndpoint(desk.Session.Current!.Project.FindEndpoint(other)! with { Definition = desk.Session.Current!.Project.FindEndpoint(Etcher)!.Definition }));

        var aim = desk.Graph.Aim(new DraggedPart("theirs", other, MachinePart.Event, 101), desk.Node("ended").Location, null, 0);
        Assert.Equal("A new step after “Wait for event”", aim.Text);
        aim.Ways[0].Do!();
        Assert.Equal(other, desk.Scenario.Nodes[^1].Endpoint);

        // The machine itself goes into the step, and the step is about that one from then on.
        aim = desk.Graph.Aim(new DraggedMachine("Other", other), desk.Node("ended").Location, null, 0);
        Assert.Equal("“Wait for event” is about Other then", aim.Ways[0].Title);
        aim.Ways[0].Do!();
        Assert.Equal(other, desk.Node("ended").Model.Endpoint);
    });

    /// <summary>What was behind the step is behind the new one afterwards, and nothing lies on anything.</summary>
    [Fact(Timeout = 15_000)]
    public Task AStepThatIsLetGoOnAnotherGoesBehindIt() => Desk.SampleAsync(desk =>
    {
        var (ended, passed, revision) = (desk.Node("ended").Location, desk.Node("passed").Location, desk.Session.Current!.Revision);
        var delay = new DraggedType("Delay", desk.Type("flow.delay"));
        var aim = desk.Graph.Aim(delay, new CanvasPoint(desk.Node("send").Location.X + 50, desk.Node("send").Location.Y + 40), null, 0);

        Assert.Equal("A new step after “Send remote command”", aim.Text);
        Assert.Single(aim.Ways).Do!();

        var added = desk.Graph.Nodes.Single(node => node.IsSelected);
        Assert.Equal("flow.delay", added.Model.Type);
        Assert.Contains(new Edge(new(new("send"), "done"), new(added.Id, "in")), desk.Scenario.Edges);
        Assert.Contains(new Edge(new(added.Id, "next"), new(new("ended"), "in")), desk.Scenario.Edges);
        Assert.DoesNotContain(new Edge(new(new("send"), "done"), new(new("ended"), "in")), desk.Scenario.Edges);

        // It is where the next one was, and all that comes after has made room.
        Assert.Equal(ended, added.Location);
        Assert.Equal(new CanvasPoint(ended.X + 290, ended.Y), desk.Node("ended").Location);
        Assert.Equal(new CanvasPoint(passed.X + 290, passed.Y), desk.Node("passed").Location);
        Assert.Contains(added.Id, desk.Scenario.Groups.Single(group => group.Id.Value == "lot").Nodes);
        Assert.Equal(revision + 1, desk.Session.Current!.Revision);

        // Beside the row of the machine lies a note. A step that goes in there does not push the others under it.
        var note = desk.Graph.Notes.Single();
        desk.Graph.Aim(delay, desk.Node("commanded").Location, null, 0).Ways[0].Do!();
        Assert.Equal(new CanvasPoint(5 * 290, 2.6 * 320), desk.Node("say-ended").Location);
        Assert.DoesNotContain(desk.Graph.Nodes, node => node.Area.AwayFrom(note.Area) == 0);
        Assert.Equal(desk.Graph.Notes.Single().Location, desk.Scenario.Notes.Single().Position);

        // Behind the last one there is only a line to draw.
        aim = desk.Graph.Aim(delay, desk.Node("say-ended").Location, null, 0);
        aim.Ways[0].Do!();
        added = desk.Graph.Nodes.Single(node => node.IsSelected);
        Assert.Contains(new Edge(new(new("say-ended"), "next"), new(added.Id, "in")), desk.Scenario.Edges);
        Assert.Contains(added.Id, FrameOf(desk, "say-ended").Model.Nodes);

        // Where every way ends nothing comes after, and it is a step beside it.
        aim = desk.Graph.Aim(delay, desk.Node("passed").Location, null, 0);
        Assert.Equal("A new step here", aim.Text);
        aim.Ways[0].Do!();
        added = desk.Graph.Nodes.Single(node => node.IsSelected);
        Assert.DoesNotContain(added.Inputs.Concat(added.Outputs), port => port.IsConnected);
        Assert.DoesNotContain(desk.Graph.Nodes, node => node != added && node.Area.AwayFrom(added.Area) == 0);
    });

    [Fact(Timeout = 15_000)]
    public Task AStepThatIsLetGoOnALineGoesBetween() => Desk.SampleAsync(desk =>
    {
        var line = Line(desk, "connect", "hello");
        var delay = new DraggedType("Delay", desk.Type("flow.delay"));
        var aim = desk.Graph.Aim(delay, new CanvasPoint(545, 40), line, 0);

        Assert.True(line.IsAimedAt);
        Assert.Equal("A new step between “Connect” and “Establish communications”", aim.Text);

        // A mark is where the pointer is and nowhere else.
        desk.Graph.EndAim();
        Assert.False(line.IsAimedAt);

        aim.Ways[0].Do!();
        var added = desk.Graph.Nodes.Single(node => node.IsSelected);
        Assert.Contains(new Edge(new(new("connect"), "selected"), new(added.Id, "in")), desk.Scenario.Edges);
        Assert.Contains(new Edge(new(added.Id, "next"), new(new("hello"), "in")), desk.Scenario.Edges);

        // Where a way ends nothing can go on, and through a line of values goes no step at all.
        Assert.Equal("A new step in the frame “{frame}”".Replace("{frame}", FrameOf(desk, "connect").Title, StringComparison.Ordinal), desk.Graph.Aim(new DraggedType("Pass", desk.Type("check.pass")), new CanvasPoint(545, 40), Line(desk, "connect", added.Id.Value), 0).Text);
        Assert.False(Line(desk, "ended", "body").IsAimedAt);
        desk.Graph.Aim(delay, new CanvasPoint(545, 360), Line(desk, "ended", "body"), 0);
        Assert.False(Line(desk, "ended", "body").IsAimedAt);
    });

    [Fact(Timeout = 15_000)]
    public Task AStepThatIsLetGoAtAPortIsJoinedToIt() => Desk.SampleAsync(desk =>
    {
        var port = desk.Node("ended").Outputs.Single(port => port.Definition.Name == "timeout");
        port.Anchor = new CanvasPoint(510, 420);
        var aim = desk.Graph.Aim(new DraggedType("Log", desk.Type("check.log")), new CanvasPoint(516, 414), null, 10);

        Assert.True(port.IsAimedAt);
        Assert.Equal($"A new step at “Wait for event” (port “{port.Title}”)", aim.Text);
        aim.Ways[0].Do!();
        var added = desk.Graph.Nodes.Single(node => node.IsSelected);
        Assert.Contains(new Edge(port.Reference, new(added.Id, "in")), desk.Scenario.Edges);

        // The one that was there has gone: from one way out there is one way on.
        Assert.DoesNotContain(desk.Scenario.Edges, edge => edge.To.Node.Value == "too-late");

        // A port that is farther away is not meant, and one that takes nothing of the kind is none.
        Assert.False(ReferenceEquals(port, Aimed(desk, new DraggedType("Log", desk.Type("check.log")), new CanvasPoint(522, 414))));
        desk.Graph.Aim(new DraggedMachine("Etcher", Etcher), new CanvasPoint(510, 420), null, 10);
        Assert.False(port.IsAimedAt);
    });

    [Fact(Timeout = 15_000)]
    public Task AMessageBecomesTheStepThatIsMadeForIt() => Desk.SampleAsync(desk =>
    {
        desk.Messages.Search = "S2F41";
        var command = desk.Messages.Rows.Single(row => row.Key == "S2F41").Dragged;
        var aim = desk.Graph.Aim(command, Nowhere, null, 10);
        Assert.Equal(["host.send-command", "equipment.on-command", "message.send", "check.expect-message", "message.on"], Kinds(desk, command));
        Assert.Equal("S2F41", aim.Ways[0].Detail);

        aim.Ways[2].Do!();
        var sent = desk.Scenario.Nodes[^1];
        Assert.Equal((ParameterValue)"host", sent["from"]);
        Assert.StartsWith("'S2F41' W", $"{sent["sml"]}", StringComparison.Ordinal);

        // What answers cannot begin an exchange.
        desk.Messages.Search = "S2F42";
        Assert.Equal(["message.reply", "check.expect-message"], Kinds(desk, desk.Messages.Rows.Single(row => row.Key == "S2F42").Dragged));

        // One that the project keeps goes by its name, and somebody says from which end.
        desk.Messages.Selected = desk.Messages.Rows.Single(row => row.Key == "S2F42");
        desk.Messages.KeepCommand.Execute(null);
        var kept = desk.Messages.Kept.Single().Dragged;
        aim = desk.Graph.Aim(kept, new CanvasPoint(5000, 3000), null, 10);
        Assert.Equal(["Send message", "Send message", "Reply"], aim.Ways.Select(way => way.Title));
        Assert.Equal(["Host", "Machine", ""], aim.Ways.Select(way => way.Detail));
        aim.Ways[1].Do!();
        Assert.Equal((ParameterValue)"equipment", desk.Scenario.Nodes[^1]["from"]);
        Assert.Equal((ParameterValue)desk.Messages.Kept.Single().Name, desk.Scenario.Nodes[^1]["template"]);
    });

    /// <summary>A line of the trace knows more than a line of the standard: which event it was, and what was in the message.</summary>
    [Fact(Timeout = 15_000)]
    public Task ALineOfTheTraceBecomesAStepAboutTheSame() => Desk.SampleAsync(async desk =>
    {
        desk.Run.StartCommand.Execute(null);
        await desk.FinishAsync();

        var ended = desk.Trace.Rows.Last(row => row.Name == "S6F11").Dragged!;
        Assert.Equal(["host.wait-for-event", "host.on-event", "equipment.trigger-event", "message.send", "check.expect-message", "message.on"], Kinds(desk, ended));
        desk.Graph.Aim(ended, Nowhere, null, 0).Ways[0].Do!();
        Assert.Equal(((ParameterValue)102, Etcher), (desk.Scenario.Nodes[^1]["event"], desk.Scenario.Nodes[^1].Endpoint));

        desk.Graph.Aim(ended, new CanvasPoint(5000, 3000), null, 0).Ways[3].Do!();
        Assert.Contains("LOT-001", $"{desk.Scenario.Nodes[^1]["sml"]}", StringComparison.Ordinal);
        Assert.Equal((ParameterValue)"equipment", desk.Scenario.Nodes[^1]["from"]);

        desk.Graph.Aim(desk.Trace.Rows.Single(row => row.Name == "S2F41").Dragged!, new CanvasPoint(7000, 3000), null, 0).Ways[0].Do!();
        Assert.Equal((ParameterValue)"START", desk.Scenario.Nodes[^1]["command"]);

        // A customer has other numbers. One that the machine does not have is not written into a step.
        var machine = desk.Session.Current!.Project.FindEndpoint(Etcher)!;
        desk.Project.Apply("edit.machine-data", new ChangeEndpoint(machine with { Definition = machine.Definition with { Events = [machine.Definition.Events[0]] } }));
        desk.Graph.Aim(ended, new CanvasPoint(9000, 3000), null, 0).Ways[0].Do!();
        Assert.Equal((null, Etcher), (desk.Scenario.Nodes[^1]["event"], desk.Scenario.Nodes[^1].Endpoint));

        // A line that is no message is nothing to take along.
        Assert.Null(desk.Trace.Rows[^1].Dragged);
    });

    [Fact(Timeout = 15_000)]
    public Task WhatIsInTheProjectCanBeDraggedOntoIt() => Desk.SampleAsync(desk =>
    {
        desk.Tree.AddScenarioCommand.Execute(null);
        var own = desk.Tree.Scenarios.Single(row => row.IsShown);
        var other = desk.Tree.Scenarios.Single(row => !row.IsShown);

        // A scenario that runs itself would never end.
        Assert.Equal("A scenario cannot run itself", desk.Graph.Aim(own.Dragged!, Nowhere, null, 10).Text);
        Assert.False(desk.Graph.Aim(own.Dragged!, Nowhere, null, 10).IsGood);

        desk.Graph.Aim(other.Dragged!, Nowhere, null, 10).Ways[0].Do!();
        Assert.Equal(("flow.scenario", (ParameterValue)"lot-start"), (desk.Scenario.Nodes[^1].Type, desk.Scenario.Nodes[^1]["scenario"]));

        Assert.False(desk.Graph.Aim(desk.Tree.Endpoints.Single(row => row.IsHost).Dragged!, Nowhere, null, 10).IsGood);
        desk.Graph.Aim(desk.Tree.Endpoints.Single(row => !row.IsHost).Dragged!, Nowhere, null, 10).Ways[0].Do!();
        Assert.Equal(("data.endpoint", Etcher), (desk.Scenario.Nodes[^1].Type, desk.Scenario.Nodes[^1].Endpoint));

        // What somebody does with a link is about the machine at its end.
        var link = desk.Tree.Links.Single().Dragged!;
        Assert.Equal(["link.connect", "link.disconnect", "link.linktest", "link.deselect", "fault.cut-cable"], Kinds(desk, link));
        MenuTests.Do(desk.Menu<ProjectMenu>(desk.Tree.Links.Single()), $"Connect it in “{desk.Scenario.Name}”");
        Assert.Equal(("link.connect", Etcher), (desk.Scenario.Nodes[^1].Type, desk.Scenario.Nodes[^1].Endpoint));
        desk.Tree.AddMachineCommand.Execute(null);
        desk.Graph.Aim(desk.Tree.Links[^1].Dragged!, new CanvasPoint(5000, 3000), null, 10).Ways[0].Do!();
        Assert.Equal(desk.Session.Current!.Project.Endpoints[^1].Id, desk.Scenario.Nodes[^1].Endpoint);
    });

    /// <summary>What the scenario has said of a report is not to be said again.</summary>
    [Fact(Timeout = 15_000)]
    public Task AnEventIsLinkedToTheReportsThatAreAboutIt() => Desk.SampleAsync(desk =>
    {
        var started = Row(desk.Machine.Events, 0);
        Assert.Equal(new ListValue([Linked(101, 10)]), Made());

        // One without any variable of the event says nothing about it, and neither does one of another machine.
        desk.Project.Apply("edit.parameter", new ChangeNode(desk.Scenario.Id, desk.Node("report").Model.With("reports", new ListValue([Report(10, 1001), Report(11, 1001, 2001), Report(12, 2001)]))));
        Assert.Equal(new ListValue([Linked(101, 11, 12)]), Made());

        // A step that links events already gets this one with all of that.
        desk.Graph.Aim(started, desk.Node("link-events").Location, null, 0).Ways[0].Do!();
        Assert.Equal(new ListValue([Linked(102, 10), Linked(101, 11, 12)]), desk.Node("link-events").Model["events"]);

        desk.Tree.AddMachineCommand.Execute(null);
        desk.Project.Apply("edit.parameter", new ChangeNode(desk.Scenario.Id, desk.Node("report").Model with { Endpoint = desk.Session.Current!.Project.Endpoints[^1].Id }));
        Assert.Equal(new ListValue([Linked(101)]), Made());

        ParameterValue? Made()
        {
            desk.Graph.Aim(started, Nowhere, null, 0).Ways[4].Do!();
            var made = desk.Scenario.Nodes[^1];
            desk.Shell.UndoCommand.Execute(null);
            Assert.Equal("host.link-events", made.Type);
            return made["events"];
        }
    });

    /// <summary>What phase 9 was for: from an empty project to a lot that runs, and nothing is chosen in a field or joined by hand.</summary>
    [Theory(Timeout = 15_000)]
    [InlineData("en-US")]
    [InlineData("vi-VN")]
    public Task ALotStartIsDrawnByDraggingAlone(string culture) => Desk.EmptyAsync(
        async desk =>
        {
            await desk.Shell.NewCommand.ExecuteAsync(null);
            desk.Tree.AddMachineCommand.Execute(null);
            desk.Project.Apply("edit.variables", new SetVariables(desk.Scenario.Id, [new ScenarioVariable("lot", "LOT-007")]));
            var (events, commands, variables, alarms) = (desk.Machine.Events, desk.Machine.Commands, desk.Machine.Variables, desk.Machine.Alarms);

            // The link, two messages, and what the machine has: each is let go on the step before it.
            var connect = Drop(desk.Tree.Links.Single().Dragged!, On(desk.Node("start")), "link.connect");
            var hello = Drop(Message("S1F13"), On(connect), "host.establish-communications");
            var online = Drop(Message("S1F17"), On(hello), "host.request-online");
            var report = Drop(Row(variables, 0), On(online), "host.define-reports");
            var links = Drop(Row(events, 1), On(report), "host.link-events");
            var enable = Drop(Row(events, 0), At(links, "done"), "host.enable-events");
            Into(Row(events, 1), enable);
            var send = Drop(Row(commands, 0), On(enable), "host.send-command");
            var ended = Drop(Row(events, 1), On(send), "host.wait-for-event");
            Drop(Kind("check.pass"), On(ended), "check.pass");
            Drop(Kind("check.fail"), At(send, "refused"), "check.fail");
            Drop(Kind("check.fail"), At(ended, "timeout"), "check.fail");

            // The machine, below all of that, and what is done about an alarm.
            var commanded = Drop(Row(commands, 0), new CanvasPoint(0, 1000), "equipment.on-command");
            var warmUp = Drop(Kind("flow.delay"), On(commanded), "flow.delay");
            var started = Drop(Row(events, 0), On(warmUp), "equipment.trigger-event");
            var etch = Drop(Kind("flow.delay"), On(started), "flow.delay");
            Drop(Row(events, 1), On(etch), "equipment.trigger-event");
            var alarm = Drop(Row(alarms, 0), new CanvasPoint(0, 1500), "host.on-alarm");
            Drop(Row(commands, 1), On(alarm), "host.send-command");

            // A drag cannot say how long, and that is all that is left to write.
            foreach (var delay in new[] { warmUp, etch })
            {
                desk.Project.Apply("edit.parameter", new ChangeNode(desk.Scenario.Id, Of(desk, delay).With("seconds", 2)));
            }

            foreach (var fail in desk.Scenario.Nodes.Where(node => node.Type == "check.fail").ToList())
            {
                desk.Project.Apply("edit.parameter", new ChangeNode(desk.Scenario.Id, fail.With("reason", "It did not")));
            }

            Assert.Equal([], desk.Project.State!.Issues.Select(issue => $"{issue}"));
            Assert.Equal(new ListValue([101, 102]), Of(desk, enable)["events"]);

            desk.Run.StartCommand.Execute(null);
            Assert.True(desk.Run.IsRunning, desk.Notice.Text);
            await desk.FinishAsync();
            Assert.True(desk.Run.HasPassed, desk.Run.Status);

            // The host has heard which lot it was.
            Assert.Contains("LOT-007", $"{Assert.IsType<DraggedMessage>(desk.Trace.Rows.Last(row => row.Name == "S6F11").Dragged).Sml}", StringComparison.Ordinal);

            Id<Node> Drop(Dragged what, CanvasPoint at, string kind)
            {
                var (before, nodes) = (desk.Session.Current!.Revision, desk.Scenario.Nodes.Count);
                var way = desk.Graph.Aim(what, at, null, 1).Ways.Single(way => way.Title == desk.Texts[$"node.{kind}.name"] && way.Category == desk.Type(kind).Category && !(kind == "check.fail" && way.Detail.Length > 0));
                way.Do!();
                Assert.Equal((before + 1, nodes + 1, kind), (desk.Session.Current!.Revision, desk.Scenario.Nodes.Count, desk.Scenario.Nodes[^1].Type));
                return desk.Scenario.Nodes[^1].Id;
            }

            void Into(Dragged what, Id<Node> step) => Assert.Single(desk.Graph.Aim(what, On(step), null, 1).Ways).Do!();

            CanvasPoint On(object step) => (step as NodeViewModel ?? desk.Node($"{step}")).Area.Middle;

            // Where a port is only the window knows.
            CanvasPoint At(Id<Node> step, string name)
            {
                var node = desk.Node(step.Value);
                var port = node.Outputs.Single(output => output.Definition.Name == name);
                return port.Anchor = new CanvasPoint(node.Area.Right, node.Location.Y + 40);
            }

            Dragged Message(string key)
            {
                desk.Messages.Search = key;
                return desk.Messages.Rows.Single(row => row.Key == key).Dragged;
            }

            Dragged Kind(string key) => new DraggedType(key, desk.Type(key));
        },
        culture);

    [Fact(Timeout = 15_000)]
    public Task ANoteGoesWhereItIsLetGo() => Desk.SampleAsync(desk =>
    {
        var note = new DraggedNote("Note");
        desk.Graph.Aim(note, Nowhere, null, 10).Ways[0].Do!();
        Assert.Equal((Nowhere, null), (desk.Scenario.Notes[^1].Position, desk.Scenario.Notes[^1].Node));

        var aim = desk.Graph.Aim(note, desk.Node("send").Location, null, 10);
        Assert.Equal("A note about “Send remote command”", aim.Text);
        aim.Ways[0].Do!();
        Assert.Equal(new Id<Node>("send"), desk.Scenario.Notes[^1].Node);
    });

    [Fact(Timeout = 15_000)]
    public Task AStepThatIsLetGoInAFrameIsInIt() => Desk.SampleAsync(desk =>
    {
        var frame = FrameOf(desk, "alarm");
        var place = new CanvasPoint(frame.Area.X + 240, frame.Area.Y + 60);
        var aim = desk.Graph.Aim(new DraggedType("Delay", desk.Type("flow.delay")), place, null, 0);

        Assert.True(frame.IsAimedAt);
        Assert.Equal($"A new step in the frame “{frame.Title}”", aim.Text);
        aim.Ways[0].Do!();
        Assert.Contains(desk.Scenario.Nodes[^1].Id, desk.Scenario.Groups.Single(group => group.Id == frame.Id).Nodes);
    });

    /// <summary>A step that is on the canvas already, and that nothing goes through yet, goes into a line in the same way.</summary>
    [Fact(Timeout = 15_000)]
    public Task AStepIsDraggedIntoALine() => Desk.SampleAsync(desk =>
    {
        var delay = desk.Graph.Add(desk.Type("flow.delay"), Nowhere)!;
        var line = Line(desk, "connect", "hello");
        var revision = desk.Session.Current!.Revision;
        delay.Location = new CanvasPoint(500, 30);

        desk.Graph.AimMove(line, isCopy: false);
        Assert.True(line.IsAimedAt);
        Assert.Equal("It goes between “Connect” and “Establish communications”", desk.Graph.Hint);
        desk.Graph.AimMove(null, isCopy: false);
        Assert.False(line.IsAimedAt);
        Assert.StartsWith("Hold Ctrl", desk.Graph.Hint, StringComparison.Ordinal);

        desk.Graph.EndMove(line);
        Assert.Null(desk.Graph.Hint);
        Assert.Contains(new Edge(new(new("connect"), "selected"), new(delay.Id, "in")), desk.Scenario.Edges);
        Assert.Contains(new Edge(new(delay.Id, "next"), new(new("hello"), "in")), desk.Scenario.Edges);
        Assert.Equal(new CanvasPoint(580, 0), desk.Node(delay.Id.Value).Location);
        Assert.Equal(new CanvasPoint(870, 0), desk.Node("hello").Location);
        Assert.Equal(revision + 1, desk.Session.Current!.Revision);

        // Its note goes with it, and one about a step that made room is where it was beside that.
        desk.Shell.UndoCommand.Execute(null);
        delay = desk.Node(delay.Id.Value);
        desk.Graph.Aim(new DraggedNote("Note"), delay.Location, null, 0).Ways[0].Do!();
        desk.Project.Apply("edit.move", new PutNote(desk.Scenario.Id, desk.Scenario.Notes[^1] with { Position = new CanvasPoint(delay.Location.X + 330, delay.Location.Y) }));
        desk.Graph.Aim(new DraggedNote("Note"), desk.Node("hello").Location, null, 0).Ways[0].Do!();
        var before = desk.Graph.Notes.Where(note => note.IsTied).ToDictionary(note => note.Id, note => (note.Location.X - note.Step!.Location.X, note.Location.Y - note.Step.Location.Y));
        Assert.Equal(2, before.Count);
        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [delay.Id]));
        delay.Location = new CanvasPoint(500, 30);
        desk.Graph.EndMove(Line(desk, "connect", "hello"));
        Assert.Equal(before, desk.Graph.Notes.Where(note => note.IsTied).ToDictionary(note => note.Id, note => (note.Location.X - note.Step!.Location.X, note.Location.Y - note.Step.Location.Y)));

        // One that has its lines keeps them: it is only moved.
        var edges = desk.Scenario.Edges;
        desk.Graph.AimMove(Line(desk, "send", "ended"), isCopy: false);
        Assert.False(Line(desk, "send", "ended").IsAimedAt);
        delay = desk.Node(delay.Id.Value);
        delay.Location = new CanvasPoint(200, 330);
        desk.Graph.EndMove(Line(desk, "send", "ended"));
        Assert.Equal(edges, desk.Scenario.Edges);
        Assert.Equal(new CanvasPoint(200, 330), desk.Scenario.FindNode(delay.Id)!.Position);
    });

    /// <summary>With the key held down what was dragged stays, and a copy is where it was let go.</summary>
    [Fact(Timeout = 15_000)]
    public Task ACopyIsLeftWhereSomethingIsLetGo() => Desk.SampleAsync(desk =>
    {
        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [new("alarm"), new("stop")]));
        var (alarm, stop, count) = (desk.Node("alarm"), desk.Node("stop"), desk.Scenario.Nodes.Count);
        var (was, revision) = (alarm.Location, desk.Session.Current!.Revision);

        foreach (var node in new[] { alarm, stop })
        {
            node.Location = new CanvasPoint(node.Location.X + 100, node.Location.Y + 400);
        }

        desk.Graph.EndMove(null, isCopy: true);
        Assert.Equal(was, desk.Node("alarm").Location);
        Assert.Equal(was, desk.Scenario.FindNode(new("alarm"))!.Position);
        Assert.Equal(count + 2, desk.Scenario.Nodes.Count);
        Assert.Equal(revision + 1, desk.Session.Current!.Revision);

        var copies = desk.Graph.Nodes.Where(node => node.IsSelected).ToList();
        Assert.Equal(new CanvasPoint(was.X + 100, was.Y + 400), copies[0].Location);
        Assert.Contains(new Edge(new(copies[0].Id, "next"), new(copies[1].Id, "in")), desk.Scenario.Edges);

        // All steps of the frame were copied, and so is the frame.
        Assert.Contains(desk.Scenario.Groups, group => group.Nodes.SequenceEqual(copies.Select(copy => copy.Id)));

        // A frame that somebody carries as well, and one that has not moved is no copy.
        var frame = FrameOf(desk, "stop");
        desk.Graph.BeginCarry(frame);
        desk.Graph.Carry(0, 900);
        desk.Graph.EndCarry(isCopy: true);
        Assert.Equal(count + 4, desk.Scenario.Nodes.Count);
        Assert.Equal(was, desk.Scenario.FindNode(new("alarm"))!.Position);
        desk.Graph.BeginCarry(FrameOf(desk, "stop"));
        desk.Graph.EndCarry(isCopy: true);
        Assert.Equal(count + 4, desk.Scenario.Nodes.Count);
    });

    /// <summary>Nobody has to hit a port that is a few points wide.</summary>
    [Fact(Timeout = 15_000)]
    public Task ALineThatIsLetGoOnAStepFindsItsPort() => Desk.SampleAsync(desk =>
    {
        var log = desk.Graph.Add(desk.Type("check.log"), Nowhere)!;
        var from = desk.Node("say-ended").Outputs.Single(port => port.Definition.Name == "next");

        desk.Graph.Pending.Source = from;
        desk.Graph.Pending.Over = desk.Node(log.Id.Value);
        Assert.Null(desk.Graph.Pending.Refusal);
        Assert.True(desk.Node(log.Id.Value).Inputs[0].IsAimedAt);
        desk.Graph.Pending.Over = null;
        Assert.False(desk.Node(log.Id.Value).Inputs[0].IsAimedAt);
        desk.Graph.EndLineCommand.Execute((from, (object)desk.Node(log.Id.Value)));
        Assert.Contains(new Edge(from.Reference, new(log.Id, "in")), desk.Scenario.Edges);

        // A machine goes in nowhere here, and that is said before the button is up.
        var machine = desk.Graph.Add(desk.Type("data.endpoint"), new CanvasPoint(3000, 3500))!;
        var given = machine.Outputs.Single();
        desk.Graph.Pending.Source = given;
        desk.Graph.Pending.Over = desk.Node(log.Id.Value);
        Assert.Equal("“Log” has no port for this line.", desk.Graph.Pending.Refusal);
        var before = desk.Session.Current!.Revision;
        desk.Graph.EndLineCommand.Execute((given, (object)desk.Node(log.Id.Value)));
        Assert.Equal(before, desk.Session.Current!.Revision);

        // Beside everything it asks what comes next, as before.
        var asked = 0;
        desk.Graph.SearchWanted += (_, _) => asked++;
        desk.Graph.EndLineCommand.Execute((given, (object)desk.Graph));
        Assert.Equal(1, asked);
    });

    /// <summary>What comes out of a folder is asked for with each move of the mouse, so what is no project is known by its name or by one file.</summary>
    [Fact]
    public void AProjectIsKnownBeforeItIsOpened()
    {
        var folder = Directory.CreateTempSubdirectory("studio");

        try
        {
            Assert.False(ShellViewModel.IsProject(folder.FullName));
            Assert.True(ShellViewModel.IsProject(Path.Combine(folder.FullName, "Line 1.SGSPKG")));
            Assert.False(ShellViewModel.IsProject(Path.Combine(folder.FullName, "notes.txt")));

            File.WriteAllText(Path.Combine(folder.FullName, "project.json"), "{}");
            Assert.True(ShellViewModel.IsProject(folder.FullName));
            Assert.True(ShellViewModel.IsProject(Path.Combine(folder.FullName, "project.json")));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact(Timeout = 15_000)]
    public Task ATableOfAMachineTakesWhatAnotherOneHas() => Desk.SampleAsync(desk =>
    {
        var (pressure, lot, ended) = (Row(desk.Machine.Variables, 0), Row(desk.Machine.Variables, 1), Row(desk.Machine.Events, 1));
        var events = desk.Machine.Events;

        Assert.False(events.Aim(lot, events.Rows[1]).IsGood);
        Assert.Equal("CEID 102 ProcessEnd has VID 2001 LotId already", events.Aim(lot, events.Rows[1]).Text);
        events.Aim(pressure, events.Rows[1]).Ways[0].Do!();
        Assert.Equal([2001u, 1001u], Machine(desk).Events[1].Variables);

        // Beside the rows a report begins, and on one it gets longer.
        var reports = desk.Machine.Reports;
        reports.Aim(lot, null).Ways[0].Do!();
        Assert.Equal(new ReportDefinition { Id = 1, Variables = [2001] }, Machine(desk).Reports.Single());
        reports.Aim(pressure, reports.Rows[0]).Ways[0].Do!();
        Assert.Equal([2001u, 1001u], Machine(desk).Reports.Single().Variables);

        var aim = desk.Machine.Alarms.Aim(ended, desk.Machine.Alarms.Rows[0]);
        Assert.Equal(["When the alarm is set", "When the alarm is cleared"], aim.Ways.Select(way => way.Title));
        aim.Ways[1].Do!();
        Assert.Equal((null, 102u), (Machine(desk).Alarms[0].SetEvent, Machine(desk).Alarms[0].ClearEvent));

        // An event is no variable, and nothing goes where it means nothing.
        Assert.False(events.Aim(ended, events.Rows[0]).IsGood);
        Assert.False(desk.Machine.Commands.Aim(pressure, desk.Machine.Commands.Rows[0]).IsGood);
        Assert.False(reports.Aim(new DraggedPart("theirs", new("another"), MachinePart.Variable, 1001), null).IsGood);
    });

    private static EquipmentDefinition Machine(Desk desk) => desk.Session.Current!.Project.FindEndpoint(Etcher)!.Definition;

    private static Dragged Row(DefinitionTable table, int index) => table.Rows[index].Dragged!;

    private static Node Of(Desk desk, Id<Node> id) => desk.Scenario.FindNode(id)!;

    private static EdgeViewModel Line(Desk desk, string from, string to) => desk.Graph.Edges.Single(edge => edge.Source.Node.Id.Value == from && edge.Target.Node.Id.Value == to);

    private static GroupViewModel FrameOf(Desk desk, string step) => desk.Graph.Groups.Single(frame => frame.Model.Nodes.Contains(new Id<Node>(step)));

    private static IAimedAt? Aimed(Desk desk, Dragged what, CanvasPoint at)
    {
        desk.Graph.Aim(what, at, null, 10);
        return desk.Graph.Nodes.SelectMany(node => node.Inputs.Concat(node.Outputs)).FirstOrDefault(port => port.IsAimedAt);
    }

    /// <summary>Gives the kinds of steps that something can become, by making each of them.</summary>
    private static List<string> Kinds(Desk desk, Dragged what)
    {
        List<string> kinds = [];

        for (var index = 0; index < desk.Graph.Aim(what, Nowhere, null, 0).Ways.Count; index++)
        {
            desk.Graph.Aim(what, Nowhere, null, 0).Ways[index].Do!();
            kinds.Add(desk.Scenario.Nodes[^1].Type);
            desk.Shell.UndoCommand.Execute(null);
        }

        return kinds;
    }

    private static GroupValue Linked(int id, params int[] reports) => new([new("event", id), new("reports", new ListValue([.. reports.Select(report => (ParameterValue)report)]))]);

    private static GroupValue Report(int id, params int[] variables) => new([new("id", id), new("variables", new ListValue([.. variables.Select(variable => (ParameterValue)variable)]))]);
}
