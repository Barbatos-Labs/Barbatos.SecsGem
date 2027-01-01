// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows.Media.Media3D;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Presentation.Floor;

namespace Barbatos.SecsGemStudio.Presentation.TopDown;

/// <summary>What everything on the floor looks like. Each shape is there once, however many machines have it.</summary>
internal static class Shapes
{
    private const double Size = FloorPlan.MachineSize;

    private static readonly Dictionary<EndpointArchetype, MeshGeometry3D> Machines = new()
    {
        [EndpointArchetype.Generic] = new MeshBuilder().Box(0, 0, 0, Size, 1, Size).Box(0, 1, -0.2, 1.4, 0.15, 1.2).Build(),

        // Two chambers beside a transfer module.
        [EndpointArchetype.Etch] = new MeshBuilder().Box(0, 0, 0.45, Size, 0.9, 1.1).Box(-0.5, 0, -0.55, 0.9, 1.2, 0.9).Box(0.5, 0, -0.55, 0.9, 1.2, 0.9).Build(),

        // A tall furnace behind a low front.
        [EndpointArchetype.Deposition] = new MeshBuilder().Box(0, 0, 0.4, Size, 0.7, 1.2).Box(0, 0, -0.6, 1.4, FloorPlan.Height, 0.8).Build(),

        // One long block with its light source.
        [EndpointArchetype.Lithography] = new MeshBuilder().Box(-0.3, 0, 0, 1.4, 1.1, Size).Box(0.7, 0, 0.3, 0.6, 0.6, 1.4).Box(-0.3, 1.1, -0.4, 0.7, 0.25, 0.7).Build(),

        // Low, with a column in the middle.
        [EndpointArchetype.Metrology] = new MeshBuilder().Box(0, 0, 0, Size, 0.5, Size).Box(0, 0.5, 0, 0.9, 0.7, 0.9).Build(),

        // A rack in three bays.
        [EndpointArchetype.Stocker] = new MeshBuilder().Box(-0.7, 0, 0, 0.55, FloorPlan.Height, Size).Box(0, 0, 0, 0.55, FloorPlan.Height, Size).Box(0.7, 0, 0, 0.55, FloorPlan.Height, Size).Build(),

        // A spindle under a hood, over a table.
        [EndpointArchetype.Saw] = new MeshBuilder().Box(0, 0, 0, Size, 0.6, Size).Box(-0.3, 0.6, -0.3, 1.2, 0.6, 1.1).Build(),

        // A bridge over its table.
        [EndpointArchetype.Bonder] = new MeshBuilder().Box(0, 0, 0, Size, 0.55, Size).Box(-0.8, 0.55, -0.2, 0.3, 0.65, 1).Box(0.5, 0.55, -0.2, 0.3, 0.65, 1).Box(-0.15, 1.05, -0.2, 1.6, 0.25, 0.5).Build(),

        // Two plates with four columns between them.
        [EndpointArchetype.Press] = new MeshBuilder().Box(0, 0, 0, Size, 0.35, Size).Box(-0.7, 0.35, -0.7, 0.25, 0.8, 0.25).Box(0.7, 0.35, -0.7, 0.25, 0.8, 0.25).Box(-0.7, 0.35, 0.5, 0.25, 0.8, 0.25).Box(0, 1.1, -0.1, 1.8, 0.3, 1.6).Build(),

        // A low cabin with the laser on its roof.
        [EndpointArchetype.Marker] = new MeshBuilder().Box(0, 0, 0, Size, 0.8, 1.6).Box(0, 0.8, -0.1, 0.5, 0.6, 0.5).Build(),

        // A cabinet beside the head that the units are put under.
        [EndpointArchetype.Tester] = new MeshBuilder().Box(-0.5, 0, 0, 0.9, 1.3, Size).Box(0.55, 0, 0.1, 0.9, 0.7, 1.7).Box(0.35, 0.95, -0.2, 0.8, 0.3, 0.8).Build(),

        // A flat box with its stencil in a slit.
        [EndpointArchetype.Printer] = new MeshBuilder().Box(0, 0, 0, Size, 0.75, 1.5).Box(0, 0.75, -0.2, 1.5, 0.15, 0.9).Build(),

        // Reels in front of and behind its gantry.
        [EndpointArchetype.Placer] = new MeshBuilder().Box(0, 0, 0, Size, 0.9, 1.1).Box(0, 0.9, 0, 1.7, 0.3, 0.45).Box(0, 0, 0.8, 1.6, 0.5, 0.35).Box(0, 0, -0.8, 1.6, 0.5, 0.35).Build(),

        // A long tunnel with its two chimneys.
        [EndpointArchetype.Oven] = new MeshBuilder().Box(0, 0, 0, Size, 0.85, 1.2).Box(-0.6, 0.85, -0.2, 0.3, 0.55, 0.3).Box(0.6, 0.85, -0.2, 0.3, 0.55, 0.3).Build(),

        // Three tanks in a row.
        [EndpointArchetype.WetBench] = new MeshBuilder().Box(0, 0, -0.7, Size, 1.1, 0.5).Box(-0.68, 0, 0.3, 0.6, 0.6, 1.2).Box(0, 0, 0.3, 0.6, 0.6, 1.2).Box(0.68, 0, 0.3, 0.6, 0.6, 1.2).Build(),

        // The source, the beam line and the chamber.
        [EndpointArchetype.Implanter] = new MeshBuilder().Box(-0.65, 0, -0.5, 0.7, 1.2, 0.9).Box(0, 0.3, -0.5, 1, 0.35, 0.4).Box(0.5, 0, 0.2, 1, 1, 1.5).Build(),
    };

    /// <summary>Gets a host: a low desk.</summary>
    public static MeshGeometry3D Host { get; } = new MeshBuilder()
        .Box(0, 0, 0, FloorPlan.HostWidth, 0.7, FloorPlan.HostDepth)
        .Box(0, 0.8, 0, FloorPlan.HostWidth - 0.5, 0.15, FloorPlan.HostDepth - 0.5)
        .Build();

    /// <summary>Gets the band around a host that has the colour of its links.</summary>
    public static MeshGeometry3D HostLamp { get; } = new MeshBuilder().Box(0, 0.7, 0, FloorPlan.HostWidth + 0.04, 0.1, FloorPlan.HostDepth + 0.04).Build();

    /// <summary>Gets the lamp of a machine.</summary>
    public static MeshGeometry3D Lamp { get; } = new MeshBuilder().Box(0.8, 0, 0.8, 0.3, FloorPlan.Height + 0.3, 0.3).Build();

    /// <summary>Gets a message.</summary>
    public static MeshGeometry3D Packet { get; } = new MeshBuilder().Box(0, 0.08, 0, 0.4, 0.35, 0.4).Build();

    /// <summary>Gets many messages in one.</summary>
    public static MeshGeometry3D ManyPackets { get; } = new MeshBuilder().Box(0, 0.08, 0, 0.7, 0.6, 0.7).Build();

    /// <summary>Gets a lot that is on its way.</summary>
    public static MeshGeometry3D Lot { get; } = new MeshBuilder().Box(0, 0, 0, FloorViewModel.LotSize, FloorViewModel.LotHeight, FloorViewModel.LotSize).Build();

    /// <summary>Gets a machine.</summary>
    public static MeshGeometry3D Of(Endpoint endpoint) => endpoint.Role == EndpointRole.Host ? Host : Machines[endpoint.Archetype];
}
