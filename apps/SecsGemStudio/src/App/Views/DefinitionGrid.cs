// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Barbatos.SecsGemStudio.Presentation.Dragging;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Machines;

namespace Barbatos.SecsGemStudio.App.Views;

/// <summary>A table to write in: what a machine has, or the steps of a route.</summary>
public sealed class DefinitionGrid : DataGrid
{
    private DefinitionRow? _aimed;

    /// <summary>Gets or sets a value indicating whether the rows are in an order that matters, so that keys move them.</summary>
    public bool HasOrder { get; set; }

    /// <summary>Gets or sets a value indicating whether all of it is in sight, so that the wheel turns the page that it is on.</summary>
    public bool IsPartOfPage { get; set; }

    private DefinitionTable? Table => DataContext as DefinitionTable;

    /// <summary>Whoever has looked for a row wants to see it, and not that there are forty others.</summary>
    protected override void OnSelectionChanged(SelectionChangedEventArgs e)
    {
        base.OnSelectionChanged(e);

        // What is chosen in a cell of a row comes by here as well.
        if (e?.OriginalSource == this && SelectedItem is { } row)
        {
            ScrollIntoView(row);
        }
    }

    /// <summary>The row with the keyboard is the one that the buttons are for.</summary>
    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnGotKeyboardFocus(e);

        if (e.OriginalSource is DependencyObject part && ContainerFromElement(part) is DataGridRow row)
        {
            row.IsSelected = true;
        }
    }

    /// <inheritdoc/>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        // In a list to choose from these keys open it.
        if (HasOrder && Keyboard.Modifiers == ModifierKeys.Alt && e.SystemKey is Key.Up or Key.Down && e.OriginalSource is TextBox && Table is { Selected: { } row } table)
        {
            var move = e.SystemKey == Key.Up ? table.MoveUpCommand : table.MoveDownCommand;

            if (move.CanExecute(null))
            {
                move.Execute(null);
                Dispatcher.InvokeAsync(
                    () => (ItemContainerGenerator.ContainerFromItem(row) as DataGridRow)?.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)),
                    DispatcherPriority.Loaded);
            }

            e.Handled = true;
        }

        base.OnPreviewKeyDown(e);
    }

    /// <inheritdoc/>
    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        if (IsPartOfPage && VisualTreeHelper.GetParent(this) is UIElement page)
        {
            e.Handled = true;
            page.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent, Source = this });
        }

        base.OnPreviewMouseWheel(e);
    }

    /// <inheritdoc/>
    protected override void OnPreviewDragOver(DragEventArgs e)
    {
        if (AimAt(e) is { } aim)
        {
            DragSource.Say(aim, e);
        }
    }

    /// <inheritdoc/>
    protected override void OnPreviewDragLeave(DragEventArgs e) => Mark(null);

    /// <inheritdoc/>
    protected override void OnPreviewDrop(DragEventArgs e)
    {
        if (AimAt(e) is { } aim)
        {
            Mark(null);
            DragSource.Say(aim, e);
            Presentation.Graph.Menu.Drop(aim, this);
        }
    }

    private DropAim? AimAt(DragEventArgs e)
    {
        if (Table is not { } table || DragSource.Of(e) is not { } what)
        {
            return null;
        }

        var row = Items.OfType<DefinitionRow>().FirstOrDefault(row => ItemContainerGenerator.ContainerFromItem(row) is DataGridRow { IsLoaded: true } seen && new Rect(seen.RenderSize).Contains(e.GetPosition(seen)));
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
