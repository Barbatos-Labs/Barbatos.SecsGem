// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Floor;
using Barbatos.SecsGemStudio.Presentation.Production;
using Barbatos.SecsGemStudio.Presentation.Projects;
using Barbatos.SecsGemStudio.Presentation.Running;

namespace Barbatos.SecsGemStudio.Presentation.Menus;

/// <summary>Knows what somebody can do on the floor. A click with the button on the right has selected what is there.</summary>
public sealed class FloorMenu(FloorViewModel floor, ProjectTreeViewModel tree, ProjectDesk desk, ISelection selection, TraceViewModel trace, ProjectMenu ofProject, TraceMenu ofTrace, LotsViewModel lots, LotsMenu ofLots, IStudioTexts texts) : IMenuSource
{
    /// <inheritdoc/>
    public IReadOnlyList<MenuEntry> MenuFor(object? about) => floor.PickedLot is { } lot && lots.RowOf(lot) is { } picked ? ofLots.MenuFor(picked) : selection.Current switch
    {
        SelectedEvent when trace.Selected is { } row => ofTrace.MenuFor(row),
        { } selected when tree.RowOf(selected) is { } row => ofProject.MenuFor(row),
        _ when desk.Project is null => [],
        _ => MenuEntry.Groups(
            [new MenuEntry(texts["menu.machine-here"], () => tree.AddMachineAt(floor.Spot))],
            [
                new MenuEntry(texts["floor.arrange"], () => floor.ArrangeCommand.Execute(null)),
                new MenuEntry(texts["menu.show-all"], () => floor.ShowAllCommand.Execute(null)) { Detail = "Home" },
            ],
            [
                new MenuEntry(texts["floor.follow"], () => floor.IsFollowing = !floor.IsFollowing) { IsChecked = floor.IsFollowing },
                new MenuEntry(texts["floor.replay"], floor.CanReplay ? () => floor.ReplayCommand.Execute(null) : null),
            ]),
    };
}
