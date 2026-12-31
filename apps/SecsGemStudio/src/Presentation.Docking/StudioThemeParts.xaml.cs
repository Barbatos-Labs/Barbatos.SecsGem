// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using AvalonDock.Layout;
using AvalonDock.Themes;

namespace Barbatos.SecsGemStudio.Presentation.Docking;

/// <summary>How the heads, the edges and the windows of the panels look: as the rest of Studio, and in its language.</summary>
internal sealed class StudioTheme() : DictionaryTheme(new StudioThemeParts());

/// <summary>What the theme is made of, with what its buttons do.</summary>
public partial class StudioThemeParts : ResourceDictionary
{
    /// <summary>Makes it.</summary>
    public StudioThemeParts() => InitializeComponent();

    private void OnTuck(object sender, RoutedEventArgs e) => Around(sender, (panels, page) => panels.TurnTuck(page));

    private void OnClose(object sender, RoutedEventArgs e) => ((LayoutAnchorable?)((Button)sender).Tag)?.Hide();

    private void OnDock(object sender, RoutedEventArgs e) => Around(sender, (panels, page) => panels.Dock(page));

    /// <summary>Does something with the panel that a button is about.</summary>
    private static void Around(object button, Action<DockedPanels, StudioPage> act)
    {
        if (((Button)button).Tag is LayoutAnchorable { Content: DockedPanel panel, Root.Manager.Parent: DockedPanels panels })
        {
            act(panels, panel.Page);
        }
    }
}
