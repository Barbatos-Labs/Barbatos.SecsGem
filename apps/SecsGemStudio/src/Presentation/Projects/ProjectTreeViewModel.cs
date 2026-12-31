// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using System.Globalization;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Dragging;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Floor;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Simulation;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Projects;

/// <summary>A machine, a host, a link or a scenario in the list on the left.</summary>
public sealed partial class TreeRow(Selected target) : ObservableObject, IDraggable, IWrittenInPlace
{
    /// <summary>Gets or sets what gives it another name in the project. A link has none of its own.</summary>
    internal Action<string>? Named { get; init; }

    /// <summary>Gets a value indicating whether somebody can give it another name.</summary>
    public bool HasOwnName => Named is not null;

    /// <inheritdoc/>
    [ObservableProperty]
    public partial bool IsWriting { get; private set; }

    /// <summary>Gets or sets the name that somebody is writing.</summary>
    [ObservableProperty]
    public partial string Draft { get; set; } = string.Empty;

    /// <inheritdoc/>
    public Dragged? Dragged => target switch
    {
        SelectedScenario scenario => new DraggedScenario(Name, scenario.Scenario),
        SelectedEndpoint endpoint => new DraggedMachine(Name, endpoint.Endpoint),
        SelectedLink link => new DraggedLink(Name, link.Link),
        _ => null,
    };

    /// <summary>Gets what selecting it selects.</summary>
    public Selected Target => target;

    /// <summary>Gets a value indicating whether it is a host.</summary>
    public bool IsHost { get; init; }

    /// <summary>Gets its name.</summary>
    [ObservableProperty]
    public partial string Name { get; internal set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether it is selected.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Gets a value indicating whether it is the scenario on the canvas. That is one, whatever is selected.</summary>
    [ObservableProperty]
    public partial bool IsShown { get; internal set; }

    /// <summary>Gets a value indicating whether what is selected is about it: the machine of a step, or the link of a message.</summary>
    [ObservableProperty]
    public partial bool IsAbout { get; internal set; }

    /// <summary>Gets how far a link is in the run that is shown, or null.</summary>
    [ObservableProperty]
    public partial LinkState? State { get; internal set; }

    /// <inheritdoc/>
    public void BeginWriting()
    {
        if (HasOwnName && !IsWriting)
        {
            Draft = Name;
            IsWriting = true;
        }
    }

    /// <inheritdoc/>
    public void EndWriting(bool isKept)
    {
        if (!IsWriting)
        {
            return;
        }

        IsWriting = false;

        if (isKept && Draft.Trim() is { Length: > 0 } name && name != Name)
        {
            Named?.Invoke(name);
        }
    }
}

/// <summary>What there is in the project.</summary>
public sealed partial class ProjectTreeViewModel : ObservableObject, IDisposable
{
    private const int MostLetters = 100;

    private readonly ProjectDesk _desk;
    private readonly ISelection _selection;
    private readonly IStudioTexts _texts;
    private readonly RunFeed _feed;
    private readonly ScenarioGraphViewModel _graph;

    /// <summary>Makes it.</summary>
    public ProjectTreeViewModel(ProjectDesk desk, ISelection selection, IStudioTexts texts, RunFeed feed, ScenarioGraphViewModel graph)
    {
        (_desk, _selection, _texts, _feed, _graph) = (desk, selection, texts, feed, graph);
        _desk.Changed += OnDeskChanged;
        _selection.Changed += OnSelectionChanged;
        _feed.Started += OnRunStarted;
        _feed.Arrived += OnTraceArrived;
        _graph.PropertyChanged += OnGraphChanged;
        Refresh();
    }

    /// <summary>Gets the hosts and the machines.</summary>
    public ObservableCollection<TreeRow> Endpoints { get; } = [];

    /// <summary>Gets the links.</summary>
    public ObservableCollection<TreeRow> Links { get; } = [];

    /// <summary>Gets the scenarios.</summary>
    public ObservableCollection<TreeRow> Scenarios { get; } = [];

    /// <inheritdoc/>
    public void Dispose()
    {
        _desk.Changed -= OnDeskChanged;
        _selection.Changed -= OnSelectionChanged;
        _feed.Started -= OnRunStarted;
        _feed.Arrived -= OnTraceArrived;
        _graph.PropertyChanged -= OnGraphChanged;
    }

    [RelayCommand]
    private void Select(TreeRow? row)
    {
        if (row is not null)
        {
            _selection.Select(row.Target);
        }
    }

    /// <summary>Lets somebody write another name for a row, or for the one that is selected.</summary>
    [RelayCommand]
    private void Rename(TreeRow? row) => (row ?? SelectedRow)?.BeginWriting();

    /// <summary>Takes a row away, or the one that is selected.</summary>
    [RelayCommand]
    private void Remove(TreeRow? row)
    {
        var (label, edit) = (row ?? SelectedRow)?.Target switch
        {
            SelectedScenario { Scenario: var scenario } => ("edit.remove-scenario", new RemoveScenario(scenario)),
            SelectedEndpoint { Endpoint: var endpoint } => ("edit.remove-machine", new RemoveEndpoint(endpoint)),
            SelectedLink { Link: var link } => ("edit.remove-link", new RemoveLink(link)),
            _ => (string.Empty, (ProjectEdit?)null),
        };

        // What was selected may have been in it, or at it.
        if (edit is not null && _desk.Apply(label, edit))
        {
            _selection.Select(null);
        }
    }

    /// <summary>Makes another one that is the same but for its name: a scenario, or a machine with its link. It is the one that is selected then.</summary>
    [RelayCommand]
    private void Duplicate(TreeRow? row)
    {
        if (_desk.Project is not { } project)
        {
            return;
        }

        switch ((row ?? SelectedRow)?.Target)
        {
            case SelectedScenario { Scenario: var id } when project.FindScenario(id) is { } scenario:
                var name = NextName(scenario.Name, name => project.Scenarios.Any(other => other.Name == name));
                var copy = ProjectDesk.NextId<Scenario>(name, id => project.FindScenario(id) is not null);

                if (_desk.Apply("edit.copy-scenario", new CopyScenario(id, copy, name)))
                {
                    _selection.Select(new SelectedScenario(copy));
                }

                break;

            case SelectedEndpoint { Endpoint: var id } when project.FindEndpoint(id) is { Role: EndpointRole.Equipment } machine:
                var called = NextName(machine.Name, name => project.Endpoints.Any(other => other.Name == name));
                var next = NextEndpoint(project, called);

                if (_desk.Apply("edit.copy-machine", new CopyEndpoint(id, next, called, FloorPlan.FreePlace(project))))
                {
                    _selection.Select(new SelectedEndpoint(next));
                }

                break;
        }
    }

    private TreeRow? SelectedRow => Endpoints.Concat(Links).Concat(Scenarios).FirstOrDefault(row => row.IsSelected);

    /// <summary>Gives the row of something in the project, or null.</summary>
    public TreeRow? RowOf(Selected target) => Endpoints.Concat(Links).Concat(Scenarios).FirstOrDefault(row => row.Target == target);

    /// <summary>Counts on from a name: "ETCH-01" is followed by "ETCH-02", and "Lot Start" by "Lot Start 2".</summary>
    private static string NextName(string name, Func<string, bool> isTaken)
    {
        var digits = name.Length - name.TrimEnd("0123456789".ToCharArray()).Length;
        var (words, number) = digits is > 0 and < 9 ? (name[..^digits], int.Parse(name[^digits..], CultureInfo.InvariantCulture)) : ($"{name} ", 1);

        // The longest name that a project takes still has to have room for the number.
        words = words.Length > MostLetters ? words[..MostLetters] : words;

        while (true)
        {
            var next = words + (++number).ToString(new string('0', Math.Max(1, digits is > 0 and < 9 ? digits : 1)), CultureInfo.InvariantCulture);

            if (!isTaken(next))
            {
                return next;
            }
        }
    }

    /// <summary>Adds a machine, and a link from the host to it, because one without the other does nothing.</summary>
    [RelayCommand]
    private void AddMachine() => AddMachineAt(null);

    /// <summary>Adds a machine at a place on the floor.</summary>
    /// <param name="at">The place, or null for one where nobody stands.</param>
    public void AddMachineAt(FloorPoint? at)
    {
        if (_desk.Project is not { } project)
        {
            return;
        }

        List<ProjectEdit> edits = [];
        var host = project.Endpoints.Find(endpoint => endpoint.Role == EndpointRole.Host);

        if (host is null)
        {
            host = new Endpoint { Id = NextEndpoint(project, "mes"), Name = "MES", Role = EndpointRole.Host, Placement = new Placement(-6, 0) };
            edits.Add(new AddEndpoint(host));
        }

        var number = project.Endpoints.Count(endpoint => endpoint.Role == EndpointRole.Equipment) + 1;
        var machine = NewMachine(project, number);
        machine = at is { } place ? machine with { Placement = FloorPlan.Rounded(place.X, place.Z, machine.Placement.Rotation) } : machine;
        edits.Add(new AddEndpoint(machine));
        edits.Add(new AddLink(LinkOf(project, host, machine)));

        if (_desk.Apply("edit.add-machine", [.. edits]))
        {
            _selection.Select(new SelectedEndpoint(machine.Id));
        }
    }

    [RelayCommand]
    private void AddScenario()
    {
        if (_desk.Project is not { } project)
        {
            return;
        }

        var number = project.Scenarios.Count + 1;
        var id = ProjectDesk.NextId<Scenario>("scenario", id => project.FindScenario(id) is not null);
        var start = new Node { Id = new Id<Node>("start"), Type = "flow.start" };

        if (_desk.Apply("edit.add-scenario", new AddScenario(id, _texts.Fill("project.new-scenario", ("number", $"{number}"))), new AddNode(id, start)))
        {
            _graph.Show(id);
            _selection.Select(new SelectedScenario(id));
        }
    }

    /// <summary>Makes a machine that somebody can try at once: an event, a command and an alarm of its own.</summary>
    private Endpoint NewMachine(SimulationProject project, int number)
    {
        var name = _texts.Fill("project.new-machine", ("number", $"{number:00}"));

        return new Endpoint
        {
            Id = NextEndpoint(project, name),
            Name = name,
            Role = EndpointRole.Equipment,
            Placement = FloorPlan.FreePlace(project),
            Definition = new Domain.Equipment.EquipmentDefinition
            {
                Model = "MODEL",
                Revision = "1.0",
                Variables = [new() { Id = 2001, Name = "LotId", Kind = Domain.Equipment.VariableKind.Data, Format = Domain.Equipment.ItemFormat.Ascii }],
                Events = [new() { Id = 101, Name = "ProcessStart", Variables = [2001] }, new() { Id = 102, Name = "ProcessEnd", Variables = [2001] }],
                Alarms = [new() { Id = 1, Text = "Door open" }],
                Commands = [new() { Name = "START", Parameters = [new() { Name = "LOTID", Format = Domain.Equipment.ItemFormat.Ascii }] }, new() { Name = "STOP" }],
            },
        };
    }

    private static Id<Endpoint> NextEndpoint(SimulationProject project, string name)
        => ProjectDesk.NextId<Endpoint>(name, id => project.FindEndpoint(id) is not null);

    private static Link LinkOf(SimulationProject project, Endpoint host, Endpoint machine) => new()
    {
        Id = ProjectDesk.NextId<Link>($"{host.Id}-{machine.Id}", id => project.FindLink(id) is not null),
        Host = new LinkEnd { Endpoint = host.Id, DeviceId = 1, Mode = ConnectionMode.Active },
        Equipment = new LinkEnd { Endpoint = machine.Id, DeviceId = 1, Mode = ConnectionMode.Passive },
        Delay = TimeSpan.FromMilliseconds(20),
    };

    private void OnDeskChanged(object? sender, EventArgs e) => Refresh();

    private void OnSelectionChanged(object? sender, EventArgs e) => ShowSelection();

    private void OnGraphChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ScenarioGraphViewModel.Scenario))
        {
            ShowSelection();
        }
    }

    private void Refresh()
    {
        var project = _desk.Project;

        Match(Endpoints, project?.Endpoints.Select(endpoint => (new TreeRow(new SelectedEndpoint(endpoint.Id)) { IsHost = endpoint.Role == EndpointRole.Host, Named = name => Name(endpoint.Id, name) }, endpoint.Name)));
        Match(Links, project?.Links.Select(link => (new TreeRow(new SelectedLink(link.Id)), $"{NameOf(link.Host)} – {NameOf(link.Equipment)}")));
        Match(Scenarios, project?.Scenarios.Select(scenario => (new TreeRow(new SelectedScenario(scenario.Id)) { Named = name => _desk.Apply("edit.rename", new RenameScenario(scenario.Id, name)) }, scenario.Name)));
        ShowSelection();

        string NameOf(LinkEnd end) => project!.FindEndpoint(end.Endpoint)?.Name ?? end.Endpoint.Value;
    }

    private void Name(Id<Endpoint> id, string name)
    {
        if (_desk.Project?.FindEndpoint(id) is { } endpoint)
        {
            _desk.Apply("edit.rename", new ChangeEndpoint(endpoint with { Name = name }));
        }
    }

    private static void Match(ObservableCollection<TreeRow> shown, IEnumerable<(TreeRow Row, string Name)>? wanted)
    {
        var place = 0;

        foreach (var (row, name) in wanted ?? [])
        {
            if (place == shown.Count || shown[place].Target != row.Target)
            {
                var at = shown.TakeWhile(existing => existing.Target != row.Target).Count();

                if (at == shown.Count)
                {
                    shown.Insert(place, row);
                }
                else
                {
                    shown.Move(at, place);
                }
            }

            shown[place++].Name = name;
        }

        while (shown.Count > place)
        {
            shown.RemoveAt(shown.Count - 1);
        }
    }

    private void ShowSelection()
    {
        var reach = SelectionReach.Of(_selection.Current, _desk.Project);

        foreach (var row in Endpoints.Concat(Links).Concat(Scenarios))
        {
            row.IsSelected = row.Target == _selection.Current;
            row.IsAbout = !row.IsSelected && row.Target switch
            {
                SelectedEndpoint endpoint => reach.Endpoints.Contains(endpoint.Endpoint),
                SelectedLink link => reach.Link == link.Link,
                _ => false,
            };
            row.IsShown = row.Target is SelectedScenario scenario && scenario.Scenario == _graph.Scenario?.Id;
        }
    }

    private void OnRunStarted(object? sender, EventArgs e)
    {
        foreach (var link in Links)
        {
            link.State = LinkState.NotConnected;
        }
    }

    private void OnTraceArrived(object? sender, TraceArrivedEventArgs e)
    {
        // The end that the host has says how far the link is; the other one follows a frame later.
        foreach (var change in e.Events.OfType<LinkChanged>().Where(change => change.End == EndpointRole.Host))
        {
            if (Links.FirstOrDefault(link => link.Target == new SelectedLink(change.Link)) is { } row)
            {
                row.State = change.State;
            }
        }
    }
}
