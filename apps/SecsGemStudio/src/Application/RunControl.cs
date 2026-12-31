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
    private volatile ISimulationRun? _current;

    public RunControl(IProjectSession session, ISimulationEngine engine, IOutsideAccess outside)
    {
        (_session, _engine, _outside) = (session, engine, outside);
        outside.Changed += OnOutsideChanged;
    }

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public ISimulationRun? Current => _current;

    /// <inheritdoc/>
    public RunStart Start(Id<Scenario> scenario, double speed = 1, bool isPaused = false, Id<CustomerProfile>? customer = null)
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

            var request = new RunRequest(state.Project, scenario) { Speed = speed, IsPaused = isPaused, MayLeaveStudio = _outside.Allows(state.Project, scenario) };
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

    /// <summary>Tells the run to stop, and does not wait for it.</summary>
    /// <remarks>
    /// The container of a WPF application is disposed on the thread of the window, which has to be free for a run
    /// to end on.
    /// </remarks>
    public void Dispose()
    {
        _outside.Changed -= OnOutsideChanged;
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

    private static RunStart Refuse(Issue why) => new(null, [why]);

    /// <summary>
    /// Finds the errors that this run would meet. What is wrong with a scenario that it does not go through is
    /// for whoever is working on that one.
    /// </summary>
    private static IEnumerable<Issue> ErrorsFor(ProjectState state, Id<Scenario> scenario)
    {
        var ran = state.Project.ScenariosFrom(scenario).Select(found => found.Id).ToHashSet();
        return state.Issues.Where(issue => issue.Severity == IssueSeverity.Error && (issue.Where.Scenario is not { } where || ran.Contains(where)));
    }
}
