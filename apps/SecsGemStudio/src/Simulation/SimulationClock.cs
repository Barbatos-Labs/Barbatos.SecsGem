// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>A clock that goes faster or slower than the real one, or stands still.</summary>
/// <remarks>
/// <para>
/// Both ends of every link go by it, so T3 to T8, a Linktest and a delay in a scenario keep their proportions
/// whatever the speed is. Changing the speed keeps what has gone by, and moves every timer that has begun.
/// </para>
/// <para>
/// Faster than <see cref="RunRequest.CarefulSpeed"/> it goes by steps, and only while nobody has anything to do: from
/// one timer to the next, and never past one. While a node works or a message waits for its answer it goes at the
/// careful speed. So a shift is over in half a minute, and no answer is late because of that.
/// </para>
/// </remarks>
public sealed class SimulationClock : TimeProvider, IRunPace, IDisposable
{
    private static readonly TimeSpan LongestAlarm = TimeSpan.FromMilliseconds(int.MaxValue);

    // For how long nothing may have happened before a fast clock goes on. What woke somebody may not have come to the one
    // who has to do with it yet, and neither of them says so.
    private static readonly TimeSpan Quiet = TimeSpan.FromMicroseconds(200);

    // For how long it waits for a queue of the runtime that others fill as well.
    private static readonly TimeSpan LongestQueue = TimeSpan.FromMilliseconds(20);

    // What is not worth sleeping for.
    private static readonly TimeSpan ShortestSleep = TimeSpan.FromMilliseconds(2);

    // How long it sleeps at the most. It is only there to be looked at then.
    private static readonly TimeSpan LongestSleep = TimeSpan.FromMilliseconds(15);

    private readonly Lock _gate = new();
    private readonly TimeProvider _real;
    private readonly DateTimeOffset _origin;
    private readonly SortedSet<Entry> _due = new(EntryOrder.Instance);
    private readonly ITimer _alarm;
    private long _realBase;
    private long _elapsed;
    private long _order;
    private double _speed;
    private int _busy;
    private long _lastActivity;

    private AutoResetEvent? _wake;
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
        SetPump();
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
                SetPump();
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
                SetPump();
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

    /// <summary>Says that something is being done until what this gives is disposed.</summary>
    public IDisposable Working() => new Work(this);

    /// <inheritdoc/>
    public IDisposable Careful(TimeSpan atMost)
    {
        var work = new Work(this);
        work.EndAfter(atMost);
        return work;
    }

    /// <summary>Says that something has just happened, and that somebody may have to do because of it.</summary>
    public void Touch() => Volatile.Write(ref _lastActivity, _real.GetTimestamp());

    /// <summary>Stops it. No timer of it comes any more.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _due.Clear();
            _wake?.Set();
        }

        _alarm.Dispose();
    }

    private static double Checked(double speed)
        => RunRequest.IsSpeed(speed)
            ? speed
            : throw new ArgumentOutOfRangeException(nameof(speed), speed, $"A clock goes at {RunRequest.SlowestSpeed} to {RunRequest.FastestSpeed} times the real one.");

    /// <summary>Gets a value indicating whether it goes by steps while nobody has to do.</summary>
    private bool IsFast => _speed > RunRequest.CarefulSpeed;

    /// <summary>Gets a value indicating whether it goes by steps now.</summary>
    private bool IsStepping => IsFast && _busy == 0;

    /// <summary>Gets how fast it goes while it does not go by steps.</summary>
    private double Rate => Math.Min(_speed, RunRequest.CarefulSpeed);

    private long Now()
        => _isPaused || IsStepping ? _elapsed : _elapsed + (long)(_real.GetElapsedTime(_realBase).Ticks * Rate);

    /// <summary>Keeps what has gone by, before something about the going changes.</summary>
    private void Rebase()
    {
        _elapsed = Now();
        _realBase = _real.GetTimestamp();
    }

    /// <summary>Has a fast clock go on by itself.</summary>
    private void SetPump()
    {
        if (IsFast && _wake is null && !_isDisposed)
        {
            // No timer of a computer is as fine as this has to be, and on Windows it is not even nearly so.
            _wake = new AutoResetEvent(initialState: false);
            new Thread(Pump) { IsBackground = true, Name = "Simulation clock" }.UnsafeStart(_wake);
        }
    }

    private void Begin()
    {
        Touch();

        if (IsStepping && !_isPaused)
        {
            Rebase();
            _busy++;
            SetAlarm();
        }
        else
        {
            _busy++;
        }
    }

    private void End()
    {
        Touch();

        if (_busy == 1 && IsFast && !_isPaused)
        {
            Rebase();
            _busy--;
            SetAlarm();
        }
        else
        {
            _busy--;
        }
    }

    /// <summary>Has the real clock call when the first timer is due.</summary>
    private void SetAlarm()
    {
        if (_isDisposed)
        {
            return;
        }

        if (IsStepping)
        {
            _wake!.Set();
        }

        if (_isPaused || IsStepping || _due.Min is not { } first)
        {
            _alarm.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            return;
        }

        // Up to a whole millisecond: a real timer drops the rest, and would come too early again and again.
        var left = TimeSpan.FromTicks(Math.Max(0, first.Due - Now())) / Rate;
        var wait = left >= LongestAlarm ? LongestAlarm : TimeSpan.FromMilliseconds(Math.Ceiling(left.TotalMilliseconds));
        _alarm.Change(wait, Timeout.InfiniteTimeSpan);
    }

    private void Ring()
    {
        List<Entry> due;

        lock (_gate)
        {
            if (_isDisposed || _isPaused || IsStepping)
            {
                return;
            }

            due = TakeDue(Now());
            SetAlarm();
        }

        Call(due);
    }

    /// <summary>Goes by steps, on a thread of its own, for as long as it is a fast one.</summary>
    private void Pump(object? state)
    {
        using var wake = (AutoResetEvent)state!;

        while (true)
        {
            TimeSpan wait;
            List<Entry> due;

            lock (_gate)
            {
                if (_isDisposed)
                {
                    return;
                }

                wait = Step(out due);
            }

            Call(due);

            if (wait == Timeout.InfiniteTimeSpan)
            {
                wake.WaitOne();
            }
            else if (wait > ShortestSleep)
            {
                // It may sleep longer than it is told, and is awake in time.
                wake.WaitOne(wait - (ShortestSleep / 2));
            }
            else
            {
                Thread.SpinWait(20);
            }
        }
    }

    /// <summary>Goes as far as it can by now.</summary>
    /// <returns>For how long nothing can come of another try.</returns>
    /// <remarks>
    /// It goes from what happened last, and does not make up for the time that the others needed: a timer that goes with
    /// an answer has to be as far away as its seconds say, or it runs out while the answer is being read.
    /// </remarks>
    private TimeSpan Step(out List<Entry> due)
    {
        due = [];

        if (_isPaused || !IsStepping)
        {
            return Timeout.InfiniteTimeSpan;
        }

        var quiet = _real.GetElapsedTime(Math.Max(_realBase, Volatile.Read(ref _lastActivity)));

        if (quiet < Quiet || (quiet < LongestQueue && ThreadPool.PendingWorkItemCount > 0))
        {
            return TimeSpan.Zero;
        }

        var goal = _elapsed + (long)(quiet.Ticks * _speed);

        if (_due.Min is not { } first)
        {
            (_elapsed, _realBase) = (goal, _real.GetTimestamp());
            return LongestSleep;
        }

        if (first.Due <= goal)
        {
            _elapsed = Math.Max(_elapsed, first.Due);
            due = TakeDue(_elapsed);
            return TimeSpan.Zero;
        }

        // What is there to be looked at goes on in between, and what somebody waits for comes when it is time.
        (_elapsed, _realBase) = (goal, _real.GetTimestamp());
        var left = TimeSpan.FromTicks((long)((first.Due - goal) / _speed));
        return left < LongestSleep ? left : LongestSleep;
    }

    /// <summary>Takes the timers that are due. From here to the end of what they call there is somebody who has to do.</summary>
    private List<Entry> TakeDue(long now)
    {
        var due = new List<Entry>();

        while (_due.Min is { } first && first.Due <= now)
        {
            _due.Remove(first);
            due.Add(first);

            if (first.Period > 0)
            {
                first.Due = Math.Max(first.Due + first.Period, now);
                first.Order = ++_order;
                _due.Add(first);
            }
        }

        for (var count = due.Count; count > 0; count--)
        {
            Begin();
        }

        return due;
    }

    private static void Call(List<Entry> due)
    {
        // Each on its own, as the timers of the runtime do it: what one of them wakes may take its time.
        foreach (var timer in due)
        {
            ThreadPool.UnsafeQueueUserWorkItem(static timer => timer.Call(), timer, preferLocal: false);
        }
    }

    /// <summary>Something that is being done.</summary>
    private sealed class Work : IDisposable
    {
        private readonly SimulationClock _clock;
        private ITimer? _limit;
        private bool _isOver;

        public Work(SimulationClock clock)
        {
            _clock = clock;

            lock (clock._gate)
            {
                clock.Begin();
            }
        }

        public void EndAfter(TimeSpan time)
        {
            var limit = _clock.CreateTimer(static work => ((Work)work!).Dispose(), this, time, Timeout.InfiniteTimeSpan);

            lock (_clock._gate)
            {
                if (!_isOver)
                {
                    _limit = limit;
                    return;
                }
            }

            limit.Dispose();
        }

        public void Dispose()
        {
            ITimer? limit;

            lock (_clock._gate)
            {
                if (_isOver)
                {
                    return;
                }

                (_isOver, limit, _limit) = (true, _limit, null);
                _clock.End();
            }

            limit?.Dispose();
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
            try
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
            finally
            {
                lock (clock._gate)
                {
                    clock.End();
                }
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
