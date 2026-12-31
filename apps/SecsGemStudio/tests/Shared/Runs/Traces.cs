// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Tests;

/// <summary>Reads the trace of a run for a test.</summary>
internal static class Traces
{
    /// <summary>Gets the lines that were written, in order.</summary>
    public static string[] Lines(this ISimulationRun run) => [.. run.Trace.Read().OfType<LogWritten>().Select(line => line.Text)];

    /// <summary>Gets the nodes that ran, in the order in which they began.</summary>
    public static string[] Nodes(this ISimulationRun run) => [.. run.Trace.Read().OfType<NodeStarted>().Select(started => started.Node!.Value.Node.Value)];

    /// <summary>Waits until something is in the trace.</summary>
    public static async Task<T> SeeAsync<T>(this ISimulationRun run, Func<T, bool> match, CancellationToken cancellationToken)
        where T : TraceEvent
    {
        for (long after = 0; ;)
        {
            await run.Trace.WaitAsync(after, cancellationToken);

            foreach (var found in run.Trace.Read(after))
            {
                if (found is T wanted && match(wanted))
                {
                    return wanted;
                }

                after = found.Sequence;
            }
        }
    }

    /// <summary>Lets everything happen that can while the clock stands still, for a test of what must not.</summary>
    /// <remarks>
    /// The one place where a test looks at a real clock. A run that is right passes however little this does. One
    /// that is wrong could hide behind a clock that a test moves at once.
    /// </remarks>
    public static async Task SettleAsync(this ISimulationRun run, CancellationToken cancellationToken)
    {
        for (var (quiet, count) = (Stopwatch.StartNew(), run.Trace.Count); quiet.ElapsedMilliseconds < 20;)
        {
            await Task.Delay(1, cancellationToken);

            if (run.Trace.Count != count)
            {
                (quiet, count) = (Stopwatch.StartNew(), run.Trace.Count);
            }
        }
    }

    /// <summary>Waits until a run stands still before these nodes, the first of them first.</summary>
    public static Task StandAsync(this ISimulationRun run, string[] nodes, CancellationToken cancellationToken)
        => run.StandAsync(standing => standing.SequenceEqual(nodes), cancellationToken);

    /// <summary>Waits until a run stands still where somebody wants it to.</summary>
    public static async Task StandAsync(this ISimulationRun run, Func<IReadOnlyList<string>, bool> match, CancellationToken cancellationToken)
    {
        var stood = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        run.StateChanged += OnStateChanged;

        try
        {
            OnStateChanged(null, EventArgs.Empty);
            await stood.Task.WaitAsync(cancellationToken);
        }
        finally
        {
            run.StateChanged -= OnStateChanged;
        }

        void OnStateChanged(object? sender, EventArgs e)
        {
            if (run.StandsAt is { Count: > 0 } standing && match([.. standing.Select(node => node.Node.Value)]))
            {
                stood.TrySetResult();
            }
        }
    }

    public static Task<NodeWaiting> SeeWaitingAsync(this ISimulationRun run, string node, CancellationToken cancellationToken)
        => run.SeeAsync<NodeWaiting>(waiting => waiting.Node?.Node.Value == node, cancellationToken);
}
