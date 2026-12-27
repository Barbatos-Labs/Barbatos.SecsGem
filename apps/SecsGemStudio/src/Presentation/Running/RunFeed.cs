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

    private readonly IRunControl _runs;
    private readonly IUiThread _ui;
    private readonly CancellationTokenSource _stop = new();

    /// <summary>Makes it.</summary>
    public RunFeed(IRunControl runs, IUiThread ui)
    {
        (_runs, _ui) = (runs, ui);
        _runs.Changed += OnRunsChanged;
    }

    /// <summary>Occurs when another run has begun.</summary>
    public event EventHandler? Started;

    /// <summary>Occurs when something has happened in it.</summary>
    public event EventHandler<TraceArrivedEventArgs>? Arrived;

    /// <summary>Gets the run that is shown, or null.</summary>
    public ISimulationRun? Run { get; private set; }

    /// <inheritdoc/>
    public void Dispose()
    {
        _runs.Changed -= OnRunsChanged;
        _stop.Cancel();
        _stop.Dispose();
    }

    private void OnRunsChanged(object? sender, EventArgs e) => _ = _ui.InvokeAsync(() =>
    {
        if (_runs.Current is { } run && run != Run)
        {
            Run = run;
            Started?.Invoke(this, EventArgs.Empty);
            _ = FollowAsync(run, _stop.Token);
        }
    });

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
