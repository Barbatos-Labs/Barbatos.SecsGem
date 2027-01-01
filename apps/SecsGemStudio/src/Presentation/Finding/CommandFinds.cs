// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows.Input;
using Barbatos.SecsGemStudio.Presentation.Arranging;
using Barbatos.SecsGemStudio.Presentation.Customers;
using Barbatos.SecsGemStudio.Presentation.Floor;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Guides;
using Barbatos.SecsGemStudio.Presentation.Production;
using Barbatos.SecsGemStudio.Presentation.Projects;
using Barbatos.SecsGemStudio.Presentation.Running;

namespace Barbatos.SecsGemStudio.Presentation.Finding;

/// <summary>Finds what somebody can do, with its key if it has one.</summary>
/// <remarks>What cannot be done now is not among them: a finder is not where somebody asks why not.</remarks>
public sealed class CommandFinds(
    ShellViewModel shell,
    RunViewModel run,
    ScenarioGraphViewModel graph,
    FloorViewModel floor,
    ProjectTreeViewModel tree,
    ProductionViewModel production,
    LotsViewModel lots,
    CustomersViewModel customers,
    HelpViewModel help,
    KeysViewModel keys,
    PanelsViewModel panels,
    StudioPages pages,
    IStudioTexts texts) : IFindSource
{
    /// <inheritdoc/>
    public IEnumerable<Found> All() =>
    [
        .. StudioKeys.All.SelectMany(group => group.Keys).Select(OfKey).OfType<Found>(),
        .. Others(),
        .. StudioPageNames.All.Where(panels.CanToggle).Select(page => new Found(texts["find.page"], texts[StudioPageNames.Key(page)], () => pages.Show(page))),
        .. panels.IsUsed ? Arrangements() : [],
        .. shell.Samples.Select(sample => new Found(texts["find.sample"], texts[sample.Title], () => shell.OpenSampleCommand.Execute(sample))),
        .. shell.Recent.Select(place => new Found(texts["find.recent"], Path.GetFileName(Path.TrimEndingDirectorySeparator(place)), () => shell.OpenRecentCommand.Execute(place)) { Detail = place }),
        .. shell.Languages.Where(language => language != shell.Language).Select(language => new Found(texts["find.language"], language.Name, () => shell.Language = language)),
    ];

    private IEnumerable<Found> Arrangements() =>
    [
        .. StandardArrangements.All.Select(standard => new Found(texts["view.layout"], texts[standard.Key], () => panels.Arrange(standard.Where))),
        .. panels.Own.Select(own => new Found(texts["view.layout"], own.Name, () => panels.Arrange(own.Where))),
    ];

    private IEnumerable<Found> Others() => new[]
    {
        Of(texts["shell.open-package"], shell.OpenPackageCommand),
        Of(texts["project.add-scenario"], tree.AddScenarioCommand, shell.HasProject),
        Of(texts["project.add-machine"], tree.AddMachineCommand, shell.HasProject),
        Of(texts["menu.no-breakpoints"], graph.ClearBreakpointsCommand, graph.HasBreakpoints),
        Of(texts["floor.arrange"], floor.ArrangeCommand, floor.Stations.Count > 1),
        Of(texts["floor.replay"], floor.ReplayCommand),
        On(StudioPage.Production, texts["production.add"], production.AddCommand, shell.HasProject),
        Of(texts["menu.release-all"], lots.ReleaseAllCommand, lots.Held > 0),
        Of(texts["customers.add"], customers.AddCommand, shell.HasProject),
        Of(texts["customers.export"], customers.ExportCommand, shell.HasProject),
        Of(texts["view.keep"], panels.KeepCommand, panels.IsUsed),
        Of(texts["view.reset"], panels.ResetCommand, panels.IsUsed),
        Of(texts["help.logs"], help.ShowLogsCommand),
        Of(texts["versions.title"], help.Versions.OpenCommand),
    }.OfType<Found>();

    private Found? OfKey(StudioKey key)
    {
        var (hasSelected, hasSteps) = (graph.Items.Any(item => item.IsSelected), graph.Nodes.Any(node => node.IsSelected));
        var title = texts[$"keys.{key.Name}"];

        var found = key.Name switch
        {
            "run" => Of(title, run.StartCommand),
            "pause" => Of(title, run.PauseCommand),
            "step" => Of(title, run.StepCommand),
            "run-to" => Of(title, run.RunToHereCommand, hasSteps),
            "breakpoint" => Of(title, graph.ToggleBreakpointCommand, hasSteps),
            "stop" => Of(title, run.StopCommand),
            "add-step" => InDrawing(title, graph.AskNextCommand, graph.HasScenario),
            "note" => InDrawing(texts["find.add-note"], graph.NoteNextCommand, graph.HasScenario),
            "write" => InDrawing(title, graph.WriteCommand, graph.CanWrite),
            "show-all" => InDrawing(title, graph.ShowAllCommand, graph.HasScenario),
            "duplicate" => InDrawing(title, graph.DuplicateCommand, hasSelected || graph.SelectedFrame is not null),
            "select-all" => InDrawing(title, graph.SelectAllCommand, graph.HasScenario),
            "copy" => InDrawing(title, graph.CopyCommand, hasSelected || graph.SelectedFrame is not null),
            "paste" => InDrawing(title, graph.PasteCommand, graph.CanPaste),
            "frame" => InDrawing(title, graph.GroupCommand, hasSteps),
            "no-frame" => InDrawing(title, graph.UngroupCommand, graph.SelectedFrame is not null),
            "delete" => InDrawing(title, graph.DeleteCommand, hasSelected || graph.SelectedFrame is not null || graph.SelectedLine is not null),
            "keys" => Of(title, keys.ToggleCommand),
            "manual" => Of(title, help.ShowManualCommand),
            "next-scenario" => InDrawing(title, graph.NextScenarioCommand, graph.HasSeveral),
            "scenario-before" => InDrawing(title, graph.ScenarioBeforeCommand, graph.HasSeveral),
            "undo" => Of(shell.UndoText, shell.UndoCommand),
            "redo" => Of(shell.RedoText, shell.RedoCommand),
            "save" => Of(title, shell.SaveCommand),
            "save-as" => Of(title, shell.SaveAsCommand),
            "open" => Of(title, shell.OpenCommand),
            "new" => Of(title, shell.NewCommand),
            "floor-all" => Of(title, floor.ShowAllCommand, floor.Stations.Count > 0),
            "floor-selected" => Of(title, floor.ShowSelectedCommand, floor.Stations.Any(station => station.IsSelected)),

            // Where the finder is, somebody has found it, and these keys only help whoever holds the mouse or the arrows.
            _ => null,
        };

        return found is null ? null : found with { Keys = key.Keys };
    }

    private Found? InDrawing(string title, ICommand command, bool isPossible) => On(StudioPage.Scenario, title, command, isPossible);

    /// <summary>A command whose work is seen on a page, which comes first.</summary>
    private Found? On(StudioPage page, string title, ICommand command, bool isPossible) => Of(title, command, isPossible) is { } found ? found with
    {
        Do = () =>
        {
            pages.Show(page);
            found.Do();
        },
    }
    : null;

    private Found? Of(string title, ICommand command, bool isPossible = true)
        => isPossible && command.CanExecute(null) ? new Found(texts["find.command"], title, () => command.Execute(null)) : null;
}
