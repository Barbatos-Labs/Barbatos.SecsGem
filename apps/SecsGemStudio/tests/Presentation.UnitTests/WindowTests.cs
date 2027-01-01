// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Projects;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Simulation;
using Barbatos.SecsGemStudio.Tests;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>The window around the canvas: files, the project, the trace and the run.</summary>
public sealed class WindowTests
{
    [Fact(Timeout = 15_000)]
    public Task AProjectIsSavedAndOpenedAgain() => Desk.SampleAsync(async desk =>
    {
        using var folder = new TemporaryFolder();
        desk.Dialogs.Save = desk.Dialogs.Open = folder.Path;
        Assert.True(desk.Shell.IsDirty);
        var saved = desk.Project.Project!;

        await desk.Shell.SaveCommand.ExecuteAsync(null);
        Assert.False(desk.Shell.IsDirty);
        Assert.Equal([folder.Path], desk.Shell.Recent);

        await desk.Shell.NewCommand.ExecuteAsync(null);
        Assert.Equal("New project – SecsGemStudio", desk.Shell.Title.Replace(" *", "", StringComparison.Ordinal));

        desk.Dialogs.Answer = SaveAnswer.Discard;
        await desk.Shell.OpenCommand.ExecuteAsync(null);
        Assert.Equal(saved, desk.Project.Project);
        Assert.Equal("Lot Start", desk.Graph.Scenario?.Name);
    });

    [Fact(Timeout = 15_000)]
    public Task WhatIsNotSavedIsAskedFor() => Desk.SampleAsync(async desk =>
    {
        desk.Graph.Add(desk.Type("check.log"), new(0, 2000));
        desk.Dialogs.Answer = SaveAnswer.Cancel;
        await desk.Shell.NewCommand.ExecuteAsync(null);
        Assert.Equal("Lot Start", desk.Graph.Scenario?.Name);
        Assert.Single(desk.Dialogs.Asked);

        // Save, and then no answer where to: nothing may be lost by that.
        desk.Dialogs.Answer = SaveAnswer.Save;
        Assert.False(await desk.Shell.CanLeaveAsync());

        desk.Dialogs.Answer = SaveAnswer.Discard;
        Assert.True(await desk.Shell.CanLeaveAsync());
    });

    /// <summary>A sample that somebody has only looked at can be had again. What is in a folder and is another one there cannot.</summary>
    [Fact(Timeout = 15_000)]
    public Task NobodyIsAskedAboutWhatNobodyHasChanged() => Desk.SampleAsync(async desk =>
    {
        desk.Dialogs.Answer = SaveAnswer.Cancel;
        Assert.True(await desk.Shell.CanLeaveAsync());

        desk.Graph.Add(desk.Type("check.log"), new(0, 2000));
        Assert.False(await desk.Shell.CanLeaveAsync());
        desk.Shell.UndoCommand.Execute(null);
        Assert.True(await desk.Shell.CanLeaveAsync());

        using var folder = new TemporaryFolder();
        desk.Dialogs.Save = folder.Path;
        desk.Graph.Add(desk.Type("check.log"), new(0, 2000));
        await desk.Shell.SaveCommand.ExecuteAsync(null);
        desk.Shell.UndoCommand.Execute(null);
        Assert.False(await desk.Shell.CanLeaveAsync());
    });

    [Fact(Timeout = 15_000)]
    public Task AFolderThatIsNoProjectIsSaid() => Desk.EmptyAsync(async desk =>
    {
        using var folder = new TemporaryFolder();
        desk.Dialogs.Open = folder.Path;
        await desk.Shell.OpenCommand.ExecuteAsync(null);
        Assert.Contains(folder.Path, Assert.Single(desk.Dialogs.Asked), StringComparison.Ordinal);
        Assert.False(desk.Shell.HasProject);
        Assert.Empty(desk.Shell.Recent);
        Assert.False(desk.Shell.IsBusy);
    });

    [Fact(Timeout = 15_000)]
    public Task AStepBackSaysWhatItTakesBack() => Desk.SampleAsync(desk =>
    {
        Assert.False(desk.Shell.CanUndo);
        desk.Graph.Add(desk.Type("check.log"), new(0, 2000));
        Assert.Equal("Undo: add a step", desk.Shell.UndoText);
        desk.Shell.UndoCommand.Execute(null);
        Assert.Equal("Redo: add a step", desk.Shell.RedoText);
    });

    [Fact(Timeout = 15_000)]
    public Task AMachineComesWithItsLink() => Desk.EmptyAsync(async desk =>
    {
        await desk.Shell.NewCommand.ExecuteAsync(null);
        desk.Tree.AddMachineCommand.Execute(null);
        desk.Tree.AddMachineCommand.Execute(null);

        var project = desk.Project.Project!;
        Assert.Equal(["MES", "Machine 01", "Machine 02"], desk.Tree.Endpoints.Select(row => row.Name));
        Assert.Equal(["MES – Machine 01", "MES – Machine 02"], desk.Tree.Links.Select(row => row.Name));
        Assert.NotEqual(project.Endpoints[1].Placement, project.Endpoints[2].Placement);
        Assert.True(desk.Tree.Endpoints[2].IsSelected);

        // Whatever Studio makes by itself has to be right by itself.
        Assert.Empty(desk.Project.State!.Issues);
    });

    [Fact(Timeout = 15_000)]
    public Task ANewScenarioIsShown() => Desk.SampleAsync(desk =>
    {
        desk.Tree.AddScenarioCommand.Execute(null);
        Assert.Equal("Scenario 2", desk.Graph.Scenario?.Name);
        Assert.True(desk.Graph.IsNearlyEmpty);
        Assert.Equal(["flow.start"], desk.Graph.Nodes.Select(node => node.Model.Type));

        desk.Tree.SelectCommand.Execute(desk.Tree.Scenarios[0]);
        Assert.Equal("Lot Start", desk.Graph.Scenario?.Name);
    });

    [Fact(Timeout = 30_000)]
    public Task ALineOfTheTraceShowsItsMessage() => Desk.SampleAsync(async desk =>
    {
        desk.Run.StartCommand.Execute(null);
        await desk.FinishAsync();

        desk.Trace.Selected = desk.Trace.Rows.First(row => row.Name == "S2F41");
        Assert.Contains("'LOT-001'", desk.Trace.Detail, StringComparison.Ordinal);
        Assert.Equal(("MES", "ETCH-01", true), (desk.Trace.Selected.From, desk.Trace.Selected.To, desk.Trace.Selected.IsFromHost!.Value));

        // The step that it came from is shown on the canvas, and its link in the list.
        Assert.Equal("Send remote command", desk.Trace.Selected.Step);
        Assert.Equal((false, true), (desk.Tree.Links[0].IsSelected, desk.Tree.Links[0].IsAbout));
        Assert.Equal(LinkState.Selected, desk.Tree.Links[0].State);

        var before = desk.Trace.Rows.Count;
        desk.Trace.ShowsSteps = true;
        Assert.True(desk.Trace.Rows.Count > before);
        Assert.Equal("S2F41", desk.Trace.Selected?.Name);

        desk.Trace.Search = "s6f11";
        Assert.Equal(Enumerable.Repeat("S6F11", 6), desk.Trace.Rows.Select(row => row.Name));
    });

    [Fact(Timeout = 30_000)]
    public Task ARunIsPausedAndStopped() => Desk.SampleAsync(async desk =>
    {
        desk.Run.StartCommand.Execute(null);
        Assert.False(desk.Run.StartCommand.CanExecute(null));

        desk.Run.PauseCommand.Execute(null);
        Assert.True(desk.Run.IsPaused);

        // By now it may stand before a step already, and then it says before which.
        Assert.StartsWith("Paused", desk.Run.Status, StringComparison.Ordinal);

        desk.Run.PauseCommand.Execute(null);
        Assert.False(desk.Run.IsPaused);

        desk.Run.StopCommand.Execute(null);
        await desk.FinishAsync();
        Assert.Equal("Stopped", desk.Run.Status);
        Assert.Null(desk.Run.HasPassed);
        Assert.True(desk.Run.StartCommand.CanExecute(null));
    });

    /// <summary>A run has its last line before it says itself that it is over. The window goes by the line.</summary>
    [Fact(Timeout = 15_000)]
    public Task TheLastLineIsTheEnd() => Desk.ScriptedAsync(async (desk, runs) =>
    {
        desk.Run.StartCommand.Execute(null);
        await Desk.UntilAsync(() => desk.Run.IsRunning);

        runs.Last!.Add(stamp => new RunEnded(stamp, new RunResult(RunOutcome.Passed)));
        await Desk.UntilAsync(() => desk.Trace.Rows.Count > 0);
        Assert.Equal(("Passed", true, false), (desk.Run.Status, desk.Run.HasPassed, desk.Run.IsRunning));
    });

    /// <summary>Somebody outside has a clock of their own, and no choice in this window changes it.</summary>
    [Theory(Timeout = 15_000)]
    [InlineData(false, 5, 2)]
    [InlineData(true, 1, 1)]
    public Task OnlyWhatStaysInsideRunsFaster(bool isOutside, double begins, double goesOn) => Desk.ScriptedAsync((desk, runs) =>
    {
        var link = desk.Project.Project!.Links[0];

        if (isOutside)
        {
            desk.Project.Apply("edit.link", new ChangeLink(link with { Delay = TimeSpan.Zero, Transport = new TcpTransport { Address = "10.0.0.7", Port = 5000 } }));
        }

        desk.Run.Speed = desk.Run.Speeds.Single(choice => choice.Speed == 5);
        desk.Run.StartCommand.Execute(null);
        Assert.Equal(begins, runs.Last!.Speed);

        desk.Run.Speed = desk.Run.Speeds.Single(choice => choice.Speed == 2);
        Assert.Equal(goesOn, runs.Last.Speed);
        return Task.CompletedTask;
    });

    [Fact(Timeout = 30_000)]
    public Task AnotherRunBeginsWithAnEmptyTrace() => Desk.SampleAsync(async desk =>
    {
        desk.Run.StartCommand.Execute(null);
        await desk.FinishAsync();
        desk.Trace.Selected = desk.Trace.Rows.First(row => row.Name == "S2F41");

        desk.Run.StepCommand.Execute(null);
        await Desk.UntilAsync(() => desk.Trace.Rows.Count == 0);
        Assert.Null(desk.Trace.Selected);
        Assert.Equal((true, (bool?)null), (desk.Run.IsRunning, desk.Run.HasPassed));

        desk.Run.StopCommand.Execute(null);
        await desk.FinishAsync();
    });

    [Fact(Timeout = 15_000)]
    public Task AStepAtATimeBeginsWithTheFirst() => Desk.SampleAsync(async desk =>
    {
        desk.Trace.ShowsSteps = true;
        desk.Run.StepCommand.Execute(null);
        await Desk.UntilAsync(() => desk.Trace.Rows.Any(row => row.Event is NodeStarted));
        Assert.True(desk.Run.IsPaused);
        Assert.Equal("Start", desk.Trace.Rows.First(row => row.Event is NodeStarted).Step);

        // The next one waits for somebody to ask, however long that takes.
        await Desk.SettleAsync();
        Assert.Single(desk.Trace.Rows, row => row.Event is NodeStarted);

        desk.Run.StopCommand.Execute(null);
        await desk.FinishAsync();
    });

    [Fact(Timeout = 15_000)]
    public Task WhatKeepsItFromRunningIsSaid() => Desk.SampleAsync(desk =>
    {
        var node = desk.Scenario.FindNode(new("ended"))!;
        desk.Project.Apply("edit.parameter", new ChangeNode(desk.Scenario.Id, node with { Parameters = [] }));
        desk.Run.StartCommand.Execute(null);

        Assert.False(desk.Run.IsRunning);
        Assert.StartsWith("It cannot run yet", desk.Notice.Text, StringComparison.Ordinal);
    });

    [Fact(Timeout = 15_000)]
    public Task AMessageOfTheStandardGoesIntoTheScenario() => Desk.SampleAsync(async desk =>
    {
        desk.Messages.Search = "s1f3";
        desk.Messages.Selected = desk.Messages.Rows.First(row => row.Key == "S1F3");
        Assert.StartsWith("'S1F3' W", desk.Messages.Sml, StringComparison.Ordinal);

        desk.Messages.AddToScenarioCommand.Execute(null);
        var added = desk.Graph.Nodes.Single(node => node.IsSelected);
        Assert.Equal("message.send", added.Model.Type);
        await Desk.UntilAsync(() => desk.Project.State!.Issues.Count >= 0 && desk.Issues.Rows.Count > 0);

        // It is joined to nothing yet, and otherwise as it should be.
        Assert.Equal(["SGS2009"], desk.Issues.Rows.Select(row => row.Code).Distinct());

        desk.Messages.KeepCommand.Execute(null);
        Assert.Equal(["s1f3"], desk.Messages.Kept.Select(row => row.Name));
        Assert.True(desk.Messages.IsKept);
        desk.Messages.Sml = "S1F3 W\n<L>\n.";
        Assert.Equal("S1F3 W\n<L>\n.", desk.Project.Project!.Messages[0].Sml);

        desk.Messages.RemoveKeptCommand.Execute(null);
        Assert.Empty(desk.Messages.Kept);
        Assert.Equal(string.Empty, desk.Messages.Sml);
    });

    [Fact(Timeout = 15_000)]
    public Task TheListKeepsItsRows() => Desk.SampleAsync(desk =>
    {
        TreeRow[] before = [.. desk.Tree.Endpoints];
        desk.Tree.AddMachineCommand.Execute(null);
        Assert.Equal(before, desk.Tree.Endpoints.Take(before.Length));
    });
}
