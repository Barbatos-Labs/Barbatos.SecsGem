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
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Presentation.Texts;
using Barbatos.SecsGemStudio.Simulation;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>Asks the view to show a place on the canvas.</summary>
public sealed class ShowPlaceEventArgs(NodeViewModel? node) : EventArgs
{
    /// <summary>Gets the step to show, or null for all of them.</summary>
    public NodeViewModel? Node => node;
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
    private readonly ISelection _selection;
    private readonly IStudioTexts _texts;
    private readonly RunFeed _feed;
    private readonly IUiThread _ui;
    private readonly TimeProvider _time;
    private HistoryEntry? _seen;
    private ITimer? _touched;
    private readonly ITimer _flown;
    private bool _isFlowing;
    private readonly ActivityBoard _board = new();
    private readonly Dictionary<Id<Node>, NodeViewModel> _nodes = [];
    private Clip? _clip;
    private Guid? _project;
    private Id<Scenario>? _shown;
    private bool _isSelecting;

    /// <summary>Makes it.</summary>
    public ScenarioGraphViewModel(ProjectDesk desk, NodeCatalog catalog, ISelection selection, IStudioTexts texts, RunFeed feed, IUiThread ui, TimeProvider time)
    {
        (_desk, _catalog, _selection, _texts, _feed, _ui, _time) = (desk, catalog, selection, texts, feed, ui, time);
        Pending = new PendingEdgeViewModel(WhyNot);
        QuickSearch = new PaletteViewModel(catalog, texts);
        _flown = time.CreateTimer(_ => _ = _ui.InvokeAsync(EndFlows), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

        _desk.Changed += OnDeskChanged;
        _selection.Changed += OnSelectionChanged;
        _texts.Changed += OnLanguageChanged;
        _feed.Started += OnRunStarted;
        _feed.Arrived += OnTraceArrived;
        _feed.Ticked += OnTicked;
        Refresh();
    }

    /// <summary>Occurs when a place on the canvas is to be shown.</summary>
    public event EventHandler<ShowPlaceEventArgs>? ShowPlace;

    /// <summary>Occurs when a line was let go where nothing is, and somebody may want a step there.</summary>
    public event EventHandler? SearchWanted;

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

    /// <summary>Gets or sets the port that the search is for, or null.</summary>
    public PortViewModel? WaitingPort { get; set; }

    private IEnumerable<NodeViewModel> SelectedNodes => Nodes.Where(node => node.IsSelected);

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

        if (Scenario is not { } scenario || _desk.Project is not { } project)
        {
            return null;
        }

        var id = ProjectDesk.NextId<Node>(type.Key.Split('.')[^1], id => scenario.FindNode(id) is not null);
        var machines = project.Endpoints.Where(endpoint => endpoint.Role == EndpointRole.Equipment).Take(2).ToList();
        var node = new Node
        {
            Id = id,
            Type = type.Key,
            TypeVersion = type.Version,
            Position = at,
            Parameters = parameters,

            // With one machine there is nothing to ask.
            Endpoint = type.NeedsEndpoint && machines.Count == 1 ? machines[0].Id : null,
        };

        List<ProjectEdit> edits = [new AddNode(scenario.Id, node)];

        if (from is not null && type.PortsOf(node).Find(port => port.Kind == from.Kind && port.Direction != from.Definition.Direction) is { } partner)
        {
            var other = new PortRef(id, partner.Name);
            var edge = from.IsInput ? new Edge(other, from.Reference) : new Edge(from.Reference, other);
            edits.AddRange(InTheWay(scenario, edge, from.Definition).Select(taken => new Disconnect(scenario.Id, taken)));
            edits.Add(new Connect(scenario.Id, edge));
        }

        if (!_desk.Apply("edit.add-node", [.. edits]))
        {
            return null;
        }

        _selection.Select(new SelectedNodes(scenario.Id, [id]));
        return _nodes.GetValueOrDefault(id);
    }

    /// <summary>Adds a step after the one that is selected, or in the free room beside the others.</summary>
    public NodeViewModel? AddNext(NodeType type, params ValueList<Field> parameters)
    {
        ArgumentNullException.ThrowIfNull(type);

        var last = SelectedNodes.Take(2).ToList() is [var only] ? only : null;
        var way = last is not null && _catalog.Find(last.Model.Type)?.WayPast(last.Model) is { } past
            ? last.Outputs.FirstOrDefault(port => port.Definition == past)
            : null;

        way = way is { IsConnected: false } && PaletteViewModel.Partner(type, way) is not null ? way : null;

        var at = last is not null && way is not null ? new CanvasPoint(last.Location.X + Across, last.Location.Y)
            : Nodes.Count == 0 ? new CanvasPoint(0, 0)
            : new CanvasPoint(Nodes.Min(node => node.Location.X), Nodes.Max(node => node.Location.Y + node.Extent.Y) + Aside);

        var added = Add(type, at, way, parameters);

        if (added is not null)
        {
            ShowPlace?.Invoke(this, new ShowPlaceEventArgs(added));
        }

        return added;
    }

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

    private string? WhyNot(PortViewModel one, PortViewModel other)
    {
        if (Scenario is not { } scenario)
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
        else if (pair[1] is null)
        {
            QuickSearch.Begin(from);
            WaitingPort = from;
            SearchWanted?.Invoke(this, EventArgs.Empty);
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
        if (edge is not null && Scenario is { } scenario)
        {
            _desk.Apply("edit.disconnect", new Disconnect(scenario.Id, edge.Model));
        }
    }

    /// <summary>Tells the project where the steps are that somebody has dragged.</summary>
    [RelayCommand]
    private void EndMove()
    {
        if (Scenario is { } scenario)
        {
            var moves = Nodes.Where(node => node.Location != node.Model.Position).Select(node => new NodeMove(node.Id, node.Location)).ToValueList();

            if (moves.Count > 0)
            {
                _desk.Apply("edit.move", new MoveNodes(scenario.Id, moves));
            }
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

        if (Scenario is { } scenario && SelectedNodes.Select(node => node.Id).ToValueList() is { Count: > 0 } nodes
            && _desk.Apply("edit.remove-nodes", new RemoveNodes(scenario.Id, nodes)))
        {
            _selection.Select(new SelectedScenario(scenario.Id));
        }
    }

    [RelayCommand]
    private void SelectAll()
    {
        if (Scenario is { } scenario)
        {
            _selection.Select(new SelectedNodes(scenario.Id, scenario.Nodes.Select(node => node.Id).ToValueList()));
        }
    }

    [RelayCommand]
    private void Copy()
    {
        if (Scenario is { } scenario && SelectedNodes.Select(node => node.Id).ToHashSet() is { Count: > 0 } nodes)
        {
            _clip = new Clip(
                [.. scenario.Nodes.Where(node => nodes.Contains(node.Id))],
                [.. scenario.Edges.Where(edge => nodes.Contains(edge.From.Node) && nodes.Contains(edge.To.Node))]);
        }
    }

    [RelayCommand]
    private void Paste()
    {
        if (Scenario is not { } scenario || _clip is not { } clip)
        {
            return;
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
            edits.Add(new AddNode(scenario.Id, node with { Id = id, Endpoint = machine, Position = new CanvasPoint(node.Position.X + Aside, node.Position.Y + Aside) }));
        }

        edits.AddRange(clip.Edges.Select(edge => new Connect(
            scenario.Id,
            new Edge(edge.From with { Node = names[edge.From.Node] }, edge.To with { Node = names[edge.To.Node] }))));

        if (_desk.Apply("edit.paste", [.. edits]))
        {
            _selection.Select(new SelectedNodes(scenario.Id, given.ToValueList()));

            // The next one goes beside this one and not on it.
            _clip = clip with { Nodes = [.. clip.Nodes.Select(node => node with { Position = new CanvasPoint(node.Position.X + Aside, node.Position.Y + Aside) })] };
        }
    }

    [RelayCommand]
    private void Group()
    {
        if (Scenario is { } scenario && SelectedNodes.Select(node => node.Id).ToValueList() is { Count: > 0 } nodes)
        {
            var id = ProjectDesk.NextId<NodeGroup>("group", id => scenario.Groups.Find(group => group.Id == id) is not null);
            _desk.Apply("edit.group", new PutGroup(scenario.Id, new NodeGroup { Id = id, Title = _texts["graph.new-group"], Nodes = nodes }));
        }
    }

    [RelayCommand]
    private void Ungroup()
    {
        if (Scenario is { } scenario && SelectedNodes.Select(node => node.Id).ToHashSet() is { Count: > 0 } nodes)
        {
            var groups = scenario.Groups.Where(group => group.Nodes.Any(nodes.Contains)).ToList();

            if (groups.Count > 0)
            {
                _desk.Apply("edit.ungroup", [.. groups.Select(group => new RemoveGroup(scenario.Id, group.Id))]);
            }
        }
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
        scenario ??= project?.Scenarios.FirstOrDefault();

        if (isAnother || scenario is null || (Nodes.Count > 0 && scenario.Id != _shown))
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
            group.Release();
        }

        foreach (var node in Nodes)
        {
            node.PropertyChanged -= OnNodeChanged;
        }

        Groups.Clear();
        Edges.Clear();
        SelectedLine = null;
        Nodes.Clear();
        _nodes.Clear();
    }

    private void Fill(Scenario scenario, SimulationProject project)
    {
        var wanted = scenario.Nodes.ToDictionary(node => node.Id);

        foreach (var node in Nodes.Where(node => !wanted.TryGetValue(node.Id, out var model) || model.Type != node.Model.Type).ToList())
        {
            node.PropertyChanged -= OnNodeChanged;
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

            node = new NodeViewModel(model, scenario, project, _catalog, _texts) { Activity = _board.Of(new NodeRef(scenario.Id, model.Id)), IsTheirs = IsTheirs(model) };
            node.IsSelected = _selection.Current is SelectedNodes selected && selected.Scenario == scenario.Id && selected.Nodes.Contains(model.Id);
            node.PropertyChanged += OnNodeChanged;
            _nodes.Add(model.Id, node);
            Nodes.Add(node);
        }

        FillEdges(scenario);
        FillGroups(scenario);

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

    private void FillGroups(Scenario scenario)
    {
        foreach (var gone in Groups.Where(group => scenario.Groups.Find(model => model.Id == group.Model?.Id) is not { Nodes.Count: > 0 }).ToList())
        {
            gone.Release();
            Groups.Remove(gone);
        }

        foreach (var model in scenario.Groups.Where(model => model.Nodes.Count > 0))
        {
            var group = Groups.FirstOrDefault(group => group.Model?.Id == model.Id);

            if (group is null)
            {
                Groups.Add(group = new GroupViewModel());
            }

            group.Update(model, [.. model.Nodes.Select(id => _nodes.GetValueOrDefault(id)).OfType<NodeViewModel>()]);
        }
    }

    private PortViewModel? Find(PortRef port, bool isInput)
        => _nodes.TryGetValue(port.Node, out var node) ? (isInput ? node.Inputs : node.Outputs).FirstOrDefault(candidate => candidate.Definition.Name == port.Port) : null;

    private bool IsTaken(Scenario scenario, Edge edge) => _board.IsTaken(new NodeRef(scenario.Id, edge.From.Node), edge.From.Port);

    private void OnNodeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(NodeViewModel.IsSelected) && !_isSelecting && Scenario is { } scenario)
        {
            var nodes = SelectedNodes.Select(node => node.Id).ToValueList();
            _isSelecting = true;
            _selection.Select(nodes.Count == 0 ? new SelectedScenario(scenario.Id) : new SelectedNodes(scenario.Id, nodes));
            _isSelecting = false;
        }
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
        if (Scenario is { } scenario)
        {
            foreach (var node in Nodes)
            {
                node.Retell(scenario);
            }
        }
    }

    private void OnRunStarted(object? sender, EventArgs e)
    {
        _board.Clear();
        ShowActivity();
    }

    private void OnTraceArrived(object? sender, TraceArrivedEventArgs e)
    {
        HashSet<PortRef> gone = [];

        foreach (var happened in e.Events)
        {
            _board.Note(happened);

            if (happened is NodeFinished { Node: { } node, Port: { } port } && node.Scenario == Scenario?.Id)
            {
                gone.Add(new PortRef(node.Node, port));
            }
        }

        ShowActivity();
        ShowFlows(gone);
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
            var now = run.Elapsed;

            foreach (var node in Nodes)
            {
                node.Show(_board.WaitOf(new NodeRef(scenario.Id, node.Id)), now);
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
            foreach (var node in step.After.FindScenario(scenario)?.Nodes ?? [])
            {
                if (step.Before.FindScenario(scenario)?.FindNode(node.Id) != node && _nodes.TryGetValue(node.Id, out var shown))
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
        foreach (var node in Nodes)
        {
            node.IsTouched = false;
        }
    }

    private void ShowActivity()
    {
        if (Scenario is not { } scenario)
        {
            return;
        }

        foreach (var node in Nodes)
        {
            node.Activity = _board.Of(new NodeRef(scenario.Id, node.Id));
        }

        foreach (var edge in Edges)
        {
            edge.IsTaken = IsTaken(scenario, edge.Model);
        }

        ShowWaits();
    }

    private sealed record Clip(ValueList<Node> Nodes, ValueList<Edge> Edges);
}
