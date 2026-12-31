// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using Barbatos.SecsGemStudio.App.Views;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation;
using Microsoft.Win32;

namespace Barbatos.SecsGemStudio.App.Services;

/// <summary>Asks for files with the dialogs of Windows, and everything else with one of its own.</summary>
internal sealed class StudioDialogs(IStudioTexts texts) : IStudioDialogs
{
    private string PackageKind => $"{texts["dialog.package-kind"]} (*{IProjectPackages.Extension})|*{IProjectPackages.Extension}";

    private static Window? Owner => System.Windows.Application.Current.MainWindow;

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

    public bool AskToGoOutside(string places) => AskWindow.Ask(
        Owner,
        AskKind.Warning,
        texts["dialog.go-outside.title"],
        texts["dialog.go-outside.text"],
        places,
        new AskAnswer(texts["dialog.go-outside.yes"], AnswerKind.Risky),
        new AskAnswer(texts["dialog.go-outside.no"], IsDefault: true)) == 0;

    public SaveAnswer AskToSave(string project) => AskWindow.Ask(
        Owner,
        AskKind.Question,
        texts["dialog.save-first.title"],
        texts.Fill("dialog.save-first.text", ("project", project)),
        string.Empty,
        new AskAnswer(texts["dialog.save-first.save"], AnswerKind.Good, IsDefault: true),
        new AskAnswer(texts["dialog.save-first.discard"]),
        new AskAnswer(texts["dialog.cancel"])) switch
    {
        0 => SaveAnswer.Save,
        1 => SaveAnswer.Discard,
        _ => SaveAnswer.Cancel,
    };

    public bool AskToOverwrite(string files) => AskWindow.Ask(
        Owner,
        AskKind.Warning,
        texts["dialog.overwrite.title"],
        texts["dialog.overwrite.text"],
        files,
        new AskAnswer(texts["dialog.overwrite.yes"], AnswerKind.Risky),
        new AskAnswer(texts["dialog.cancel"], IsDefault: true)) == 0;

    public string? AskWhatToCallArrangement(string name) => WhatToCallArrangement(texts, name).AskForText(Owner);

    /// <summary>Makes the window that asks for the name of an arrangement and does not show it.</summary>
    internal static AskWindow WhatToCallArrangement(IStudioTexts texts, string name) => AskWindow.MakeForText(
        texts["dialog.layout.title"],
        texts["dialog.layout.text"],
        name,
        new AskAnswer(texts["dialog.layout.yes"], AnswerKind.Good, IsDefault: true),
        new AskAnswer(texts["dialog.cancel"]));

    /// <remarks>What comes after an empty line are the words of whoever refused. Somebody may want to copy them.</remarks>
    public void Tell(string message)
    {
        var parts = message.Split("\n\n", 2);
        AskWindow.Ask(Owner, AskKind.Trouble, texts["dialog.trouble"], parts[0], parts.Length > 1 ? parts[1] : string.Empty, new AskAnswer(texts["dialog.close"], IsDefault: true));
    }

    private static string? Ask(FileDialog dialog) => dialog.ShowDialog(Owner) == true ? dialog.FileName : null;

    private static string? Ask(string title, string name)
    {
        var dialog = new OpenFolderDialog { Title = title, FolderName = name };
        return dialog.ShowDialog(Owner) == true ? dialog.FolderName : null;
    }
}
