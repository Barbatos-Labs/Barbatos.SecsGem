// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics.CodeAnalysis;
using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ControlJobs;

/// <summary>
/// The control jobs a machine has, and E94's rules about what may happen to them.
/// </summary>
/// <remarks>
/// <para>
/// No connection and no messages. A command arrives on <c>S16F27</c>, and a job is created and deleted as
/// an object on stream 14; <see cref="ControlJobEquipment"/> and <see cref="ControlJobObjectProvider"/>
/// translate both before they get here, so the state machine never sees a wire and can be tested
/// exhaustively without one.
/// </para>
/// <para>
/// <strong>What is enforced.</strong> A job can only be started from
/// <see cref="ControlJobState.WaitingForStart"/>, paused from
/// <see cref="ControlJobState.Executing"/> and resumed from
/// <see cref="ControlJobState.Paused"/>; it can only be cancelled while it is queued, and stopped or
/// aborted until it is over; a finished job cannot be moved at all; and a job can only be selected from
/// the head of the queue, while the machine has room for it. Room is <see cref="ConcurrentJobs"/>: so many
/// jobs run, and as many more are selected and have their material brought. That rule is the one most
/// worth having: it is the difference between a queue and a race.
/// </para>
/// <para>
/// Thread safety: one lock around every transition, with the events raised inside it after the
/// state has moved. A handler must queue rather than call back in.
/// </para>
/// </remarks>
public sealed class ControlJobManager
{
    private readonly Dictionary<string, ControlJob> _jobs = new(StringComparer.Ordinal);
    private readonly List<string> _queue = [];
    private readonly List<ControlJob> _current = [];
    private int _concurrentJobs = 1;
#if NET9_0_OR_GREATER
    private readonly Lock _gate = new();
#else
    private readonly object _gate = new();
#endif

    /// <summary>Raised after a control job is created, moves or is gone.</summary>
    /// <remarks>Raised inside the manager's lock. Queue the work; do not call back in.</remarks>
    public event EventHandler<ControlJobStateChangedEventArgs>? JobStateChanged;

    /// <summary>Raised after a queued job was put at the head of the queue.</summary>
    /// <remarks>
    /// <para>
    /// No transition, because the job is queued before and after. One of the two manuals has a collection
    /// event for it all the same, and says why: nothing else tells anybody that the order has changed when
    /// it was not they who asked. As there, it is raised each time <see cref="MoveToHead"/> succeeds, also
    /// for a job that was at the head already.
    /// </para>
    /// <para>
    /// Raised inside the manager's lock. Queue the work; do not call back in.
    /// </para>
    /// </remarks>
    public event EventHandler<ControlJobEventArgs>? MovedToHead;

    /// <summary>Raised after <see cref="Describe"/> has changed what a job is for.</summary>
    /// <remarks>
    /// No transition either. A machine that has acted on what the job said before, by asking for its carriers
    /// for instance, hears here that it says something else. Raised inside the manager's lock. Queue the work;
    /// do not call back in.
    /// </remarks>
    public event EventHandler<ControlJobChangedEventArgs>? JobChanged;

    /// <summary>Gets or sets how many jobs the queue holds, or <see langword="null"/> for no stated limit.</summary>
    /// <remarks>
    /// A create is refused while the queue is full. Only jobs that are queued count, so a job that is
    /// selected leaves room for another. It is the machine's configuration: it is not in a snapshot, and
    /// <see cref="Restore"/> does not turn away a job a host had already queued.
    /// </remarks>
    public ushort? QueueSpace { get; set; }

    /// <summary>Gets how many more jobs can be created now - E94's <c>QueueAvailableSpace</c>.</summary>
    /// <remarks>The most the number can say, 65535, for a machine that has stated no limit.</remarks>
    public ushort AvailableQueueSpace
    {
        get
        {
            lock (_gate)
            {
                return QueueSpace is { } space ? (ushort)Math.Max(space - _queue.Count, 0) : ushort.MaxValue;
            }
        }
    }

    /// <summary>What a machine has to say about a job before it is created or changed, or <see langword="null"/>.</summary>
    /// <remarks>
    /// Given the job's name and what was said about it. An error refuses it, and is the one the host is
    /// told: a process job this machine does not have, a rule it does not know. Called outside the
    /// manager's lock, so it may ask another manager, and this one.
    /// </remarks>
    public Func<string, ControlJobProperties, ServiceError?>? CheckProperties { get; set; }

    /// <summary>What becomes of a process job, by its name, or <see langword="null"/> for a machine that does not say.</summary>
    /// <remarks>
    /// <para>
    /// With this a control job has two attributes more, <c>CurrentPRJob</c> and <c>PRJobStatusList</c>.
    /// Without it a host is told that there are none of those names, which is better than an empty list: that
    /// would say that nothing runs. Answer <see langword="null"/> for a process job the machine does not have.
    /// </para>
    /// <para>
    /// Called outside the manager's lock. <c>ControlJobProcessBridge.Status</c> in
    /// <c>Barbatos.SecsGem.MaterialFlow</c> is one.
    /// </para>
    /// </remarks>
    public Func<string, ControlJobProcessStatus?>? ProcessJobStatus { get; set; }

    /// <summary>Whether this machine has a collection event of that number, or <see langword="null"/> for one that does not say.</summary>
    /// <remarks>
    /// Without this a job may name any event to pause it, and one that is no event of the machine's never
    /// does. With <c>GemEquipment</c> it is <c>equipment.Model.Events.ContainsKey</c>.
    /// </remarks>
    public Func<uint, bool>? KnowsEvent { get; set; }

    /// <summary>Whether a job that has process jobs ends when they do.</summary>
    /// <remarks>
    /// <para>
    /// Default <see langword="false"/>: this package has no process jobs, so a stop and an abort end the
    /// job at once, and <see cref="MaterialFinished"/> ends one that ran to its end.
    /// </para>
    /// <para>
    /// <see langword="true"/> is E94's own rule, for a machine that says when they are over by calling
    /// <see cref="ProcessJobsFinished"/>: a stop or an abort of a job that is not queued is put in
    /// <see cref="ControlJob.Ending"/> and the job keeps its state until then, and
    /// <see cref="MaterialFinished"/> is refused. A job that names no process job is not affected.
    /// <c>ControlJobProcessBridge</c> in <c>Barbatos.SecsGem.MaterialFlow</c> sets it.
    /// </para>
    /// </remarks>
    public bool EndsWithItsProcessJobs { get; set; }

    /// <summary>Gets the jobs this machine knows about.</summary>
    public IReadOnlyCollection<ControlJob> Jobs
    {
        get
        {
            lock (_gate)
            {
                return [.. _jobs.Values];
            }
        }
    }

    /// <summary>Gets the jobs waiting their turn, in the order they will be offered.</summary>
    /// <remarks>
    /// E94 lets a host reorder the queue, and a queue with no order is not one - so this is a list
    /// rather than a set, and <see cref="Reorder"/> is how a host changes it.
    /// </remarks>
    public IReadOnlyList<string> Queue
    {
        get
        {
            lock (_gate)
            {
                return [.. _queue];
            }
        }
    }

    /// <summary>How many control jobs this machine runs at a time.</summary>
    /// <remarks>
    /// <para>
    /// One unless set. As many again can be selected meanwhile, so that the next lot is brought while this
    /// one runs. One that is waiting for its start or is paused is running for this purpose: its material
    /// is in the machine. One that is over is not.
    /// </para>
    /// <para>
    /// Raising it starts what was waiting for room. Lowering it ends nothing.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Less than one.</exception>
    public int ConcurrentJobs
    {
        get
        {
            lock (_gate)
            {
                return _concurrentJobs;
            }
        }

        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);

            lock (_gate)
            {
                _concurrentJobs = value;
                StartWhatWaits();
            }
        }
    }

    /// <summary>Gets the jobs that are selected, waiting for their start or running.</summary>
    /// <remarks>Those that run first, and of each kind the one that was selected first.</remarks>
    public IReadOnlyList<ControlJob> CurrentJobs
    {
        get
        {
            lock (_gate)
            {
                return [.. _current.OrderBy(static job => job.State is ControlJobState.Selected)];
            }
        }
    }

    /// <summary>Gets the first of <see cref="CurrentJobs"/>, or <see langword="null"/>.</summary>
    /// <remarks>The job that runs if there is one, and otherwise the one that is selected to run next.</remarks>
    public ControlJob? Current
    {
        get
        {
            lock (_gate)
            {
                return _current.Find(static job => job.State is not ControlJobState.Selected) ?? _current.FirstOrDefault();
            }
        }
    }

    /// <summary>Creates a control job for some carriers, queued.</summary>
    /// <param name="controlJobId">What to call it.</param>
    /// <param name="carriers">The carriers its material comes in.</param>
    /// <param name="startMethod">Who starts it once its material is ready.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlJobId"/> is <see langword="null"/>.</exception>
    public ControlJobResult Create(
        string controlJobId,
        IReadOnlyList<string>? carriers = null,
        ControlJobStartMethod startMethod = ControlJobStartMethod.Automatic)
        => Create(controlJobId, new ControlJobProperties { Carriers = carriers, StartMethod = startMethod });

    /// <summary>Creates a control job, queued.</summary>
    /// <param name="controlJobId">What to call it.</param>
    /// <param name="properties">What it is for. What is not said there takes its default.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// A job starts <see cref="ControlJobState.Queued"/>, which is the only state E94 lets one
    /// begin in, and goes to the back of the queue. Refused while the queue holds as many as
    /// <see cref="QueueSpace"/>. A host creates one over the wire with S14F9, and has to
    /// name a process job there; a machine that has no process jobs creates one here without.
    /// </remarks>
    public ControlJobResult Create(string controlJobId, ControlJobProperties properties)
    {
        ArgumentNullException.ThrowIfNull(controlJobId);
        ArgumentNullException.ThrowIfNull(properties);

        if (controlJobId.Length == 0)
        {
            return ControlJobResult.Refused(
                ServiceErrorCodes.InsufficientParameters,
                "a control job needs an identifier.");
        }

        if (Find(controlJobId) is null && Check(controlJobId, properties) is { } error)
        {
            return new ControlJobResult { IsAccepted = false, Error = error };
        }

        lock (_gate)
        {
            if (_jobs.ContainsKey(controlJobId))
            {
                return ControlJobResult.Refused(
                    ServiceErrorCodes.ObjectIdentifierInUse,
                    $"control job '{controlJobId}' already exists.");
            }

            if (QueueSpace is { } space && _queue.Count >= space)
            {
                return ControlJobResult.Refused(
                    ServiceErrorCodes.Busy,
                    $"the queue holds {_queue.Count} of {space} control jobs.");
            }

            var job = new ControlJob(controlJobId);

            Apply(job, properties);
            _jobs[controlJobId] = job;
            _queue.Add(controlJobId);
            Raise(job, previous: null, ControlJobState.Queued);

            return ControlJobResult.Ok;
        }
    }

    /// <summary>Forgets a job that is over, or that is still queued.</summary>
    /// <param name="controlJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// A job that is over is E94's to delete once its material has left, which the machine knows, or when a
    /// host asks with S14F11. Deleting one that is still running would leave the material it owns with
    /// nothing to account for it - and a host that wants it gone sooner stops or aborts it first, which is a
    /// decision rather than a tidy-up.
    /// </para>
    /// <para>
    /// A queued job owns no material, and deleting it is calling it off: the event says
    /// <see cref="ControlJobCompletion.Cancelled"/>. One of the two manuals has S14F11 do this.
    /// </para>
    /// </remarks>
    public ControlJobResult Delete(string controlJobId)
    {
        ArgumentNullException.ThrowIfNull(controlJobId);

        lock (_gate)
        {
            if (!TryFind(controlJobId, out var job, out var refusal))
            {
                return refusal;
            }

            if (job.State is not (ControlJobState.Queued or ControlJobState.Completed))
            {
                return ControlJobResult.Refused(
                    ServiceErrorCodes.CommandNotValidForState,
                    $"control job '{controlJobId}' is {job.State}; only one that is {ControlJobState.Queued} or "
                    + $"{ControlJobState.Completed} can be deleted.");
            }

            Leave(job, job.State is ControlJobState.Queued ? ControlJobCompletion.Cancelled : job.Completion);

            return ControlJobResult.Ok;
        }
    }

    /// <summary>Finds a job.</summary>
    /// <param name="controlJobId">Which one.</param>
    /// <returns>The job, or <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlJobId"/> is <see langword="null"/>.</exception>
    public ControlJob? Find(string controlJobId)
    {
        ArgumentNullException.ThrowIfNull(controlJobId);

        lock (_gate)
        {
            return _jobs.GetValueOrDefault(controlJobId);
        }
    }

    /// <summary>Puts the queue in the order given.</summary>
    /// <param name="controlJobIds">The queued jobs, in the order they should be offered.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlJobIds"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Every queued job must appear exactly once: a reorder that left one out would be a deletion
    /// wearing a reorder's clothes, and one that named a job twice has no meaning at all. A job
    /// that is selected or running is not in the queue and naming it is refused.
    /// </remarks>
    public ControlJobResult Reorder(IReadOnlyList<string> controlJobIds)
    {
        ArgumentNullException.ThrowIfNull(controlJobIds);

        lock (_gate)
        {
            if (controlJobIds.Count != _queue.Count)
            {
                return ControlJobResult.Refused(
                    ServiceErrorCodes.ParametersImproperlySpecified,
                    $"the queue holds {_queue.Count} job(s) and the new order names {controlJobIds.Count}.");
            }

            HashSet<string> named = new(StringComparer.Ordinal);

            foreach (var controlJobId in controlJobIds)
            {
                if (!named.Add(controlJobId))
                {
                    return ControlJobResult.Refused(
                        ServiceErrorCodes.ParametersImproperlySpecified,
                        $"control job '{controlJobId}' is named twice.");
                }

                if (!_queue.Contains(controlJobId))
                {
                    return ControlJobResult.Refused(
                        ServiceErrorCodes.UnknownObjectInstance,
                        $"control job '{controlJobId}' is not in the queue.");
                }
            }

            _queue.Clear();
            _queue.AddRange(controlJobIds);

            return ControlJobResult.Ok;
        }
    }

    /// <summary>Changes what a job is for.</summary>
    /// <param name="controlJobId">Which job.</param>
    /// <param name="properties">What it is for now. What is not said there is left as it is.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// While the job is not <see cref="ControlJobState.Executing"/>, and neither over nor being ended. A
    /// running one is paused first. This is what the settable attributes on
    /// <see cref="ControlJobObjectProvider"/> go through, and all of it is done or none.
    /// </para>
    /// <para>
    /// Three things are narrower. From its start on, running or paused, a job's output can have a destination
    /// filled in that was left empty and nothing else, because the wafers have been sent. Its
    /// <see cref="ControlJobProperties.StartMethod"/> is settled once its material is there. And from then on it
    /// may be given a carrier and not lose one.
    /// </para>
    /// <para>
    /// A selected job that is given a new carrier waits for <see cref="MaterialReady"/> again.
    /// </para>
    /// </remarks>
    public ControlJobResult Describe(string controlJobId, ControlJobProperties properties)
    {
        ArgumentNullException.ThrowIfNull(controlJobId);
        ArgumentNullException.ThrowIfNull(properties);

        // Where the job stands comes first, and is asked again below, because the job may have moved.
        if (Find(controlJobId) is { } found
            && Settled(found, properties) is null
            && Check(controlJobId, properties) is { } error)
        {
            return new ControlJobResult { IsAccepted = false, Error = error };
        }

        lock (_gate)
        {
            if (!TryFind(controlJobId, out var job, out var refusal))
            {
                return refusal;
            }

            if (Settled(job, properties) is { } settled)
            {
                return new ControlJobResult { IsAccepted = false, Error = settled };
            }

            if (job.State is ControlJobState.Selected && properties.Carriers?.Except(job.Carriers).Any() is true)
            {
                job.IsMaterialReady = false;
            }

            Apply(job, properties);
            JobChanged?.Invoke(this, new ControlJobChangedEventArgs { Job = job, Properties = properties });

            return ControlJobResult.Ok;
        }
    }

    // ------------------------------------------------------------- the commands

    /// <summary>Performs one of the eight commands of <c>CTLJOBCMD</c>.</summary>
    /// <param name="controlJobId">Which job.</param>
    /// <param name="command">What to do.</param>
    /// <param name="action">
    /// What becomes of the process jobs of a job that is cancelled, stopped or aborted, or
    /// <see langword="null"/> when that was not said. No other command has one.
    /// </param>
    /// <returns>Whether it was allowed, with the refusing state named when it was not.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// A stop and an abort are allowed until the job is over. A cancel is only for one that is
    /// <see cref="ControlJobState.Queued"/>. A queued job that is ended by any of the three is forgotten: it
    /// is not in <see cref="Jobs"/> afterwards, and <see cref="JobStateChanged"/> says how it ended.
    /// </para>
    /// <para>
    /// This package has no process jobs, so <paramref name="action"/> is handed on:
    /// <see cref="ControlJob.Action"/> has it when the ending is announced. With
    /// <see cref="EndsWithItsProcessJobs"/>, a job being stopped can still be aborted and can be told
    /// nothing else.
    /// </para>
    /// </remarks>
    public ControlJobResult Command(string controlJobId, ControlJobCommand command, ControlJobAction? action = null)
    {
        ArgumentNullException.ThrowIfNull(controlJobId);

        if (action is { } said
            && (command is not (ControlJobCommand.Cancel or ControlJobCommand.Stop or ControlJobCommand.Abort) || !Enum.IsDefined(said)))
        {
            return ControlJobResult.Refused(
                ServiceErrorCodes.ParametersImproperlySpecified,
                Enum.IsDefined(said) ? $"{command} has no action." : $"{(byte)said} is no action.");
        }

        return command switch
        {
            ControlJobCommand.Start => Start(controlJobId),
            ControlJobCommand.Pause => Pause(controlJobId),
            ControlJobCommand.Resume => Resume(controlJobId),
            ControlJobCommand.Cancel => Finish(controlJobId, ControlJobCompletion.Cancelled, action),
            ControlJobCommand.Deselect => Deselect(controlJobId),
            ControlJobCommand.Stop => Finish(controlJobId, ControlJobCompletion.Stopped, action),
            ControlJobCommand.Abort => Finish(controlJobId, ControlJobCompletion.Aborted, action),
            ControlJobCommand.HeadOfQueue => MoveToHead(controlJobId),
            _ => ControlJobResult.Refused(
                ServiceErrorCodes.InvalidCommand,
                $"{(byte)command} is not a command this equipment knows."),
        };
    }

    /// <summary>Puts a queued job at the front of the queue.</summary>
    /// <param name="controlJobId">Which job.</param>
    /// <returns>Whether it was allowed. It is for the job that is already there.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// The job is still queued, so this is no transition: <see cref="MovedToHead"/> says it, and
    /// <see cref="JobStateChanged"/> is not raised.
    /// </remarks>
    public ControlJobResult MoveToHead(string controlJobId)
    {
        ArgumentNullException.ThrowIfNull(controlJobId);

        lock (_gate)
        {
            if (!TryFind(controlJobId, out var job, out var refusal))
            {
                return refusal;
            }

            if (job.State is not ControlJobState.Queued)
            {
                return ControlJobResult.Refused(
                    ServiceErrorCodes.CommandNotValidForState,
                    $"control job '{controlJobId}' is {job.State}; only a {ControlJobState.Queued} one can be moved "
                    + "to the head of the queue.");
            }

            _queue.Remove(controlJobId);
            _queue.Insert(0, controlJobId);
            MovedToHead?.Invoke(this, new ControlJobEventArgs { Job = job });

            return ControlJobResult.Ok;
        }
    }

    /// <summary>Selects the job at the head of the queue.</summary>
    /// <returns>Whether there was one and it was allowed. It is the last of <see cref="CurrentJobs"/> then.</returns>
    /// <remarks>
    /// For the machine to call when it has room for the next job, whichever that is.
    /// </remarks>
    public ControlJobResult SelectNext()
    {
        lock (_gate)
        {
            return _queue.Count > 0
                ? Select(_queue[0])
                : ControlJobResult.Refused(ServiceErrorCodes.CommandNotValidForState, "there is no control job in the queue.");
        }
    }

    /// <summary>Selects a job, which has to be the one at the head of the queue.</summary>
    /// <param name="controlJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// The queue is what a host was told, so a machine that wants another job first says so with
    /// <see cref="MoveToHead"/> or <see cref="Reorder"/>.
    /// </remarks>
    public ControlJobResult Select(string controlJobId)
    {
        ArgumentNullException.ThrowIfNull(controlJobId);

        lock (_gate)
        {
            if (!TryFind(controlJobId, out var job, out var refusal))
            {
                return refusal;
            }

            if (job.State is not ControlJobState.Queued)
            {
                return ControlJobResult.Refused(
                    ServiceErrorCodes.CommandNotValidForState,
                    $"control job '{controlJobId}' is {job.State}; only a {ControlJobState.Queued} one can be selected.");
            }

            // As many as the machine brings material for. One selected job too many is two things
            // believing they own the material, which is the fault this rule exists to make impossible.
            if (_current.FindAll(static one => one.State is ControlJobState.Selected) is { } selected && selected.Count >= _concurrentJobs)
            {
                return ControlJobResult.Refused(
                    ServiceErrorCodes.Busy,
                    $"control job '{selected[0].ControlJobId}' is already {ControlJobState.Selected}.");
            }

            if (_queue[0] != controlJobId)
            {
                return ControlJobResult.Refused(
                    ServiceErrorCodes.CommandNotValidForState,
                    $"control job '{controlJobId}' is not at the head of the queue; '{_queue[0]}' is.");
            }

            _queue.RemoveAt(0);
            Move(job, ControlJobState.Selected);

            return ControlJobResult.Ok;
        }
    }

    /// <summary>Puts a selected job back in the queue.</summary>
    /// <param name="controlJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Only from <see cref="ControlJobState.Selected"/>: once it has gone on from there a job is stopped or
    /// aborted, not deselected. It goes to the head of the queue, and the job that was there becomes the
    /// selected one, which E94 says in the same sentence. With nobody else queued, nothing is selected
    /// until the machine selects again.
    /// </remarks>
    public ControlJobResult Deselect(string controlJobId)
    {
        ArgumentNullException.ThrowIfNull(controlJobId);

        lock (_gate)
        {
            if (!TryFind(controlJobId, out var job, out var refusal))
            {
                return refusal;
            }

            if (job.Ending is not null)
            {
                return BeingEnded(job);
            }

            if (job.State is not ControlJobState.Selected)
            {
                return ControlJobResult.Refused(
                    ServiceErrorCodes.CommandNotValidForState,
                    $"control job '{controlJobId}' is {job.State}; only a {ControlJobState.Selected} one can be deselected.");
            }

            var next = _queue.Count > 0 ? _jobs[_queue[0]] : null;

            if (next is not null)
            {
                _queue.RemoveAt(0);
            }

            _queue.Insert(0, controlJobId);
            Move(job, ControlJobState.Queued);

            if (next is not null)
            {
                Move(next, ControlJobState.Selected);
            }

            return ControlJobResult.Ok;
        }
    }

    /// <summary>The material a selected job needs is ready.</summary>
    /// <param name="controlJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// The machine's own transition rather than a host command - the carriers have arrived, the
    /// substrates are mapped - and the one place <see cref="ControlJobStartMethod"/> decides
    /// anything: an automatic job starts here, and a host-initiated one waits. While the machine runs as
    /// many jobs as it can the job stays <see cref="ControlJobState.Selected"/>, with
    /// <see cref="ControlJob.IsMaterialReady"/>, and goes on by itself when another one is over.
    /// </remarks>
    public ControlJobResult MaterialReady(string controlJobId)
    {
        ArgumentNullException.ThrowIfNull(controlJobId);

        lock (_gate)
        {
            if (!TryFind(controlJobId, out var job, out var refusal))
            {
                return refusal;
            }

            if (job.Ending is not null)
            {
                return BeingEnded(job);
            }

            if (job.State is not ControlJobState.Selected)
            {
                return ControlJobResult.Refused(
                    ServiceErrorCodes.CommandNotValidForState,
                    $"control job '{controlJobId}' is {job.State}; material can only become ready for a "
                    + $"{ControlJobState.Selected} one.");
            }

            job.IsMaterialReady = true;
            StartWhatWaits();

            return ControlJobResult.Ok;
        }
    }

    /// <summary>Starts a job that is waiting for a host to say so.</summary>
    /// <param name="controlJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlJobId"/> is <see langword="null"/>.</exception>
    public ControlJobResult Start(string controlJobId)
    {
        ArgumentNullException.ThrowIfNull(controlJobId);

        lock (_gate)
        {
            if (!TryFind(controlJobId, out var job, out var refusal))
            {
                return refusal;
            }

            if (job.Ending is not null)
            {
                return BeingEnded(job);
            }

            if (job.State is not ControlJobState.WaitingForStart)
            {
                return ControlJobResult.Refused(
                    ServiceErrorCodes.CommandNotValidForState,
                    $"control job '{controlJobId}' is {job.State}; only one that is "
                    + $"{ControlJobState.WaitingForStart} can be started.");
            }

            Move(job, ControlJobState.Executing);

            return ControlJobResult.Ok;
        }
    }

    /// <summary>Holds a running job.</summary>
    /// <param name="controlJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlJobId"/> is <see langword="null"/>.</exception>
    public ControlJobResult Pause(string controlJobId)
    {
        ArgumentNullException.ThrowIfNull(controlJobId);

        lock (_gate)
        {
            if (!TryFind(controlJobId, out var job, out var refusal))
            {
                return refusal;
            }

            if (job.Ending is not null)
            {
                return BeingEnded(job);
            }

            if (job.State is not ControlJobState.Executing)
            {
                return ControlJobResult.Refused(
                    ServiceErrorCodes.CommandNotValidForState,
                    $"control job '{controlJobId}' is {job.State}; only an {ControlJobState.Executing} one can be paused.");
            }

            Move(job, ControlJobState.Paused);

            return ControlJobResult.Ok;
        }
    }

    /// <summary>Holds the running jobs that are to pause at a collection event - <c>PauseEvent</c>.</summary>
    /// <param name="eventId">The CEID of the event that has just happened.</param>
    /// <returns>The jobs that were paused.</returns>
    /// <remarks>
    /// Whether a host is told of the event has nothing to do with it. This package sees no collection event,
    /// so a machine calls this at each one: <c>GemEquipment.EventOccurred</c> is where they are.
    /// </remarks>
    public IReadOnlyList<string> PauseOnEvent(uint eventId)
    {
        List<string> paused = [];

        lock (_gate)
        {
            foreach (var job in _current.ToArray())
            {
                if (job.PauseEventIds.Contains(eventId) && job.State is ControlJobState.Executing && job.Ending is null)
                {
                    Move(job, ControlJobState.Paused);
                    paused.Add(job.ControlJobId);
                }
            }
        }

        return paused;
    }

    /// <summary>Lets a held job carry on.</summary>
    /// <param name="controlJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlJobId"/> is <see langword="null"/>.</exception>
    public ControlJobResult Resume(string controlJobId)
    {
        ArgumentNullException.ThrowIfNull(controlJobId);

        lock (_gate)
        {
            if (!TryFind(controlJobId, out var job, out var refusal))
            {
                return refusal;
            }

            if (job.Ending is not null)
            {
                return BeingEnded(job);
            }

            if (job.State is not ControlJobState.Paused)
            {
                return ControlJobResult.Refused(
                    ServiceErrorCodes.CommandNotValidForState,
                    $"control job '{controlJobId}' is {job.State}; only a {ControlJobState.Paused} one can be resumed.");
            }

            Move(job, ControlJobState.Executing);

            return ControlJobResult.Ok;
        }
    }

    /// <summary>All the job's material has been dealt with.</summary>
    /// <param name="controlJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// The machine's own ending, as against the three a host can ask for. Only from
    /// <see cref="ControlJobState.Executing"/>: a paused job has not finished, it has stopped, and
    /// calling that completion would tell a host the lot is done. Refused for a job that
    /// <see cref="EndsWithItsProcessJobs">ends with its process jobs</see>.
    /// </remarks>
    public ControlJobResult MaterialFinished(string controlJobId)
    {
        ArgumentNullException.ThrowIfNull(controlJobId);

        lock (_gate)
        {
            if (!TryFind(controlJobId, out var job, out var refusal))
            {
                return refusal;
            }

            if (job.State is not ControlJobState.Executing)
            {
                return ControlJobResult.Refused(
                    ServiceErrorCodes.CommandNotValidForState,
                    $"control job '{controlJobId}' is {job.State}; only an {ControlJobState.Executing} one can finish.");
            }

            if (EndsWithItsProcessJobs && job.Processing.Count > 0)
            {
                return ControlJobResult.Refused(
                    ServiceErrorCodes.CommandNotValidForState,
                    $"control job '{controlJobId}' ends when its process jobs do.");
            }

            Finish(job, ControlJobCompletion.Completed);

            return ControlJobResult.Ok;
        }
    }

    /// <summary>None of the job's process jobs is running and none is to start.</summary>
    /// <param name="controlJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Ends a job that is being stopped or aborted, whatever its state, the way
    /// <see cref="ControlJob.Ending"/> says; and one that is <see cref="ControlJobState.Executing"/> as
    /// <see cref="ControlJobCompletion.Completed"/>. A paused job that nobody is ending is refused, and
    /// ends once it is resumed.
    /// </remarks>
    public ControlJobResult ProcessJobsFinished(string controlJobId)
    {
        ArgumentNullException.ThrowIfNull(controlJobId);

        lock (_gate)
        {
            if (!TryFind(controlJobId, out var job, out var refusal))
            {
                return refusal;
            }

            if (job.Ending is null && job.State is not ControlJobState.Executing)
            {
                return ControlJobResult.Refused(
                    ServiceErrorCodes.CommandNotValidForState,
                    $"control job '{controlJobId}' is {job.State}; only one that is {ControlJobState.Executing} "
                    + "or is being ended can finish.");
            }

            Finish(job, job.Ending ?? ControlJobCompletion.Completed);

            return ControlJobResult.Ok;
        }
    }

    // --------------------------------------------------------- outliving the process

    /// <summary>Writes down everything this manager holds.</summary>
    /// <returns>A faithful record, including the states a restart will not claim again.</returns>
    /// <remarks>Taken under the manager's lock, so the jobs and the queue can never disagree.</remarks>
    public ControlJobManagerSnapshot Capture()
    {
        lock (_gate)
        {
            return new ControlJobManagerSnapshot
            {
                Jobs = [.. _jobs.Values.Select(job => new ControlJobSnapshot
                {
                    ControlJobId = job.ControlJobId,
                    State = job.State,
                    Completion = job.Completion,
                    Action = job.Action,
                    Ending = job.Ending,
                    Carriers = [.. job.Carriers],
                    StartMethod = job.StartMethod,
                    ProcessOrder = job.ProcessOrder,
                    Processing = [.. job.Processing],
                    MaterialOutput = [.. job.MaterialOutput],
                    MaterialOutputByStatus = [.. job.MaterialOutputByStatus],
                    PauseEventIds = [.. job.PauseEventIds],
                    DataCollectionPlan = job.DataCollectionPlan,
                })],
                Queue = [.. _queue],
            };
        }
    }

    /// <summary>Reads a snapshot back into a manager that has no jobs yet.</summary>
    /// <param name="snapshot">What <see cref="Capture"/> wrote.</param>
    /// <returns>What came back, and what a restarted machine was not allowed to claim.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// A job's definition is a host instruction, so all of it comes back: the carriers it names,
    /// the start method, the process jobs and their order, where the material goes, and the order of the queue. A machine that
    /// came back with its lots in a different order would run the wrong one next.
    /// </para>
    /// <para>
    /// <strong>What does not come back is a job in the middle of running.</strong>
    /// <see cref="ControlJobState.Queued"/> is the one state a restart can honestly keep - the
    /// job has not started, and it is still wanted. Everything else was in progress when the
    /// power went, so it comes back over, and <see cref="ControlJobCompletion.Aborted"/>: nobody finished
    /// what was in progress. <see cref="ControlJobCompletion.Cancelled"/> is only for a job that was still
    /// queued.
    /// </para>
    /// <para>
    /// Restoring either as it was would have the machine telling a host it is running a lot it is
    /// not, and putting them back in the queue would be worse: it would lose the fact that some of
    /// the material has already been through, and a host would reasonably expect a fresh lot. A
    /// job that has ended comes back as itself, with the completion it recorded, because that is
    /// history rather than a claim about now.
    /// </para>
    /// <para>
    /// Refused outright for a manager that already has jobs. Nothing is raised while restoring:
    /// these are not transitions a host should hear about as though the machine had just made
    /// them, and the endings above in particular are a restart's bookkeeping rather than news.
    /// </para>
    /// </remarks>
    public ControlJobRestoreReport Restore(ControlJobManagerSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        lock (_gate)
        {
            if (_jobs.Count > 0)
            {
                return ControlJobRestoreReport.Denied(
                    $"this manager already has {_jobs.Count} control job(s); a snapshot is read into an empty one.");
            }

            List<string> restored = [];
            Dictionary<string, string> adjusted = new(StringComparer.Ordinal);

            foreach (var job in snapshot.Jobs)
            {
                if (job.ControlJobId.Length == 0)
                {
                    continue;
                }

                var (state, completion) = job.State switch
                {
                    ControlJobState.Queued => (ControlJobState.Queued, (ControlJobCompletion?)null),
                    ControlJobState.Completed => (ControlJobState.Completed, job.Completion),
                    _ => (ControlJobState.Completed, ControlJobCompletion.Aborted),
                };

                _jobs[job.ControlJobId] = new ControlJob(job.ControlJobId)
                {
                    State = state,
                    Completion = completion,
                    Action = job.Action,
                    Carriers = [.. job.Carriers],
                    StartMethod = job.StartMethod,
                    ProcessOrder = job.ProcessOrder,
                    Processing = [.. job.Processing],
                    MaterialOutput = [.. job.MaterialOutput],
                    MaterialOutputByStatus = [.. job.MaterialOutputByStatus],
                    PauseEventIds = [.. job.PauseEventIds],
                    DataCollectionPlan = job.DataCollectionPlan,
                };

                if (state != job.State)
                {
                    adjusted[job.ControlJobId] =
                        $"was {job.State} when the machine stopped, so it comes back {state} ({completion}): "
                        + "a restarted machine is not running a lot, and E94 records how a job ended beside "
                        + "the one ending it has.";
                }

                restored.Add(job.ControlJobId);
            }

            // Only the jobs that really are queued, in the order the host asked for. A finished
            // job in the queue would be offered as the next lot.
            foreach (var controlJobId in snapshot.Queue)
            {
                if (_jobs.TryGetValue(controlJobId, out var queued)
                    && queued.State is ControlJobState.Queued
                    && !_queue.Contains(controlJobId))
                {
                    _queue.Add(controlJobId);
                }
            }

            return new ControlJobRestoreReport
            {
                IsAccepted = true,
                Restored = restored,
                Adjusted = adjusted,
            };
        }
    }

    // --------------------------------------------------------------- the pieces

    /// <summary>What is wrong with what was said about a job, or <see langword="null"/>.</summary>
    private ServiceError? Check(string controlJobId, ControlJobProperties properties)
    {
        if (properties.Carriers is { } carriers && carriers.Any(string.IsNullOrEmpty))
        {
            return new ServiceError(ServiceErrorCodes.InvalidAttributeValue, "a carrier needs an identifier.");
        }

        if (properties.StartMethod is { } startMethod && !Enum.IsDefined(startMethod))
        {
            return new ServiceError(ServiceErrorCodes.InvalidAttributeValue, $"{(int)startMethod} is no start method.");
        }

        if (properties.ProcessOrder is { } processOrder && !Enum.IsDefined(processOrder))
        {
            return new ServiceError(ServiceErrorCodes.InvalidAttributeValue, $"{(byte)processOrder} is no process order.");
        }

        foreach (var eventId in properties.PauseEventIds ?? [])
        {
            if (KnowsEvent is { } knows && !knows(eventId))
            {
                return new ServiceError(ServiceErrorCodes.VerificationError, $"this machine has no collection event {eventId}.");
            }
        }

        if (properties.PauseEventIds is { } events && events.Distinct().Count() != events.Count)
        {
            return new ServiceError(ServiceErrorCodes.VerificationError, "a collection event that pauses the job is named twice.");
        }

        return CheckProperties?.Invoke(controlJobId, properties);
    }

    /// <summary>What of this can no longer be changed about a job, or <see langword="null"/>.</summary>
    private static ServiceError? Settled(ControlJob job, ControlJobProperties said)
    {
        static ServiceError TooLate(string what) => new(ServiceErrorCodes.CommandNotValidForState, what);

        if (job.IsFinished || job.Ending is not null)
        {
            return TooLate($"control job '{job.ControlJobId}' is {(job.IsFinished ? job.State : "being ended")}, and is not changed any more.");
        }

        var isMoreThanOutput = said.Processing is not null
            || said.Carriers is not null
            || said.StartMethod is not null
            || said.ProcessOrder is not null
            || said.MaterialOutputByStatus is not null
            || said.PauseEventIds is not null
            || said.DataCollectionPlan is not null;

        if (job.State is ControlJobState.Executing && isMoreThanOutput)
        {
            return TooLate($"control job '{job.ControlJobId}' is {job.State}; pause it to change it.");
        }

        if (job.State is not (ControlJobState.Queued or ControlJobState.Selected))
        {
            if (said.StartMethod is not null)
            {
                return TooLate($"control job '{job.ControlJobId}' is {job.State}; how it starts is settled.");
            }

            if (said.Carriers is { } carriers && job.Carriers.Except(carriers).FirstOrDefault() is { } lost)
            {
                return TooLate($"control job '{job.ControlJobId}' is {job.State}, and carrier '{lost}' has come in for it.");
            }
        }

        return job.IsActive && said.MaterialOutput is { } output && !IsFilledIn(job.MaterialOutput, output)
            ? new ServiceError(
                ServiceErrorCodes.VerificationError,
                $"control job '{job.ControlJobId}' has started, so only a destination that was left empty can be said.")
            : null;
    }

    /// <summary>Whether one output is the other with nothing changed but destinations that were empty.</summary>
    private static bool IsFilledIn(IReadOnlyList<ControlJobMaterialMove> before, IReadOnlyList<ControlJobMaterialMove> after)
    {
        static bool Same(ControlJobSlots? one, ControlJobSlots? other)
            => one?.CarrierId == other?.CarrierId && (one?.Slots ?? []).SequenceEqual(other?.Slots ?? []);

        return before.Count == after.Count
            && before.Zip(after).All(static pair =>
                Same(pair.First.Source, pair.Second.Source)
                && (pair.First.Destination is null || Same(pair.First.Destination, pair.Second.Destination)));
    }

    /// <summary>Puts on a job what was said about it, copying every list.</summary>
    private static void Apply(ControlJob job, ControlJobProperties said)
    {
        job.Carriers = said.Carriers is null ? job.Carriers : [.. said.Carriers];
        job.StartMethod = said.StartMethod ?? job.StartMethod;
        job.ProcessOrder = said.ProcessOrder ?? job.ProcessOrder;
        job.Processing = said.Processing is null ? job.Processing : [.. said.Processing];
        job.MaterialOutput = said.MaterialOutput is null ? job.MaterialOutput : [.. said.MaterialOutput];
        job.MaterialOutputByStatus = said.MaterialOutputByStatus is null
            ? job.MaterialOutputByStatus
            : [.. said.MaterialOutputByStatus];
        job.PauseEventIds = said.PauseEventIds is null ? job.PauseEventIds : [.. said.PauseEventIds];
        job.DataCollectionPlan = said.DataCollectionPlan ?? job.DataCollectionPlan;
    }

    private ControlJobResult Finish(string controlJobId, ControlJobCompletion completion, ControlJobAction? action)
    {
        lock (_gate)
        {
            if (!TryFind(controlJobId, out var job, out var refusal))
            {
                return refusal;
            }

            if (job.IsFinished)
            {
                return ControlJobResult.Refused(
                    ServiceErrorCodes.CommandNotValidForState,
                    $"control job '{controlJobId}' is already {job.State} ({job.Completion}).");
            }

            if (completion is ControlJobCompletion.Cancelled && job.State is not ControlJobState.Queued)
            {
                return ControlJobResult.Refused(
                    ServiceErrorCodes.CommandNotValidForState,
                    $"control job '{controlJobId}' is {job.State}; only a {ControlJobState.Queued} one can be cancelled. "
                    + "Stop or abort it.");
            }

            if (job.Ending is { } ending && (ending == completion || ending is ControlJobCompletion.Aborted))
            {
                return BeingEnded(job);
            }

            job.Action = action ?? job.Action;

            // E94 has no state for a job that ended before it was selected: it is taken out of the queue and
            // there is no such job.
            if (job.State is ControlJobState.Queued)
            {
                Leave(job, completion);

                return ControlJobResult.Ok;
            }

            if (EndsWithItsProcessJobs && job.Processing.Count > 0)
            {
                job.Ending = completion;

                return ControlJobResult.Ok;
            }

            Finish(job, completion);

            return ControlJobResult.Ok;
        }
    }

    private static ControlJobResult BeingEnded(ControlJob job)
        => ControlJobResult.Refused(
            ServiceErrorCodes.CommandNotValidForState,
            $"control job '{job.ControlJobId}' is {job.State} and is being "
            + $"{(job.Ending is ControlJobCompletion.Aborted ? "aborted" : "stopped")}.");

    private void Finish(ControlJob job, ControlJobCompletion completion)
    {
        job.Ending = null;
        job.Completion = completion;

        Move(job, ControlJobState.Completed);
        StartWhatWaits();
    }

    /// <summary>Lets selected jobs whose material is ready go on, as many as there is room for.</summary>
    private void StartWhatWaits()
    {
        foreach (var job in _current.FindAll(static one => one is { State: ControlJobState.Selected, IsMaterialReady: true, Ending: null }))
        {
            if (_current.Count(static one => one.State is not ControlJobState.Selected) >= _concurrentJobs)
            {
                return;
            }

            Move(
                job,
                job.StartMethod is ControlJobStartMethod.Automatic
                    ? ControlJobState.Executing
                    : ControlJobState.WaitingForStart);
        }
    }

    /// <summary>Lets go of a job, and says so.</summary>
    private void Leave(ControlJob job, ControlJobCompletion? completion)
    {
        _jobs.Remove(job.ControlJobId);
        _queue.Remove(job.ControlJobId);
        job.Completion = completion;

        Raise(job, job.State, current: null);
    }

    private bool TryFind(
        string controlJobId,
        [NotNullWhen(true)] out ControlJob? job,
        out ControlJobResult refusal)
    {
        if (!_jobs.TryGetValue(controlJobId, out job))
        {
            refusal = ControlJobResult.Refused(
                ServiceErrorCodes.UnknownObjectInstance,
                $"there is no control job '{controlJobId}'.");

            return false;
        }

        refusal = ControlJobResult.Ok;

        return true;
    }

    /// <summary>Moves a job and announces it, in that order.</summary>
    /// <remarks>In that order, so a handler reading the job sees the state the event announces.</remarks>
    private void Move(ControlJob job, ControlJobState next)
    {
        var previous = job.State;
        job.State = next;

        if (next is ControlJobState.Selected)
        {
            _current.Add(job);
        }
        else if (next is ControlJobState.Queued or ControlJobState.Completed)
        {
            _current.Remove(job);
            job.IsMaterialReady = false;
        }

        Raise(job, previous, next);
    }

    private void Raise(ControlJob job, ControlJobState? previous, ControlJobState? current)
        => JobStateChanged?.Invoke(this, new ControlJobStateChangedEventArgs
        {
            Job = job,
            Previous = previous,
            Current = current,
            Completion = job.Completion,
        });
}
