// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.
using System.Windows;
using System.Windows.Controls;
using AvalonDock.Controls;

namespace Barbatos.SecsGemStudio.Presentation.Docking;

/// <summary>The heads of the panels at a side. Each is as wide as what it says, for as long as there is room.</summary>
/// <remarks>AvalonDock makes all of them equally wide when they fit exactly, and then a long name is cut although there is room.</remarks>
public sealed class SideHeads : AnchorablePaneTabPanel
{
    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize) => Heads.Measure(this, availableSize);

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize) => Heads.Arrange(this, finalSize);
}

/// <summary>The heads of the panels in the middle, as those at a side.</summary>
/// <remarks>AvalonDock hides those that do not fit, and here nobody would know that they are there.</remarks>
public sealed class MiddleHeads : DocumentPaneTabPanel
{
    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize) => Heads.Measure(this, availableSize);

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize) => Heads.Arrange(this, finalSize);
}

/// <summary>How wide each head is.</summary>
internal static class Heads
{
    public static Size Measure(Panel panel, Size available)
    {
        foreach (UIElement head in panel.Children)
        {
            head.Measure(new Size(double.PositiveInfinity, available.Height));
        }

        var most = Most(panel, available.Width);
        var size = new Size();

        foreach (UIElement head in panel.Children)
        {
            if (head.DesiredSize.Width > most)
            {
                head.Measure(new Size(most, available.Height));
            }

            size = new Size(size.Width + head.DesiredSize.Width, Math.Max(size.Height, head.DesiredSize.Height));
        }

        return size;
    }

    public static Size Arrange(Panel panel, Size final)
    {
        var (left, most) = (0.0, Most(panel, final.Width));

        foreach (UIElement head in panel.Children)
        {
            var width = Math.Min(head.DesiredSize.Width, most);
            head.Arrange(new Rect(left, 0, width, final.Height));
            left += width;
        }

        return final;
    }

    /// <summary>Gets how wide the widest may be. Only the long ones get shorter, and a short one is still read.</summary>
    private static double Most(Panel panel, double available)
    {
        var (widths, room) = (panel.Children.Cast<UIElement>().Select(head => head.DesiredSize.Width).Order().ToList(), available);

        for (var index = 0; index < widths.Count; index++)
        {
            var each = room / (widths.Count - index);

            if (widths[index] > each + 0.01)
            {
                return Math.Max(each, 0);
            }

            room -= widths[index];
        }

        return double.PositiveInfinity;
    }
}
