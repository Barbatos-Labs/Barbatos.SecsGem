// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Media;
using Barbatos.SecsGemStudio.Presentation.Floor;

namespace Barbatos.SecsGemStudio.Presentation.TopDown;

/// <summary>The factory from above, with what there is to press beside it.</summary>
public partial class TopDownView : UserControl
{
    /// <summary>Makes it.</summary>
    public TopDownView()
    {
        InitializeComponent();
        Legend.ItemsSource = Enum.GetValues<PacketGroup>().Select(group => new LegendRow($"floor.group.{group}", Paints.BrushOf(group)));
        LotLegend.ItemsSource = Enum.GetValues<LotLook>().Select(look => new LegendRow($"floor.lot.{look}", Paints.BrushOf(look)));
    }
}

/// <summary>A colour of a message or of a lot, and what it means.</summary>
/// <param name="Key">The key of the text.</param>
/// <param name="Brush">The colour.</param>
internal sealed record LegendRow(string Key, Brush Brush);
