// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Floor;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Projects;
using Barbatos.SecsGemStudio.Presentation.Running;

namespace Barbatos.SecsGemStudio.Presentation.Menus;

/// <summary>Knows what somebody can do with a machine, a link or a scenario.</summary>
public sealed class ProjectMenu(
    ProjectTreeViewModel tree,
    ProjectDesk desk,
    ScenarioGraphViewModel graph,
    FloorViewModel floor,
    ISelection selection,
    RunViewModel run,
    StudioPages pages,
    Deeds deeds,
    IStudioTexts texts) : IMenuSource
{
    /// <inheritdoc/>
    public IReadOnlyList<MenuEntry> MenuFor(object? about) => (about as TreeRow)?.Target switch
    {
        SelectedScenario scenario => OfScenario((TreeRow)about, scenario.Scenario),
        SelectedEndpoint { Endpoint: var id } when desk.Project?.FindEndpoint(id) is { } endpoint => endpoint.Role == EndpointRole.Host ? OfHost((TreeRow)about, id) : OfMachine((TreeRow)about, id),
        SelectedLink { Link: var id } when desk.Project?.FindLink(id) is { } link => OfLink((TreeRow)about, link),
        _ when desk.Project is null => [],
        _ =>
        [
            new MenuEntry(texts["project.add-scenario"], () => tree.AddScenarioCommand.Execute(null)),
            new MenuEntry(texts["project.add-machine"], () => tree.AddMachineCommand.Execute(null)),
        ],
    };

    private IReadOnlyList<MenuEntry> OfScenario(TreeRow row, Id<Scenario> id)
    {
        var isShown = graph.Scenario?.Id == id;

        return MenuEntry.Groups(
            [
                .. isShown ? [] : new[] { new MenuEntry(texts["menu.show-scenario"], Show) },
                run.IsRunning ? CanvasMenu.Run(run, texts) : new MenuEntry(texts["menu.run"], () =>
                {
                    Show();
                    run.StartCommand.Execute(null);
                }) { Detail = isShown ? "F5" : string.Empty },
            ],
            Into(row, "menu.scenario-into"),
            [Rename(row), Duplicate(row)],
            [Remove(row)]);

        void Show()
        {
            graph.Show(id);
            selection.Select(new SelectedScenario(id));
            pages.Show(StudioPage.Scenario);
        }
    }

    private IReadOnlyList<MenuEntry> OfMachine(TreeRow row, Id<Endpoint> id) => MenuEntry.Groups(
        deeds.With(id),
        [
            new MenuEntry(texts["menu.what-it-has"], () =>
            {
                selection.Select(row.Target);
                pages.Show(StudioPage.Machine);
            }),
            OnFloor(id),
            .. Into(row, "menu.machine-into"),
        ],
        [Rename(row), Duplicate(row)],
        [Remove(row)]);

    private IReadOnlyList<MenuEntry> OfHost(TreeRow row, Id<Endpoint> id) => MenuEntry.Groups([OnFloor(id)], [Rename(row)], [Remove(row)]);

    private IReadOnlyList<MenuEntry> OfLink(TreeRow row, Link link) => MenuEntry.Groups(deeds.FaultsAt(link.Equipment.Endpoint), Into(row, "menu.link-into"), [Remove(row)]);

    /// <summary>Gives the line that makes a step of it in the scenario that is shown.</summary>
    private IEnumerable<MenuEntry> Into(TreeRow row, string title)
        => row.Dragged is { } what && graph.StepsOf(what) is [{ } step, ..] ? [step with { Title = texts.Fill(title, ("scenario", graph.Scenario!.Name)), Detail = string.Empty, Category = null }] : [];

    private MenuEntry OnFloor(Id<Endpoint> id) => new(texts["menu.on-floor"], () => floor.FlyTo(id));

    private MenuEntry Rename(TreeRow row) => new(texts["menu.rename"], () =>
    {
        pages.Show(StudioPage.Project);
        tree.RenameCommand.Execute(row);
    })
    {
        Detail = "F2",
    };

    private MenuEntry Duplicate(TreeRow row) => new(texts["menu.duplicate"], () => tree.DuplicateCommand.Execute(row));

    private MenuEntry Remove(TreeRow row) => new(texts["menu.delete"], () => tree.RemoveCommand.Execute(row)) { Detail = "Del" };
}
