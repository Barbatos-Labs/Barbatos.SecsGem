// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Runtime.CompilerServices;
using Barbatos.SecsGem.ControlJobs;
using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.ProcessJobs;

namespace Barbatos.SecsGem.MaterialFlow;

/// <summary>
/// Joins a control job to the process jobs it lists.
/// </summary>
/// <remarks>
/// <para>
/// E94 starts, ends and queues a list of process jobs, and the control job package has only their names.
/// So this does three things. It gives the machine the next process job to set up, in the order the
/// control job asks for. It ends the control job when its process jobs are over. And it passes a cancel, a
/// stop and an abort on to them, with what the host said is to become of the ones that have not started.
/// </para>
/// <para>
/// <strong>A pause is not passed on.</strong> A paused control job starts no more process jobs, and the
/// ones that are running go on; a host pauses those with <c>S16F5</c>. The two manuals this follows say of a
/// resume that it goes back to starting process jobs, and nothing about running ones.
/// </para>
/// <para>
/// <strong>Locks.</strong> Attached, it listens to the process jobs and ends the control job from inside
/// their lock: process jobs first, then control jobs, never the other way. So no handler of
/// <see cref="ControlJobManager.JobStateChanged"/> may call this bridge or the process jobs, and the other
/// direction is <see cref="Command"/> and <see cref="BeginNext"/>, which the application calls.
/// </para>
/// </remarks>
public sealed class ControlJobProcessBridge
{
    private readonly ProcessJobManager _processJobs;
    private readonly ControlJobManager _controlJobs;
#if NET9_0_OR_GREATER
    private readonly Lock _gate = new();
#else
    private readonly object _gate = new();
#endif
    private EventHandler<ProcessJobStateChangedEventArgs>? _handler;

    // Kept no longer than the job itself is, by whoever keeps that.
    private readonly ConditionalWeakTable<ControlJob, ControlJob> _ran = [];

    /// <summary>Joins a process job manager to a control job manager.</summary>
    /// <param name="processJobs">E40's state machines.</param>
    /// <param name="controlJobs">E94's state machines.</param>
    /// <param name="options">The conventions. <see langword="null"/> takes the defaults.</param>
    /// <exception cref="ArgumentNullException"><paramref name="processJobs"/> or <paramref name="controlJobs"/> is <see langword="null"/>.</exception>
    public ControlJobProcessBridge(
        ProcessJobManager processJobs,
        ControlJobManager controlJobs,
        ControlJobProcessOptions? options = null)
    {
        _processJobs = processJobs ?? throw new ArgumentNullException(nameof(processJobs));
        _controlJobs = controlJobs ?? throw new ArgumentNullException(nameof(controlJobs));
        Options = options ?? new ControlJobProcessOptions();
    }

    /// <summary>Gets the conventions this bridge follows.</summary>
    public ControlJobProcessOptions Options { get; }

    /// <summary>Gets a value indicating whether this bridge is listening to the process jobs.</summary>
    public bool IsAttached => _handler is not null;

    /// <summary>Listens to the process jobs, so that the last of them to end ends the control job.</summary>
    /// <remarks>
    /// Sets <see cref="ControlJobManager.EndsWithItsProcessJobs"/>, because from here on somebody says when
    /// they are over. Attaching twice listens once.
    /// </remarks>
    public void Attach()
    {
        lock (_gate)
        {
            if (_handler is not null)
            {
                return;
            }

            _handler = OnProcessJobStateChanged;
            _processJobs.JobStateChanged += _handler;
            _controlJobs.EndsWithItsProcessJobs = true;
        }
    }

    /// <summary>Stops listening.</summary>
    /// <remarks>
    /// Clears <see cref="ControlJobManager.EndsWithItsProcessJobs"/>. A control job that is being ended
    /// keeps waiting, and <see cref="Finish"/> still ends it.
    /// </remarks>
    public void Detach()
    {
        lock (_gate)
        {
            if (_handler is null)
            {
                return;
            }

            _processJobs.JobStateChanged -= _handler;
            _handler = null;
            _controlJobs.EndsWithItsProcessJobs = false;
        }
    }

    /// <summary>What is wrong with the process jobs a control job is to have, or <see langword="null"/>.</summary>
    /// <param name="controlJobId">Which control job.</param>
    /// <param name="properties">What is said about it. One that says nothing of process jobs has nothing wrong.</param>
    /// <returns>The first thing that is wrong.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// For <see cref="ControlJobManager.CheckProperties"/>. Every process job has to be one this machine
    /// has, still queued, listed once, and in no other control job that is not over. One that is in this
    /// control job already may be further than that, and has to stay while it is running.
    /// </remarks>
    public ServiceError? Check(string controlJobId, ControlJobProperties properties)
    {
        ArgumentNullException.ThrowIfNull(controlJobId);
        ArgumentNullException.ThrowIfNull(properties);

        HashSet<string> named = new(StringComparer.Ordinal);
        HashSet<string> before = new(
            (_controlJobs.Find(controlJobId)?.Processing ?? []).Select(static entry => entry.ProcessJobId),
            StringComparer.Ordinal);

        foreach (var processJobId in (properties.Processing ?? []).Select(static entry => entry.ProcessJobId))
        {
            if (!named.Add(processJobId))
            {
                return new ServiceError(
                    ServiceErrorCodes.ParametersImproperlySpecified,
                    $"process job '{processJobId}' is listed twice.");
            }

            if (_processJobs.Find(processJobId) is not { } job)
            {
                return new ServiceError(
                    ServiceErrorCodes.UnknownObjectInstance,
                    $"there is no process job '{processJobId}'.");
            }

            if (job.State is not ProcessJobState.Queued && !before.Contains(processJobId))
            {
                return new ServiceError(
                    ServiceErrorCodes.InvalidAttributeValue,
                    $"process job '{processJobId}' is {job.State}; only a {ProcessJobState.Queued} one can go into a control job.");
            }

            var other = _controlJobs.Jobs.FirstOrDefault(control =>
                control.ControlJobId != controlJobId && !control.IsFinished && Lists(control, processJobId));

            if (other is not null)
            {
                return new ServiceError(
                    ServiceErrorCodes.InvalidAttributeValue,
                    $"process job '{processJobId}' is in control job '{other.ControlJobId}'.");
            }
        }

        var dropped = properties.Processing is null
            ? null
            : before.FirstOrDefault(processJobId => !named.Contains(processJobId) && _processJobs.Find(processJobId) is { IsActive: true });

        return dropped is null
            ? null
            : new ServiceError(
                ServiceErrorCodes.InvalidAttributeValue,
                $"process job '{dropped}' is running, so it cannot leave control job '{controlJobId}'.");
    }

    /// <summary>What becomes of a process job, or <see langword="null"/> for one this machine does not have.</summary>
    /// <param name="processJobId">Which process job.</param>
    /// <returns>Its state, as an attribute has it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// For <see cref="ControlJobManager.ProcessJobStatus"/>, which gives a control job <c>CurrentPRJob</c> and
    /// <c>PRJobStatusList</c>.
    /// </remarks>
    public ControlJobProcessStatus? Status(string processJobId)
        => _processJobs.Find(processJobId) is { } job
            ? new ControlJobProcessStatus(job.StateCode, job.IsFinished)
            : null;

    /// <summary>Begins setting up the next process job of a running control job.</summary>
    /// <param name="controlJobId">Which control job.</param>
    /// <returns>
    /// The process job that was begun, or none. The ones whose material is not ready are in
    /// <see cref="ControlJobProcessResult.Refused"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// For the machine to call when it has room for another: once the control job is executing, whenever a
    /// process job leaves room, when material comes in, and after a resume. Call it outside a handler of
    /// either job manager. When none is left to begin and none is running, it ends the control job.
    /// </para>
    /// <para>
    /// With <see cref="ControlJobProcessOrder.List"/> only the first process job that has not started can
    /// be next, and the others wait for it. With the other two orders it is the first whose material is
    /// ready; a machine that finds a better order for <see cref="ControlJobProcessOrder.Optimize"/> begins
    /// them itself with <see cref="ProcessJobManager.BeginSetup"/>.
    /// </para>
    /// </remarks>
    public ControlJobProcessResult BeginNext(string controlJobId)
    {
        ArgumentNullException.ThrowIfNull(controlJobId);

        if (Refusal(controlJobId, out var job) is { } refusal)
        {
            return refusal;
        }

        Dictionary<string, string> refused = new(StringComparer.Ordinal);
        string? next = null;

        // Outside the gate, because this is somebody else's code and may take the carriers' lock.
        foreach (var processJobId in job!.Processing.Select(static entry => entry.ProcessJobId))
        {
            if (_processJobs.Find(processJobId) is not { State: ProcessJobState.Queued } candidate)
            {
                continue;
            }

            if (Options.MaterialIsReady?.Invoke(candidate) is not false)
            {
                next = processJobId;
                break;
            }

            refused[processJobId] = "its material is not ready.";

            if (job.ProcessOrder is ControlJobProcessOrder.List)
            {
                break;
            }
        }

        if (next is not null)
        {
            lock (_gate)
            {
                // Asked again, because a stop may have come in between and it has been through the list.
                if (Refusal(controlJobId, out _) is { } since)
                {
                    return since;
                }

                var begun = _processJobs.BeginSetup(next);

                if (!begun.IsAccepted)
                {
                    refused[next] = begun.Reason;
                    next = null;
                }
            }
        }
        else if (refused.Count == 0)
        {
            // None of them has still to start. That is news to a bridge that is not attached.
            Finish(controlJobId);
        }

        return new ControlJobProcessResult
        {
            IsAccepted = true,
            ControlJobId = controlJobId,
            ProcessJobs = next is null ? [] : [next],
            Refused = refused,
        };
    }

    /// <summary>Performs a command on a control job, and on its process jobs when it ends the job.</summary>
    /// <param name="controlJobId">Which control job.</param>
    /// <param name="command">What to do.</param>
    /// <param name="action">
    /// What becomes of the process jobs that have not started, or <see langword="null"/> for
    /// <see cref="ControlJobProcessOptions.ActionWhenUnsaid"/>.
    /// </param>
    /// <returns>Whether the control job allowed it, and which process jobs were moved.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// A cancel, a stop and an abort reach the process jobs. One the machine has taken up is stopped, or
    /// aborted for an abort, also while it is being set up or waits for a start; one that is queued is kept
    /// or taken out of the queue. The control job ends when the last one that was taken up has, which may
    /// be before this returns.
    /// </para>
    /// <para>
    /// A process job that is over is left where it is. Forgetting it is
    /// <see cref="ProcessJobManager.Remove"/>, which is the application's to call.
    /// </para>
    /// </remarks>
    public ControlJobProcessResult Command(string controlJobId, ControlJobCommand command, ControlJobAction? action = null)
    {
        ArgumentNullException.ThrowIfNull(controlJobId);

        List<string> moved = [];
        Dictionary<string, string> refused = new(StringComparer.Ordinal);

        lock (_gate)
        {
            // Read first: a queued job that is ended is not there afterwards.
            var processing = _controlJobs.Find(controlJobId)?.Processing ?? [];
            var result = _controlJobs.Command(controlJobId, command, action);

            if (!result.IsAccepted)
            {
                return ControlJobProcessResult.Denied(controlJobId, result.Error);
            }

            if (command is ControlJobCommand.Cancel or ControlJobCommand.Stop or ControlJobCommand.Abort)
            {
                foreach (var processJobId in processing.Select(static entry => entry.ProcessJobId))
                {
                    End(processJobId, command, action ?? Options.ActionWhenUnsaid, moved, refused);
                }
            }
        }

        if (IsAttached)
        {
            Finish(controlJobId);
        }

        return new ControlJobProcessResult
        {
            IsAccepted = true,
            ControlJobId = controlJobId,
            ProcessJobs = moved,
            Refused = refused,
        };
    }

    /// <summary>Ends a control job whose process jobs are over.</summary>
    /// <param name="controlJobId">Which control job.</param>
    /// <returns>Whether it ended, with the process jobs it waits for in <see cref="ControlJobProcessResult.Refused"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// An attached bridge calls this when a process job ends or is taken out of the queue, and after every
    /// command. Without one it is the application's to call.
    /// </para>
    /// <para>
    /// A process job this machine does not have is one it does not wait for: it may have been removed since
    /// it ended. But a control job is complete only when at least one of its process jobs has ended, so one
    /// whose process jobs have not been created yet is not over. A control job that is being stopped or
    /// aborted needs none, and does not wait for the queued ones either.
    /// </para>
    /// </remarks>
    public ControlJobProcessResult Finish(string controlJobId)
    {
        ArgumentNullException.ThrowIfNull(controlJobId);

        if (_controlJobs.Find(controlJobId) is not { } job)
        {
            return Unknown(controlJobId);
        }

        if (job.Processing.Count == 0)
        {
            return ControlJobProcessResult.Denied(
                controlJobId,
                ServiceErrorCodes.CommandNotValidForState,
                $"control job '{controlJobId}' lists no process job.");
        }

        var isEnding = job.Ending is not null;
        var hasRun = _ran.TryGetValue(job, out _);
        Dictionary<string, string> waiting = new(StringComparer.Ordinal);

        foreach (var processJobId in job.Processing.Select(static entry => entry.ProcessJobId))
        {
            if (_processJobs.Find(processJobId)?.State is not { } state)
            {
                continue;
            }

            if (state is ProcessJobState.ProcessComplete)
            {
                hasRun = true;
            }
            else if (!(isEnding && state is ProcessJobState.Queued))
            {
                waiting[processJobId] = $"it is {state}.";
            }
        }

        var error = waiting.Count > 0
            ? new ServiceError(
                ServiceErrorCodes.CommandNotValidForState,
                $"control job '{controlJobId}' waits for {waiting.Count} process job(s).")
            : !isEnding && !hasRun
            ? new ServiceError(
                ServiceErrorCodes.CommandNotValidForState,
                $"no process job of control job '{controlJobId}' has ended.")
            : _controlJobs.ProcessJobsFinished(controlJobId).Error;

        return new ControlJobProcessResult
        {
            IsAccepted = error is null,
            Error = error,
            ControlJobId = controlJobId,
            Refused = waiting,
        };
    }

    // --------------------------------------------------------------- the pieces

    private static bool Lists(ControlJob job, string processJobId)
        => job.Processing.Any(entry => entry.ProcessJobId == processJobId);

    private static ControlJobProcessResult Unknown(string controlJobId)
        => ControlJobProcessResult.Denied(
            controlJobId,
            ServiceErrorCodes.UnknownObjectInstance,
            $"there is no control job '{controlJobId}'.");

    /// <summary>Why a control job starts no process job now, or <see langword="null"/>.</summary>
    private ControlJobProcessResult? Refusal(string controlJobId, out ControlJob? job)
    {
        job = _controlJobs.Find(controlJobId);

        if (job is null)
        {
            return Unknown(controlJobId);
        }

        return job.State is ControlJobState.Executing && job.Ending is null
            ? null
            : ControlJobProcessResult.Denied(
                controlJobId,
                ServiceErrorCodes.CommandNotValidForState,
                $"control job '{controlJobId}' is {(job.Ending is null ? job.State : "being ended")}; "
                + $"only an {ControlJobState.Executing} one starts process jobs.");
    }

    /// <summary>Ends one process job the way the control job is ending.</summary>
    private void End(
        string processJobId,
        ControlJobCommand command,
        ControlJobAction action,
        List<string> moved,
        Dictionary<string, string> refused)
    {
        while (_processJobs.Find(processJobId) is { } job)
        {
            var state = job.State;
            var result = state switch
            {
                ProcessJobState.Queued => action is ControlJobAction.RemoveJobs ? _processJobs.Dequeue(processJobId) : null,
                ProcessJobState.ProcessComplete or ProcessJobState.Aborting => null,
                _ when command is ControlJobCommand.Abort => _processJobs.Abort(processJobId),
                ProcessJobState.Stopping => null,
                _ => _processJobs.Stop(processJobId),
            };

            if (result is null)
            {
                return;
            }

            if (result.IsAccepted)
            {
                moved.Add(processJobId);

                return;
            }

            // The machine moves its process jobs too. One that moved on while it was being told is told
            // again, as what it is now.
            if (_processJobs.Find(processJobId)?.State == state)
            {
                refused[processJobId] = result.Reason;

                return;
            }
        }
    }

    private void OnProcessJobStateChanged(object? sender, ProcessJobStateChangedEventArgs arguments)
    {
        if (arguments.Current is ProcessJobState.ProcessComplete or null
            && _controlJobs.CurrentJobs.FirstOrDefault(control => Lists(control, arguments.Job.ProcessJobId)) is { } job)
        {
            // The application may remove it before the control job can end, which waits for a resume. One
            // that was taken out of the queue has not run, and only stops being waited for.
            if (arguments.Current is not null)
            {
                _ran.AddOrUpdate(job, job);
            }

            Finish(job.ControlJobId);
        }
    }
}
