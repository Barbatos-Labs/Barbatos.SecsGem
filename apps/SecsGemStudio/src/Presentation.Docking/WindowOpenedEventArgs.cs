// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;

namespace Barbatos.SecsGemStudio.Presentation.Docking;

/// <summary>Says that there is one more window.</summary>
/// <param name="window">The window.</param>
public sealed class WindowOpenedEventArgs(Window window) : EventArgs
{
    /// <summary>Gets the window.</summary>
    public Window Window { get; } = window;
}
