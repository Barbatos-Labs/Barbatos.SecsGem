// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Presentation;

/// <summary>What is selected. It belongs to the thread of the window.</summary>
internal sealed class Selection : ISelection
{
    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public Selected? Current { get; private set; }

    /// <inheritdoc/>
    public void Select(Selected? selected)
    {
        if (Current != selected)
        {
            Current = selected;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
