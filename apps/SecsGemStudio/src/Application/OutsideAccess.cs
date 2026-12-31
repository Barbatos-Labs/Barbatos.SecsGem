// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Running;

/// <summary>The switch, for as long as Studio is open.</summary>
internal sealed class OutsideAccess : IOutsideAccess
{
    private int _isAllowed;

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public bool IsAllowed
    {
        get => Volatile.Read(ref _isAllowed) != 0;
        set
        {
            if (Interlocked.Exchange(ref _isAllowed, value ? 1 : 0) != (value ? 1 : 0))
            {
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}
