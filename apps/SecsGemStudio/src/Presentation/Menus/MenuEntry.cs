// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Presentation.Menus;

/// <summary>A line of a menu, whichever menu shows it.</summary>
/// <remarks>What somebody can do is said here and not in a view, so that it is the same with a click on the right, with a key, and in a test.</remarks>
/// <param name="Title">What it says.</param>
/// <param name="Do">What it does, or null for one that only opens others.</param>
public sealed record MenuEntry(string Title, Action? Do = null)
{
    /// <summary>Gets what stands beside the title and is dimmer: a message, or a number.</summary>
    public string Detail { get; init; } = string.Empty;

    /// <summary>Gets what is said about it to whoever waits over it.</summary>
    public string? Tip { get; init; }

    /// <summary>Gets the group of kinds of steps that it has the colour of, or null.</summary>
    public string? Category { get; init; }
}
