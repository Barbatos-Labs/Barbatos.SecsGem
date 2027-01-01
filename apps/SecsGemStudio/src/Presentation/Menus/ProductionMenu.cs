// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Machines;
using Barbatos.SecsGemStudio.Presentation.Production;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.Menus;

/// <summary>Knows what somebody can do with a step of a route, or with what goes into the units there.</summary>
public sealed class ProductionMenu(ProductionViewModel production, ScenarioGraphViewModel graph, StudioPages pages, IStudioTexts texts) : IMenuSource
{
    /// <inheritdoc/>
    public IReadOnlyList<MenuEntry> MenuFor(object? about)
    {
        if (about is DefinitionTable all)
        {
            return production.HasProducts ? [new MenuEntry(texts["machine.add"], () => all.AddCommand.Execute(null))] : [];
        }

        if (about is not DefinitionRow row || TableOf(row) is not { } table)
        {
            return [];
        }

        table.Selected = row;

        return MenuEntry.Groups(
            row is OperationRow step ? [.. Open(step.Scenario), .. Open(step.Preparation)] : [],
            [
                new MenuEntry(texts["menu.duplicate"], row.IsWrong ? null : () => table.Duplicate(row)),
                new MenuEntry(texts["machine.add"], () => table.AddCommand.Execute(null)),
            ],
            [
                new MenuEntry(texts["menu.move-up"], table.MoveUpCommand.CanExecute(null) ? () => table.MoveUpCommand.Execute(null) : null) { Detail = "Alt+↑" },
                new MenuEntry(texts["menu.move-down"], table.MoveDownCommand.CanExecute(null) ? () => table.MoveDownCommand.Execute(null) : null) { Detail = "Alt+↓" },
            ],
            [new MenuEntry(texts["menu.delete"], () => table.Remove(row))]);
    }

    private DefinitionTable? TableOf(DefinitionRow row)
        => production.Route.Rows.Contains(row) ? production.Route : production.Step?.Materials is { } materials && materials.Rows.Contains(row) ? materials : null;

    private IEnumerable<MenuEntry> Open(ScenarioChoice? choice) => choice is not { Id: { } scenario } ? [] :
    [
        new MenuEntry(texts.Fill("menu.open-scenario", ("what", choice.Name)), () =>
        {
            graph.Show(scenario);
            pages.Show(StudioPage.Scenario);
        }),
    ];
}

/// <summary>Knows what somebody can do with a lot.</summary>
public sealed class LotsMenu(LotsViewModel lots, ScenarioGraphViewModel graph, StudioPages pages, ISelection selection, IStudioClipboard clipboard, Notice notice, IStudioTexts texts) : IMenuSource
{
    /// <inheritdoc/>
    public IReadOnlyList<MenuEntry> MenuFor(object? about)
    {
        IEnumerable<MenuEntry> all = lots.Held > 0 ? [new MenuEntry(texts["menu.release-all"], () => lots.ReleaseAllCommand.Execute(null))] : [];

        if (about is not LotRow row)
        {
            return [.. all];
        }

        // The step that it is at, or the last one that it was at.
        var route = row.Info.Product.Route;
        var step = route.Count == 0 ? null : route[Math.Min(row.Info.Step, route.Count - 1)];

        return MenuEntry.Groups(
            [
                new MenuEntry(texts["menu.release"], row.State == LotState.Held ? () => lots.ReleaseCommand.Execute(row) : null) { Tip = texts["lots.release-tip"] },
                .. all,
            ],
            [
                new MenuEntry(texts["menu.lot-trace"], () => lots.ShowTraceCommand.Execute(row)),
                .. step?.Scenario is { } scenario ? [new MenuEntry(texts["menu.follow-lot"], () => Follow(row, scenario))] : Array.Empty<MenuEntry>(),
                .. lots.Selected is not null ? [new MenuEntry(texts["menu.follow-latest"], () => lots.Selected = null)] : Array.Empty<MenuEntry>(),
                .. row.Info.Machine is { } machine ? [new MenuEntry(texts.Fill("menu.go-to", ("what", row.Machine)), () => Go(machine))] : Array.Empty<MenuEntry>(),
            ],
            [new MenuEntry(texts["menu.copy-number"], () => Copy(row.Id))]);
    }

    /// <summary>Shows on the canvas what it does.</summary>
    private void Follow(LotRow row, Id<Scenario> scenario)
    {
        lots.Selected = row;
        graph.Show(scenario);
        pages.Show(StudioPage.Scenario);
    }

    private void Go(Id<Endpoint> machine)
    {
        selection.Select(new SelectedEndpoint(machine));
        pages.Show(StudioPage.Floor);
    }

    private void Copy(string text)
    {
        if (!clipboard.Put(text))
        {
            notice.Say("menu.no-clipboard");
        }
    }
}
