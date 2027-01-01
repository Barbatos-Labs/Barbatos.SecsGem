// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.SecsGem.Links;

/// <summary>The clock of one end of a link. While that end waits for an answer, a fast one is careful.</summary>
/// <remarks>
/// <para>
/// The trace sees an answer when it is sent, and the one who asked has read it a moment later. A computer that is busy
/// makes that moment a few milliseconds, which are some seconds at a thousand times the speed: T6 ran out with the
/// answer lying there, and all links of a line were gone at once. What is told here is when the library puts its timer
/// away, and it does so when it has the answer.
/// </para>
/// <para>
/// A timer for an answer is made with its time and comes once. What comes again and again, as a Linktest does, is made
/// first and told its time later, so it does not count even if it has the same one.
/// </para>
/// </remarks>
/// <param name="clock">The clock of the run.</param>
/// <param name="pace">What keeps it from running ahead.</param>
/// <param name="timers">How long an answer may take on this link.</param>
internal sealed class LinkClock(TimeProvider clock, IRunPace pace, LinkTimers timers) : TimeProvider
{
    /// <inheritdoc/>
    public override long TimestampFrequency => clock.TimestampFrequency;

    /// <inheritdoc/>
    public override TimeZoneInfo LocalTimeZone => clock.LocalTimeZone;

    /// <inheritdoc/>
    public override long GetTimestamp() => clock.GetTimestamp();

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow() => clock.GetUtcNow();

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        if (period != Timeout.InfiniteTimeSpan || (dueTime != timers.T3 && dueTime != timers.T6))
        {
            return clock.CreateTimer(callback, state, dueTime, period);
        }

        // First this, or the clock may go past the timer before anybody has said that it must not.
        var care = pace.Careful(dueTime);
        return new ForAnswer(clock.CreateTimer(callback, state, dueTime, period), care);
    }

    /// <summary>A timer that runs until an answer is there.</summary>
    private sealed class ForAnswer(ITimer timer, IDisposable care) : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            care.Dispose();
            return timer.Change(dueTime, period);
        }

        public void Dispose()
        {
            timer.Dispose();
            care.Dispose();
        }

        public async ValueTask DisposeAsync()
        {
            await timer.DisposeAsync().ConfigureAwait(false);
            care.Dispose();
        }
    }
}
