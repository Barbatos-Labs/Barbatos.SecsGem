// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Presentation.Floor;

/// <summary>A place on the floor, in metres: to the right, and towards who is looking.</summary>
public readonly record struct FloorPoint(double X, double Z)
{
    /// <summary>Gets how far it is to another one.</summary>
    public double To(FloorPoint other) => Math.Sqrt(((other.X - X) * (other.X - X)) + ((other.Z - Z) * (other.Z - Z)));
}

/// <summary>A place on the screen, from the top left corner of the scene.</summary>
public readonly record struct ScreenPoint(double X, double Y);

/// <summary>A part of the floor, with its sides along the axes.</summary>
public readonly record struct FloorArea(double Left, double Back, double Right, double Front)
{
    /// <summary>Gets how wide it is.</summary>
    public double Width => Right - Left;

    /// <summary>Gets how deep it is.</summary>
    public double Depth => Front - Back;

    /// <summary>Gets its middle.</summary>
    public FloorPoint Centre => new((Left + Right) / 2, (Back + Front) / 2);

    /// <summary>Makes one around a point.</summary>
    public static FloorArea Around(FloorPoint centre, double width, double depth)
        => new(centre.X - (width / 2), centre.Z - (depth / 2), centre.X + (width / 2), centre.Z + (depth / 2));

    /// <summary>Makes the smallest one that has both in it.</summary>
    public FloorArea With(FloorArea other)
        => new(Math.Min(Left, other.Left), Math.Min(Back, other.Back), Math.Max(Right, other.Right), Math.Max(Front, other.Front));

    /// <summary>Makes one with some room around this one.</summary>
    public FloorArea Grown(double by) => new(Left - by, Back - by, Right + by, Front + by);

    /// <summary>Asks whether a point is in it.</summary>
    public bool Holds(FloorPoint point) => point.X >= Left && point.X <= Right && point.Z >= Back && point.Z <= Front;

    /// <summary>Asks whether they have a place in common.</summary>
    public bool Meets(FloorArea other) => Left < other.Right && other.Left < Right && Back < other.Front && other.Back < Front;
}
