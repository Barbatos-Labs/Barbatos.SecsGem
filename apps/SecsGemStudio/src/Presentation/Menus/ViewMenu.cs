// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Presentation.Arranging;

namespace Barbatos.SecsGemStudio.Presentation.Menus;

/// <summary>What can be done with the panels of the window, or with the one whose name was clicked on.</summary>
public sealed class ViewMenu(PanelsViewModel panels, IStudioTexts texts) : IMenuSource
{
    /// <inheritdoc/>
    public IReadOnlyList<MenuEntry> MenuFor(object? about) => about is StudioPage page ? OfPanel(page) : OfAll();

    private IReadOnlyList<MenuEntry> OfPanel(StudioPage page)
    {
        var state = panels.StateOf(page);

        return MenuEntry.Groups(
            [
                state == PanelState.Floating
                    ? new MenuEntry(texts["view.dock"], () => panels.Dock(page))
                    : new MenuEntry(texts["view.float"], () => panels.Float(page)) { Tip = texts["view.float-tip"] },
                .. state switch
                {
                    PanelState.Docked when panels.CanTuck(page) => [new MenuEntry(texts["view.tuck"], () => panels.Tuck(page)) { Tip = texts["view.tuck-tip"] }],
                    PanelState.Tucked => [new MenuEntry(texts["view.pin"], () => panels.Dock(page))],
                    _ => Array.Empty<MenuEntry>(),
                },
                new MenuEntry(texts["view.close"], () => panels.Close(page)),
            ],
            [
                new MenuEntry(texts["view.panels"]) { Children = [.. Panels()] },
                Reset(),
            ]);
    }

    private IReadOnlyList<MenuEntry> OfAll() => MenuEntry.Groups(
        Panels(),
        [
            .. StandardArrangements.All.Select(standard => Arrange(texts[standard.Key], standard.Where)),
            .. panels.Own.Select(own => Arrange(own.Name, own.Where)),
        ],
        [
            new MenuEntry(texts["view.keep"], panels.IsUsed ? () => panels.KeepCommand.Execute(null) : null),
            .. panels.Own.Count == 0 ? Array.Empty<MenuEntry>() :
            [
                new MenuEntry(texts["view.forget"]) { Children = [.. panels.Own.Select(own => new MenuEntry(own.Name, () => panels.ForgetCommand.Execute(own)))] },
            ],
            Reset(),
        ]);

    private IEnumerable<MenuEntry> Panels() => StudioPageNames.All.Select(page => new MenuEntry(texts[StudioPageNames.Key(page)], panels.CanToggle(page) ? () => panels.Toggle(page) : null)
    {
        IsChecked = panels.IsUsed && panels.StateOf(page) != PanelState.Closed,
    });

    private MenuEntry Arrange(string name, Arrangement where) => new(name, panels.IsUsed ? () => panels.Arrange(where) : null) { Detail = texts["view.layout"] };

    private MenuEntry Reset() => new(texts["view.reset"], panels.IsUsed ? () => panels.ResetCommand.Execute(null) : null);
}
