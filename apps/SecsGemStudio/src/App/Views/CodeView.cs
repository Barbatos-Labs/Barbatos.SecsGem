// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.App.Views;

/// <summary>A 2D code as it is printed: dark cells on white, each of them as large as the others to the pixel, so that a telephone can read it from the screen.</summary>
public sealed class CodeView : FrameworkElement
{
    /// <summary>The code.</summary>
    public static readonly DependencyProperty CodeProperty = DependencyProperty.Register(
        nameof(Code),
        typeof(PrintedCode),
        typeof(CodeView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Gets or sets the code.</summary>
    public PrintedCode? Code
    {
        get => (PrintedCode?)GetValue(CodeProperty);
        set => SetValue(CodeProperty, value);
    }

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

    /// <inheritdoc/>
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);

        if (Code is not { } code)
        {
            return;
        }

        var pixel = 1 / VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var cell = Math.Max(1, Math.Floor(Math.Min(ActualWidth / code.Width, ActualHeight / code.Height) / pixel)) * pixel;
        var (width, height) = (code.Width * cell, code.Height * cell);
        var (left, top) = (Math.Round((ActualWidth - width) / 2 / pixel) * pixel, Math.Round((ActualHeight - height) / 2 / pixel) * pixel);
        var dark = new StreamGeometry();

        using (var draw = dark.Open())
        {
            for (var y = 0; y < code.Height; y++)
            {
                for (var x = 0; x < code.Width; x++)
                {
                    // Neighbours are drawn in one: between two of them there would be a thin line of white.
                    var first = x;

                    while (x < code.Width && code.IsDark(x, y))
                    {
                        x++;
                    }

                    if (x > first)
                    {
                        draw.BeginFigure(new Point(left + (first * cell), top + (y * cell)), isFilled: true, isClosed: true);
                        draw.PolyLineTo(
                            [new Point(left + (x * cell), top + (y * cell)), new Point(left + (x * cell), top + ((y + 1) * cell)), new Point(left + (first * cell), top + ((y + 1) * cell))],
                            isStroked: false,
                            isSmoothJoin: false);
                    }
                }
            }
        }

        dark.Freeze();
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
        drawingContext.DrawRectangle(Brushes.White, null, new Rect(left, top, width, height));
        drawingContext.DrawGeometry(Brushes.Black, null, dark);
    }
}
