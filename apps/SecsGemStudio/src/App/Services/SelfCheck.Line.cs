// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGemStudio.Presentation;
using Barbatos.SecsGemStudio.Presentation.Arranging;
using Barbatos.SecsGemStudio.Presentation.Production;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.App.Services;

/// <content>Watches the three factories at work, and says what one of them makes, as somebody would.</content>
internal sealed partial class SelfCheck
{
    private const int LotsToMake = 5;

    /// <returns>What is not as it should be. There is nothing in it if all is well.</returns>
    private async Task<IReadOnlyList<string>> RunLinesAsync(MainWindow window, string folder)
    {
        List<string> wrong = [];

        foreach (var sample in shell.Factories)
        {
            await shell.OpenSampleCommand.ExecuteAsync(sample);
            panels.Arrange(StandardArrangements.All.Single(standard => standard.Key == "view.drawing").Where);

            foreach (var scenario in tree.Scenarios.ToList())
            {
                window.Show(StudioPage.Scenario);
                tree.SelectCommand.Execute(scenario);
                await SettleAsync();
                Picture(window, folder, $"13-{sample.Key}-{tree.Scenarios.IndexOf(scenario) + 1}");
            }

            panels.Arrange(StandardArrangements.All.Single(standard => standard.Key == "view.watching").Where);

            if (sample == shell.Factories[0])
            {
                await PlanAsync(window, folder);
            }

            production.Plan.Lots = LotsToMake.ToString(CultureInfo.InvariantCulture);
            run.StartCommand.Execute(null);

            // At the speed that it has chosen, so this is also how long somebody waits until there is something to see.
            await UntilAsync(() => lots.Rows.Count > 2, TimeSpan.FromSeconds(30));
            window.Show(StudioPage.Floor);
            window.Show(StudioPage.Lots);
            lots.Selected = lots.Rows[^1];
            await SettleAsync();
            Picture(window, folder, $"13-{sample.Key}");

            if (sample == shell.Factories[0])
            {
                Picture(window, folder, $"{Manual}/line");
            }

            run.Speed = run.Speeds[^1];
            await UntilAsync(() => !run.IsRunning, TimeSpan.FromSeconds(60));
            var held = lots.Rows.Count(row => row.State == LotState.Held);

            // What a wafer measures holds one of its lots, and none of the others.
            if (lots.Rows.Count != LotsToMake || held != (sample.Key == "wafers" ? 1 : 0) || lots.Rows.Any(row => row.State is not (LotState.Done or LotState.Held)))
            {
                wrong.Add($"{sample.Key} should make {LotsToMake} lots. It has {lots.Rows.Count}: {string.Join(", ", lots.Rows.Take(10).Select(row => $"{row.Id} {row.State} {row.Info.Trouble?.Kind}"))}.");
            }

            lots.Selected = held > 0 ? lots.Rows.First(row => row.State == LotState.Held) : lots.Rows[^1];
            await SettleAsync();
            Picture(window, folder, $"13-{sample.Key}-lots");

            if (sample == shell.Factories[0])
            {
                lots.Unit = lots.Units.FirstOrDefault(unit => unit.IsBad) ?? lots.Units[0];
                await SettleAsync();
                Picture(window, folder, $"{Manual}/lots");
            }

            lots.ShowTraceCommand.Execute(null);
            await SettleAsync();
            Picture(window, folder, $"13-{sample.Key}-trace");

            if (lots.Printed is null || trace.Rows.Count == 0 || trace.Rows.Any(row => row.Lot != lots.Selected?.Id))
            {
                wrong.Add($"A lot of {sample.Key} has no code, or the trace does not show it alone.");
            }

            trace.ShowAllLotsCommand.Execute(null);

            while (shell.CanUndo)
            {
                shell.UndoCommand.Execute(null);
                await SettleAsync();
            }
        }

        panels.Arrange(StandardArrangements.Default);
        return wrong;
    }

    /// <summary>Gives a product one more step, and takes it back.</summary>
    private async Task PlanAsync(MainWindow window, string folder)
    {
        window.Show(StudioPage.Production);
        production.Route.Selected = production.Route.Rows[3];
        await SettleAsync();
        Picture(window, folder, "13-production");
        Picture(window, folder, $"{Manual}/production");

        production.Route.AddCommand.Execute(null);
        ((OperationRow)production.Route.Rows[^1]).Machines[0].IsTaken = true;
        production.Route.Selected = production.Route.Rows[^1];
        production.Step!.Materials.AddCommand.Execute(null);
        await SettleAsync();
        Picture(window, folder, "13-production-step");

        while (shell.CanUndo)
        {
            shell.UndoCommand.Execute(null);
            await SettleAsync();
        }
    }
}
