// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Presentation.Floor;

/// <summary>The way of a link over the floor, from the host to the machine.</summary>
public sealed class FloorRoute
{
    /// <summary>Makes one.</summary>
    /// <param name="points">Where it turns, with both ends. Two of them in the same place count as one.</param>
    public FloorRoute(params IEnumerable<FloorPoint> points)
    {
        List<FloorPoint> turns = [];

        foreach (var point in points)
        {
            if (turns.Count == 0 || turns[^1].To(point) > 1e-6)
            {
                turns.Add(point);
            }
        }

        Points = turns;
        Length = turns.Zip(turns.Skip(1), (from, to) => from.To(to)).Sum();
        Area = turns.Aggregate(new FloorArea(double.MaxValue, double.MaxValue, double.MinValue, double.MinValue), (area, point) => area.With(new(point.X, point.Z, point.X, point.Z)));
    }

    /// <summary>Gets where it turns, with both ends.</summary>
    public IReadOnlyList<FloorPoint> Points { get; }

    /// <summary>Gets how long it is.</summary>
    public double Length { get; }

    /// <summary>Gets the part of the floor that it is in.</summary>
    public FloorArea Area { get; }

    /// <summary>Gives the place after a part of the way.</summary>
    /// <param name="part">Nought is at the host, and one at the machine.</param>
    public FloorPoint At(double part)
    {
        var left = Math.Clamp(part, 0, 1) * Length;

        for (var turn = 1; turn < Points.Count; turn++)
        {
            var (from, to) = (Points[turn - 1], Points[turn]);
            var leg = from.To(to);

            if (left <= leg)
            {
                return Between(from, to, left / leg);
            }

            left -= leg;
        }

        return Points[^1];
    }

    /// <summary>Gives how far a point is from the nearest place of it.</summary>
    public double DistanceTo(FloorPoint point)
    {
        var nearest = Points[0].To(point);

        for (var turn = 1; turn < Points.Count; turn++)
        {
            var (from, to) = (Points[turn - 1], Points[turn]);
            var leg = from.To(to);
            var part = (((point.X - from.X) * (to.X - from.X)) + ((point.Z - from.Z) * (to.Z - from.Z))) / (leg * leg);
            nearest = Math.Min(nearest, Between(from, to, Math.Clamp(part, 0, 1)).To(point));
        }

        return nearest;
    }

    private static FloorPoint Between(FloorPoint from, FloorPoint to, double part)
        => new(from.X + ((to.X - from.X) * part), from.Z + ((to.Z - from.Z) * part));
}
