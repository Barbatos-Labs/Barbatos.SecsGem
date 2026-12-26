// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.PerformanceTracking;

/// <summary>
/// What a module is doing with its time - E116's <c>EPTState</c>, in E116's codes.
/// </summary>
/// <remarks>
/// <para>
/// Three states, and the whole standard is the distinction between the second and the third. A
/// machine that is not working is either not working because nobody has given it anything to do,
/// or not working because something is stopping it - and those two have different owners. The
/// first is the factory's problem and the second is the machine's, so a number that adds them
/// together cannot be acted on by anybody.
/// </para>
/// <para>
/// The arcs between them are numbered, and <see cref="PerformanceTransition"/> has the numbers.
/// </para>
/// <para>
/// <strong><see cref="Blocked"/> keeps the task.</strong> A module stopped half way through a job
/// is still that job's module, so the time it stands there belongs to that job - which is the
/// number a fab is actually after, because it is the difference between a recipe that is slow and
/// a recipe that keeps running out of something. See
/// <see cref="PerformanceTaskEndedEventArgs.Blocked"/>, which is where it comes out.
/// </para>
/// <para>
/// <strong>On provenance.</strong> The attribute names, their formats and every code in this file
/// are what the manual of a parametric tester prints for its <c>EPTTracker</c> objects, and the introduction to
/// E116 that another vendor publishes has the same codes. Neither is SEMI E116. Which of
/// this library's calls is refused from which state is this library's own reading.
/// </para>
/// </remarks>
public enum PerformanceState
{
    /// <summary>Nothing to do, and nothing in the way.</summary>
    Idle = 0,

    /// <summary>Doing something, and that something has a name.</summary>
    Busy = 1,

    /// <summary>Something is in the way.</summary>
    /// <remarks>With or without a task; the two are different facts and <see cref="PerformanceModule.CurrentTask"/> tells them apart.</remarks>
    Blocked = 2,

    /// <summary>No state at all: the machine had not started.</summary>
    /// <remarks>
    /// Only ever a <see cref="PerformanceModule.PreviousState"/>. No module is in it, and one that has not
    /// moved since the machine came up came from it.
    /// </remarks>
    NoState = 3,
}

/// <summary>
/// The numbered arcs of E116's state model - the codes of <c>Transition</c>.
/// </summary>
/// <remarks>
/// <para>
/// Nine, and there are nine for a reason: every way from one of three states to another, one for
/// coming up, and two that stay where they are. A module that goes straight from one task to the
/// next has made a transition, and so has one that is blocked for a new reason - both leave the
/// state as it was and restart <see cref="PerformanceModule.StateSince"/>.
/// </para>
/// <para>
/// <strong>How firm the numbers are.</strong> Two public sources number the arcs one to nine, and
/// one of them says that a module is blocked after five, eight and nine and after no other. That
/// much is held by a test. Neither prints which arc each single number is, so within those bounds
/// the assignment here is this library's, to be compared with SEMI E116 before a host is
/// allowed to depend on it. This enum is the one place to change it.
/// </para>
/// </remarks>
public enum PerformanceTransition
{
    /// <summary>The machine came up, and the module is idle.</summary>
    PowerUp = 1,

    /// <summary>An idle module was given something to do.</summary>
    IdleToBusy = 2,

    /// <summary>The task is over and nothing follows it.</summary>
    BusyToIdle = 3,

    /// <summary>One task ended and the next began.</summary>
    BusyToBusy = 4,

    /// <summary>Something got in the way of a task.</summary>
    BusyToBlocked = 5,

    /// <summary>The way is clear and the task goes on.</summary>
    BlockedToBusy = 6,

    /// <summary>The way is clear and there is nothing to go on with.</summary>
    BlockedToIdle = 7,

    /// <summary>Something would get in the way of a task, if there were one.</summary>
    IdleToBlocked = 8,

    /// <summary>Still blocked, and for another reason.</summary>
    BlockedToBlocked = 9,
}

/// <summary>
/// What kind of work a task is - E116's <c>TaskType</c>.
/// </summary>
/// <remarks>
/// What splits <see cref="PerformanceState.Busy"/> into time a wafer benefited from and time it did
/// not. A module running a recipe and a module running its own clean are both busy, and only one of
/// them is making product.
/// </remarks>
public enum PerformanceTaskType
{
    /// <summary>There is no task.</summary>
    /// <remarks>What a module with nothing in hand reports, and not something a task can be.</remarks>
    NoTask = 0,

    /// <summary>There is a task and the machine did not say what kind.</summary>
    Unspecified = 1,

    /// <summary>Work that adds value: exposing, etching, a measurement a lot asked for.</summary>
    Process = 2,

    /// <summary>Work that cannot add value and has to be done: handling, transport, a pump-down.</summary>
    Support = 3,

    /// <summary>Maintenance the equipment started by itself, such as a clean cycle.</summary>
    EquipmentMaintenance = 4,

    /// <summary>Diagnostics the equipment started by itself, such as a health check.</summary>
    EquipmentDiagnostics = 5,

    /// <summary>Waiting, as something the module was told to do.</summary>
    /// <remarks>
    /// A module that is waiting on purpose is busy, but it does not make the equipment busy: see
    /// <see cref="PerformanceTracker.CombinedState"/>.
    /// </remarks>
    Waiting = 6,
}

/// <summary>
/// What kind of thing is in a module's way - E116's <c>BlockedReason</c>.
/// </summary>
/// <remarks>
/// Six kinds and three spare codes, which is coarse on purpose: this is what a report groups by. What
/// an operator reads is the text beside it - see <see cref="BlockedReason.Text"/> - and a machine
/// that can say which interlock it was says it there.
/// </remarks>
public enum PerformanceBlockedReason
{
    /// <summary>Nothing is in the way.</summary>
    /// <remarks>What a module that is not blocked reports, and not something a module can be blocked by.</remarks>
    NotBlocked = 0,

    /// <summary>Something is, and the machine does not know what.</summary>
    Unknown = 1,

    /// <summary>A safety threshold was crossed.</summary>
    SafetyThreshold = 2,

    /// <summary>An error.</summary>
    ErrorCondition = 3,

    /// <summary>A parameter is out of its range.</summary>
    ParametricException = 4,

    /// <summary>Aborting, or aborted.</summary>
    Aborted = 5,

    /// <summary>Pausing, or paused.</summary>
    Paused = 6,

    /// <summary>The first of three spare codes.</summary>
    /// <remarks>
    /// One of this library's two sources calls the three reserved and the other calls them the user's to
    /// define. A machine that uses one should have agreed it with whoever reads it.
    /// </remarks>
    Spare7 = 7,

    /// <summary>The second of the three spare codes.</summary>
    Spare8 = 8,

    /// <summary>The last of the three spare codes.</summary>
    Spare9 = 9,
}

/// <summary>
/// What part of a machine a module is - E116's <c>EPTElementType</c>.
/// </summary>
public enum PerformanceElementType
{
    /// <summary>The machine as a whole.</summary>
    Equipment = 0,

    /// <summary>A module that takes part in production: a chamber, an aligner, a stage.</summary>
    ProductionModule = 1,

    /// <summary>A load port, or the front end that serves them.</summary>
    LoadPortModule = 2,
}
