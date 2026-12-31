// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Messages;

namespace Barbatos.SecsGemStudio.App.Views;

/// <summary>The messages of the standards, and those that the project keeps.</summary>
public partial class MessagesView : UserControl, IHasSearch
{
    /// <summary>Makes it.</summary>
    public MessagesView() => InitializeComponent();

    /// <inheritdoc/>
    public void BeginSearch()
    {
        SearchBox.Focus();
        SearchBox.SelectAll();
    }

    private void OnKeptKeyDown(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is not (FrameworkElement { DataContext: KeptRow row } and not TextBoxBase) || DataContext is not MessagesViewModel messages || Keyboard.Modifiers != ModifierKeys.None)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.F2:
                row.BeginWriting();
                e.Handled = true;
                break;

            case Key.Delete:
                messages.Remove(row);
                e.Handled = true;
                break;
        }
    }
}
