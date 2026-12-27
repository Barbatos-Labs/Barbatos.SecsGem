// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Media.Media3D;

namespace Barbatos.SecsGemStudio.Spikes.Desktop.Scene;

/// <summary>A camera that looks down on a floor. It is moved by moving the point it looks at.</summary>
/// <remarks>
/// Its own projection, both ways, so that labels and picking need no 3D hit test. The measurement holds
/// it against WPF's.
/// </remarks>
internal sealed class TopDownCamera
{
    private const double FieldOfView = 45;
    private const double Pitch = 70 * Math.PI / 180;
    private static readonly double HalfTan = Math.Tan(FieldOfView / 2 * Math.PI / 180);
    private static readonly Vector3D Back = new(0, Math.Sin(Pitch), Math.Cos(Pitch));
    private static readonly Vector3D Up = new(0, Math.Cos(Pitch), -Math.Sin(Pitch));

    /// <summary>Gets what is given to the viewport.</summary>
    public PerspectiveCamera Camera { get; } = new() { FieldOfView = FieldOfView, UpDirection = new Vector3D(0, 1, 0), LookDirection = -Back };

    public double TargetX { get; private set; }

    public double TargetZ { get; private set; }

    public double Distance { get; private set; } = 60;

    public Size View { get; set; } = new(1, 1);

    private Point3D Position => new(TargetX, Distance * Back.Y, TargetZ + (Distance * Back.Z));

    private double Scale => View.Width / 2 / HalfTan;

    public void LookAt(double x, double z, double distance)
    {
        (TargetX, TargetZ, Distance) = (x, z, Math.Clamp(distance, 5, 200));
        Camera.Position = Position;
    }

    /// <summary>Steps back until an area of the floor is in view.</summary>
    public void Fit(double x, double z, double width, double depth)
        => LookAt(x, z, 1.1 * Math.Max(width / 2 / HalfTan, depth / 2 * (View.Width / View.Height) / HalfTan));

    /// <summary>Moves the floor with the pointer.</summary>
    public void Pan(Vector pixels)
    {
        var metres = 2 * Distance * HalfTan / View.Width;
        LookAt(TargetX - (pixels.X * metres), TargetZ - (pixels.Y * metres / Back.Y), Distance);
    }

    /// <summary>Comes nearer, or goes away, with the point under the pointer staying there.</summary>
    public void Zoom(double notches, Point at)
    {
        var before = FloorAt(at);
        LookAt(TargetX, TargetZ, Distance * Math.Pow(0.9, notches));
        var after = FloorAt(at);
        LookAt(TargetX + before.X - after.X, TargetZ + before.Z - after.Z, Distance);
    }

    public Point Project(Point3D point)
    {
        var from = point - Position;
        var scale = Scale / -Vector3D.DotProduct(from, Back);
        return new Point((View.Width / 2) + (from.X * scale), (View.Height / 2) - (Vector3D.DotProduct(from, Up) * scale));
    }

    public (Point3D Origin, Vector3D Direction) Ray(Point at)
        => (Position, -Back + (new Vector3D(1, 0, 0) * ((at.X - (View.Width / 2)) / Scale)) + (Up * (((View.Height / 2) - at.Y) / Scale)));

    public Point3D FloorAt(Point at)
    {
        var (origin, direction) = Ray(at);
        return origin + (direction * (-origin.Y / direction.Y));
    }
}
