// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Texts;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.Finding;

/// <summary>Finds the steps, the notes and the frames of a scenario.</summary>
/// <remarks>By what they hold as well: somebody looks for the step that has the CEID 101, and knows neither its name nor where it is.</remarks>
public sealed class DrawingFinds(ProjectDesk desk, ScenarioGraphViewModel graph, ISelection selection, StudioPages pages, NodeCatalog catalog, IStudioTexts texts) : IFindSource
{
    /// <summary>Gives what is in the scenario that is shown, in the order in which somebody reads it.</summary>
    public IEnumerable<Found> All() => graph.Scenario is { } scenario && desk.Project is { } project
        ? Read(scenario).Select(thing => Of(scenario, thing, project, isAlone: true))
        : [];

    /// <summary>Gives what is in one of several scenarios.</summary>
    internal IEnumerable<Found> In(Scenario scenario, SimulationProject project) => Read(scenario).Select(thing => Of(scenario, thing, project, isAlone: false));

    /// <summary>One frame after the other from the top down, and in each of them from left to right.</summary>
    /// <remarks>By its place alone a step of the third row would come before the second one of the first.</remarks>
    private static IEnumerable<object> Read(Scenario scenario)
    {
        var frames = scenario.Groups.SelectMany(frame => frame.Nodes.Select(node => (node, frame))).ToLookup(pair => pair.node, pair => pair.frame);

        return scenario.Nodes.Select(node => (Frame: frames[node.Id].FirstOrDefault(), At: node.Position, Thing: (object)node))
            .Concat(scenario.Notes.Where(note => note.Text.Length > 0).Select(note => (
                Frame: note.Node is { } step ? frames[step].FirstOrDefault() : null,
                At: note.Position,
                Thing: (object)note)))
            .GroupBy(thing => thing.Frame)
            .OrderBy(group => group.Min(thing => thing.At.Y))
            .ThenBy(group => group.Min(thing => thing.At.X))
            .SelectMany(group => group.OrderBy(thing => thing.At.X).ThenBy(thing => thing.At.Y).Select(thing => thing.Thing).Prepend(group.Key!))
            .OfType<object>();
    }

    private Found Of(Scenario scenario, object thing, SimulationProject project, bool isAlone)
    {
        var found = thing switch
        {
            Node node => OfStep(scenario, node, project),
            Note note => OfNote(scenario, note),
            _ => OfFrame(scenario, (NodeGroup)thing),
        };

        // Which scenario it is says nothing where there is only one.
        return isAlone ? found : found with { Detail = found.Detail.Length > 0 ? $"{scenario.Name} · {found.Detail}" : scenario.Name };
    }

    private Found OfStep(Scenario scenario, Node node, SimulationProject project)
    {
        var type = catalog.Find(node.Type);
        var machine = type?.NeedsEndpoint == true ? project.DescriberOf(scenario, node) : null;
        var values = new ValueTexts(texts, project, machine).Of(node, type).Select(detail => detail.Value);

        return new Found(texts["find.step"], texts.TitleOf(node), () => Go(() => graph.Show(scenario.Id, node.Id)))
        {
            Detail = string.Join(" · ", values.Take(2)),
            Category = type?.Category,
            Also = string.Join('\n', [type?.Messages ?? string.Empty, node.Comment, machine?.Name ?? string.Empty, .. values]),
            Target = new NodeRef(scenario.Id, node.Id),
        };
    }

    private Found OfNote(Scenario scenario, Note note) => new(texts["find.note"], note.Text.Split('\n', 2)[0].Trim(), () => Go(() =>
    {
        graph.Show(scenario.Id);
        selection.Select(new SelectedNodes(scenario.Id, []) { Notes = [note.Id] });
        graph.ShowSelected();
    }))
    {
        Also = note.Text,
        Target = (scenario.Id, note.Id),
    };

    private Found OfFrame(Scenario scenario, NodeGroup frame) => new(texts["find.frame"], frame.Title.Length > 0 ? frame.Title : texts["find.frame-of"], () => Go(() =>
    {
        graph.Show(scenario.Id);
        selection.Select(new SelectedGroup(scenario.Id, frame.Id));
        graph.ShowSelected();
    }))
    {
        Target = (scenario.Id, frame.Id),
    };

    private void Go(Action there)
    {
        pages.Show(StudioPage.Scenario);
        there();
    }
}
