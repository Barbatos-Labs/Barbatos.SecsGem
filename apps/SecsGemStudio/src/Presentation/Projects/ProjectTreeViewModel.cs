// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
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
public sealed partial class TreeRow(Selected target) : ObservableObject, IDraggable
{
    /// <inheritdoc/>
    public Dragged? Dragged => target switch
    {
        SelectedScenario scenario => new DraggedScenario(Name, scenario.Scenario),
        SelectedEndpoint endpoint => new DraggedMachine(Name, endpoint.Endpoint),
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
}

/// <summary>What there is in the project.</summary>
public sealed partial class ProjectTreeViewModel : ObservableObject, IDisposable
{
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

    /// <summary>Adds a machine, and a link from the host to it, because one without the other does nothing.</summary>
    [RelayCommand]
    private void AddMachine()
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

        Match(Endpoints, project?.Endpoints.Select(endpoint => (new TreeRow(new SelectedEndpoint(endpoint.Id)) { IsHost = endpoint.Role == EndpointRole.Host }, endpoint.Name)));
        Match(Links, project?.Links.Select(link => (new TreeRow(new SelectedLink(link.Id)), $"{NameOf(link.Host)} – {NameOf(link.Equipment)}")));
        Match(Scenarios, project?.Scenarios.Select(scenario => (new TreeRow(new SelectedScenario(scenario.Id)), scenario.Name)));
        ShowSelection();

        string NameOf(LinkEnd end) => project!.FindEndpoint(end.Endpoint)?.Name ?? end.Endpoint.Value;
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
