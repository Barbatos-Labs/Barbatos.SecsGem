// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Media;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>A ring that empties while a step waits. Of a wait without an end there is only the ring.</summary>
public sealed class WaitRing : FrameworkElement
{
    /// <summary>How much of the wait is over, from 0 to 1.</summary>
    public static readonly DependencyProperty PartProperty = DependencyProperty.Register(
        nameof(Part), typeof(double), typeof(WaitRing), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Whether somebody knows the end.</summary>
    public static readonly DependencyProperty HasEndProperty = DependencyProperty.Register(
        nameof(HasEnd), typeof(bool), typeof(WaitRing), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>The colour of what is left.</summary>
    public static readonly DependencyProperty BrushProperty = DependencyProperty.Register(
        nameof(Brush), typeof(Brush), typeof(WaitRing), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>The colour of what is over.</summary>
    public static readonly DependencyProperty TrackProperty = DependencyProperty.Register(
        nameof(Track), typeof(Brush), typeof(WaitRing), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Gets or sets how much of the wait is over, from 0 to 1.</summary>
    public double Part
    {
        get => (double)GetValue(PartProperty);
        set => SetValue(PartProperty, value);
    }

    /// <summary>Gets or sets a value indicating whether somebody knows the end.</summary>
    public bool HasEnd
    {
        get => (bool)GetValue(HasEndProperty);
        set => SetValue(HasEndProperty, value);
    }

    /// <summary>Gets or sets the colour of what is left.</summary>
    public Brush Brush
    {
        get => (Brush)GetValue(BrushProperty);
        set => SetValue(BrushProperty, value);
    }

    /// <summary>Gets or sets the colour of what is over.</summary>
    public Brush Track
    {
        get => (Brush)GetValue(TrackProperty);
        set => SetValue(TrackProperty, value);
    }

    /// <inheritdoc/>
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);

        const double Thick = 3;
        var radius = (Math.Min(ActualWidth, ActualHeight) - Thick) / 2;

        if (radius <= 0)
        {
            return;
        }

        var middle = new Point(ActualWidth / 2, ActualHeight / 2);
        drawingContext.DrawEllipse(null, new Pen(Track, Thick), middle, radius, radius);
        var left = HasEnd ? 1 - Math.Clamp(Part, 0, 1) : 0;

        if (left >= 0.999)
        {
            drawingContext.DrawEllipse(null, new Pen(Brush, Thick), middle, radius, radius);
        }
        else if (left > 0)
        {
            // From the top, and shorter with the hand of a clock.
            var arc = new StreamGeometry();

            using (var pen = arc.Open())
            {
                pen.BeginFigure(At(1 - left), isFilled: false, isClosed: false);
                pen.ArcTo(At(1), new Size(radius, radius), 0, left > 0.5, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: false);
            }

            arc.Freeze();
            drawingContext.DrawGeometry(null, new Pen(Brush, Thick), arc);
        }

        Point At(double part)
        {
            var angle = part * 2 * Math.PI;
            return new Point(middle.X + (radius * Math.Sin(angle)), middle.Y - (radius * Math.Cos(angle)));
        }
    }
}
