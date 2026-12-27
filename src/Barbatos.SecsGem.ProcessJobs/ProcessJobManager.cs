// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ProcessJobs;

/// <summary>
/// The process jobs a machine has, and E40's rules about what may happen to them.
/// </summary>
/// <remarks>
/// <para>
/// No connection and no messages, the same shape E87's manager, E90's tracker and E94's manager
/// have - even though E40, unlike the last two, does have a message set of its own.
/// <see cref="ProcessJobEquipment"/> puts stream 16 in front of this, and keeping the two apart is
/// what lets the whole of E40's sequencing be tested without a wire.
/// </para>
/// <para>
/// <strong>Several jobs at once, on purpose.</strong> E94's manager refuses to select a second
/// control job, because a lot is one lot. A process job is one piece of work, and a tool with four
/// chambers runs four of them - so there is no "current job" here, and nothing stops two jobs
/// processing together. What is bounded instead is how many it holds: see <see cref="JobSpace"/>.
/// </para>
/// <para>
/// Thread safety: one lock around every transition, with the events raised inside it after the
/// state has moved. A handler must queue rather than call back in.
/// </para>
/// </remarks>
public sealed class ProcessJobManager
{
    private readonly Dictionary<string, ProcessJob> _jobs = new(StringComparer.Ordinal);
    private readonly List<string> _queue = [];
    private uint _named;
#if NET9_0_OR_GREATER
    private readonly Lock _gate = new();
#else
    private readonly object _gate = new();
#endif

    /// <summary>Raised after a process job is created, moves or is gone.</summary>
    /// <remarks>
    /// Raised inside the manager's lock. Queue the work; do not call back in. Nothing goes to the host by
    /// itself: see <see cref="ProcessJobStateChangedEventArgs"/>.
    /// </remarks>
    public event EventHandler<ProcessJobStateChangedEventArgs>? JobStateChanged;

    /// <summary>Gets or sets how many jobs this machine can hold.</summary>
    /// <remarks>
    /// <see langword="null"/>, the default, is "no stated limit" rather than zero. The jobs that are
    /// over count until <see cref="Remove"/> forgets them. What S16F22 answers is what is left:
    /// <see cref="RemainingSpace"/>.
    /// </remarks>
    public ushort? JobSpace { get; set; }

    /// <summary>Gets how many more jobs can be created - <c>PRJOBSPACE</c>.</summary>
    /// <remarks>
    /// The most the item can say, 65535, for a machine that has stated no limit.
    /// </remarks>
    public ushort RemainingSpace
    {
        get
        {
            lock (_gate)
            {
                return JobSpace is { } space ? (ushort)Math.Max(space - _jobs.Count, 0) : ushort.MaxValue;
            }
        }
    }

    /// <summary>Gets or sets the machine's own objection to a job, or <see langword="null"/> to have none.</summary>
    /// <remarks>
    /// <para>
    /// This manager knows E40's rules and not which recipes a machine has, which variables they take or
    /// which carriers are on its ports. Without this a job for a recipe nobody has is accepted, and the
    /// host is told so. Return what is wrong, or <see langword="null"/> when nothing is.
    /// </para>
    /// <para>
    /// Asked about a job that is being created, and about one whose recipe or recipe variables are being
    /// changed, each time with the whole job as it would become. Called inside the manager's lock: do
    /// not call back in.
    /// </para>
    /// </remarks>
    public Func<ProcessJobDefinition, ServiceError?>? CheckDefinition { get; set; }

    /// <summary>Whether this machine has a collection event of that number, or <see langword="null"/> for one that does not say.</summary>
    /// <remarks>
    /// Without this a job may name any event to pause it, and one that is no event of the machine's never
    /// does. With <c>GemEquipment</c> it is <c>equipment.Model.Events.ContainsKey</c>. Called inside the
    /// manager's lock: do not call back in.
    /// </remarks>
    public Func<uint, bool>? KnowsEvent { get; set; }

    /// <summary>Gets in what order material is worked through - <c>PRMTRLORDER</c>.</summary>
    /// <remarks>
    /// The host sets it with S16F29 and this class only keeps it: which wafer goes next is the
    /// machine's business.
    /// </remarks>
    public ProcessJobMaterialOrder MaterialOrder { get; private set; } = ProcessJobMaterialOrder.ArrivalSequence;

    /// <summary>Gets or sets the orders this machine can work in. All three to begin with.</summary>
    /// <remarks>Take out what the machine cannot do: <see cref="SetMaterialOrder"/> says no to the rest.</remarks>
    public IReadOnlyCollection<ProcessJobMaterialOrder> SupportedMaterialOrders { get; set; }
        = Enum.GetValues<ProcessJobMaterialOrder>();

    /// <summary>Gets the jobs this machine knows about.</summary>
    public IReadOnlyCollection<ProcessJob> Jobs
    {
        get
        {
            lock (_gate)
            {
                return [.. _jobs.Values];
            }
        }
    }

    /// <summary>Gets the queued jobs, in the order they will be taken up.</summary>
    /// <remarks>
    /// Only the ones still <see cref="ProcessJobState.Queued"/>: a job the machine has taken up is
    /// no longer waiting its turn, which is what makes <see cref="QueuePosition"/> mean something.
    /// A snapshot, taken under the lock.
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

    /// <summary>Creates a process job, queued - S16F3, S16F11 and S16F15.</summary>
    /// <param name="definition">What it is to be.</param>
    /// <returns>Whether it was allowed, and the job's name.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="definition"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// Refused without a recipe, with a name that is empty or taken, with more jobs than
    /// <see cref="JobSpace"/>, with recipe variables on a job that runs its recipe as it is, with a
    /// variable given twice, and for whatever <see cref="CheckDefinition"/> says.
    /// </para>
    /// <para>
    /// A definition with no name gets one from the machine: <c>PRJOB-1</c> and so on, never one that is
    /// taken, and never one this manager gave before - which is why the count is in the snapshot.
    /// </para>
    /// </remarks>
    public ProcessJobResult Create(ProcessJobDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        if (definition.ProcessJobId is { Length: 0 })
        {
            return ProcessJobResult.Refused(
                string.Empty,
                ServiceErrorCodes.InsufficientParameters,
                "a process job needs an identifier.");
        }

        lock (_gate)
        {
            var processJobId = definition.ProcessJobId ?? string.Empty;

            if (processJobId.Length > 0 && _jobs.ContainsKey(processJobId))
            {
                return ProcessJobResult.Refused(
                    processJobId,
                    ServiceErrorCodes.ObjectIdentifierInUse,
                    $"process job '{processJobId}' already exists.");
            }

            if (JobSpace is { } space && _jobs.Count >= space)
            {
                return ProcessJobResult.Refused(
                    processJobId,
                    ServiceErrorCodes.Busy,
                    $"this machine holds {_jobs.Count} of {space} process jobs.");
            }

            var named = _named;

            while (processJobId.Length == 0 || _jobs.ContainsKey(processJobId))
            {
                named++;
                processJobId = "PRJOB-" + named.ToString(CultureInfo.InvariantCulture);
            }

            // Copied before it is judged, so what is checked is what is kept.
            var kept = new ProcessJobDefinition
            {
                ProcessJobId = processJobId,
                RecipeId = definition.RecipeId,
                Material = definition.Material,
                RecipeMethod = definition.RecipeMethod,
                Parameters = [.. definition.Parameters],
                StartsAutomatically = definition.StartsAutomatically,
                PauseEventIds = [.. definition.PauseEventIds],
            };

            if ((Objection(kept) ?? UnknownIn(kept.PauseEventIds)) is { } error)
            {
                return ProcessJobResult.Refused(definition.ProcessJobId ?? string.Empty, error);
            }

            _named = named;
            _jobs[processJobId] = new ProcessJob(processJobId)
            {
                RecipeId = kept.RecipeId,
                Material = kept.Material,
                StartsAutomatically = kept.StartsAutomatically,
                RecipeMethod = kept.RecipeMethod,
                PauseEventIds = kept.PauseEventIds,
                Parameters = kept.Parameters,
            };

            _queue.Add(processJobId);
            Raise(_jobs[processJobId], previous: null, ProcessJobState.Queued);

            return ProcessJobResult.Accepted(processJobId);
        }
    }

    /// <summary>Takes a job out of the queue before the machine has taken it up - S16F17.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Only a job that is still <see cref="ProcessJobState.Queued"/>, and it leaves nothing behind. The
    /// event says that it is gone, with <see cref="ProcessJobCompletion.Cancelled"/>. A
    /// <see cref="Cancel"/> does the same.
    /// </remarks>
    public ProcessJobResult Dequeue(string processJobId)
        => Forget(processJobId, ProcessJobState.Queued, "taken out of the queue");

    /// <summary>Forgets a job that is over, once its material has left.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// The machine calls this and no message asks for it. A job that is over stays readable - and takes
    /// up room in <see cref="JobSpace"/> - until then. It is also when the job is complete in E40's sense:
    /// the event carries <see cref="ProcessJobMilestone.Complete"/>, which a host may be waiting for.
    /// </remarks>
    public ProcessJobResult Remove(string processJobId)
        => Forget(processJobId, ProcessJobState.ProcessComplete, "forgotten");

    /// <summary>Finds a job.</summary>
    /// <param name="processJobId">Which one.</param>
    /// <returns>The job, or <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobId"/> is <see langword="null"/>.</exception>
    public ProcessJob? Find(string processJobId)
    {
        ArgumentNullException.ThrowIfNull(processJobId);

        lock (_gate)
        {
            return _jobs.GetValueOrDefault(processJobId);
        }
    }

    /// <summary>Where a job is in the queue.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <returns>Its place, counting from one, or zero for a job that is not waiting.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Counting from one, so zero can mean "not in the queue" - which is the answer for a job the
    /// machine has already taken up, and for one that is over. No message of stream 16 asks for this.
    /// </remarks>
    public ushort QueuePosition(string processJobId)
    {
        ArgumentNullException.ThrowIfNull(processJobId);

        lock (_gate)
        {
            var index = _queue.IndexOf(processJobId);

            return index < 0 ? (ushort)0 : (ushort)(index + 1);
        }
    }

    /// <summary>Puts the queue in the order given.</summary>
    /// <param name="processJobIds">The queued jobs, in the order they should be taken up.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobIds"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Every queued job exactly once: a reorder that left one out would be a deletion wearing a
    /// reorder's clothes, one that named a job twice has no meaning, and one that named a job the
    /// machine has already taken up is asking for a wafer to go back in the pool. No message of stream 16
    /// asks for this either, so it is the machine's to decide.
    /// </remarks>
    public ProcessJobResult Reorder(IReadOnlyList<string> processJobIds)
    {
        ArgumentNullException.ThrowIfNull(processJobIds);

        lock (_gate)
        {
            if (processJobIds.Count != _queue.Count)
            {
                return ProcessJobResult.Refused(
                    string.Empty,
                    ServiceErrorCodes.ParametersImproperlySpecified,
                    $"the queue holds {_queue.Count} job(s) and the new order names {processJobIds.Count}.");
            }

            HashSet<string> named = new(StringComparer.Ordinal);

            foreach (var processJobId in processJobIds)
            {
                if (!named.Add(processJobId))
                {
                    return ProcessJobResult.Refused(
                        processJobId,
                        ServiceErrorCodes.ParametersImproperlySpecified,
                        $"process job '{processJobId}' is named twice.");
                }

                if (!_queue.Contains(processJobId))
                {
                    return ProcessJobResult.Refused(
                        processJobId,
                        ServiceErrorCodes.UnknownObjectInstance,
                        $"process job '{processJobId}' is not in the queue.");
                }
            }

            _queue.Clear();
            _queue.AddRange(processJobIds);

            return ProcessJobResult.Accepted(string.Empty);
        }
    }

    // --------------------------------------------------------- what a host asks

    /// <summary>Performs one of a process job's commands - S16F5.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <param name="command">What to do. See <see cref="ProcessJobCommands"/>.</param>
    /// <returns>Whether it was allowed, and what was wrong when it was not.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// Any casing of a spelling this equipment knows. One it does not know is refused with
    /// <see cref="ServiceErrorCodes.InvalidCommand"/>, and one it knows but cannot do now with
    /// <see cref="ServiceErrorCodes.CommandNotValidForState"/>.
    /// </remarks>
    public ProcessJobResult Command(string processJobId, string command)
    {
        ArgumentNullException.ThrowIfNull(processJobId);
        ArgumentNullException.ThrowIfNull(command);

        return command.ToUpperInvariant() switch
        {
            ProcessJobCommands.Start => Start(processJobId),
            ProcessJobCommands.Pause => Pause(processJobId),
            ProcessJobCommands.Resume => Resume(processJobId),
            ProcessJobCommands.Stop => Stop(processJobId),
            ProcessJobCommands.Abort => Abort(processJobId),
            ProcessJobCommands.Cancel => Cancel(processJobId),
            _ => ProcessJobResult.Refused(
                processJobId,
                ServiceErrorCodes.InvalidCommand,
                $"'{command}' is not a command this equipment knows."),
        };
    }

    /// <summary>Starts a job that is waiting for a host to say so.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobId"/> is <see langword="null"/>.</exception>
    public ProcessJobResult Start(string processJobId)
        => Transition(
            processJobId,
            [ProcessJobState.WaitingForStart],
            ProcessJobState.Processing,
            "started");

    /// <summary>Asks a job that is executing to pause.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// Executing is E40's word for three states: <see cref="ProcessJobState.SettingUp"/>,
    /// <see cref="ProcessJobState.WaitingForStart"/> and <see cref="ProcessJobState.Processing"/>. The job
    /// remembers which in <see cref="ProcessJob.PausedFrom"/>, and <see cref="Resume"/> puts it back there.
    /// </para>
    /// <para>
    /// Leaves the job <see cref="ProcessJobState.Pausing"/>, not <see cref="ProcessJobState.Paused"/>:
    /// a machine asked to pause has to get to a point where pausing is safe, and saying it is
    /// already there would be the state machine lying on the equipment's behalf. The machine calls
    /// <see cref="PauseComplete"/> when it arrives.
    /// </para>
    /// </remarks>
    public ProcessJobResult Pause(string processJobId)
        => Transition(
            processJobId,
            [ProcessJobState.SettingUp, ProcessJobState.WaitingForStart, ProcessJobState.Processing],
            ProcessJobState.Pausing,
            "paused");

    /// <summary>Asks the executing jobs that are to pause at a collection event to do so - <c>PRPAUSEEVENT</c>.</summary>
    /// <param name="eventId">The CEID of the event that has just happened.</param>
    /// <returns>The jobs that are pausing now.</returns>
    /// <remarks>
    /// <para>
    /// As <see cref="Pause"/> for each, so the machine says <see cref="PauseComplete"/> when it has. Whether
    /// a host is told of the event has nothing to do with it.
    /// </para>
    /// <para>
    /// This package sees no collection event, so a machine calls this at each one:
    /// <c>GemEquipment.EventOccurred</c> is where they are.
    /// </para>
    /// </remarks>
    public IReadOnlyList<string> PauseOnEvent(uint eventId)
    {
        List<string> pausing = [];

        lock (_gate)
        {
            foreach (var job in _jobs.Values.Where(job => job.PauseEventIds.Contains(eventId)).ToArray())
            {
                // Refused is every job that is not executing, which is a job with nothing to pause.
                if (Pause(job.ProcessJobId).IsAccepted)
                {
                    pausing.Add(job.ProcessJobId);
                }
            }
        }

        return pausing;
    }

    /// <summary>Lets a held job carry on from where it was.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Back to the state it was paused in, so a job paused while it was being set up goes on being set up
    /// and has not started. A pause that has not landed yet can be taken back the same way.
    /// </remarks>
    public ProcessJobResult Resume(string processJobId)
        => Transition(
            processJobId,
            [ProcessJobState.Pausing, ProcessJobState.Paused],
            to: null,
            "resumed");

    /// <summary>Asks a job to stop once it has finished what is in progress.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// From anywhere it is executing and from both halves of a pause: a pause that has not landed yet is
    /// overtaken rather than waited for, because a host that has decided to stop has stopped caring where
    /// the pause got to. The machine calls <see cref="StopComplete"/> when the job is down.
    /// </para>
    /// <para>
    /// A job still in the queue has nothing to finish, so a stop takes it out of the queue, as
    /// <see cref="Cancel"/> does.
    /// </para>
    /// </remarks>
    public ProcessJobResult Stop(string processJobId)
        => EndEarly(
            processJobId,
            [
                ProcessJobState.Queued,
                ProcessJobState.SettingUp,
                ProcessJobState.WaitingForStart,
                ProcessJobState.Processing,
                ProcessJobState.Pausing,
                ProcessJobState.Paused,
            ],
            ProcessJobState.Stopping,
            "stopped");

    /// <summary>Asks a job to stop now.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// From every live state including <see cref="ProcessJobState.Stopping"/>: a tidy stop that hangs is
    /// exactly when somebody reaches for the other kind. Not from <see cref="ProcessJobState.Aborting"/>,
    /// which is already the other kind. A job still in the queue is taken out of it, as
    /// <see cref="Cancel"/> does.
    /// </remarks>
    public ProcessJobResult Abort(string processJobId)
        => EndEarly(
            processJobId,
            [
                ProcessJobState.Queued,
                ProcessJobState.SettingUp,
                ProcessJobState.WaitingForStart,
                ProcessJobState.Processing,
                ProcessJobState.Pausing,
                ProcessJobState.Paused,
                ProcessJobState.Stopping,
            ],
            ProcessJobState.Aborting,
            "aborted");

    /// <summary>Calls a job off while it is still in the queue.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Does what <see cref="Dequeue"/> does: the job is gone. One the machine has taken up is stopped or
    /// aborted, because the machine has something to undo - a recipe loaded, material on its way.
    /// </remarks>
    public ProcessJobResult Cancel(string processJobId)
    {
        ArgumentNullException.ThrowIfNull(processJobId);

        lock (_gate)
        {
            if (!TryFind(processJobId, out var job, out var refusal))
            {
                return refusal;
            }

            if (job.State is not ProcessJobState.Queued)
            {
                return ProcessJobResult.Refused(
                    processJobId,
                    ServiceErrorCodes.CommandNotValidForState,
                    $"process job '{processJobId}' is {job.State} and only a {ProcessJobState.Queued} one can be "
                    + "cancelled; stop or abort it instead.");
            }

            Leave(job);

            return ProcessJobResult.Accepted(processJobId);
        }
    }

    // ------------------------------------------------ what the machine does itself

    /// <summary>The machine takes a queued job up: recipe down, material in.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// The machine's own transition, not a host command - which job to take up next is the
    /// machine's business, and the queue is only the order it was asked for them in. It leaves the
    /// queue here, so <see cref="QueuePosition"/> stops answering for it.
    /// </remarks>
    public ProcessJobResult BeginSetup(string processJobId)
    {
        ArgumentNullException.ThrowIfNull(processJobId);

        lock (_gate)
        {
            if (!TryFind(processJobId, out var job, out var refusal))
            {
                return refusal;
            }

            if (job.State is not ProcessJobState.Queued)
            {
                return ProcessJobResult.Refused(
                    processJobId,
                    ServiceErrorCodes.CommandNotValidForState,
                    $"process job '{processJobId}' is {job.State}; only a {ProcessJobState.Queued} one can be set up.");
            }

            _queue.Remove(processJobId);
            Move(job, ProcessJobState.SettingUp);

            return ProcessJobResult.Accepted(processJobId);
        }
    }

    /// <summary>Setup is done.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// The one place <see cref="ProcessJob.StartsAutomatically"/> decides anything: a job that
    /// starts itself goes straight to <see cref="ProcessJobState.Processing"/>, and one that waits
    /// goes to <see cref="ProcessJobState.WaitingForStart"/> until a host sends <c>START</c>.
    /// </remarks>
    public ProcessJobResult SetupComplete(string processJobId)
    {
        ArgumentNullException.ThrowIfNull(processJobId);

        lock (_gate)
        {
            if (!TryFind(processJobId, out var job, out var refusal))
            {
                return refusal;
            }

            if (job.State is not ProcessJobState.SettingUp)
            {
                return ProcessJobResult.Refused(
                    processJobId,
                    ServiceErrorCodes.CommandNotValidForState,
                    $"process job '{processJobId}' is {job.State}; only a {ProcessJobState.SettingUp} one can finish setting up.");
            }

            Move(
                job,
                job.StartsAutomatically ? ProcessJobState.Processing : ProcessJobState.WaitingForStart);

            return ProcessJobResult.Accepted(processJobId);
        }
    }

    /// <summary>The job has reached a point where it can be held.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobId"/> is <see langword="null"/>.</exception>
    public ProcessJobResult PauseComplete(string processJobId)
        => Transition(
            processJobId,
            [ProcessJobState.Pausing],
            ProcessJobState.Paused,
            "finished pausing");

    /// <summary>The job has stopped tidily.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobId"/> is <see langword="null"/>.</exception>
    public ProcessJobResult StopComplete(string processJobId)
        => Ending(processJobId, ProcessJobState.Stopping, ProcessJobCompletion.Stopped, "finished stopping");

    /// <summary>The job has stopped at once.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobId"/> is <see langword="null"/>.</exception>
    public ProcessJobResult AbortComplete(string processJobId)
        => Ending(processJobId, ProcessJobState.Aborting, ProcessJobCompletion.Aborted, "finished aborting");

    /// <summary>Every piece of the job's material has been through the recipe.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Only from <see cref="ProcessJobState.Processing"/>. A paused job has not finished, and a job
    /// being stopped ends as <see cref="ProcessJobCompletion.Stopped"/> through
    /// <see cref="StopComplete"/> - calling either of those a completion would tell a host the
    /// material is done.
    /// </remarks>
    public ProcessJobResult MaterialProcessed(string processJobId)
        => Ending(processJobId, ProcessJobState.Processing, ProcessJobCompletion.Completed, "finished processing");

    // ------------------------------------------------- what the job is made of

    /// <summary>Binds material to a job.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <param name="material">What it is for. Replaces whatever was there.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// Only before the job processes - <see cref="ProcessJobState.Queued"/> or
    /// <see cref="ProcessJobState.SettingUp"/>. For a machine that learns what its material is called
    /// when it arrives; no message of stream 16 does this.
    /// </remarks>
    public ProcessJobResult BindMaterial(string processJobId, ProcessJobMaterial material)
    {
        ArgumentNullException.ThrowIfNull(processJobId);
        ArgumentNullException.ThrowIfNull(material);

        return Change(
            processJobId,
            [ProcessJobState.Queued, ProcessJobState.SettingUp],
            "given material",
            job =>
            {
                job.Material = material;
                return null;
            });
    }

    /// <summary>Changes the recipe of a queued job.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <param name="recipeId">The recipe it runs, or <see langword="null"/> to leave it.</param>
    /// <param name="recipeMethod">Whether that recipe is tuned, or <see langword="null"/> to leave it.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Only while the job is <see cref="ProcessJobState.Queued"/>: once the machine has taken it up the
    /// recipe is going down. What a create refuses is refused here too, so a job that has recipe
    /// variables cannot be told to run its recipe as it is.
    /// </remarks>
    public ProcessJobResult Describe(
        string processJobId,
        string? recipeId = null,
        ProcessJobRecipeMethod? recipeMethod = null)
    {
        ArgumentNullException.ThrowIfNull(processJobId);

        return Change(
            processJobId,
            [ProcessJobState.Queued],
            "given another recipe",
            job =>
            {
                var changed = DefinitionOf(
                    job,
                    recipeId ?? job.RecipeId,
                    recipeMethod ?? job.RecipeMethod,
                    job.Parameters);

                if (Objection(changed) is { } error)
                {
                    return error;
                }

                job.RecipeId = changed.RecipeId;
                job.RecipeMethod = changed.RecipeMethod;
                return null;
            });
    }

    /// <summary>Says who starts a job once it is set up - S16F25.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <param name="startsAutomatically">Whether the machine does. Otherwise it waits for a host.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Before setup is done, because that is when the machine asks. A job that is already
    /// <see cref="ProcessJobState.WaitingForStart"/> needs a <c>START</c> and not a new method.
    /// </remarks>
    public ProcessJobResult SetStartMethod(string processJobId, bool startsAutomatically)
    {
        ArgumentNullException.ThrowIfNull(processJobId);

        return Change(
            processJobId,
            [ProcessJobState.Queued, ProcessJobState.SettingUp],
            "given another start method",
            job =>
            {
                job.StartsAutomatically = startsAutomatically;
                return null;
            });
    }

    /// <summary>Nominates the collection events that pause a job - <c>PRPAUSEEVENT</c>.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <param name="pauseEventIds">The events. None is none.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// Any time before the job is over: a host that notices something going wrong while a job runs is
    /// exactly who wants to set one.
    /// </remarks>
    public ProcessJobResult SetPauseEvents(string processJobId, IReadOnlyList<uint> pauseEventIds)
    {
        ArgumentNullException.ThrowIfNull(processJobId);
        ArgumentNullException.ThrowIfNull(pauseEventIds);

        return Change(
            processJobId,
            [
                ProcessJobState.Queued,
                ProcessJobState.SettingUp,
                ProcessJobState.WaitingForStart,
                ProcessJobState.Processing,
                ProcessJobState.Pausing,
                ProcessJobState.Paused,
                ProcessJobState.Stopping,
                ProcessJobState.Aborting,
            ],
            "given pause events",
            job =>
            {
                if (UnknownIn(pauseEventIds) is { } error)
                {
                    return error;
                }

                job.PauseEventIds = [.. pauseEventIds];
                return null;
            });
    }

    /// <summary>Sets recipe variables of a job - S16F23.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <param name="parameters">The variables. One the job already sets is replaced, and the others stay.</param>
    /// <returns>Whether it was allowed. All of them or none.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// Until the job starts to end, and only for a job that runs its recipe
    /// <see cref="ProcessJobRecipeMethod.WithVariableTuning"/>: that is what the item is for.
    /// </para>
    /// <para>
    /// A variable the job did not set before is accepted, because which variables a recipe has is
    /// something only the machine knows. <see cref="CheckDefinition"/> is where it says so.
    /// </para>
    /// </remarks>
    public ProcessJobResult SetRecipeVariables(string processJobId, IReadOnlyList<ProcessJobParameter> parameters)
    {
        ArgumentNullException.ThrowIfNull(processJobId);
        ArgumentNullException.ThrowIfNull(parameters);

        return Change(
            processJobId,
            [
                ProcessJobState.Queued,
                ProcessJobState.SettingUp,
                ProcessJobState.WaitingForStart,
                ProcessJobState.Processing,
                ProcessJobState.Pausing,
                ProcessJobState.Paused,
            ],
            "given recipe variables",
            job =>
            {
                if (job.RecipeMethod is not ProcessJobRecipeMethod.WithVariableTuning)
                {
                    return new ServiceError(
                        ServiceErrorCodes.UnsupportedOption,
                        $"process job '{processJobId}' runs its recipe as it is and takes no variables.");
                }

                var names = parameters.Select(static parameter => parameter.Name).ToHashSet(StringComparer.Ordinal);
                var changed = DefinitionOf(
                    job,
                    job.RecipeId,
                    job.RecipeMethod,
                    [.. job.Parameters.Where(held => !names.Contains(held.Name)), .. parameters]);

                if (Objection(changed) is { } error)
                {
                    return error;
                }

                job.Parameters = changed.Parameters;
                return null;
            });
    }

    /// <summary>Says in what order material is worked through - S16F29.</summary>
    /// <param name="order">The order.</param>
    /// <returns>Whether this machine can: see <see cref="SupportedMaterialOrders"/>.</returns>
    public bool SetMaterialOrder(ProcessJobMaterialOrder order)
    {
        lock (_gate)
        {
            if (!SupportedMaterialOrders.Contains(order))
            {
                return false;
            }

            MaterialOrder = order;
            return true;
        }
    }

    // --------------------------------------------------------- outliving the process

    /// <summary>Writes down everything this manager holds.</summary>
    /// <returns>A faithful record, including the states a restart will not claim again.</returns>
    /// <remarks>
    /// Taken under the manager's lock, so the jobs and the queue can never disagree.
    /// <see cref="JobSpace"/> is deliberately not in it: how many jobs a machine can hold is its
    /// own configuration, not something a host set, and a snapshot that carried it could put a
    /// restarted machine's limit back to whatever it was two upgrades ago.
    /// </remarks>
    public ProcessJobManagerSnapshot Capture()
    {
        lock (_gate)
        {
            return new ProcessJobManagerSnapshot
            {
                Jobs = [.. _jobs.Values.Select(job => new ProcessJobSnapshot
                {
                    ProcessJobId = job.ProcessJobId,
                    State = job.State,
                    PausedFrom = job.PausedFrom,
                    Completion = job.Completion,
                    RecipeId = job.RecipeId,
                    RecipeMethod = job.RecipeMethod,
                    StartsAutomatically = job.StartsAutomatically,
                    PauseEventIds = job.PauseEventIds,
                    MaterialFormat = job.Material.Format,
                    Carriers = job.Material.Carriers,
                    MaterialIds = job.Material.MaterialIds,
                    Parameters = [.. job.Parameters.Select(static parameter => new ProcessJobParameterSnapshot
                    {
                        Name = parameter.Name,
                        Value = parameter.ToByteArray(),
                    })],
                })],
                Queue = [.. _queue],
                MaterialOrder = MaterialOrder,
                NamedJobs = _named,
            };
        }
    }

    /// <summary>Reads a snapshot back into a manager that has no jobs yet.</summary>
    /// <param name="snapshot">What <see cref="Capture"/> wrote.</param>
    /// <returns>What came back, and what a restarted machine was not allowed to claim.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// The same rule E94's queue follows, because it is the same question: a job's definition is a
    /// host instruction and comes back whole - recipe, method, material, variables, the events
    /// that pause it - and so do the order of the queue and the order material is worked through in.
    /// </para>
    /// <para>
    /// <strong>A job in the middle of running does not come back running.</strong>
    /// <see cref="ProcessJobState.Queued"/> is the one state a restart can honestly keep. E40 has
    /// one terminal state, <see cref="ProcessJobState.ProcessComplete"/>, with the reason recorded
    /// beside it, so everything the machine had taken up ends there, as
    /// <see cref="ProcessJobCompletion.Aborted"/>.
    /// </para>
    /// <para>
    /// A job recorded as <see cref="ProcessJobCompletion.Cancelled"/> does not come back: a job that is
    /// taken out of the queue is gone, and only a record written before this library knew that has one.
    /// </para>
    /// <para>
    /// <strong>A snapshot does not raise the job space.</strong> If more jobs were captured than
    /// <see cref="JobSpace"/> now allows - a machine reconfigured downwards between runs - the
    /// ones past the limit are reported and skipped rather than loaded, because the limit is the
    /// machine's statement about itself and a restart is not an argument against it. The queue
    /// order decides which ones those are, so the jobs a host put first are the jobs that survive.
    /// </para>
    /// <para>
    /// Refused outright for a manager that already has jobs. Nothing is raised while restoring.
    /// </para>
    /// </remarks>
    public ProcessJobRestoreReport Restore(ProcessJobManagerSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        lock (_gate)
        {
            if (_jobs.Count > 0)
            {
                return ProcessJobRestoreReport.Denied(
                    $"this manager already has {_jobs.Count} process job(s); a snapshot is read into an empty one.");
            }

            MaterialOrder = snapshot.MaterialOrder;
            _named = snapshot.NamedJobs;

            List<string> restored = [];
            Dictionary<string, string> adjusted = new(StringComparer.Ordinal);

            // Queued first and in order, so that a job space smaller than the snapshot keeps the
            // ones a host asked for first rather than whichever the dictionary happened to yield.
            Dictionary<string, int> places = new(StringComparer.Ordinal);

            for (var place = 0; place < snapshot.Queue.Count; place++)
            {
                places.TryAdd(snapshot.Queue[place], place);
            }

            var ordered = snapshot.Jobs
                .OrderBy(job => places.TryGetValue(job.ProcessJobId, out var place) ? place : int.MaxValue)
                .ToArray();

            foreach (var job in ordered)
            {
                if (job.ProcessJobId.Length == 0)
                {
                    continue;
                }

                if (job.Completion is ProcessJobCompletion.Cancelled)
                {
                    adjusted[job.ProcessJobId] = "was cancelled, and a cancelled job is gone.";
                    continue;
                }

                if (JobSpace is { } limit && _jobs.Count >= limit)
                {
                    adjusted[job.ProcessJobId] =
                        $"the snapshot holds more jobs than this machine's job space of {limit}, so it was "
                        + "skipped: a restart is not an argument against the machine's own limit.";
                    continue;
                }

                if (!TryRebuild(job, out var material, out var parameters))
                {
                    adjusted[job.ProcessJobId] =
                        "its material or one of its recipe variables could not be read back, so it was "
                        + "skipped: a job that has lost part of its definition is not the job a host asked for.";
                    continue;
                }

                var (state, completion) = job.State switch
                {
                    ProcessJobState.Queued => (ProcessJobState.Queued, (ProcessJobCompletion?)null),
                    ProcessJobState.ProcessComplete => (ProcessJobState.ProcessComplete, job.Completion),
                    _ => (ProcessJobState.ProcessComplete, ProcessJobCompletion.Aborted),
                };

                _jobs[job.ProcessJobId] = new ProcessJob(job.ProcessJobId)
                {
                    State = state,
                    Completion = completion,
                    RecipeId = job.RecipeId,
                    RecipeMethod = job.RecipeMethod,
                    StartsAutomatically = job.StartsAutomatically,
                    PauseEventIds = [.. job.PauseEventIds],
                    Material = material,
                    Parameters = parameters,
                };

                if (state != job.State)
                {
                    adjusted[job.ProcessJobId] =
                        $"was {job.State} when the machine stopped, so it comes back {state} ({completion}): "
                        + "a restarted machine is not processing anything, and E40 records how a job ended "
                        + "beside the one ending it has.";
                }

                restored.Add(job.ProcessJobId);
            }

            foreach (var processJobId in snapshot.Queue)
            {
                if (_jobs.TryGetValue(processJobId, out var queued)
                    && queued.State is ProcessJobState.Queued
                    && !_queue.Contains(processJobId))
                {
                    _queue.Add(processJobId);
                }
            }

            return new ProcessJobRestoreReport
            {
                IsAccepted = true,
                Restored = restored,
                Adjusted = adjusted,
            };
        }
    }

    // --------------------------------------------------------------- the pieces

    /// <summary>Stops or aborts a job, or takes it out of the queue when nothing of it has begun.</summary>
    private ProcessJobResult EndEarly(
        string processJobId,
        ProcessJobState[] from,
        ProcessJobState to,
        string what)
    {
        ArgumentNullException.ThrowIfNull(processJobId);

        lock (_gate)
        {
            return Find(processJobId) is { State: ProcessJobState.Queued }
                ? Cancel(processJobId)
                : Transition(processJobId, from, to, what);
        }
    }

    /// <summary>Moves a job, or says why not.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <param name="from">The states it may be in.</param>
    /// <param name="to">Where it goes, or <see langword="null"/> for where it was paused.</param>
    /// <param name="what">What is being done to it, for the refusal.</param>
    private ProcessJobResult Transition(
        string processJobId,
        ProcessJobState[] from,
        ProcessJobState? to,
        string what)
    {
        ArgumentNullException.ThrowIfNull(processJobId);

        lock (_gate)
        {
            if (!TryFind(processJobId, out var job, out var refusal))
            {
                return refusal;
            }

            if (Array.IndexOf(from, job.State) < 0)
            {
                return ProcessJobResult.Refused(
                    processJobId,
                    ServiceErrorCodes.CommandNotValidForState,
                    $"process job '{processJobId}' is {job.State}; only one that is "
                    + $"{string.Join(" or ", from)} can be {what}.");
            }

            Move(job, to ?? job.PausedFrom ?? ProcessJobState.Processing);

            return ProcessJobResult.Accepted(processJobId);
        }
    }

    private ProcessJobResult Ending(
        string processJobId,
        ProcessJobState from,
        ProcessJobCompletion completion,
        string what)
    {
        ArgumentNullException.ThrowIfNull(processJobId);

        lock (_gate)
        {
            if (!TryFind(processJobId, out var job, out var refusal))
            {
                return refusal;
            }

            if (job.State != from)
            {
                return ProcessJobResult.Refused(
                    processJobId,
                    ServiceErrorCodes.CommandNotValidForState,
                    $"process job '{processJobId}' is {job.State}; only one that is {from} can have {what}.");
            }

            Finish(job, completion);

            return ProcessJobResult.Accepted(processJobId);
        }
    }

    /// <summary>Makes a job's material and recipe variables from what a file said.</summary>
    private static bool TryRebuild(
        ProcessJobSnapshot job,
        out ProcessJobMaterial material,
        out List<ProcessJobParameter> parameters)
    {
        material = ProcessJobMaterial.None;
        parameters = [];

        if (!Enum.IsDefined(job.MaterialFormat))
        {
            return false;
        }

        material = job.MaterialFormat is ProcessJobMaterialFormat.Carriers
            ? ProcessJobMaterial.InCarriers(job.Carriers)
            : ProcessJobMaterial.Named(job.MaterialFormat, job.MaterialIds);

        try
        {
            foreach (var parameter in job.Parameters)
            {
                parameters.Add(ProcessJobParameter.FromBytes(parameter.Name, parameter.Value));
            }
        }
        catch (Exception exception) when (exception is SecsException or ArgumentException)
        {
            return false;
        }

        return true;
    }

    private ProcessJobResult Forget(string processJobId, ProcessJobState from, string what)
    {
        ArgumentNullException.ThrowIfNull(processJobId);

        return Change(
            processJobId,
            [from],
            what,
            job =>
            {
                Leave(job);
                return null;
            });
    }

    /// <summary>Lets go of a job, and says so.</summary>
    /// <remarks>One that never ended was still in the queue, and that is how it ended.</remarks>
    private void Leave(ProcessJob job)
    {
        _jobs.Remove(job.ProcessJobId);
        _queue.Remove(job.ProcessJobId);
        job.Completion ??= ProcessJobCompletion.Cancelled;

        Raise(job, job.State, current: null);
    }

    /// <summary>Does something to a job that does not move it, or says why not.</summary>
    private ProcessJobResult Change(
        string processJobId,
        ProcessJobState[] from,
        string what,
        Func<ProcessJob, ServiceError?> change)
    {
        lock (_gate)
        {
            if (!TryFind(processJobId, out var job, out var refusal))
            {
                return refusal;
            }

            if (Array.IndexOf(from, job.State) < 0)
            {
                return ProcessJobResult.Refused(
                    processJobId,
                    ServiceErrorCodes.CommandNotValidForState,
                    $"process job '{processJobId}' is {job.State}; only one that is "
                    + $"{string.Join(" or ", from)} can be {what}.");
            }

            return change(job) is { } error
                ? ProcessJobResult.Refused(processJobId, error)
                : ProcessJobResult.Accepted(processJobId);
        }
    }

    private static ProcessJobDefinition DefinitionOf(
        ProcessJob job,
        string recipeId,
        ProcessJobRecipeMethod recipeMethod,
        IReadOnlyList<ProcessJobParameter> parameters) => new()
    {
        ProcessJobId = job.ProcessJobId,
        RecipeId = recipeId,
        Material = job.Material,
        RecipeMethod = recipeMethod,
        Parameters = parameters,
        StartsAutomatically = job.StartsAutomatically,
        PauseEventIds = job.PauseEventIds,
    };

    /// <summary>The first event that is none of this machine's, or <see langword="null"/>.</summary>
    private ServiceError? UnknownIn(IReadOnlyList<uint> eventIds)
    {
        foreach (var eventId in eventIds)
        {
            if (KnowsEvent is { } knows && !knows(eventId))
            {
                return new ServiceError(ServiceErrorCodes.ParametersImproperlySpecified, $"this machine has no collection event {eventId}.");
            }
        }

        return null;
    }

    /// <summary>What is wrong with a job as it is described, whoever says so.</summary>
    private ServiceError? Objection(ProcessJobDefinition definition)
    {
        if (string.IsNullOrEmpty(definition.RecipeId))
        {
            return new ServiceError(
                ServiceErrorCodes.InsufficientParameters,
                $"process job '{definition.ProcessJobId}' needs a recipe.");
        }

        if (definition.Parameters.Count > 0 && definition.RecipeMethod is not ProcessJobRecipeMethod.WithVariableTuning)
        {
            return new ServiceError(
                ServiceErrorCodes.ParametersImproperlySpecified,
                $"process job '{definition.ProcessJobId}' has recipe variables and runs its recipe as it is.");
        }

        return Repeated(definition.Parameters) ?? CheckDefinition?.Invoke(definition);
    }

    private static ServiceError? Repeated(IReadOnlyList<ProcessJobParameter> parameters)
    {
        HashSet<string> names = new(StringComparer.Ordinal);

        foreach (var parameter in parameters)
        {
            if (!names.Add(parameter.Name))
            {
                return new ServiceError(
                    ServiceErrorCodes.ParametersImproperlySpecified,
                    $"recipe variable '{parameter.Name}' is given twice.");
            }
        }

        return null;
    }

    private void Finish(ProcessJob job, ProcessJobCompletion completion)
    {
        job.Completion = completion;

        Move(job, ProcessJobState.ProcessComplete);
    }

    private bool TryFind(
        string processJobId,
        [NotNullWhen(true)] out ProcessJob? job,
        out ProcessJobResult refusal)
    {
        if (!_jobs.TryGetValue(processJobId, out job))
        {
            refusal = ProcessJobResult.Refused(
                processJobId,
                ServiceErrorCodes.UnknownObjectInstance,
                $"there is no process job '{processJobId}'.");

            return false;
        }

        refusal = ProcessJobResult.Accepted(processJobId);

        return true;
    }

    /// <summary>Moves a job and announces it, in that order.</summary>
    /// <remarks>In that order, so a handler reading the job sees the state the event announces.</remarks>
    private void Move(ProcessJob job, ProcessJobState next)
    {
        var previous = job.State;

        job.State = next;
        job.PausedFrom = next switch
        {
            ProcessJobState.Pausing => previous,
            ProcessJobState.Paused => job.PausedFrom,
            _ => null,
        };

        Raise(job, previous, next);
    }

    private void Raise(ProcessJob job, ProcessJobState? previous, ProcessJobState? current)
        => JobStateChanged?.Invoke(this, new ProcessJobStateChangedEventArgs
        {
            Job = job,
            Previous = previous,
            Current = current,
            Completion = job.Completion,
        });
}
