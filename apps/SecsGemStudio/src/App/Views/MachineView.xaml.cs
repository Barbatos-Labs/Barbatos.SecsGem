// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Barbatos.SecsGemStudio.Presentation.Dragging;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Machines;

namespace Barbatos.SecsGemStudio.App.Views;

/// <summary>What the machine has, in tables.</summary>
public partial class MachineView : UserControl
{
    private DefinitionRow? _aimed;

    /// <summary>Makes it.</summary>
    public MachineView() => InitializeComponent();

    /// <summary>The row with the keyboard is the one that the button removes.</summary>
    private void OnRowFocused(object sender, KeyboardFocusChangedEventArgs e) => ((DataGridRow)sender).IsSelected = true;

    /// <summary>Whoever has looked for it wants to see it, and not that there are forty others.</summary>
    private void OnRowSelected(object sender, SelectionChangedEventArgs e)
    {
        // What is chosen in a cell of a row comes by here as well.
        if (sender == e.OriginalSource && sender is DataGrid { SelectedItem: { } row } grid)
        {
            grid.ScrollIntoView(row);
        }
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (AimAt(sender, e) is { } aim)
        {
            DragSource.Say(aim, e);
        }
    }

    private void OnDragLeave(object sender, DragEventArgs e) => Mark(null);

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (AimAt(sender, e) is { } aim)
        {
            Mark(null);
            DragSource.Say(aim, e);
            Presentation.Graph.Menu.Drop(aim, (FrameworkElement)sender);
        }
    }

    private DropAim? AimAt(object sender, DragEventArgs e)
    {
        if (sender is not DataGrid { DataContext: DefinitionTable table } grid || DragSource.Of(e) is not { } what)
        {
            return null;
        }

        var row = grid.Items.OfType<DefinitionRow>().FirstOrDefault(row => grid.ItemContainerGenerator.ContainerFromItem(row) is DataGridRow { IsLoaded: true } seen && new Rect(seen.RenderSize).Contains(e.GetPosition(seen)));
        var aim = table.Aim(what, row);
        Mark(aim.IsGood ? row : null);
        return aim;
    }

    private void Mark(DefinitionRow? row)
    {
        _aimed?.IsAimedAt = false;
        _aimed = row;
        _aimed?.IsAimedAt = true;
    }
}
