// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Presentation.Finding;
using Barbatos.SecsGemStudio.Presentation.Updating;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Guides;

/// <summary>What is behind the question mark: the manual, the samples, the guide that was put away, and what somebody needs to report a fault.</summary>
public sealed partial class HelpViewModel : ObservableObject, IDisposable
{
    private readonly IStudioHelp _help;
    private readonly IStudioTexts _texts;
    private readonly ManualReader _manual;

    /// <summary>Makes it.</summary>
    public HelpViewModel(ShellViewModel shell, GuideViewModel guide, KeysViewModel keys, VersionsViewModel versions, IStudioHelp help, ManualReader manual, IStudioTexts texts)
    {
        (Shell, Guide, Keys, Versions, _help, _manual, _texts) = (shell, guide, keys, versions, help, manual, texts);
        _texts.Changed += OnLanguageChanged;
    }

    /// <summary>Gets what opens the samples.</summary>
    public ShellViewModel Shell { get; }

    /// <summary>Gets the guide.</summary>
    public GuideViewModel Guide { get; }

    /// <summary>Gets the sheet with the keys.</summary>
    public KeysViewModel Keys { get; }

    /// <summary>Gets what knows the other versions.</summary>
    public VersionsViewModel Versions { get; }

    /// <summary>Gets which version this is.</summary>
    public string Version => _texts.Fill("help.version", ("version", _help.Version));

    /// <inheritdoc/>
    public void Dispose() => _texts.Changed -= OnLanguageChanged;

    [RelayCommand]
    private void ShowManual() => _manual.Show("index");

    [RelayCommand]
    private void ShowLogs() => _help.ShowLogs();

    private void OnLanguageChanged(object? sender, EventArgs e) => OnPropertyChanged(nameof(Version));
}
