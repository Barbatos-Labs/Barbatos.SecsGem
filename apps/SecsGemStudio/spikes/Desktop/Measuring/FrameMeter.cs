// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Barbatos.SecsGemStudio.Spikes.Desktop.Measuring;

/// <summary>How a stretch of frames went.</summary>
/// <param name="Name">What was going on.</param>
/// <param name="FramesPerSecond">Frames over the whole stretch.</param>
/// <param name="Interval95">95 of 100 frames came sooner after the one before, in ms.</param>
/// <param name="Longest">The longest wait for a frame, in ms.</param>
/// <param name="Busy50">What the window's thread needed for a frame with its layout and rendering, in ms: the median.</param>
/// <param name="Busy95">The same, 95 of 100.</param>
/// <param name="Cpu">Processor time of that thread per frame, in ms.</param>
internal sealed record FrameResult(string Name, double FramesPerSecond, double Interval95, double Longest, double Busy50, double Busy95, double Cpu);

/// <summary>Watches the frames of the window's thread for a while.</summary>
internal static class FrameMeter
{
    private static readonly TimeSpan Settling = TimeSpan.FromSeconds(1);

    public static async Task<FrameResult> RunAsync(string name, double seconds, Action<double> everyFrame)
    {
        var dispatcher = Dispatcher.CurrentDispatcher;
        var intervals = new List<double>();
        var busy = new List<double>();
        var done = new TaskCompletionSource();
        var watch = Stopwatch.StartNew();
        var last = TimeSpan.MinValue;
        var (first, cpuAtFirst) = (TimeSpan.Zero, TimeSpan.Zero);
        var (final, cpuAtFinal) = (TimeSpan.Zero, TimeSpan.Zero);

        void OnRendering(object? sender, EventArgs e)
        {
            // WPF raises this more than once for the same frame.
            var at = ((RenderingEventArgs)e).RenderingTime;

            if (at == last)
            {
                return;
            }

            var started = Stopwatch.GetTimestamp();
            everyFrame(watch.Elapsed.TotalSeconds);

            if (watch.Elapsed > Settling)
            {
                if (first == TimeSpan.Zero)
                {
                    (first, cpuAtFirst) = (at, Native.ThreadTime());
                }
                else
                {
                    intervals.Add((at - last).TotalMilliseconds);
                }

                // Runs when layout and rendering are over, since its priority is the next below theirs.
                dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => busy.Add(Stopwatch.GetElapsedTime(started).TotalMilliseconds));
                (final, cpuAtFinal) = (at, Native.ThreadTime());
            }

            last = at;

            if (watch.Elapsed.TotalSeconds > seconds + Settling.TotalSeconds)
            {
                done.TrySetResult();
            }
        }

        CompositionTarget.Rendering += OnRendering;

        try
        {
            await done.Task;
        }
        finally
        {
            CompositionTarget.Rendering -= OnRendering;
        }

        return new FrameResult(
            name,
            intervals.Count / (final - first).TotalSeconds,
            Part(intervals, 0.95),
            intervals.Max(),
            Part(busy, 0.5),
            Part(busy, 0.95),
            (cpuAtFinal - cpuAtFirst).TotalMilliseconds / intervals.Count);
    }

    public static double Part(IEnumerable<double> values, double part)
    {
        var sorted = values.Order().ToArray();
        return sorted[(int)Math.Min(sorted.Length - 1, sorted.Length * part)];
    }
}
