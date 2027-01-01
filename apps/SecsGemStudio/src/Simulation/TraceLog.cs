// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Simulation.Production;

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>Which node is running on this flow of control, and for which lot.</summary>
/// <remarks>
/// It goes with whatever the node awaits and starts, so a frame knows the node that sent it however many run
/// at once. What a link does by itself began before any node did, and has none.
/// </remarks>
internal static class RunningNode
{
    private static readonly AsyncLocal<(NodeRef? Node, Visit? Visit)> Flow = new();

    /// <summary>Gets them.</summary>
    public static (NodeRef? Node, Visit? Visit) Current => Flow.Value;

    /// <summary>Sets them. In an async method that is over when the method is.</summary>
    public static void Go(NodeRef? node, Visit? visit) => Flow.Value = (node, visit);
}

/// <summary>Keeps what happens in a run.</summary>
/// <param name="clock">The clock of the run.</param>
/// <param name="visitAt">Finds the lot that a machine has, for what no node did.</param>
/// <param name="most">How many events are kept.</param>
internal sealed class TraceLog(SimulationClock clock, Func<Id<Endpoint>, Visit?> visitAt, int most = ITraceLog.MostKept) : ITraceLog, ITraceSink
{
    private readonly Lock _gate = new();

    // What is before the first one kept is still in it for a while: it is taken out many at a time.
    private readonly List<TraceEvent> _events = [];
    private TaskCompletionSource? _more;
    private long _gone;
    private bool _isClosed;

    /// <inheritdoc/>
    public long Count
    {
        get
        {
            lock (_gate)
            {
                return _gone + _events.Count;
            }
        }
    }

    /// <inheritdoc/>
    public long First
    {
        get
        {
            lock (_gate)
            {
                return _gone + 1;
            }
        }
    }

    /// <inheritdoc/>
    public long Next => Count + 1;

    /// <inheritdoc/>
    public T Add<T>(Func<TraceStamp, T> make, Id<Endpoint>? machine = null)
        where T : TraceEvent
        => Add(make, machine, isLast: false);

    /// <summary>Adds the last one. What is added later is gone.</summary>
    public void Close<T>(Func<TraceStamp, T> make)
        where T : TraceEvent
        => Add(make, null, isLast: true);

    /// <inheritdoc/>
    public IReadOnlyList<TraceEvent> Read(long after = 0, int most = int.MaxValue)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(after);
        ArgumentOutOfRangeException.ThrowIfNegative(most);

        lock (_gate)
        {
            var from = (int)Math.Clamp(after - _gone, 0, _events.Count);
            return _events.GetRange(from, Math.Min(most, _events.Count - from));
        }
    }

    /// <inheritdoc/>
    public Task WaitAsync(long after, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return _gone + _events.Count > after
                ? Task.CompletedTask
                : (_more ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task.WaitAsync(cancellationToken);
        }
    }

    private T Add<T>(Func<TraceStamp, T> make, Id<Endpoint>? machine, bool isLast)
        where T : TraceEvent
    {
        var (node, visit) = RunningNode.Current;
        visit ??= machine is { } id ? visitAt(id) : null;
        T added;
        TaskCompletionSource? waiting;

        lock (_gate)
        {
            added = make(new TraceStamp(_gone + _events.Count + 1, clock.Elapsed, node) { Lot = visit?.Lot?.Id, Machine = visit?.Machine.Id });

            if (_isClosed)
            {
                return added;
            }

            _events.Add(added);

            if (_events.Count >= most + (most / 8) + 1)
            {
                _gone += _events.Count - most;
                _events.RemoveRange(0, _events.Count - most);
            }

            _isClosed = isLast;
            (waiting, _more) = (_more, null);
        }

        clock.Touch();
        waiting?.TrySetResult();
        return added;
    }
}
