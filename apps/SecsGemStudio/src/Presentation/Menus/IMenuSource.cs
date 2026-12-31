// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Presentation.Menus;

/// <summary>Knows what somebody can do with what they click on with the right button.</summary>
/// <remarks>
/// It is no part of the view model of the list, because a menu does what other parts of the window do: a line of the
/// trace goes to the canvas, and a machine on the floor to its page.
/// </remarks>
public interface IMenuSource
{
    /// <summary>Gives the lines of the menu.</summary>
    /// <param name="about">The row that was clicked on, or null if it was beside all rows.</param>
    /// <returns>The lines, or none if there is no menu.</returns>
    IReadOnlyList<MenuEntry> MenuFor(object? about);
}
