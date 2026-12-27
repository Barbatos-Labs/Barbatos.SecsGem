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

    // Pixels for a metre. With fewer there is no room for the words, and then not even for the name.
    private const double RoomForWords = 18;
    private const double RoomForName = 9;

    private readonly GeometryModel3D _body = new();
    private readonly GeometryModel3D _lamp = new();
    private readonly TextBlock _name = new() { FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _words = new() { FontSize = 11, Margin = new Thickness(5, 0, 0, 0) };
    private readonly Path _sign = new() { Width = 8, Height = 8, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _line;
    private readonly TranslateTransform _place = new();

    public StationDrawing(StationViewModel station)
    {
        Station = station;
        _line = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Children = { _sign, _words } };
        _name.HorizontalAlignment = HorizontalAlignment.Center;
        Label = new Border
        {
            Background = Paints.Plate,
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(7, 2, 7, 3),
            RenderTransform = _place,
            Child = new StackPanel { Children = { _name, _line } },
        };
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
        (_name.Text, _words.Text) = (Station.Name, Station.LampText);
        (_sign.Data, _sign.Fill) = (Signs[Station.Lamp], Paints.BrushOf(Station.Lamp));
    }

    /// <summary>Tells whether a name can be read where the camera is.</summary>
    /// <param name="metre">How many pixels a metre has.</param>
    public static bool HasRoomForName(double metre) => metre >= RoomForName;

    /// <summary>Puts the name over the machine, with as much of it as there is room for.</summary>
    public void PlaceLabel(TopDownCamera camera)
    {
        var area = Station.Area;
        var (left, right) = (camera.Project(area.Left, FloorPlan.Height, area.Back), camera.Project(area.Right, FloorPlan.Height, area.Back));
        var metre = (right.X - left.X) / area.Width;

        _line.Visibility = metre >= RoomForWords ? Visibility.Visible : Visibility.Collapsed;
        _name.FontSize = metre >= RoomForWords ? 13 : 11;
        Label.Visibility = HasRoomForName(metre) ? Visibility.Visible : Visibility.Hidden;
        Label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

        // Whole pixels. Between them a text is blurred.
        _place.X = Math.Round(((left.X + right.X) / 2) - (Label.DesiredSize.Width / 2));
        _place.Y = Math.Round(left.Y - Label.DesiredSize.Height - 4);
    }

    private static Geometry Sign(string data)
    {
        var geometry = Geometry.Parse(data);
        geometry.Freeze();
        return geometry;
    }
}
