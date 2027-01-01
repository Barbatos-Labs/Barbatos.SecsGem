// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Specialized;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Floor;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Menus;
using Barbatos.SecsGemStudio.Presentation.Production;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Simulation;
using Barbatos.SecsGemStudio.Tests;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>A line that runs: the lots in the list, on the canvas, in the trace and on the floor.</summary>
public sealed class LotsTests
{
    private static readonly Product Sensor = SmallFab.Project.FindProduct(SmallFab.Sensor)!;
    private static readonly Product Driver = SmallFab.Project.FindProduct(SmallFab.Driver)!;

    [Fact(Timeout = 15_000)]
    public Task RunIsForTheLineOfAProjectThatMakesSomething() => Desk.ScriptedAsync((desk, runs) =>
    {
        Assert.Equal((false, false, true, 1d), (desk.Run.HasLine, desk.Run.RunsLine, desk.Run.RunsScenario, desk.Run.Speed.Speed));
        desk.Run.StartCommand.Execute(null);
        Assert.Equal(desk.Scenario.Id, runs.Last!.Request.Scenario);
        Assert.Equal((false, false), (desk.Trace.HasLots, desk.Floor.IsLine));

        desk.Session.New(SmallFab.Project);
        Assert.Equal((true, true, false, 10d), (desk.Run.HasLine, desk.Run.RunsLine, desk.Run.RunsScenario, desk.Run.Speed.Speed));

        // Each of them has the speed that somebody has chosen for it.
        desk.Run.RunsScenario = true;
        Assert.Equal(1, desk.Run.Speed.Speed);
        desk.Run.Speed = desk.Run.Speeds.Single(choice => choice.Speed == 5);
        desk.Run.RunsLine = true;
        Assert.Equal(10, desk.Run.Speed.Speed);
        desk.Run.Speed = desk.Run.Speeds[^1];
        desk.Run.RunsScenario = true;
        Assert.Equal(5, desk.Run.Speed.Speed);
        desk.Run.RunsLine = true;
        Assert.Equal(RunRequest.FastestSpeed, desk.Run.Speed.Speed);

        // A product more changes nothing of what somebody has chosen. Without any there is nothing to choose.
        desk.Run.RunsScenario = true;
        desk.Get<ProductionViewModel>().DuplicateCommand.Execute(null);
        Assert.Equal((true, false), (desk.Run.HasLine, desk.Run.RunsLine));
        desk.Project.Apply("edit.remove-product", [.. desk.Project.Project!.Products.Select(product => new RemoveProduct(product.Id))]);
        Assert.Equal((false, false), (desk.Run.HasLine, desk.Run.RunsLine));
        desk.Get<ProductionViewModel>().AddCommand.Execute(null);
        Assert.Equal((true, true), (desk.Run.HasLine, desk.Run.RunsLine));
        return Task.CompletedTask;
    });

    [Fact(Timeout = 15_000)]
    public Task AStepOfTheLineIsRunToInTheLine() => Desk.ScriptedAsync((desk, runs) =>
    {
        desk.Session.New(SmallFab.Project with { Scenarios = [.. SmallFab.Project.Scenarios, LotStart.Draw("alone", [LotStart.Step("start", "flow.start"), LotStart.Step("pass", "check.pass")], "start.next > pass.in")] });
        desk.Graph.Show(SmallFab.Process, new("send"));
        desk.Run.RunToHereCommand.Execute(null);
        Assert.Equal((null, new NodeRef(SmallFab.Process, new("send"))), (runs.Last!.Request.Scenario, runs.Last.Request.Until));

        // No lot ever comes to a scenario that is on no route.
        runs.Last.Add(stamp => new RunEnded(stamp, new RunResult(RunOutcome.Stopped)));
        desk.Graph.Show(new("alone"), new("pass"));
        desk.Run.RunToHereCommand.Execute(null);
        Assert.Equal(new Id<Scenario>("alone"), runs.Last!.Request.Scenario);
        return Task.CompletedTask;
    });

    [Fact(Timeout = 15_000)]
    public Task TheListHasEveryLot() => LineAsync(async (desk, run, lots) =>
    {
        Assert.Equal(["L3", "L2", "L1", "L0"], lots.Rows.Select(row => row.Id));
        Assert.Equal("4 lots: 1 on hold, 1 running, 1 waiting, 1 done", lots.Count);
        Assert.Equal("3 of 4 units good (75.0 %), 3:20 for a lot", lots.Output);

        var (waiting, held, running, done) = (lots.Rows[0], lots.Rows[1], lots.Rows[2], lots.Rows[3]);
        Assert.Equal(("waiting", "1/4 Saw", string.Empty, "6/6", "10.0 s", true), (waiting.StateText, waiting.Step, waiting.Machine, waiting.Good, waiting.Time, waiting.IsHot));
        Assert.Equal(("on hold", "2/2 Test", "4/4"), (held.StateText, held.Step, held.Good));
        Assert.Equal(("running", "2/4 Bond", "Bonder 01", "5/6", true), (running.StateText, running.Step, running.Machine, running.Good, running.HasBad));
        Assert.Equal(("30.0 s", 0.5), (running.Time, running.Part));
        Assert.Equal(("done", string.Empty, "3/4", "1:30"), (done.StateText, done.Step, done.Good, done.Time));

        // The time goes on, and only that is another.
        await PassAsync(desk, run, 115);
        Assert.Equal(("15.0 s", 0.75, "25.0 s", "1:30"), (running.Time, running.Part, waiting.Time, done.Time));
        Assert.Same(running, lots.Rows[2]);

        // A new one is on top, and one that the line has forgotten is gone.
        run.Made!.Has.RemoveAt(0);
        run.Made.Has.Add(Lot("L4", 5, Driver, LotState.Waiting, 0, 116));
        await PassAsync(desk, run, 120);
        Assert.Equal(["L4", "L3", "L2", "L1"], lots.Rows.Select(row => row.Id));

        desk.Shell.Language = desk.Shell.Languages.Single(language => language != desk.Shell.Language);
        Assert.Equal(("đang chờ", "Đang giữ"), (lots.Rows[0].StateText, lots.Filters[2].Text));
        Assert.Equal("4 lô: 1 đang giữ, 1 đang chạy, 2 đang chờ, 0 đã xong", lots.Count);
    });

    [Fact(Timeout = 15_000)]
    public Task SomeOfThemAreLeftOut() => LineAsync(async (desk, run, lots) =>
    {
        Assert.Equal(["All lots", "In the line", "On hold", "Done"], lots.Filters.Select(filter => filter.Text));
        lots.Filter = lots.Filters[1];
        Assert.Equal(["L3", "L2", "L1"], lots.Rows.Select(row => row.Id));
        lots.Filter = lots.Filters[2];
        Assert.Equal(["L2"], lots.Rows.Select(row => row.Id));
        lots.Filter = lots.Filters[0];
        lots.Search = "sensor";
        Assert.Equal(["L3", "L1"], lots.Rows.Select(row => row.Id));
        lots.Search = "bond";
        Assert.Equal(["L1"], lots.Rows.Select(row => row.Id));
        lots.Search = string.Empty;

        // Whoever reads what became of one goes on reading, although it has left the line now.
        lots.Filter = lots.Filters[1];
        lots.Selected = lots.Rows[2];
        run.Made!.Has[1] = run.Made.Has[1] with { State = LotState.Done, Step = 4, Machine = null };
        await PassAsync(desk, run, 120);
        Assert.Equal(["L3", "L2", "L1"], lots.Rows.Select(row => row.Id));
        Assert.Equal("L1", lots.Selected?.Id);

        // A list on the screen lets go of what was selected while it is filled again. Nobody has done that.
        var (followed, others) = (desk.Get<FollowedLot>(), 0);
        followed.Changed += (_, _) => others++;
        lots.Rows.CollectionChanged += (_, e) => lots.Selected = e.Action == NotifyCollectionChangedAction.Reset ? null : lots.Selected;
        lots.Filter = lots.Filters[0];
        lots.Filter = lots.Filters[2];
        Assert.Equal(("L1", "L1", 0), (lots.Selected?.Id, followed.Lot, others));
        lots.Filter = lots.Filters[1];

        lots.Selected = null;
        lots.Filter = lots.Filters[2];
        lots.Filter = lots.Filters[1];
        Assert.Equal(["L3", "L2"], lots.Rows.Select(row => row.Id));
    });

    [Fact(Timeout = 15_000)]
    public Task ALotSaysWhereItHasBeen() => LineAsync(async (desk, run, lots) =>
    {
        Assert.Equal((false, 0, 0), (lots.HasSelected, lots.Visits.Count, lots.Units.Count));
        lots.Selected = lots.Rows[2];
        Assert.Equal([("Saw", "Saw 01", "20.0 s", "1", string.Empty), ("Bond", "Bonder 01", string.Empty, string.Empty, "WIRE-0001")], lots.Visits.Select(visit => (visit.Step, visit.Machine, visit.Took, visit.Bad, visit.Materials)));
        Assert.Equal(6, lots.Units.Count);

        // The bad one is the one that somebody wants to know about.
        Assert.Equal((3, "L1-003", true, "bad at “Saw”: chipped"), (lots.Unit!.Number, lots.Unit.Code, lots.Unit.IsBad, lots.Unit.Text));
        Assert.Equal("good", lots.Units[0].Text);

        // Its code is a real one: what reads it finds the same.
        var printer = desk.Get<ICodePrinter>();
        Assert.Equal("L1-003", printer.Read(lots.Printed!));
        var matrix = lots.Printed;
        lots.IsQr = true;
        Assert.False(lots.IsMatrix);
        Assert.NotEqual(matrix, lots.Printed);
        Assert.Equal("L1-003", printer.Read(lots.Printed!));
        lots.Unit = lots.Units[4];
        Assert.Equal("L1-005", printer.Read(lots.Printed!));

        // Another visit, and the unit that somebody looks at stays.
        run.Made!.Has[1] = run.Made.Has[1] with { State = LotState.Waiting, Step = 2, Machine = null, Since = TimeSpan.FromSeconds(119) };
        await PassAsync(desk, run, 120);
        Assert.Equal(5, lots.Unit!.Number);

        lots.Selected = lots.Rows[3];
        Assert.Equal((4, 2), (lots.Units.Count, lots.Unit!.Number));
        Assert.Equal("bad at “Saw”", lots.Unit.Text);
    });

    [Fact(Timeout = 15_000)]
    public Task ALotOnHoldIsLetGo() => LineAsync((desk, run, lots) =>
    {
        lots.Selected = lots.Rows[0];
        Assert.False(lots.ReleaseCommand.CanExecute(null));
        Assert.Empty(lots.Trouble);

        lots.Selected = lots.Rows[1];
        Assert.Equal((1, true), (lots.Held, lots.ReleaseCommand.CanExecute(null)));
        Assert.Contains("the lid is open", lots.Trouble, StringComparison.Ordinal);
        lots.ReleaseCommand.Execute(null);
        Assert.Equal(["L2"], run.Made!.Released);
        Assert.Equal((0, false, "waiting", string.Empty), (lots.Held, lots.ReleaseCommand.CanExecute(null), lots.Rows[1].StateText, lots.Trouble));

        // All of them at once, and of these only the ones on hold.
        run.Made.Released.Clear();
        run.Made.Has[0] = run.Made.Has[0] with { State = LotState.Held };
        run.Made.Has[2] = run.Made.Has[2] with { State = LotState.Held };
        desk.Get<RunFeed>();
        return PassAsync(desk, run, 130).ContinueWith(
            _ =>
            {
                MenuTests.Do(desk.Menu<LotsMenu>(null), "Release all lots on hold");
                Assert.Equal(["L0", "L2"], run.Made.Released.Order());
                Assert.Empty(desk.Menu<LotsMenu>(null));
            },
            TestContext.Current.CancellationToken,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.FromCurrentSynchronizationContext());
    });

    [Fact(Timeout = 15_000)]
    public Task TheTraceHasTheLotOfALine() => LineAsync(async (desk, run, lots) =>
    {
        Assert.True(desk.Trace.HasLots);
        await HappensAsync(desk, run, stamp => new LogWritten(stamp with { Lot = "L1", Machine = SmallFab.FirstBonder }, "one"));
        await HappensAsync(desk, run, stamp => new LogWritten(stamp with { Lot = "L3", Machine = SmallFab.Saw }, "three"));
        await HappensAsync(desk, run, stamp => new LotChanged(stamp with { Lot = "L1", Machine = SmallFab.FirstBonder }, LotState.Running, 1, SmallFab.FirstBonder));
        await HappensAsync(desk, run, stamp => new LotChanged(stamp with { Lot = "L2", Machine = SmallFab.Tester }, LotState.Held, 1, SmallFab.Tester, Open));
        await HappensAsync(desk, run, stamp => new LogWritten(stamp, "none"));

        Assert.Equal(["L1", "L3", "L1", "L2", string.Empty], desk.Trace.Rows.Select(row => row.Lot));
        Assert.Equal((TraceKind.Lot, "Bonder 01", "The lot begins with “Bond”."), (desk.Trace.Rows[2].Kind, desk.Trace.Rows[2].From, desk.Trace.Rows[2].Text));
        Assert.StartsWith("The lot is on hold at “Test”. ", desk.Trace.Rows[3].Text, StringComparison.Ordinal);
        Assert.Contains("the lid is open", desk.Trace.Rows[3].Text, StringComparison.Ordinal);

        // From the list it is one of them.
        StudioPage? page = null;
        desk.Get<StudioPages>().Wanted += (_, e) => page = e.Page;
        lots.Selected = lots.Rows[2];
        lots.ShowTraceCommand.Execute(null);
        Assert.Equal((StudioPage.Trace, "L1"), (page, desk.Trace.OnlyLot));
        Assert.Equal(2, desk.Trace.Rows.Count);

        await HappensAsync(desk, run, stamp => new LogWritten(stamp with { Lot = "L3" }, "three again"));
        await HappensAsync(desk, run, stamp => new LogWritten(stamp with { Lot = "L1" }, "one again"));
        Assert.Equal(3, desk.Trace.Rows.Count);
        desk.Trace.ShowAllLotsCommand.Execute(null);
        Assert.Equal(7, desk.Trace.Rows.Count);

        // From the trace as well, and back.
        MenuTests.Do(desk.Menu<TraceMenu>(desk.Trace.Rows[1]), "Show only the lot L3");
        Assert.Equal(2, desk.Trace.Rows.Count);
        MenuTests.Do(desk.Menu<TraceMenu>(desk.Trace.Rows[1]), "Show all lots again");
        Assert.Null(desk.Trace.OnlyLot);

        // In the order of the lots, and what has none is last.
        desk.Trace.SortCommand.Execute(TraceColumn.Lot);
        Assert.Equal(["L1", "L1", "L1", "L2", "L3", "L3", string.Empty], desk.Trace.Rows.Select(row => row.Lot));
        desk.Trace.Search = "l2";
        Assert.Single(desk.Trace.Rows);
        desk.Trace.Search = string.Empty;

        // The next run has other lots, or none.
        desk.Trace.OnlyLot = "L1";
        desk.Run.RunsScenario = true;
        desk.Run.StartCommand.Execute(null);
        await Desk.UntilAsync(() => desk.Trace.IsEmpty);
        Assert.Equal((null, false, TraceColumn.Time), (desk.Trace.OnlyLot, desk.Trace.HasLots, desk.Trace.SortedBy));
    });

    /// <summary>A line that runs for a shift has more to say than a computer keeps.</summary>
    [Theory(Timeout = 60_000)]
    [InlineData(TraceColumn.Time)]
    [InlineData(TraceColumn.Lot)]
    public Task TheTraceForgetsWhatTheRunHasForgotten(TraceColumn column) => LineAsync(async (desk, run, _) =>
    {
        const int Kept = ITraceLog.MostKept, Rows = 20_000;
        desk.Trace.SortBy(column, isDescending: false);
        run.AddMany(Kept + (Kept / 4), (stamp, number) => new LogWritten(stamp with { Lot = $"L{number % 3}" }, $"[{number}]"));
        await Desk.UntilAsync(() => desk.Trace.Rows.Count > 0 && desk.Trace.Rows.Max(row => row.Event.Sequence) == run.Count);

        Assert.Equal(Rows, desk.Trace.Rows.Count);
        Assert.Equal(run.Count - Rows + 1, desk.Trace.Rows.Min(row => row.Event.Sequence));

        // What is not in the list is still found, for as long as the run has it.
        desk.Trace.Search = $"[{(Kept / 4) + 1}]";
        Assert.Single(desk.Trace.Rows);
        desk.Trace.Search = $"[{(Kept / 8) - 1}]";
        Assert.Empty(desk.Trace.Rows);
    });

    [Fact(Timeout = 15_000)]
    public Task TheCanvasShowsOneLotOfMany() => LineAsync(async (desk, run, lots) =>
    {
        desk.Graph.Show(SmallFab.Process);
        Assert.Null(desk.Graph.LotNote);

        await BeginsAsync("L1", SmallFab.FirstBonder, "start");
        Assert.Equal(("L1 · Bonder 01", false), (desk.Graph.LotNote, desk.Graph.IsLotFollowed));
        Assert.Equal(NodeActivity.Running, desk.Node("start").Activity);

        // Another one in the same scenario is not drawn over it.
        await BeginsAsync("L3", SmallFab.Saw, "start", "send");
        Assert.Equal(("L1 · Bonder 01", NodeActivity.None), (desk.Graph.LotNote, desk.Node("send").Activity));
        Assert.DoesNotContain(desk.Graph.Edges, edge => edge.IsFlowing);

        // When it has left the machine the other one is shown, with all that it has done until now.
        await HappensAsync(desk, run, stamp => new LotChanged(stamp with { Lot = "L1" }, LotState.Waiting, 2, null));
        Assert.Equal(("L3 · Saw 01", NodeActivity.Running, NodeActivity.Done), (desk.Graph.LotNote, desk.Node("send").Activity, desk.Node("start").Activity));

        // Somebody follows the first one, and sees what it has done here.
        lots.Selected = lots.Rows[2];
        Assert.Equal(("L1 · Bonder 01", true, NodeActivity.None), (desk.Graph.LotNote, desk.Graph.IsLotFollowed, desk.Node("send").Activity));
        desk.Graph.FollowLotCommand.Execute(null);
        Assert.Equal(("L3 · Saw 01", false, null), (desk.Graph.LotNote, desk.Graph.IsLotFollowed, lots.Selected));
        desk.Graph.FollowLotCommand.Execute(null);
        Assert.Equal(("L3", true), (lots.Selected?.Id, desk.Graph.IsLotFollowed));

        lots.Selected = lots.Rows[1];
        Assert.Equal(("L2 has not been here", NodeActivity.None), (desk.Graph.LotNote, desk.Node("start").Activity));
        lots.Selected = null;

        // The step at which one failed stays red, and the lines that it took stay as they are.
        await HappensAsync(desk, run, stamp => new LotChanged(stamp with { Lot = "L3" }, LotState.Held, 0, SmallFab.Saw, IssueKinds.Failed.At(new() { Scenario = SmallFab.Process, Node = new("send") }, ("reason", "no"))));
        Assert.Equal(NodeActivity.Failed, desk.Node("send").Activity);

        // What a machine is made ready with is for no lot.
        desk.Graph.Show(SmallFab.MakeReady);
        await HappensAsync(desk, run, stamp => new NodeStarted(stamp with { Node = new NodeRef(SmallFab.MakeReady, new("start")), Machine = SmallFab.Tester }));
        Assert.Equal("Tester 01 is made ready", desk.Graph.LotNote);

        async Task BeginsAsync(string lot, Id<Endpoint> machine, params string[] nodes)
        {
            await HappensAsync(desk, run, stamp => new LotChanged(stamp with { Lot = lot }, LotState.Running, 0, machine));

            for (var number = 0; number < nodes.Length; number++)
            {
                var node = new NodeRef(SmallFab.Process, new(nodes[number]));
                await HappensAsync(desk, run, stamp => new NodeStarted(stamp with { Node = node, Lot = lot, Machine = machine }));

                if (number < nodes.Length - 1)
                {
                    await HappensAsync(desk, run, stamp => new NodeFinished(stamp with { Node = node, Lot = lot, Machine = machine }, "next"));
                }
            }
        }
    });

    [Fact(Timeout = 15_000)]
    public Task TheLotsAreOnTheFloor() => LineAsync(async (desk, run, lots) =>
    {
        var floor = desk.Floor;
        var (bonder, saw, tester) = (Station(SmallFab.FirstBonder), Station(SmallFab.Saw), Station(SmallFab.Tester));
        Assert.Equal(("L1", "1 waiting · 3 done", "30.0 s", 0.5), (bonder.LotText, bonder.LineText, bonder.WorkText, bonder.WorkPart));
        Assert.Equal(("nothing to do", null), (saw.LotText, saw.WorkPart));
        Assert.Equal("down", tester.LotText);

        // One that has left the line stands nowhere.
        Assert.Equal(["L1", "L2", "L3"], floor.Lots.Select(lot => lot.Lot));
        Assert.Equal([LotLook.Usual, LotLook.Held, LotLook.Hot], floor.Lots.Select(lot => lot.Look));
        Assert.Equal((bonder.Placement.X, FloorPlan.Height, bonder.Placement.Z), At("L1"));

        // What has still to begin is on the left of its first machine, and what has come out of one on the right of that.
        Assert.True(At("L3").X < saw.Area.Left);
        Assert.True(At("L2").X > saw.Area.Right);

        // On its way it is between the two, and not on the floor.
        var from = At("L3");
        run.Made!.Has[3] = run.Made.Has[3] with { State = LotState.Moving, Machine = SmallFab.Saw, Since = TimeSpan.FromSeconds(110) };
        await PassAsync(desk, run, 110);
        Assert.Equal(from, At("L3"));
        run.Elapsed = TimeSpan.FromSeconds(112.5);
        floor.Advance(TimeSpan.FromMilliseconds(16));
        Assert.True(floor.IsMoving);
        Assert.Equal((from.X + saw.Placement.X) / 2, At("L3").X, 6);
        Assert.True(At("L3").Height > FloorPlan.Height);

        // It has arrived before anybody asked the line again.
        run.Elapsed = TimeSpan.FromSeconds(116);
        floor.Advance(TimeSpan.FromMilliseconds(16));
        Assert.Equal((saw.Placement.X, FloorPlan.Height, saw.Placement.Z), At("L3"));
        Assert.DoesNotContain(floor.Lots, lot => lot.IsMoving);

        // The one that somebody follows is another colour at once.
        lots.Selected = lots.Rows[2];
        Assert.Equal(LotLook.Followed, floor.Lots[0].Look);

        // At the end nobody works any more.
        await HappensAsync(desk, run, stamp => new RunEnded(stamp, new RunResult(RunOutcome.Completed)));
        Assert.All(floor.Stations, station => Assert.Equal((null, string.Empty), (station.WorkPart, station.LotText)));
        Assert.Equal("1 waiting · 3 done", bonder.LineText);
        floor.Advance(TimeSpan.FromMilliseconds(16));
        Assert.False(floor.IsMoving);
        Assert.False(floor.CanReplay);

        StationViewModel Station(Id<Endpoint> id) => floor.Stations.Single(station => station.Id == id);

        (double X, double Height, double Z) At(string lot) => floor.PlaceOf(floor.Lots.Single(box => box.Lot == lot)) is var at ? (at.X, at.Height, at.Z) : default;
    });

    /// <summary>A lot can be taken where it stands. One that a machine is at work on is a part of the machine.</summary>
    [Fact(Timeout = 15_000)]
    public Task ALotIsTakenOnTheFloor() => LineAsync((desk, run, lots) =>
    {
        var floor = desk.Floor;
        floor.Resize(1200, 700);
        floor.ShowAllCommand.Execute(null);
        floor.Advance(TimeSpan.FromSeconds(1));
        desk.Selection.Select(new SelectedEndpoint(SmallFab.Tester));

        Assert.Equal(FloorTarget.Lot, floor.PointAt(On("L2")));
        Assert.DoesNotContain(floor.Stations, station => station.IsPointedAt);
        floor.SelectAt(On("L2"));
        Assert.Equal(("L2", LotLook.Followed), (lots.Selected?.Id, floor.Lots.Single(lot => lot.Lot == "L2").Look));
        Assert.Equal(new SelectedEndpoint(SmallFab.Tester), desk.Selection.Current);

        // Its menu is the one that it has in the list, and a click beside it is about what is there.
        floor.PickAt(On("L2"));
        MenuTests.Do(desk.Menu<FloorMenu>(null), "Release");
        Assert.Equal(["L2"], run.Made!.Released);

        Assert.Equal(FloorTarget.Station, floor.PointAt(On("L1")));
        floor.PickAt(On("L1"));
        Assert.Equal(new SelectedEndpoint(SmallFab.FirstBonder), desk.Selection.Current);
        Assert.DoesNotContain(desk.Menu<FloorMenu>(null), entry => entry.Title == "Release");
        return Task.CompletedTask;

        ScreenPoint On(string lot) => floor.PlaceOf(floor.Lots.Single(box => box.Lot == lot)) is var at ? floor.Camera.Project(at.X, at.Height, at.Z) : default;
    });

    /// <summary>Two rows of five, and then up: nobody stands in anybody else.</summary>
    [Fact(Timeout = 15_000)]
    public Task ManyLotsThatWaitStandBesideEachOther() => LineAsync(async (desk, run, _) =>
    {
        run.Made!.Has.Clear();
        run.Made.Has.AddRange(Enumerable.Range(0, 300).Select(number => Lot($"W{number}", number, Sensor, LotState.Waiting, 0, 100)));
        await PassAsync(desk, run, 120);

        Assert.Equal(FloorViewModel.MostLots, desk.Floor.Lots.Count);
        Assert.Equal(FloorViewModel.MostLots, desk.Floor.Lots.Select(lot => lot.To).Distinct().Count());
        Assert.Equal(15, desk.Floor.Lots.Select(lot => lot.To.Height).Distinct().Count());

        // Those that have left take no place from those that are here.
        run.Made.Has.InsertRange(0, Enumerable.Range(0, 2 * FloorViewModel.MostLots).Select(number => Lot($"D{number}", 0, Sensor, LotState.Done, Sensor.Route.Count, 50)));
        await PassAsync(desk, run, 121);
        Assert.Equal(FloorViewModel.MostLots, desk.Floor.Lots.Count);
        Assert.All(desk.Floor.Lots, lot => Assert.StartsWith("W", lot.Lot, StringComparison.Ordinal));
    });

    /// <summary>Of a line somebody wants to see how it is now. Its messages are late by a second at the most.</summary>
    [Fact]
    public void TheMessagesOfALineAreNotLate()
    {
        var link = new Id<Link>("mes-saw-01");
        var (patient, hasty) = (new PacketPlayer(), new PacketPlayer { Patience = TimeSpan.FromSeconds(1) });

        foreach (var player in new[] { patient, hasty })
        {
            for (var number = 1; number <= 20; number++)
            {
                player.Add(link, Frame(number));
            }

            Pass(player, 1.5);
        }

        // In that time five or six of them have gone over the link one by one. The others go together then.
        Assert.True(patient.IsBehind);
        Assert.False(hasty.IsBehind);
        Assert.Contains(hasty.Packets, packet => packet.Count > 5);
        Pass(hasty, 1);
        Assert.False(hasty.IsMoving);
        Assert.True(patient.IsMoving);

        // Two that come at once are no crowd.
        hasty.Add(link, Frame(21));
        hasty.Add(link, Frame(22));
        hasty.Advance(TimeSpan.FromMilliseconds(16), _ => { });
        Assert.Equal(1, hasty.Packets.Single().Count);

        // While nobody looks, nothing arrives. What has to be shown of it is shown, and the messages are gone.
        List<TraceEvent> shown = [];
        var changed = new MachineChanged(new TraceStamp(30, default, null), SmallFab.Saw, MachineState.OnlineRemote);
        patient.Clear();

        for (var number = 1; number <= 30; number++)
        {
            patient.Add(link, number == 20 ? changed : Frame(number));
        }

        patient.Shorten(30, shown.Add);
        Assert.True(patient.IsBehind);
        patient.Shorten(29, shown.Add);
        Assert.Equal([changed], shown);
        Assert.False(patient.IsBehind);

        static void Pass(PacketPlayer player, double seconds)
        {
            for (var passed = 0d; passed < seconds; passed += 0.016)
            {
                player.Advance(TimeSpan.FromMilliseconds(16), _ => { });
            }
        }

        FrameSent Frame(int number) => Told(new TraceStamp(number, default, null), link);
    }

    /// <summary>A machine begins with what it was told to do when it has been told, and not while that is still on its way.</summary>
    [Fact(Timeout = 15_000)]
    public Task TheWorkOfAMachineWaitsForTheMessagesBeforeIt() => Desk.ScriptedAsync(async (desk, runs) =>
    {
        desk.Run.StartCommand.Execute(null);
        var run = runs.Last!;
        var (machine, link) = (desk.Floor.Stations.Single(station => !station.IsHost), desk.Project.Project!.Links[0].Id);
        run.Add(stamp => Told(stamp, link));
        await HappensAsync(desk, run, stamp => new NodeWaiting(stamp with { Node = new NodeRef(desk.Scenario.Id, new("etch")) }, TimeSpan.FromSeconds(300)));

        desk.Floor.Advance(TimeSpan.FromMilliseconds(16));
        Assert.Equal((1, null), (desk.Floor.Packets.Count, machine.WorkPart));

        for (var picture = 0; picture < 50; picture++)
        {
            desk.Floor.Advance(TimeSpan.FromMilliseconds(16));
        }

        Assert.Empty(desk.Floor.Packets);
        Assert.NotNull(machine.WorkPart);

        // It is done on the floor when what came before that has arrived.
        await HappensAsync(desk, run, stamp => new NodeFinished(stamp with { Node = new NodeRef(desk.Scenario.Id, new("etch")) }, "next"));
        desk.Floor.Advance(TimeSpan.FromMilliseconds(16));
        Assert.Null(machine.WorkPart);
    });

    /// <summary>The messages before it take so long on the floor that the machine is done by then. It is seen at work anyhow.</summary>
    [Theory(Timeout = 15_000)]
    [InlineData(false)]
    [InlineData(true)]
    public Task AMachineIsSeenAtWorkThoughItIsDone(bool isOver) => Desk.ScriptedAsync(async (desk, runs) =>
    {
        desk.Run.StartCommand.Execute(null);
        var run = runs.Last!;
        var (machine, link) = (desk.Floor.Stations.Single(station => !station.IsHost), desk.Project.Project!.Links[0].Id);
        var etch = new NodeRef(desk.Scenario.Id, new("etch"));
        run.Add(stamp => Told(stamp, link));
        run.Add(stamp => new NodeWaiting(stamp with { Node = etch }, stamp.At + TimeSpan.FromSeconds(3)));
        run.Add(stamp => new NodeFinished(stamp with { Node = etch }, "next"));
        await HappensAsync(desk, run, stamp => Told(stamp, link));
        run.Elapsed = TimeSpan.FromSeconds(4);

        if (isOver)
        {
            await HappensAsync(desk, run, stamp => new RunEnded(stamp, new RunResult(RunOutcome.Passed)));
        }

        await SeenAsync();

        if (isOver)
        {
            desk.Floor.ReplayCommand.Execute(null);
            await SeenAsync();
        }

        Task SeenAsync()
        {
            List<double> parts = [];
            List<int> onTheirWay = [];

            for (var picture = 0; picture < 250 && (picture == 0 || desk.Floor.IsMoving); picture++)
            {
                desk.Floor.Advance(TimeSpan.FromMilliseconds(16));

                if (machine.WorkPart is { } part)
                {
                    parts.Add(part);
                    onTheirWay.Add(desk.Floor.Packets.Count);
                }
            }

            // A second and a half of it from the beginning to the end, and the next message waits for that.
            Assert.InRange(parts.Count, 90, 96);
            Assert.Equal(parts.Order(), parts);
            Assert.InRange(parts[0], 0, 0.03);
            Assert.InRange(parts[^1], 0.97, 1);
            Assert.All(onTheirWay, count => Assert.Equal(0, count));
            Assert.Equal((false, null), (desk.Floor.IsMoving, machine.WorkPart));
            return Task.CompletedTask;
        }
    });

    [Fact(Timeout = 15_000)]
    public Task WhatSomebodyCanDoWithALot() => LineAsync((desk, run, lots) =>
    {
        StudioPage? page = null;
        desk.Get<StudioPages>().Wanted += (_, e) => page = e.Page;

        var menu = desk.Menu<LotsMenu>(lots.Rows[2]);
        Assert.False(menu.Single(entry => entry.Title == "Release").IsEnabled);
        MenuTests.Do(menu, "Follow it");
        Assert.Equal((StudioPage.Scenario, SmallFab.Process, "L1"), (page, desk.Scenario.Id, lots.Selected?.Id));
        MenuTests.Do(menu, "Go to “Bonder 01”");
        Assert.Equal((StudioPage.Floor, new SelectedEndpoint(SmallFab.FirstBonder)), (page, desk.Selection.Current));
        MenuTests.Do(menu, "Copy the number");
        Assert.Equal("L1", desk.Clipboard.Text);
        MenuTests.Do(desk.Menu<LotsMenu>(lots.Rows[2]), "Follow whichever comes last");
        Assert.Null(lots.Selected);
        Assert.DoesNotContain(desk.Menu<LotsMenu>(lots.Rows[2]), entry => entry.Title == "Follow whichever comes last");
        MenuTests.Do(menu, "Show it in the trace");
        Assert.Equal((StudioPage.Trace, "L1"), (page, desk.Trace.OnlyLot));

        MenuTests.Do(desk.Menu<LotsMenu>(lots.Rows[1]), "Release");
        Assert.Equal(["L2"], run.Made!.Released);
        return Task.CompletedTask;
    });

    /// <summary>The real thing, from the button to the last lot: nothing of it is written by a test.</summary>
    [Theory(Timeout = 60_000)]
    [InlineData("en-US")]
    [InlineData("vi-VN")]
    public Task ALineRunsInTheWindow(string culture) => Desk.EmptyAsync(
        async desk =>
        {
            desk.Session.New(SmallFab.For(3));
            var lots = desk.Get<LotsViewModel>();
            Assert.Equal((true, true), (lots.IsEmpty, lots.CanMake));

            desk.Run.Speed = desk.Run.Speeds[^1];
            desk.Run.StartCommand.Execute(null);
            Assert.Null(desk.Notice.Text);
            await desk.FinishAsync();

            Assert.Equal((true, false), (desk.Run.HasPassed, lots.IsEmpty));
            Assert.Equal(3, lots.Rows.Count);
            Assert.All(lots.Rows, row => Assert.Equal(LotState.Done, row.State));
            lots.Selected = lots.Rows[0];
            Assert.Equal(lots.Selected.Info.Product.Route.Count, lots.Visits.Count);
            Assert.Equal(lots.Selected.Info.Size, lots.Units.Count);
            Assert.NotNull(lots.Printed);

            lots.ShowTraceCommand.Execute(null);
            Assert.Contains(desk.Trace.Rows, row => row.Name == "S2F41");
            Assert.All(desk.Trace.Rows, row => Assert.Equal(lots.Selected.Id, row.Lot));
            Assert.All(desk.Floor.Stations.Where(station => !station.IsHost), station => Assert.NotEmpty(station.LineText));

            desk.Graph.Show(SmallFab.Process);
            Assert.StartsWith(lots.Selected.Id, desk.Graph.LotNote, StringComparison.Ordinal);
            Assert.Equal(NodeActivity.Done, desk.Node("completed").Activity);
        },
        culture);

    /// <summary>A message from the host to the machine.</summary>
    private static FrameSent Told(TraceStamp stamp, Id<Link> link) => new(stamp, link, 1, EndpointRole.Host, FrameKind.Data, 2, 41, false, null, ReadOnlyMemory<byte>.Empty);

    private static Issue Open => IssueKinds.Failed.At(IssueLocation.Project, ("reason", "the lid is open"));

    private static LotInfo Lot(string id, long number, Product product, LotState state, int step, double since) => new()
    {
        Id = id,
        Number = number,
        Product = product,
        IsHot = false,
        State = state,
        Step = step,
        Since = TimeSpan.FromSeconds(since),
        ReleasedAt = TimeSpan.Zero,
        Good = product.LotSize,
    };

    /// <summary>Runs a test on a line with a lot in each state, a hundred seconds after it has begun.</summary>
    private static Task LineAsync(Func<Desk, ScriptedRun, LotsViewModel, Task> test) => Desk.ScriptedAsync(async (desk, runs) =>
    {
        var lots = desk.Get<LotsViewModel>();
        desk.Session.New(SmallFab.Project with { Endpoints = [.. SmallFab.Project.Endpoints.Select((endpoint, number) => endpoint with { Placement = new Placement(number * 6, 0) })] });
        desk.Run.StartCommand.Execute(null);
        var (run, line) = (runs.Last!, runs.Last!.Made!);
        await Desk.UntilAsync(() => desk.Get<RunFeed>().Run == run);

        line.Has.AddRange(
        [
            Lot("L0", 1, Driver, LotState.Done, 2, 90) with { Good = 3, Visits = [new(0, SmallFab.Saw, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(45), [new(2, string.Empty)], []), new(1, SmallFab.Tester, TimeSpan.FromSeconds(50), TimeSpan.FromSeconds(80), [], [])] },
            Lot("L1", 2, Sensor, LotState.Running, 1, 70) with
            {
                Good = 5,
                Machine = SmallFab.FirstBonder,
                Until = TimeSpan.FromSeconds(130),
                Visits = [new(0, SmallFab.Saw, TimeSpan.FromSeconds(45), TimeSpan.FromSeconds(65), [new(3, "chipped")], []), new(1, SmallFab.FirstBonder, TimeSpan.FromSeconds(70), null, [], ["WIRE-0001"])],
            },
            Lot("L2", 3, Driver, LotState.Held, 1, 95) with { Trouble = Open, Visits = [new(0, SmallFab.Saw, TimeSpan.FromSeconds(65), TimeSpan.FromSeconds(90), [], [], Open)] },
            Lot("L3", 4, Sensor, LotState.Waiting, 0, 90) with { IsHot = true },
        ]);
        line.At.AddRange(
        [
            new(SmallFab.Saw, MachineWork.Idle, null, TimeSpan.FromSeconds(90), null, 1, 3, TimeSpan.Zero),
            new(SmallFab.FirstBonder, MachineWork.Busy, "L1", TimeSpan.FromSeconds(70), TimeSpan.FromSeconds(130), 1, 3, TimeSpan.Zero),
            new(SmallFab.Tester, MachineWork.Down, null, TimeSpan.FromSeconds(10), null, 0, 0, TimeSpan.Zero, Open),
        ]);
        await PassAsync(desk, run, 100);
        await test(desk, run, lots);
    });

    /// <summary>Lets the clock of the run go on, for as long as it takes until everything has asked the line again.</summary>
    private static async Task PassAsync(Desk desk, ScriptedRun run, double seconds)
    {
        var ticks = 0;
        run.Elapsed = TimeSpan.FromSeconds(seconds);
        desk.Get<RunFeed>().Ticked += Note;

        for (var asked = 1; asked <= 3; asked++)
        {
            desk.Time.Advance(TimeSpan.FromMilliseconds(100));
            await Desk.UntilAsync(() => ticks >= asked);
        }

        desk.Get<RunFeed>().Ticked -= Note;

        void Note(object? sender, EventArgs e) => ticks++;
    }

    private static async Task HappensAsync(Desk desk, ScriptedRun run, Func<TraceStamp, TraceEvent> make)
    {
        var count = run.Count;
        long seen = 0;
        desk.Get<RunFeed>().Arrived += Note;
        run.Add(make);
        await Desk.UntilAsync(() => seen > count);
        desk.Get<RunFeed>().Arrived -= Note;

        void Note(object? sender, TraceArrivedEventArgs e) => seen = e.Events[^1].Sequence;
    }
}
