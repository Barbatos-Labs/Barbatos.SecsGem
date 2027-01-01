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

/// <content>Says what the factory makes, as somebody would, and runs the line until the last lot is done.</content>
internal sealed partial class SelfCheck
{
    private const int LotsToMake = 4;

    /// <returns>What is not as it should be. There is nothing in it if all is well.</returns>
    private async Task<IReadOnlyList<string>> RunLineAsync(MainWindow window, string folder)
    {
        List<string> wrong = [];
        await shell.OpenSampleCommand.ExecuteAsync(null);
        panels.Arrange(StandardArrangements.All.Single(standard => standard.Key == "view.watching").Where);
        window.Show(StudioPage.Production);
        production.AddCommand.Execute(null);
        var made = production.Route.Rows.Count;
        production.Route.AddCommand.Execute(null);
        production.Plan.Lots = LotsToMake.ToString(CultureInfo.InvariantCulture);
        ((OperationRow)production.Route.Rows[1]).Machines[0].IsTaken = true;
        ((OperationRow)production.Route.Rows[0]).FailRate = "20";
        production.Route.Selected = production.Route.Rows[0];
        production.Step!.Materials.AddCommand.Execute(null);
        await SettleAsync();
        Picture(window, folder, "13-production");

        run.Speed = run.Speeds.First(choice => choice.Speed >= 50);
        run.StartCommand.Execute(null);
        await UntilAsync(() => lots.Rows.Count > 1, TimeSpan.FromSeconds(30));
        window.Show(StudioPage.Floor);
        window.Show(StudioPage.Lots);
        lots.Selected = lots.Rows[^1];
        await SettleAsync();
        Picture(window, folder, "13-line");

        run.Speed = run.Speeds[^1];
        await UntilAsync(() => !run.IsRunning, TimeSpan.FromSeconds(30));
        lots.Selected = lots.Rows[^1];
        await SettleAsync();
        Picture(window, folder, "13-lots");
        lots.ShowTraceCommand.Execute(null);
        await SettleAsync();
        Picture(window, folder, "13-trace-of-a-lot");

        if (made != 1 || run.HasPassed != true || lots.Rows.Count != LotsToMake || lots.Rows.Any(row => row.State != LotState.Done))
        {
            wrong.Add($"A line should make {LotsToMake} lots. It has {lots.Rows.Count}: {string.Join(", ", lots.Rows.Take(10).Select(row => $"{row.Id} {row.State} {row.Info.Trouble?.Kind}"))}.");
        }

        if (lots.Printed is null || trace.Rows.Count == 0 || trace.Rows.Any(row => row.Lot != lots.Selected?.Id))
        {
            wrong.Add("A lot has no code, or the trace does not show it alone.");
        }

        trace.ShowAllLotsCommand.Execute(null);
        panels.Arrange(StandardArrangements.Default);

        while (shell.CanUndo)
        {
            shell.UndoCommand.Execute(null);
            await SettleAsync();
        }

        return wrong;
    }
}
