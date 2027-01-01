// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Floor;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Production;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Presentation.Samples;
using Barbatos.SecsGemStudio.Running;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>The factories that somebody can watch. Whatever they teach has to be right, and they have to run for as long as somebody likes.</summary>
public sealed class FactorySampleTests
{
    public static TheoryData<string, string> Factories
    {
        get
        {
            var all = new TheoryData<string, string>();

            foreach (var sample in StudioSamples.Factories)
            {
                foreach (var culture in PresentationServiceCollectionExtensions.Cultures)
                {
                    all.Add(sample.Key, culture);
                }
            }

            return all;
        }
    }

    /// <summary>Nothing is wrong with it, everything in it is used, and nothing in its drawings lies on anything.</summary>
    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Factories))]
    public Task ItIsRightInEveryLanguage(string key, string culture) => Desk.EmptyAsync(
        async desk =>
        {
            await OpenAsync(desk, key);
            var (project, texts) = (desk.Project.Project!, desk.Texts);
            Assert.Empty(desk.Project.State!.Issues);

            var route = project.Products.SelectMany(product => product.Route).ToList();
            Assert.InRange(project.Products.Max(product => product.Route.Count), 6, 10);
            Assert.Equal(project.Endpoints.Where(endpoint => endpoint.Role == EndpointRole.Equipment).Select(machine => machine.Id).Order(), route.SelectMany(step => step.Machines).Distinct().Order());
            Assert.Equal(project.Scenarios.Select(scenario => scenario.Id).Order(), project.ScenariosOfLine().Select(scenario => scenario.Id).Order());
            Assert.All(route, step => Assert.NotEmpty(step.Recipe));

            // What is seen first is what happens to a lot, and not the making ready.
            Assert.Equal("process", desk.Scenario.Id.Value);

            // No name and no comment is still the key of one.
            var words = project.Scenarios.SelectMany(scenario => scenario.Nodes.Select(node => node.Comment).Concat(scenario.Groups.Select(group => group.Title)).Append(scenario.Name))
                .Concat(route.Select(step => step.Name)).Append(project.Name);
            Assert.All(words, word => Assert.DoesNotMatch("^[a-z]+\\.[a-z-]+$", word));

            // It never says for whom it is, so that it is for the machine that has the lot.
            Assert.All(project.Scenarios.SelectMany(scenario => scenario.Nodes), node => Assert.Null(node.Endpoint));

            foreach (var scenario in project.Scenarios)
            {
                foreach (var node in scenario.Nodes)
                {
                    Assert.DoesNotContain(
                        scenario.Nodes,
                        other => other.Id != node.Id && Math.Abs(other.Position.X - node.Position.X) < 230 && Math.Abs(other.Position.Y - node.Position.Y) < 180);
                }

                // A frame goes round all of its steps, and what else is in there seems to belong to it.
                desk.Graph.Show(scenario.Id);
                await desk.PassAsync(() => desk.Graph.Scenario?.Id == scenario.Id);
                var places = desk.Graph.Groups.Select(frame => (Name: frame.Title, frame.Area))
                    .Concat(desk.Graph.Items.OfType<NoteViewModel>().Select(note => (Name: "note", note.Area))).ToList();

                foreach (var (name, area) in places)
                {
                    Assert.DoesNotContain(places, other => other.Name != name && other.Area.AwayFrom(area) < 20);
                }
            }

            foreach (var endpoint in project.Endpoints)
            {
                Assert.DoesNotContain(project.Endpoints, other => other.Id != endpoint.Id && FloorPlan.AreaOf(other).Meets(FloorPlan.AreaOf(endpoint)));
            }
        },
        culture);

    /// <summary>Lot after lot comes through. What is on hold is there because the sample means it to be.</summary>
    [Theory(Timeout = 60_000)]
    [InlineData("packaging", 0)]
    [InlineData("wafers", 1)]
    [InlineData("boards", 0)]
    public Task ItsLotsComeThrough(string key, int held) => Desk.EmptyAsync(async desk =>
    {
        await OpenAsync(desk, key);
        Assert.Equal((true, true), (desk.Run.HasLine, desk.Run.RunsLine));
        desk.Project.Apply("edit.plan", new SetPlan(desk.Project.Project!.Plan with { Lots = 6 }));
        desk.Run.Speed = desk.Run.Speeds[^1];
        desk.Run.StartCommand.Execute(null);
        Assert.True(desk.Run.IsRunning, desk.Notice.Text);
        await desk.FinishAsync();

        var lots = desk.Get<LotsViewModel>();
        var line = desk.Get<RunFeed>().Run!.Line!;
        Assert.Equal((6 - held, held), (line.Count.Done, line.Count.Held));
        Assert.Equal(held > 0, desk.Run.HasPassed == false);
        Assert.Equal(6, lots.Rows.Count);

        // Each has gone through its whole route, and every unit has a number that no other has.
        Assert.All(line.Lots.Where(lot => lot.State == LotState.Done), lot => Assert.Equal(lot.Product.Route.Count, lot.Visits.Count));
        var codes = line.Lots.SelectMany(lot => line.UnitsOf(lot.Id)).Select(unit => unit.Code).ToList();
        Assert.Equal(line.Lots.Sum(lot => lot.Size), codes.Distinct().Count());
        Assert.InRange((double)line.Count.Good / (line.Count.Good + line.Count.Bad), 0.85, 1);

        // A wide line is what holds a lot, and nothing else went wrong with any.
        Assert.Equal(Enumerable.Repeat("SGS3004", held), line.Lots.Where(lot => lot.Trouble is not null).Select(lot => lot.Trouble!.Kind.Code));
        Assert.All(line.Machines, machine => Assert.Null(machine.Trouble));

        // A wire breaks now and then. The machine says so, mends it and goes on.
        var alarms = desk.Get<RunFeed>().Run!.Trace.Read().OfType<AlarmChanged>().ToList();
        Assert.Equal(key == "packaging", alarms.Count > 0);
        Assert.Equal(alarms.Count(alarm => alarm.IsSet), alarms.Count(alarm => !alarm.IsSet));
    });

    /// <summary>A lot comes in every few seconds, whether a factory takes minutes or an hour for that.</summary>
    [Theory(Timeout = 15_000)]
    [InlineData(1, 1)]
    [InlineData(5, 1)]
    [InlineData(60, 10)]
    [InlineData(330, 50)]
    [InlineData(600, 100)]
    [InlineData(86400, 1000)]
    public Task ItRunsAsFastAsSomebodyCanFollow(int seconds, double speed) => Desk.EmptyAsync(async desk =>
    {
        var project = StudioSamples.Factories[0].Make(desk.Texts);
        desk.Session.New(project with { Plan = project.Plan with { ReleaseSeconds = seconds } });
        await Desk.UntilAsync(() => desk.Run.HasLine);
        Assert.Equal(speed, desk.Run.Speed.Speed);

        // What somebody chooses stays, whatever they change in the plan. A scenario by itself has a speed of its own.
        desk.Run.Speed = desk.Run.Speeds.Single(choice => choice.Speed == 20);
        desk.Project.Apply("edit.plan", new SetPlan(desk.Project.Project!.Plan with { ReleaseSeconds = 7 }));
        Assert.Equal(20, desk.Run.Speed.Speed);
        desk.Run.RunsLine = false;
        Assert.Equal(1, desk.Run.Speed.Speed);
    });

    /// <summary>A reel was bad, or somebody has a board in their hand. Both lead to the lots.</summary>
    [Fact(Timeout = 60_000)]
    public Task AReelAndABoardLeadToTheirLots() => Desk.EmptyAsync(async desk =>
    {
        await OpenAsync(desk, "boards");
        desk.Project.Apply("edit.plan", new SetPlan(desk.Project.Project!.Plan with { Lots = 15 }));
        desk.Run.Speed = desk.Run.Speeds[^1];
        desk.Run.StartCommand.Execute(null);
        await desk.FinishAsync();

        var (lots, line) = (desk.Get<LotsViewModel>(), desk.Get<RunFeed>().Run!.Line!);
        lots.Search = "r10k-001";
        var used = line.Lots.Where(lot => lot.Visits.Any(visit => visit.Materials.Contains("R10K-001"))).Select(lot => lot.Id).ToList();
        Assert.InRange(used.Count, 1, 14);
        Assert.Equal(used.Order(), lots.Rows.Select(row => row.Id).Order());

        var unit = line.UnitsOf(line.Lots[3].Id)[4];
        lots.Search = unit.Code.ToLowerInvariant();
        Assert.Equal(line.Lots[3].Id, Assert.Single(lots.Rows).Id);
        lots.Search = $"{line.Lots[3].Id}-999";
        Assert.Empty(lots.Rows);
    });

    /// <summary>A line goes on for ever. With another project open nobody could stop it, and what it made would stand there as if that one had.</summary>
    [Fact(Timeout = 30_000)]
    public Task AnotherProjectEndsIt() => Desk.EmptyAsync(async desk =>
    {
        await OpenAsync(desk, "boards");
        desk.Run.StartCommand.Execute(null);
        await desk.PassAsync(() => desk.Get<LotsViewModel>().Rows.Count > 1);
        desk.Get<LotsViewModel>().Selected = desk.Get<LotsViewModel>().Rows[0];
        var run = desk.Get<RunFeed>().Run!;

        // A Linktest on each of seven links is not what somebody reads here. Who wants to see them does from then on.
        Assert.False(desk.Trace.ShowsControl);
        Assert.NotEmpty(desk.Trace.Rows);
        Assert.DoesNotContain(desk.Trace.Rows, row => row.Kind == TraceKind.Control);
        desk.Trace.ShowsControl = true;
        Assert.Contains(desk.Trace.Rows, row => row.Kind == TraceKind.Control);

        await OpenAsync(desk, "wafers");
        await Desk.UntilAsync(() => run.State == RunState.Ended);
        Assert.Equal((false, null, string.Empty, "00:00.0", false), (desk.Run.IsRunning, desk.Run.HasPassed, desk.Run.Status, desk.Run.Elapsed, desk.Run.IsClockItsOwn));
        Assert.Empty(desk.Trace.Rows);
        Assert.Empty(desk.Get<LotsViewModel>().Rows);
        Assert.Null(desk.Get<LotsViewModel>().Selected);

        // Its last words come later, and are not for this one.
        await Desk.SettleAsync();
        Assert.Empty(desk.Trace.Rows);

        desk.Run.StartCommand.Execute(null);
        await desk.PassAsync(() => desk.Get<LotsViewModel>().Rows.Count > 0);
        Assert.StartsWith("W", desk.Get<LotsViewModel>().Rows[0].Id, StringComparison.Ordinal);
        Assert.True(desk.Trace.ShowsControl);
        desk.Run.StopCommand.Execute(null);
        await desk.FinishAsync();
    });

    /// <summary>An agent has begun a run, and before the window hears of it somebody opens another project.</summary>
    [Fact(Timeout = 30_000)]
    public Task ARunThatNobodyHasHeardOfIsNotOfTheNextProject() => Desk.EmptyAsync(async desk =>
    {
        await OpenAsync(desk, "boards");
        var runs = desk.Get<IRunControl>();
        var agent = new Thread(() => runs.Start(null));
        agent.Start();
        agent.Join();
        Assert.NotNull(runs.Current);
        Assert.Null(desk.Get<RunFeed>().Run);

        await OpenAsync(desk, "wafers");
        await Desk.UntilAsync(() => runs.Current!.State == RunState.Ended);
        await Desk.SettleAsync();
        Assert.Null(desk.Get<RunFeed>().Run);
        Assert.False(desk.Run.IsRunning);
    });

    internal static async Task OpenAsync(Desk desk, string key)
    {
        await desk.Shell.OpenSampleCommand.ExecuteAsync(desk.Shell.Factories.Single(sample => sample.Key == key));
        await Desk.UntilAsync(() => desk.Project.Project?.Name == desk.Texts[$"{key}.name"]);
    }
}
