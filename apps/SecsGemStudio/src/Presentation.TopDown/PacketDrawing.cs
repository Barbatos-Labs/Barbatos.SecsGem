// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Barbatos.SecsGemStudio.Presentation.Floor;

namespace Barbatos.SecsGemStudio.Presentation.TopDown;

/// <summary>A place for one message in the picture. It is used again for another one when that has arrived.</summary>
internal sealed class PacketDrawing
{
    private readonly GeometryModel3D _model = new();
    private readonly TranslateTransform3D _place = new();
    private readonly TranslateTransform _labelPlace = new();
    private Packet? _shown;

    public PacketDrawing()
    {
        _model.Transform = _place;
        Label = new TextBlock
        {
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(4, 0, 4, 1),
            Background = Paints.Plate,
            RenderTransform = _labelPlace,
            Visibility = Visibility.Hidden,
        };
    }

    public Model3D Model => _model;

    public TextBlock Label { get; }

    /// <summary>Shows a message where it is.</summary>
    /// <param name="packet">The message.</param>
    /// <param name="at">Where it is on the floor.</param>
    /// <param name="camera">Where its name is to be put, or null if it is one too many to be read.</param>
    public void Show(Packet packet, FloorPoint at, TopDownCamera? camera)
    {
        if (_shown != packet)
        {
            _shown = packet;
            _model.Geometry = packet.Count == 1 ? Shapes.Packet : Shapes.ManyPackets;
            _model.Material = Paints.Of(packet.Group);
            (Label.Text, Label.Foreground) = (packet.Text, Paints.BrushOf(packet.Group));
        }

        (_place.OffsetX, _place.OffsetZ) = (at.X, at.Z);
        Label.Visibility = camera is null ? Visibility.Hidden : Visibility.Visible;

        if (camera is not null)
        {
            var on = camera.Project(at.X, 0.5, at.Z - 0.3);
            (_labelPlace.X, _labelPlace.Y) = (Math.Round(on.X + 8), Math.Round(on.Y - 22));
        }
    }

    /// <summary>Shows nothing. A model without a paint is not drawn.</summary>
    public void Hide()
    {
        if (_shown is not null)
        {
            (_shown, _model.Material, Label.Visibility) = (null, null, Visibility.Hidden);
        }
    }
}
