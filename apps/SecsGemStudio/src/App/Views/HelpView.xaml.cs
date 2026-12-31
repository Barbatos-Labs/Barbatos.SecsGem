// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Barbatos.SecsGemStudio.App.Views;

/// <summary>What is behind the question mark.</summary>
public partial class HelpView : UserControl
{
    /// <summary>Makes it.</summary>
    public HelpView() => InitializeComponent();

    private void OnOpen(object sender, RoutedEventArgs e) => Menu.IsOpen = true;

    private void OnChosen(object sender, RoutedEventArgs e) => Menu.IsOpen = false;
}

/// <summary>Says no for yes.</summary>
public sealed class NotConverter : IValueConverter
{
    /// <summary>Gets the one there is.</summary>
    public static NotConverter Instance { get; } = new();

    /// <inheritdoc/>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is false;

    /// <inheritdoc/>
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is false;
}
