// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows.Media;
using System.Windows.Media.Media3D;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Presentation.Floor;

namespace Barbatos.SecsGemStudio.Presentation.TopDown;

/// <summary>The colours of the floor. A state changes by taking another one of these, and never by changing one.</summary>
internal static class Paints
{
    private static readonly Dictionary<LampState, Color> Lamps = new()
    {
        [LampState.Off] = Of(92, 100, 112),
        [LampState.Waiting] = Of(240, 190, 40),
        [LampState.Offline] = Of(240, 242, 245),
        [LampState.Local] = Of(70, 140, 255),
        [LampState.Ready] = Of(52, 199, 120),
        [LampState.Alarm] = Of(240, 72, 62),
    };

    private static readonly Dictionary<RouteLook, Material> Routes = new()
    {
        [RouteLook.Open] = Paint(Of(92, 100, 112)),
        [RouteLook.Connected] = Paint(Of(200, 160, 50)),
        [RouteLook.Selected] = Paint(Of(60, 160, 110)),
        [RouteLook.Broken] = Paint(Of(220, 80, 70)),
    };

    private static readonly Dictionary<PacketGroup, Color> Packets = new()
    {
        [PacketGroup.Connection] = Of(150, 160, 175),
        [PacketGroup.Data] = Of(90, 200, 176),
        [PacketGroup.Command] = Of(76, 154, 255),
        [PacketGroup.Event] = Of(242, 153, 74),
        [PacketGroup.Alarm] = Of(255, 90, 80),
        [PacketGroup.Error] = Of(230, 70, 170),
    };

    private static readonly Dictionary<EndpointArchetype, Material> Bodies = new()
    {
        [EndpointArchetype.Generic] = Paint(Of(148, 158, 172)),
        [EndpointArchetype.Etch] = Paint(Of(140, 160, 186)),
        [EndpointArchetype.Deposition] = Paint(Of(168, 156, 146)),
        [EndpointArchetype.Lithography] = Paint(Of(176, 168, 130)),
        [EndpointArchetype.Metrology] = Paint(Of(142, 168, 160)),
        [EndpointArchetype.Stocker] = Paint(Of(158, 148, 172)),
        [EndpointArchetype.Saw] = Paint(Of(150, 166, 178)),
        [EndpointArchetype.Bonder] = Paint(Of(160, 170, 148)),
        [EndpointArchetype.Press] = Paint(Of(150, 146, 160)),
        [EndpointArchetype.Marker] = Paint(Of(172, 150, 150)),
        [EndpointArchetype.Tester] = Paint(Of(146, 170, 176)),
        [EndpointArchetype.Printer] = Paint(Of(164, 164, 148)),
        [EndpointArchetype.Placer] = Paint(Of(144, 158, 182)),
        [EndpointArchetype.Oven] = Paint(Of(180, 152, 136)),
        [EndpointArchetype.WetBench] = Paint(Of(138, 172, 172)),
        [EndpointArchetype.Implanter] = Paint(Of(160, 150, 178)),
    };

    private static readonly Dictionary<LotLook, Color> Lots = new()
    {
        [LotLook.Usual] = Of(185, 165, 232),
        [LotLook.Hot] = Of(255, 196, 64),
        [LotLook.Held] = Of(240, 72, 62),
        [LotLook.Followed] = Of(120, 220, 255),
    };

    private static readonly Dictionary<LampState, Material> LampPaints = Lamps.ToDictionary(lamp => lamp.Key, lamp => Paint(lamp.Value));
    private static readonly Dictionary<PacketGroup, Material> PacketPaints = Packets.ToDictionary(packet => packet.Key, packet => Paint(packet.Value));
    private static readonly Dictionary<LampState, Brush> LampBrushes = Lamps.ToDictionary(lamp => lamp.Key, lamp => Brush(lamp.Value));
    private static readonly Dictionary<PacketGroup, Brush> PacketBrushes = Packets.ToDictionary(packet => packet.Key, packet => Brush(packet.Value));
    private static readonly Dictionary<LotLook, Material> LotPaints = Lots.ToDictionary(lot => lot.Key, lot => Paint(lot.Value));
    private static readonly Dictionary<LotLook, Brush> LotBrushes = Lots.ToDictionary(lot => lot.Key, lot => Brush(lot.Value));

    /// <summary>Gets what is behind a text, so that it can be read over a machine.</summary>
    public static Brush Plate { get; } = Brush(Color.FromArgb(200, 24, 27, 32));

    /// <summary>Gets what is behind the words about something that went wrong.</summary>
    public static Brush Strike { get; } = Brush(Color.FromArgb(230, 158, 44, 40));

    /// <summary>Gets the words about the lots of a machine.</summary>
    public static Brush LotWords { get; } = Brush(Of(185, 165, 232));

    public static Material Floor { get; } = Paint(Of(44, 50, 58));

    public static Material Grid { get; } = Paint(Of(58, 65, 75));

    public static Material Host { get; } = Paint(Of(96, 116, 150));

    public static Material Chosen { get; } = Paint(Of(76, 154, 255));

    /// <summary>Gets what lies under whatever the pointer is over.</summary>
    public static Material Pointed { get; } = Paint(Of(126, 138, 154));

    /// <summary>Gets how much of the work of a machine is done.</summary>
    public static Brush Work { get; } = Brush(Of(240, 190, 40));

    /// <summary>Gets how much of it there is.</summary>
    public static Brush WorkTrack { get; } = Brush(Color.FromArgb(90, 240, 190, 40));

    public static Material Of(LampState lamp) => LampPaints[lamp];

    public static Material Of(RouteLook look) => Routes[look];

    public static Material Of(PacketGroup group) => PacketPaints[group];

    public static Material Of(Endpoint endpoint) => endpoint.Role == EndpointRole.Host ? Host : Bodies[endpoint.Archetype];

    public static Brush BrushOf(LampState lamp) => LampBrushes[lamp];

    public static Brush BrushOf(PacketGroup group) => PacketBrushes[group];

    public static Material Of(LotLook look) => LotPaints[look];

    public static Brush BrushOf(LotLook look) => LotBrushes[look];

    private static Color Of(byte red, byte green, byte blue) => Color.FromRgb(red, green, blue);

    private static Material Paint(Color colour)
    {
        var material = new DiffuseMaterial(Brush(colour));
        material.Freeze();
        return material;
    }

    private static Brush Brush(Color colour)
    {
        var brush = new SolidColorBrush(colour);
        brush.Freeze();
        return brush;
    }
}
