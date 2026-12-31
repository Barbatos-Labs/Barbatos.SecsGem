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

/// <summary>Every key on one sheet, over the window. The keyboard stays where it was.</summary>
public partial class KeysView : UserControl
{
    // Whoever closes it goes on where they were.
    private IInputElement? _before;

    /// <summary>Makes it.</summary>
    public KeysView() => InitializeComponent();

    private void OnVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
        {
            _before = Keyboard.FocusedElement;
            Dispatcher.InvokeAsync(() => Keyboard.Focus(Sheet), DispatcherPriority.Input);
        }
        else
        {
            Keyboard.Focus(_before);
            _before = null;
        }
    }

    private void OnBeside(object sender, MouseButtonEventArgs e)
    {
        if (!Sheet.IsMouseOver)
        {
            (DataContext as KeysViewModel)?.CloseCommand.Execute(null);
        }
    }
}
