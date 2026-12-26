// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Time.Testing;

namespace Barbatos.SecsGem.PerformanceTracking.UnitTests;

/// <summary>
/// E116's three states and the rules about which call may follow which.
/// </summary>
/// <remarks>
/// The accounting is in <see cref="PerformanceAccountingTests"/>; this file is about the machine
/// itself, and mostly about what it refuses. The two rules worth reading the file for are that a
/// block keeps the task it interrupted, and that ending that task does not clear the block.
/// </remarks>
public class PerformanceTrackerTests
{
    private const string Chamber = "PM1";
    private const string Recipe = "RECIPE-7";
    private const PerformanceBlockedReason Paused = PerformanceBlockedReason.Paused;
    private const PerformanceBlockedReason Interlock = PerformanceBlockedReason.SafetyThreshold;

    private static (PerformanceTracker Tracker, FakeTimeProvider Clock) Build()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 3, 1, 6, 0, 0, TimeSpan.Zero));
        var tracker = new PerformanceTracker(clock);

        tracker.AddModule(Chamber);

        return (tracker, clock);
    }

    [Fact]
    public void A_declared_module_is_idle_with_nothing_in_hand()
    {
        var (tracker, clock) = Build();

        var module = tracker.FindModule(Chamber);

        Assert.NotNull(module);
        Assert.Equal(PerformanceState.Idle, module.State);
        Assert.Equal(PerformanceState.NoState, module.PreviousState);
        Assert.Equal(PerformanceTransition.PowerUp, module.Transition);
        Assert.Equal(TimeSpan.Zero, module.PreviousStateTime);
        Assert.Equal(clock.GetUtcNow(), module.StateSince);
        Assert.Equal(PerformanceElementType.ProductionModule, module.ElementType);
        Assert.Equal(Chamber, module.ElementName);
        Assert.Null(module.EventId);
        Assert.Empty(module.DisabledTransitions);
        Assert.Null(module.CurrentTask);
        Assert.Null(module.PreviousTask);
        Assert.Null(module.BlockedReason);
        Assert.False(module.HasTask);
    }

    [Fact]
    public void Declaring_a_module_twice_returns_the_same_one_and_resets_nothing()
    {
        var (tracker, _) = Build();

        Assert.True(tracker.BeginTask(Chamber, Recipe).IsAccepted);

        var again = tracker.AddModule(Chamber);

        // The whole point: a second AddModule in a start-up path must not throw away what the
        // module was doing, which is the fault the DeclareOnce change fixed one chapter over.
        Assert.Same(tracker.FindModule(Chamber), again);
        Assert.Equal(PerformanceState.Busy, again.State);
        Assert.Single(tracker.Modules);
    }

    [Fact]
    public void A_module_nobody_declared_is_refused_by_every_call()
    {
        var (tracker, _) = Build();

        List<PerformanceResult> refusals =
        [
            tracker.BeginTask("PM9", Recipe),
            tracker.EndTask("PM9"),
            tracker.Block("PM9", Paused),
            tracker.Unblock("PM9"),
            tracker.GoIdle("PM9"),
            tracker.ResetStatistics("PM9"),
            tracker.Rename("PM9", "ETCH-A"),
        ];

        Assert.All(refusals, result =>
        {
            Assert.False(result.IsAccepted);
            Assert.Equal("there is no module 'PM9'.", result.Reason);
        });

        Assert.Null(tracker.Statistics("PM9"));
        Assert.Null(tracker.FindModule("PM9"));
    }

    [Fact]
    public void Beginning_a_task_moves_an_idle_module_to_busy()
    {
        var (tracker, clock) = Build();
        List<PerformanceStateChangedEventArgs> seen = [];
        tracker.StateChanged += (_, e) => seen.Add(e);

        clock.Advance(TimeSpan.FromMinutes(5));

        Assert.True(tracker.BeginTask(Chamber, Recipe, PerformanceTaskType.Process).IsAccepted);

        var module = tracker.FindModule(Chamber)!;

        Assert.Equal(PerformanceState.Busy, module.State);
        Assert.Equal(PerformanceState.Idle, module.PreviousState);
        Assert.Equal(clock.GetUtcNow(), module.StateSince);
        Assert.True(module.HasTask);
        Assert.Equal(Recipe, module.CurrentTask!.Name);
        Assert.Equal(PerformanceTaskType.Process, module.CurrentTask.TaskType);
        Assert.Equal(clock.GetUtcNow(), module.CurrentTask.StartedAt);

        var change = Assert.Single(seen);

        Assert.Equal(PerformanceState.Idle, change.Previous);
        Assert.Equal(PerformanceState.Busy, change.Current);
        Assert.Same(module, change.Module);
    }

    [Fact]
    public void A_task_needs_a_name()
    {
        var (tracker, _) = Build();

        var refusal = tracker.BeginTask(Chamber, string.Empty, PerformanceTaskType.Process);

        Assert.False(refusal.IsAccepted);
        Assert.Equal("module 'PM1' cannot begin a task with no name.", refusal.Reason);
        Assert.Equal(PerformanceState.Idle, tracker.FindModule(Chamber)!.State);
    }

    [Fact]
    public void A_busy_module_goes_straight_on_to_the_next_task()
    {
        var (tracker, clock) = Build();
        List<string> seen = [];

        tracker.StateChanged += (_, e) => seen.Add($"{e.Transition} {e.Module.CurrentTask?.Name}");
        tracker.TaskEnded += (_, e) => seen.Add($"{e.Task.Name} {(e.Completed ? "completed" : "abandoned")}");

        Assert.True(tracker.BeginTask(Chamber, Recipe, PerformanceTaskType.Process).IsAccepted);

        clock.Advance(TimeSpan.FromSeconds(90));

        Assert.True(tracker.BeginTask(Chamber, "PURGE", PerformanceTaskType.Support).IsAccepted);

        var module = tracker.FindModule(Chamber)!;

        // One transition and not two: a module that went idle in between would have told a host it had
        // nothing to do, which it had.
        Assert.Equal(["IdleToBusy RECIPE-7", "BusyToBusy PURGE", "RECIPE-7 completed"], seen);
        Assert.Equal(PerformanceState.Busy, module.State);
        Assert.Equal(PerformanceState.Busy, module.PreviousState);
        Assert.Equal(TimeSpan.FromSeconds(90), module.PreviousStateTime);
        Assert.Equal(clock.GetUtcNow(), module.StateSince);
        Assert.Equal("PURGE", module.CurrentTask!.Name);
        Assert.Equal(Recipe, module.PreviousTask!.Name);
    }

    [Fact]
    public void A_blocked_module_will_not_begin_a_task()
    {
        var (tracker, _) = Build();

        Assert.True(tracker.Block(Chamber, Paused, "the load port is empty").IsAccepted);

        var refusal = tracker.BeginTask(Chamber, Recipe);

        Assert.False(refusal.IsAccepted);
        Assert.Equal(
            "module 'PM1' is Blocked (Paused: the load port is empty); unblock it before it can begin a task.",
            refusal.Reason);
        Assert.False(tracker.FindModule(Chamber)!.HasTask);
    }

    [Fact]
    public void Ending_a_task_leaves_a_busy_module_idle()
    {
        var (tracker, clock) = Build();
        List<PerformanceTaskEndedEventArgs> ended = [];
        tracker.TaskEnded += (_, e) => ended.Add(e);

        Assert.True(tracker.BeginTask(Chamber, Recipe, PerformanceTaskType.Process).IsAccepted);

        clock.Advance(TimeSpan.FromMinutes(12));

        Assert.True(tracker.EndTask(Chamber).IsAccepted);

        var module = tracker.FindModule(Chamber)!;

        Assert.Equal(PerformanceState.Idle, module.State);
        Assert.Equal(PerformanceState.Busy, module.PreviousState);
        Assert.Null(module.CurrentTask);

        var report = Assert.Single(ended);

        Assert.Equal(Recipe, report.Task.Name);
        Assert.Equal(TimeSpan.FromMinutes(12), report.Elapsed);
        Assert.Equal(TimeSpan.Zero, report.Blocked);
        Assert.True(report.Completed);
    }

    [Fact]
    public void A_module_with_no_task_has_nothing_to_end()
    {
        var (tracker, _) = Build();

        var idle = tracker.EndTask(Chamber);

        Assert.False(idle.IsAccepted);
        Assert.Equal("module 'PM1' is Idle and has no task to end.", idle.Reason);

        Assert.True(tracker.Block(Chamber, Interlock).IsAccepted);

        var blocked = tracker.EndTask(Chamber);

        Assert.False(blocked.IsAccepted);
        Assert.Equal("module 'PM1' is Blocked and has no task to end.", blocked.Reason);
    }

    [Fact]
    public void Blocking_needs_a_reason()
    {
        var (tracker, _) = Build();

        var refusal = tracker.Block(Chamber, PerformanceBlockedReason.NotBlocked, "something is wrong");

        Assert.False(refusal.IsAccepted);
        Assert.Equal("module 'PM1' cannot be Blocked for reason 0.", refusal.Reason);
        Assert.False(tracker.Block(Chamber, (PerformanceBlockedReason)10).IsAccepted);
        Assert.Equal(PerformanceState.Idle, tracker.FindModule(Chamber)!.State);
    }

    [Fact]
    public void Blocking_a_busy_module_keeps_its_task()
    {
        var (tracker, clock) = Build();

        Assert.True(tracker.BeginTask(Chamber, Recipe).IsAccepted);

        var task = tracker.FindModule(Chamber)!.CurrentTask;

        clock.Advance(TimeSpan.FromMinutes(3));

        Assert.True(tracker.Block(Chamber, Paused, "waiting for the next wafer").IsAccepted);

        var module = tracker.FindModule(Chamber)!;

        // The rule the standard is for: a chamber stopped half way through a job is still that
        // job's chamber, so the time it stands there belongs to the job.
        Assert.Equal(PerformanceState.Blocked, module.State);
        Assert.True(module.HasTask);
        Assert.Same(task, module.CurrentTask);
        Assert.Equal(Paused, module.BlockedReason!.Code);
        Assert.Equal("waiting for the next wafer", module.BlockedReason.Text);
        Assert.Equal(clock.GetUtcNow(), module.BlockedReason.Since);
    }

    [Fact]
    public void Blocking_for_the_same_reason_twice_is_refused()
    {
        var (tracker, _) = Build();

        var transitions = 0;

        tracker.StateChanged += (_, _) => transitions++;

        Assert.True(tracker.Block(Chamber, Paused, "by the operator").IsAccepted);

        var refusal = tracker.Block(Chamber, Paused, "by the operator");

        Assert.False(refusal.IsAccepted);
        Assert.Equal("module 'PM1' is already Blocked (Paused: by the operator).", refusal.Reason);
        Assert.Equal(1, transitions);
    }

    [Fact]
    public void Blocking_for_a_different_reason_is_a_transition_that_stays()
    {
        var (tracker, clock) = Build();
        List<PerformanceStateChangedEventArgs> moves = [];

        Assert.True(tracker.Block(Chamber, Paused).IsAccepted);

        tracker.StateChanged += (_, e) => moves.Add(e);
        clock.Advance(TimeSpan.FromMinutes(4));

        Assert.True(tracker.Block(Chamber, Interlock, "the door is open").IsAccepted);

        var module = tracker.FindModule(Chamber)!;

        Assert.Equal(Interlock, module.BlockedReason!.Code);
        Assert.Equal(clock.GetUtcNow(), module.BlockedReason.Since);
        Assert.Equal(clock.GetUtcNow(), module.StateSince);
        Assert.Equal(TimeSpan.FromMinutes(4), module.PreviousStateTime);

        var move = Assert.Single(moves);

        Assert.Equal(PerformanceTransition.BlockedToBlocked, move.Transition);
        Assert.Equal(PerformanceState.Blocked, move.Previous);
        Assert.Equal(PerformanceState.Blocked, move.Current);

        // Another door is another reason, though the code is the same: six codes do not hold a machine's
        // worth of obstructions, and the text is where the rest is.
        Assert.True(tracker.Block(Chamber, Interlock, "the hatch is open").IsAccepted);
        Assert.Equal(2, moves.Count);
        Assert.Equal("the hatch is open", module.BlockedReason!.Text);
    }

    [Fact]
    public void Unblocking_resumes_a_task_that_survived()
    {
        var (tracker, _) = Build();

        Assert.True(tracker.BeginTask(Chamber, Recipe).IsAccepted);

        var task = tracker.FindModule(Chamber)!.CurrentTask;

        Assert.True(tracker.Block(Chamber, Paused).IsAccepted);
        Assert.True(tracker.Unblock(Chamber).IsAccepted);

        var module = tracker.FindModule(Chamber)!;

        Assert.Equal(PerformanceState.Busy, module.State);
        Assert.Same(task, module.CurrentTask);
        Assert.Null(module.BlockedReason);
    }

    [Fact]
    public void Unblocking_a_module_that_had_nothing_in_hand_goes_back_to_idle()
    {
        var (tracker, _) = Build();

        Assert.True(tracker.Block(Chamber, Interlock).IsAccepted);
        Assert.True(tracker.Unblock(Chamber).IsAccepted);

        var module = tracker.FindModule(Chamber)!;

        // Derived rather than asked for: a caller that could choose could say the module resumed
        // a task it does not have.
        Assert.Equal(PerformanceState.Idle, module.State);
        Assert.Null(module.CurrentTask);
        Assert.Null(module.BlockedReason);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_module_that_is_not_blocked_cannot_be_unblocked(bool busy)
    {
        var (tracker, _) = Build();

        if (busy)
        {
            Assert.True(tracker.BeginTask(Chamber, Recipe).IsAccepted);
        }

        var refusal = tracker.Unblock(Chamber);

        Assert.False(refusal.IsAccepted);
        Assert.Equal(
            busy ? "module 'PM1' is Busy, not Blocked." : "module 'PM1' is Idle, not Blocked.",
            refusal.Reason);
    }

    [Fact]
    public void Ending_a_task_on_a_blocked_module_leaves_it_blocked()
    {
        var (tracker, clock) = Build();
        List<PerformanceStateChangedEventArgs> moves = [];
        List<PerformanceTaskEndedEventArgs> ended = [];
        tracker.StateChanged += (_, e) => moves.Add(e);
        tracker.TaskEnded += (_, e) => ended.Add(e);

        Assert.True(tracker.BeginTask(Chamber, Recipe).IsAccepted);
        Assert.True(tracker.Block(Chamber, Interlock, "the door is open").IsAccepted);

        clock.Advance(TimeSpan.FromMinutes(2));

        Assert.True(tracker.EndTask(Chamber).IsAccepted);

        var module = tracker.FindModule(Chamber)!;

        // An interlock does not close because a host cancelled a job. The work is over; the
        // obstruction is not, and saying otherwise would hide the only fact anybody can act on.
        Assert.Equal(PerformanceState.Blocked, module.State);
        Assert.Equal(Interlock, module.BlockedReason!.Code);
        Assert.Null(module.CurrentTask);
        Assert.False(module.HasTask);

        // Two moves so far - into Busy and into Blocked - and the ending was neither.
        Assert.Equal(2, moves.Count);
        Assert.True(Assert.Single(ended).Completed);

        Assert.True(tracker.Unblock(Chamber).IsAccepted);
        Assert.Equal(PerformanceState.Idle, module.State);
    }

    [Fact]
    public void Going_idle_abandons_the_task_and_says_so()
    {
        var (tracker, clock) = Build();
        List<PerformanceTaskEndedEventArgs> ended = [];
        tracker.TaskEnded += (_, e) => ended.Add(e);

        Assert.True(tracker.BeginTask(Chamber, Recipe).IsAccepted);

        clock.Advance(TimeSpan.FromMinutes(7));

        Assert.True(tracker.GoIdle(Chamber).IsAccepted);

        var module = tracker.FindModule(Chamber)!;

        Assert.Equal(PerformanceState.Idle, module.State);
        Assert.Null(module.CurrentTask);

        var report = Assert.Single(ended);

        Assert.False(report.Completed);
        Assert.Equal(TimeSpan.FromMinutes(7), report.Elapsed);
        Assert.Equal(1, tracker.Statistics(Chamber)!.TasksAbandoned);
        Assert.Equal(0, tracker.Statistics(Chamber)!.TasksCompleted);
    }

    [Fact]
    public void Going_idle_clears_a_block_because_it_is_a_claim_about_the_end_state()
    {
        var (tracker, _) = Build();

        Assert.True(tracker.Block(Chamber, Interlock).IsAccepted);
        Assert.True(tracker.GoIdle(Chamber).IsAccepted);

        var module = tracker.FindModule(Chamber)!;

        Assert.Equal(PerformanceState.Idle, module.State);
        Assert.Null(module.BlockedReason);
    }

    [Fact]
    public void Going_idle_while_blocked_half_way_through_a_task_abandons_it_and_clears_the_block()
    {
        var (tracker, _) = Build();
        List<PerformanceTaskEndedEventArgs> ended = [];
        tracker.TaskEnded += (_, e) => ended.Add(e);

        Assert.True(tracker.BeginTask(Chamber, Recipe).IsAccepted);
        Assert.True(tracker.Block(Chamber, Paused).IsAccepted);
        Assert.True(tracker.GoIdle(Chamber).IsAccepted);

        var module = tracker.FindModule(Chamber)!;

        Assert.Equal(PerformanceState.Idle, module.State);
        Assert.Null(module.BlockedReason);
        Assert.Null(module.CurrentTask);
        Assert.False(Assert.Single(ended).Completed);
    }

    [Fact]
    public void A_module_that_is_already_idle_is_refused()
    {
        var (tracker, _) = Build();

        var refusal = tracker.GoIdle(Chamber);

        Assert.False(refusal.IsAccepted);

        // Refused rather than forgiven, because forgiving it is a clock that restarts whenever
        // somebody asks a question.
        Assert.Equal("module 'PM1' is already Idle.", refusal.Reason);
    }

    [Fact]
    public void Every_state_event_sees_the_state_it_announces()
    {
        var (tracker, _) = Build();
        List<string> readings = [];

        tracker.StateChanged += (_, e) =>
        {
            Assert.Equal(e.Current, e.Module.State);
            Assert.Equal(e.Previous, e.Module.PreviousState);
            Assert.Equal(e.Transition, e.Module.Transition);
            readings.Add($"{(int)e.Transition} {e.Previous}->{e.Current}");
        };

        tracker.AddModule("PM2");

        Assert.True(tracker.BeginTask(Chamber, Recipe).IsAccepted);
        Assert.True(tracker.BeginTask(Chamber, "RECIPE-8").IsAccepted);
        Assert.True(tracker.Block(Chamber, Paused).IsAccepted);
        Assert.True(tracker.Unblock(Chamber).IsAccepted);
        Assert.True(tracker.EndTask(Chamber).IsAccepted);
        Assert.True(tracker.Block(Chamber, Interlock).IsAccepted);
        Assert.True(tracker.Block(Chamber, Paused).IsAccepted);
        Assert.True(tracker.GoIdle(Chamber).IsAccepted);

        Assert.True(tracker.BeginTask(Chamber, Recipe).IsAccepted);
        Assert.True(tracker.GoIdle(Chamber).IsAccepted);
        Assert.True(tracker.Block(Chamber, Paused).IsAccepted);
        Assert.True(tracker.Unblock(Chamber).IsAccepted);
        Assert.True(tracker.BeginTask(Chamber, Recipe).IsAccepted);
        Assert.True(tracker.Block(Chamber, Paused).IsAccepted);
        Assert.True(tracker.GoIdle(Chamber).IsAccepted);

        Assert.Equal(
            [
                "1 NoState->Idle",
                "2 Idle->Busy",
                "4 Busy->Busy",
                "5 Busy->Blocked",
                "6 Blocked->Busy",
                "3 Busy->Idle",
                "8 Idle->Blocked",
                "9 Blocked->Blocked",
                "7 Blocked->Idle",
                "2 Idle->Busy",
                "3 Busy->Idle",
                "8 Idle->Blocked",
                "7 Blocked->Idle",
                "2 Idle->Busy",
                "5 Busy->Blocked",
                "7 Blocked->Idle",
            ],
            readings);
    }

    [Fact]
    public void A_module_is_blocked_after_transitions_five_eight_and_nine_and_no_other()
    {
        // What the tester's manual says of the numbers, and the only thing any source this library could
        // read says of a single one of them.
        PerformanceTransition[] blocking = [(PerformanceTransition)5, (PerformanceTransition)8, (PerformanceTransition)9];

        Assert.Equal(
            blocking,
            Enum.GetValues<PerformanceTransition>().Where(one => one.ToString().EndsWith("ToBlocked", StringComparison.Ordinal)));
        Assert.Equal(Enumerable.Range(1, 9), Enum.GetValues<PerformanceTransition>().Select(one => (int)one));
    }

    [Fact]
    public void A_refused_call_raises_nothing()
    {
        var (tracker, _) = Build();
        var raised = 0;

        tracker.StateChanged += (_, _) => raised++;
        tracker.TaskEnded += (_, _) => raised++;

        Assert.False(tracker.EndTask(Chamber).IsAccepted);
        Assert.False(tracker.Unblock(Chamber).IsAccepted);
        Assert.False(tracker.GoIdle(Chamber).IsAccepted);
        Assert.False(tracker.Block(Chamber, PerformanceBlockedReason.NotBlocked).IsAccepted);
        Assert.False(tracker.BeginTask(Chamber, string.Empty).IsAccepted);

        Assert.Equal(0, raised);
    }

    [Fact]
    public void A_task_is_of_one_of_the_six_types_a_task_can_be()
    {
        var (tracker, _) = Build();

        var refusal = tracker.BeginTask(Chamber, Recipe, PerformanceTaskType.NoTask);

        Assert.False(refusal.IsAccepted);
        Assert.Equal("module 'PM1' cannot begin a task of type 0.", refusal.Reason);
        Assert.False(tracker.BeginTask(Chamber, Recipe, (PerformanceTaskType)7).IsAccepted);
        Assert.Equal(PerformanceState.Idle, tracker.FindModule(Chamber)!.State);
    }

    [Fact]
    public void A_task_nobody_gave_a_type_is_unspecified()
    {
        var (tracker, _) = Build();

        Assert.True(tracker.BeginTask(Chamber, Recipe).IsAccepted);
        Assert.Equal(PerformanceTaskType.Unspecified, tracker.FindModule(Chamber)!.CurrentTask!.TaskType);
    }

    [Fact]
    public void The_task_before_this_one_stays_until_this_one_ends()
    {
        var (tracker, _) = Build();
        var module = tracker.FindModule(Chamber)!;

        Assert.True(tracker.BeginTask(Chamber, "A").IsAccepted);
        Assert.Null(module.PreviousTask);
        Assert.True(tracker.EndTask(Chamber).IsAccepted);
        Assert.Equal("A", module.PreviousTask!.Name);
        Assert.True(tracker.BeginTask(Chamber, "B").IsAccepted);
        Assert.Equal("A", module.PreviousTask!.Name);

        // However it ends: given up, or ended while something was still in the way.
        Assert.True(tracker.GoIdle(Chamber).IsAccepted);
        Assert.Equal("B", module.PreviousTask!.Name);
        Assert.True(tracker.BeginTask(Chamber, "C").IsAccepted);
        Assert.True(tracker.Block(Chamber, Paused).IsAccepted);
        Assert.Equal("B", module.PreviousTask!.Name);
        Assert.True(tracker.EndTask(Chamber).IsAccepted);
        Assert.Equal("C", module.PreviousTask!.Name);
    }

    [Fact]
    public void A_transition_the_equipment_does_not_report_is_raised_and_marked()
    {
        var clock = new FakeTimeProvider();
        var tracker = new PerformanceTracker(clock);
        List<(PerformanceTransition, bool)> seen = [];

        tracker.StateChanged += (_, e) => seen.Add((e.Transition, e.IsReported));

        var module = tracker.AddModule(Chamber, new PerformanceModuleOptions
        {
            DisabledTransitions = [PerformanceTransition.BusyToIdle, PerformanceTransition.PowerUp, PerformanceTransition.PowerUp],
        });

        Assert.Equal([PerformanceTransition.PowerUp, PerformanceTransition.BusyToIdle], module.DisabledTransitions);
        Assert.True(tracker.BeginTask(Chamber, Recipe).IsAccepted);
        Assert.True(tracker.EndTask(Chamber).IsAccepted);

        Assert.Equal(
            [(PerformanceTransition.PowerUp, false), (PerformanceTransition.IdleToBusy, true), (PerformanceTransition.BusyToIdle, false)],
            seen);
    }

    [Fact]
    public void A_module_is_declared_with_codes_that_exist_and_a_name_nobody_has()
    {
        var (tracker, _) = Build();

        Assert.Throws<ArgumentException>(() => tracker.AddModule(string.Empty));
        Assert.Throws<ArgumentException>(() => tracker.AddModule(new string('M', 81)));
        Assert.Throws<ArgumentException>(() => tracker.AddModule(new string('M', 81), new() { ElementName = "ETCH" }));
        Assert.Throws<ArgumentException>(() => tracker.AddModule("PM2", new() { ElementType = (PerformanceElementType)3 }));
        Assert.Throws<ArgumentException>(() => tracker.AddModule("PM2", new() { DisabledTransitions = [0] }));
        Assert.Throws<ArgumentException>(() => tracker.AddModule("PM2", new() { ElementName = new string('M', 81) }));
        Assert.Throws<ArgumentException>(() => tracker.AddModule("PM2", new() { ElementName = Chamber }));
        Assert.Single(tracker.Modules);

        Assert.Equal(80, tracker.AddModule(new string('M', 80)).ModuleId.Length);
    }

    [Fact]
    public void A_name_is_given_to_one_module_at_a_time()
    {
        var (tracker, _) = Build();

        tracker.AddModule("PM2");

        Assert.True(tracker.Rename(Chamber, "ETCH-A").IsAccepted);
        Assert.True(tracker.Rename(Chamber, "ETCH-A").IsAccepted);
        Assert.Equal("ETCH-A", tracker.FindModule(Chamber)!.ElementName);

        var refusal = tracker.Rename("PM2", "ETCH-A");

        Assert.False(refusal.IsAccepted);
        Assert.Equal("module 'PM2' cannot be called 'ETCH-A', which is what 'PM1' is called.", refusal.Reason);
        Assert.False(tracker.Rename("PM2", new string('M', 81)).IsAccepted);
        Assert.Equal("PM2", tracker.FindModule("PM2")!.ElementName);

        // No name at all is not a name, so any number may have it.
        Assert.True(tracker.Rename(Chamber, string.Empty).IsAccepted);
        Assert.True(tracker.Rename("PM2", string.Empty).IsAccepted);
    }

    [Fact]
    public void The_machine_is_busy_before_it_is_blocked_and_blocked_before_it_is_idle()
    {
        var tracker = new PerformanceTracker(new FakeTimeProvider());

        tracker.AddModule("TOOL", new PerformanceModuleOptions { ElementType = PerformanceElementType.Equipment });

        // The machine is what the question is about, so it is not part of the answer.
        Assert.Null(tracker.CombinedState());

        tracker.AddModule("PM1");
        tracker.AddModule("PM2");
        tracker.AddModule("LP1", new PerformanceModuleOptions { ElementType = PerformanceElementType.LoadPortModule });
        Assert.Equal(PerformanceState.Idle, tracker.CombinedState());

        Assert.True(tracker.Block("LP1", Interlock).IsAccepted);
        Assert.Equal(PerformanceState.Blocked, tracker.CombinedState());
        Assert.Equal(PerformanceState.Idle, tracker.CombinedState(includeLoadPorts: false));

        // Waiting is something to do and it is not work, so it does not outweigh a block.
        Assert.True(tracker.BeginTask("PM2", "WAIT", PerformanceTaskType.Waiting).IsAccepted);
        Assert.Equal(PerformanceState.Blocked, tracker.CombinedState());
        Assert.Equal(PerformanceState.Idle, tracker.CombinedState(includeLoadPorts: false));

        Assert.True(tracker.BeginTask("PM1", Recipe).IsAccepted);
        Assert.Equal(PerformanceState.Busy, tracker.CombinedState());

        Assert.True(tracker.EndTask("PM1").IsAccepted);
        Assert.True(tracker.BeginTask("TOOL", Recipe).IsAccepted);
        Assert.Equal(PerformanceState.Blocked, tracker.CombinedState());
    }

    [Fact]
    public void Modules_are_kept_apart()
    {
        var (tracker, _) = Build();

        tracker.AddModule("PM2");

        Assert.True(tracker.BeginTask(Chamber, Recipe).IsAccepted);
        Assert.True(tracker.Block("PM2", Paused).IsAccepted);

        Assert.Equal(PerformanceState.Busy, tracker.FindModule(Chamber)!.State);
        Assert.Equal(PerformanceState.Blocked, tracker.FindModule("PM2")!.State);
        Assert.Equal(2, tracker.Modules.Count);
    }

    [Fact]
    public void Null_arguments_throw()
    {
        var (tracker, _) = Build();

        Assert.Throws<ArgumentNullException>(() => tracker.AddModule(null!));
        Assert.Throws<ArgumentNullException>(() => tracker.FindModule(null!));
        Assert.Throws<ArgumentNullException>(() => tracker.BeginTask(null!, Recipe));
        Assert.Throws<ArgumentNullException>(() => tracker.BeginTask(Chamber, null!));
        Assert.Throws<ArgumentNullException>(() => tracker.EndTask(null!));
        Assert.Throws<ArgumentNullException>(() => tracker.Block(null!, Paused));
        Assert.Throws<ArgumentNullException>(() => tracker.Rename(null!, "ETCH-A"));
        Assert.Throws<ArgumentNullException>(() => tracker.Rename(Chamber, null!));
        Assert.Throws<ArgumentNullException>(() => tracker.Block(Chamber, Paused, null!));
        Assert.Throws<ArgumentNullException>(() => tracker.Unblock(null!));
        Assert.Throws<ArgumentNullException>(() => tracker.GoIdle(null!));
        Assert.Throws<ArgumentNullException>(() => tracker.Statistics(null!));
        Assert.Throws<ArgumentNullException>(() => tracker.ResetStatistics(null!));
    }

    [Fact]
    public void A_tracker_with_no_clock_still_works()
    {
        // TimeProvider.System by default, which is what an application that never thought about
        // the clock gets - and it must not be a null reference.
        var tracker = new PerformanceTracker();

        tracker.AddModule(Chamber);

        Assert.True(tracker.BeginTask(Chamber, Recipe).IsAccepted);
        Assert.True(tracker.EndTask(Chamber).IsAccepted);
        Assert.Equal(1, tracker.Statistics(Chamber)!.TasksCompleted);
    }
}
