// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>A clock that goes faster or slower than the real one, or stands still.</summary>
/// <remarks>
/// Both ends of every link go by it, so T3 to T8, a Linktest and a delay in a scenario keep their proportions
/// whatever the speed is. Changing the speed keeps what has gone by, and moves every timer that has begun.
/// </remarks>
public sealed class SimulationClock : TimeProvider, IDisposable
{
    private static readonly TimeSpan LongestAlarm = TimeSpan.FromMilliseconds(int.MaxValue);

    private readonly Lock _gate = new();
    private readonly TimeProvider _real;
    private readonly DateTimeOffset _origin;
    private readonly SortedSet<Entry> _due = new(EntryOrder.Instance);
    private readonly ITimer _alarm;
    private long _realBase;
    private long _elapsed;
    private long _order;
    private double _speed;
    private bool _isPaused;
    private bool _isDisposed;

    /// <summary>Makes one that begins to go at once.</summary>
    /// <param name="real">The clock it goes by.</param>
    /// <param name="speed">How many of its seconds one real second is.</param>
    /// <param name="isPaused">Whether it stands still at first.</param>
    /// <exception cref="ArgumentOutOfRangeException">It cannot go at that speed.</exception>
    public SimulationClock(TimeProvider real, double speed = 1, bool isPaused = false)
    {
        _real = real;
        _speed = Checked(speed);
        _isPaused = isPaused;
        _origin = real.GetUtcNow();
        _realBase = real.GetTimestamp();
        _alarm = real.CreateTimer(static state => ((SimulationClock)state!).Ring(), this, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <inheritdoc/>
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <inheritdoc/>
    public override TimeZoneInfo LocalTimeZone => _real.LocalTimeZone;

    /// <summary>Gets when it began to go, on the real clock.</summary>
    public DateTimeOffset Origin => _origin;

    /// <summary>Gets how much of its time has gone by.</summary>
    public TimeSpan Elapsed
    {
        get
        {
            lock (_gate)
            {
                return new TimeSpan(Now());
            }
        }
    }

    /// <summary>Gets or sets how many of its seconds one real second is.</summary>
    /// <exception cref="ArgumentOutOfRangeException">It cannot go at that speed.</exception>
    public double Speed
    {
        get
        {
            lock (_gate)
            {
                return _speed;
            }
        }

        set
        {
            Checked(value);

            lock (_gate)
            {
                Rebase();
                _speed = value;
                SetAlarm();
            }
        }
    }

    /// <summary>Gets or sets a value indicating whether it stands still.</summary>
    public bool IsPaused
    {
        get
        {
            lock (_gate)
            {
                return _isPaused;
            }
        }

        set
        {
            lock (_gate)
            {
                Rebase();
                _isPaused = value;
                SetAlarm();
            }
        }
    }

    /// <inheritdoc/>
    public override long GetTimestamp() => Elapsed.Ticks;

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow() => _origin + Elapsed;

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ArgumentNullException.ThrowIfNull(callback);

        var timer = new Entry(this, callback, state);
        timer.Change(dueTime, period);
        return timer;
    }

    /// <summary>Stops it. No timer of it comes any more.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            _isDisposed = true;
            _due.Clear();
        }

        _alarm.Dispose();
    }

    private static double Checked(double speed)
        => RunRequest.IsSpeed(speed)
            ? speed
            : throw new ArgumentOutOfRangeException(nameof(speed), speed, $"A clock goes at {RunRequest.SlowestSpeed} to {RunRequest.FastestSpeed} times the real one.");

    private long Now()
        => _isPaused ? _elapsed : _elapsed + (long)(_real.GetElapsedTime(_realBase).Ticks * _speed);

    /// <summary>Keeps what has gone by, before something about the going changes.</summary>
    private void Rebase()
    {
        _elapsed = Now();
        _realBase = _real.GetTimestamp();
    }

    /// <summary>Has the real clock call when the first timer is due.</summary>
    private void SetAlarm()
    {
        if (_isDisposed)
        {
            return;
        }

        if (_isPaused || _due.Min is not { } first)
        {
            _alarm.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            return;
        }

        // Up to a whole millisecond: a real timer drops the rest, and would come too early again and again.
        var left = TimeSpan.FromTicks(Math.Max(0, first.Due - Now())) / _speed;
        var wait = left >= LongestAlarm ? LongestAlarm : TimeSpan.FromMilliseconds(Math.Ceiling(left.TotalMilliseconds));
        _alarm.Change(wait, Timeout.InfiniteTimeSpan);
    }

    private void Ring()
    {
        List<Entry>? due = null;

        lock (_gate)
        {
            if (_isDisposed || _isPaused)
            {
                return;
            }

            var now = Now();

            while (_due.Min is { } first && first.Due <= now)
            {
                _due.Remove(first);
                (due ??= []).Add(first);

                if (first.Period > 0)
                {
                    first.Due = Math.Max(first.Due + first.Period, now);
                    first.Order = ++_order;
                    _due.Add(first);
                }
            }

            SetAlarm();
        }

        // Each on its own, as the timers of the runtime do it: what one of them wakes may take its time.
        foreach (var timer in due ?? [])
        {
            ThreadPool.UnsafeQueueUserWorkItem(static timer => timer.Call(), timer, preferLocal: false);
        }
    }

    private sealed class Entry(SimulationClock clock, TimerCallback callback, object? state) : ITimer
    {
        private readonly ExecutionContext? _context = ExecutionContext.Capture();
        private bool _isDisposed;

        public long Due { get; set; }

        public long Order { get; set; }

        public long Period { get; private set; }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            Check(dueTime, nameof(dueTime));
            Check(period, nameof(period));

            lock (clock._gate)
            {
                if (_isDisposed || clock._isDisposed)
                {
                    return false;
                }

                clock._due.Remove(this);

                if (dueTime >= TimeSpan.Zero)
                {
                    Due = clock.Now() + Math.Min(dueTime.Ticks, long.MaxValue / 2);
                    Order = ++clock._order;
                    Period = Math.Max(0, period.Ticks);
                    clock._due.Add(this);
                }

                clock.SetAlarm();
                return true;
            }
        }

        public void Call()
        {
            if (_context is null)
            {
                callback(state);
            }
            else
            {
                ExecutionContext.Run(_context, static entry => ((Entry)entry!).CallHere(), this);
            }
        }

        public void Dispose()
        {
            lock (clock._gate)
            {
                _isDisposed = true;

                if (clock._due.Remove(this))
                {
                    clock.SetAlarm();
                }
            }
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }

        private static void Check(TimeSpan time, string name)
        {
            if (time < TimeSpan.Zero && time != Timeout.InfiniteTimeSpan)
            {
                throw new ArgumentOutOfRangeException(name, time, "A timer waits for a time that is not less than zero, or for ever.");
            }
        }

        private void CallHere() => callback(state);
    }

    private sealed class EntryOrder : IComparer<Entry>
    {
        public static EntryOrder Instance { get; } = new();

        public int Compare(Entry? x, Entry? y) => (x!.Due, x.Order).CompareTo((y!.Due, y.Order));
    }
}
