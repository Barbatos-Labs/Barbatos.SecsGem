// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.SecsGem.Links;

/// <summary>A place where what goes over a cable waits while the cable is out and nobody has noticed.</summary>
internal sealed class Passage
{
    private readonly Lock _gate = new();
    private TaskCompletionSource? _held;

    public bool IsHeld
    {
        get
        {
            lock (_gate)
            {
                return _held is not null;
            }
        }
    }

    /// <summary>Lets nothing through any more.</summary>
    public void Hold()
    {
        lock (_gate)
        {
            _held ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    /// <summary>Lets through what waits, and what comes.</summary>
    public void Release()
    {
        TaskCompletionSource? held;

        lock (_gate)
        {
            (held, _held) = (_held, null);
        }

        held?.SetResult();
    }

    /// <summary>Waits until the way is free.</summary>
    public Task PassAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return _held?.Task.WaitAsync(cancellationToken) ?? Task.CompletedTask;
        }
    }
}
