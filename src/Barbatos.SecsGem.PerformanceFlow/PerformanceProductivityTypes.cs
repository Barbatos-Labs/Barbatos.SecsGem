// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.PerformanceTracking;
using Barbatos.SecsGem.Productivity;

namespace Barbatos.SecsGem.PerformanceFlow;

/// <summary>
/// How one module's E116 state becomes the tool's E10 state.
/// </summary>
/// <remarks>
/// <para>
/// Every convention here is replaceable, as in <c>Barbatos.SecsGem.MaterialFlow</c>, and the
/// reason there are conventions at all is worth reading. Both packages this one joins say that
/// nobody can map E116's three states onto E10's six, and that is true of the <em>states</em>: a
/// module that is busy could be producing, learning or being tested, and nothing about the
/// word "busy" tells you which.
/// </para>
/// <para>
/// <strong>What makes the join possible is the task type.</strong> E116 does not only say that a
/// module is busy; it says what kind of thing it is busy with. So the mapping is from a task type to
/// an E10 state rather than from a state to a state, and one of its entries needs no choosing:
/// <see cref="PerformanceTaskType.Process"/> is work that adds value, which is productive time. The
/// others are deliberately <em>not</em> filled in - a pump-down may be part of producing a lot or part of
/// a setup, and a clean may be a planned service or the consequence of a fault, which are different E10
/// states and only a fab knows which its own tasks mean.
/// </para>
/// <para>
/// <strong>E116 has no code for engineering</strong>, and E10 has a state for it. A recipe run to find
/// something out is a <see cref="PerformanceTaskType.Process"/> task like any other, so what tells the two
/// apart is the task's name: <see cref="TaskStateOf"/> is given both.
/// </para>
/// <para>
/// <strong>Where a default cannot be avoided, it is the one that cannot flatter the tool.</strong>
/// An unmapped task type or blocked reason is charged to
/// <see cref="EquipmentState.UnscheduledDowntime"/> and reported on
/// <see cref="PerformanceProductivityBridge.MappingMissing"/>, because an unmapped reason showing
/// up in a fab's availability as a problem is correct: an unmapped reason <em>is</em> a problem,
/// and the alternative - leaving the tool wherever it was, very likely productive - would overstate
/// the one number this join exists to get right.
/// </para>
/// </remarks>
public sealed class PerformanceProductivityOptions
{
    /// <summary>What each of E116's task types means in E10's terms, while a module is busy.</summary>
    /// <remarks>
    /// One entry: <see cref="PerformanceTaskType.Process"/> is <see cref="EquipmentState.Productive"/>. Add
    /// your own - a fab whose support tasks are part of a lot writes
    /// <c>TaskStates[PerformanceTaskType.Support] = EquipmentState.Productive</c> and one whose
    /// support tasks are setup writes <see cref="EquipmentState.ScheduledDowntime"/> instead. A task whose
    /// type the machine did not give is <see cref="PerformanceTaskType.Unspecified"/>, and has an entry
    /// here like any other when you give it one.
    /// </remarks>
    public IDictionary<PerformanceTaskType, EquipmentState> TaskStates { get; } =
        new Dictionary<PerformanceTaskType, EquipmentState>
        {
            [PerformanceTaskType.Process] = EquipmentState.Productive,
        };

    /// <summary>What a task means when its type does not settle it. Given the type and the task's name.</summary>
    /// <remarks>
    /// Asked before <see cref="TaskStates"/>, and <see langword="null"/> leaves the answer to it. This is where
    /// a fab says that recipes under <c>ENG-</c> are <see cref="EquipmentState.Engineering"/> time.
    /// </remarks>
    public Func<PerformanceTaskType, string, EquipmentState?>? TaskStateOf { get; set; }

    /// <summary>What each of E116's blocked reasons means in E10's terms.</summary>
    /// <remarks>
    /// <strong>Empty, and that is not an omission.</strong> A machine that is paused may have been paused
    /// by an operator or by a fault, and an error condition may be the tool's or the factory's. The
    /// distinction it decides is the one E10 exists for: <see cref="EquipmentState.Standby"/> is the
    /// factory's problem and <see cref="EquipmentState.UnscheduledDowntime"/> is the tool's, and a
    /// reason nobody mapped is charged to the tool.
    /// </remarks>
    public IDictionary<PerformanceBlockedReason, EquipmentState> BlockedStates { get; } =
        new Dictionary<PerformanceBlockedReason, EquipmentState>();

    /// <summary>What a blocked reason means when its code does not settle it. Given the code and the text.</summary>
    /// <remarks>
    /// Asked before <see cref="BlockedStates"/>, and <see langword="null"/> leaves the answer to it. E116 has
    /// a handful of codes and a machine has a great many ways to be stopped, so for most of them the text is
    /// where the difference is.
    /// </remarks>
    public Func<PerformanceBlockedReason, string, EquipmentState?>? BlockedStateOf { get; set; }

    /// <summary>What to charge a busy module whose task nothing says the meaning of.</summary>
    /// <remarks>
    /// <see cref="EquipmentState.UnscheduledDowntime"/> by default: see the remarks on this class
    /// for why the unavoidable default is the pessimistic one. Set it to something else once your
    /// task types are mapped and you know what the remainder are.
    /// </remarks>
    public EquipmentState UnmappedTaskState { get; set; } = EquipmentState.UnscheduledDowntime;

    /// <summary>What to charge a blocked module whose reason nothing says the meaning of.</summary>
    /// <remarks>
    /// <see cref="EquipmentState.UnscheduledDowntime"/> by default, for the same reason - and here
    /// it is the likelier of the two to be right, since a module blocked for a reason nobody
    /// wrote down is more often broken than idle.
    /// </remarks>
    public EquipmentState UnmappedBlockedState { get; set; } = EquipmentState.UnscheduledDowntime;

    /// <summary>Whether the tool is scheduled for use right now.</summary>
    /// <remarks>
    /// <para>
    /// The one thing neither standard can tell you, because it is not about the tool: it is about
    /// whether anybody staffed the shift. It decides what an <see cref="PerformanceState.Idle"/>
    /// module means - <see cref="EquipmentState.Standby"/> when the tool was wanted and nothing
    /// came, <see cref="EquipmentState.NonScheduled"/> when it was not wanted at all.
    /// </para>
    /// <para>
    /// Always scheduled by default, which puts every hour in the operations denominator and
    /// therefore reports the <em>lower</em> availability of the two - the pessimistic choice again.
    /// A fab with a calendar replaces it with one line.
    /// </para>
    /// </remarks>
    public Func<bool> IsScheduled { get; set; } = static () => true;

    /// <summary>Whether E116's own words for a state are carried into E10's reason.</summary>
    /// <remarks>
    /// On by default. A blocked reason code and a task name are exactly what somebody reading an
    /// E10 downtime wants to see, and E10 requires a reason for its two downtime states anyway -
    /// so with this off the bridge has to supply one of its own, which is a worse answer than the
    /// machine's.
    /// </remarks>
    public bool CarriesReasons { get; set; } = true;

    /// <summary>Whether a finished E116 task counts as an E10 cycle.</summary>
    /// <remarks>
    /// Off by default, because a cycle is whatever the fab counts and this package will not decide
    /// that for it - <c>MeanCyclesBetweenFailures</c> over a count nobody chose is a number nobody
    /// should read. On, every task that ends - finished or abandoned - is one cycle.
    /// </remarks>
    public bool CountsTasksAsCycles { get; set; }
}

/// <summary>What the bridge did, or why it did not.</summary>
public sealed class PerformanceProductivityResult
{
    /// <summary>Whether the tool's state was brought in line.</summary>
    public required bool IsAccepted { get; init; }

    /// <summary>Why not. Empty when accepted.</summary>
    /// <remarks>
    /// Includes the case nobody should treat as a failure: the tool is already in the state the
    /// module implies, which E10's own tracker refuses and this bridge passes straight on.
    /// </remarks>
    public string Reason { get; init; } = string.Empty;

    /// <summary>The E10 state the module's state mapped to, whether or not the move was accepted.</summary>
    public required EquipmentState State { get; init; }

    /// <summary>Whether that state came from a map or from a fallback.</summary>
    public bool FromFallback { get; init; }
}

/// <summary>The bridge had to fall back, because something was not mapped.</summary>
/// <remarks>
/// Raised every time, not once - a fab whose task types are half mapped should see the count grow
/// rather than get one warning at start-up and then a quietly wrong report. Raised inside the
/// performance tracker's lock when the bridge is attached, so queue the work.
/// </remarks>
public sealed class PerformanceProductivityMappingEventArgs : EventArgs
{
    /// <summary>Which module.</summary>
    public required string ModuleId { get; init; }

    /// <summary>What it was doing, in E116's terms.</summary>
    public required PerformanceState PerformanceState { get; init; }

    /// <summary>The type of its task.</summary>
    public PerformanceTaskType TaskType { get; init; }

    /// <summary>What the task was called, or empty when it had none.</summary>
    public string TaskName { get; init; } = string.Empty;

    /// <summary>What was in its way.</summary>
    public PerformanceBlockedReason BlockedReason { get; init; }

    /// <summary>What the machine said about that. Empty when it said nothing, or nothing was in the way.</summary>
    public string BlockedReasonText { get; init; } = string.Empty;

    /// <summary>What it was charged to instead.</summary>
    public required EquipmentState Charged { get; init; }
}

/// <summary>The bridge moved the tool between E10's states.</summary>
public sealed class PerformanceProductivityAppliedEventArgs : EventArgs
{
    /// <summary>Which module drove it.</summary>
    public required string ModuleId { get; init; }

    /// <summary>What the module was doing, in E116's terms.</summary>
    public required PerformanceState PerformanceState { get; init; }

    /// <summary>What came of it.</summary>
    public required PerformanceProductivityResult Result { get; init; }
}
