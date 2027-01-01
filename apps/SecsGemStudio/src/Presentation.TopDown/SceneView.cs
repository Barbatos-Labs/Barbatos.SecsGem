// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using Barbatos.SecsGemStudio.Presentation.Floor;

namespace Barbatos.SecsGemStudio.Presentation.TopDown;

/// <summary>The factory from above.</summary>
/// <remarks>
/// It draws what a <see cref="FloorViewModel"/> has, and gives it the mouse and the keys. It works only while something
/// moves. What is there to keep it light is in the design, in the chapter on its budget: one viewport, no hit test of the
/// 3D engine, shapes and paints that are shared and frozen, and messages that are used again.
/// </remarks>
public sealed class SceneView : Grid
{
    // More names than this at once are nothing that anybody can read.
    private const int MostNames = 24;
    private const int MostPacketsWithoutGraphicsCard = 32;

    // Before that far a hand that clicks has not moved.
    private const double Trembling = 4;

    private readonly Viewport3D _viewport = new() { ClipToBounds = false, IsHitTestVisible = false };
    private readonly PerspectiveCamera _camera = new() { FieldOfView = TopDownCamera.FieldOfView, UpDirection = new Vector3D(0, 1, 0) };
    private readonly Canvas _labels = new() { IsHitTestVisible = false };
    private readonly Model3DGroup _stationModels = new();
    private readonly Model3DGroup _packetModels = new();
    private readonly GeometryModel3D _floor = new() { Material = Paints.Floor };
    private readonly GeometryModel3D _grid = new() { Material = Paints.Grid };
    private readonly GeometryModel3D _chosen = new() { Material = Paints.Chosen };
    private readonly GeometryModel3D _pointed = new() { Material = Paints.Pointed };
    private readonly Dictionary<RouteLook, GeometryModel3D> _routes = Enum.GetValues<RouteLook>().ToDictionary(look => look, look => new GeometryModel3D { Material = Paints.Of(look) });
    private readonly Dictionary<StationViewModel, StationDrawing> _stations = [];
    private readonly List<PacketDrawing> _packets = [];
    private readonly List<StrikeDrawing> _strikes = [];
    private readonly LotDrawing _lots = new();

    private FloorViewModel? _model;
    private FloorArea _floorArea;
    private bool _isDrawing;
    private bool _isToRefresh;
    private TimeSpan? _last;
    private Drag? _drag;

    /// <summary>Makes it.</summary>
    public SceneView()
    {
        ClipToBounds = true;
        Focusable = true;
        FocusVisualStyle = null;
        _viewport.Camera = _camera;
        _viewport.Children.Add(new ModelVisual3D
        {
            Content = new Model3DGroup
            {
                Children =
                [
                    new AmbientLight(Color.FromRgb(120, 120, 126)),
                    new DirectionalLight(Color.FromRgb(170, 170, 166), new Vector3D(-0.4, -1, -0.5)),
                    _floor, _grid, _pointed, _chosen, .. _routes.Values, _stationModels, _lots.Model, _packetModels,
                ],
            },
        });
        Children.Add(_viewport);
        Children.Add(_labels);
        _labels.Children.Add(_lots.Label);

        DataContextChanged += OnDataContextChanged;
        SizeChanged += (_, e) => _model?.Resize(e.NewSize.Width, e.NewSize.Height);
        IsVisibleChanged += (_, _) => Watch();
        Loaded += (_, _) => Watch();
        Unloaded += (_, _) => Watch();
    }

    /// <summary>Gets how many pictures it has drawn while something moved.</summary>
    public long Pictures { get; private set; }

    /// <inheritdoc/>
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        _model?.Zoom(e.Delta / 120.0, At(e));
        e.Handled = true;
    }

    /// <inheritdoc/>
    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        Focus();

        if (_model is not { } model || _drag is not null)
        {
            return;
        }

        var at = At(e);

        switch (e.ChangedButton)
        {
            case MouseButton.Left when model.SelectAt(at) is { } station:
                if (e.ClickCount == 2)
                {
                    model.FlyTo(station);
                }
                else
                {
                    var (middle, under) = (station.Area.Centre, model.Camera.FloorAt(at));
                    Begin(new Drag(DragKind.Station, at) { Station = station, Beside = new(middle.X - under.X, middle.Z - under.Z) });
                }

                break;

            // Who has no middle button takes hold of the floor itself.
            case MouseButton.Left or MouseButton.Middle:
                Begin(new Drag(DragKind.Floor, at));
                break;

            case MouseButton.Right:
                Begin(new Drag(DragKind.Tilt, at));
                break;
        }

        e.Handled = true;
    }

    /// <inheritdoc/>
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        if (_model is not { } model)
        {
            return;
        }

        var at = At(e);

        if (_drag is not { } drag)
        {
            Point(at);
            return;
        }

        drag.IsUnderWay |= Math.Abs(at.X - drag.Last.X) + Math.Abs(at.Y - drag.Last.Y) > Trembling;

        if (!drag.IsUnderWay)
        {
            return;
        }

        ShowHand(drag.Kind switch { DragKind.Station => Cursors.SizeAll, DragKind.Tilt => Cursors.SizeNS, _ => Hand("Look.Grabbing", Cursors.SizeAll) });

        switch (drag.Kind)
        {
            case DragKind.Station:
                var under = model.Camera.FloorAt(at);
                model.Hold(drag.Station!, new(under.X + drag.Beside.X, under.Z + drag.Beside.Z));
                break;

            case DragKind.Floor:
                model.Pan(at.X - drag.Last.X, at.Y - drag.Last.Y);
                break;

            case DragKind.Tilt:
                model.Tilt((at.Y - drag.Last.Y) * 0.25);
                break;
        }

        drag.Last = at;
    }

    /// <inheritdoc/>
    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        if (_drag is { } drag)
        {
            End(stays: true);
            Point(At(e));

            // Whoever has turned the floor wants no menu afterwards, and it comes only if nobody has taken this.
            if (drag is { Kind: DragKind.Tilt, IsUnderWay: true })
            {
                e.Handled = true;
            }
            else if (drag.Kind == DragKind.Tilt)
            {
                _model?.PickAt(At(e));
            }
        }
    }

    /// <inheritdoc/>
    protected override void OnMouseLeave(MouseEventArgs e)
    {
        if (_drag is null)
        {
            Point(null);
        }
    }

    /// <inheritdoc/>
    protected override void OnLostMouseCapture(MouseEventArgs e) => End(stays: false);

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        if (_model is not { } model || Keyboard.Modifiers != ModifierKeys.None)
        {
            return;
        }

        const double Push = 60;
        var middle = new ScreenPoint(ActualWidth / 2, ActualHeight / 2);
        e.Handled = true;

        switch (e.Key)
        {
            case Key.Home:
                model.ShowAllCommand.Execute(null);
                break;
            case Key.F:
                model.ShowSelectedCommand.Execute(null);
                break;
            case Key.Left:
                model.Pan(Push, 0);
                break;
            case Key.Right:
                model.Pan(-Push, 0);
                break;
            case Key.Up:
                model.Pan(0, Push);
                break;
            case Key.Down:
                model.Pan(0, -Push);
                break;
            case Key.Add or Key.OemPlus:
                model.Zoom(1, middle);
                break;
            case Key.Subtract or Key.OemMinus:
                model.Zoom(-1, middle);
                break;
            case Key.Escape when _drag is not null:
                End(stays: false);
                break;
            default:
                e.Handled = false;
                break;
        }
    }

    private ScreenPoint At(MouseEventArgs e)
    {
        var at = e.GetPosition(this);
        return new ScreenPoint(at.X, at.Y);
    }

    /// <summary>Marks what is under the pointer, and gives the pointer the hand that says what can be done with it.</summary>
    private void Point(ScreenPoint? at) => ShowHand(_model?.PointAt(at) switch
    {
        FloorTarget.Station => Hand("Look.Grab", Cursors.Hand),
        FloorTarget.Link or FloorTarget.Message or FloorTarget.Lot => Cursors.Hand,
        _ => null,
    });

    private void ShowHand(Cursor? hand)
    {
        if (Cursor != hand)
        {
            Cursor = hand;
        }
    }

    /// <summary>The hands that Windows does not have are in the resources of the application.</summary>
    private Cursor Hand(string name, Cursor otherwise) => TryFindResource(name) as Cursor ?? otherwise;

    private void Begin(Drag drag)
    {
        _drag = drag;
        CaptureMouse();
    }

    private void End(bool stays)
    {
        if (_drag is { } drag)
        {
            _drag = null;
            ReleaseMouseCapture();

            if (drag.Kind == DragKind.Station)
            {
                _model?.Drop(stays);
            }
        }
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_model is { } old)
        {
            old.PlanChanged -= OnPlanChanged;
            old.CameraMoved -= OnCameraMoved;
            old.PropertyChanged -= OnModelChanged;
            old.Stations.CollectionChanged -= OnStationsChanged;
            old.Routes.CollectionChanged -= OnRoutesChanged;
            Follow(old.Stations, isThere: false);
            Follow(old.Routes, isThere: false);
        }

        _model = e.NewValue as FloorViewModel;

        if (_model is { } model)
        {
            model.PlanChanged += OnPlanChanged;
            model.CameraMoved += OnCameraMoved;
            model.PropertyChanged += OnModelChanged;
            model.Stations.CollectionChanged += OnStationsChanged;
            model.Routes.CollectionChanged += OnRoutesChanged;
            Follow(model.Stations, isThere: true);
            Follow(model.Routes, isThere: true);

            // Without a graphics card WPF calculates each pixel. It then has to have less to do.
            if (RenderCapability.Tier >> 16 < 2)
            {
                model.MostPackets = MostPacketsWithoutGraphicsCard;
                RenderOptions.SetEdgeMode(_viewport, EdgeMode.Aliased);
            }

            model.Resize(ActualWidth, ActualHeight);
        }

        Refresh();
        Watch();
    }

    private void Follow(IEnumerable<INotifyPropertyChanged> parts, bool isThere)
    {
        foreach (var part in parts)
        {
            part.PropertyChanged -= OnPartChanged;

            if (isThere)
            {
                part.PropertyChanged += OnPartChanged;
            }
        }
    }

    private void OnStationsChanged(object? sender, NotifyCollectionChangedEventArgs e) => OnPartsChanged(e);

    private void OnRoutesChanged(object? sender, NotifyCollectionChangedEventArgs e) => OnPartsChanged(e);

    private void OnPartsChanged(NotifyCollectionChangedEventArgs e)
    {
        Follow(e.OldItems?.OfType<INotifyPropertyChanged>() ?? [], isThere: false);
        Follow(e.NewItems?.OfType<INotifyPropertyChanged>() ?? [], isThere: true);
        AskToRefresh();
    }

    private void OnPartChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Two things change often, and neither of them moves anything that stands on the floor.
        switch (e.PropertyName)
        {
            case nameof(StationViewModel.WorkPart) or nameof(StationViewModel.WorkText) or nameof(StationViewModel.LotText) or nameof(StationViewModel.LineText):
                if (_model is { } model && sender is StationViewModel station && _stations.TryGetValue(station, out var drawing))
                {
                    drawing.RefreshWork();
                    drawing.PlaceLabel(model.Camera, model.Between);
                }

                break;

            case nameof(StationViewModel.IsPointedAt):
                _pointed.Geometry = Under(one => one.IsPointedAt && !one.IsSelected, one => one.IsPointedAt && !one.IsSelected);

                if (_model is { } seen && sender is StationViewModel pointed && _stations.TryGetValue(pointed, out var shown))
                {
                    shown.PlaceLabel(seen.Camera, seen.Between);
                }

                break;

            default:
                AskToRefresh();
                break;
        }
    }

    private void OnPlanChanged(object? sender, EventArgs e) => AskToRefresh();

    private void OnCameraMoved(object? sender, EventArgs e) => ShowCamera();

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FloorViewModel.IsMoving))
        {
            Watch();
        }
    }

    /// <summary>Draws again what stands on the floor, once before the next picture, however much has changed.</summary>
    private void AskToRefresh()
    {
        if (!_isToRefresh)
        {
            _isToRefresh = true;
            Dispatcher.InvokeAsync(Refresh, DispatcherPriority.Render);
        }
    }

    private void Refresh()
    {
        _isToRefresh = false;
        var stations = _model?.Stations ?? [];

        foreach (var (gone, drawing) in _stations.Where(shown => !stations.Contains(shown.Key)).ToList())
        {
            _stations.Remove(gone);
            _labels.Children.Remove(drawing.Label);

            foreach (var model in drawing.Models)
            {
                _stationModels.Children.Remove(model);
            }
        }

        foreach (var station in stations)
        {
            if (_stations.TryGetValue(station, out var drawing))
            {
                drawing.Refresh();
                continue;
            }

            _stations.Add(station, drawing = new StationDrawing(station));
            _labels.Children.Add(drawing.Label);

            foreach (var model in drawing.Models)
            {
                _stationModels.Children.Add(model);
            }
        }

        foreach (var (look, drawn) in _routes)
        {
            var mesh = new MeshBuilder();

            foreach (var route in _model?.Routes.Where(route => route.Look == look) ?? [])
            {
                mesh.Strip(route.Way, 0.08, 0.04, look == RouteLook.Broken ? 0.25 : 0);
            }

            drawn.Geometry = mesh.Build();
        }

        _chosen.Geometry = Under(station => station.IsSelected, route => route.IsSelected);
        _pointed.Geometry = Under(station => station.IsPointedAt && !station.IsSelected, route => route.IsPointedAt && !route.IsSelected);
        ShowFloor(stations);
        ShowCamera();
    }

    /// <summary>Makes what lies under some of those that are on the floor, and is seen around them.</summary>
    private Geometry3D? Under(Func<StationViewModel, bool> isStation, Func<RouteViewModel, bool> isRoute)
    {
        var mesh = new MeshBuilder();

        foreach (var station in _model?.Stations.Where(isStation) ?? [])
        {
            mesh.Plate(station.Area.Grown(0.22), 0.01, 0.06);
        }

        foreach (var route in _model?.Routes.Where(isRoute) ?? [])
        {
            mesh.Strip(route.Way, 0.26, 0.005);
        }

        return mesh.Build();
    }

    private void ShowFloor(IReadOnlyCollection<StationViewModel> stations)
    {
        const double Step = 5;

        // It has no edge that anybody sees: what is behind it has the same colour, and it goes on for a while.
        var area = stations.Count == 0 ? FloorArea.Around(default, 1, 1) : stations.Select(station => station.Area).Aggregate((one, other) => one.With(other));
        area = area.Grown(40 + (2 * Math.Max(area.Width, area.Depth)));
        area = new(Math.Floor(area.Left / Step) * Step, Math.Floor(area.Back / Step) * Step, Math.Ceiling(area.Right / Step) * Step, Math.Ceiling(area.Front / Step) * Step);

        if (area == _floorArea)
        {
            return;
        }

        _floorArea = area;
        _floor.Geometry = new MeshBuilder().Plate(area, -0.1, 0.1).Build();
        var lines = new MeshBuilder();

        for (var x = area.Left; x <= area.Right; x += Step)
        {
            lines.Plate(new(x - 0.02, area.Back, x + 0.02, area.Front), 0, 0.004);
        }

        for (var z = area.Back; z <= area.Front; z += Step)
        {
            lines.Plate(new(area.Left, z - 0.02, area.Right, z + 0.02), 0, 0.004);
        }

        _grid.Geometry = lines.Build();
    }

    private void ShowCamera()
    {
        if (_model is not { } model)
        {
            return;
        }

        var (eye, look) = (model.Camera.Eye, model.Camera.Look);
        _camera.Position = new Point3D(eye.X, eye.Y, eye.Z);
        _camera.LookDirection = new Vector3D(look.X, look.Y, look.Z);

        // A link lies on the floor, and is lost in it when the depth of the picture begins at the eye.
        _camera.NearPlaneDistance = model.Camera.Place.Distance * 0.25;
        _camera.FarPlaneDistance = model.Camera.Place.Distance * 6;

        foreach (var drawing in _stations.Values)
        {
            drawing.PlaceLabel(model.Camera, model.Between);
        }

        ShowPackets(model);
    }

    private void ShowPackets(FloorViewModel model)
    {
        var used = 0;
        var middle = model.Camera.Place;
        var metre = model.Camera.Project(middle.X + 1, 0, middle.Z).X - model.Camera.Project(middle.X, 0, middle.Z).X;
        var (legibility, named) = (Readable.At(metre, model.Between), MostNames);

        foreach (var packet in model.Packets)
        {
            if (model.PlaceOf(packet) is not { } at)
            {
                continue;
            }

            if (used == _packets.Count)
            {
                var drawing = new PacketDrawing();
                _packets.Add(drawing);
                _packetModels.Children.Add(drawing.Model);
                _labels.Children.Add(drawing.Label);
            }

            var isNamed = named > 0 && Readable.Says(packet, legibility, model.IsLine);
            _packets[used].Show(packet, at, isNamed ? model.Camera : null);
            (used, named) = (used + 1, isNamed ? named - 1 : named);
        }

        for (; used < _packets.Count; used++)
        {
            _packets[used].Hide();
        }

        ShowStrikes(model);
        _lots.Show(model);
    }

    private void ShowStrikes(FloorViewModel model)
    {
        var used = 0;
        Dictionary<FloorPoint, int> lines = [];

        foreach (var strike in model.Strikes)
        {
            if (model.PlaceOf(strike) is not { } at)
            {
                continue;
            }

            if (used == _strikes.Count)
            {
                var drawing = new StrikeDrawing();
                _strikes.Add(drawing);
                _labels.Children.Add(drawing.Label);
            }

            var line = lines.GetValueOrDefault(at);
            lines[at] = line + 1;
            _strikes[used++].Show(strike, model.TextOf(strike), at, model.Camera, line);
        }

        for (; used < _strikes.Count; used++)
        {
            _strikes[used].Hide();
        }
    }

    /// <summary>Asks for pictures while something moves and somebody can see it, and for none otherwise.</summary>
    private void Watch()
    {
        var isToDraw = IsLoaded && IsVisible && _model is { IsMoving: true };

        if (isToDraw && !_isDrawing)
        {
            _last = null;
            CompositionTarget.Rendering += OnRendering;
        }
        else if (!isToDraw && _isDrawing)
        {
            CompositionTarget.Rendering -= OnRendering;
        }

        _isDrawing = isToDraw;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;

        // WPF asks more than once for the same picture now and then.
        if (now == _last || _model is not { } model)
        {
            return;
        }

        var passed = now - (_last ?? now);
        _last = now;
        Pictures++;
        model.Advance(passed);
        ShowPackets(model);
    }

    private enum DragKind
    {
        Station,
        Floor,
        Tilt,
    }

    private sealed class Drag(DragKind kind, ScreenPoint from)
    {
        public DragKind Kind => kind;

        public ScreenPoint Last { get; set; } = from;

        public bool IsUnderWay { get; set; }

        public StationViewModel? Station { get; init; }

        /// <summary>Gets how far the middle of the machine is from where it was taken.</summary>
        public FloorPoint Beside { get; init; }
    }
}
