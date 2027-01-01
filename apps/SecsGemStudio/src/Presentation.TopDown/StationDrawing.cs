// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using Barbatos.SecsGemStudio.Presentation.Floor;

namespace Barbatos.SecsGemStudio.Presentation.TopDown;

/// <summary>A host or a machine as it is drawn: its body, its lamp, and its name in front of the picture.</summary>
internal sealed class StationDrawing
{
    // A shape for each state besides the colour, for whoever does not see that.
    private static readonly Dictionary<LampState, Geometry> Signs = new()
    {
        [LampState.Off] = Sign("M 5,0 A 5,5 0 1 1 4.99,0 Z M 5,2 A 3,3 0 1 0 5.01,2 Z"),
        [LampState.Waiting] = Sign("M 5,0 A 5,5 0 0 1 5,10 Z M 5,0 A 5,5 0 0 0 5,10 L 5,8.5 A 3.5,3.5 0 0 1 5,1.5 Z"),
        [LampState.Offline] = Sign("M 0,0 H 10 V 10 H 0 Z"),
        [LampState.Local] = Sign("M 5,0 L 10,10 H 0 Z"),
        [LampState.Ready] = Sign("M 5,0 A 5,5 0 1 1 4.99,0 Z"),
        [LampState.Alarm] = Sign("M 5,0 L 10,5 L 5,10 L 0,5 Z"),
    };

    // Beside the bar there is how long it still takes, if there is room for that.
    private const double Bar = 84;
    private const double ShortBar = 50;

    private readonly GeometryModel3D _body = new();
    private readonly GeometryModel3D _lamp = new();
    private readonly TextBlock _name = new() { FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _words = new() { FontSize = 11, Margin = new Thickness(5, 0, 0, 0) };
    private readonly Path _sign = new() { Width = 8, Height = 8, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _line;
    private readonly TextBlock _lots = new() { FontSize = 11, Foreground = Paints.LotWords, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly ScaleTransform _done = new(0, 1);
    private readonly TextBlock _left = new() { FontSize = 11, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly DockPanel _work;
    private readonly TranslateTransform _place = new();
    private readonly UIElement[] _holders;

    public StationDrawing(StationViewModel station)
    {
        Station = station;
        _line = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Children = { _sign, _words } };
        _name.HorizontalAlignment = HorizontalAlignment.Center;
        DockPanel.SetDock(_left, Dock.Right);
        _work = new DockPanel
        {
            Margin = new Thickness(0, 2, 0, 1),
            Children =
            {
                _left,
                new Grid
                {
                    Height = 4,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        new Rectangle { Fill = Paints.WorkTrack, RadiusX = 2, RadiusY = 2 },
                        new Rectangle { Fill = Paints.Work, RadiusX = 2, RadiusY = 2, RenderTransform = _done },
                    },
                },
            },
        };
        var lines = new StackPanel { Children = { _name, _line, _lots, _work } };
        Label = new Border
        {
            Background = Paints.Plate,
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(7, 2, 7, 3),
            RenderTransform = _place,
            Child = lines,
        };
        _holders = [Label, lines, _line, _work];
        Label.SetResourceReference(TextBlock.ForegroundProperty, "Look.Text");
        Refresh();
    }

    public StationViewModel Station { get; }

    public Border Label { get; }

    public IEnumerable<Model3D> Models => [_body, _lamp];

    /// <summary>Takes over who it is and where it stands.</summary>
    public void Refresh()
    {
        var turned = Matrix3D.Identity;
        turned.Rotate(new Quaternion(new Vector3D(0, 1, 0), -Station.Placement.Rotation));
        turned.Translate(new Vector3D(Station.Placement.X, 0, Station.Placement.Z));
        var place = new MatrixTransform3D(turned);
        place.Freeze();

        (_body.Geometry, _body.Material, _body.Transform) = (Shapes.Of(Station.Model), Paints.Of(Station.Model), place);
        (_lamp.Geometry, _lamp.Transform) = (Station.IsHost ? Shapes.HostLamp : Shapes.Lamp, place);
        RefreshLamp();
    }

    /// <summary>Takes over how it is.</summary>
    public void RefreshLamp()
    {
        _lamp.Material = Paints.Of(Station.Lamp);
        _name.Text = Station.Name;
        (_sign.Data, _sign.Fill) = (Signs[Station.Lamp], Paints.BrushOf(Station.Lamp));
        RefreshWork();
    }

    /// <summary>Takes over how far it is with what it does. That changes ten times a second, and nothing but this with it.</summary>
    public void RefreshWork()
    {
        _work.Visibility = Station.WorkPart is null ? Visibility.Collapsed : Visibility.Visible;
        _done.ScaleX = Station.WorkPart ?? 0;
        _left.Text = Station.WorkText;

        // In a line the lot is what somebody looks for. The lamp says with its colour and its shape what it said in words.
        _words.Text = Station.LotText.Length > 0 ? Station.LotText : Station.LampText;
        _lots.Text = Station.LineText;
    }

    /// <summary>Puts the name over the machine, with as much of it as there is room for.</summary>
    /// <param name="camera">From where it is seen.</param>
    /// <param name="between">How far the next machine is away.</param>
    public void PlaceLabel(TopDownCamera camera, double between)
    {
        var area = Station.Area;
        var (left, right) = (camera.Project(area.Left, FloorPlan.Height, area.Back), camera.Project(area.Right, FloorPlan.Height, area.Back));
        var isLookedAt = Station.IsSelected || Station.IsPointedAt;
        var legibility = Readable.At((right.X - left.X) / area.Width, between, isLookedAt);
        var hasWords = legibility == Legibility.Words;

        _line.Visibility = _left.Visibility = hasWords ? Visibility.Visible : Visibility.Collapsed;
        _lots.Visibility = hasWords && _lots.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        (_name.FontSize, _work.MinWidth) = hasWords ? (13, Bar) : (11, ShortBar);
        Label.Visibility = legibility == Legibility.Nothing ? Visibility.Hidden : Visibility.Visible;

        Panel.SetZIndex(Label, isLookedAt ? 1 : 0);

        // What is inside says that it has another size when WPF comes to it, and that is too late for this.
        foreach (var part in _holders)
        {
            part.InvalidateMeasure();
        }

        Label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

        // Whole pixels. Between them a text is blurred. How far the machine is with its work hangs over the machine:
        // the name stays where it was, and does not go under the buttons above it.
        _place.X = Math.Round(((left.X + right.X) / 2) - (Label.DesiredSize.Width / 2));
        _place.Y = Math.Round(left.Y - Label.DesiredSize.Height + _work.DesiredSize.Height - 4);
    }

    private static Geometry Sign(string data)
    {
        var geometry = Geometry.Parse(data);
        geometry.Freeze();
        return geometry;
    }
}
