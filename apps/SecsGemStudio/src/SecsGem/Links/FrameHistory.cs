// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.SecsGem.Links;

/// <summary>Messages that were, and those that somebody still waits for.</summary>
/// <remarks>A line that runs all night has no end of them, so only the last are kept. Nobody looks further back than to his own last step.</remarks>
internal sealed class FrameHistory(TimeProvider clock)
{
    /// <summary>How many are kept at the least.</summary>
    public const int MostKept = 4000;

    private readonly Lock _gate = new();
    private readonly List<FrameSent> _frames = [];
    private readonly List<(Func<FrameSent, bool> Match, TaskCompletionSource<FrameSent> Found)> _waiting = [];

    public void Add(FrameSent frame)
    {
        List<TaskCompletionSource<FrameSent>> found;

        lock (_gate)
        {
            _frames.Add(frame);

            if (_frames.Count >= 2 * MostKept)
            {
                _frames.RemoveRange(0, _frames.Count - MostKept);
            }

            found = [.. _waiting.Where(waiting => waiting.Match(frame)).Select(waiting => waiting.Found)];
            _waiting.RemoveAll(waiting => found.Contains(waiting.Found));
        }

        foreach (var waiting in found)
        {
            waiting.TrySetResult(frame);
        }
    }

    /// <summary>Finds the first that matches, or waits for it.</summary>
    /// <param name="since">The place in the trace from which on it counts.</param>
    /// <param name="match">What is looked for.</param>
    /// <param name="limit">How long to wait.</param>
    /// <param name="waiting">Called when there is none yet and the time has begun.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    /// <returns>The message, or nothing when the time was up.</returns>
    public async Task<FrameSent?> FindAsync(long since, Func<FrameSent, bool> match, TimeSpan limit, Action waiting, CancellationToken cancellationToken)
    {
        var found = new TaskCompletionSource<FrameSent>(TaskCreationOptions.RunContinuationsAsynchronously);

        lock (_gate)
        {
            // From the end, where what is recent is. A run of a day has a great many before it.
            var first = _frames.Count;

            while (first > 0 && _frames[first - 1].Sequence >= since)
            {
                first--;
            }

            var index = _frames.FindIndex(first, frame => match(frame));

            if (index >= 0)
            {
                return _frames[index];
            }

            _waiting.Add((match, found));
        }

        try
        {
            var arriving = found.Task.WaitAsync(limit, clock, cancellationToken);
            waiting();
            return await arriving.ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return null;
        }
        finally
        {
            lock (_gate)
            {
                _waiting.RemoveAll(waiting => waiting.Found == found);
            }
        }
    }
}
