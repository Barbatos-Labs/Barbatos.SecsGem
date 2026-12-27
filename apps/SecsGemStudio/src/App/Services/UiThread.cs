// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows.Threading;
using Barbatos.SecsGemStudio.Presentation;

namespace Barbatos.SecsGemStudio.App.Services;

/// <summary>The thread of the window.</summary>
internal sealed class UiThread(Dispatcher dispatcher) : IUiThread
{
    /// <remarks>What comes from elsewhere waits behind the mouse, the keyboard and the drawing, so that a fast run does not take the window away.</remarks>
    public Task InvokeAsync(Action action)
    {
        if (dispatcher.CheckAccess())
        {
            action();
            return Task.CompletedTask;
        }

        return dispatcher.InvokeAsync(action, DispatcherPriority.Background).Task;
    }
}
