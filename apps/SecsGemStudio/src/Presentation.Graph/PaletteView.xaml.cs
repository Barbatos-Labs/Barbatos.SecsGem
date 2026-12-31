// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>Someone wants a step in the scenario.</summary>
public sealed class StepChosenEventArgs(PaletteItem item) : EventArgs
{
    /// <summary>Gets what kind.</summary>
    public PaletteItem Item => item;
}

/// <summary>The kinds of steps, to drag onto the canvas or to put after the one that is selected.</summary>
public partial class PaletteView : UserControl, IHasSearch
{
    /// <summary>Makes it.</summary>
    public PaletteView() => InitializeComponent();

    /// <inheritdoc/>
    public void BeginSearch()
    {
        SearchBox.Focus();
        SearchBox.SelectAll();
    }

    /// <summary>Occurs when somebody chose one without saying where it goes.</summary>
    public event EventHandler<StepChosenEventArgs>? Chosen;

    private static PaletteItem? ItemAt(object source) => (source as FrameworkElement)?.DataContext as PaletteItem;

    private void OnDoubleClick(object sender, MouseButtonEventArgs e) => Choose(ItemAt(e.OriginalSource));

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Choose((DataContext as PaletteViewModel)?.Selected);
            e.Handled = true;
        }
    }

    private void Choose(PaletteItem? item)
    {
        if (item is not null)
        {
            Chosen?.Invoke(this, new StepChosenEventArgs(item));
        }
    }
}
