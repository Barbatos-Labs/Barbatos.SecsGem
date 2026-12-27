// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows.Media.Media3D;
using Barbatos.SecsGemStudio.Presentation.Floor;

namespace Barbatos.SecsGemStudio.Presentation.TopDown;

/// <summary>Boxes put together into one mesh, which is frozen and shared by everything that looks like it.</summary>
internal sealed class MeshBuilder
{
    // A face is its normal and the four corners seen from outside, against the clock.
    private static readonly (Vector3D Normal, (int X, int Y, int Z)[] Corners)[] Faces =
    [
        (new(0, 1, 0), [(0, 1, 1), (1, 1, 1), (1, 1, 0), (0, 1, 0)]),
        (new(0, 0, 1), [(0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1)]),
        (new(0, 0, -1), [(1, 0, 0), (0, 0, 0), (0, 1, 0), (1, 1, 0)]),
        (new(1, 0, 0), [(1, 0, 1), (1, 0, 0), (1, 1, 0), (1, 1, 1)]),
        (new(-1, 0, 0), [(0, 0, 0), (0, 0, 1), (0, 1, 1), (0, 1, 0)]),
    ];

    private readonly MeshGeometry3D _mesh = new();

    /// <summary>Adds a box, without the bottom that nobody sees.</summary>
    /// <param name="x">Where its middle is, to the right.</param>
    /// <param name="bottom">How high it begins.</param>
    /// <param name="z">Where its middle is, towards who is looking.</param>
    /// <param name="width">How wide it is.</param>
    /// <param name="height">How high it is.</param>
    /// <param name="depth">How deep it is.</param>
    public MeshBuilder Box(double x, double bottom, double z, double width, double height, double depth)
    {
        foreach (var (normal, corners) in Faces)
        {
            var first = _mesh.Positions.Count;

            foreach (var corner in corners)
            {
                _mesh.Positions.Add(new Point3D(x + ((corner.X - 0.5) * width), bottom + (corner.Y * height), z + ((corner.Z - 0.5) * depth)));
                _mesh.Normals.Add(normal);
            }

            foreach (var index in (ReadOnlySpan<int>)[0, 1, 2, 0, 2, 3])
            {
                _mesh.TriangleIndices.Add(first + index);
            }
        }

        return this;
    }

    /// <summary>Adds a plate over a part of the floor.</summary>
    public MeshBuilder Plate(FloorArea area, double bottom, double height)
        => Box(area.Centre.X, bottom, area.Centre.Z, area.Width, height, area.Depth);

    /// <summary>Adds a way over the floor, as a flat strip.</summary>
    /// <param name="way">The way.</param>
    /// <param name="width">How wide the strip is.</param>
    /// <param name="bottom">How high it lies.</param>
    /// <param name="dash">How long each piece is, or nought for a strip without gaps.</param>
    public MeshBuilder Strip(FloorRoute way, double width, double bottom, double dash = 0)
    {
        foreach (var (from, to) in way.Points.Zip(way.Points.Skip(1)))
        {
            var length = from.To(to);
            var pieces = dash > 0 ? Math.Max(1, (int)(length / dash / 2)) : 1;

            for (var piece = 0; piece < pieces; piece++)
            {
                var (one, other) = dash > 0 ? ((piece * 2 * dash) / length, Math.Min(1, ((piece * 2) + 1) * dash / length)) : (0, 1);
                var (left, right) = (from.X + ((to.X - from.X) * one), from.X + ((to.X - from.X) * other));
                var (back, front) = (from.Z + ((to.Z - from.Z) * one), from.Z + ((to.Z - from.Z) * other));
                Plate(new FloorArea(Math.Min(left, right), Math.Min(back, front), Math.Max(left, right), Math.Max(back, front)).Grown(width / 2), bottom, 0.02);
            }
        }

        return this;
    }

    /// <summary>Gives the mesh. Nothing can be added any more.</summary>
    public MeshGeometry3D Build()
    {
        _mesh.Freeze();
        return _mesh;
    }
}
