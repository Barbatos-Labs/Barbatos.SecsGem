// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using Barbatos.SecsGemStudio.Presentation;
using Microsoft.Win32;

namespace Barbatos.SecsGemStudio.App.Services;

/// <summary>Asks with the dialogs of Windows.</summary>
internal sealed class StudioDialogs(IStudioTexts texts) : IStudioDialogs
{
    private const string Title = "SecsGemStudio";

    private static Window Owner => System.Windows.Application.Current.MainWindow;

    public string? AskWhatToOpen() => Ask(texts["dialog.open-title"], string.Empty);

    public string? AskWhereToSave(string name) => Ask(texts["dialog.save-title"], name);

    public SaveAnswer AskToSave(string project)
        => MessageBox.Show(Owner, texts.Fill("dialog.save-first", ("project", project)), Title, MessageBoxButton.YesNoCancel, MessageBoxImage.Question) switch
        {
            MessageBoxResult.Yes => SaveAnswer.Save,
            MessageBoxResult.No => SaveAnswer.Discard,
            _ => SaveAnswer.Cancel,
        };

    public bool AskToOverwrite(string files)
        => MessageBox.Show(Owner, texts.Fill("dialog.overwrite", ("files", files)), Title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;

    public void Tell(string message) => MessageBox.Show(Owner, message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);

    private static string? Ask(string title, string name)
    {
        var dialog = new OpenFolderDialog { Title = title, FolderName = name };
        return dialog.ShowDialog(Owner) == true ? dialog.FolderName : null;
    }
}
