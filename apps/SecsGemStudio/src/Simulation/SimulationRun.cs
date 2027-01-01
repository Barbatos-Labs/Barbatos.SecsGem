// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using System.Collections.Immutable;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Simulation.Production;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>A run, with its clock and its trace.</summary>
internal sealed partial class SimulationRun : ISimulationRun
{
    private readonly NodeCatalog _catalog;
    private readonly ILogger _logger;
    private readonly CancellationTokenSource _ending = new();
    private readonly ConcurrentDictionary<Id<Scenario>, ScenarioMap?> _maps = [];
    private readonly ConcurrentDictionary<NodeRef, int> _rolls = [];
    private readonly Line? _line;
    private readonly IDisposable _opening;
    private readonly Lock _gate = new();
    private readonly TaskCompletionSource<ScenarioRun> _main = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly List<Task> _deeds = [];
    private readonly List<INodeSet> _sets = [];
    private readonly bool _isReal;
    private RunResult? _result;
    private bool _isOver;

    public SimulationRun(RunRequest request, NodeCatalog catalog, IReadOnlyList<INodeKit> kits, TimeProvider time, ILogger logger)
    {
        _catalog = catalog;
        _logger = logger;
        Request = request;
        _isReal = request.LeavesStudio;
        Clock = new SimulationClock(time, request.Speed, request.IsPaused && !_isReal);
        _opening = Clock.Working();
        Trace = new TraceLog(Clock, machine => Visits.GetValueOrDefault(machine));
        _line = request.Scenario is null ? new Line(this) : null;
        Gate = new RunGate(Clock, request, holdsClock: !_isReal, () => StateChanged?.Invoke(this, EventArgs.Empty));
        Completion = Task.Run(() => RunAsync(kits));
    }

    /// <inheritdoc/>
    public event EventHandler? StateChanged;

    /// <inheritdoc/>
    public RunRequest Request { get; }

    /// <inheritdoc/>
    public RunState State
    {
        get
        {
            lock (_gate)
            {
                return _isOver ? RunState.Ended : Gate.IsPaused ? RunState.Paused : RunState.Running;
            }
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<NodeRef> StandsAt
    {
        get
        {
            lock (_gate)
            {
                return _result is null ? Gate.StandsAt : [];
            }
        }
    }

    /// <inheritdoc/>
    public ImmutableHashSet<NodeRef> Breakpoints
    {
        get => Gate.Breakpoints;
        set => Gate.Breakpoints = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <inheritdoc/>
    public double Speed
    {
        get => Clock.Speed;
        set => Clock.Speed = !_isReal || value == 1 ? value : throw new InvalidOperationException("The run leaves Studio, so its clock is a real one.");
    }

    /// <inheritdoc/>
    public DateTimeOffset StartedAt => Clock.Origin;

    /// <inheritdoc/>
    public TimeSpan Elapsed => Clock.Elapsed;

    /// <inheritdoc/>
    public Task<RunResult> Completion { get; }

    public SimulationClock Clock { get; }

    public TraceLog Trace { get; }

    public RunGate Gate { get; }

    /// <summary>Gets what does the work of each type of node.</summary>
    public IReadOnlyDictionary<string, INodeExecutor> Executors { get; private set; } = new Dictionary<string, INodeExecutor>();

    /// <summary>Gets which lot each machine has now.</summary>
    public ConcurrentDictionary<Id<Endpoint>, Visit> Visits { get; } = [];

    /// <inheritdoc/>
    ITraceLog ISimulationRun.Trace => Trace;

    /// <inheritdoc/>
    public ILine? Line => _line;

    /// <inheritdoc/>
    public void Pause() => Change(Gate.Pause);

    /// <inheritdoc/>
    public void Resume(NodeRef? until = null) => Change(() => Gate.Resume(until));

    /// <inheritdoc/>
    public void Step() => Change(Gate.Step);

    /// <inheritdoc/>
    public Task<DeedResult> DoAsync(Node deed)
    {
        ArgumentNullException.ThrowIfNull(deed);

        if (_catalog.Find(deed.Type) is not { IsDeed: true })
        {
            throw new ArgumentException($"A '{deed.Type}' does nothing by itself.", nameof(deed));
        }

        lock (_gate)
        {
            if (_result is not null)
            {
                return Task.FromResult(TooLate);
            }

            // Not on the thread of whoever asks, which may be the one of a window.
            var doing = Task.Run(() => ActAsync(deed));
            _deeds.RemoveAll(other => other.IsCompleted);
            _deeds.Add(doing);
            return doing;
        }
    }

    /// <inheritdoc/>
    public void Stop() => End(new RunResult(RunOutcome.Stopped));

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        Stop();
        await Completion.ConfigureAwait(false);
    }

    /// <summary>Says that the first step has begun. Until then a fast clock does not run away.</summary>
    public void Opened() => _opening.Dispose();

    /// <summary>Says that the scenario that was asked for is on its way.</summary>
    public void Began(ScenarioRun scenario) => _main.TrySetResult(scenario);

    public ScenarioMap? FindMap(Id<Scenario> id)
        => _maps.GetOrAdd(id, id => Request.Project.FindScenario(id) is { } scenario ? new ScenarioMap(scenario, _catalog) : null);

    /// <summary>Says which connection to a machine there is, or nothing if there is none now.</summary>
    public int? ConnectionOf(Id<Endpoint> machine) => _sets.Select(set => set.ConnectionOf(machine)).FirstOrDefault(connection => connection is not null);

    /// <summary>Ends it. The first one to say how is the one who is believed.</summary>
    public void End(RunResult result)
    {
        lock (_gate)
        {
            if (_result is not null)
            {
                return;
            }

            _result = result;
        }

        // Not here and now: it may be a window that asks, and what ends is not its work.
        _ = _ending.CancelAsync();
    }

    /// <summary>Ends it because something went wrong.</summary>
    public void Fail(Exception exception, IssueLocation where) => End(new RunResult(RunOutcome.Failed, IssueOf(exception, where)));

    /// <summary>Says what went wrong.</summary>
    public Issue IssueOf(Exception exception, IssueLocation where)
    {
        if (exception is NodeFailedException failed)
        {
            return failed.Issue;
        }

        LogUnexpected(_logger, exception, where.Scenario?.Value, where.Node?.Value);
        return IssueKinds.Unexpected.At(where, ("error", exception.Message));
    }

    /// <summary>Gives the next number that a node asks for where no lot is, from nought to one.</summary>
    public double Roll(NodeRef node) => Dice.Roll(Request.Project.Plan.Seed, Dice.Of(node.ToString()), _rolls.AddOrUpdate(node, 1, (_, count) => count + 1));

    [LoggerMessage(LogLevel.Error, "Scenario {Scenario} broke at node {Node}.")]
    private static partial void LogUnexpected(ILogger logger, Exception exception, string? scenario, string? node);

    private async Task<RunResult> RunAsync(IReadOnlyList<INodeKit> kits)
    {
        var where = new IssueLocation { Scenario = Request.Scenario };
        try
        {
            var setup = new RunSetup(Request.Project, Clock, Trace, Request.MayLeaveStudio, Clock);

            foreach (var kit in kits)
            {
                _sets.Add(kit.Open(setup));
            }

            Executors = _sets.SelectMany(set => set.Executors).ToDictionary();
            End(_line is null ? await RunScenarioAsync(Request.Scenario!.Value).ConfigureAwait(false) : await RunLineAsync(_line).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (_ending.IsCancellationRequested)
        {
            // Whoever ended it has said how.
        }
        catch (Exception exception)
        {
            Fail(exception, where);
        }

        Opened();

        // What is put away may wait for a moment, and a clock that stands still has none.
        Clock.IsPaused = false;

        // Nothing is added any more, since it is said how it ended.
        await Task.WhenAll(_deeds).ConfigureAwait(false);

        foreach (var set in Enumerable.Reverse(_sets))
        {
            try
            {
                await set.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                LogUnexpected(_logger, exception, Request.Scenario?.Value, null);
            }
        }

        RunResult result;
        Clock.IsPaused = true;

        lock (_gate)
        {
            _isOver = true;
            result = _result!;
        }

        Trace.Close(stamp => new RunEnded(stamp, result));
        Clock.Dispose();
        StateChanged?.Invoke(this, EventArgs.Empty);
        return result;
    }

    /// <summary>Goes through one scenario: by itself, or as the step of a route that it is.</summary>
    private async Task<RunResult> RunScenarioAsync(Id<Scenario> id)
    {
        var trial = Production.Line.Trial(this, id, _ending.Token);

        foreach (var (scenario, visit) in trial?.Before ?? [])
        {
            using (visit)
            {
                if (FindMap(scenario) is { } first)
                {
                    await GoAsync(first, visit, depth: 1).ConfigureAwait(false);
                }
            }
        }

        using var main = trial?.Visit;
        await GoAsync(FindMap(id)!, main, depth: 0).ConfigureAwait(false);
        return new RunResult(RunOutcome.Completed);
    }

    private async Task GoAsync(ScenarioMap map, Visit? visit, int depth)
    {
        if (visit is not null)
        {
            Visits[visit.Machine.Id] = visit;
        }

        await ScenarioRun.RunAsync(this, map, new Dictionary<string, Cell>(), depth, new Way { Since = Trace.Next }, _ending.Token, visit).ConfigureAwait(false);
    }

    private async Task<RunResult> RunLineAsync(Line line)
    {
        // What somebody does by hand belongs to no scenario here.
        using var ending = CancellationTokenSource.CreateLinkedTokenSource(_ending.Token);
        Began(ScenarioRun.Idle(this, new ScenarioMap(new Scenario { Id = new Id<Scenario>("by-hand"), Name = string.Empty }, _catalog, isDrawn: false), ending));
        return await line.RunAsync(_ending.Token).ConfigureAwait(false);
    }

    private static DeedResult TooLate => new(null, IssueKinds.NothingRuns.At(IssueLocation.Project));

    /// <summary>Does something, and never fails. What goes wrong with it is said, and is nothing to the run.</summary>
    private async Task<DeedResult> ActAsync(Node deed)
    {
        ScenarioRun? main = null;

        try
        {
            main = await _main.Task.WaitAsync(_ending.Token).ConfigureAwait(false);
            return await main.DoAsync(new ScenarioMap(main.Map.Scenario with { Nodes = [deed], Edges = [] }, _catalog, isDrawn: false)).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (main?.Token.IsCancellationRequested ?? _ending.IsCancellationRequested)
        {
            return main is null ? TooLate : new DeedResult(null);
        }
        catch (NodeFailedException exception)
        {
            return new DeedResult(null, exception.Issue);
        }
        catch (Exception exception)
        {
            LogUnexpected(_logger, exception, Request.Scenario?.Value, deed.Type);
            return new DeedResult(null, IssueKinds.Unexpected.At(new IssueLocation { Endpoint = deed.Endpoint }, ("error", exception.Message)));
        }
    }

    private void Change(Action change)
    {
        lock (_gate)
        {
            if (_result is not null)
            {
                return;
            }

            change();
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }
}
