// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Presentation;

/// <summary>The thread that the window belongs to.</summary>
/// <remarks>A run and an agent work on threads of their own, and what a window shows is changed on its own.</remarks>
public interface IUiThread
{
    /// <summary>Does something on it: at once if this is it, or else when it gets there.</summary>
    /// <returns>A task that is done when that is.</returns>
    Task InvokeAsync(Action action);
}
