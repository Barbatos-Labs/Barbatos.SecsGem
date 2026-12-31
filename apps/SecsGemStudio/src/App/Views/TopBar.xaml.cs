// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using Barbatos.SecsGemStudio.Presentation.Menus;
using Barbatos.Wpf.Aquarius.Composition;
using Menu = Barbatos.SecsGemStudio.Presentation.Graph.Menu;

namespace Barbatos.SecsGemStudio.App.Views;

/// <summary>The files, the steps back, the run and the language.</summary>
public partial class TopBar : UserControl
{
    /// <summary>Makes it.</summary>
    public TopBar() => InitializeComponent();

    private void OnView(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        Menu.Show(((IMenuSource)Setup.Resolve(typeof(ViewMenu))!).MenuFor(null), button, new Point(0, button.ActualHeight));
    }
}
