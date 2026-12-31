// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Floor;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Inspector;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Presentation.Texts;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>What is selected, what goes on, for how long it still does, and when something was: whether somebody can see it.</summary>
public sealed class SeeingTests
{
    private static readonly Id<Link> Link = new("mes-etch-01");

    /// <summary>One scenario is on the canvas, whatever is selected, and the list says which.</summary>
    [Fact(Timeout = 15_000)]
    public Task TheListSaysWhichScenarioIsOnTheCanvas() => Desk.SampleAsync(desk =>
    {
        Assert.Equal([true], desk.Tree.Scenarios.Select(row => row.IsShown));
        Assert.False(desk.Tree.Scenarios[0].IsSelected);

        desk.Tree.AddScenarioCommand.Execute(null);
        Assert.Equal([false, true], desk.Tree.Scenarios.Select(row => row.IsShown));

        desk.Tree.SelectCommand.Execute(desk.Tree.Endpoints[1]);
        Assert.Equal([false, true], desk.Tree.Scenarios.Select(row => row.IsShown));
        Assert.DoesNotContain(desk.Tree.Endpoints, row => row.IsShown);

        desk.Tree.SelectCommand.Execute(desk.Tree.Scenarios[0]);
        Assert.Equal([true, false], desk.Tree.Scenarios.Select(row => row.IsShown));

        // The guide shows another one without selecting it.
        desk.Graph.Show(desk.Project.Project!.Scenarios[1].Id);
        Assert.Equal([false, true], desk.Tree.Scenarios.Select(row => row.IsShown));
    });

    [Fact(Timeout = 15_000)]
    public Task TheListSaysWhatTheSelectionIsAbout() => Desk.SampleAsync(desk =>
    {
        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [new("say-started")]));
        Assert.Equal([(false, false), (false, true)], desk.Tree.Endpoints.Select(row => (row.IsSelected, row.IsAbout)));

        // What is selected itself is not about itself.
        desk.Selection.Select(new SelectedEndpoint(new("etch-01")));
        Assert.Equal([(false, false), (true, false)], desk.Tree.Endpoints.Select(row => (row.IsSelected, row.IsAbout)));

        desk.Selection.Select(new SelectedEvent(1, null, null, Link));
        Assert.Equal((false, true), (desk.Tree.Links[0].IsSelected, desk.Tree.Links[0].IsAbout));
        Assert.True(desk.Floor.Routes[0].IsSelected);
        Assert.DoesNotContain(desk.Tree.Endpoints, row => row.IsSelected || row.IsAbout);
    });

    [Fact(Timeout = 15_000)]
    public Task ALineIsSelectedAndDeleted() => Desk.SampleAsync(desk =>
    {
        var line = Line(desk, "etch");
        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [new("send")]));
        desk.Graph.SelectedLine = line;

        Assert.True(line.IsSelected);
        Assert.Equal(new SelectedEdge(desk.Scenario.Id, line.Model), desk.Selection.Current);
        Assert.DoesNotContain(desk.Graph.Nodes, node => node.IsSelected);
        var page = Assert.IsType<EdgePage>(desk.Inspector.Page);
        Assert.Equal(("Delay · Next", "Trigger event · In"), (page.From, page.To));

        // The key deletes what is selected, and that is the line and no step.
        var steps = desk.Scenario.Nodes.Count;
        desk.Graph.DeleteCommand.Execute(null);
        Assert.DoesNotContain(line.Model, desk.Scenario.Edges);
        Assert.Equal((steps, (EdgeViewModel?)null), (desk.Scenario.Nodes.Count, desk.Graph.SelectedLine));
        Assert.IsNotType<EdgePage>(desk.Inspector.Page);

        desk.Shell.UndoCommand.Execute(null);
        Assert.Contains(line.Model, desk.Scenario.Edges);

        // A step that is selected takes the selection from the line.
        desk.Graph.SelectedLine = Line(desk, "etch");
        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [new("etch")]));
        Assert.Null(desk.Graph.SelectedLine);
        Assert.DoesNotContain(desk.Graph.Edges, edge => edge.IsSelected);
    });

    /// <summary>A step that waits counts down on the canvas, and the machine that it is about on the floor.</summary>
    [Fact(Timeout = 15_000)]
    public Task AStepThatWaitsCountsDown() => RunningAsync(async (desk, run) =>
    {
        var etch = desk.Node("etch");
        await HappensAsync(desk, run, 2, stamp => new NodeWaiting(stamp, TimeSpan.FromSeconds(5)), "etch");
        Assert.Equal(("3.0 s left", 0d, true), (etch.Countdown, etch.WaitPart, etch.HasEnd));

        await PassAsync(desk, run, 3.5, () => etch.Countdown == "1.5 s left");
        Assert.Equal(0.5, etch.WaitPart);
        Assert.Equal((0.5, "1.5 s"), (desk.Floor.Stations[1].WorkPart, desk.Floor.Stations[1].WorkText));
        Assert.Null(desk.Floor.Stations[0].WorkPart);

        // It is over a little late on a busy computer. Nothing counts below nothing.
        await PassAsync(desk, run, 6, () => etch.Countdown == "0.0 s left");
        Assert.Equal((1, 1d), (etch.WaitPart, desk.Floor.Stations[1].WorkPart));

        await HappensAsync(desk, run, 6, stamp => new NodeFinished(stamp, "next"), "etch");
        Assert.Equal((null, 0d, false), (etch.Countdown, etch.WaitPart, etch.HasEnd));
        Assert.Equal((null, string.Empty), (desk.Floor.Stations[1].WorkPart, desk.Floor.Stations[1].WorkText));
    });

    [Fact(Timeout = 15_000)]
    public Task AWaitWithoutAnEndCountsUp() => RunningAsync(async (desk, run) =>
    {
        var commanded = desk.Node("commanded");
        await HappensAsync(desk, run, 1, stamp => new NodeWaiting(stamp, null), "commanded");
        Assert.Equal(("waiting 0.0 s", false), (commanded.Countdown, commanded.HasEnd));

        await PassAsync(desk, run, 66, () => commanded.Countdown == "waiting 1:05");
        Assert.Equal(0, commanded.WaitPart);

        // With the end of the run nobody waits any more.
        await HappensAsync(desk, run, 67, stamp => new RunEnded(stamp, new RunResult(RunOutcome.Stopped)));
        Assert.Null(commanded.Countdown);
    });

    /// <summary>While the host waits no machine is at work, and a delay after what the host does is no work of a machine either.</summary>
    [Fact(Timeout = 15_000)]
    public Task OnlyWhatAMachineDoesIsItsWork() => RunningAsync(async (desk, run) =>
    {
        await HappensAsync(desk, run, 1, stamp => new NodeWaiting(stamp, TimeSpan.FromSeconds(60)), "ended");
        Assert.Equal("59.0 s left", desk.Node("ended").Countdown);

        await HappensAsync(desk, run, 1, stamp => new NodeWaiting(stamp, TimeSpan.FromSeconds(5)), "warm-up");
        Assert.Equal([null, null], desk.Floor.Stations.Select(station => station.WorkPart));

        // Nor is it work to wait for the answer to an event.
        await HappensAsync(desk, run, 1, stamp => new NodeWaiting(stamp, TimeSpan.FromSeconds(10)), "say-ended");
        Assert.Equal([null, null], desk.Floor.Stations.Select(station => station.WorkPart));

        // The other delay is still after what the machine does.
        await HappensAsync(desk, run, 1, stamp => new NodeWaiting(stamp, TimeSpan.FromSeconds(5)), "etch");
        Assert.Equal([null, 0d], desk.Floor.Stations.Select(station => station.WorkPart));
    },
    desk =>
    {
        // Now the delay comes after an alarm that the host is told of.
        desk.Project.Apply("edit.disconnect", new Disconnect(desk.Scenario.Id, Line(desk, "commanded").Model));
        desk.Project.Apply("edit.disconnect", new Disconnect(desk.Scenario.Id, Line(desk, "alarm").Model));
        desk.Project.Apply("edit.connect", new Connect(desk.Scenario.Id, new Edge(new PortRef(new("alarm"), "next"), new PortRef(new("warm-up"), "in"))));
    });

    [Fact(Timeout = 15_000)]
    public Task ALineMovesForAMoment() => RunningAsync(async (desk, run) =>
    {
        var line = Line(desk, "etch");
        await HappensAsync(desk, run, 1, stamp => new NodeFinished(stamp, "next"), "etch");
        Assert.Equal((true, true), (line.IsTaken, line.IsFlowing));
        Assert.Single(desk.Graph.Edges, edge => edge.IsFlowing);

        // One that is taken later moves for as long as the first did, and the first no longer because of it.
        desk.Time.Advance(TimeSpan.FromMilliseconds(500));
        var other = Line(desk, "warm-up");
        await HappensAsync(desk, run, 1.5, stamp => new NodeFinished(stamp, "next"), "warm-up");
        desk.Time.Advance(TimeSpan.FromMilliseconds(400));
        await Desk.UntilAsync(() => !line.IsFlowing);
        Assert.Equal((true, true), (line.IsTaken, other.IsFlowing));

        desk.Time.Advance(TimeSpan.FromMilliseconds(500));
        await Desk.UntilAsync(() => !other.IsFlowing);
        Assert.True(other.IsTaken);
    });

    [Theory(Timeout = 15_000)]
    [InlineData(TraceTime.Clock, "14:32:08.250", "waits, until 14:32:11.000 at most")]
    [InlineData(TraceTime.Short, "14:32:08", "waits, until 14:32:11 at most")]
    [InlineData(TraceTime.Elapsed, "00:01.250", "waits, until 00:04.000 at most")]
    public Task TheTraceHasTheTimeOnTheWall(TraceTime shown, string time, string text) => RunningAsync(async (desk, run) =>
    {
        desk.Trace.ShowsSteps = true;
        await HappensAsync(desk, run, 1.25, stamp => new NodeWaiting(stamp, TimeSpan.FromSeconds(4)), "etch");
        Assert.Equal((TraceTime.Clock, "14:32:08.250"), (desk.Trace.ShownTime, desk.Trace.Rows[0].Time));

        desk.Trace.ShowTimeCommand.Execute(shown);
        Assert.Equal((time, text), (desk.Trace.Rows[0].Time, desk.Trace.Rows[0].Text));
        Assert.Equal("2026-12-31 14:32:08.250\n+1.250 s", desk.Trace.Rows[0].TimeTip);
        Assert.Equal([shown == TraceTime.Clock, shown == TraceTime.Short, shown == TraceTime.Elapsed], [desk.Trace.IsClock, desk.Trace.IsShort, desk.Trace.IsElapsed]);

        // It is the same the next time that Studio starts.
        using var next = new TraceViewModel(desk.Get<RunFeed>(), desk.Selection, desk.Texts, desk.Get<IFrameReader>(), desk.Settings, desk.Time);
        Assert.Equal(shown, next.ShownTime);
    });

    [Fact(Timeout = 15_000)]
    public Task ATimeThatNobodyKnowsIsTheClock() => RunningAsync((desk, _) =>
    {
        desk.Settings.TraceTime = "Sundial";
        using var trace = new TraceViewModel(desk.Get<RunFeed>(), desk.Selection, desk.Texts, desk.Get<IFrameReader>(), desk.Settings, desk.Time);
        Assert.Equal(TraceTime.Clock, trace.ShownTime);
        return Task.CompletedTask;
    });

    /// <summary>What somebody did by hand is no step, and the line for it says what it was and with which machine.</summary>
    [Fact(Timeout = 15_000)]
    public Task ALineSaysWhatWasDoneByHand() => RunningAsync(async (desk, run) =>
    {
        await HappensAsync(desk, run, 0, stamp => new DoneByHand(stamp, By("equipment.trigger-event", new Field("event", 102))));
        await HappensAsync(desk, run, 0, stamp => new DoneByHand(stamp, By("fault.cut-cable")));
        Assert.Equal(["By hand · Trigger event: 102 ProcessEnd", "By hand · Cut the cable"], desk.Trace.Rows.Select(row => row.Text));
        Assert.All(desk.Trace.Rows, row => Assert.Equal(("ETCH-01", string.Empty, TraceKind.Log), (row.From, row.Step, row.Kind)));

        static Node By(string type, params ValueList<Field> fields) => new() { Id = new("by-hand"), Type = type, Endpoint = new("etch-01"), Parameters = fields };
    });

    [Fact(Timeout = 15_000)]
    public Task TheTraceIsPutInOrder() => RunningAsync(async (desk, run) =>
    {
        await SayAsync(EndpointRole.Host, 10, 3);
        await HappensAsync(desk, run, 0, stamp => new LogWritten(stamp, "b"));
        await SayAsync(EndpointRole.Equipment, 2, 42);
        await SayAsync(EndpointRole.Host, 2, 41);
        await SayAsync(EndpointRole.Equipment, 10, 3);
        Assert.Equal((TraceColumn.Time, false, TraceEnd.Bottom), (desk.Trace.SortedBy, desk.Trace.IsDescending, desk.Trace.Newest));

        // By the numbers, of two that are the same the older one first, and what has no name is below.
        desk.Trace.SortCommand.Execute(TraceColumn.Name);
        Assert.Equal(["4 S2F41", "3 S2F42", "1 S10F3", "5 S10F3", "2 "], Rows());
        Assert.Equal(TraceEnd.Anywhere, desk.Trace.Newest);

        // What comes now goes where it belongs.
        await SayAsync(EndpointRole.Host, 6, 12);
        await HappensAsync(desk, run, 0, stamp => new LogWritten(stamp, "a"));
        Assert.Equal(["4 S2F41", "3 S2F42", "6 S6F12", "1 S10F3", "5 S10F3", "2 ", "7 "], Rows());

        desk.Trace.SortCommand.Execute(TraceColumn.Name);
        Assert.Equal(["1 S10F3", "5 S10F3", "6 S6F12", "3 S2F42", "4 S2F41", "2 ", "7 "], Rows());

        desk.Trace.SortCommand.Execute(TraceColumn.From);
        Assert.Equal(["3 S2F42", "5 S10F3", "1 S10F3", "4 S2F41", "6 S6F12", "2 ", "7 "], Rows());

        // The newest is on top when the time goes the other way, and stays there.
        desk.Trace.SortCommand.Execute(TraceColumn.Time);
        desk.Trace.SortCommand.Execute(TraceColumn.Time);
        Assert.Equal((TraceColumn.Time, true, TraceEnd.Top), (desk.Trace.SortedBy, desk.Trace.IsDescending, desk.Trace.Newest));
        await SayAsync(EndpointRole.Host, 1, 1);
        Assert.Equal(["8 S1F1", "7 ", "6 S6F12"], Rows().Take(3));

        // The line that is selected is so wherever it goes.
        desk.Trace.Selected = desk.Trace.Rows[0];
        desk.Trace.SortCommand.Execute(TraceColumn.Text);
        Assert.Equal("S1F1", desk.Trace.Selected?.Name);
        Assert.Contains(desk.Trace.Selected!, desk.Trace.Rows);

        IEnumerable<string> Rows() => desk.Trace.Rows.Select(row => $"{row.Event.Sequence} {row.Name}");
        Task SayAsync(EndpointRole from, byte stream, byte function) => HappensAsync(desk, run, 0, stamp => FloorTests.Frame(from, stream, function) with { Stamp = stamp });
    });

    /// <summary>However long a run is the list is not longer than somebody can read, and what goes is what is oldest.</summary>
    [Theory(Timeout = 30_000)]
    [InlineData(TraceColumn.Time, 0)]
    [InlineData(TraceColumn.Time, 1)]
    [InlineData(TraceColumn.Text, 0)]
    public Task TheOldestLinesGo(TraceColumn column, int again) => RunningAsync(async (desk, run) =>
    {
        const int Most = 20_000;

        if (column != TraceColumn.Time || again > 0)
        {
            desk.Trace.SortCommand.Execute(column);
        }

        for (var line = 0; line < Most + 5; line++)
        {
            run.Add(stamp => new LogWritten(stamp, line % 2 == 0 ? "even" : "odd"));
        }

        await Desk.UntilAsync(() => desk.Trace.Rows.Any(row => row.Event.Sequence == Most + 5));
        Assert.Equal(Most, desk.Trace.Rows.Count);
        Assert.Equal(6, desk.Trace.Rows.Min(row => row.Event.Sequence));
    });

    /// <summary>A run that was paused, or is not as fast as time, has a clock of its own. Somebody who reads its times has to know.</summary>
    [Fact(Timeout = 15_000)]
    public Task AClockThatIsNotTheOneOnTheWallIsNamed() => RunningAsync(async (desk, run) =>
    {
        Assert.False(desk.Run.IsClockItsOwn);

        run.Elapsed = TimeSpan.FromSeconds(1);
        desk.Time.Advance(TimeSpan.FromSeconds(1));
        await Desk.UntilAsync(() => desk.Run.Elapsed == "00:01.0");
        Assert.False(desk.Run.IsClockItsOwn);

        run.Elapsed = TimeSpan.FromSeconds(11);
        desk.Time.Advance(TimeSpan.FromSeconds(1));
        await Desk.UntilAsync(() => desk.Run.Elapsed == "00:11.0");
        Assert.True(desk.Run.IsClockItsOwn);

        // The times in the trace are still those of that clock when all is over, and the one on the wall comes to them.
        await HappensAsync(desk, run, 11, stamp => new RunEnded(stamp, new RunResult(RunOutcome.Passed)));
        desk.Time.Advance(TimeSpan.FromSeconds(9));
        desk.Shell.Language = desk.Shell.Languages.Single(language => language != desk.Shell.Language);
        Assert.Equal((true, "Đạt"), (desk.Run.IsClockItsOwn, desk.Run.Status));

        desk.Run.StartCommand.Execute(null);
        await Desk.UntilAsync(() => desk.Trace.Rows.Count == 0);
        Assert.False(desk.Run.IsClockItsOwn);
    },
    isNow: true);

    [Fact(Timeout = 15_000)]
    public Task WhatIsUnderThePointerIsMarked() => Desk.SampleAsync(desk =>
    {
        var floor = desk.Floor;
        floor.Resize(900, 400);
        Assert.Equal(FloorTarget.Station, floor.PointAt(On(floor.Stations[1].Area.Centre, 1)));
        Assert.Equal([false, true], floor.Stations.Select(station => station.IsPointedAt));

        Assert.Equal(FloorTarget.Link, floor.PointAt(On(floor.Routes[0].Way.At(0.5), 0)));
        Assert.Equal((false, true), (floor.Stations[1].IsPointedAt, floor.Routes[0].IsPointedAt));

        // To point is not to select.
        Assert.Null(desk.Selection.Current);
        Assert.False(floor.Routes[0].IsSelected);

        Assert.Equal(FloorTarget.Nothing, floor.PointAt(new(1, 1)));
        Assert.False(floor.Routes[0].IsPointedAt);

        floor.PointAt(On(floor.Stations[0].Area.Centre, 1));
        Assert.Equal(FloorTarget.Nothing, floor.PointAt(null));
        Assert.DoesNotContain(floor.Stations, station => station.IsPointedAt);

        ScreenPoint On(FloorPoint at, double height) => floor.Camera.Project(at.X, height, at.Z);
    });

    [Theory]
    [InlineData("en-US", 0, "0.0 s")]
    [InlineData("vi-VN", 2.44, "2,4 s")]
    [InlineData("en-US", 59.9, "59.9 s")]
    [InlineData("en-US", 65, "1:05")]
    [InlineData("vi-VN", 3723, "1:02:03")]
    public async Task ALengthIsShort(string culture, double seconds, string expected) => await Desk.EmptyAsync(
        desk =>
        {
            Assert.Equal(expected, desk.Texts.Length(TimeSpan.FromSeconds(seconds)));
            return Task.CompletedTask;
        },
        culture);

    private static EdgeViewModel Line(Desk desk, string from) => desk.Graph.Edges.Single(edge => edge.Model.From.Node.Value == from);

    /// <summary>Runs a test on a run that goes on, seven hours east of Greenwich.</summary>
    private static Task RunningAsync(Func<Desk, ScriptedRun, Task> test, Action<Desk>? before = null, bool isNow = false) => Desk.ScriptedAsync(async (desk, runs) =>
    {
        desk.Time.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(7), "test", "test"));
        before?.Invoke(desk);

        if (isNow)
        {
            runs.Clock = desk.Time.GetUtcNow;
        }

        desk.Run.StartCommand.Execute(null);
        await Desk.UntilAsync(() => desk.Run.IsRunning);
        await test(desk, runs.Last!);
    });

    /// <summary>Lets something happen, and waits until the window knows of it.</summary>
    private static async Task HappensAsync(Desk desk, ScriptedRun run, double seconds, Func<TraceStamp, TraceEvent> make, string? node = null)
    {
        var at = TimeSpan.FromSeconds(seconds);
        var arrived = false;
        desk.Get<RunFeed>().Arrived += Note;
        run.Elapsed = at;
        run.Add(stamp => make(stamp with { At = at, Node = node is null ? null : new NodeRef(desk.Scenario.Id, new(node)) }));
        await Desk.UntilAsync(() => arrived);
        desk.Get<RunFeed>().Arrived -= Note;

        void Note(object? sender, TraceArrivedEventArgs e) => arrived = true;
    }

    /// <summary>Lets the clock of the run go on, without anything that happens.</summary>
    private static async Task PassAsync(Desk desk, ScriptedRun run, double seconds, Func<bool> isShown)
    {
        run.Elapsed = TimeSpan.FromSeconds(seconds);
        desk.Time.Advance(TimeSpan.FromMilliseconds(100));
        await Desk.UntilAsync(isShown);
    }
}
