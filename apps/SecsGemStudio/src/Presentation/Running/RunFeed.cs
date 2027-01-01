// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Running;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.Running;

/// <summary>What has happened in a run since the window looked last.</summary>
public sealed class TraceArrivedEventArgs(IReadOnlyList<TraceEvent> events) : EventArgs
{
    /// <summary>Gets it, in order.</summary>
    public IReadOnlyList<TraceEvent> Events => events;
}

/// <summary>Brings what happens in a run to the thread of the window.</summary>
/// <remarks>
/// The window sets the pace: the next lot is read when it is done with the last, so a fast run gives larger lots
/// and not more of them.
/// </remarks>
public sealed class RunFeed : IDisposable
{
    private const int MostAtOnce = 500;

    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(100);

    private readonly IRunControl _runs;
    private readonly IUiThread _ui;
    private readonly CancellationTokenSource _stop = new();
    private readonly ITimer _timer;
    private int _isTicking;
    private ISimulationRun? _forgotten;

    /// <summary>Makes it.</summary>
    public RunFeed(IRunControl runs, IUiThread ui, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        (_runs, _ui) = (runs, ui);
        _timer = time.CreateTimer(_ => LetTick(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _runs.Changed += OnRunsChanged;
    }

    /// <summary>Occurs when another run has begun, or there is none to show any more.</summary>
    public event EventHandler? Started;

    /// <summary>Occurs when something has happened in it.</summary>
    public event EventHandler<TraceArrivedEventArgs>? Arrived;

    /// <summary>Occurs when it goes on, stands still or stands somewhere else.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Occurs ten times a second for as long as a run goes on, for whatever shows its time.</summary>
    public event EventHandler? Ticked;

    /// <summary>Gets the run that is shown, or null.</summary>
    public ISimulationRun? Run { get; private set; }

    /// <inheritdoc/>
    public void Dispose()
    {
        _runs.Changed -= OnRunsChanged;
        Run?.StateChanged -= OnRunStateChanged;
        _timer.Dispose();
        _stop.Cancel();
        _stop.Dispose();
    }

    /// <summary>Ends the run that is shown, and shows none any more.</summary>
    /// <remarks>
    /// For when another project is opened. What ran says nothing about that one, and a line would go on for ever with
    /// nobody left to stop it.
    /// </remarks>
    public void Forget()
    {
        // An agent may have begun it a moment ago, and the window has not heard of it yet.
        _forgotten = _runs.Current;
        _forgotten?.Stop();

        if (Run is { } run)
        {
            run.StateChanged -= OnRunStateChanged;
            Run = null;
            _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            Started?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnRunsChanged(object? sender, EventArgs e) => _ = _ui.InvokeAsync(() =>
    {
        if (_runs.Current is { } run && run != Run && run != _forgotten)
        {
            Run?.StateChanged -= OnRunStateChanged;
            Run = run;
            Run.StateChanged += OnRunStateChanged;
            Started?.Invoke(this, EventArgs.Empty);
            _timer.Change(Tick, Tick);
            _ = FollowAsync(run, _stop.Token);
        }
    });

    private void OnRunStateChanged(object? sender, EventArgs e) => _ = _ui.InvokeAsync(() =>
    {
        if (sender == Run)
        {
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    });

    /// <summary>A window that is busy misses a tick. It does not get all of them afterwards.</summary>
    private void LetTick()
    {
        if (Interlocked.Exchange(ref _isTicking, 1) == 0)
        {
            _ = _ui.InvokeAsync(() =>
            {
                Volatile.Write(ref _isTicking, 0);
                Ticked?.Invoke(this, EventArgs.Empty);
            });
        }
    }

    private async Task FollowAsync(ISimulationRun run, CancellationToken cancellationToken)
    {
        try
        {
            for (long after = 0; ;)
            {
                await run.Trace.WaitAsync(after, cancellationToken).ConfigureAwait(false);
                var events = run.Trace.Read(after, MostAtOnce);

                await _ui.InvokeAsync(() =>
                {
                    if (run == Run)
                    {
                        if (events[^1] is RunEnded)
                        {
                            _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                        }

                        Arrived?.Invoke(this, new TraceArrivedEventArgs(events));
                    }
                }).ConfigureAwait(false);

                if (run != Run || events[^1] is RunEnded)
                {
                    return;
                }

                after = events[^1].Sequence;
            }
        }
        catch (OperationCanceledException)
        {
            // The window is closing.
        }
    }
}
