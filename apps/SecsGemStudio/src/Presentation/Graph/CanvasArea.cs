// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Graph;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>What the canvas does with places.</summary>
internal static class CanvasPoints
{
    /// <summary>Gives where a place is after a move that took another from one place to the next.</summary>
    public static CanvasPoint Moved(this CanvasPoint place, CanvasPoint from, CanvasPoint to) => new(place.X + to.X - from.X, place.Y + to.Y - from.Y);
}

/// <summary>How much of the canvas something takes.</summary>
/// <param name="X">Its left side.</param>
/// <param name="Y">Its upper side.</param>
/// <param name="Width">How wide it is.</param>
/// <param name="Height">How high it is.</param>
public readonly record struct CanvasArea(double X, double Y, double Width, double Height)
{
    /// <summary>Gets the right side.</summary>
    public double Right => X + Width;

    /// <summary>Gets the lower side.</summary>
    public double Bottom => Y + Height;

    /// <summary>Gets the upper left corner.</summary>
    public CanvasPoint Corner => new(X, Y);

    /// <summary>Gets the middle.</summary>
    public CanvasPoint Middle => new(X + (Width / 2), Y + (Height / 2));

    /// <summary>Tells whether a place is in it.</summary>
    public bool Contains(CanvasPoint place) => place.X >= X && place.X <= Right && place.Y >= Y && place.Y <= Bottom;

    /// <summary>Gives the place in it that is nearest to another.</summary>
    public CanvasPoint NearestTo(CanvasPoint place) => new(Math.Clamp(place.X, X, Right), Math.Clamp(place.Y, Y, Bottom));

    /// <summary>Tells how far another is away, at least.</summary>
    public double AwayFrom(CanvasArea other)
    {
        var (across, down) = (Math.Max(0, Math.Max(other.X - Right, X - other.Right)), Math.Max(0, Math.Max(other.Y - Bottom, Y - other.Bottom)));
        return Math.Sqrt((across * across) + (down * down));
    }

    /// <summary>Gives what takes as much as both.</summary>
    public CanvasArea With(CanvasArea other)
    {
        var (x, y) = (Math.Min(X, other.X), Math.Min(Y, other.Y));
        return new CanvasArea(x, y, Math.Max(Right, other.Right) - x, Math.Max(Bottom, other.Bottom) - y);
    }
}
