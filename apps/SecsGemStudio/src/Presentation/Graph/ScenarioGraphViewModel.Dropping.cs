// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Dragging;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Menus;
using Barbatos.SecsGemStudio.Presentation.Texts;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <content>What becomes of something that is dragged onto the canvas, by where it is let go.</content>
public sealed partial class ScenarioGraphViewModel
{
    // How far a step is from the next one if there is not much room.
    private const double Gap = 70;

    // Steps that somebody has put next to each other by hand are seldom at the same height to the point.
    private const double SameRow = 60;

    private (Dragged What, SimulationProject Project, IReadOnlyList<StepOffer> Steps)? _offered;
    private IAimedAt? _aimed;

    /// <summary>Gets what somebody has in the hand who drags a new note from the button for it.</summary>
    public DraggedNote NewNote => new(_texts["drop.new-note"]);

    /// <summary>Gets what happens if somebody lets go of what they move over the canvas, or null while nothing is moved.</summary>
    [ObservableProperty]
    public partial string? Hint { get; private set; }

    /// <summary>Says what happens if somebody lets go of something here, and marks what would take it.</summary>
    /// <param name="what">What is dragged.</param>
    /// <param name="at">Where on the canvas.</param>
    /// <param name="line">The line that is under it, or null.</param>
    /// <param name="reach">How far on the canvas a port may be to be meant.</param>
    public DropAim Aim(Dragged what, CanvasPoint at, EdgeViewModel? line, double reach)
    {
        ArgumentNullException.ThrowIfNull(what);
        var (aim, target) = Look(what, at, line, reach);
        Light(target);
        return aim;
    }

    /// <summary>Says that nobody holds anything over the canvas any more.</summary>
    public void EndAim() => Light(null);

    /// <summary>Says what happens if somebody lets go of what they move, and marks the line that it would go into.</summary>
    /// <param name="line">The line that is under it, or null.</param>
    /// <param name="isCopy">Whether what is moved stays where it was, and a copy of it goes here.</param>
    public void AimMove(EdgeViewModel? line, bool isCopy)
    {
        var into = !isCopy && line is not null && Loose(line) is not null ? line : null;
        Light(into);
        Hint = isCopy ? _texts["drop.copy"]
            : into is null ? _texts["drop.copy-tip"]
            : _texts.Fill("drop.insert", ("before", into.Source.Node.Title), ("after", into.Target.Node.Title));
    }

    /// <summary>Tells the project where everything is that somebody has dragged.</summary>
    /// <param name="line">The line that it was let go on, or null. A step that is joined to nothing goes in between.</param>
    /// <param name="isCopy">Whether what was dragged stays where it was, and a copy of it goes here.</param>
    public void EndMove(EdgeViewModel? line = null, bool isCopy = false)
    {
        Light(null);
        Hint = null;

        if (isCopy)
        {
            DropCopy([.. Items.Where(item => item.IsSelected)]);
        }
        else if (line is not null && Loose(line) is { } step && step.Location != step.Kept && Scenario is { } scenario && WayInto(step.Model) is { } way)
        {
            var (at, moves) = RoomIn(scenario, line, step.Location, step);
            _desk.Apply("edit.insert", [new MoveNodes(scenario.Id, [new NodeMove(step.Id, at)]), .. moves, .. Between(scenario, line.Model, step.Id, way)]);
        }
        else
        {
            KeepPlaces();
        }
    }

    /// <summary>Gives the one selected step that has been dragged, if a line can go through it and none does yet.</summary>
    private NodeViewModel? Loose(EdgeViewModel line)
        => line.Model is var edge && line.Source.Kind == PortKind.Flow
            && Items.Where(item => item.IsSelected).Take(2).ToList() is [NodeViewModel step]
            && !edge.Touches(step.Id)
            && WayInto(step.Model) is { } way
            && !step.Ports.Any(port => port.IsConnected && (port.Definition == way.In || port.Definition == way.Past)) ? step : null;

    /// <summary>Puts a copy of what was dragged where it is now. The project says where the original is, so that goes back by itself.</summary>
    private bool DropCopy(IReadOnlyList<CanvasItemViewModel> items)
    {
        if (Scenario is not { } scenario || items.FirstOrDefault(item => item.Location != item.Kept) is not { } moved)
        {
            return false;
        }

        return Put(ClipOf(scenario, items), "edit.copy", moved.Location.X - moved.Kept.X, moved.Location.Y - moved.Kept.Y);
    }

    private void Light(IAimedAt? target)
    {
        if (_aimed != target)
        {
            _aimed?.IsAimedAt = false;
            _aimed = target;
            _aimed?.IsAimedAt = true;
        }
    }

    private (DropAim Aim, IAimedAt? Target) Look(Dragged what, CanvasPoint at, EdgeViewModel? line, double reach)
    {
        if (Scenario is not { } scenario || _desk.Project is not { } project)
        {
            return (new DropAim(_texts["graph.no-scenario"], []), null);
        }

        var step = StepAt(at);

        if (what is DraggedNote)
        {
            return (new DropAim(step is null ? _texts["drop.note"] : _texts.Fill("drop.note-about", ("step", step.Title)), [new MenuEntry(what.Title, () => AddNote(at, step))]), step);
        }

        var steps = StepsFor(what, project, scenario);

        if (PortAt(at, reach) is { } port && steps.Where(offer => PaletteViewModel.Partner(offer.Type, port) is not null).ToList() is { Count: > 0 } fitting)
        {
            var name = port.Title.Length == 0 ? _texts["drop.way-in"] : port.Title;
            return (Of(_texts.Fill("drop.port", ("port", name), ("step", port.Node.Title)), fitting, offer => PutAt(offer, port)), port);
        }

        if (step is not null)
        {
            return (OnStep(what, step, steps, project, scenario), step);
        }

        if (line is { Source.Kind: PortKind.Flow } && steps.Where(offer => WayInto(offer) is not null).ToList() is { Count: > 0 } passing)
        {
            var text = _texts.Fill("drop.between", ("before", line.Source.Node.Title), ("after", line.Target.Node.Title));
            return (Of(text, passing, offer => PutBetween(offer, line, at)), line);
        }

        var frame = Groups.FirstOrDefault(frame => frame.Area.Contains(at));

        return steps.Count > 0
            ? (Of(frame is null ? _texts["drop.free"] : _texts.Fill("drop.frame", ("frame", frame.Title)), steps, offer => Put(offer, at)), frame)
            : (new DropAim(_texts[what switch { DraggedScenario => "drop.itself", DraggedMachine => "drop.host", _ => "drop.nothing" }], []), null);
    }

    /// <summary>A step takes into a field what fits there. What does not goes behind it.</summary>
    private DropAim OnStep(Dragged what, NodeViewModel step, IReadOnlyList<StepOffer> steps, SimulationProject project, Scenario scenario)
    {
        var fields = _offers.FieldsFor(what, step.Model, project, scenario);
        List<MenuEntry> ways = [.. fields.Select(offer => new MenuEntry(offer.Text, () => _desk.Apply("edit.parameter", new ChangeNode(scenario.Id, offer.Changed))) { Category = step.Category })];

        // Nothing is lost by it, so there is nothing to ask.
        if (ways.Count > 0 && !fields.Any(offer => offer.IsInstead))
        {
            return new DropAim(ways is [var only] ? only.Title : _texts.Fill("drop.into", ("step", step.Title)), ways);
        }

        var past = PastOf(step);
        var behind = Of(_texts.Fill("drop.after", ("step", step.Title)), steps, offer => PutAfter(offer, step, past));

        return ways.Count > 0 ? new DropAim(_texts.Fill("drop.into", ("step", step.Title)), [.. ways, .. behind.Ways])
            : past is not null && steps.Any(HasWayIn) ? behind
            : steps.Count > 0 ? behind with { Text = _texts["drop.free"] }
            : new DropAim(_texts["drop.nothing"], []);
    }

    private DropAim Of(string text, IReadOnlyList<StepOffer> steps, Action<StepOffer> put)
        => new(text, [.. steps.Select(offer => new MenuEntry(_texts[TextExtensions.NodeName(offer.Type.Key)], () => put(offer))
        {
            // The same kind of step for either end is told apart by the end.
            Detail = offer.Fields.Find(field => field.Name == "from") is { Value: var from } ? _texts[$"choice.{from}"] : offer.Type.Messages,
            Tip = _texts[TextExtensions.NodeSummary(offer.Type.Key)],
            Category = offer.Type.Category,
        })]);

    /// <summary>This is asked for with every move of the mouse, and an example of a message is long.</summary>
    private IReadOnlyList<StepOffer> StepsFor(Dragged what, SimulationProject project, Scenario scenario)
    {
        if (_offered is not { } known || !ReferenceEquals(known.What, what) || known.Project != project)
        {
            _offered = known = (what, project, _offers.StepsFor(what, project, scenario));
        }

        return known.Steps;
    }

    private PortViewModel? PortAt(CanvasPoint at, double reach) => Nodes
        .Where(node => !node.IsHidden)
        .SelectMany(node => node.Ports)
        .Select(port => (Port: port, Far: Math.Max(Math.Abs(port.Anchor.X - at.X), Math.Abs(port.Anchor.Y - at.Y))))
        .Where(near => near.Far <= reach)
        .OrderBy(near => near.Far)
        .FirstOrDefault()
        .Port;

    private static bool HasWayIn(StepOffer offer) => offer.Type.Ports.Any(IsWayIn);

    private static bool IsWayIn(PortDefinition port) => port is { Kind: PortKind.Flow, Direction: PortDirection.Input };

    private Way? WayInto(StepOffer offer) => WayInto(new Node { Id = new("new"), Type = offer.Type.Key, Parameters = offer.Fields });

    /// <summary>Gives the ports through which a line can go into a step and out again, or null if it ends there.</summary>
    private Way? WayInto(Node node)
        => _catalog.Find(node.Type) is { } type && type.PortsOf(node).Find(IsWayIn) is { } way && type.WayPast(node) is { } past ? new Way(way, past) : null;

    private static IEnumerable<ProjectEdit> Between(Scenario scenario, Edge edge, Id<Node> step, Way way) =>
    [
        new Disconnect(scenario.Id, edge),
        new Connect(scenario.Id, new Edge(edge.From, new PortRef(step, way.In.Name))),
        new Connect(scenario.Id, new Edge(new PortRef(step, way.Past.Name), edge.To)),
    ];

    /// <summary>Puts a step beside another one and joins it to a port of that.</summary>
    private NodeViewModel? PutAt(StepOffer offer, PortViewModel port)
    {
        var place = port.IsInput ? new CanvasPoint(port.Node.Location.X - Across, port.Node.Location.Y) : new CanvasPoint(port.Node.Area.Right + Gap, port.Node.Location.Y);
        return Put(offer, Free(place), port, port.Node);
    }

    /// <summary>Puts a step into a line.</summary>
    private NodeViewModel? PutBetween(StepOffer offer, EdgeViewModel line, CanvasPoint at)
    {
        if (Scenario is not { } scenario || WayInto(offer) is not { } way)
        {
            return null;
        }

        var (place, moves) = RoomIn(scenario, line, at, null);
        return Put(offer, place, null, line.Source.Node, id => [.. moves, .. Between(scenario, line.Model, id, way)]);
    }

    /// <summary>Puts a step behind another one, and before what was behind that.</summary>
    private NodeViewModel? PutAfter(StepOffer offer, NodeViewModel step, PortViewModel? past)
    {
        var free = Free(new CanvasPoint(step.Location.X, step.Area.Bottom + Aside));

        if (past is null || !HasWayIn(offer))
        {
            // It begins a way of its own, or holds something for others.
            return Put(offer, free, null, step);
        }

        if (Edges.FirstOrDefault(edge => edge.Source == past) is not { } line)
        {
            return Put(offer, Free(new CanvasPoint(step.Location.X + Across, step.Location.Y)), past, step);
        }

        // Where a way ends, one that goes on already does not lead.
        return WayInto(offer) is not null ? PutBetween(offer, line, new CanvasPoint(step.Area.Right + Gap, step.Area.Bottom + Aside)) : Put(offer, free, null, step);
    }

    /// <summary>Finds where in a line a step goes, and says what has to go farther to the right for it.</summary>
    /// <param name="scenario">The scenario.</param>
    /// <param name="line">The line.</param>
    /// <param name="at">Where somebody let go of it.</param>
    /// <param name="step">The step if it is on the canvas already, or null for a new one.</param>
    private (CanvasPoint At, List<ProjectEdit> Moves) RoomIn(Scenario scenario, EdgeViewModel line, CanvasPoint at, NodeViewModel? step)
    {
        var (before, after) = (line.Source.Node, line.Target.Node);

        // Only in a row there is a place between the two. In a line that goes back or down it stays where it was let go.
        if (after.Location.X <= before.Location.X || Math.Abs(after.Location.Y - before.Location.Y) > SameRow)
        {
            return (at, []);
        }

        var place = new CanvasPoint(before.Area.Right + Gap, before.Location.Y);
        var missing = place.X + (step?.Extent ?? CanvasItemViewModel.NewStep).X + Gap - after.Location.X;

        if (missing <= 0)
        {
            return (place, []);
        }

        List<CanvasItemViewModel> moved = [.. Behind(after, before)];

        // What only lies there goes along too, or something would lie on it afterwards. A note about the step that is dragged goes with that.
        while (Items.FirstOrDefault(item => item != before && item != step && !item.IsHidden && !(item is NoteViewModel { Step: { } about } && about == step) && !moved.Contains(item)
            && moved.Exists(other => (other.Area with { X = other.Location.X + missing }).AwayFrom(item.Area) == 0)) is { } another)
        {
            moved.Add(another);
        }

        return (place,
        [
            new MoveNodes(scenario.Id, [.. moved.OfType<NodeViewModel>().Select(node => new NodeMove(node.Id, Farther(node)))]),
            .. moved.OfType<NoteViewModel>().Select(note => new PutNote(scenario.Id, note.Model with { Position = Farther(note) })),
        ]);

        CanvasPoint Farther(CanvasItemViewModel item) => new(item.Location.X + missing, item.Location.Y);
    }

    /// <summary>Gives a step and all that comes after it and is to the right of it.</summary>
    private List<NodeViewModel> Behind(NodeViewModel first, NodeViewModel butNot)
    {
        List<NodeViewModel> found = [first];

        for (var index = 0; index < found.Count; index++)
        {
            found.AddRange(Edges
                .Where(edge => edge.Source.Node == found[index])
                .Select(edge => edge.Target.Node)
                .Where(node => node != butNot && node.Location.X >= first.Location.X && !found.Contains(node))
                .Distinct()
                .ToList());
        }

        return found;
    }

    /// <summary>Finds room for a step, at a place or below what is there.</summary>
    private CanvasPoint Free(CanvasPoint wanted)
    {
        var place = new CanvasArea(wanted.X, wanted.Y, CanvasItemViewModel.NewStep.X, CanvasItemViewModel.NewStep.Y);

        while (Nodes.FirstOrDefault(node => !node.IsHidden && node.Area.AwayFrom(place) == 0) is { } other)
        {
            place = place with { Y = other.Area.Bottom + Aside };
        }

        return place.Corner;
    }

    /// <summary>Puts a step on the canvas. All steps that somebody adds come through here.</summary>
    /// <param name="offer">What kind, and what its fields hold.</param>
    /// <param name="at">Where on the canvas.</param>
    /// <param name="from">A port that it is joined to at once, or null.</param>
    /// <param name="beside">The step that it goes beside: it is about the same machine if nothing else says so, and in the same frame.</param>
    /// <param name="joins">What else has to be done for it, by its identifier.</param>
    private NodeViewModel? Put(StepOffer offer, CanvasPoint at, PortViewModel? from = null, NodeViewModel? beside = null, Func<Id<Node>, IEnumerable<ProjectEdit>>? joins = null)
    {
        if (Scenario is not { } scenario || _desk.Project is not { } project)
        {
            return null;
        }

        var type = offer.Type;

        var id = ProjectDesk.NextId<Node>(type.Key.Split('.')[^1], id => scenario.FindNode(id) is not null);
        var machines = project.Endpoints.Where(endpoint => endpoint.Role == EndpointRole.Equipment).Take(2).ToList();
        var node = new Node
        {
            Id = id,
            Type = type.Key,
            TypeVersion = type.Version,
            Position = at,
            Parameters = offer.Fields,

            Endpoint = type.NeedsEndpoint ? MachineFor() : null,
        };

        List<ProjectEdit> edits = [new AddNode(scenario.Id, node)];

        // Whoever lets a step go in a frame wants it in there.
        if ((beside?.Frame ?? Groups.FirstOrDefault(frame => frame.Area.Contains(at))) is { } around)
        {
            edits.Add(new PutGroup(scenario.Id, around.Model with { Nodes = around.Model.Nodes.Add(id) }));
        }

        if (from is not null && type.PortsOf(node).Find(port => port.Kind == from.Kind && port.Direction != from.Definition.Direction) is { } partner)
        {
            var own = new PortRef(id, partner.Name);
            var edge = from.IsInput ? new Edge(own, from.Reference) : new Edge(from.Reference, own);
            edits.AddRange(InTheWay(scenario, edge, from.Definition).Select(taken => new Disconnect(scenario.Id, taken)));
            edits.Add(new Connect(scenario.Id, edge));
        }

        edits.AddRange(joins?.Invoke(id) ?? []);

        if (!_desk.Apply("edit.add-node", [.. edits]))
        {
            return null;
        }

        _selection.Select(new SelectedNodes(scenario.Id, [id]));
        return _nodes.GetValueOrDefault(id);

        Id<Endpoint>? MachineFor()
        {
            var other = (beside ?? from?.Node)?.Model is { } model && _catalog.Find(model.Type)?.NeedsEndpoint == true ? model : null;

            // Where a route brings the machines, the step is for whichever it is, unless the one beside it is for one alone.
            if (project.MachinesOf(scenario.Id).ToList() is [_, ..] brought && (offer.Machine is not { } asked || brought.Contains(asked)) && (other is null || scenario.MachineOf(other) is null))
            {
                return null;
            }

            // With one machine there is nothing to ask, and with several the next step is most often about the same one.
            return offer.Machine ?? (machines is [var only] ? only.Id : other is not null ? scenario.MachineOf(other) : null);
        }
    }

    /// <summary>The ports that a line comes in and goes on by.</summary>
    private sealed record Way(PortDefinition In, PortDefinition Past);
}
