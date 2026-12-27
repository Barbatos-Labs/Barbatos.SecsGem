// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>Which node is running on this flow of control.</summary>
/// <remarks>
/// It goes with whatever the node awaits and starts, so a frame knows the node that sent it however many run
/// at once. What a link does by itself began before any node did, and has none.
/// </remarks>
internal static class RunningNode
{
    private static readonly AsyncLocal<NodeRef?> Flow = new();

    /// <summary>Gets or sets it. Setting it in an async method is over when the method is.</summary>
    public static NodeRef? Current
    {
        get => Flow.Value;
        set => Flow.Value = value;
    }
}

/// <summary>Keeps what happens in a run.</summary>
internal sealed class TraceLog(SimulationClock clock) : ITraceLog, ITraceSink
{
    private readonly Lock _gate = new();
    private readonly List<TraceEvent> _events = [];
    private TaskCompletionSource? _more;
    private bool _isClosed;

    /// <inheritdoc/>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _events.Count;
            }
        }
    }

    /// <inheritdoc/>
    public long Next => Count + 1;

    /// <inheritdoc/>
    public T Add<T>(Func<TraceStamp, T> make)
        where T : TraceEvent
        => Add(make, isLast: false);

    /// <summary>Adds the last one. What is added later is gone.</summary>
    public void Close<T>(Func<TraceStamp, T> make)
        where T : TraceEvent
        => Add(make, isLast: true);

    /// <inheritdoc/>
    public IReadOnlyList<TraceEvent> Read(long after = 0, int most = int.MaxValue)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(after);
        ArgumentOutOfRangeException.ThrowIfNegative(most);

        lock (_gate)
        {
            var from = (int)Math.Min(after, _events.Count);
            return _events.GetRange(from, Math.Min(most, _events.Count - from));
        }
    }

    /// <inheritdoc/>
    public Task WaitAsync(long after, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return _events.Count > after
                ? Task.CompletedTask
                : (_more ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task.WaitAsync(cancellationToken);
        }
    }

    private T Add<T>(Func<TraceStamp, T> make, bool isLast)
        where T : TraceEvent
    {
        T added;
        TaskCompletionSource? waiting;

        lock (_gate)
        {
            added = make(new TraceStamp(_events.Count + 1, clock.Elapsed, RunningNode.Current));

            if (_isClosed)
            {
                return added;
            }

            _events.Add(added);
            _isClosed = isLast;
            (waiting, _more) = (_more, null);
        }

        waiting?.TrySetResult();
        return added;
    }
}
