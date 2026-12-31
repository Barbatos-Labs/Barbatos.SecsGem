// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Immutable;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Running;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>Runs in which happens what a test says, and nothing else.</summary>
internal sealed class ScriptedRuns : IRunControl
{
    public event EventHandler? Changed;

    public ScriptedRun? Last { get; private set; }

    public ISimulationRun? Current => Last;

    /// <summary>Gets the project that the next one is of.</summary>
    public Func<SimulationProject> Project { get; set; } = null!;

    /// <summary>Gets or sets what the clock on the wall says when one begins.</summary>
    public Func<DateTimeOffset> Clock { get; set; } = () => new(2026, 12, 31, 7, 32, 7, TimeSpan.Zero);

    public RunStart Start(Id<Scenario> scenario, double speed = 1, bool isPaused = false, Id<CustomerProfile>? customer = null, NodeRef? until = null)
    {
        Last = new ScriptedRun(new RunRequest(Project(), scenario) { Speed = speed, IsPaused = isPaused, Until = until }, Clock());
        Changed?.Invoke(this, EventArgs.Empty);
        return new RunStart(Last, []);
    }

    public Task<DeedResult> DoAsync(Node deed) => Last!.DoAsync(deed);
}

/// <summary>A run that never says that it is over, unless in its trace.</summary>
internal sealed class ScriptedRun(RunRequest request, DateTimeOffset startedAt) : ISimulationRun, ITraceLog
{
    private readonly List<TraceEvent> _events = [];
    private TaskCompletionSource _more = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public event EventHandler? StateChanged;

    public RunRequest Request => request;

    public RunState State => StandsAt.Count > 0 ? RunState.Paused : RunState.Running;

    public IReadOnlyList<NodeRef> StandsAt { get; private set; } = [];

    public ImmutableHashSet<NodeRef> Breakpoints { get; set; } = [];

    public double Speed { get; set; } = request.Speed;

    public DateTimeOffset StartedAt => startedAt;

    public TimeSpan Elapsed { get; set; }

    public ITraceLog Trace => this;

    public Task<RunResult> Completion { get; } = new TaskCompletionSource<RunResult>().Task;

    public int Count => _events.Count;

    /// <summary>Lets something happen.</summary>
    public void Add(Func<TraceStamp, TraceEvent> make)
    {
        lock (_events)
        {
            _events.Add(make(new TraceStamp(_events.Count + 1, TimeSpan.FromMilliseconds(_events.Count), null)));
            _more.TrySetResult();
        }
    }

    public IReadOnlyList<TraceEvent> Read(long after = 0, int most = int.MaxValue)
    {
        lock (_events)
        {
            return [.. _events.Skip((int)after).Take(most)];
        }
    }

    public Task WaitAsync(long after, CancellationToken cancellationToken = default)
    {
        lock (_events)
        {
            if (_events.Count > after)
            {
                return Task.CompletedTask;
            }

            _more = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            return _more.Task.WaitAsync(cancellationToken);
        }
    }

    public void Pause()
    {
    }

    public void Resume(NodeRef? until = null)
    {
    }

    /// <summary>Has it stand before these steps, or go on if there are none.</summary>
    public void Stand(params NodeRef[] nodes)
    {
        StandsAt = nodes;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Step()
    {
    }

    /// <summary>Gets what somebody did in it by hand.</summary>
    public List<Node> Deeds { get; } = [];

    /// <summary>Gets or sets what becomes of that.</summary>
    public DeedResult Result { get; set; } = new("next");

    public Task<DeedResult> DoAsync(Node deed)
    {
        Deeds.Add(deed);
        return Task.FromResult(Result);
    }

    public void Stop()
    {
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
