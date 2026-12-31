// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Barbatos.SecsGemStudio.Presentation.Projects;

namespace Barbatos.SecsGemStudio.App.Views;

/// <summary>The machines, links and scenarios.</summary>
public partial class ProjectView : UserControl
{
    /// <summary>Makes it.</summary>
    public ProjectView() => InitializeComponent();

    /// <summary>The keys are about the row that has the keyboard, which need not be the one that is selected.</summary>
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is not (FrameworkElement { DataContext: TreeRow row } and not TextBoxBase) || DataContext is not ProjectTreeViewModel tree)
        {
            return;
        }

        var command = (Keyboard.Modifiers, e.Key) switch
        {
            (ModifierKeys.None, Key.F2) => tree.RenameCommand,
            (ModifierKeys.None, Key.Delete) => tree.RemoveCommand,
            (ModifierKeys.Control, Key.D) => tree.DuplicateCommand,
            _ => null,
        };

        if (command is not null)
        {
            command.Execute(row);
            e.Handled = true;
        }
    }
}
