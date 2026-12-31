// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Barbatos.SecsGemStudio.Presentation.Finding;

namespace Barbatos.SecsGemStudio.App.Views;

/// <summary>One field for everything, over the window.</summary>
public partial class FinderView : UserControl
{
    // Whoever closes it goes on where they were.
    private IInputElement? _before;

    /// <summary>Makes it.</summary>
    public FinderView() => InitializeComponent();

    private FinderViewModel? Finder => DataContext as FinderViewModel;

    private void OnVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
        {
            _before = Keyboard.FocusedElement;

            // It has a place only after the layout, and takes no keyboard before.
            Dispatcher.InvokeAsync(
                () =>
                {
                    Keyboard.Focus(Box);
                    Box.SelectAll();
                },
                DispatcherPriority.Input);
        }
        else
        {
            Keyboard.Focus(_before);
            _before = null;
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Down:
                Move(1);
                break;

            case Key.Up:
                Move(-1);
                break;

            case Key.PageDown:
                Move(10);
                break;

            case Key.PageUp:
                Move(-10);
                break;

            case Key.Enter:
                Finder?.ChooseCommand.Execute(null);
                break;

            case Key.Escape:
                Finder?.CloseCommand.Execute(null);
                break;

            // The keyboard stays in the field: there is nowhere else to go.
            case Key.Tab:
                break;

            default:
                return;
        }

        e.Handled = true;
    }

    private void Move(int by)
    {
        if (Rows.Items.Count > 0)
        {
            Rows.SelectedIndex = Math.Clamp(Rows.SelectedIndex + by, 0, Rows.Items.Count - 1);
            Rows.ScrollIntoView(Rows.SelectedItem);
        }
    }

    private void OnRowClick(object sender, MouseButtonEventArgs e)
    {
        // A piece of a text is no element of the picture, and has its row all the same.
        if (((e.OriginalSource as FrameworkElement)?.DataContext ?? (e.OriginalSource as FrameworkContentElement)?.DataContext) is Found found)
        {
            Finder?.ChooseCommand.Execute(found);
        }
    }

    private void OnBeside(object sender, MouseButtonEventArgs e)
    {
        if (!Sheet.IsMouseOver)
        {
            Finder?.CloseCommand.Execute(null);
        }
    }
}
