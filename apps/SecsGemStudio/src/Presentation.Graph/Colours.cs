// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using Barbatos.SecsGemStudio.Domain.Graph;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>The colours that mean something: what a port carries, and what a step is about.</summary>
internal static class Colours
{
    private static readonly Dictionary<PortKind, Brush> Ports = new()
    {
        [PortKind.Flow] = Of("#E6EAF0"),
        [PortKind.Endpoint] = Of("#B58CFF"),
        [PortKind.Message] = Of("#F2994A"),
        [PortKind.Item] = Of("#F2D14A"),
        [PortKind.Value] = Of("#5AC8B0"),
    };

    private static readonly Dictionary<string, Brush> Categories = new(StringComparer.Ordinal)
    {
        ["flow"] = Of("#4A5568"),
        ["check"] = Of("#2F7D5B"),
        ["data"] = Of("#2C6E7F"),
        ["link"] = Of("#5B4B9A"),
        ["host"] = Of("#2B5FA8"),
        ["equipment"] = Of("#A3582B"),
        ["message"] = Of("#8A6D1F"),
        ["fault"] = Of("#9A2F3F"),
    };

    private static readonly Brush Unknown = Of("#7A3340");

    // Paper is light and has dark letters on it. A frame is a dark line with a light name.
    private static readonly Dictionary<CanvasColour, (Brush Paper, Brush Line)> Chosen = new()
    {
        [CanvasColour.Grey] = (Of("#CDD3DB"), Of("#66717F")),
        [CanvasColour.Yellow] = (Of("#F6E08C"), Of("#A17F1E")),
        [CanvasColour.Orange] = (Of("#F7BE85"), Of("#B4662A")),
        [CanvasColour.Pink] = (Of("#F2ADC8"), Of("#AD4C78")),
        [CanvasColour.Green] = (Of("#B1DDA5"), Of("#3C8557")),
        [CanvasColour.Blue] = (Of("#A6CEF3"), Of("#3872B8")),
    };

    public static Brush OfPort(PortKind kind) => Ports[kind];

    public static Brush OfCategory(string category) => Categories.GetValueOrDefault(category, Unknown);

    public static Brush OfPaper(CanvasColour colour) => Chosen.GetValueOrDefault(colour, Chosen[CanvasColour.Grey]).Paper;

    public static Brush OfLine(CanvasColour colour) => Chosen.GetValueOrDefault(colour, Chosen[CanvasColour.Grey]).Line;

    private static Brush Of(string colour)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colour));
        brush.Freeze();
        return brush;
    }
}

/// <summary>Gives the colour of what a port carries.</summary>
public sealed class PortBrushConverter : IValueConverter
{
    /// <summary>Gets the one there is.</summary>
    public static PortBrushConverter Instance { get; } = new();

    /// <inheritdoc/>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is PortKind kind ? Colours.OfPort(kind) : DependencyProperty.UnsetValue;

    /// <inheritdoc/>
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Gives the colour of what a step is about.</summary>
public sealed class CategoryBrushConverter : IValueConverter
{
    /// <summary>Gets the one there is.</summary>
    public static CategoryBrushConverter Instance { get; } = new();

    /// <inheritdoc/>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is string category ? Colours.OfCategory(category) : DependencyProperty.UnsetValue;

    /// <inheritdoc/>
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Gives the colour that somebody chose for a note, or for a frame if the parameter is <c>line</c>.</summary>
public sealed class CanvasColourConverter : IValueConverter
{
    /// <summary>Gets the one there is.</summary>
    public static CanvasColourConverter Instance { get; } = new();

    /// <summary>Gets all that there are to choose from.</summary>
    public static IReadOnlyList<CanvasColour> All { get; } = [CanvasColour.Yellow, CanvasColour.Orange, CanvasColour.Pink, CanvasColour.Green, CanvasColour.Blue, CanvasColour.Grey];

    /// <inheritdoc/>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => (value, parameter) switch
    {
        (CanvasColour colour, "name") => $"colour.{colour.ToString().ToLowerInvariant()}",
        (CanvasColour colour, "line") => Colours.OfLine(colour),
        (CanvasColour colour, _) => Colours.OfPaper(colour),
        _ => DependencyProperty.UnsetValue,
    };

    /// <inheritdoc/>
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
