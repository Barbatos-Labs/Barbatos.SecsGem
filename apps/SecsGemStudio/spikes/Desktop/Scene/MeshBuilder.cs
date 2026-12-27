// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace Barbatos.SecsGemStudio.Spikes.Desktop.Scene;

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

    /// <summary>Adds a box that stands at a height, without the bottom that nobody sees.</summary>
    public MeshBuilder Box(double centreX, double bottom, double centreZ, double width, double height, double depth)
    {
        foreach (var (normal, corners) in Faces)
        {
            var first = _mesh.Positions.Count;

            foreach (var (x, y, z) in corners)
            {
                _mesh.Positions.Add(new Point3D(centreX + ((x - 0.5) * width), bottom + (y * height), centreZ + ((z - 0.5) * depth)));
                _mesh.Normals.Add(normal);
            }

            foreach (var index in (ReadOnlySpan<int>)[0, 1, 2, 0, 2, 3])
            {
                _mesh.TriangleIndices.Add(first + index);
            }
        }

        return this;
    }

    /// <summary>Adds a flat strip on the floor along one axis.</summary>
    public MeshBuilder Strip(Point3D from, Point3D to, double width)
        => Box((from.X + to.X) / 2, from.Y, (from.Z + to.Z) / 2, Math.Abs(to.X - from.X) + width, 0.02, Math.Abs(to.Z - from.Z) + width);

    public MeshGeometry3D Build()
    {
        _mesh.Freeze();
        return _mesh;
    }

    public static Material Paint(byte red, byte green, byte blue)
    {
        var material = new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(red, green, blue)));
        material.Freeze();
        return material;
    }
}
