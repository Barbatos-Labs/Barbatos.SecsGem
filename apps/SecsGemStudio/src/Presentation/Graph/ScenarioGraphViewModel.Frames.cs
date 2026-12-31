// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.ComponentModel;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Editing;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <content>What is on the canvas for whoever reads it: notes, and frames around steps.</content>
public sealed partial class ScenarioGraphViewModel
{
    // Over a step there is to be room for how long it still waits.
    private const double AboveStep = 50;
    private const double BesideOther = 20;

    private IReadOnlyList<CanvasItemViewModel> _carried = [];
    private GroupViewModel? _carriedFrame;

    /// <summary>Gets the frame that is selected, or null.</summary>
    [ObservableProperty]
    public partial GroupViewModel? SelectedFrame { get; private set; }

    /// <summary>Gets how much of the canvas each thing takes that is shown on it.</summary>
    public IEnumerable<CanvasArea> Places => Items.Where(item => !item.IsHidden).Select(item => item.Area).Concat(Groups.Select(frame => frame.Area));

    /// <summary>Gives where somebody has to look for a step or a note: there, or at the frame that it is folded up in.</summary>
    public CanvasArea PlaceOf(CanvasItemViewModel item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.IsHidden && Groups.FirstOrDefault(frame => frame.IsCollapsed && frame.Bounds.Contains(item.Area.Middle)) is { } frame ? frame.Area : item.Area;
    }

    /// <summary>Gives the step at a place, or null.</summary>
    public NodeViewModel? StepAt(CanvasPoint place) => Nodes.LastOrDefault(node => !node.IsHidden && node.Area.Contains(place));

    /// <summary>Selects a frame.</summary>
    public void Select(GroupViewModel frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        if (Scenario is { } scenario)
        {
            _selection.Select(new SelectedGroup(scenario.Id, frame.Id));
        }
    }

    /// <summary>Takes a click beside everything. The canvas itself says so only if a step or a note was selected.</summary>
    public void LeaveFrame()
    {
        if (SelectedFrame is not null && Scenario is { } scenario)
        {
            _selection.Select(new SelectedScenario(scenario.Id));
        }
    }

    /// <summary>Puts a note on the canvas and lets somebody write on it.</summary>
    /// <param name="at">Where its corner is to be, if it is about no step.</param>
    /// <param name="about">The step that it is about, or null. The note goes beside it.</param>
    public NoteViewModel? AddNote(CanvasPoint at, NodeViewModel? about = null)
    {
        if (Scenario is not { } scenario)
        {
            return null;
        }

        var note = new Note { Id = ProjectDesk.NextId<Note>("note", _notes.ContainsKey), Node = about?.Id, Position = at };
        note = about is null ? note : note with { Position = Beside(about, note.Width, note.Height) };

        if (!_desk.Apply("edit.note", new PutNote(scenario.Id, note)))
        {
            return null;
        }

        var added = _notes.GetValueOrDefault(note.Id);

        if (added is not null)
        {
            WriteOn(added);
        }

        return added;
    }

    /// <summary>Lets somebody write on a note, and shows it as large as that takes.</summary>
    public void WriteOn(NoteViewModel note)
    {
        ArgumentNullException.ThrowIfNull(note);

        if (Scenario is { } scenario)
        {
            _selection.Select(new SelectedNodes(scenario.Id, []) { Notes = [note.Id] });
            note.BeginWriting();
            ShowPlace?.Invoke(this, new ShowPlaceEventArgs(note));
        }
    }

    /// <summary>Takes a frame in the hand, with its steps and the notes that lie in it.</summary>
    public void BeginCarry(GroupViewModel frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        (_carriedFrame, _carried) = (frame, [.. frame.Nodes, .. NotesIn(frame)]);
    }

    /// <summary>Shows it all somewhere else.</summary>
    /// <param name="x">How far to the right of where it was.</param>
    /// <param name="y">How far below.</param>
    public void Carry(double x, double y)
    {
        _carriedFrame?.Hold(() =>
        {
            foreach (var item in _carried)
            {
                item.Location = new CanvasPoint(item.Kept.X + x, item.Kept.Y + y);
            }
        });
    }

    /// <summary>Lets it go.</summary>
    /// <param name="isCopy">Whether the frame stays where it was, and a copy of it goes here.</param>
    public void EndCarry(bool isCopy = false)
    {
        var carried = _carried;
        (_carriedFrame, _carried, Hint) = (null, [], null);

        if (!isCopy || !DropCopy(carried))
        {
            KeepPlaces();
        }
    }

    private IEnumerable<NoteViewModel> NotesIn(GroupViewModel frame)
        => Notes.Where(note => note.Step is { } step ? step.Frame == frame : frame.Bounds.Contains(note.Area.Middle));

    /// <summary>Finds room beside a step: over it, below it, or higher up. Over it is best, and nothing is to be covered.</summary>
    private CanvasPoint Beside(NodeViewModel step, double width, double height, NoteViewModel? own = null)
    {
        var above = new CanvasArea(step.Location.X, step.Location.Y - AboveStep - height, width, height);
        var below = above with { Y = step.Area.Bottom + BesideOther };

        if (Covered(above) is null)
        {
            return above.Corner;
        }

        if (Covered(below) is null)
        {
            return below.Corner;
        }

        while (Covered(above) is { } other)
        {
            above = above with { Y = other.Area.Y - height - BesideOther };
        }

        return above.Corner;

        CanvasItemViewModel? Covered(CanvasArea place) => Items.FirstOrDefault(item => item != own && !item.IsHidden && item.Area.AwayFrom(place) == 0);
    }

    /// <summary>Tells the project where everything is that somebody has dragged.</summary>
    /// <remarks>A note that is dropped on a step is about that step from then on, and a step that is dropped in a frame belongs to it.</remarks>
    private void KeepPlaces(string label = "edit.move")
    {
        if (Scenario is not { } scenario)
        {
            return;
        }

        var steps = Nodes.Where(node => node.Location != node.Kept).ToList();

        // What is about a step has gone with it, and the project knows that by itself.
        var notes = Notes.Where(note => note.Location != (note.Step is { } step ? note.Kept.Moved(step.Kept, step.Location) : note.Kept)).ToList();
        List<ProjectEdit> edits = [];

        if (steps.Count > 0)
        {
            edits.Add(new MoveNodes(scenario.Id, [.. steps.Select(node => new NodeMove(node.Id, node.Location))]));
        }

        edits.AddRange(notes.Select(note => new PutNote(scenario.Id, note.Model with { Position = note.Location })));

        if (steps.Count == 0 && notes is [var only] && StepAt(only.Area.Middle) is { } under && under != only.Step)
        {
            edits = [new PutNote(scenario.Id, only.Model with { Node = under.Id, Position = Beside(under, only.Extent.X, only.Extent.Y, only) })];
        }

        edits.AddRange(Joined(scenario, [.. steps]));

        if (edits.Count > 0)
        {
            _desk.Apply(label, [.. edits]);
        }
    }

    /// <summary>Finds the frames that steps have been dropped in.</summary>
    /// <remarks>Neither a frame that was dragged itself takes anything up, nor does one that went as a whole give anything away.</remarks>
    private IEnumerable<ProjectEdit> Joined(Scenario scenario, HashSet<NodeViewModel> moved)
    {
        var still = Groups.Where(frame => !frame.Nodes.Any(moved.Contains)).ToList();

        return moved
            .Where(node => node.Frame is not { } own || !own.Nodes.All(moved.Contains))
            .Select(node => (Node: node.Id, Frame: still.Find(frame => frame.Area.Contains(node.Area.Middle))))
            .Where(pair => pair.Frame is not null)
            .GroupBy(pair => pair.Frame!, pair => pair.Node)
            .Select(joining => new PutGroup(scenario.Id, joining.Key.Model with { Nodes = joining.Key.Model.Nodes.Concat(joining).ToValueList() }));
    }

    /// <summary>Ties the selected notes to the step that is next to them, or lets them lie on their own again.</summary>
    [RelayCommand]
    private void Tie()
    {
        if (Scenario is not { } scenario || SelectedNotes.ToList() is not { Count: > 0 } notes)
        {
            return;
        }

        var isFree = notes.Exists(note => !note.IsTied);
        var edits = notes
            .Select(note => (note.Model, Node: isFree ? note.Step ?? Nodes.Where(node => !node.IsHidden).MinBy(node => node.Area.AwayFrom(note.Area)) : null))
            .Where(pair => pair.Node?.Id != pair.Model.Node)
            .Select(pair => new PutNote(scenario.Id, pair.Model with { Node = pair.Node?.Id }))
            .ToValueList<ProjectEdit>();

        if (edits.Count > 0)
        {
            _desk.Apply(isFree ? "edit.tie" : "edit.untie", edits);
        }
    }

    [RelayCommand]
    private void Group()
    {
        if (Scenario is { } scenario && SelectedNodes.Select(node => node.Id).ToValueList() is { Count: > 0 } nodes)
        {
            var id = ProjectDesk.NextId<NodeGroup>("group", id => scenario.Groups.Find(group => group.Id == id) is not null);

            if (_desk.Apply("edit.group", new PutGroup(scenario.Id, new NodeGroup { Id = id, Title = _texts["graph.new-group"], Nodes = nodes }))
                && Groups.FirstOrDefault(frame => frame.Id == id) is { } frame)
            {
                // Without a name of its own it says nothing.
                Select(frame);
                frame.BeginWriting();
            }
        }
    }

    [RelayCommand]
    private void Ungroup()
    {
        var frames = (SelectedFrame is { } selected ? [selected] : SelectedNodes.Select(node => node.Frame).OfType<GroupViewModel>().Distinct()).ToList();

        if (Scenario is { } scenario && frames.Count > 0 && _desk.Apply("edit.ungroup", [.. frames.Select(frame => new RemoveGroup(scenario.Id, frame.Id))])
            && _selection.Current is SelectedGroup)
        {
            _selection.Select(new SelectedScenario(scenario.Id));
        }
    }

    /// <summary>Lets somebody write on what is selected: a note, or the title of a frame.</summary>
    [RelayCommand]
    private void Write()
    {
        if (SelectedFrame is { } frame)
        {
            frame.BeginWriting();
        }
        else if (Items.Where(item => item.IsSelected).Take(2).ToList() is [NoteViewModel note])
        {
            WriteOn(note);
        }
    }

    private void FillNotes(Scenario scenario)
    {
        var wanted = scenario.Notes.Select(note => note.Id).ToHashSet();

        foreach (var note in Notes.Where(note => !wanted.Contains(note.Id)).ToList())
        {
            note.PropertyChanged -= OnItemChanged;
            note.Release();
            Items.Remove(note);
            Notes.Remove(note);
            _notes.Remove(note.Id);
        }

        foreach (var model in scenario.Notes)
        {
            if (!_notes.TryGetValue(model.Id, out var note))
            {
                note = new NoteViewModel(model, scenario.Id, _desk);
                note.IsSelected = _selection.Current is SelectedNodes selected && selected.Scenario == scenario.Id && selected.Notes.Contains(model.Id);
                note.PropertyChanged += OnItemChanged;
                _notes.Add(model.Id, note);
                Notes.Add(note);
                Items.Add(note);
            }

            note.Update(model, model.Node is { } about ? _nodes.GetValueOrDefault(about) : null);
        }
    }

    private void FillGroups(Scenario scenario)
    {
        foreach (var gone in Groups.Where(frame => scenario.Groups.Find(model => model.Id == frame.Id) is not { Nodes.Count: > 0 }).ToList())
        {
            gone.PropertyChanged -= OnFrameChanged;
            gone.Release();
            Groups.Remove(gone);
        }

        // Where its steps are is where it is, so without one it is nowhere.
        foreach (var model in scenario.Groups.Where(model => model.Nodes.Count > 0))
        {
            var frame = Groups.FirstOrDefault(frame => frame.Id == model.Id);

            if (frame is null)
            {
                Groups.Add(frame = new GroupViewModel(model, scenario.Id, _desk, _texts));
                frame.PropertyChanged += OnFrameChanged;
            }

            List<NodeViewModel> nodes = [.. model.Nodes.Select(id => _nodes.GetValueOrDefault(id)).OfType<NodeViewModel>()];
            frame.Update(model, nodes, Notes.Where(note => note.Step is { } step && nodes.Contains(step)));
        }

        ShowSelectedFrame();
    }

    /// <summary>Hides what is in a frame that is folded up.</summary>
    private void Fold()
    {
        var folded = Groups.Where(frame => frame.IsCollapsed).ToList();

        foreach (var node in Nodes)
        {
            node.IsHidden = node.Frame is { IsCollapsed: true };
        }

        foreach (var note in Notes)
        {
            note.IsHidden = note.Step is { } step ? step.IsHidden : folded.Exists(frame => frame.Bounds.Contains(note.Area.Middle));
        }

        foreach (var edge in Edges)
        {
            edge.IsHidden = edge.Source.Node.Frame is { IsCollapsed: true } frame && edge.Target.Node.Frame == frame;
        }
    }

    /// <summary>A frame that is folded up in the file knows how large it is only when the view has said how large its steps are.</summary>
    private void OnFrameChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(GroupViewModel.Bounds) && sender is GroupViewModel { IsCollapsed: true })
        {
            Fold();
        }
    }

    private void ShowSelectedFrame()
    {
        SelectedFrame = _selection.Current is SelectedGroup selected && selected.Scenario == Scenario?.Id ? Groups.FirstOrDefault(frame => frame.Id == selected.Group) : null;

        foreach (var frame in Groups)
        {
            frame.IsSelected = frame == SelectedFrame;
        }

        var isOne = Items.Where(item => item.IsSelected).Take(2).Count() == 1;

        foreach (var note in Notes)
        {
            note.IsAlone = isOne && note.IsSelected;
        }
    }
}
