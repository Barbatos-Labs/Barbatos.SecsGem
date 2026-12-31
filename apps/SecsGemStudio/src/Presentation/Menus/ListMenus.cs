// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.
using Barbatos.SecsGemStudio.Presentation.Dragging;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Issues;
using Barbatos.SecsGemStudio.Presentation.Machines;
using Barbatos.SecsGemStudio.Presentation.Messages;

namespace Barbatos.SecsGemStudio.Presentation.Menus;

/// <summary>Knows what somebody can do with a message of a standard, or with one that the project keeps.</summary>
public sealed class MessagesMenu(MessagesViewModel messages, ScenarioGraphViewModel graph, IStudioClipboard clipboard, Notice notice, IStudioTexts texts) : IMenuSource
{
    /// <inheritdoc/>
    public IReadOnlyList<MenuEntry> MenuFor(object? about) => about switch
    {
        MessageRow row => MenuEntry.Groups(
            StepMenu.Of(row.Dragged, graph, texts),
            [
                new MenuEntry(texts["menu.keep"], () => messages.Keep(row.Key, messages.SampleOf(row))),
                new MenuEntry(texts["menu.copy-sml"], () => Copy(messages.SampleOf(row))),
            ]),
        KeptRow row => MenuEntry.Groups(
            StepMenu.Of(row.Dragged, graph, texts),
            [
                new MenuEntry(texts["menu.rename"], row.BeginWriting) { Detail = "F2" },
                new MenuEntry(texts["menu.copy-sml"], () => Copy(messages.SmlOf(row))),
            ],
            [new MenuEntry(texts["menu.delete"], () => messages.Remove(row)) { Detail = "Del" }]),
        _ => [],
    };

    private void Copy(string text)
    {
        if (!clipboard.Put(text))
        {
            notice.Say("menu.no-clipboard");
        }
    }
}

/// <summary>Knows what somebody can do with an event, an alarm or whatever else a machine has.</summary>
public sealed class MachineMenu(MachineViewModel machine, ScenarioGraphViewModel graph, Deeds deeds, IStudioTexts texts) : IMenuSource
{
    /// <inheritdoc/>
    public IReadOnlyList<MenuEntry> MenuFor(object? about)
    {
        if (about is DefinitionTable all)
        {
            return machine.HasMachine ? [new MenuEntry(texts["machine.add"], () => all.AddCommand.Execute(null))] : [];
        }

        if (about is not DefinitionRow row || machine.TableOf(row) is not { } table)
        {
            return [];
        }

        // A row that is not written to its end yet is nothing that a step could speak of.
        var what = row.Dragged;

        return MenuEntry.Groups(
            what is DraggedPart part ? deeds.With(part) : [],
            what is null ? [] : StepMenu.Of(what, graph, texts),
            [
                new MenuEntry(texts["menu.duplicate"], what is null ? null : () => table.Duplicate(row)),
                new MenuEntry(texts["machine.add"], () => table.AddCommand.Execute(null)),
            ],
            [new MenuEntry(texts["menu.delete"], () => table.Remove(row))]);
    }
}

/// <summary>Knows what somebody can do with something that is wrong.</summary>
public sealed class IssuesMenu(IssuesViewModel issues, StudioPages pages, IStudioClipboard clipboard, Notice notice, IStudioTexts texts) : IMenuSource
{
    /// <inheritdoc/>
    public IReadOnlyList<MenuEntry> MenuFor(object? about) => about is not IssueRow row ? [] :
    [
        new MenuEntry(texts["menu.show-where"], () =>
        {
            issues.GoToCommand.Execute(row);

            if (row.Issue.Where.Scenario is not null)
            {
                pages.Show(StudioPage.Scenario);
            }
        }),
        new MenuEntry(texts.Fill("menu.explain", ("code", row.Code)), () => issues.ExplainCommand.Execute(row)),
        new MenuEntry(texts["menu.copy-line"], () =>
        {
            if (!clipboard.Put($"{row.Code}: {row.Text} ({row.Where})"))
            {
                notice.Say("menu.no-clipboard");
            }
        }),
    ];
}

/// <summary>Knows what somebody can do with a kind of step.</summary>
public sealed class PaletteMenu(ScenarioGraphViewModel graph, StudioPages pages, IStudioTexts texts) : IMenuSource
{
    /// <inheritdoc/>
    public IReadOnlyList<MenuEntry> MenuFor(object? about) => about is not PaletteItem item || !graph.HasScenario ? [] :
    [
        new MenuEntry(texts["menu.make-step"], () =>
        {
            graph.AddNext(item.Type);
            pages.Show(StudioPage.Scenario);
        }),
    ];
}

/// <summary>Gives the line that opens the steps that something can become.</summary>
internal static class StepMenu
{
    /// <summary>Gives it, or nothing if no step takes it.</summary>
    public static IEnumerable<MenuEntry> Of(Dragged what, ScenarioGraphViewModel graph, IStudioTexts texts)
        => graph.StepsOf(what) is { Count: > 0 } steps ? [new MenuEntry(texts["menu.make-step"]) { Children = steps }] : [];
}
