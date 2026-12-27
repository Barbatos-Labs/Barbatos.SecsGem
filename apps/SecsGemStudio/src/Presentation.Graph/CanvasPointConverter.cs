// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Barbatos.SecsGemStudio.Domain.Graph;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>Goes between a place of the project, which knows no window, and a place or a size of one.</summary>
public sealed class CanvasPointConverter : IValueConverter
{
    /// <summary>Gets the one there is.</summary>
    public static CanvasPointConverter Instance { get; } = new();

    /// <inheritdoc/>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is CanvasPoint point ? new Point(point.X, point.Y) : DependencyProperty.UnsetValue;

    /// <inheritdoc/>
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        Point point => new CanvasPoint(point.X, point.Y),
        Size size => new CanvasPoint(size.Width, size.Height),
        _ => DependencyProperty.UnsetValue,
    };
}
