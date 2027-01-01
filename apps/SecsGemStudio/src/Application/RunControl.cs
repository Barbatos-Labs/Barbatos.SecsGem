// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Running;

/// <summary>Runs the scenarios of the open project, one at a time.</summary>
internal sealed class RunControl : IRunControl, IAsyncDisposable, IDisposable
{
    private readonly Lock _gate = new();
    private readonly IProjectSession _session;
    private readonly ISimulationEngine _engine;
    private readonly IOutsideAccess _outside;
    private readonly IBreakpoints _breakpoints;
    private readonly ProjectValidator _validator;
    private volatile ISimulationRun? _current;

    public RunControl(IProjectSession session, ISimulationEngine engine, IOutsideAccess outside, IBreakpoints breakpoints, ProjectValidator validator)
    {
        (_session, _engine, _outside, _breakpoints, _validator) = (session, engine, outside, breakpoints, validator);
        outside.Changed += OnOutsideChanged;
        breakpoints.Changed += OnBreakpointsChanged;
    }

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public ISimulationRun? Current => _current;

    /// <inheritdoc/>
    public RunStart Start(Id<Scenario>? scenario, double speed = 1, bool isPaused = false, Id<CustomerProfile>? customer = null, NodeRef? until = null)
    {
        if (_session.Current is not { } current)
        {
            return Refuse(IssueKinds.NoProject.At(IssueLocation.Project));
        }

        if ((customer is { } id ? current.For(id) : current) is not { } state)
        {
            return Refuse(IssueKinds.NotFound.At(IssueLocation.Project, ("what", $"customer {customer}")));
        }

        // Before the lock, because it can take a while the first time somebody asks.
        var errors = ErrorsFor(state, scenario);
        RunStart start;

        lock (_gate)
        {
            if (_current is { State: not RunState.Ended })
            {
                return Refuse(IssueKinds.StillRunning.At(IssueLocation.Project));
            }

            var request = new RunRequest(state.Project, scenario)
            {
                Speed = speed,
                IsPaused = isPaused,
                Breakpoints = _breakpoints.All,
                Until = until,
                MayLeaveStudio = _outside.Allows(state.Project, scenario),
            };

            var refusals = errors.Concat(_engine.WhyNot(request)).ToValueList();

            if (refusals.Count > 0)
            {
                return new RunStart(null, refusals);
            }

            start = new RunStart(_current = _engine.Start(request), []);
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return start;
    }

    /// <inheritdoc/>
    public Task<DeedResult> DoAsync(Node deed)
    {
        ArgumentNullException.ThrowIfNull(deed);

        if (_current is not { } run)
        {
            return Task.FromResult(new DeedResult(null, IssueKinds.NothingRuns.At(IssueLocation.Project)));
        }

        // In a line it belongs to none of the scenarios, so it is looked at in one of its own.
        var project = run.Request.Project;
        var scenario = (run.Request.Scenario is { } id ? project.FindScenario(id) : null) ?? new Scenario { Id = new("by-hand"), Name = "By hand" };

        // It is looked at as a step of the scenario would be, so that the same things are wrong with it. Only whether its
        // machine has a lot is for the run to say.
        deed = deed with { Id = Enumerable.Range(1, int.MaxValue).Select(number => new Id<Node>($"by-hand-{number}")).First(id => scenario.FindNode(id) is null) };
        scenario = scenario with { Nodes = scenario.Nodes.Add(deed) };

        var looked = run.Request.Scenario is null ? project with { Scenarios = project.Scenarios.Add(scenario) } : project.ReplaceScenario(scenario);

        return _validator.Validate(looked).Find(issue => issue.Severity == IssueSeverity.Error
                && issue.Where.Scenario == scenario.Id
                && issue.Where.Node == deed.Id
                && issue.Kind != IssueKinds.NoLot) is { } wrong
            ? Task.FromResult(new DeedResult(null, wrong with { Where = new IssueLocation { Endpoint = deed.Endpoint } }))
            : run.DoAsync(deed);
    }

    /// <summary>Tells the run to stop, and does not wait for it.</summary>
    /// <remarks>
    /// The container of a WPF application is disposed on the thread of the window, which has to be free for a run
    /// to end on.
    /// </remarks>
    public void Dispose()
    {
        _outside.Changed -= OnOutsideChanged;
        _breakpoints.Changed -= OnBreakpointsChanged;
        _current?.Stop();
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        Dispose();
        return _current?.DisposeAsync() ?? ValueTask.CompletedTask;
    }

    private void OnOutsideChanged(object? sender, EventArgs e)
    {
        // Under the lock, so that one that is just starting is not missed.
        lock (_gate)
        {
            if (_current is { State: not RunState.Ended, Request: { LeavesStudio: true } request } run && !_outside.Allows(request.Project, request.Scenario))
            {
                run.Stop();
            }
        }
    }

    private void OnBreakpointsChanged(object? sender, EventArgs e)
    {
        lock (_gate)
        {
            _current?.Breakpoints = _breakpoints.All;
        }
    }

    private static RunStart Refuse(Issue why) => new(null, [why]);

    /// <summary>
    /// Finds the errors that this run would meet. What is wrong with a scenario that it does not go through is
    /// for whoever is working on that one.
    /// </summary>
    private static IEnumerable<Issue> ErrorsFor(ProjectState state, Id<Scenario>? scenario)
    {
        var project = state.Project;
        var ran = (scenario is { } id ? project.ScenariosFrom(id) : project.ScenariosOfLine()).Select(found => found.Id).ToHashSet();

        return state.Issues.Where(issue => issue.Severity == IssueSeverity.Error
            && (issue.Where.Scenario is not { } where || ran.Contains(where))
            && (!issue.Where.IsOfLine || scenario is null));
    }
}
