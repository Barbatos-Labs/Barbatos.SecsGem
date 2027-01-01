// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;

namespace Barbatos.SecsGemStudio.App.Views;

/// <summary>A list and what there is to say about a line of it: beside each other, or one below the other where the panel is narrow.</summary>
/// <remarks>The first child is the list, and the second is the rest. What lies between them to change their sizes it makes itself.</remarks>
public sealed class TwoParts : Grid
{
    /// <summary>How low it may be before beside each other is better after all, however narrow.</summary>
    private const double Low = 260;

    private readonly GridSplitter _between = new() { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, Focusable = false };
    private bool? _isStacked;

    /// <summary>Makes it.</summary>
    public TwoParts()
    {
        foreach (var _ in Enumerable.Range(0, 3))
        {
            ColumnDefinitions.Add(new ColumnDefinition());
            RowDefinitions.Add(new RowDefinition());
        }

        _between.SetResourceReference(Control.BackgroundProperty, "Look.Line");
    }

    /// <summary>Gets or sets how wide it has to be for them to be beside each other.</summary>
    public double Wide { get; set; } = 640;

    /// <summary>Gets or sets how many times as wide the list is as the rest.</summary>
    public double Share { get; set; } = 3;

    /// <inheritdoc/>
    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);

        var isStacked = ActualWidth < Wide && ActualHeight > Low;

        // The first time it is asked both parts are there.
        if (_isStacked is null)
        {
            Children.Insert(1, _between);
        }

        if (isStacked != _isStacked)
        {
            _isStacked = isStacked;
            Place(isStacked);
        }
    }

    private void Place(bool isStacked)
    {
        var (none, line) = (new GridLength(0), new GridLength(4));
        var (columns, rows) = (ColumnDefinitions, RowDefinitions);
        columns[0].Width = new GridLength(Share, GridUnitType.Star);
        columns[0].MinWidth = isStacked ? 0 : 260;
        (columns[1].Width, columns[2].Width, columns[2].MinWidth) = isStacked ? (none, none, 0) : (line, new GridLength(1, GridUnitType.Star), 160);
        (rows[0].Height, rows[1].Height, rows[2].Height) = isStacked
            ? (new GridLength(3, GridUnitType.Star), line, new GridLength(2, GridUnitType.Star))
            : (new GridLength(1, GridUnitType.Star), none, none);
        _between.ResizeDirection = isStacked ? GridResizeDirection.Rows : GridResizeDirection.Columns;

        for (var number = 0; number < Children.Count; number++)
        {
            SetColumn(Children[number], isStacked ? 0 : number);
            SetRow(Children[number], isStacked ? number : 0);
        }
    }
}
