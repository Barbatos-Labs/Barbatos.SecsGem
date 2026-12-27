// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using Microsoft.Extensions.Time.Testing;

namespace Barbatos.SecsGem.Gem.UnitTests;

/// <summary>A clock that knows which timers nobody has disposed of, because one that is left behind does nothing else to be seen.</summary>
internal sealed class CountingClock : FakeTimeProvider
{
    private readonly ConcurrentDictionary<ITimer, TimeSpan> _running = [];

    /// <summary>Counts the timers that still run at a period.</summary>
    internal int Running(TimeSpan period) => _running.Values.Count(one => one == period);

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new Counted(this, base.CreateTimer(callback, state, dueTime, period));

        _running[timer] = period;

        return timer;
    }

    private sealed class Counted(CountingClock clock, ITimer timer) : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => timer.Change(dueTime, period);

        public void Dispose()
        {
            clock._running.TryRemove(this, out _);
            timer.Dispose();
        }

        public ValueTask DisposeAsync()
        {
            clock._running.TryRemove(this, out _);
            return timer.DisposeAsync();
        }
    }
}
