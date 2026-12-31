// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Samples;
using Barbatos.SecsGemStudio.Running;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>Where a run stands still: how somebody says it, and how they see it.</summary>
public sealed class StoppingTests
{
    [Fact(Timeout = 15_000)]
    public Task ABreakpointIsPutAtWhatIsSelected() => Desk.SampleAsync(async desk =>
    {
        var revision = desk.Session.Current!.Revision;
        Select(desk, "start", "connect", "body");
        Toggle(desk);

        // Nothing comes by a step that only gives a value.
        Assert.Equal(["connect", "start"], Broken(desk));

        // As long as one of them has none, all of them get one.
        Select(desk, "connect", "hello");
        Assert.False(desk.Graph.IsSelectionBroken);
        Toggle(desk);
        Assert.Equal(["connect", "hello", "start"], Broken(desk));
        Assert.True(desk.Graph.IsSelectionBroken);
        Toggle(desk);
        Assert.Equal(["start"], Broken(desk));
        desk.Graph.RemoveBreakpointCommand.Execute(desk.Node("start"));
        Assert.Empty(Broken(desk));
        Select(desk, "body");
        Toggle(desk);
        Assert.Empty(desk.Get<IBreakpoints>().All);

        // It is nothing of the project's: there is nothing to save, and nothing to take back.
        Assert.Equal((revision, false), (desk.Session.Current!.Revision, desk.Shell.UndoCommand.CanExecute(null)));

        // A step that comes back has what it had. In another project there is none.
        Select(desk, "connect");
        Toggle(desk);
        desk.Graph.DeleteCommand.Execute(null);
        Assert.False(desk.Graph.HasBreakpoints);
        desk.Shell.UndoCommand.Execute(null);
        Assert.Equal(["connect"], Broken(desk));
        Assert.True(desk.Graph.HasBreakpoints);
        desk.Session.New(LotStartSample.Make(desk.Texts));
        await Desk.UntilAsync(() => !desk.Node("connect").HasBreakpoint);
        Assert.Empty(desk.Get<IBreakpoints>().All);
    });

    [Fact(Timeout = 15_000)]
    public Task TheMenuHasIt() => Desk.SampleAsync(desk =>
    {
        Assert.DoesNotContain("Remove all breakpoints", MenuTests.Titles(desk.On(null)));
        MenuTests.Do(desk.On(desk.Node("connect")), "Breakpoint");
        Assert.Equal(["connect"], Broken(desk));
        Assert.True(desk.On(desk.Node("connect")).Single(entry => entry.Title == "Breakpoint").IsChecked);
        Assert.False(desk.On(desk.Node("hello")).Single(entry => entry.Title == "Breakpoint").IsChecked);

        MenuTests.Do(desk.On(null), "Remove all breakpoints");
        Assert.Empty(Broken(desk));

        Assert.DoesNotContain("Breakpoint", MenuTests.Titles(desk.On(desk.Node("body"))));
        Assert.DoesNotContain("Run to here", MenuTests.Titles(desk.On(desk.Node("body"))));
        Select(desk, "body", "reported-lot");
        Assert.DoesNotContain("Breakpoint", MenuTests.Titles(desk.On(desk.Node("body"))));
    });

    [Fact(Timeout = 30_000)]
    public Task ARunStandsWhereSomebodyWantsIt() => Desk.SampleAsync(async desk =>
    {
        List<CanvasItemViewModel?> shown = [];
        desk.Graph.ShowPlace += (_, e) => shown.Add(e.Item);
        Select(desk, "hello");
        Toggle(desk);
        Select(desk, "etch");

        desk.Run.StartCommand.Execute(null);
        await desk.PassAsync(() => desk.Node("hello").IsNext);
        Assert.Equal((true, "Paused before “Establish communications”"), (desk.Run.IsPaused, desk.Run.Status));
        Assert.Equal([desk.Node("hello")], shown);
        Assert.Equal(["hello"], Next(desk));
        Assert.Equal((NodeActivity.None, 4), (desk.Node("hello").Activity, desk.Node("hello").Layer));

        // Whoever is working on another step is not taken away from it.
        Assert.Equal(new SelectedNodes(desk.Scenario.Id, [new("etch")]), desk.Selection.Current);

        desk.Run.StepCommand.Execute(null);
        await desk.PassAsync(() => desk.Node("online").IsNext);
        Assert.Equal((false, NodeActivity.Done), (desk.Node("hello").IsNext, desk.Node("hello").Activity));

        // From here to a step further on, once.
        Select(desk, "send");
        MenuTests.Do(desk.On(desk.Node("send")), "Run to here");
        Assert.Equal((false, "Running"), (desk.Run.IsPaused, desk.Run.Status));
        await desk.PassAsync(() => desk.Node("send").IsNext);
        Assert.Equal(["online", "send"], shown.Skip(1).Select(item => ((NodeViewModel)item!).Id.Value));

        // What is put there while a run goes on counts for that run.
        Select(desk, "passed");
        Toggle(desk);
        desk.Run.PauseCommand.Execute(null);
        Assert.Empty(Next(desk));
        await desk.PassAsync(() => desk.Node("passed").IsNext);

        // One that is stopped stands nowhere.
        desk.Run.StopCommand.Execute(null);
        await desk.FinishAsync();
        Assert.Empty(Next(desk));
        Assert.Equal("Stopped", desk.Run.Status);
    });

    [Fact(Timeout = 30_000)]
    public Task ARunBeginsWithWhereItIsToStand() => Desk.SampleAsync(async desk =>
    {
        // It takes one step to say where.
        Select(desk, "hello", "online");
        desk.Run.RunToHereCommand.Execute(null);
        Select(desk, "body");
        desk.Run.RunToHereCommand.Execute(null);
        Assert.Null(desk.Get<IRunControl>().Current);

        Select(desk, "hello");
        desk.Run.RunToHereCommand.Execute(null);
        await desk.PassAsync(() => desk.Node("hello").IsNext);
        Assert.Equal((true, NodeActivity.Done), (desk.Run.IsPaused, desk.Node("connect").Activity));
        Assert.Empty(desk.Get<IBreakpoints>().All);
        desk.Run.StopCommand.Execute(null);
        await desk.FinishAsync();
    });

    /// <summary>A run goes from one scenario into another, and the canvas goes with it to where it stands.</summary>
    [Theory(Timeout = 15_000)]
    [InlineData(RunOutcome.Passed, true)]
    [InlineData(RunOutcome.Stopped, true)]
    [InlineData(RunOutcome.Failed, false)]
    public Task TheCanvasGoesAlong(RunOutcome outcome, bool isBack) => Desk.ScriptedAsync(async (desk, runs) =>
    {
        var outer = desk.Scenario.Id;
        desk.Tree.AddScenarioCommand.Execute(null);
        var inner = desk.Scenario;
        desk.Graph.Show(outer);
        desk.Run.StartCommand.Execute(null);
        await Desk.UntilAsync(() => desk.Run.IsRunning);
        var run = runs.Last!;

        run.Stand(new NodeRef(outer, new("send")), new NodeRef(outer, new("etch")));
        await Desk.UntilAsync(() => desk.Run.IsPaused);
        Assert.Equal("Paused before “Send remote command” and 1 more", desk.Run.Status);
        Assert.Equal(["etch", "send"], Next(desk));

        run.Stand(new NodeRef(inner.Id, inner.Nodes[0].Id));
        await Desk.UntilAsync(() => desk.Scenario.Id == inner.Id);
        Assert.True(desk.Graph.Nodes[0].IsNext);

        // Somebody who looks at the other one meanwhile is left alone until it stands somewhere else, and sees there what is there.
        desk.Graph.Show(outer);
        run.Stand(new NodeRef(inner.Id, inner.Nodes[0].Id));
        await Desk.SettleAsync();
        Assert.Equal((outer, 0), (desk.Scenario.Id, Next(desk).Length));
        desk.Graph.Show(inner.Id);
        Assert.True(desk.Graph.Nodes[0].IsNext);

        // The next run is to be of the scenario that somebody has run, and not of the one that it led to.
        run.Stand();
        run.Add(stamp => new RunEnded(stamp, new RunResult(outcome)));
        await Desk.UntilAsync(() => !desk.Run.IsRunning);
        Assert.Equal(isBack ? outer : inner.Id, desk.Scenario.Id);
    });

    [Fact(Timeout = 15_000)]
    public Task SomebodyWhoWentThereThemselvesStays() => Desk.ScriptedAsync(async (desk, runs) =>
    {
        var outer = desk.Scenario.Id;
        desk.Tree.AddScenarioCommand.Execute(null);
        var inner = desk.Scenario.Id;
        desk.Graph.Show(outer);
        desk.Run.StartCommand.Execute(null);
        await Desk.UntilAsync(() => desk.Run.IsRunning);
        desk.Graph.Show(inner);
        runs.Last!.Add(stamp => new RunEnded(stamp, new RunResult(RunOutcome.Passed)));
        await Desk.UntilAsync(() => !desk.Run.IsRunning);
        Assert.Equal(inner, desk.Scenario.Id);
    });

    [Fact(Timeout = 15_000)]
    public Task AFrameSaysItForWhatIsInIt() => Desk.ScriptedAsync(async (desk, runs) =>
    {
        var frame = desk.Node("etch").Frame!;
        var told = new List<string?>();
        frame.PropertyChanged += (_, e) => told.Add(e.PropertyName);
        Assert.Equal((false, false), (frame.HasBreakpoint, frame.IsStoodAt));

        Select(desk, "etch");
        Toggle(desk);
        await Desk.UntilAsync(() => frame.HasBreakpoint);
        desk.Run.StartCommand.Execute(null);
        await Desk.UntilAsync(() => desk.Run.IsRunning);
        runs.Last!.Stand(new NodeRef(desk.Scenario.Id, new("etch")));
        await Desk.UntilAsync(() => frame.IsStoodAt);
        Assert.Contains(nameof(frame.HasBreakpoint), told);
        Assert.Contains(nameof(frame.IsStoodAt), told);
    });

    private static void Select(Desk desk, params string[] nodes) => desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [.. nodes.Select(node => new Id<Node>(node))]));

    private static void Toggle(Desk desk) => desk.Graph.ToggleBreakpointCommand.Execute(null);

    private static string[] Broken(Desk desk) => [.. desk.Graph.Nodes.Where(node => node.HasBreakpoint).Select(node => node.Id.Value).Order(StringComparer.Ordinal)];

    private static string[] Next(Desk desk) => [.. desk.Graph.Nodes.Where(node => node.IsNext).Select(node => node.Id.Value).Order(StringComparer.Ordinal)];
}
