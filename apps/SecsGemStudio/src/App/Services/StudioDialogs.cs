// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using Barbatos.SecsGemStudio.Presentation;
using Barbatos.SecsGemStudio.Editing;
using Microsoft.Win32;

namespace Barbatos.SecsGemStudio.App.Services;

/// <summary>Asks with the dialogs of Windows.</summary>
internal sealed class StudioDialogs(IStudioTexts texts) : IStudioDialogs
{
    private const string Title = "SecsGemStudio";

    private string PackageKind => $"{texts["dialog.package-kind"]} (*{IProjectPackages.Extension})|*{IProjectPackages.Extension}";

    private static Window Owner => System.Windows.Application.Current.MainWindow;

    public string? AskWhatToOpen() => Ask(texts["dialog.open-title"], string.Empty);

    public string? AskWhereToSave(string name) => Ask(texts["dialog.save-title"], name);

    public string? AskWhichPackage() => Ask(new OpenFileDialog { Title = texts["dialog.package-title"], Filter = PackageKind });

    public string? AskWhereToExport(string name, string? agent = null)
    {
        // A name of a project or a customer can have what no file can.
        name = string.Concat(name.Split(Path.GetInvalidFileNameChars()));
        var title = agent is null ? texts["dialog.export-title"] : texts.Fill("dialog.export-asked", ("agent", agent));
        return Ask(new SaveFileDialog { Title = title, Filter = PackageKind, FileName = name, DefaultExt = IProjectPackages.Extension, AddExtension = true });
    }

    public bool AskToGoOutside(string places)
        => MessageBox.Show(Owner, texts.Fill("dialog.go-outside", ("places", places)), Title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;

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

    private static string? Ask(FileDialog dialog) => dialog.ShowDialog(Owner) == true ? dialog.FileName : null;

    private static string? Ask(string title, string name)
    {
        var dialog = new OpenFolderDialog { Title = title, FolderName = name };
        return dialog.ShowDialog(Owner) == true ? dialog.FolderName : null;
    }
}
