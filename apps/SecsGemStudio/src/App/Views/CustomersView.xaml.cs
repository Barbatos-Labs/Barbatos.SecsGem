// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;

namespace Barbatos.SecsGemStudio.App.Views;

/// <summary>The customers, and what is different for the one that is shown.</summary>
public partial class CustomersView : UserControl
{
    /// <summary>Makes it.</summary>
    public CustomersView() => InitializeComponent();

    /// <summary>Occurs when somebody goes to what a difference is about.</summary>
    public event EventHandler? Opened;

    private void OnGoTo(object sender, RoutedEventArgs e) => Opened?.Invoke(this, EventArgs.Empty);
}
