// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Editing;
using Barbatos.SecsGemStudio.Presentation.Production;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Presentation.Texts;
using Barbatos.SecsGemStudio.Simulation;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Floor;

/// <summary>What is under the pointer.</summary>
public enum FloorTarget
{
    /// <summary>The floor.</summary>
    Nothing,

    /// <summary>A host or a machine.</summary>
    Station,

    /// <summary>A link.</summary>
    Link,

    /// <summary>A message on its way.</summary>
    Message,

    /// <summary>A lot that stands beside a machine, or is on its way to one.</summary>
    Lot,
}

/// <summary>The factory from above: who stands where, how they are, and the messages between them.</summary>
/// <remarks>
/// It knows no window. A view asks it to <see cref="Advance"/> before each picture while <see cref="IsMoving"/>, and
/// draws what is here then.
/// </remarks>
public sealed partial class FloorViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan Flight = TimeSpan.FromMilliseconds(250);

    // Names stand over the machines, the buttons beside them, and what the colours mean below.
    private static readonly Margin Edge = new(30, 52, 36);

    // A window that was away for a while goes on where it was, and does not jump.
    private static readonly TimeSpan LongestPicture = TimeSpan.FromMilliseconds(100);

    private readonly ProjectDesk _desk;
    private readonly ISelection _selection;
    private readonly RunFeed _feed;
    private readonly FollowedLot _followed;
    private readonly IStudioTexts _texts;
    private readonly PacketPlayer _player = new();
    private readonly Dictionary<Id<Endpoint>, MachineState> _machines = [];
    private readonly Dictionary<Id<Endpoint>, HashSet<ulong>> _alarms = [];
    private readonly Dictionary<Id<Endpoint>, Id<Link>> _linkOf = [];
    private readonly Dictionary<Id<Link>, RouteViewModel> _routes = [];
    private readonly Queue<TraceEvent> _replay = [];
    private readonly List<Strike> _strikes = [];

    private (CameraPlace From, CameraPlace To, TimeSpan Flown)? _flight;
    private readonly Workplaces _work;
    private StationViewModel? _held;
    private Guid? _project;
    private bool _isToShowAll = true;
    private bool _isOver;

    /// <summary>Makes it.</summary>
    public FloorViewModel(ProjectDesk desk, ISelection selection, RunFeed feed, FollowedLot followed, IStudioTexts texts, NodeCatalog catalog)
    {
        (_desk, _selection, _feed, _followed, _texts, _work) = (desk, selection, feed, followed, texts, new Workplaces(catalog));
        _followed.Changed += OnFollowedChanged;
        _desk.Changed += OnDeskChanged;
        _selection.Changed += OnSelectionChanged;
        _feed.Started += OnRunStarted;
        _feed.Arrived += OnTraceArrived;
        _feed.Ticked += OnTicked;
        _texts.Changed += OnLanguageChanged;
        Refresh();
    }

    /// <summary>Occurs when somebody stands somewhere else, or a link goes another way.</summary>
    public event EventHandler? PlanChanged;

    /// <summary>Occurs when the camera is somewhere else.</summary>
    public event EventHandler? CameraMoved;

    /// <summary>Gets the hosts and the machines.</summary>
    public ObservableCollection<StationViewModel> Stations { get; } = [];

    /// <summary>Gets the links.</summary>
    public ObservableCollection<RouteViewModel> Routes { get; } = [];

    /// <summary>Gets the messages that are on their way.</summary>
    public IReadOnlyList<Packet> Packets => _player.Packets;

    /// <summary>Gets what has just gone wrong on purpose.</summary>
    public IReadOnlyList<Strike> Strikes => _strikes;

    /// <summary>Gets the camera.</summary>
    public TopDownCamera Camera { get; } = new();

    /// <summary>Gets how far the two machines of a row are apart that stand closest. What is written over them has as much room.</summary>
    public double Between { get; private set; } = double.PositiveInfinity;

    /// <summary>Gets a value indicating whether the next picture is another one.</summary>
    [ObservableProperty]
    public partial bool IsMoving { get; private set; }

    /// <summary>Gets or sets a value indicating whether the camera goes to where a message begins.</summary>
    [ObservableProperty]
    public partial bool IsFollowing { get; set; }

    /// <summary>Gets a value indicating whether there is a run to look at again.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReplayCommand))]
    public partial bool CanReplay { get; private set; }

    /// <summary>Gets or sets how many messages are drawn at once at the most. A slow computer takes fewer.</summary>
    public int MostPackets
    {
        get => _player.Most;
        set => _player.Most = value;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _desk.Changed -= OnDeskChanged;
        _selection.Changed -= OnSelectionChanged;
        _feed.Started -= OnRunStarted;
        _feed.Arrived -= OnTraceArrived;
        _feed.Ticked -= OnTicked;
        _texts.Changed -= OnLanguageChanged;
        _followed.Changed -= OnFollowedChanged;
    }

    /// <summary>Says how large the picture is.</summary>
    public void Resize(double width, double height)
    {
        if (width <= 0 || height <= 0)
        {
            return;
        }

        (Camera.Width, Camera.Height) = (width, height);

        // Until somebody has moved it, the camera shows all there is in whatever room it has.
        if (_isToShowAll)
        {
            GoToAll();
        }

        CameraMoved?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Lets the time of a picture pass.</summary>
    public void Advance(TimeSpan by)
    {
        by = by > LongestPicture ? LongestPicture : by;

        if (_flight is var (from, to, flown))
        {
            flown += by;
            var part = Math.Min(1, flown / Flight);
            var eased = 1 - Math.Pow(1 - part, 3);
            Camera.Go(new(Between(from.X, to.X), Between(from.Z, to.Z), Between(from.Distance, to.Distance)));
            _flight = part < 1 ? (from, to, flown) : null;
            CameraMoved?.Invoke(this, EventArgs.Empty);

            double Between(double one, double other) => one + ((other - one) * eased);
        }

        // A run that is looked at again keeps its order over all links: the next thing comes when nothing waits.
        while (_replay.Count > 0 && !_player.IsBehind)
        {
            Take(_replay.Dequeue());
        }

        var before = _player.Packets.Count == 0 ? null : _player.Packets[^1];
        _player.Advance(by, Show);
        MoveLateWork(by);
        _strikes.ForEach(strike => strike.Age += by);
        _strikes.RemoveAll(strike => strike.Age > Strike.Shown);

        MoveLots();

        if (IsFollowing && _player.Packets is [.., var last] && last != before)
        {
            Follow(last);
        }

        IsMoving = IsAnythingMoving;
    }

    private bool IsAnythingMoving => _player.IsMoving || _strikes.Count > 0 || _replay.Count > 0 || _flight is not null || _late.Count > 0 || IsAnyLotMoving;

    /// <summary>Gives the place on the floor where something went wrong, or null if its link is not in the project any more.</summary>
    public FloorPoint? PlaceOf(Strike strike) => _routes.GetValueOrDefault(strike.Happened.Link)?.Way.At(strike.Place);

    /// <summary>Says what went wrong, and with which message.</summary>
    public string TextOf(Strike strike) => string.Join(" · ", new[] { strike.Happened.Name, _texts[$"floor.fault.{strike.Happened.Fault}"] }.Where(text => text.Length > 0));

    /// <summary>Gives the place of a message on the floor, or null if its link is not in the project any more.</summary>
    public FloorPoint? PlaceOf(Packet packet) => _routes.GetValueOrDefault(packet.First.Link)?.Way.At(packet.Place);

    /// <summary>Gets the place on the floor that somebody has clicked on last with the button on the right, for what goes there.</summary>
    public FloorPoint? Spot { get; private set; }

    /// <summary>Selects what is at a point of the screen, for a menu that is about it, and remembers where that is.</summary>
    public void PickAt(ScreenPoint at)
    {
        Spot = Camera.FloorAt(at);
        PickedLot = LotAt(at)?.Lot;
        SelectAt(at);
    }

    /// <summary>Selects what is at a point of the screen, or nothing.</summary>
    /// <returns>The host or the machine, if it is one.</returns>
    public StationViewModel? SelectAt(ScreenPoint at)
    {
        var (packet, station, route) = Find(at);

        // A lot is no part of the project. To take one is to follow it, and what is selected stays.
        if (packet is null && LotAt(at) is { } lot)
        {
            _followed.Lot = lot.Lot;
            return null;
        }

        if (packet is { First: var frame })
        {
            _selection.Select(new SelectedEvent(frame.Sequence, frame.Node?.Scenario, frame.Node?.Node, frame.Link));
        }
        else
        {
            _selection.Select(station is not null ? new SelectedEndpoint(station.Id) : route is not null ? new SelectedLink(route.Id) : null);
        }

        return station;
    }

    /// <summary>Marks what is under the pointer, so that somebody sees what a click would take.</summary>
    /// <param name="at">The pointer, or null if it is somewhere else.</param>
    public FloorTarget PointAt(ScreenPoint? at)
    {
        var (packet, station, route) = at is { } point ? Find(point) : default;
        var isLot = packet is null && at is { } over && LotAt(over) is not null;

        if (isLot)
        {
            (station, route) = (null, null);
        }

        foreach (var one in Stations)
        {
            one.IsPointedAt = one == station;
        }

        foreach (var one in Routes)
        {
            one.IsPointedAt = one == route;
        }

        return packet is not null ? FloorTarget.Message : isLot ? FloorTarget.Lot : station is not null ? FloorTarget.Station : route is not null ? FloorTarget.Link : FloorTarget.Nothing;
    }

    /// <summary>Finds what is at a point of the screen. It is one of the three, or nothing.</summary>
    private (Packet? Packet, StationViewModel? Station, RouteViewModel? Route) Find(ScreenPoint at)
    {
        const double Near = 14;

        // A message is small and on top of its link. It has the first say.
        var packet = Packets
            .Select(packet => (Packet: packet, Place: PlaceOf(packet)))
            .Where(one => one.Place is not null)
            .Select(one => (one.Packet, Away: Away(Camera.Project(one.Place!.Value.X, 0.3, one.Place.Value.Z), at)))
            .Where(one => one.Away <= Near)
            .OrderBy(one => one.Away)
            .Select(one => one.Packet)
            .FirstOrDefault();

        if (packet is not null)
        {
            return (packet, null, null);
        }

        if (StationAt(at) is { } station)
        {
            return (null, station, null);
        }

        var floor = Camera.FloorAt(at);
        var metres = Near * Camera.Place.Distance / (Camera.Width / 2) * Math.Tan(TopDownCamera.FieldOfView / 2 * Math.PI / 180) / 2;
        var route = Routes.Select(route => (Route: route, Away: route.Way.DistanceTo(floor))).Where(one => one.Away <= metres).OrderBy(one => one.Away).FirstOrDefault().Route;
        return (null, null, route);
    }

    /// <summary>Finds who is at a point of the screen.</summary>
    public StationViewModel? StationAt(ScreenPoint at)
    {
        var sight = Camera.Through(at);

        return Stations
            .Select(station => (Station: station, Away: TopDownCamera.DistanceTo(sight, station.Area, FloorPlan.Height)))
            .Where(one => one.Away is not null)
            .OrderBy(one => one.Away)
            .Select(one => one.Station)
            .FirstOrDefault();
    }

    /// <summary>Holds somebody over another place. It is no change of the project before <see cref="Drop"/>.</summary>
    public void Hold(StationViewModel station, FloorPoint at)
    {
        ArgumentNullException.ThrowIfNull(station);
        _held = station;
        var place = FloorPlan.Rounded(at.X, at.Z, station.Model.Placement.Rotation);

        if (place != station.Placement)
        {
            station.Placement = place;
            FindWays();
        }
    }

    /// <summary>Lets go of whom is held.</summary>
    /// <param name="stays">Whether they stay there, or go back.</param>
    public void Drop(bool stays = true)
    {
        if (_held is not { } held)
        {
            return;
        }

        _held = null;

        if (!stays || held.Placement == held.Model.Placement || !_desk.Apply("edit.place", new ChangeEndpoint(held.Model with { Placement = held.Placement })))
        {
            held.Placement = held.Model.Placement;
            FindWays();
        }
    }

    /// <summary>Moves the floor along with the pointer.</summary>
    public void Pan(double right, double down) => Move(() => Camera.Pan(right, down));

    /// <summary>Comes nearer or goes away.</summary>
    public void Zoom(double notches, ScreenPoint at) => Move(() => Camera.Zoom(notches, at));

    /// <summary>Looks at the floor from more above, or from more in front.</summary>
    public void Tilt(double degrees) => Move(() => Camera.Tilt += degrees);

    /// <summary>Goes to somebody.</summary>
    public void FlyTo(Id<Endpoint> endpoint)
    {
        if (Stations.FirstOrDefault(station => station.Id == endpoint) is { } station)
        {
            FlyTo(station);
        }
    }

    /// <summary>Goes to somebody.</summary>
    public void FlyTo(StationViewModel station)
    {
        ArgumentNullException.ThrowIfNull(station);
        Fly(Camera.PlaceFor(station.Area.Grown(1), FloorPlan.Height, Edge));
    }

    /// <summary>Shows everybody.</summary>
    [RelayCommand]
    private void ShowAll()
    {
        _isToShowAll = true;
        Fly(PlaceForAll(), isAll: true);
    }

    /// <summary>Goes to what is selected, or shows everybody if that is nothing on the floor.</summary>
    [RelayCommand]
    private void ShowSelected()
    {
        var areas = Stations.Where(station => station.IsSelected).Select(station => station.Area.Grown(1))
            .Concat(Routes.Where(route => route.IsSelected).Select(route => route.Way.Area.Grown(1)))
            .ToList();

        if (areas.Count == 0)
        {
            ShowAll();
        }
        else
        {
            Fly(Camera.PlaceFor(areas.Aggregate((one, other) => one.With(other)), FloorPlan.Height, Edge));
        }
    }

    /// <summary>Puts everybody in rows.</summary>
    [RelayCommand]
    private void Arrange()
    {
        if (_desk.Project is { } project && FloorPlan.Arrange(project) is { Count: > 0 } moved && _desk.Apply("edit.arrange", [.. moved.Select(endpoint => new ChangeEndpoint(endpoint))]))
        {
            ShowAll();
        }
    }

    /// <summary>Plays the run again from its beginning, with every message by itself.</summary>
    [RelayCommand(CanExecute = nameof(CanReplay))]
    private void Replay()
    {
        Forget();

        foreach (var happened in _feed.Run?.Trace.Read() ?? [])
        {
            _replay.Enqueue(happened);
        }

        _player.TakesItsTime = true;
        IsMoving = _replay.Count > 0;
    }

    private static double Away(ScreenPoint one, ScreenPoint other)
        => Math.Sqrt(((one.X - other.X) * (one.X - other.X)) + ((one.Y - other.Y) * (one.Y - other.Y)));

    private void Move(Action move)
    {
        (_flight, _isToShowAll) = (null, false);
        move();
        CameraMoved?.Invoke(this, EventArgs.Empty);
    }

    private void Fly(CameraPlace to, bool isAll = false)
    {
        _isToShowAll = isAll;
        _flight = (Camera.Place, to, TimeSpan.Zero);
        IsMoving = true;
    }

    private void Follow(Packet packet)
    {
        if (_routes.GetValueOrDefault(packet.First.Link) is { } route && !Camera.Sees(route.Way.Area))
        {
            Fly(Camera.PlaceFor(route.Way.Area.Grown(1), FloorPlan.Height, Edge));
        }
    }

    private CameraPlace PlaceForAll()
        => Camera.PlaceFor((_desk.Project is { } project ? FloorPlan.AreaOf(project) : FloorArea.Around(default, 10, 8)).Grown(0.5), FloorPlan.Height, Edge);

    private void GoToAll()
    {
        _flight = null;
        Camera.Go(PlaceForAll());
    }

    private void OnDeskChanged(object? sender, EventArgs e) => Refresh();

    private void OnSelectionChanged(object? sender, EventArgs e) => ShowSelection();

    private void OnLanguageChanged(object? sender, EventArgs e) => ShowLamps();

    private void Refresh()
    {
        var project = _desk.Project;
        var isAnother = project?.Id != _project;
        _project = project?.Id;
        _held = null;
        Between = project is null ? double.PositiveInfinity : FloorPlan.Between(project);

        if (isAnother)
        {
            Stations.Clear();
            Routes.Clear();
            _routes.Clear();
            Forget();
            CanReplay = false;
        }

        foreach (var gone in Stations.Where(station => project?.FindEndpoint(station.Id) is null).ToList())
        {
            Stations.Remove(gone);
        }

        _linkOf.Clear();

        foreach (var link in project?.Links ?? [])
        {
            _linkOf[link.Equipment.Endpoint] = link.Id;
        }

        foreach (var endpoint in project?.Endpoints ?? [])
        {
            if (Stations.FirstOrDefault(station => station.Id == endpoint.Id) is { } station)
            {
                (station.Model, station.Placement, station.Name) = (endpoint, endpoint.Placement, endpoint.Name);
            }
            else
            {
                Stations.Add(new StationViewModel(endpoint));
            }
        }

        FindWays();
        ShowLamps();
        ShowSelection();

        if (isAnother || _isToShowAll)
        {
            _isToShowAll = true;
            GoToAll();
            CameraMoved?.Invoke(this, EventArgs.Empty);
        }
    }

    private void FindWays()
    {
        if (_desk.Project is { } project)
        {
            // Whoever is held over another place has their links there as well.
            var shown = _held is { } held
                ? project with { Endpoints = [.. project.Endpoints.Select(endpoint => endpoint.Id == held.Id ? endpoint with { Placement = held.Placement } : endpoint)] }
                : project;
            var ways = FloorPlan.Routes(shown);

            foreach (var gone in Routes.Where(route => !ways.ContainsKey(route.Id)).ToList())
            {
                Routes.Remove(gone);
                _routes.Remove(gone.Id);
            }

            foreach (var link in project.Links.Where(link => ways.ContainsKey(link.Id)))
            {
                if (_routes.GetValueOrDefault(link.Id) is { } route)
                {
                    (route.Model, route.Way) = (link, ways[link.Id]);
                }
                else
                {
                    Routes.Add(_routes[link.Id] = new RouteViewModel(link, ways[link.Id]));
                }
            }
        }

        PlanChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ShowSelection()
    {
        var reach = SelectionReach.Of(_selection.Current, _desk.Project);

        foreach (var station in Stations)
        {
            station.IsSelected = reach.Endpoints.Contains(station.Id);
        }

        foreach (var route in Routes)
        {
            route.IsSelected = route.Id == reach.Link;
        }
    }

    /// <summary>Shows the floor as it is before anything has run.</summary>
    private void Forget()
    {
        _strikes.Clear();
        _player.Clear();
        _player.TakesItsTime = false;
        _replay.Clear();
        _machines.Clear();
        _alarms.Clear();
        _isOver = false;

        foreach (var route in Routes)
        {
            route.Look = RouteLook.Open;
        }

        ShowLamps();
    }

    private void OnRunStarted(object? sender, EventArgs e)
    {
        Forget();
        ForgetWork();
        ForgetLots();

        OnPropertyChanged(nameof(IsLine));

        // A shift of a line would take as long again.
        CanReplay = !IsLine;
        _player.Patience = IsLine ? LongestWait : null;
    }

    private void OnTraceArrived(object? sender, TraceArrivedEventArgs e)
    {
        // Who looks at the run again has all of it already, up to where it was then.
        foreach (var happened in e.Events)
        {
            if (_player.TakesItsTime)
            {
                _replay.Enqueue(happened);
            }
            else
            {
                Take(happened);
            }
        }

        // While nobody looks at the floor no message arrives on it.
        if (!_player.TakesItsTime)
        {
            _player.Shorten(MostBehind, Show);
        }

        if (e.Events[^1] is RunEnded end)
        {
            Show(end);
            LookAtLine();
        }

        IsMoving = IsAnythingMoving;
    }

    private void OnTicked(object? sender, EventArgs e)
    {
        if (IsLine)
        {
            LookAtLine();
        }
        else if (!_work.IsIdle)
        {
            ShowWork();
        }
    }

    private void Take(TraceEvent happened)
    {
        var link = happened switch
        {
            FrameSent frame => frame.Link,
            FaultHappened fault => fault.Link,

            // The end that the host has says how far the link is. The other one follows a frame later.
            LinkChanged { End: EndpointRole.Host } change => change.Link,
            MachineChanged change when _linkOf.TryGetValue(change.Machine, out var own) => own,
            AlarmChanged change when _linkOf.TryGetValue(change.Machine, out var own) => own,

            // A machine begins with what it was told to do when it has been told. A line says by itself what its machines do.
            NodeWaiting or NodeFinished when !IsLine && _feed.Run is { Request.Project: var project } && happened.Node is { } node
                && _work.WhoWorksAt(node, project) is { } worker && _linkOf.TryGetValue(worker, out var own) => own,
            _ => (Id<Link>?)null,
        };

        if (link is { } lane)
        {
            _player.Add(lane, happened);
        }
    }

    private void Show(TraceEvent happened)
    {
        switch (happened)
        {
            case NodeWaiting or NodeFinished or RunEnded:
                NoteWork(happened);
                _isOver |= happened is RunEnded;
                return;

            case LinkChanged change when _routes.GetValueOrDefault(change.Link) is { } route:
                route.Look = RouteViewModel.After(route.Look, change.State);
                break;

            case MachineChanged change:
                _machines[change.Machine] = change.State;
                break;

            case FaultHappened fault:
                _strikes.Add(new Strike(fault));
                break;

            case AlarmChanged { IsSet: true } change:
                (_alarms.TryGetValue(change.Machine, out var set) ? set : _alarms[change.Machine] = []).Add(change.Alarm);
                break;

            case AlarmChanged change:
                _alarms.GetValueOrDefault(change.Machine)?.Remove(change.Alarm);
                break;
        }

        ShowLamps();
    }

    private void ShowLamps()
    {
        foreach (var station in Stations)
        {
            if (station.IsHost)
            {
                var own = Routes.Where(route => route.Model.Host.Endpoint == station.Id).ToList();
                var ready = own.Count(route => route.Look == RouteLook.Selected);
                station.Lamp = ready == 0 ? LampState.Off : ready < own.Count ? LampState.Waiting : LampState.Ready;
                station.LampText = own.Count == 0 ? string.Empty : _texts.Fill("floor.links", ("ready", $"{ready}"), ("all", $"{own.Count}"));

                if (station.IsOutside)
                {
                    station.LampText = string.Join(" · ", new[] { _texts["floor.outside-host"], station.LampText }.Where(text => text.Length > 0));
                }

                continue;
            }

            var look = Routes.FirstOrDefault(route => route.Model.Equipment.Endpoint == station.Id)?.Look;
            station.Lamp = _alarms.GetValueOrDefault(station.Id)?.Count > 0 ? LampState.Alarm
                : look is not (RouteLook.Connected or RouteLook.Selected) ? LampState.Off
                : _machines.GetValueOrDefault(station.Id) switch
                {
                    MachineState.Offline => LampState.Offline,
                    MachineState.OnlineLocal => LampState.Local,
                    MachineState.OnlineRemote => LampState.Ready,
                    _ => LampState.Waiting,
                };
            station.LampText = _texts[$"floor.lamp.{station.Lamp}"];

            // Of a real machine nobody here knows more than whether it is there. What it thinks is its own.
            if (station.IsOutside)
            {
                station.Lamp = look switch { RouteLook.Selected => LampState.Ready, RouteLook.Connected => LampState.Waiting, _ => LampState.Off };
                station.LampText = _texts[$"floor.outside.{station.Lamp}"];
            }
        }
    }
}
