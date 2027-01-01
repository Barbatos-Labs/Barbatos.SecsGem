// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Dragging;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Production;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Presentation.Texts;
using Barbatos.SecsGemStudio.Running;
using Barbatos.SecsGemStudio.Simulation;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>Asks the view to show a place on the canvas.</summary>
public sealed class ShowPlaceEventArgs(CanvasItemViewModel? item) : EventArgs
{
    /// <summary>Gets the step or the note to show, or null for everything.</summary>
    public CanvasItemViewModel? Item => item;
}

/// <summary>The scenario on the canvas.</summary>
/// <remarks>
/// The project is what holds. A change here goes to it as an edit, and the canvas becomes what comes back, so it
/// is the same whether somebody drew it, took it back, or an agent did it.
/// </remarks>
public sealed partial class ScenarioGraphViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan HowLongTouched = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan HowLongFlowing = TimeSpan.FromMilliseconds(900);

    private const double Across = 280;
    private const double Aside = 40;

    private readonly ProjectDesk _desk;
    private readonly NodeCatalog _catalog;
    private readonly StepOffers _offers;
    private readonly ISelection _selection;
    private readonly IStudioTexts _texts;
    private readonly RunFeed _feed;
    private readonly FollowedLot _lot;
    private readonly IBreakpoints _breakpoints;
    private readonly IUiThread _ui;
    private readonly TimeProvider _time;
    private HistoryEntry? _seen;
    private ITimer? _touched;
    private readonly ITimer _flown;
    private bool _isFlowing;
    private readonly ActivityBoard _board = new();
    private readonly Dictionary<Id<Node>, NodeViewModel> _nodes = [];
    private readonly Dictionary<Id<Note>, NoteViewModel> _notes = [];
    private Clip? _clip;
    private Guid? _project;
    private Id<Scenario>? _shown;
    private bool _isSelecting;

    /// <summary>Makes it.</summary>
    public ScenarioGraphViewModel(ProjectDesk desk, NodeCatalog catalog, StepOffers offers, ISelection selection, IStudioTexts texts, RunFeed feed, FollowedLot lot, IBreakpoints breakpoints, IUiThread ui, TimeProvider time)
    {
        (_desk, _catalog, _offers, _selection, _texts, _feed, _lot, _breakpoints, _ui, _time) = (desk, catalog, offers, selection, texts, feed, lot, breakpoints, ui, time);
        Pending = new PendingEdgeViewModel(WhyNot, AimLine);
        QuickSearch = new PaletteViewModel(catalog, texts);
        _flown = time.CreateTimer(_ => _ = _ui.InvokeAsync(EndFlows), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

        _desk.Changed += OnDeskChanged;
        _selection.Changed += OnSelectionChanged;
        _texts.Changed += OnLanguageChanged;
        _feed.Started += OnRunStarted;
        _feed.Arrived += OnTraceArrived;
        _feed.Ticked += OnTicked;
        _feed.StateChanged += OnRunStateChanged;
        _breakpoints.Changed += OnBreakpointsChanged;
        _lot.Changed += OnLotChanged;
        Refresh();
    }

    /// <summary>Occurs when a place on the canvas is to be shown.</summary>
    public event EventHandler<ShowPlaceEventArgs>? ShowPlace;

    /// <summary>Gets the scenario, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasScenario))]
    public partial Scenario? Scenario { get; private set; }

    /// <summary>Gets a value indicating whether there is one.</summary>
    public bool HasScenario => Scenario is not null;

    /// <summary>Gets a value indicating whether there is nothing on the canvas but where it begins.</summary>
    [ObservableProperty]
    public partial bool IsNearlyEmpty { get; private set; }

    /// <summary>Gets the steps.</summary>
    public ObservableCollection<NodeViewModel> Nodes { get; } = [];

    /// <summary>Gets the notes.</summary>
    public ObservableCollection<NoteViewModel> Notes { get; } = [];

    /// <summary>Gets the steps and the notes, which is what somebody can select together and drag.</summary>
    public ObservableCollection<CanvasItemViewModel> Items { get; } = [];

    /// <summary>Gets the lines.</summary>
    public ObservableCollection<EdgeViewModel> Edges { get; } = [];

    /// <summary>Gets the frames.</summary>
    public ObservableCollection<GroupViewModel> Groups { get; } = [];

    /// <summary>Gets or sets the line that is selected, or null.</summary>
    [ObservableProperty]
    public partial EdgeViewModel? SelectedLine { get; set; }

    /// <summary>Gets the line that is being drawn.</summary>
    public PendingEdgeViewModel Pending { get; }

    /// <summary>Gets the search that the space key opens.</summary>
    public PaletteViewModel QuickSearch { get; }

    private IEnumerable<NodeViewModel> SelectedNodes => Nodes.Where(node => node.IsSelected);

    private IEnumerable<NoteViewModel> SelectedNotes => Notes.Where(note => note.IsSelected);

    /// <summary>Puts a scenario on the canvas.</summary>
    public void Show(Id<Scenario> scenario)
    {
        if (Scenario?.Id != scenario && _desk.Project?.FindScenario(scenario) is { } found)
        {
            Scenario = found;
            Refresh();
            ShowPlace?.Invoke(this, new ShowPlaceEventArgs(null));
        }
    }

    /// <summary>Shows a step, on whichever scenario it is.</summary>
    public void Show(Id<Scenario> scenario, Id<Node> node)
    {
        Show(scenario);

        if (Scenario?.Id == scenario && _nodes.TryGetValue(node, out var found))
        {
            _selection.Select(new SelectedNodes(scenario, [node]));
            ShowPlace?.Invoke(this, new ShowPlaceEventArgs(found));
        }
    }

    /// <summary>Adds a step where somebody put it.</summary>
    /// <param name="type">What kind.</param>
    /// <param name="at">Where on the canvas.</param>
    /// <param name="from">A port that it is joined to at once, or null.</param>
    /// <param name="parameters">What its fields hold.</param>
    public NodeViewModel? Add(NodeType type, CanvasPoint at, PortViewModel? from = null, params ValueList<Field> parameters)
    {
        ArgumentNullException.ThrowIfNull(type);
        return Put(new StepOffer(type, parameters), at, from);
    }

    /// <summary>Adds a step after the one that is selected, or in the free room beside the others.</summary>
    public NodeViewModel? AddNext(NodeType type, params ValueList<Field> parameters)
    {
        ArgumentNullException.ThrowIfNull(type);
        return PutNext(new StepOffer(type, parameters));
    }

    private NodeViewModel? PutNext(StepOffer offer)
    {
        var last = SelectedNodes.Take(2).ToList() is [var only] ? only : null;
        var way = last is not null && PastOf(last) is { IsConnected: false } past && PaletteViewModel.Partner(offer.Type, past) is not null ? past : null;

        var at = last is not null && way is not null ? new CanvasPoint(last.Location.X + Across, last.Location.Y)
            : FreeRoom;

        var added = Put(offer, at, way);

        if (added is not null)
        {
            ShowPlace?.Invoke(this, new ShowPlaceEventArgs(added));
        }

        return added;
    }

    /// <summary>Gets the place below all that there is.</summary>
    private CanvasPoint FreeRoom => Nodes.Count == 0 ? new CanvasPoint(0, 0) : new CanvasPoint(Nodes.Min(node => node.Location.X), Nodes.Max(node => node.Location.Y + node.Extent.Y) + Aside);

    /// <summary>Joins two ports, in whichever order they come.</summary>
    /// <remarks>Where there is room for one line only, the one that was there goes.</remarks>
    public bool Join(PortViewModel one, PortViewModel other)
    {
        if (Scenario is not { } scenario || EdgeOf(one, other) is not { } edge)
        {
            return false;
        }

        var (output, input) = one.IsInput ? (other, one) : (one, other);
        var taken = InTheWay(scenario, edge, output.Definition).Concat(InTheWay(scenario, edge, input.Definition)).Distinct();
        return _desk.Apply("edit.connect", [.. taken.Select(old => new Disconnect(scenario.Id, old)), new Connect(scenario.Id, edge)]);
    }

    /// <summary>Marks what was found wrong with the steps on the canvas.</summary>
    internal void Mark(ILookup<Id<Node>, Domain.Validation.Issue> issues)
    {
        foreach (var node in Nodes)
        {
            node.Mark([.. issues[node.Id]]);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _desk.Changed -= OnDeskChanged;
        _selection.Changed -= OnSelectionChanged;
        _texts.Changed -= OnLanguageChanged;
        _feed.Started -= OnRunStarted;
        _feed.Arrived -= OnTraceArrived;
        _feed.Ticked -= OnTicked;
        _feed.StateChanged -= OnRunStateChanged;
        _breakpoints.Changed -= OnBreakpointsChanged;
        _lot.Changed -= OnLotChanged;
        _touched?.Dispose();
        _flown.Dispose();
    }

    private static Edge? EdgeOf(PortViewModel one, PortViewModel other)
        => one.IsInput == other.IsInput ? null : one.IsInput ? new Edge(other.Reference, one.Reference) : new Edge(one.Reference, other.Reference);

    /// <summary>Finds the lines that hold the place of another at a port that takes one.</summary>
    private static IEnumerable<Edge> InTheWay(Scenario scenario, Edge edge, PortDefinition port)
        => port.TakesMany ? []
            : port.Direction == PortDirection.Output ? scenario.Edges.Where(existing => existing.From == edge.From)
            : scenario.Edges.Where(existing => existing.To == edge.To);

    /// <summary>Finds the port of a step that a line can go to: one that waits for it, and otherwise the first.</summary>
    private PortViewModel? Fitting(PortViewModel from, NodeViewModel over) => from.Node == over ? null : over.Ports
        .Where(port => WhyNot(from, port) is null)
        .OrderByDescending(port => port is { IsConnected: false, Definition.IsRequired: true })
        .ThenBy(port => port.IsConnected && !port.Definition.TakesMany)
        .FirstOrDefault();

    /// <summary>Marks the port that a line would go to if somebody let go of it now.</summary>
    private void AimLine(PortViewModel? from, object? over) => Light(
        from is null ? null
            : over is NodeViewModel step ? Fitting(from, step)
            : over is PortViewModel port && port != from && WhyNot(from, port) is null ? port : null);

    private string? WhyNot(PortViewModel one, object over)
    {
        if (over is NodeViewModel step && step != one.Node)
        {
            return Fitting(one, step) is null ? _texts.Fill("graph.no-port", ("step", step.Title)) : null;
        }

        if (Scenario is not { } scenario || over is not PortViewModel other)
        {
            return null;
        }

        if (EdgeOf(one, other) is not { } edge)
        {
            return _texts[one.IsInput ? "graph.two-inputs" : "graph.two-outputs"];
        }

        var (output, input) = one.IsInput ? (other, one) : (one, other);
        var room = InTheWay(scenario, edge, output.Definition).Concat(InTheWay(scenario, edge, input.Definition)).ToHashSet();
        return (scenario with { Edges = scenario.Edges.RemoveAll(room.Contains) }).WhyNotJoin(edge, _catalog) is { } issue ? _texts.Of(issue) : null;
    }

    /// <summary>Ends the line that is being drawn: at a port, or where nothing is.</summary>
    [RelayCommand]
    private void EndLine(object? ends)
    {
        if (ends is not ITuple { Length: 2 } pair || pair[0] is not PortViewModel from)
        {
            return;
        }

        if (pair[1] is PortViewModel to)
        {
            if (from != to)
            {
                Join(from, to);
            }
        }
        else if (pair[1] is NodeViewModel over)
        {
            // Nobody has to hit the port: of most steps only one is meant.
            if (Fitting(from, over) is { } port)
            {
                Join(from, port);
            }
        }
        else
        {
            Ask(type => PaletteViewModel.Partner(type, from) is not null, (type, at) => Add(type, at, from), null);
        }
    }

    [RelayCommand]
    private void Release(PortViewModel? port)
    {
        if (port is not null && Scenario is { } scenario)
        {
            var edges = scenario.Edges.Where(edge => edge.From == port.Reference || edge.To == port.Reference).ToList();

            if (edges.Count > 0)
            {
                _desk.Apply("edit.disconnect", [.. edges.Select(edge => new Disconnect(scenario.Id, edge))]);
            }
        }
    }

    [RelayCommand]
    private void RemoveEdge(EdgeViewModel? edge)
    {
        if (edge is null)
        {
            return;
        }

        if (_cut is { } cut)
        {
            cut.Add(edge);
        }
        else
        {
            Remove([edge]);
        }
    }

    [RelayCommand]
    private void Delete()
    {
        if (SelectedLine is { } line)
        {
            RemoveEdge(line);
            return;
        }

        if (Scenario is not { } scenario)
        {
            return;
        }

        // The frame goes and its steps stay. Whoever wants them gone can select them.
        if (SelectedFrame is { } frame)
        {
            Remove("edit.ungroup", new RemoveGroup(scenario.Id, frame.Id));
            return;
        }

        List<ProjectEdit> edits = [.. SelectedNotes.Select(note => new RemoveNote(scenario.Id, note.Id))];
        var label = "edit.remove-notes";

        if (SelectedNodes.Select(node => node.Id).ToValueList() is { Count: > 0 } nodes)
        {
            edits.Add(new RemoveNodes(scenario.Id, nodes));
            label = "edit.remove-nodes";
        }

        if (edits.Count > 0)
        {
            Remove(label, [.. edits]);
        }

        void Remove(string what, params ValueList<ProjectEdit> which)
        {
            if (_desk.Apply(what, which))
            {
                _selection.Select(new SelectedScenario(scenario.Id));
            }
        }
    }

    [RelayCommand]
    private void SelectAll()
    {
        if (Scenario is { } scenario)
        {
            _selection.Select(new SelectedNodes(scenario.Id, scenario.Nodes.Select(node => node.Id).ToValueList()) { Notes = scenario.Notes.Select(note => note.Id).ToValueList() });
        }
    }

    [RelayCommand]
    private void Copy()
    {
        if (Scenario is not { } scenario)
        {
            return;
        }

        // A frame is copied with all that is in it, and is a frame again where it goes.
        var nodes = (SelectedFrame?.Nodes ?? SelectedNodes).Select(node => node.Id).ToHashSet();
        var notes = (SelectedFrame is { } frame ? NotesIn(frame) : SelectedNotes).Select(note => note.Id).ToHashSet();

        if (nodes.Count + notes.Count > 0)
        {
            _clip = Clip.Of(scenario, nodes, notes);
        }
    }

    [RelayCommand]
    private void Paste()
    {
        if (_clip is { } clip && Put(clip, "edit.paste", Aside, Aside))
        {
            // The next one goes beside this one and not on it.
            _clip = clip.At(Aside, Aside);
        }
    }

    /// <summary>Puts a copy on the canvas, so far from where it was taken.</summary>
    private bool Put(Clip clip, string label, double x, double y)
    {
        if (Scenario is not { } scenario)
        {
            return false;
        }

        Dictionary<Id<Node>, Id<Node>> names = [];
        HashSet<Id<Node>> given = [];
        List<ProjectEdit> edits = [];

        foreach (var node in clip.Nodes)
        {
            var id = ProjectDesk.NextId<Node>(node.Type.Split('.')[^1], id => scenario.FindNode(id) is not null || given.Contains(id));
            given.Add(id);
            names.Add(node.Id, id);

            // What was copied in another project may be about a machine that this one does not have.
            var machine = node.Endpoint is { } endpoint && _desk.Project?.FindEndpoint(endpoint) is not null ? node.Endpoint : null;
            edits.Add(new AddNode(scenario.Id, node with { Id = id, Endpoint = machine, Position = Beside(node.Position) }));
        }

        edits.AddRange(clip.Edges.Select(edge => new Connect(
            scenario.Id,
            new Edge(edge.From with { Node = names[edge.From.Node] }, edge.To with { Node = names[edge.To.Node] }))));

        List<Id<Note>> notes = [];

        foreach (var note in clip.Notes)
        {
            var id = ProjectDesk.NextId<Note>("note", id => _notes.ContainsKey(id) || notes.Contains(id));
            notes.Add(id);
            edits.Add(new PutNote(scenario.Id, note with { Id = id, Node = note.Node is { } about && names.TryGetValue(about, out var name) ? name : null, Position = Beside(note.Position) }));
        }

        List<Id<NodeGroup>> groups = [];

        foreach (var group in clip.Groups)
        {
            var id = ProjectDesk.NextId<NodeGroup>("group", id => scenario.Groups.Find(group => group.Id == id) is not null || groups.Contains(id));
            groups.Add(id);
            edits.Add(new PutGroup(scenario.Id, group with { Id = id, Nodes = group.Nodes.Select(node => names[node]).ToValueList() }));
        }

        if (!_desk.Apply(label, [.. edits]))
        {
            return false;
        }

        _selection.Select(new SelectedNodes(scenario.Id, given.ToValueList()) { Notes = notes.ToValueList() });
        return true;

        CanvasPoint Beside(CanvasPoint place) => new(place.X + x, place.Y + y);
    }

    [RelayCommand]
    private void ShowAll() => ShowPlace?.Invoke(this, new ShowPlaceEventArgs(null));

    private void OnDeskChanged(object? sender, EventArgs e) => Refresh();

    /// <summary>Makes the canvas what the project has, and leaves alone what stays.</summary>
    private void Refresh()
    {
        var project = _desk.Project;
        var isAnother = project?.Id != _project;
        _project = project?.Id;

        var scenario = isAnother || Scenario is null ? null : project?.FindScenario(Scenario.Id);

        // Of a factory it is the one that a lot meets first. In the list there may be one before it that makes a machine ready.
        scenario ??= project?.Products.SelectMany(product => product.Route).Select(step => step.Scenario).OfType<Id<Scenario>>().Select(project.FindScenario).FirstOrDefault()
            ?? project?.Scenarios.FirstOrDefault();

        if (isAnother || scenario?.Id != _shown)
        {
            Clear();
        }

        Scenario = scenario;
        _shown = scenario?.Id;

        if (scenario is not null && project is not null)
        {
            Fill(scenario, project);
            ShowTouched(scenario.Id, isAnother);
        }

        IsNearlyEmpty = scenario is { Nodes.Count: <= 1 };

        if (isAnother)
        {
            ShowPlace?.Invoke(this, new ShowPlaceEventArgs(null));
        }
    }

    private void Clear()
    {
        foreach (var group in Groups)
        {
            group.PropertyChanged -= OnFrameChanged;
            group.Release();
        }

        foreach (var item in Items)
        {
            item.PropertyChanged -= OnItemChanged;
            (item as NoteViewModel)?.Release();
        }

        Groups.Clear();
        Edges.Clear();
        SelectedLine = null;
        Items.Clear();
        Notes.Clear();
        Nodes.Clear();
        _notes.Clear();
        _nodes.Clear();
    }

    private void Fill(Scenario scenario, SimulationProject project)
    {
        FindLot();
        var wanted = scenario.Nodes.ToDictionary(node => node.Id);

        foreach (var node in Nodes.Where(node => !wanted.TryGetValue(node.Id, out var model) || model.Type != node.Model.Type).ToList())
        {
            node.PropertyChanged -= OnItemChanged;
            Items.Remove(node);
            Nodes.Remove(node);
            _nodes.Remove(node.Id);
        }

        foreach (var model in scenario.Nodes)
        {
            if (_nodes.TryGetValue(model.Id, out var node))
            {
                node.Update(model, scenario, project);
                node.IsTheirs = IsTheirs(model);
                continue;
            }

            var reference = new NodeRef(scenario.Id, model.Id);
            node = new NodeViewModel(model, scenario, project, _catalog, _texts)
            {
                Activity = Board.Of(reference),
                HasBreakpoint = _breakpoints.All.Contains(reference),
                IsNext = _stands.Contains(reference),
                IsTheirs = IsTheirs(model),
            };
            node.IsSelected = _selection.Current is SelectedNodes selected && selected.Scenario == scenario.Id && selected.Nodes.Contains(model.Id);
            node.PropertyChanged += OnItemChanged;
            _nodes.Add(model.Id, node);
            Nodes.Add(node);
            Items.Add(node);
        }

        FillNotes(scenario);
        FillEdges(scenario);
        FillGroups(scenario);
        Fold();

        bool IsTheirs(Node node) => _desk.Customer?.For(scenario.Id, node.Id).IsEmpty == false;
    }

    private void FillEdges(Scenario scenario)
    {
        var missing = scenario.Edges.ToHashSet();

        for (var index = Edges.Count - 1; index >= 0; index--)
        {
            var edge = Edges[index];

            if (missing.Contains(edge.Model) && Find(edge.Model.From, isInput: false) == edge.Source && Find(edge.Model.To, isInput: true) == edge.Target)
            {
                missing.Remove(edge.Model);
            }
            else
            {
                Edges.RemoveAt(index);

                if (SelectedLine == edge)
                {
                    SelectedLine = null;
                }
            }
        }

        foreach (var model in missing)
        {
            // An edge from a newer Studio may end at a port that this one does not know. It stays in the project.
            if (Find(model.From, isInput: false) is { } source && Find(model.To, isInput: true) is { } target)
            {
                Edges.Add(new EdgeViewModel(model, source, target) { IsTaken = IsTaken(scenario, model) });
            }
        }

        var ends = Edges.SelectMany(edge => new[] { edge.Source, edge.Target }).ToHashSet();

        foreach (var port in Nodes.SelectMany(node => node.Ports))
        {
            port.IsConnected = ends.Contains(port);
        }
    }

    private PortViewModel? Find(PortRef port, bool isInput)
        => _nodes.TryGetValue(port.Node, out var node) ? (isInput ? node.Inputs : node.Outputs).FirstOrDefault(candidate => candidate.Definition.Name == port.Port) : null;

    private bool IsTaken(Scenario scenario, Edge edge) => Board.IsTaken(new NodeRef(scenario.Id, edge.From.Node), edge.From.Port);

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(CanvasItemViewModel.IsSelected) || _isSelecting || Scenario is not { } scenario)
        {
            return;
        }

        _isSelecting = true;

        // A rectangle that somebody draws goes over what is folded up as well.
        if (sender is CanvasItemViewModel { IsHidden: true, IsSelected: true } hidden)
        {
            hidden.IsSelected = false;
        }

        var (nodes, notes) = (SelectedNodes.Select(node => node.Id).ToValueList(), SelectedNotes.Select(note => note.Id).ToValueList());
        _selection.Select(nodes.Count + notes.Count == 0 ? new SelectedScenario(scenario.Id) : new SelectedNodes(scenario.Id, nodes) { Notes = notes });
        ShowSelectedFrame();
        _isSelecting = false;
    }

    private void OnSelectionChanged(object? sender, EventArgs e)
    {
        if (_isSelecting)
        {
            return;
        }

        if (_selection.Current is SelectedScenario { Scenario: var wanted })
        {
            Show(wanted);
        }

        if (_selection.Current is SelectedEdge { Scenario: var home })
        {
            Show(home);
        }

        if (_selection.Current is SelectedGroup { Scenario: var around })
        {
            Show(around);
        }

        // A line of the trace shows its step, on whichever scenario that is.
        if (_selection.Current is SelectedEvent { Scenario: { } place, Node: { } step })
        {
            Show(place);

            if (_nodes.TryGetValue(step, out var found))
            {
                ShowPlace?.Invoke(this, new ShowPlaceEventArgs(found));
            }
        }

        _isSelecting = true;

        foreach (var node in Nodes)
        {
            node.IsSelected = _selection.Current switch
            {
                SelectedNodes selected => selected.Scenario == Scenario?.Id && selected.Nodes.Contains(node.Id),
                SelectedEvent selected => selected.Scenario == Scenario?.Id && selected.Node == node.Id,
                _ => false,
            };
        }

        foreach (var note in Notes)
        {
            note.IsSelected = _selection.Current is SelectedNodes selected && selected.Scenario == Scenario?.Id && selected.Notes.Contains(note.Id);
        }

        ShowSelectedFrame();
        SelectedLine = _selection.Current is SelectedEdge chosen && chosen.Scenario == Scenario?.Id ? Edges.FirstOrDefault(edge => edge.Model == chosen.Edge) : null;
        _isSelecting = false;
    }

    partial void OnSelectedLineChanged(EdgeViewModel? oldValue, EdgeViewModel? newValue)
    {
        oldValue?.IsSelected = false;
        newValue?.IsSelected = true;

        if (_isSelecting || Scenario is not { } scenario)
        {
            return;
        }

        if (newValue is not null)
        {
            _selection.Select(new SelectedEdge(scenario.Id, newValue.Model));
        }
        else if (_selection.Current is SelectedEdge)
        {
            _selection.Select(new SelectedScenario(scenario.Id));
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(NewNote));

        if (Scenario is { } scenario)
        {
            foreach (var node in Nodes)
            {
                node.Retell(scenario);
            }

            foreach (var frame in Groups)
            {
                frame.Retell();
            }
        }
    }

    private void OnRunStarted(object? sender, EventArgs e)
    {
        _board.Clear();
        _boards.Clear();
        (_stands, _followed) = ([], null);
        ShowActivity();
        Follow();
    }

    private void OnTraceArrived(object? sender, TraceArrivedEventArgs e)
    {
        foreach (var happened in e.Events)
        {
            if (IsLine)
            {
                _boards.Note(happened);
            }
            else
            {
                _board.Note(happened);
            }
        }

        ShowActivity();
        ShowFlows([.. e.Events.OfType<NodeFinished>()
            .Where(done => done is { Node: { } node, Port: not null } && node.Scenario == Scenario?.Id && IsShown(done))
            .Select(done => new PortRef(done.Node!.Value.Node, done.Port!))]);

        if (e.Events[^1] is RunEnded end)
        {
            Return(end.Result);
        }
    }

    private void OnTicked(object? sender, EventArgs e) => ShowWaits();

    /// <summary>Lets the lines that have just been taken move for a moment.</summary>
    private void ShowFlows(HashSet<PortRef> gone)
    {
        var isAny = false;

        foreach (var edge in Edges.Where(edge => gone.Contains(edge.Model.From)))
        {
            (edge.IsFlowing, edge.FlowedAt, isAny) = (true, _time.GetTimestamp(), true);
        }

        // The timer goes by the first one. Set anew for each it would never come in a run that has much to do.
        if (isAny && !_isFlowing)
        {
            _isFlowing = true;
            _flown.Change(HowLongFlowing, Timeout.InfiniteTimeSpan);
        }
    }

    private void EndFlows()
    {
        var flowing = Edges.Where(edge => edge.IsFlowing).ToList();

        foreach (var edge in flowing.Where(edge => _time.GetElapsedTime(edge.FlowedAt) >= HowLongFlowing).ToList())
        {
            edge.IsFlowing = false;
            flowing.Remove(edge);
        }

        _isFlowing = flowing.Count > 0;

        if (_isFlowing)
        {
            _flown.Change(HowLongFlowing - flowing.Max(edge => _time.GetElapsedTime(edge.FlowedAt)), Timeout.InfiniteTimeSpan);
        }
    }

    private void ShowWaits()
    {
        if (Scenario is { } scenario && _feed.Run is { } run)
        {
            var (now, board) = (run.Elapsed, Board);

            foreach (var node in Nodes)
            {
                node.Show(board.WaitOf(new NodeRef(scenario.Id, node.Id)), now);
            }
        }
    }

    /// <summary>Lights up for a while what an agent has made or changed, because nobody saw a hand do it.</summary>
    private void ShowTouched(Id<Scenario> scenario, bool isAnother)
    {
        var steps = _desk.State?.Undo ?? [];
        var (seen, latest) = (_seen, steps.Count > 0 ? steps[0] : null);
        _seen = latest;

        // A step that is not there any more was taken back, and that was no agent.
        if (isAnother || latest == seen || (seen is not null && !steps.Contains(seen)))
        {
            return;
        }

        var isTouched = false;

        foreach (var step in steps.TakeWhile(step => step != seen).Where(step => step.Origin.IsAgent))
        {
            var (before, after) = (step.Before.FindScenario(scenario), step.After.FindScenario(scenario));

            foreach (var node in after?.Nodes ?? [])
            {
                if (before?.FindNode(node.Id) != node && _nodes.TryGetValue(node.Id, out var shown))
                {
                    isTouched = shown.IsTouched = true;
                }
            }

            foreach (var note in after?.Notes ?? [])
            {
                if (before?.Notes.Find(other => other.Id == note.Id) != note && _notes.TryGetValue(note.Id, out var shown))
                {
                    isTouched = shown.IsTouched = true;
                }
            }
        }

        if (isTouched)
        {
            _touched?.Dispose();
            _touched = _time.CreateTimer(_ => _ = _ui.InvokeAsync(PutOut), null, HowLongTouched, Timeout.InfiniteTimeSpan);
        }
    }

    private void PutOut()
    {
        foreach (var item in Items)
        {
            item.IsTouched = false;
        }
    }

    private void ShowActivity()
    {
        if (Scenario is not { } scenario)
        {
            return;
        }

        FindLot();
        var board = Board;

        foreach (var node in Nodes)
        {
            node.Activity = board.Of(new NodeRef(scenario.Id, node.Id));
        }

        foreach (var edge in Edges)
        {
            edge.IsTaken = IsTaken(scenario, edge.Model);
        }

        ShowWaits();
    }

    /// <summary>What somebody has copied: steps with the lines between them, notes, and the frames of which it has all steps.</summary>
    private sealed record Clip(ValueList<Node> Nodes, ValueList<Edge> Edges, ValueList<Note> Notes, ValueList<NodeGroup> Groups)
    {
        public static Clip Of(Scenario scenario, HashSet<Id<Node>> nodes, HashSet<Id<Note>> notes) => new(
            [.. scenario.Nodes.Where(node => nodes.Contains(node.Id))],
            [.. scenario.Edges.Where(edge => nodes.Contains(edge.From.Node) && nodes.Contains(edge.To.Node))],
            [.. scenario.Notes.Where(note => notes.Contains(note.Id))],
            [.. scenario.Groups.Where(group => group.Nodes.Count > 0 && group.Nodes.All(nodes.Contains))]);

        public Clip At(double x, double y) => this with
        {
            Nodes = Nodes.Map(node => node with { Position = new CanvasPoint(node.Position.X + x, node.Position.Y + y) }),
            Notes = Notes.Map(note => note with { Position = new CanvasPoint(note.Position.X + x, note.Position.Y + y) }),
        };
    }
}
