// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Dragging;
using Barbatos.SecsGemStudio.Presentation.Menus;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>Asks the view for the search in which somebody chooses a step.</summary>
/// <param name="at">Where the step goes, or null for where the pointer is.</param>
public sealed class SearchWantedEventArgs(CanvasPoint? at) : EventArgs
{
    /// <summary>Gets where the step goes, or null for where the pointer is.</summary>
    public CanvasPoint? At => at;
}

/// <summary>How things on the canvas are put in line.</summary>
public enum Tidying
{
    /// <summary>Their left sides are below each other.</summary>
    Left,

    /// <summary>Their upper sides are beside each other.</summary>
    Top,

    /// <summary>There is as much room between any two from left to right.</summary>
    Across,

    /// <summary>There is as much room between any two from top to bottom.</summary>
    Down,
}

/// <content>What somebody does with what is selected, by a menu or by a key.</content>
public sealed partial class ScenarioGraphViewModel
{
    private Func<NodeType, CanvasPoint, NodeViewModel?>? _wanted;

    /// <summary>Occurs when somebody wants a step, and is to be asked which.</summary>
    public event EventHandler<SearchWantedEventArgs>? SearchWanted;

    /// <summary>Gets a value indicating whether somebody has copied something.</summary>
    public bool CanPaste => _clip is not null;

    /// <summary>Asks which step goes to a place, or to where the pointer is.</summary>
    public void Ask(CanvasPoint? at = null) => Ask(null, (type, place) => Add(type, place), at);

    /// <summary>Asks which step comes after another one.</summary>
    public void AskBehind(NodeViewModel step)
    {
        if (PastOf(step) is { } past)
        {
            // What is behind it already stays behind the new one.
            Ask(type => HasWayIn(new(type, [])) && (!past.IsConnected || WayInto(new StepOffer(type, [])) is not null), (type, _) => PutAfter(new(type, []), step, past), step.Location);
        }
    }

    /// <summary>Asks which step goes into a line.</summary>
    public void AskInto(EdgeViewModel line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var (from, to) = (line.Source.Node.Area, line.Target.Node.Area);
        var middle = new CanvasPoint((from.Right + to.X - CanvasItemViewModel.NewStep.X) / 2, (from.Y + to.Y) / 2);
        Ask(type => WayInto(new StepOffer(type, [])) is not null, (type, _) => PutBetween(new(type, []), line, middle), middle);
    }

    /// <summary>Asks which step is joined to a port.</summary>
    public void AskAt(PortViewModel port)
    {
        ArgumentNullException.ThrowIfNull(port);
        Ask(type => PaletteViewModel.Partner(type, port) is not null, (type, _) => PutAt(new(type, []), port), port.Node.Location);
    }

    /// <summary>Puts there what somebody has chosen in the search.</summary>
    /// <param name="type">What kind.</param>
    /// <param name="at">Where on the canvas, if nothing else says so.</param>
    public NodeViewModel? Answer(NodeType type, CanvasPoint at)
    {
        ArgumentNullException.ThrowIfNull(type);
        return _wanted is { } wanted ? wanted(type, at) : Add(type, at);
    }

    /// <summary>Gives the steps that something of another list can become. Each goes after the one that is selected.</summary>
    public IReadOnlyList<MenuEntry> StepsOf(Dragged what)
    {
        ArgumentNullException.ThrowIfNull(what);
        return Scenario is { } scenario && _desk.Project is { } project ? Of(string.Empty, StepsFor(what, project, scenario), offer => PutNext(offer)).Ways : [];
    }

    /// <summary>Gives the ports past which the line goes on, or null if a way ends in the step.</summary>
    internal PortViewModel? PastOf(NodeViewModel step)
        => _catalog.Find(step.Model.Type)?.WayPast(step.Model) is { } way ? step.Outputs.FirstOrDefault(port => port.Definition == way) : null;

    /// <summary>Selects a step and all that comes after it, however far that is.</summary>
    public void SelectFrom(NodeViewModel step)
    {
        ArgumentNullException.ThrowIfNull(step);
        List<NodeViewModel> found = [step];

        for (var index = 0; index < found.Count; index++)
        {
            found.AddRange([.. Edges.Where(edge => edge.Source.Node == found[index]).Select(edge => edge.Target.Node).Distinct().Where(node => !found.Contains(node))]);
        }

        SelectAll(found, []);
    }

    /// <summary>Selects what is in a frame, to do something with that and not with the frame.</summary>
    public void SelectIn(GroupViewModel frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        SelectAll(frame.Nodes, NotesIn(frame));
    }

    /// <summary>Takes a frame away with all that is in it.</summary>
    public void RemoveWithSteps(GroupViewModel frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        if (Scenario is { } scenario
            && _desk.Apply(
                "edit.remove-nodes",
                [
                    new RemoveGroup(scenario.Id, frame.Id),
                    .. NotesIn(frame).Select(note => new RemoveNote(scenario.Id, note.Id)),
                    new RemoveNodes(scenario.Id, [.. frame.Nodes.Select(node => node.Id)]),
                ]))
        {
            _selection.Select(new SelectedScenario(scenario.Id));
        }
    }

    /// <summary>Says which machine the selected steps are about.</summary>
    /// <param name="machine">The machine, or null for whichever the route brings.</param>
    public void SetMachine(Id<Endpoint>? machine)
    {
        if (Scenario is { } scenario)
        {
            Change("edit.machine", node => node with { Endpoint = machine }, node => CanHaveMachine(node.Model, scenario));
        }
    }

    /// <summary>Gives the selected notes, or the selected frame, another colour.</summary>
    public void SetColour(CanvasColour colour)
    {
        if (Scenario is not { } scenario)
        {
            return;
        }

        List<ProjectEdit> edits = SelectedFrame is { } frame
            ? [new PutGroup(scenario.Id, frame.Model with { Colour = colour })]
            : [.. SelectedNotes.Where(note => note.Colour != colour).Select(note => new PutNote(scenario.Id, note.Model with { Colour = colour }))];

        if (edits.Count > 0)
        {
            _desk.Apply("edit.colour", [.. edits]);
        }
    }

    /// <summary>Puts what somebody has copied where they want it.</summary>
    public void PasteAt(CanvasPoint at)
    {
        if (_clip is { } clip)
        {
            var places = clip.Nodes.Select(node => node.Position).Concat(clip.Notes.Select(note => note.Position)).ToList();
            Put(clip, "edit.paste", at.X - places.Min(place => place.X), at.Y - places.Min(place => place.Y));
        }
    }

    /// <summary>Puts the selected steps and notes in line, or as far from each other as they can be alike.</summary>
    public void Tidy(Tidying how)
    {
        // A note about a step goes with its step.
        List<CanvasItemViewModel> items = [.. SelectedNodes, .. SelectedNotes.Where(note => note.Step is not { IsSelected: true })];

        if (Scenario is not { } scenario || items.Count < 2)
        {
            return;
        }

        var places = how switch
        {
            Tidying.Left => items.ToDictionary(item => item, item => new CanvasPoint(items.Min(other => other.Location.X), item.Location.Y)),
            Tidying.Top => items.ToDictionary(item => item, item => new CanvasPoint(item.Location.X, items.Min(other => other.Location.Y))),
            Tidying.Across => Spread(items, item => item.Location.X, item => item.Extent.X, (item, x) => new CanvasPoint(x, item.Location.Y)),
            _ => Spread(items, item => item.Location.Y, item => item.Extent.Y, (item, y) => new CanvasPoint(item.Location.X, y)),
        };

        List<ProjectEdit> edits = [];

        foreach (var (item, place) in places.Where(pair => pair.Key.Location != pair.Value))
        {
            edits.Add(item is NoteViewModel note ? new PutNote(scenario.Id, note.Model with { Position = place }) : new MoveNodes(scenario.Id, [new NodeMove(((NodeViewModel)item).Id, place)]));
        }

        if (edits.Count > 0)
        {
            _desk.Apply("edit.move", [.. edits]);
        }
    }

    /// <summary>Gives each a place so that there is as much room between any two. The first and the last stay, unless the others do not fit in between.</summary>
    private static Dictionary<CanvasItemViewModel, CanvasPoint> Spread(
        List<CanvasItemViewModel> items,
        Func<CanvasItemViewModel, double> from,
        Func<CanvasItemViewModel, double> size,
        Func<CanvasItemViewModel, double, CanvasPoint> to)
    {
        const double Least = 20;

        List<CanvasItemViewModel> row = [.. items.OrderBy(from)];
        var room = (from(row[^1]) + size(row[^1]) - from(row[0]) - row.Sum(size)) / (row.Count - 1);
        room = Math.Max(room, Least);

        var places = new Dictionary<CanvasItemViewModel, CanvasPoint>();
        var next = from(row[0]);

        foreach (var item in row)
        {
            places.Add(item, to(item, Math.Round(next / 10) * 10));
            next += size(item) + room;
        }

        return places;
    }

    /// <summary>Gives a step a machine unless a line says which one it is.</summary>
    private bool CanHaveMachine(Node node, Scenario scenario)
        => _catalog.Find(node.Type) is { NeedsEndpoint: true } && !scenario.Edges.Any(edge => edge.To == new PortRef(node.Id, NodeType.MachinePort));

    /// <summary>Puts a copy of what is selected below it.</summary>
    [RelayCommand]
    private void Duplicate()
    {
        var items = SelectedFrame is { } frame ? [.. frame.Nodes, .. NotesIn(frame)] : Items.Where(item => item.IsSelected).ToList();

        if (Scenario is not { } scenario || items.Count == 0)
        {
            return;
        }

        var top = items.Min(item => item.Area.Y);
        var down = Math.Ceiling((items.Max(item => item.Area.Bottom) - top + Aside) / 10) * 10;

        while (items.Exists(item => Items.Any(other => !other.IsHidden && other.Area.AwayFrom(item.Area with { Y = item.Area.Y + down }) == 0)))
        {
            down += Aside;
        }

        Put(ClipOf(scenario, items), "edit.copy", 0, down);
    }

    /// <summary>Lets the run pass the selected steps over, or go through them again.</summary>
    [RelayCommand]
    private void PassOver()
    {
        var isOver = SelectedNodes.Any(node => !node.IsDisabled);
        Change("edit.disable", node => node with { IsDisabled = isOver });
    }

    /// <summary>Takes the selected steps out of their frames. A frame with nothing in it is none.</summary>
    [RelayCommand]
    private void TakeOut()
    {
        if (Scenario is not { } scenario)
        {
            return;
        }

        var edits = SelectedNodes
            .Where(node => node.Frame is not null)
            .GroupBy(node => node.Frame!, node => node.Id)
            .Select(ProjectEdit (gone) => gone.Key.Model.Nodes.RemoveAll(gone.Contains) is { Count: > 0 } left
                ? new PutGroup(scenario.Id, gone.Key.Model with { Nodes = left })
                : new RemoveGroup(scenario.Id, gone.Key.Id))
            .ToValueList();

        if (edits.Count > 0)
        {
            _desk.Apply("edit.take-out", edits);
        }
    }

    /// <summary>Takes the selected steps away, and lets what led to them lead to what came after them.</summary>
    [RelayCommand]
    private void RemoveAndJoin()
    {
        if (Scenario is { } scenario && SelectedNodes.Select(node => node.Id).ToValueList() is { Count: > 0 } nodes
            && _desk.Apply("edit.remove-nodes", [new RemoveNodes(scenario.Id, nodes), .. Joins(scenario, [.. nodes]).Select(edge => new Connect(scenario.Id, edge))]))
        {
            _selection.Select(new SelectedScenario(scenario.Id));
        }
    }

    /// <summary>Gets a value indicating whether something is left to be joined when the selected steps are gone.</summary>
    internal bool IsInALine => Scenario is { } scenario && Joins(scenario, [.. SelectedNodes.Select(node => node.Id)]).Any();

    /// <summary>Gives the lines over the gap that steps leave.</summary>
    private IEnumerable<Edge> Joins(Scenario scenario, HashSet<Id<Node>> gone)
    {
        return scenario.Edges
            .Where(edge => gone.Contains(edge.To.Node) && !gone.Contains(edge.From.Node))
            .Select(edge => (edge.From, To: After(edge.To)))
            .Where(pair => pair.To is { } to && to.Node != pair.From.Node)
            .Select(pair => new Edge(pair.From, pair.To!.Value));

        // The way goes on behind the step, and that may be one that goes too.
        PortRef? After(PortRef into)
        {
            HashSet<Id<Node>> passed = [];
            PortRef? at = into;

            while (at is { } here && gone.Contains(here.Node))
            {
                at = passed.Add(here.Node) && scenario.FindNode(here.Node) is { } node && WayInto(node) is { } way && way.In.Name == here.Port
                    ? scenario.Edges.Find(edge => edge.From == new PortRef(node.Id, way.Past.Name))?.To
                    : null;
            }

            return at;
        }
    }

    private void Ask(Func<NodeType, bool>? fits, Func<NodeType, CanvasPoint, NodeViewModel?> put, CanvasPoint? at)
    {
        QuickSearch.Begin(fits);
        _wanted = put;
        SearchWanted?.Invoke(this, new SearchWantedEventArgs(at));
    }

    /// <summary>Changes the selected steps, all of them in one step back.</summary>
    private void Change(string label, Func<Node, Node> change, Func<NodeViewModel, bool>? which = null)
    {
        if (Scenario is not { } scenario)
        {
            return;
        }

        var edits = SelectedNodes
            .Where(node => which?.Invoke(node) != false)
            .Select(node => (Before: node.Model, After: change(node.Model)))
            .Where(pair => pair.Before != pair.After)
            .Select(ProjectEdit (pair) => new ChangeNode(scenario.Id, pair.After))
            .ToValueList();

        if (edits.Count > 0)
        {
            _desk.Apply(label, edits);
        }
    }

    private void SelectAll(IEnumerable<NodeViewModel> nodes, IEnumerable<NoteViewModel> notes)
    {
        if (Scenario is { } scenario)
        {
            _selection.Select(new SelectedNodes(scenario.Id, nodes.Select(node => node.Id).ToValueList()) { Notes = notes.Select(note => note.Id).ToValueList() });
        }
    }

    private static Clip ClipOf(Scenario scenario, IEnumerable<CanvasItemViewModel> items)
        => Clip.Of(scenario, [.. items.OfType<NodeViewModel>().Select(node => node.Id)], [.. items.OfType<NoteViewModel>().Select(note => note.Id)]);
}
