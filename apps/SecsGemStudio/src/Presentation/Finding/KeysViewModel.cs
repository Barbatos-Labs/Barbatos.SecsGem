// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Barbatos.SecsGemStudio.Presentation.Finding;

/// <summary>A line of the sheet.</summary>
/// <param name="Keys">The key, or what somebody does with the mouse.</param>
/// <param name="Text">What comes of it.</param>
public sealed record KeyLine(string Keys, string Text);

/// <summary>Some lines of the sheet with a title.</summary>
public sealed record KeySection(string Title, IReadOnlyList<KeyLine> Lines);

/// <summary>The sheet with every key, and with what the mouse does.</summary>
public sealed partial class KeysViewModel(IStudioTexts texts) : ObservableObject
{
    /// <summary>Gets a value indicating whether it is to be seen.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; private set; }

    /// <summary>Gets the keys.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<KeySection> Sections { get; private set; } = [];

    /// <summary>Gets what the mouse does.</summary>
    [ObservableProperty]
    public partial KeySection? Mouse { get; private set; }

    /// <summary>Shows it, or puts it away.</summary>
    [RelayCommand]
    private void Toggle()
    {
        if (IsOpen)
        {
            Close();
            return;
        }

        Sections = [.. StudioKeys.All.Select(group => new KeySection(texts[$"keys.group.{group.Name}"], [.. group.Keys.Select(key => new KeyLine(key.Keys, texts[$"keys.{key.Name}"]))]))];
        Mouse = new KeySection(texts["keys.group.mouse"], [.. StudioKeys.Mouse.Select(name => new KeyLine(texts[$"keys.mouse.{name}.how"], texts[$"keys.mouse.{name}.what"]))]);
        IsOpen = true;
    }

    [RelayCommand]
    private void Close() => IsOpen = false;
}
