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

/// <summary>The lots on the floor. Those that stand still are one mesh for each look, however many there are, and only those on their way move.</summary>
internal sealed class LotDrawing
{
    private readonly Dictionary<LotLook, GeometryModel3D> _still = Enum.GetValues<LotLook>().ToDictionary(look => look, look => new GeometryModel3D { Material = Paints.Of(look) });
    private readonly List<(GeometryModel3D Model, TranslateTransform3D Place)> _moving = [];
    private readonly TranslateTransform _place = new();
    private readonly Model3DGroup _models = new();
    private IReadOnlyList<LotBox>? _shown;

    public LotDrawing()
    {
        foreach (var model in _still.Values)
        {
            _models.Children.Add(model);
        }

        Label = new TextBlock
        {
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(4, 0, 4, 1),
            Background = Paints.Plate,
            Foreground = Paints.BrushOf(LotLook.Followed),
            RenderTransform = _place,
            Visibility = Visibility.Hidden,
        };
    }

    public Model3D Model => _models;

    /// <summary>Gets the name of the one that somebody follows. The others have none: there can be a hundred of them.</summary>
    public TextBlock Label { get; }

    /// <summary>Shows them where they are.</summary>
    public void Show(FloorViewModel model)
    {
        if (_shown != model.Lots)
        {
            _shown = model.Lots;

            foreach (var (look, still) in _still)
            {
                var mesh = new MeshBuilder();

                foreach (var lot in _shown.Where(lot => lot.Look == look && !lot.IsMoving))
                {
                    mesh.Box(lot.To.X, lot.To.Height, lot.To.Z, FloorViewModel.LotSize, FloorViewModel.LotHeight, FloorViewModel.LotSize);
                }

                still.Geometry = mesh.Build();
            }
        }

        var used = 0;

        foreach (var lot in _shown.Where(lot => lot.IsMoving))
        {
            if (used == _moving.Count)
            {
                var place = new TranslateTransform3D();
                _moving.Add((new GeometryModel3D { Geometry = Shapes.Lot, Transform = place }, place));
                _models.Children.Add(_moving[^1].Model);
            }

            var (drawn, at) = (_moving[used++], model.PlaceOf(lot));
            drawn.Model.Material = Paints.Of(lot.Look);
            (drawn.Place.OffsetX, drawn.Place.OffsetY, drawn.Place.OffsetZ) = (at.X, at.Height, at.Z);
        }

        for (; used < _moving.Count; used++)
        {
            _moving[used].Model.Material = null;
        }

        var followed = _shown.FirstOrDefault(lot => lot is { Look: LotLook.Followed, IsAtWork: false });
        Label.Visibility = followed is null ? Visibility.Hidden : Visibility.Visible;

        if (followed is not null)
        {
            var at = model.PlaceOf(followed);
            var on = model.Camera.Project(at.X, at.Height + FloorViewModel.LotHeight, at.Z);
            Label.Text = followed.Lot;
            (_place.X, _place.Y) = (Math.Round(on.X + 8), Math.Round(on.Y - 20));
        }
    }
}
