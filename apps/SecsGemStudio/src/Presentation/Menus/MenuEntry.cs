// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Graph;

namespace Barbatos.SecsGemStudio.Presentation.Menus;

/// <summary>A line of a menu, whichever menu shows it.</summary>
/// <remarks>What somebody can do is said here and not in a view, so that it is the same with a click on the right, with a key, and in a test.</remarks>
/// <param name="Title">What it says.</param>
/// <param name="Do">What it does, or null for one that only opens others, or that cannot be done now.</param>
public sealed record MenuEntry(string Title, Action? Do = null)
{
    /// <summary>Gets what stands between two groups of lines.</summary>
    public static MenuEntry Line { get; } = new(string.Empty);

    /// <summary>Gets what stands beside the title and is dimmer: a message, a number, or the key that does the same.</summary>
    public string Detail { get; init; } = string.Empty;

    /// <summary>Gets what is said about it to whoever waits over it.</summary>
    public string? Tip { get; init; }

    /// <summary>Gets the group of kinds of steps that it has the colour of, or null.</summary>
    public string? Category { get; init; }

    /// <summary>Gets the colour that it gives to something, or null.</summary>
    public CanvasColour? Colour { get; init; }

    /// <summary>Gets a value indicating whether it is so already.</summary>
    public bool IsChecked { get; init; }

    /// <summary>Gets the lines that it opens.</summary>
    public IReadOnlyList<MenuEntry> Children { get; init; } = [];

    /// <summary>Gets a value indicating whether somebody can choose it.</summary>
    public bool IsEnabled => Do is not null || Children.Count > 0;

    /// <summary>Gives the lines in groups with a line between two of them. A group with nothing in it leaves no trace.</summary>
    public static IReadOnlyList<MenuEntry> Groups(params IEnumerable<IEnumerable<MenuEntry>> groups)
    {
        ArgumentNullException.ThrowIfNull(groups);
        List<MenuEntry> all = [];

        foreach (var group in groups.Select(group => group.ToList()).Where(group => group.Count > 0))
        {
            if (all.Count > 0)
            {
                all.Add(Line);
            }

            all.AddRange(group);
        }

        return all;
    }
}
