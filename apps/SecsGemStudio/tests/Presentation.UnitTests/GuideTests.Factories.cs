// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Presentation.Floor;
using Barbatos.SecsGemStudio.Presentation.Menus;
using Barbatos.SecsGemStudio.Presentation.Production;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>The guides of the factories. Each thing that one asks for is done while the line runs, as somebody at the window would.</summary>
public sealed partial class GuideTests
{
    [Theory(Timeout = 120_000)]
    [MemberData(nameof(Cultures))]
    public Task TheChipsCanBeFollowedToTheirEnd(string culture) => Desk.EmptyAsync(
        async desk =>
        {
            var follow = await Follower.OpenAsync(desk, "packaging");
            var lots = desk.Get<LotsViewModel>();
            follow.Reads("look");
            await follow.DoesAsync("run", () => RunLineAsync(desk, line => line.Count.Released > 2));
            await follow.DoesAsync("lot", () => SelectAsync(desk, lots, row => row == lots.Rows.ElementAtOrDefault(1)));
            await follow.DoesAsync("trace", () =>
            {
                lots.ShowTraceCommand.Execute(null);
                return Task.CompletedTask;
            });

            // What the guide says will be seen: two commands and two events of every machine.
            await desk.PassAsync(() => Messages().Count() == 6);
            Assert.Equal(["S2F41", "S2F42", "S2F41", "S2F42", "S6F11", "S6F12"], Messages());
            Assert.All(desk.Trace.Rows, row => Assert.Equal(lots.Selected!.Id, row.Lot));
            desk.Trace.OnlyLot = null;

            await follow.DoesAsync("chip", async () =>
            {
                await PassAsync(desk, line => line.Count.Done > 1);
                await SelectAsync(desk, lots, row => row.State == LotState.Done);
                await desk.PassAsync(() => lots.Units.Count > 3);
                lots.Unit = lots.Units[3];
                Assert.NotNull(lots.Printed);
                Assert.Contains(lots.Visits, visit => visit.Materials.Contains("GOLD-", StringComparison.Ordinal));
            });
            await follow.DoesAsync("cut", async () =>
            {
                await PassAsync(desk, line => line.Machines.Single(machine => machine.Machine.Value == "saw-01").Work == MachineWork.Busy);
                var menu = desk.Menu<ProjectMenu>(desk.Tree.Links.Single(link => link.Target == new SelectedLink(new("mes-saw-01"))));
                MenuTests.Do(menu, desk.Texts["node.fault.cut-cable.name"]);
                await PassAsync(desk, line => line.Count.Held > 0);

                // The others have gone on meanwhile.
                Assert.Equal(1, Line(desk).Count.Held);
                Assert.NotEqual(MachineWork.Down, Line(desk).Machines.Single(machine => machine.Machine.Value == "saw-01").Work);
            });
            await follow.DoesAsync("release", async () =>
            {
                await SelectAsync(desk, lots, row => row.State == LotState.Held);
                Assert.NotEmpty(lots.Trouble);
                lots.ReleaseCommand.Execute(null);
                await PassAsync(desk, line => line.Count.Held == 0);
            });
            await follow.DoesAsync("faster", async () =>
            {
                desk.Run.StopCommand.Execute(null);
                await desk.FinishAsync();
                desk.Get<ProductionViewModel>().Plan.ReleaseSeconds = "200";
                Assert.Equal(200, desk.Project.Project!.Plan.ReleaseSeconds);
                desk.Run.Speed = desk.Run.Speeds[^1];
                await RunLineAsync(desk, line => line.Machines.Any(machine => machine is { Machine.Value: "saw-01", Waiting: > 1 }));
                await PassAsync(desk, line => line.Machines.Any(machine => machine is { Machine.Value: "die-01", Waiting: > 1 }));
            });

            follow.IsOver();
            await StopAsync(desk);

            IEnumerable<string> Messages() => desk.Trace.Rows.Where(row => row.Name.StartsWith('S')).Select(row => row.Name).Take(6);
        },
        culture);

    [Theory(Timeout = 120_000)]
    [MemberData(nameof(Cultures))]
    public Task TheWafersCanBeFollowedToTheirEnd(string culture) => Desk.EmptyAsync(
        async desk =>
        {
            var follow = await Follower.OpenAsync(desk, "wafers");
            var lots = desk.Get<LotsViewModel>();
            follow.Reads("look");
            await follow.DoesAsync("run", () => RunLineAsync(desk, line => line.Count.Released > 2));
            await follow.DoesAsync("queue", () => PassAsync(desk, line => line.Machines.Single(machine => machine.Machine.Value == "litho-01").Waiting > 0));
            await follow.DoesAsync("hot", async () =>
            {
                await PassAsync(desk, line => line.Lots.Any(lot => lot.IsHot));
                await SelectAsync(desk, lots, row => row.IsHot);
            });
            await follow.DoesAsync("held", async () =>
            {
                await PassAsync(desk, line => line.Count.Held > 0);

                // Somebody who watches has not waited for longer than a minute for this.
                Assert.InRange(Line(desk).Count.Released, 2, 9);
                await SelectAsync(desk, lots, row => row.State == LotState.Held);
                Assert.Contains("52", lots.Trouble, StringComparison.Ordinal);
                Assert.Contains("48", lots.Trouble, StringComparison.Ordinal);
            });
            var held = lots.Selected!.Id;
            await follow.DoesAsync("release", async () =>
            {
                lots.ReleaseCommand.Execute(null);
                await PassAsync(desk, line => line.Count.Held == 0);
            });
            await follow.DoesAsync("again", async () =>
            {
                await PassAsync(desk, line => line.Find(held)!.State == LotState.Done);
                await SelectAsync(desk, lots, row => row.Id == held);
                var exposures = Line(desk).Find(held)!.Visits.Where(visit => visit.Machine.Value == "litho-01").ToList();
                Assert.Equal(2, exposures.Count);
                Assert.Equal(2, exposures.Select(visit => Line(desk).Find(held)!.Product.Route[visit.Step].Recipe).Distinct().Count());
            });

            follow.IsOver();
            await StopAsync(desk);
        },
        culture);

    [Theory(Timeout = 120_000)]
    [MemberData(nameof(Cultures))]
    public Task TheBoardsCanBeFollowedToTheirEnd(string culture) => Desk.EmptyAsync(
        async desk =>
        {
            var follow = await Follower.OpenAsync(desk, "boards");
            var lots = desk.Get<LotsViewModel>();
            follow.Reads("look");
            await follow.DoesAsync("run", () => RunLineAsync(desk, line => line.Count.Released > 2));
            await follow.DoesAsync("board", async () =>
            {
                await PassAsync(desk, line => line.Count.Done > 0);
                await SelectAsync(desk, lots, row => row.State == LotState.Done);
                await desk.PassAsync(() => lots.Units.Count > 0);
                lots.Unit = lots.Units[0];
                var matrix = lots.Printed;
                lots.IsQr = true;
                Assert.NotEqual(matrix, lots.Printed);
            });
            await follow.DoesAsync("reel", () =>
            {
                lots.Search = "R10K-001";
                Assert.NotEmpty(lots.Rows);
                Assert.All(lots.Rows, row => Assert.Contains(Line(desk).Find(row.Id)!.Visits, visit => visit.Materials.Contains("R10K-001")));
                return Task.CompletedTask;
            });
            await follow.DoesAsync("shift", async () =>
            {
                lots.Search = string.Empty;
                desk.Run.Speed = desk.Run.Speeds[^1];
                Assert.Equal("1000×", desk.Run.Speed.Text);
                await PassAsync(desk, line => line.Count.Done >= 40);
            });
            follow.Reads("own");

            follow.IsOver();
            await StopAsync(desk);
        },
        culture);

    private static ILine Line(Desk desk) => desk.Get<RunFeed>().Run!.Line!;

    private static async Task RunLineAsync(Desk desk, Func<ILine, bool> isSo)
    {
        desk.Run.StartCommand.Execute(null);
        Assert.True(desk.Run.IsRunning, desk.Notice.Text);
        await PassAsync(desk, isSo);
    }

    /// <summary>Lets the line go on until something is so.</summary>
    private static async Task PassAsync(Desk desk, Func<ILine, bool> isSo)
    {
        await desk.PassAsync(() => isSo(Line(desk)) || !desk.Run.IsRunning);
        Assert.True(isSo(Line(desk)), $"It ended before that: {desk.Run.Status} {desk.Notice.Text}");
    }

    /// <summary>Selects a lot as soon as it is in the list. That hears of it a little after the line has it.</summary>
    private static async Task SelectAsync(Desk desk, LotsViewModel lots, Func<LotRow, bool> isIt)
    {
        await desk.PassAsync(() => lots.Rows.Any(isIt));
        lots.Selected = lots.Rows.First(isIt);
    }

    private static async Task StopAsync(Desk desk)
    {
        desk.Run.StopCommand.Execute(null);
        await desk.FinishAsync();
    }
}
