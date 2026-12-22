// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ProcessJobs;

/// <summary>
/// Where a process job is in its life - E40, and <c>PRSTATE</c>.
/// </summary>
/// <remarks>
/// <para>
/// A process job is one piece of work: this material, through this recipe, once. A control job
/// (E94) is a host asking for a lot to run; a process job is the machine actually running part of
/// it, and the two are separate standards because a lot can be several jobs and a job can outlive
/// the reason it was asked for.
/// </para>
/// <para>
/// The names and numbers are <c>PRSTATE</c>'s, whose table two public sources print. Code 5 is reserved
/// there, so it is missing here.
/// </para>
/// <code>
/// Queued ---------- the machine takes it up ------------&gt; SettingUp
/// SettingUp ------- set up, host-initiated -------------&gt; WaitingForStart
///     |      ------ set up, starts by itself -----------&gt; Processing
///
/// WaitingForStart - START ------------------------------&gt; Processing
/// Processing ------ PAUSE -------&gt; Pausing -------------&gt; Paused
/// Paused ---------- RESUME -----------------------------&gt; Processing
///
/// Processing ------ its material is all processed ------&gt; ProcessComplete
/// Processing, Pausing, Paused   STOP ----&gt; Stopping ---&gt; ProcessComplete
/// Processing, Pausing, Paused, Stopping   ABORT ----&gt; Aborting ---&gt; ProcessComplete
/// Queued, SettingUp, WaitingForStart   CANCEL ---------&gt; ProcessComplete
/// </code>
/// <para>
/// What the transient states are for. <see cref="Pausing"/>, <see cref="Stopping"/> and
/// <see cref="Aborting"/> are states, not moments: a machine asked to pause has to reach a point
/// where pausing is safe, and the interval between the command and that point is the one a host
/// most wants to see. They are also where this library's reading of E40 does most of its work, so
/// a transient state only ever leaves by the machine saying it is done -
/// <see cref="ProcessJobManager.PauseComplete"/> and its two neighbours - or by being overtaken:
/// a stop may overtake a pause, and an abort may overtake either, because a graceful ending that
/// hangs is exactly when somebody reaches for the other kind.
/// </para>
/// <para>
/// <see cref="ProcessComplete"/> is the only ending, with how it ended in
/// <see cref="ProcessJob.Completion"/> - the same arrangement E94's package uses, and for the same
/// reason: a host acts on the difference between a job that finished its material and one that
/// somebody aborted. Nothing is reachable from it, and the job stays readable until the machine
/// forgets it with <see cref="ProcessJobManager.Remove"/>.
/// </para>
/// <para>
/// The <em>order</em> of the transitions is in no public source, so it is this library's reading, held
/// by its tests. <see cref="ProcessJobManager"/> is the one file to change when a fab disagrees.
/// </para>
/// </remarks>
public enum ProcessJobState : byte
{
    /// <summary>Created and pooled, awaiting selection.</summary>
    Queued = 0,

    /// <summary>The machine has taken it up: recipe going down, material coming in.</summary>
    SettingUp = 1,

    /// <summary>Set up, and waiting for a host to say go.</summary>
    /// <remarks>Only reached by a job whose <see cref="ProcessJob.StartsAutomatically"/> is <see langword="false"/>.</remarks>
    WaitingForStart = 2,

    /// <summary>Running.</summary>
    Processing = 3,

    /// <summary>Over, however it ended. See <see cref="ProcessJob.Completion"/>.</summary>
    ProcessComplete = 4,

    // 5 is "Reserved" in PRSTATE, and so is left out rather than filled in.

    /// <summary>Asked to pause, and getting to a point where it can.</summary>
    Pausing = 6,

    /// <summary>Running, but held.</summary>
    Paused = 7,

    /// <summary>Asked to stop tidily, and finishing what is in progress.</summary>
    Stopping = 8,

    /// <summary>Asked to stop now, and stopping.</summary>
    Aborting = 9,
}

/// <summary>How a process job ended - this library's own, not E40's.</summary>
/// <remarks>
/// E40 has one terminal state and no item that says why it was reached, so unlike
/// <see cref="ProcessJobState"/> these four names are a reading rather than a quotation. They are
/// the four E40's commands can produce, and a host acts on the difference: a job that worked
/// through its material is not one somebody aborted, and neither is one cancelled before it ran.
/// </remarks>
public enum ProcessJobCompletion
{
    /// <summary>Every piece of its material went through the recipe.</summary>
    Completed = 0,

    /// <summary>Stopped tidily, part way through: what was in progress was finished first.</summary>
    Stopped = 1,

    /// <summary>Stopped at once, part way through.</summary>
    Aborted = 2,

    /// <summary>Called off before it ever started processing.</summary>
    Cancelled = 3,
}

/// <summary>Whether a job runs its recipe with variable tuning - <c>PRRECIPEMETHOD</c>.</summary>
/// <remarks>
/// The item has two codes and no zero. It is not a label: a job that is <see cref="RecipeOnly"/> takes
/// no recipe variables, at its creation or afterwards.
/// </remarks>
public enum ProcessJobRecipeMethod : byte
{
    /// <summary>The recipe runs as it is.</summary>
    RecipeOnly = 1,

    /// <summary>The recipe runs with the variables the job sets.</summary>
    WithVariableTuning = 2,
}

/// <summary>In what order the material of the process jobs is worked through - <c>PRMTRLORDER</c>.</summary>
/// <remarks>
/// A setting of the machine and not of a job: S16F29 carries this and nothing else.
/// </remarks>
public enum ProcessJobMaterialOrder : byte
{
    /// <summary>In the order the material arrives.</summary>
    ArrivalSequence = 1,

    /// <summary>In whatever order gets the most through.</summary>
    MaximizeThroughput = 2,

    /// <summary>In the order the job lists it.</summary>
    ListedSequence = 3,
}

/// <summary>
/// A process job, as E40 models one.
/// </summary>
/// <remarks>
/// Public getters and internal setters: the only thing that can move a process job is
/// <see cref="ProcessJobManager"/>, where the transitions live.
/// </remarks>
public sealed class ProcessJob
{
    internal ProcessJob(string processJobId) => ProcessJobId = processJobId;

    /// <summary>What the job is called - <c>PRJOBID</c>.</summary>
    public string ProcessJobId { get; }

    /// <summary>Where it is in its life - <c>PRSTATE</c>.</summary>
    public ProcessJobState State { get; internal set; }

    /// <summary>How it ended, or <see langword="null"/> while it has not.</summary>
    public ProcessJobCompletion? Completion { get; internal set; }

    /// <summary>The recipe it runs - <c>RCPSPEC</c>.</summary>
    public string RecipeId { get; internal set; } = string.Empty;

    /// <summary>Whether that recipe runs with variable tuning - <c>PRRECIPEMETHOD</c>.</summary>
    public ProcessJobRecipeMethod RecipeMethod { get; internal set; } = ProcessJobRecipeMethod.RecipeOnly;

    /// <summary>Whether the machine starts it once setup is done - <c>PRPROCESSSTART</c>.</summary>
    /// <remarks>
    /// <see langword="false"/> is a manual start: the job waits in
    /// <see cref="ProcessJobState.WaitingForStart"/> for a host's <c>START</c>.
    /// </remarks>
    public bool StartsAutomatically { get; internal set; } = true;

    /// <summary>The collection events that pause this job - <c>PRPAUSEEVENT</c>. Empty for none.</summary>
    /// <remarks>
    /// This package carries the numbers and does not watch for them: a <c>CEID</c> belongs to the
    /// equipment that defines it. An application with a GEM layer handles those events and calls
    /// <see cref="ProcessJobManager.Pause"/>.
    /// </remarks>
    public IReadOnlyList<uint> PauseEventIds { get; internal set; } = [];

    /// <summary>The material it is for - <c>MF</c> and what is listed under it.</summary>
    public ProcessJobMaterial Material { get; internal set; } = ProcessJobMaterial.None;

    /// <summary>The recipe variables it sets - <c>RCPPARNM</c> and <c>RCPPARVAL</c>.</summary>
    public IReadOnlyList<ProcessJobParameter> Parameters { get; internal set; } = [];

    /// <summary>Gets a value indicating whether the job is over.</summary>
    public bool IsFinished => State is ProcessJobState.ProcessComplete;

    /// <summary>Gets a value indicating whether the job holds material it has not let go of.</summary>
    /// <remarks>
    /// Everything from the moment the machine takes the job up to the moment it is over: a paused job
    /// and a job being aborted both still own their wafers.
    /// </remarks>
    public bool IsActive => State is not (ProcessJobState.Queued or ProcessJobState.ProcessComplete);
}

/// <summary>What a request about one process job came to.</summary>
/// <remarks>
/// A yes or no and the errors beside it, which is what stream 16 answers with. The manager returns one
/// and so does the host, so what a host reads is what the machine said.
/// </remarks>
public sealed class ProcessJobResult
{
    /// <summary>Which job - <c>PRJOBID</c>. Empty where the machine named none.</summary>
    public string ProcessJobId { get; init; } = string.Empty;

    /// <summary>Whether it was accepted - <c>ACKA</c>.</summary>
    public required bool IsAccepted { get; init; }

    /// <summary>What was wrong - <c>ERRCODE</c> and <c>ERRTEXT</c>.</summary>
    public IReadOnlyList<ServiceError> Errors { get; init; } = [];

    /// <summary>Gets the texts of the errors, joined. Empty when there are none.</summary>
    /// <remarks>A refusal from a state names the state that refused it.</remarks>
    public string Reason => string.Join(' ', Errors.Select(static error => error.Text));

    internal static ProcessJobResult Accepted(string processJobId)
        => new() { ProcessJobId = processJobId, IsAccepted = true };

    internal static ProcessJobResult Refused(string processJobId, uint code, string text)
        => Refused(processJobId, new ServiceError(code, text));

    internal static ProcessJobResult Refused(string processJobId, ServiceError error)
        => new() { ProcessJobId = processJobId, IsAccepted = false, Errors = [error] };
}

/// <summary>What a request about several process jobs came to.</summary>
/// <remarks>
/// <para>
/// S16F16, S16F18 and S16F26 list the jobs the request <em>worked</em> for, and one error for each that
/// it did not. So a request can half succeed, and the list says which half.
/// </para>
/// <para>
/// This library's equipment accepts only a request that worked for every job. Read
/// <see cref="ProcessJobIds"/> whatever <see cref="IsAccepted"/> says.
/// </para>
/// </remarks>
public sealed class ProcessJobsResult
{
    /// <summary>The jobs it worked for.</summary>
    public IReadOnlyList<string> ProcessJobIds { get; init; } = [];

    /// <summary>Whether it was accepted - <c>ACKA</c>.</summary>
    public required bool IsAccepted { get; init; }

    /// <summary>What was wrong - <c>ERRCODE</c> and <c>ERRTEXT</c>.</summary>
    public IReadOnlyList<ServiceError> Errors { get; init; } = [];
}

/// <summary>A process job changed state.</summary>
/// <remarks>
/// Raised after the state has moved and inside the manager's lock, so a handler reading the job sees the
/// state the event announces and must not call back in. To tell a host, queue the arguments and give
/// them to <see cref="ProcessJobEquipment.AlertAsync(ProcessJobStateChangedEventArgs, CancellationToken)"/>.
/// </remarks>
public sealed class ProcessJobStateChangedEventArgs : EventArgs
{
    /// <summary>The job.</summary>
    public required ProcessJob Job { get; init; }

    /// <summary>What it was.</summary>
    public required ProcessJobState Previous { get; init; }

    /// <summary>What it is.</summary>
    public required ProcessJobState Current { get; init; }

    /// <summary>How it ended, when this transition is the ending.</summary>
    public ProcessJobCompletion? Completion { get; init; }

    /// <summary>Gets the milestone this transition reaches, or <see langword="null"/> when it is not one.</summary>
    /// <remarks>
    /// A job that is resumed has already told the host it is processing, and pausing, stopping and
    /// aborting are no milestones. <see cref="ProcessJobMilestone.ProcessingComplete"/> never comes from
    /// here: this state machine goes from processing to complete in one step, so a machine that has
    /// something to do between the two says so itself.
    /// </remarks>
    public ProcessJobMilestone? Milestone => Current switch
    {
        ProcessJobState.SettingUp => ProcessJobMilestone.Setup,
        ProcessJobState.WaitingForStart => ProcessJobMilestone.WaitingForStart,
        ProcessJobState.Processing when Previous is not ProcessJobState.Paused => ProcessJobMilestone.Processing,
        ProcessJobState.ProcessComplete => ProcessJobMilestone.Complete,
        _ => null,
    };
}

/// <summary>The commands of a process job - <c>PRCMDNAME</c>, whose six values these are.</summary>
public static class ProcessJobCommands
{
    /// <summary>Start it, for a job waiting on a host to say so.</summary>
    public const string Start = "START";

    /// <summary>Hold it, once it reaches a point where it can.</summary>
    public const string Pause = "PAUSE";

    /// <summary>Let it carry on.</summary>
    public const string Resume = "RESUME";

    /// <summary>End it tidily: finish what is in progress, then stop.</summary>
    public const string Stop = "STOP";

    /// <summary>End it now.</summary>
    public const string Abort = "ABORT";

    /// <summary>Call it off before it ever processes.</summary>
    public const string Cancel = "CANCEL";
}
