// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.PerformanceTracking;

/// <summary>
/// A part of a machine whose time is accounted for - E116's module.
/// </summary>
/// <remarks>
/// <para>
/// A module is whatever the machine is prepared to be honest about separately: a chamber, an
/// aligner, a robot, a load port, or the machine as a whole. It is declared rather than created by
/// a message, because it is hardware - the same rule a substrate location follows in the E90
/// package, and for the same reason: a host cannot bring a chamber into existence by asking.
/// </para>
/// <para>
/// <strong>The machine as a whole is another module beside its parts</strong>, of type
/// <see cref="PerformanceElementType.Equipment"/>, and nothing moves it but the application. What its
/// state should be follows from the others', and <see cref="PerformanceTracker.CombinedState"/> works
/// that out; whether to follow it, and what to call the task, is left to whoever declares it.
/// </para>
/// <para>
/// Public getters and internal setters, as everywhere else in this stack: the only thing that can
/// move a module is <see cref="PerformanceTracker"/>, where the transitions and the clock are. A
/// module whose state could be assigned could be made to look productive while it stood still,
/// and then the one number this standard exists to produce would be worth nothing.
/// </para>
/// </remarks>
public sealed class PerformanceModule
{
    internal PerformanceModule(string moduleId, PerformanceModuleOptions options, DateTimeOffset since, long stamp)
    {
        ModuleId = moduleId;
        ElementType = options.ElementType;
        ElementName = options.ElementName ?? moduleId;
        EventId = options.EventId;
        DisabledTransitions = [.. options.DisabledTransitions.Distinct().Order()];
        StateSince = since;
        AccountingSince = since;
        StateStamp = stamp;
        TransitionStamp = stamp;
    }

    /// <summary>What the module is called.</summary>
    /// <remarks>Its object identifier. The equipment defines it, and a host cannot change it.</remarks>
    public string ModuleId { get; }

    /// <summary>What part of the machine it is.</summary>
    public PerformanceElementType ElementType { get; }

    /// <summary>What the factory calls it.</summary>
    /// <remarks>
    /// The one thing here a host may set, and it is a label: <see cref="ModuleId"/> is what everything
    /// finds the module by. No two modules have the same one, except that any number may have none.
    /// </remarks>
    public string ElementName { get; internal set; }

    /// <summary>The collection event the equipment reports its transitions with, or <see langword="null"/>.</summary>
    /// <remarks>
    /// Told to a host as <c>TrackerEventID</c>, so it can find the event from the object. This package
    /// does not publish it: the application does, from <see cref="PerformanceTracker.StateChanged"/>.
    /// </remarks>
    public int? EventId { get; }

    /// <summary>The transitions the equipment does not report to a host, in order.</summary>
    /// <remarks>
    /// <see cref="PerformanceTracker.StateChanged"/> is raised for these as well, because the accounting
    /// needs them; <see cref="PerformanceStateChangedEventArgs.IsReported"/> says which they are.
    /// </remarks>
    public IReadOnlyList<PerformanceTransition> DisabledTransitions { get; }

    /// <summary>What it is doing with its time.</summary>
    public PerformanceState State { get; internal set; } = PerformanceState.Idle;

    /// <summary>What it was doing before the last transition.</summary>
    /// <remarks>
    /// <see cref="PerformanceState.NoState"/> until the module first moves, which is E116's word for
    /// a machine that has just come up. The same as <see cref="State"/> after a transition that stays:
    /// a module that went from one task to the next was busy before and is busy now.
    /// </remarks>
    public PerformanceState PreviousState { get; internal set; } = PerformanceState.NoState;

    /// <summary>How long it was in <see cref="PreviousState"/>.</summary>
    /// <remarks>
    /// E116's <c>EPTStateTime</c>, and it is about the state before this one and not this one: a host
    /// told that a module has become idle is told how long the work took. Nought until the first move.
    /// </remarks>
    public TimeSpan PreviousStateTime { get; internal set; }

    /// <summary>The transition that brought it here.</summary>
    public PerformanceTransition Transition { get; internal set; } = PerformanceTransition.PowerUp;

    /// <summary>When the last transition was.</summary>
    /// <remarks>
    /// Which is when it entered <see cref="State"/>, or when it began its next task without leaving it.
    /// Wall clock, from the tracker's <see cref="TimeProvider"/>, because this one is read by a
    /// host and a host wants a time of day. The durations in <see cref="PerformanceStatistics"/>
    /// are measured from the monotonic timestamp instead, so a clock that is corrected under the
    /// machine's feet cannot make a module's accounting go backwards.
    /// </remarks>
    public DateTimeOffset StateSince { get; internal set; }

    /// <summary>What it is working on, or <see langword="null"/>.</summary>
    /// <remarks>
    /// Not <see langword="null"/> exactly when <see cref="State"/> is
    /// <see cref="PerformanceState.Busy"/>, or when it is
    /// <see cref="PerformanceState.Blocked"/> and the module was busy when it got blocked.
    /// Always <see langword="null"/> when <see cref="PerformanceState.Idle"/>.
    /// </remarks>
    public PerformanceTask? CurrentTask { get; internal set; }

    /// <summary>What it worked on before that, or <see langword="null"/> when this is the first.</summary>
    /// <remarks>
    /// The last task to have ended, however it ended. It stays while the module is idle and while the
    /// next task runs, and gives way when that one ends.
    /// </remarks>
    public PerformanceTask? PreviousTask { get; internal set; }

    /// <summary>Why it is blocked, or <see langword="null"/>.</summary>
    /// <remarks>Not <see langword="null"/> exactly when <see cref="State"/> is <see cref="PerformanceState.Blocked"/>.</remarks>
    public BlockedReason? BlockedReason { get; internal set; }

    /// <summary>Gets a value indicating whether the module is in the middle of a task.</summary>
    /// <remarks>
    /// True while blocked half way through one, which is the point: an application that writes
    /// <c>State == Busy</c> where it meant "has work in hand" loses every wafer that was
    /// sitting in a stuck chamber.
    /// </remarks>
    public bool HasTask => CurrentTask is not null;

    internal DateTimeOffset AccountingSince { get; set; }

    /// <summary>Where the accounting has got to, which a reset moves and a transition does.</summary>
    internal long StateStamp { get; set; }

    /// <summary>When the last transition was, which a reset does not move.</summary>
    internal long TransitionStamp { get; set; }

    /// <summary>Whether <see cref="ElementName"/> is one somebody set rather than the declared one.</summary>
    internal bool IsRenamed { get; set; }

    internal TimeSpan IdleTotal { get; set; }

    internal TimeSpan BusyTotal { get; set; }

    internal TimeSpan BlockedTotal { get; set; }

    internal int TasksCompleted { get; set; }

    internal int TasksAbandoned { get; set; }
}

/// <summary>
/// What a module is declared with, besides its name.
/// </summary>
/// <remarks>Configuration, all of it: none of it is in a snapshot, and a host may set only the name.</remarks>
public sealed class PerformanceModuleOptions
{
    /// <summary>What part of the machine it is. A production module unless something else is said.</summary>
    public PerformanceElementType ElementType { get; init; } = PerformanceElementType.ProductionModule;

    /// <summary>What the factory calls it, or <see langword="null"/> for its identifier.</summary>
    public string? ElementName { get; init; }

    /// <summary>The collection event its transitions are reported with, when there is one.</summary>
    public int? EventId { get; init; }

    /// <summary>The transitions that are not reported to a host. None unless something else is said.</summary>
    public IReadOnlyCollection<PerformanceTransition> DisabledTransitions { get; init; } = [];
}

/// <summary>
/// A piece of work a module is doing - E116's task.
/// </summary>
/// <remarks>
/// A name and a kind, and the kind is what makes the accounting useful: see
/// <see cref="PerformanceTaskType"/>. The task outlives a block, so one task can gather up
/// several stretches of being stuck, and the total comes out on
/// <see cref="PerformanceTaskEndedEventArgs.Blocked"/>.
/// </remarks>
public sealed class PerformanceTask
{
    internal PerformanceTask(string name, PerformanceTaskType taskType, DateTimeOffset startedAt, long stamp)
    {
        Name = name;
        TaskType = taskType;
        StartedAt = startedAt;
        StartStamp = stamp;
    }

    /// <summary>What the work is called.</summary>
    /// <remarks>A recipe, a step, a job - whatever the machine would put in an operator log.</remarks>
    public string Name { get; }

    /// <summary>What kind of work it is.</summary>
    /// <remarks><see cref="PerformanceTaskType.Unspecified"/> when the machine did not say.</remarks>
    public PerformanceTaskType TaskType { get; }

    /// <summary>When it began.</summary>
    public DateTimeOffset StartedAt { get; }

    internal long StartStamp { get; }

    internal TimeSpan BlockedTotal { get; set; }
}

/// <summary>
/// What is stopping a module - E116's blocked reason.
/// </summary>
/// <remarks>
/// A code and some words, like an alarm, because that is what a blocked reason is for: the code is
/// what a report groups by and the text is what an operator reads. The code is E116's, and it has
/// no more than nine; which interlock, which alarm and which gas are for the text.
/// </remarks>
public sealed class BlockedReason
{
    internal BlockedReason(PerformanceBlockedReason code, string text, DateTimeOffset since)
    {
        Code = code;
        Text = text;
        Since = since;
    }

    /// <summary>What kind of obstruction it is.</summary>
    public PerformanceBlockedReason Code { get; }

    /// <summary>What to tell somebody about it. Empty when the machine said only the code.</summary>
    public string Text { get; }

    /// <summary>When this reason started applying.</summary>
    /// <remarks>
    /// A reason that replaces another while the module stays blocked is a transition of its own -
    /// <see cref="PerformanceTransition.BlockedToBlocked"/> - so this and
    /// <see cref="PerformanceModule.StateSince"/> move together. The time the module has been stuck is
    /// one stretch all the same, and <see cref="PerformanceStatistics.TimeBlocked"/> counts it as one.
    /// </remarks>
    public DateTimeOffset Since { get; }
}

/// <summary>The answer to anything that would move a module.</summary>
/// <remarks>
/// A reason in words rather than a number, as in the E87, E90 and E94 packages, and for the same
/// reason: E116 has no messages and so no acknowledgement code. Every refusal names the state that
/// refused it.
/// </remarks>
public sealed class PerformanceResult
{
    /// <summary>Whether it was allowed.</summary>
    public required bool IsAccepted { get; init; }

    /// <summary>Why not. Empty when accepted.</summary>
    public string Reason { get; init; } = string.Empty;

    /// <summary>An accepted answer.</summary>
    internal static PerformanceResult Ok { get; } = new() { IsAccepted = true };

    /// <summary>A refusal.</summary>
    /// <param name="reason">What was wrong, naming the state.</param>
    /// <returns>The result.</returns>
    internal static PerformanceResult Refused(string reason) => new() { IsAccepted = false, Reason = reason };
}

/// <summary>
/// How a module has spent a stretch of time - the thing E116 is for.
/// </summary>
/// <remarks>
/// <para>
/// A snapshot taken at the moment it is asked for, so the state the module is in now has its
/// elapsed time counted in already: <see cref="TimeIdle"/>, <see cref="TimeBusy"/> and
/// <see cref="TimeBlocked"/> add up to <see cref="Total"/>, which is the time since
/// <see cref="Since"/>. That is an invariant worth leaning on, and there is a test that leans on
/// it.
/// </para>
/// <para>
/// With one caveat, and it is the honest half of measuring durations monotonically. The three
/// times are measured from <see cref="TimeProvider.GetTimestamp"/> and <see cref="Since"/> is a
/// wall-clock reading, so if somebody corrects the machine's clock mid-window the figures stay
/// right and their agreement with <c>now - Since</c> does not: it is out by the correction.
/// <see cref="Since"/> is a label saying which stretch of the day this is about. The durations are
/// the measurement.
/// </para>
/// <para>
/// <see cref="Since"/> is when the module was declared, or when
/// <see cref="PerformanceTracker.ResetStatistics"/> was last called on it - a shift boundary, say.
/// A reset does not pretend the module changed state: <see cref="PerformanceModule.StateSince"/>
/// still says when it really did, while <see cref="TimeInState"/> counts only the part of that
/// which falls inside this window.
/// </para>
/// </remarks>
public sealed class PerformanceStatistics
{
    /// <summary>Which module.</summary>
    public required string ModuleId { get; init; }

    /// <summary>What it is doing now.</summary>
    public required PerformanceState State { get; init; }

    /// <summary>When this accounting started.</summary>
    public required DateTimeOffset Since { get; init; }

    /// <summary>How long since its last transition, counting only time inside this window.</summary>
    public required TimeSpan TimeInState { get; init; }

    /// <summary>How long it has had nothing to do.</summary>
    public required TimeSpan TimeIdle { get; init; }

    /// <summary>How long it has been working.</summary>
    public required TimeSpan TimeBusy { get; init; }

    /// <summary>How long something has been in its way.</summary>
    public required TimeSpan TimeBlocked { get; init; }

    /// <summary>How many tasks it finished.</summary>
    public required int TasksCompleted { get; init; }

    /// <summary>How many tasks were given up part way through.</summary>
    public required int TasksAbandoned { get; init; }

    /// <summary>Gets the whole window: the three times added together.</summary>
    public TimeSpan Total => TimeIdle + TimeBusy + TimeBlocked;

    /// <summary>Gets the share of the window the module spent working, between zero and one.</summary>
    /// <remarks>
    /// The one derived number worth having here, because it is the number the standard exists to
    /// produce and an application that computes it itself will eventually compute it over a
    /// different denominator. Zero for a window with no time in it, rather than a division by
    /// zero - a module asked about the instant it was declared has not been idle either.
    /// </remarks>
    public double BusyShare => Total > TimeSpan.Zero ? TimeBusy / Total : 0d;
}

/// <summary>A module made one of E116's transitions.</summary>
/// <remarks>
/// <para>
/// E116 has a collection event for these, and this is where it comes out. As in the E87, E90
/// and E94 packages, this one does not publish them: a <c>CEID</c> belongs to the equipment that
/// defines it, so an application wires these to its own reports in a few lines and a machine with
/// no GEM layer can still account for its time.
/// </para>
/// <para>
/// Raised after the state has moved and inside the tracker's lock. A handler reading the module
/// sees the state the event announces, and must not call back in.
/// </para>
/// </remarks>
public sealed class PerformanceStateChangedEventArgs : EventArgs
{
    /// <summary>The module.</summary>
    public required PerformanceModule Module { get; init; }

    /// <summary>What it was.</summary>
    public required PerformanceState Previous { get; init; }

    /// <summary>What it is.</summary>
    /// <remarks>
    /// The same as <see cref="Previous"/> for the two transitions that stay: the next task, and a new
    /// reason for being blocked.
    /// </remarks>
    public required PerformanceState Current { get; init; }

    /// <summary>Which of the nine it was.</summary>
    public required PerformanceTransition Transition { get; init; }

    /// <summary>Whether the equipment reports this one to a host.</summary>
    /// <remarks>
    /// <see langword="false"/> for a transition in the module's
    /// <see cref="PerformanceModule.DisabledTransitions"/>. An application that sends the collection
    /// event asks this first; one that keeps its own books does not.
    /// </remarks>
    public required bool IsReported { get; init; }
}

/// <summary>
/// A task is over, and here is what it cost - E116.
/// </summary>
/// <remarks>
/// The event this package exists to raise. Every task's end is one of these, including one that ended
/// because the module began the next: <see cref="PerformanceTracker.BeginTask"/> on a busy module ends
/// the task it had, and what that cost comes out here.
/// </remarks>
public sealed class PerformanceTaskEndedEventArgs : EventArgs
{
    /// <summary>The module.</summary>
    public required PerformanceModule Module { get; init; }

    /// <summary>The task that ended.</summary>
    public required PerformanceTask Task { get; init; }

    /// <summary>How long it took, start to finish.</summary>
    public required TimeSpan Elapsed { get; init; }

    /// <summary>How much of <see cref="Elapsed"/> the module spent blocked.</summary>
    /// <remarks>
    /// The difference between a recipe that is slow and a recipe that keeps waiting for something,
    /// and nothing else in this stack can tell them apart.
    /// </remarks>
    public required TimeSpan Blocked { get; init; }

    /// <summary>Whether it ran to its end.</summary>
    /// <remarks><see langword="false"/> when the module was told to go idle with the task still in hand.</remarks>
    public required bool Completed { get; init; }
}
