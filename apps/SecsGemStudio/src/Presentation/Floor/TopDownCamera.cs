// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Presentation.Floor;

/// <summary>Where the camera is: the point of the floor it looks at, and how far from it.</summary>
public readonly record struct CameraPlace(double X, double Z, double Distance);

/// <summary>The edge of the picture where something else is, in pixels.</summary>
public readonly record struct Margin(double Sides, double Top, double Bottom);

/// <summary>A line of sight.</summary>
public readonly record struct Sight((double X, double Y, double Z) From, (double X, double Y, double Z) Direction);

/// <summary>A camera that looks down on the floor. It is moved by moving the point it looks at.</summary>
/// <remarks>
/// It has its own projection, both ways, so that names and clicks need nothing of a 3D engine. That engine would answer
/// the same, and would take a walk through everything there is for each question.
/// </remarks>
public sealed class TopDownCamera
{
    /// <summary>The angle of view from left to right, in degrees.</summary>
    public const double FieldOfView = 45;

    /// <summary>The flattest and the steepest look, in degrees over the floor.</summary>
    /// <remarks>Never straight down: up would then be along the look, and the picture could turn around by itself.</remarks>
    public const double LowestTilt = 45, HighestTilt = 89;

    /// <summary>How near and how far it goes.</summary>
    public const double Nearest = 6, Farthest = 400;

    private static readonly double HalfTan = Math.Tan(FieldOfView / 2 * Math.PI / 180);

    private double _sin;
    private double _cos;

    /// <summary>Makes one.</summary>
    public TopDownCamera() => Tilt = 70;

    /// <summary>Gets where it is.</summary>
    public CameraPlace Place { get; private set; } = new(0, 0, 30);

    /// <summary>Gets or sets the angle over the floor, in degrees.</summary>
    public double Tilt
    {
        get;
        set
        {
            field = Math.Clamp(value, LowestTilt, HighestTilt);
            (_sin, _cos) = Math.SinCos(field * Math.PI / 180);
        }
    }

    /// <summary>Gets or sets how wide the picture is.</summary>
    public double Width { get; set; } = 1;

    /// <summary>Gets or sets how high the picture is.</summary>
    public double Height { get; set; } = 1;

    /// <summary>Gets the eye.</summary>
    public (double X, double Y, double Z) Eye => (Place.X, Place.Distance * _sin, Place.Z + (Place.Distance * _cos));

    /// <summary>Gets where it looks.</summary>
    public (double X, double Y, double Z) Look => (0, -_sin, -_cos);

    // How many pixels a thing of one metre has at a distance of one metre.
    private double Scale => Width / 2 / HalfTan;

    /// <summary>Goes somewhere.</summary>
    public void Go(CameraPlace place) => Place = place with { Distance = Math.Clamp(place.Distance, Nearest, Farthest) };

    /// <summary>Finds the place from where a part of the floor is in sight, with what stands on it.</summary>
    /// <param name="area">The part of the floor.</param>
    /// <param name="height">How high what stands there is.</param>
    /// <param name="edge">What is to stay free around it.</param>
    public CameraPlace PlaceFor(FloorArea area, double height = 0, Margin edge = default)
    {
        // Looked for and not calculated: what is nearer than the middle is larger, and what is high stands out over
        // the edge.
        var (near, far) = (Nearest, Farthest);

        while (far - near > 0.01)
        {
            var middle = (near + far) / 2;
            (near, far) = Sees(From(middle), area, height, edge) ? (near, middle) : (middle, far);
        }

        return From(far);

        // In the middle of what is free, and not of the picture.
        CameraPlace From(double distance)
            => new(area.Centre.X, area.Centre.Z - ((edge.Top - edge.Bottom) / 2 * distance / Scale / _sin), distance);
    }

    /// <summary>Asks whether a part of the floor is in sight from here.</summary>
    public bool Sees(FloorArea area, double height = 0) => Sees(Place, area, height, default);

    /// <summary>Moves the floor along with the pointer.</summary>
    public void Pan(double right, double down)
    {
        var metres = Place.Distance / Scale;
        Go(Place with { X = Place.X - (right * metres), Z = Place.Z - (down * metres / _sin) });
    }

    /// <summary>Comes nearer, or goes away. The point under the pointer stays there.</summary>
    /// <param name="notches">Of the wheel: each is a tenth nearer.</param>
    /// <param name="at">The pointer.</param>
    public void Zoom(double notches, ScreenPoint at)
    {
        var before = FloorAt(at);
        Go(Place with { Distance = Place.Distance * Math.Pow(0.9, notches) });
        var after = FloorAt(at);
        Go(Place with { X = Place.X + before.X - after.X, Z = Place.Z + before.Z - after.Z });
    }

    /// <summary>Finds where a point is on the screen.</summary>
    /// <param name="x">Metres to the right.</param>
    /// <param name="y">Metres over the floor.</param>
    /// <param name="z">Metres towards who is looking.</param>
    public ScreenPoint Project(double x, double y, double z) => Project(Place, x, y, z);

    /// <summary>Finds the line of sight through a point of the screen.</summary>
    public Sight Through(ScreenPoint at)
    {
        var (right, up) = ((at.X - (Width / 2)) / Scale, ((Height / 2) - at.Y) / Scale);
        return new Sight(Eye, (right, (up * _cos) - _sin, (-up * _sin) - _cos));
    }

    /// <summary>Finds the point of the floor that is seen at a point of the screen.</summary>
    public FloorPoint FloorAt(ScreenPoint at)
    {
        var (from, direction) = Through(at);

        // A look over the horizon ends far away, and not behind the camera.
        var steps = direction.Y < -1e-3 ? -from.Y / direction.Y : from.Y * 1e3;
        return new FloorPoint(from.X + (direction.X * steps), from.Z + (direction.Z * steps));
    }

    /// <summary>Finds how far away a box on the floor is that a line of sight goes through, or null if it goes past.</summary>
    /// <remarks>By the box and not by the floor behind it: a machine has a height, and somebody clicks on its top.</remarks>
    public static double? DistanceTo(Sight sight, FloorArea area, double height)
    {
        var (near, far) = (0.0, double.MaxValue);

        foreach (var (from, along, low, high) in ((double, double, double, double)[])
            [
                (sight.From.X, sight.Direction.X, area.Left, area.Right),
                (sight.From.Y, sight.Direction.Y, 0, height),
                (sight.From.Z, sight.Direction.Z, area.Back, area.Front),
            ])
        {
            if (along == 0)
            {
                if (from < low || from > high)
                {
                    return null;
                }

                continue;
            }

            var (one, other) = ((low - from) / along, (high - from) / along);
            (near, far) = (Math.Max(near, Math.Min(one, other)), Math.Min(far, Math.Max(one, other)));
        }

        return near <= far ? near : null;
    }

    private ScreenPoint Project(CameraPlace place, double x, double y, double z)
    {
        var (right, above, before) = (x - place.X, y - (place.Distance * _sin), z - (place.Z + (place.Distance * _cos)));
        var scale = Scale / Math.Max(1e-6, -((above * _sin) + (before * _cos)));
        return new ScreenPoint((Width / 2) + (right * scale), (Height / 2) - (((above * _cos) - (before * _sin)) * scale));
    }

    private bool Sees(CameraPlace place, FloorArea area, double height, Margin edge)
    {
        foreach (var x in (ReadOnlySpan<double>)[area.Left, area.Right])
        {
            foreach (var z in (ReadOnlySpan<double>)[area.Back, area.Front])
            {
                foreach (var y in (ReadOnlySpan<double>)[0, height])
                {
                    var at = Project(place, x, y, z);

                    if (at.X < edge.Sides || at.X > Width - edge.Sides || at.Y < edge.Top || at.Y > Height - edge.Bottom)
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }
}
