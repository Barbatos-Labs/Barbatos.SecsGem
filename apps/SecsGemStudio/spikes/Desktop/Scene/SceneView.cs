// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace Barbatos.SecsGemStudio.Spikes.Desktop.Scene;

/// <summary>A host, fifty machines, their links and the messages on them, seen from above.</summary>
internal sealed class SceneView : Grid
{
    public const int Machines = 50;
    public const int Packets = 128;

    private const int Columns = 10;
    private const double MachineSize = 2.4;
    private const double MachineHeight = 1.4;
    private const double HostX = -10;
    private const double TripSeconds = 1.6;

    private static readonly Material[] Lamps =
    [
        MeshBuilder.Paint(90, 96, 104),
        MeshBuilder.Paint(240, 196, 25),
        MeshBuilder.Paint(245, 245, 245),
        MeshBuilder.Paint(46, 120, 224),
        MeshBuilder.Paint(34, 170, 84),
        MeshBuilder.Paint(214, 48, 49),
    ];

    private static readonly Material[] PacketPaints =
    [
        MeshBuilder.Paint(46, 120, 224),
        MeshBuilder.Paint(242, 140, 40),
        MeshBuilder.Paint(34, 170, 84),
        MeshBuilder.Paint(214, 48, 49),
    ];

    private readonly Viewport3D _viewport = new() { ClipToBounds = false, IsHitTestVisible = false };
    private readonly Canvas _labels = new() { IsHitTestVisible = false };
    private readonly Station[] _stations = new Station[Machines];
    private readonly Packet[] _packets = new Packet[Packets];
    private readonly ModelVisual3D _world = new();
    private Point? _dragFrom;

    public SceneView()
    {
        Background = new SolidColorBrush(Color.FromRgb(236, 239, 243));
        ClipToBounds = true;
        Children.Add(_viewport);
        Children.Add(_labels);
        _viewport.Camera = View.Camera;
        _viewport.Children.Add(_world);
        Build();
        SizeChanged += (_, e) =>
        {
            View.View = e.NewSize;
            FitAll();
        };
    }

    public TopDownCamera View { get; } = new();

    public int? Selected { get; private set; }

    public int Triangles { get; private set; }

    public void FitAll()
    {
        View.Fit(17, 12, 60, 38);
        PlaceLabels();
    }

    /// <summary>Puts every message where it is at a time, and changes a few lamps a second.</summary>
    public void Advance(double seconds)
    {
        for (var n = 0; n < _packets.Length; n++)
        {
            var packet = _packets[n];
            var travelled = (seconds / TripSeconds) + packet.Phase;
            var at = travelled - Math.Floor(travelled);
            var point = _stations[packet.Station].Along(packet.ToHost ? 1 - at : at);
            packet.Place.OffsetX = point.X;
            packet.Place.OffsetZ = point.Z;
        }

        var turn = (int)(seconds * 5);
        _stations[turn % Machines].Lamp.Material = Lamps[turn % Lamps.Length];
    }

    public Point CentreOnScreen(int machine) => View.Project(_stations[machine].Centre);

    /// <summary>Asks WPF where a machine is, by way of its own camera.</summary>
    public Point? CentreByWpf(int machine)
        => _world.TransformToAncestor(_viewport) is { } transform && transform.TryTransform(_stations[machine].Centre, out var point) ? point : null;

    /// <summary>Finds what is under the pointer, by the box around each machine.</summary>
    public int? Pick(Point at)
    {
        var (origin, direction) = View.Ray(at);
        int? found = null;
        var nearest = double.MaxValue;

        for (var n = 0; n < _stations.Length; n++)
        {
            if (Distance(origin, direction, _stations[n].Bounds) is { } distance && distance < nearest)
            {
                (found, nearest) = (n, distance);
            }
        }

        return found;
    }

    public void PlaceLabels()
    {
        foreach (var station in _stations)
        {
            var at = View.Project(station.LabelAt);
            station.LabelPlace.X = Math.Round(at.X - 24);
            station.LabelPlace.Y = Math.Round(at.Y - 14);
        }
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        View.Zoom(e.Delta / 120.0, e.GetPosition(this));
        PlaceLabels();
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle)
        {
            _dragFrom = e.GetPosition(this);
            CaptureMouse();
        }
        else if (e.ChangedButton == MouseButton.Left)
        {
            Selected = Pick(e.GetPosition(this));

            if (Selected is { } machine && e.ClickCount == 2)
            {
                View.LookAt(_stations[machine].Centre.X, _stations[machine].Centre.Z, 14);
                PlaceLabels();
            }
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_dragFrom is { } from)
        {
            var to = e.GetPosition(this);
            View.Pan(to - from);
            _dragFrom = to;
            PlaceLabels();
        }
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle)
        {
            _dragFrom = null;
            ReleaseMouseCapture();
        }
    }

    private static double? Distance(Point3D origin, Vector3D direction, Rect3D box)
    {
        var (near, far) = (0.0, double.MaxValue);

        foreach (var (from, along, low, size) in ((double, double, double, double)[])
            [
                (origin.X, direction.X, box.X, box.SizeX),
                (origin.Y, direction.Y, box.Y, box.SizeY),
                (origin.Z, direction.Z, box.Z, box.SizeZ),
            ])
        {
            var (one, other) = ((low - from) / along, (low + size - from) / along);
            near = Math.Max(near, Math.Min(one, other));
            far = Math.Min(far, Math.Max(one, other));
        }

        return near <= far ? near : null;
    }

    private void Build()
    {
        var models = new Model3DGroup();
        models.Children.Add(new AmbientLight(Color.FromRgb(120, 120, 124)));
        models.Children.Add(new DirectionalLight(Color.FromRgb(170, 170, 166), new Vector3D(-0.4, -1, -0.5)));

        var bodies = Shapes();
        var bodyPaints = new[] { MeshBuilder.Paint(206, 212, 220), MeshBuilder.Paint(188, 198, 212), MeshBuilder.Paint(214, 208, 198) };
        var lampMesh = new MeshBuilder().Box(0.8, MachineHeight, -0.8, 0.3, 0.7, 0.3).Build();
        var links = new MeshBuilder();
        var host = new Point3D(HostX, 0.03, 12);

        for (var n = 0; n < Machines; n++)
        {
            var (column, row) = (n % Columns, n / Columns);
            var centre = new Point3D(column * 5, 0, row * 6);

            // Along the aisle in front of its row, in a lane of its own.
            var lane = centre.Z + 1.9 + (column * 0.16);
            var gate = HostX + 4 + (row * 0.2);
            Point3D[] path =
            [
                host,
                new(gate, host.Y, host.Z),
                new(gate, host.Y, lane),
                new(centre.X, host.Y, lane),
                new(centre.X, host.Y, centre.Z + (MachineSize / 2)),
            ];

            for (var leg = 1; leg < path.Length; leg++)
            {
                links.Strip(path[leg - 1], path[leg], 0.07);
            }

            var place = new TranslateTransform3D(centre.X, 0, centre.Z);
            place.Freeze();
            var body = new GeometryModel3D(bodies[n % bodies.Length], bodyPaints[n % bodyPaints.Length]) { Transform = place };
            body.Freeze();
            var lamp = new GeometryModel3D(lampMesh, Lamps[4]) { Transform = place };
            models.Children.Add(body);
            models.Children.Add(lamp);

            var label = new TextBlock { Text = $"EQP-{n + 1:00}", FontSize = 11, Foreground = Brushes.Black, RenderTransform = new TranslateTransform() };
            _labels.Children.Add(label);
            _stations[n] = new Station(centre, path, lamp, (TranslateTransform)label.RenderTransform);
        }

        var floor = new MeshBuilder().Box(17, -0.1, 12, 64, 0.1, 40).Build();
        var hostMesh = new MeshBuilder().Box(host.X, 0, host.Z, 4, 1, 6).Box(host.X, 1, host.Z, 3, 0.25, 5).Build();
        models.Children.Add(Still(floor, MeshBuilder.Paint(226, 230, 235)));
        models.Children.Add(Still(links.Build(), MeshBuilder.Paint(120, 160, 140)));
        models.Children.Add(Still(hostMesh, MeshBuilder.Paint(70, 86, 110)));

        var packetMesh = new MeshBuilder().Box(0, 0.1, 0, 0.42, 0.42, 0.42).Build();

        for (var n = 0; n < Packets; n++)
        {
            var move = new TranslateTransform3D();
            models.Children.Add(new GeometryModel3D(packetMesh, PacketPaints[n % PacketPaints.Length]) { Transform = move });
            _packets[n] = new Packet(n * 7 % Machines, n * 0.618 % 1, n % 2 == 1, move);
        }

        Triangles = models.Children.OfType<GeometryModel3D>().Sum(model => ((MeshGeometry3D)model.Geometry).TriangleIndices.Count / 3);
        _world.Content = models;
        Advance(0);

        static GeometryModel3D Still(MeshGeometry3D mesh, Material material)
        {
            var model = new GeometryModel3D(mesh, material);
            model.Freeze();
            return model;
        }
    }

    private static MeshGeometry3D[] Shapes() =>
    [
        new MeshBuilder().Box(0, 0, 0, MachineSize, 1, MachineSize).Box(-0.5, 1, 0, 1, 0.4, 1.8).Build(),
        new MeshBuilder().Box(0, 0, 0, MachineSize, 0.8, 1.6).Box(-0.6, 0.8, 0, 0.8, 0.6, 1).Box(0.5, 0.8, 0, 0.8, 0.3, 1).Box(0, 0, 1, 1.4, 0.5, 0.4).Build(),
        new MeshBuilder().Box(-0.4, 0, 0, 1.6, MachineHeight, MachineSize).Box(0.8, 0, 0, 0.8, 0.7, 2).Build(),
        new MeshBuilder().Box(0, 0, -0.4, MachineSize, 1.2, 1.6).Box(-0.7, 0, 0.8, 0.7, 0.6, 0.7).Box(0.1, 0, 0.8, 0.7, 0.6, 0.7).Build(),
        new MeshBuilder().Box(0, 0, 0, MachineSize, 0.5, MachineSize).Box(0, 0.5, 0, 1.6, 0.9, 1.6).Build(),
    ];

    private sealed class Station(Point3D centre, Point3D[] path, GeometryModel3D lamp, TranslateTransform labelPlace)
    {
        private readonly double _length = path.Zip(path.Skip(1), (from, to) => (to - from).Length).Sum();

        public Point3D Centre { get; } = new(centre.X, MachineHeight / 2, centre.Z);

        public Point3D LabelAt { get; } = new(centre.X, 0, centre.Z - 2.1);

        public Rect3D Bounds { get; } = new(centre.X - (MachineSize / 2), 0, centre.Z - (MachineSize / 2), MachineSize, MachineHeight, MachineSize);

        public GeometryModel3D Lamp => lamp;

        public TranslateTransform LabelPlace => labelPlace;

        public Point3D Along(double part)
        {
            var left = part * _length;

            for (var leg = 1; leg < path.Length; leg++)
            {
                var along = path[leg] - path[leg - 1];

                if (left <= along.Length)
                {
                    return path[leg - 1] + (along * (left / along.Length));
                }

                left -= along.Length;
            }

            return path[^1];
        }
    }

    private sealed record Packet(int Station, double Phase, bool ToHost, TranslateTransform3D Place);
}
