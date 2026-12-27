// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ControlJobs;

/// <summary>
/// Where a control job is in its life - E94.
/// </summary>
/// <remarks>
/// <para>
/// A control job is a host's instruction to run some process jobs, in some order, over the material in
/// some carriers. The state machine is how a host and a machine agree on whether it has started,
/// whether it can be paused, and whether it is over.
/// </para>
/// <code>
/// Queued ---------- Select ------------------------------&gt; Selected
/// Selected -------- Deselect ----------------------------&gt; Queued, and the head of the queue is Selected
///     |     ------- its material is ready, host-initiated &gt; WaitingForStart
///     |     ------- its material is ready, automatic -----&gt; Executing
///
/// WaitingForStart - Start -------------------------------&gt; Executing
/// Executing &lt;----- Pause / Resume ----------------------&gt; Paused
///
/// Executing ------- all its material is done ------------&gt; Completed
/// Selected, WaitingForStart, Executing, Paused   Abort / Stop --&gt; Completed
/// Queued   Cancel / Abort / Stop -----------------------&gt; gone
/// </code>
/// <para>
/// <see cref="Completed"/> is the only ending, and how it ended is
/// <see cref="ControlJob.Completion"/> rather than another state - which is this library reading
/// E94 as it does: the standard has one terminal state and records the reason beside it. Nothing
/// is reachable from it.
/// </para>
/// <para>
/// <strong>On provenance.</strong> The manuals of two equipment suites print these thirteen transitions
/// and the commands that cause them, and agree. Neither is SEMI E94, and
/// <see cref="ControlJobManager"/> is the one file to change when a fab disagrees. That one job at a time
/// is selected is this library's: E94 selects the next when the machine has room for it.
/// </para>
/// </remarks>
public enum ControlJobState
{
    /// <summary>Created, and waiting its turn.</summary>
    Queued = 0,

    /// <summary>Chosen to run next. Its material is being brought in.</summary>
    Selected = 1,

    /// <summary>Ready, and waiting for a host to say go.</summary>
    /// <remarks>Only reached by a job whose <see cref="ControlJobStartMethod"/> is <see cref="ControlJobStartMethod.HostInitiated"/>.</remarks>
    WaitingForStart = 2,

    /// <summary>Running.</summary>
    Executing = 3,

    /// <summary>Running, but held.</summary>
    Paused = 4,

    /// <summary>Over, however it ended. See <see cref="ControlJob.Completion"/>.</summary>
    Completed = 5,
}

/// <summary>How a control job ended - E94.</summary>
/// <remarks>
/// Four ways, and the differences are what a host acts on: a job that finished its material is not
/// a job somebody aborted, and neither is a job that was cancelled while it was queued.
/// </remarks>
public enum ControlJobCompletion
{
    /// <summary>Every piece of its material was dealt with.</summary>
    Completed = 0,

    /// <summary>Stopped at once, part way through, without finishing what was in progress.</summary>
    Aborted = 1,

    /// <summary>Stopped tidily, part way through: what was in progress was finished first.</summary>
    Stopped = 2,

    /// <summary>Called off while it was queued. The job is gone, so only the event that announced it says this.</summary>
    Cancelled = 3,
}

/// <summary>Who starts a control job once its material is ready - E94.</summary>
public enum ControlJobStartMethod
{
    /// <summary>The machine starts it itself.</summary>
    Automatic = 0,

    /// <summary>It waits in <see cref="ControlJobState.WaitingForStart"/> until a host sends Start.</summary>
    HostInitiated = 1,
}

/// <summary>
/// A control job, as E94 models one.
/// </summary>
/// <remarks>
/// Public getters and internal setters, the rule E87's carrier and E90's substrate both follow:
/// the only thing that can move a control job is <see cref="ControlJobManager"/>, where the
/// transitions live.
/// </remarks>
public sealed class ControlJob
{
    internal ControlJob(string controlJobId) => ControlJobId = controlJobId;

    /// <summary>What the job is called - its <c>OBJID</c>.</summary>
    public string ControlJobId { get; }

    /// <summary>Where it is in its life.</summary>
    public ControlJobState State { get; internal set; }

    /// <summary>How it ended, or <see langword="null"/> while it has not.</summary>
    public ControlJobCompletion? Completion { get; internal set; }

    /// <summary>How it is being ended, while its process jobs are, or <see langword="null"/>.</summary>
    /// <remarks>Only with <see cref="ControlJobManager.EndsWithItsProcessJobs"/>. E94 has no state for this: the job keeps the one it was in.</remarks>
    public ControlJobCompletion? Ending { get; internal set; }

    /// <summary>What was said to do with its process jobs when it was ended, or <see langword="null"/>.</summary>
    /// <remarks>
    /// Kept and reported, for whoever has the process jobs. Set before the ending is announced, and
    /// <see langword="null"/> for a job that ended by itself and for a command that did not say.
    /// </remarks>
    public ControlJobAction? Action { get; internal set; }

    /// <summary>The material it is for - E94's carrier input specification.</summary>
    /// <remarks>
    /// Carrier identifiers as strings, and deliberately not E87 carrier objects: a machine can run
    /// control jobs over whatever material model it has, and a package that insisted on E87 would
    /// make this one useless to a machine that does not implement it. Correlating the two is the
    /// application's business.
    /// </remarks>
    public IReadOnlyList<string> Carriers { get; internal set; } = [];

    /// <summary>Who starts it once its material is ready.</summary>
    public ControlJobStartMethod StartMethod { get; internal set; }

    /// <summary>In what order its process jobs start.</summary>
    public ControlJobProcessOrder ProcessOrder { get; internal set; } = ControlJobProcessOrder.List;

    /// <summary>The process jobs it runs, each with its rules.</summary>
    /// <remarks>
    /// Names, for the reason <see cref="Carriers"/> are: this package has no process jobs of its own, and
    /// starting them is the machine's.
    /// </remarks>
    public IReadOnlyList<ControlJobProcessing> Processing { get; internal set; } = [];

    /// <summary>Which slots its material goes to afterwards. None is each piece going back where it came from.</summary>
    public IReadOnlyList<ControlJobMaterialMove> MaterialOutput { get; internal set; } = [];

    /// <summary>Where its material goes by what became of it.</summary>
    public IReadOnlyList<ControlJobStatusOutput> MaterialOutputByStatus { get; internal set; } = [];

    /// <summary>The collection events that pause it.</summary>
    /// <remarks>Kept and reported, and not watched for: a machine that has the event calls <c>Pause</c>.</remarks>
    public IReadOnlyList<uint> PauseEventIds { get; internal set; } = [];

    /// <summary>The data collection plan to use while it runs. Empty for none.</summary>
    public string DataCollectionPlan { get; internal set; } = string.Empty;

    /// <summary>Gets a value indicating whether the job is over.</summary>
    public bool IsFinished => State is ControlJobState.Completed;

    /// <summary>Gets a value indicating whether the job is running, paused included.</summary>
    /// <remarks>
    /// The condition an application reaches for when deciding whether material may be touched, and
    /// one worth having in one place: a paused job still owns its material.
    /// </remarks>
    public bool IsActive => State is ControlJobState.Executing or ControlJobState.Paused;
}

/// <summary>The answer to anything that would move a control job.</summary>
/// <remarks>
/// The error goes back as it is: on <c>S16F28</c> for a command, and in the list beside <c>OBJACK</c> for a
/// job that was to be created or deleted.
/// </remarks>
public sealed class ControlJobResult
{
    /// <summary>Whether it was allowed.</summary>
    public required bool IsAccepted { get; init; }

    /// <summary>What was wrong, or <see langword="null"/> when accepted.</summary>
    /// <remarks>
    /// <see langword="null"/> as well on a refusal a host received whose error said nothing at all.
    /// </remarks>
    public ServiceError? Error { get; init; }

    /// <summary>Why not, in words.</summary>
    /// <remarks>Every refusal of a <see cref="ControlJobManager"/> names the state that refused it. Empty when accepted.</remarks>
    public string Reason => Error?.Text ?? string.Empty;

    /// <summary>An accepted answer.</summary>
    internal static ControlJobResult Ok { get; } = new() { IsAccepted = true };

    /// <summary>A refusal.</summary>
    /// <param name="code">What kind of wrong it was.</param>
    /// <param name="reason">What was wrong, naming the state.</param>
    /// <returns>The result.</returns>
    internal static ControlJobResult Refused(uint code, string reason)
        => new() { IsAccepted = false, Error = new ServiceError(code, reason) };
}

/// <summary>A control job changed state - E94.</summary>
/// <remarks>
/// E94 defines collection events for these, and this is where they come out. As with E87 and E90,
/// this package does not publish them: a <c>CEID</c> belongs to the equipment that defines it. The
/// events are raised after the state has moved and inside the manager's lock, so a handler reading
/// the job sees the state the event announces and must not call back in.
/// </remarks>
public sealed class ControlJobStateChangedEventArgs : EventArgs
{
    /// <summary>The job.</summary>
    public required ControlJob Job { get; init; }

    /// <summary>What it was.</summary>
    public required ControlJobState Previous { get; init; }

    /// <summary>What it is.</summary>
    public required ControlJobState Current { get; init; }

    /// <summary>How it ended, when this transition is the ending.</summary>
    public ControlJobCompletion? Completion { get; init; }
}

/// <summary>What a host tells a control job to do - <c>CTLJOBCMD</c> on <c>S16F27</c>.</summary>
/// <remarks>
/// The eight the item prints. There is no reserved range and no nought, and there is no command to select
/// a job: the machine takes the next one by itself, and a host that wants another first moves it to the
/// head of the queue.
/// </remarks>
public enum ControlJobCommand : byte
{
    /// <summary>Start it, for a job waiting on a host to say so.</summary>
    Start = 1,

    /// <summary>Hold it.</summary>
    Pause = 2,

    /// <summary>Let it carry on.</summary>
    Resume = 3,

    /// <summary>Call it off while it is queued.</summary>
    Cancel = 4,

    /// <summary>Put it back at the head of the queue, and select the job that was there.</summary>
    Deselect = 5,

    /// <summary>End it tidily: finish what is in progress, then stop.</summary>
    Stop = 6,

    /// <summary>End it now, without finishing what is in progress.</summary>
    Abort = 7,

    /// <summary>Put it at the front of the queue, so that it is the next to run.</summary>
    HeadOfQueue = 8,
}

/// <summary>What becomes of the process jobs of a control job that is cancelled, stopped or aborted.</summary>
/// <remarks>
/// The one parameter that public sources give <c>S16F27</c>: its <c>CPNAME</c> is <c>Action</c>, and this is
/// its <c>CPVAL</c>.
/// </remarks>
public enum ControlJobAction : byte
{
    /// <summary>Those that have not started are kept, and can go into another control job - <c>SaveJobs</c>.</summary>
    SaveJobs = 0,

    /// <summary>All of them are removed - <c>RemoveJobs</c>.</summary>
    RemoveJobs = 1,
}
