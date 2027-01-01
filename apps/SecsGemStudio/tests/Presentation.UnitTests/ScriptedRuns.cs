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

    public RunStart Start(Id<Scenario>? scenario, double speed = 1, bool isPaused = false, Id<CustomerProfile>? customer = null, NodeRef? until = null)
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

    public RunState State => StandsAt.Count > 0 ? RunState.Paused : _events is [.., RunEnded] ? RunState.Ended : RunState.Running;

    public IReadOnlyList<NodeRef> StandsAt { get; private set; } = [];

    public ImmutableHashSet<NodeRef> Breakpoints { get; set; } = [];

    public double Speed { get; set; } = request.Speed;

    public DateTimeOffset StartedAt => startedAt;

    public TimeSpan Elapsed { get; set; }

    public ITraceLog Trace => this;

    public Task<RunResult> Completion { get; } = new TaskCompletionSource<RunResult>().Task;

    public ILine? Line => Made;

    /// <summary>Gets the line, which has in it what a test says.</summary>
    public TestLine? Made { get; } = request.Scenario is null ? new TestLine() : null;

    public long First => 1;

    public long Count => _events.Count;

    /// <summary>Lets much happen at once.</summary>
    public void AddMany(int count, Func<TraceStamp, int, TraceEvent> make)
    {
        lock (_events)
        {
            for (var number = 0; number < count; number++)
            {
                _events.Add(make(new TraceStamp(_events.Count + 1, TimeSpan.FromMilliseconds(_events.Count), null), number));
            }

            _more.TrySetResult();
        }
    }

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

/// <summary>A line in which the lots are where a test puts them.</summary>
internal sealed class TestLine : ILine
{
    public List<LotInfo> Has { get; } = [];

    public List<MachineInfo> At { get; } = [];

    /// <summary>Gets the lots that somebody has let go on.</summary>
    public List<string> Released { get; } = [];

    public IReadOnlyList<LotInfo> Lots => [.. Has];

    public IReadOnlyList<MachineInfo> Machines => [.. At];

    public LineCount Count => new(
        Has.Count,
        Of(LotState.Waiting),
        Of(LotState.Running) + Of(LotState.Moving),
        Of(LotState.Held),
        Of(LotState.Done),
        Has.Where(lot => lot.State == LotState.Done).Sum(lot => lot.Good),
        Has.Where(lot => lot.State == LotState.Done).Sum(lot => lot.Size - lot.Good),
        TimeSpan.FromSeconds(200));

    public LotInfo? Find(string lot) => Has.Find(one => one.Id == lot);

    public IReadOnlyList<UnitInfo> UnitsOf(string lot) => Find(lot) is not { } found ? [] :
        [.. Enumerable.Range(1, found.Size).Select(number => found.Visits.SelectMany(visit => visit.Bad.Where(bad => bad.Unit == number).Select(bad => (visit.Step, bad.Reason))).ToList() is [var bad, ..]
            ? new UnitInfo(number, $"{lot}-{number:000}", bad.Step, bad.Reason)
            : new UnitInfo(number, $"{lot}-{number:000}"))];

    public bool Release(string lot)
    {
        Released.Add(lot);
        var at = Has.FindIndex(one => one.Id == lot && one.State == LotState.Held);

        if (at >= 0)
        {
            Has[at] = Has[at] with { State = LotState.Waiting, Trouble = null };
        }

        return at >= 0;
    }

    private int Of(LotState state) => Has.Count(lot => lot.State == state);
}
