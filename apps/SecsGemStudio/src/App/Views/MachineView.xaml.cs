// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows.Controls;
using System.Windows.Input;

namespace Barbatos.SecsGemStudio.App.Views;

/// <summary>What the machine has, in tables.</summary>
public partial class MachineView : UserControl
{
    /// <summary>Makes it.</summary>
    public MachineView() => InitializeComponent();

    /// <summary>The row with the keyboard is the one that the button removes.</summary>
    private void OnRowFocused(object sender, KeyboardFocusChangedEventArgs e) => ((DataGridRow)sender).IsSelected = true;
}
