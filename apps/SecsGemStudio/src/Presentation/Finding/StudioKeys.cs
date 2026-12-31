// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;

namespace Barbatos.SecsGemStudio.Presentation.Finding;

/// <summary>A key, or several, and what it does.</summary>
/// <param name="Name">What it does, by its name in the texts.</param>
/// <param name="Keys">The key as it is written: "Ctrl+Shift+S".</param>
public sealed record StudioKey(string Name, string Keys);

/// <summary>The keys of one place.</summary>
/// <param name="Name">Which place, by its name in the texts.</param>
/// <param name="Keys">Its keys, those first that somebody needs first.</param>
public sealed record StudioKeyGroup(string Name, ValueList<StudioKey> Keys);

/// <summary>All the keys that Studio has.</summary>
/// <remarks>
/// The sheet behind the question mark, the finder and the manual say the same because they all have it from here. A
/// test holds this list against the keys that the window really takes.
/// </remarks>
public static class StudioKeys
{
    /// <summary>Gets them, by where they do something.</summary>
    public static ValueList<StudioKeyGroup> All { get; } =
    [
        new("run",
        [
            new("run", "F5"),
            new("pause", "F6"),
            new("step", "F10"),
            new("run-to", "Ctrl+F10"),
            new("breakpoint", "F9"),
            new("stop", "Shift+F5"),
        ]),
        new("drawing",
        [
            new("add-step", "Space"),
            new("find-step", "Ctrl+F"),
            new("find-next", "F3, Shift+F3"),
            new("go", "Ctrl+← ↑ ↓ →"),
            new("move", "← ↑ ↓ →"),
            new("note", "N"),
            new("write", "F2"),
            new("show-all", "F"),
            new("duplicate", "Ctrl+D"),
            new("select-all", "Ctrl+A"),
            new("copy", "Ctrl+C"),
            new("paste", "Ctrl+V"),
            new("frame", "Ctrl+G"),
            new("no-frame", "Ctrl+Shift+G"),
            new("delete", "Delete"),
        ]),
        new("window",
        [
            new("find", "Ctrl+K"),
            new("keys", "?"),
            new("manual", "F1"),
            new("menu", "Shift+F10"),
            new("next-scenario", "Ctrl+Tab"),
            new("scenario-before", "Ctrl+Shift+Tab"),
            new("undo", "Ctrl+Z"),
            new("redo", "Ctrl+Y"),
            new("save", "Ctrl+S"),
            new("save-as", "Ctrl+Shift+S"),
            new("open", "Ctrl+O"),
            new("new", "Ctrl+N"),
        ]),
        new("floor",
        [
            new("floor-all", "Home"),
            new("floor-selected", "F"),
            new("floor-move", "← ↑ ↓ →"),
            new("floor-zoom", "+, −"),
        ]),
    ];

    /// <summary>Gets what somebody can do with the mouse in the drawing, by the names in the texts.</summary>
    public static ValueList<string> Mouse { get; } = ["drop", "line", "insert", "copy", "select", "cut", "push", "menu", "pan", "zoom", "double"];
}
