// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Presentation.Menus;

namespace Barbatos.SecsGemStudio.Presentation.Dragging;

/// <summary>What happens if somebody lets go here.</summary>
/// <param name="Text">What the label beside the pointer says of it, or why nothing happens.</param>
/// <param name="Ways">What can become of it. One is done at once, and among several somebody chooses.</param>
public sealed record DropAim(string Text, IReadOnlyList<MenuEntry> Ways)
{
    /// <summary>Gets a value indicating whether it can be let go here.</summary>
    public bool IsGood => Ways.Count > 0;
}
