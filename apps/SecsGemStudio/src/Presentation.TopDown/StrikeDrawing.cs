// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Presentation.Floor;

namespace Barbatos.SecsGemStudio.Presentation.TopDown;

/// <summary>A place for what goes wrong on a link because the scenario wants that. It is used again for the next.</summary>
internal sealed class StrikeDrawing
{
    private const double Line = 24;

    private readonly TranslateTransform _place = new();
    private readonly TextBlock _text = new() { FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White };
    private Strike? _shown;

    public StrikeDrawing() => Label = new Border
    {
        Background = Paints.Strike,
        CornerRadius = new CornerRadius(4),
        Padding = new Thickness(7, 1, 7, 3),
        RenderTransform = _place,
        Child = _text,
    };

    public Border Label { get; }

    /// <summary>Shows what went wrong where it did.</summary>
    /// <param name="strike">What it was.</param>
    /// <param name="text">What to say about it.</param>
    /// <param name="at">Where on the floor.</param>
    /// <param name="camera">Where from.</param>
    /// <param name="line">How many others are there already.</param>
    public void Show(Strike strike, string text, FloorPoint at, TopDownCamera camera, int line)
    {
        if (_shown != strike)
        {
            (_shown, _text.Text) = (strike, $"×  {text}");
            Label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        }

        // Below the link: the names of the messages are above it. At its end it goes, and does not vanish.
        var on = camera.Project(at.X, 0, at.Z);
        (_place.X, _place.Y) = (Math.Round(on.X - (Label.DesiredSize.Width / 2)), Math.Round(on.Y + 10 + (line * Line)));
        Label.Opacity = Math.Clamp((Strike.Shown - strike.Age) / (Strike.Shown / 4), 0, 1);
        Label.Visibility = Visibility.Visible;
    }

    /// <summary>Shows nothing.</summary>
    public void Hide() => (_shown, Label.Visibility) = (null, Visibility.Hidden);
}
