// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>Keeps what is to be seen from far away as large on the screen as it is from near, up to a point.</summary>
public static class Steady
{
    /// <summary>The zoom of the canvas that an element is on. The element is drawn larger by as much as the canvas is smaller.</summary>
    public static readonly DependencyProperty ZoomProperty = DependencyProperty.RegisterAttached(
        "Zoom", typeof(double), typeof(Steady), new PropertyMetadata(1d, OnZoomChanged));

    /// <summary>Gets the zoom.</summary>
    public static double GetZoom(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (double)element.GetValue(ZoomProperty);
    }

    /// <summary>Sets the zoom.</summary>
    public static void SetZoom(DependencyObject element, double value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(ZoomProperty, value);
    }

    /// <summary>Gives how much larger something is to be drawn.</summary>
    internal static double Factor(double zoom, double most) => Math.Clamp(1 / Math.Max(zoom, 0.01), 1, most);

    private static void OnZoomChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var factor = Factor((double)e.NewValue, 3.2);
        ((UIElement)d).RenderTransform = factor == 1 ? Transform.Identity : new ScaleTransform(factor, factor);
    }
}

/// <summary>Gives a border that can be seen from far away: as many pixels as the parameter says, however small the canvas is.</summary>
public sealed class SteadyThicknessConverter : IValueConverter
{
    /// <summary>Gets the one there is.</summary>
    public static SteadyThicknessConverter Instance { get; } = new();

    /// <inheritdoc/>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => new Thickness((value is double zoom ? Steady.Factor(zoom, 4) : 1) * double.Parse((string)parameter, CultureInfo.InvariantCulture));

    /// <inheritdoc/>
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
