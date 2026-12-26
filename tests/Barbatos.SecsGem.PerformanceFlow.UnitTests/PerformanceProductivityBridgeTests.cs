// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.PerformanceTracking;
using Barbatos.SecsGem.Productivity;
using Microsoft.Extensions.Time.Testing;

namespace Barbatos.SecsGem.PerformanceFlow.UnitTests;

/// <summary>
/// The join between what a chamber is doing this minute and what the tool was for the shift.
/// </summary>
/// <remarks>
/// <para>
/// Three packages said this mapping could not be made, and they were right about the <em>states</em>:
/// nothing about the word "busy" says whether a tool was producing or learning. What makes it
/// possible is the task type, which is where E116 recorded the intent - so most of this file is
/// about the three things only a fab can say, and what happens when it has not said them.
/// </para>
/// <para>
/// The headline is the blocked reason. A tool somebody paused is standby, a tool an interlock stopped is
/// downtime, and E116 stays blocked from one to the other - so a bridge that only watched the state would
/// charge a whole stretch to whichever reason came first.
/// </para>
/// </remarks>
public class PerformanceProductivityBridgeTests
{
    private const string Tool = "EQUIPMENT";
    private const string Other = "PM2";
    private const string Recipe = "RECIPE-7";
    private const PerformanceBlockedReason Paused = PerformanceBlockedReason.Paused;
    private const PerformanceBlockedReason Interlock = PerformanceBlockedReason.SafetyThreshold;

    private static readonly DateTimeOffset Start = new(2026, 3, 1, 6, 0, 0, TimeSpan.Zero);

    private sealed record Machine(
        PerformanceTracker Performance,
        ProductivityTracker Productivity,
        PerformanceProductivityBridge Bridge,
        FakeTimeProvider Clock);

    private static Machine Build(
        Action<PerformanceProductivityOptions>? configure = null,
        bool attach = true,
        bool apply = true)
    {
        var clock = new FakeTimeProvider(Start);
        var performance = new PerformanceTracker(clock);
        var productivity = new ProductivityTracker(clock);
        var options = new PerformanceProductivityOptions();

        configure?.Invoke(options);

        performance.AddModule(Tool);
        performance.AddModule(Other);

        var bridge = new PerformanceProductivityBridge(performance, productivity, Tool, options);

        if (attach)
        {
            bridge.Attach();
        }

        if (apply)
        {
            bridge.Apply();
        }

        return new Machine(performance, productivity, bridge, clock);
    }

    // --------------------------------------------------------------- the mapping

    [Fact]
    public void A_process_task_is_productive_time_in_both_standards_own_words()
    {
        var machine = Build();

        var (state, fallback) = machine.Bridge.Map(PerformanceState.Busy, PerformanceTaskType.Process);

        Assert.Equal(EquipmentState.Productive, state);
        Assert.False(fallback);
    }

    [Fact]
    public void Engineering_time_is_told_by_the_name_because_E116_has_no_code_for_it()
    {
        var machine = Build(options => options.TaskStateOf = (type, name) =>
            type is PerformanceTaskType.Process && name.StartsWith("ENG-", StringComparison.Ordinal)
                ? EquipmentState.Engineering
                : null);

        Assert.True(machine.Performance.BeginTask(Tool, "ENG-7", PerformanceTaskType.Process).IsAccepted);
        Assert.Equal(EquipmentState.Engineering, machine.Productivity.State);

        // And the next task is another kind of time, though the module never stopped being busy.
        Assert.True(machine.Performance.BeginTask(Tool, Recipe, PerformanceTaskType.Process).IsAccepted);
        Assert.Equal(EquipmentState.Productive, machine.Productivity.State);
        Assert.Equal(PerformanceTransition.BusyToBusy, machine.Performance.FindModule(Tool)!.Transition);
    }

    [Fact]
    public void What_the_text_says_is_asked_before_what_the_code_says()
    {
        var machine = Build(options =>
        {
            options.BlockedStates[PerformanceBlockedReason.ErrorCondition] = EquipmentState.UnscheduledDowntime;
            options.BlockedStateOf = (code, text) =>
                code is PerformanceBlockedReason.ErrorCondition && text == "no material" ? EquipmentState.Standby : null;
        });

        Assert.True(machine.Performance.Block(Tool, PerformanceBlockedReason.ErrorCondition, "no material").IsAccepted);
        Assert.Equal(EquipmentState.Standby, machine.Productivity.State);
        Assert.True(machine.Performance.Block(Tool, PerformanceBlockedReason.ErrorCondition, "pump").IsAccepted);
        Assert.Equal(EquipmentState.UnscheduledDowntime, machine.Productivity.State);
    }

    [Theory]
    [InlineData(PerformanceTaskType.Support)]
    [InlineData(PerformanceTaskType.EquipmentMaintenance)]
    [InlineData(PerformanceTaskType.EquipmentDiagnostics)]
    [InlineData(PerformanceTaskType.Waiting)]
    [InlineData(PerformanceTaskType.Unspecified)]
    public void A_task_type_nobody_mapped_is_charged_to_the_tool(PerformanceTaskType taskType)
    {
        var machine = Build();

        // Deliberately not filled in: a pump-down may be part of producing a lot or part of a setup,
        // and a clean may be a planned service or the consequence of a fault. Until a fab says, the time is charged where it cannot flatter.
        var (state, fallback) = machine.Bridge.Map(PerformanceState.Busy, taskType);

        Assert.Equal(EquipmentState.UnscheduledDowntime, state);
        Assert.True(fallback);
    }

    [Fact]
    public void A_fab_that_has_said_what_its_task_types_mean_gets_what_it_said()
    {
        var machine = Build(options =>
        {
            options.TaskStates[PerformanceTaskType.Support] = EquipmentState.Productive;
            options.TaskStates[PerformanceTaskType.EquipmentMaintenance] = EquipmentState.ScheduledDowntime;
        });

        Assert.Equal(
            (EquipmentState.Productive, false),
            machine.Bridge.Map(PerformanceState.Busy, PerformanceTaskType.Support));

        Assert.Equal(
            (EquipmentState.ScheduledDowntime, false),
            machine.Bridge.Map(PerformanceState.Busy, PerformanceTaskType.EquipmentMaintenance));
    }

    [Fact]
    public void The_blocked_reason_decides_whose_problem_it_is()
    {
        var machine = Build(options =>
        {
            options.BlockedStates[Paused] = EquipmentState.Standby;
            options.BlockedStates[Interlock] = EquipmentState.UnscheduledDowntime;
        });

        // The distinction E10 exists for, and the only place it can be made.
        Assert.Equal(
            (EquipmentState.Standby, false),
            machine.Bridge.Map(PerformanceState.Blocked, blockedReason: Paused));

        Assert.Equal(
            (EquipmentState.UnscheduledDowntime, false),
            machine.Bridge.Map(PerformanceState.Blocked, blockedReason: Interlock));
    }

    [Fact]
    public void No_blocked_reason_is_mapped_out_of_the_box()
    {
        var machine = Build();

        // Not an omission: a paused machine may have been paused by an operator or by a fault.
        Assert.Empty(machine.Bridge.Options.BlockedStates);
        Assert.Equal(
            (EquipmentState.UnscheduledDowntime, true),
            machine.Bridge.Map(PerformanceState.Blocked, blockedReason: Paused));
    }

    [Fact]
    public void An_idle_module_is_standby_or_not_scheduled_depending_on_the_calendar()
    {
        var scheduled = Build();
        var closed = Build(options => options.IsScheduled = () => false);

        // The one decision that is not about the tool at all.
        Assert.Equal((EquipmentState.Standby, false), scheduled.Bridge.Map(PerformanceState.Idle));
        Assert.Equal((EquipmentState.NonScheduled, false), closed.Bridge.Map(PerformanceState.Idle));
    }

    [Fact]
    public void The_default_calendar_reports_the_lower_availability_of_the_two()
    {
        var machine = Build();

        machine.Clock.Advance(TimeSpan.FromHours(24));

        var report = machine.Productivity.Report();

        // Always-scheduled puts every hour in the operations denominator, so the two availabilities
        // are the same number - and it is the smaller one. Where a default cannot be avoided it is
        // the one that cannot flatter the tool.
        Assert.Equal(TimeSpan.FromHours(24), report.Operations);
        Assert.Equal(TimeSpan.Zero, report.NonScheduled);
        Assert.Equal(report.Availability, report.AvailabilityEfficiency);
    }

    // ------------------------------------------------------------ driving the tool

    [Fact]
    public void Applying_brings_the_tool_in_line_with_where_the_module_already_is()
    {
        var machine = Build(attach: false, apply: false);

        // E10 starts non-scheduled; E116's module starts idle, and the tool is scheduled.
        Assert.Equal(EquipmentState.NonScheduled, machine.Productivity.State);

        var result = machine.Bridge.Apply();

        Assert.True(result.IsAccepted);
        Assert.Equal(EquipmentState.Standby, result.State);
        Assert.Equal(EquipmentState.Standby, machine.Productivity.State);
    }

    [Fact]
    public void A_module_nobody_declared_cannot_be_followed()
    {
        var clock = new FakeTimeProvider(Start);
        var bridge = new PerformanceProductivityBridge(
            new PerformanceTracker(clock),
            new ProductivityTracker(clock),
            "PM9");

        var result = bridge.Apply();

        Assert.False(result.IsAccepted);
        Assert.Equal("there is no module 'PM9' to follow.", result.Reason);
    }

    [Fact]
    public void A_module_that_starts_work_makes_the_tool_productive()
    {
        var machine = Build();

        Assert.True(machine.Performance.BeginTask(Tool, Recipe, PerformanceTaskType.Process).IsAccepted);

        Assert.Equal(EquipmentState.Productive, machine.Productivity.State);

        // And the machine's own words came with it, which is what somebody reading the shift wants.
        Assert.Equal(string.Empty, machine.Productivity.StateReason);
    }

    [Fact]
    public void A_blocked_reason_that_changes_moves_the_tool_although_the_module_stays_blocked()
    {
        var machine = Build(options =>
        {
            options.BlockedStates[Paused] = EquipmentState.Standby;
            options.BlockedStates[Interlock] = EquipmentState.UnscheduledDowntime;
        });

        Assert.True(machine.Performance.BeginTask(Tool, Recipe, PerformanceTaskType.Process).IsAccepted);
        machine.Clock.Advance(TimeSpan.FromHours(1));

        Assert.True(machine.Performance.Block(Tool, Paused, "the load port is empty").IsAccepted);
        Assert.Equal(EquipmentState.Standby, machine.Productivity.State);

        machine.Clock.Advance(TimeSpan.FromHours(1));

        // E116 stays Blocked - one stretch, two reasons - and E10 has to move, because the second
        // reason is the tool's fault and the first was not.
        Assert.True(machine.Performance.Block(Tool, Interlock, "the door is open").IsAccepted);

        Assert.Equal(PerformanceState.Blocked, machine.Performance.FindModule(Tool)!.State);
        Assert.Equal(EquipmentState.UnscheduledDowntime, machine.Productivity.State);

        machine.Clock.Advance(TimeSpan.FromHours(1));

        var report = machine.Productivity.Report();

        Assert.Equal(TimeSpan.FromHours(1), report.Productive);
        Assert.Equal(TimeSpan.FromHours(1), report.Standby);
        Assert.Equal(TimeSpan.FromHours(1), report.UnscheduledDowntime);
        Assert.Equal(1, report.Failures);
    }

    [Fact]
    public void Two_reasons_that_mean_the_same_thing_do_not_break_the_stretch()
    {
        var machine = Build(options =>
        {
            options.BlockedStates[Paused] = EquipmentState.Standby;
            options.BlockedStates[PerformanceBlockedReason.Aborted] = EquipmentState.Standby;
        });

        Assert.True(machine.Performance.Block(Tool, Paused).IsAccepted);
        machine.Clock.Advance(TimeSpan.FromHours(2));
        Assert.True(machine.Performance.Block(Tool, PerformanceBlockedReason.Aborted).IsAccepted);
        machine.Clock.Advance(TimeSpan.FromHours(2));

        var report = machine.Productivity.Report();

        // Both map to standby, so E10 sees a reason change rather than a transition and the four
        // hours are one stretch - which falls out of E10's own rule rather than being arranged
        // here, and is the reason that rule exists.
        Assert.Equal(TimeSpan.FromHours(4), report.Standby);
        Assert.Equal(0, report.Failures);
        Assert.Equal("EQUIPMENT: Aborted", report.StateReason);
    }

    [Fact]
    public void Only_the_module_that_is_the_tool_drives_it()
    {
        var machine = Build();

        Assert.True(machine.Performance.BeginTask(Other, Recipe, PerformanceTaskType.Process).IsAccepted);
        Assert.True(machine.Performance.Block(Other, Interlock, "the other chamber").IsAccepted);

        // E116 tracks many modules and E10 measures one machine; how a tool's state follows from
        // four chambers' is a question with more than one answer, so this bridge answers none of
        // it and watches the module it was given.
        Assert.Equal(EquipmentState.Standby, machine.Productivity.State);
    }

    [Fact]
    public void Detaching_leaves_the_tool_where_the_bridge_last_put_it()
    {
        var machine = Build();

        Assert.True(machine.Performance.BeginTask(Tool, Recipe, PerformanceTaskType.Process).IsAccepted);
        Assert.True(machine.Bridge.IsAttached);

        machine.Bridge.Detach();

        Assert.False(machine.Bridge.IsAttached);
        Assert.True(machine.Performance.EndTask(Tool).IsAccepted);

        // A bridge that reset a shift's accounting on being detached would be a worse surprise
        // than one that did not.
        Assert.Equal(EquipmentState.Productive, machine.Productivity.State);
    }

    [Fact]
    public void Attaching_and_detaching_twice_does_nothing_the_second_time()
    {
        var machine = Build();

        machine.Bridge.Attach();
        Assert.True(machine.Bridge.IsAttached);

        machine.Bridge.Detach();
        machine.Bridge.Detach();
        Assert.False(machine.Bridge.IsAttached);

        Assert.True(machine.Performance.BeginTask(Tool, Recipe, PerformanceTaskType.Process).IsAccepted);
        Assert.Equal(EquipmentState.Standby, machine.Productivity.State);

        // And attaching again picks it back up, once, rather than twice.
        machine.Bridge.Attach();
        Assert.True(machine.Performance.EndTask(Tool).IsAccepted);
        Assert.Equal(EquipmentState.Standby, machine.Productivity.State);
    }

    // --------------------------------------------------------------- what it reports

    [Fact]
    public void An_unmapped_reason_is_reported_every_time_and_not_once()
    {
        var machine = Build();
        List<PerformanceProductivityMappingEventArgs> missing = [];
        machine.Bridge.MappingMissing += (_, e) => missing.Add(e);

        Assert.True(machine.Performance.BeginTask(Tool, "CLEAN", PerformanceTaskType.EquipmentMaintenance).IsAccepted);
        Assert.True(machine.Performance.EndTask(Tool).IsAccepted);
        Assert.True(machine.Performance.BeginTask(Tool, "CLEAN", PerformanceTaskType.EquipmentMaintenance).IsAccepted);

        // A fab whose mapping is half finished should watch this count grow, not get one warning
        // at start-up and a quietly wrong shift report afterwards.
        Assert.Equal(2, missing.Count);
        Assert.Equal(PerformanceTaskType.EquipmentMaintenance, missing[0].TaskType);
        Assert.Equal("CLEAN", missing[0].TaskName);
        Assert.Equal(PerformanceBlockedReason.NotBlocked, missing[0].BlockedReason);
        Assert.Equal(EquipmentState.UnscheduledDowntime, missing[0].Charged);
        Assert.Equal(Tool, missing[0].ModuleId);
        Assert.Equal(PerformanceState.Busy, missing[0].PerformanceState);
    }

    [Fact]
    public void An_unmapped_block_is_reported_with_what_the_machine_said_of_it()
    {
        var machine = Build();
        List<PerformanceProductivityMappingEventArgs> missing = [];
        machine.Bridge.MappingMissing += (_, e) => missing.Add(e);

        Assert.True(machine.Performance.Block(Tool, Interlock, "the door is open").IsAccepted);

        var one = Assert.Single(missing);

        Assert.Equal(Interlock, one.BlockedReason);
        Assert.Equal("the door is open", one.BlockedReasonText);
        Assert.Equal(PerformanceTaskType.NoTask, one.TaskType);
        Assert.Equal(string.Empty, one.TaskName);
        Assert.Equal("EQUIPMENT: SafetyThreshold (the door is open)", machine.Productivity.StateReason);
    }

    [Fact]
    public void Nothing_is_reported_when_everything_was_mapped()
    {
        var machine = Build(options => options.BlockedStates[Paused] = EquipmentState.Standby);
        var missing = 0;
        machine.Bridge.MappingMissing += (_, _) => missing++;

        Assert.True(machine.Performance.BeginTask(Tool, Recipe, PerformanceTaskType.Process).IsAccepted);
        Assert.True(machine.Performance.Block(Tool, Paused).IsAccepted);
        Assert.True(machine.Performance.Unblock(Tool).IsAccepted);
        Assert.True(machine.Performance.EndTask(Tool).IsAccepted);

        Assert.Equal(0, missing);
    }

    [Fact]
    public void Every_move_is_reported_with_what_came_of_it()
    {
        var machine = Build();
        List<string> applied = [];

        machine.Bridge.Applied += (_, e) => applied.Add(
            $"{e.PerformanceState}->{e.Result.State}{(e.Result.IsAccepted ? string.Empty : " (refused)")}");

        Assert.True(machine.Performance.BeginTask(Tool, Recipe, PerformanceTaskType.Process).IsAccepted);
        Assert.True(machine.Performance.EndTask(Tool).IsAccepted);

        Assert.Equal(["Busy->Productive", "Idle->Standby"], applied);
    }

    [Fact]
    public void A_tool_already_in_the_state_the_module_implies_is_reported_refused_and_is_not_a_failure()
    {
        var machine = Build();

        Assert.True(machine.Performance.BeginTask(Tool, Recipe, PerformanceTaskType.Process).IsAccepted);
        Assert.True(machine.Performance.EndTask(Tool).IsAccepted);

        Assert.Equal(EquipmentState.Standby, machine.Productivity.State);

        var result = machine.Bridge.Apply();

        Assert.False(result.IsAccepted);
        Assert.Equal(EquipmentState.Standby, result.State);
        Assert.Equal("the tool is already Standby.", result.Reason);
    }

    [Fact]
    public void A_finished_task_is_a_cycle_only_when_a_fab_says_so()
    {
        var counted = Build(options => options.CountsTasksAsCycles = true);
        var not = Build();

        foreach (var machine in new[] { counted, not })
        {
            Assert.True(machine.Performance.BeginTask(Tool, Recipe, PerformanceTaskType.Process).IsAccepted);
            Assert.True(machine.Performance.EndTask(Tool).IsAccepted);
            Assert.True(machine.Performance.BeginTask(Other, Recipe, PerformanceTaskType.Process).IsAccepted);
            Assert.True(machine.Performance.EndTask(Other).IsAccepted);
        }

        // One cycle, not two: the other module's task is not this tool's.
        Assert.Equal(1, counted.Productivity.Report().Cycles);
        Assert.Equal(0, not.Productivity.Report().Cycles);
    }

    [Fact]
    public void The_machine_own_words_reach_the_shift_report()
    {
        var machine = Build();

        Assert.True(machine.Performance.BeginTask(Tool, "CHAMBER-CLEAN", PerformanceTaskType.EquipmentMaintenance).IsAccepted);

        // E10 requires a reason for a downtime state, and the machine's own words are a better
        // answer than anything the bridge could invent.
        Assert.Equal("EQUIPMENT: CHAMBER-CLEAN (EquipmentMaintenance)", machine.Productivity.StateReason);
    }

    [Fact]
    public void With_the_words_turned_off_a_downtime_still_gets_the_reason_E10_demands()
    {
        var machine = Build(options => options.CarriesReasons = false);

        Assert.True(machine.Performance.BeginTask(Tool, "CHAMBER-CLEAN", PerformanceTaskType.EquipmentMaintenance).IsAccepted);

        // The half that matters: E10 refuses a downtime with no reason, so turning the machine's
        // words off must not make the move fail - it makes it worse, not broken.
        Assert.Equal(EquipmentState.UnscheduledDowntime, machine.Productivity.State);
        Assert.Equal("EQUIPMENT is Busy", machine.Productivity.StateReason);
    }

    // ------------------------------------------------------------------ a whole day

    [Fact]
    public void A_shift_driven_entirely_by_E116_adds_up_in_E10()
    {
        var machine = Build(options => options.BlockedStates[Paused] = EquipmentState.Standby);
        var missing = 0;
        machine.Bridge.MappingMissing += (_, _) => missing++;

        machine.Clock.Advance(TimeSpan.FromHours(2));
        Assert.True(machine.Performance.BeginTask(Tool, Recipe, PerformanceTaskType.Process).IsAccepted);
        machine.Clock.Advance(TimeSpan.FromHours(6));

        Assert.True(machine.Performance.Block(Tool, Paused).IsAccepted);
        machine.Clock.Advance(TimeSpan.FromHours(1));

        // One reason nobody mapped, and an hour of it.
        Assert.True(machine.Performance.Block(Tool, Interlock).IsAccepted);
        machine.Clock.Advance(TimeSpan.FromHours(1));

        Assert.True(machine.Performance.Unblock(Tool).IsAccepted);
        machine.Clock.Advance(TimeSpan.FromHours(2));

        Assert.True(machine.Performance.EndTask(Tool).IsAccepted);
        machine.Clock.Advance(TimeSpan.FromHours(12));

        var report = machine.Productivity.Report();

        Assert.Equal(TimeSpan.FromHours(24), report.Total);
        Assert.Equal(TimeSpan.FromHours(8), report.Productive);
        Assert.Equal(TimeSpan.FromHours(15), report.Standby);
        Assert.Equal(TimeSpan.FromHours(1), report.UnscheduledDowntime);
        Assert.Equal(TimeSpan.Zero, report.ScheduledDowntime);
        Assert.Equal(TimeSpan.Zero, report.NonScheduled);

        // Nobody touched the E10 tracker: a day's availability measured rather than typed in.
        Assert.Equal(23d / 24d, report.Availability, 10);
        Assert.Equal(1d / 3d, report.OperationalUtilisation, 10);

        // And the interlock became a failure and a finished repair, because E116 came out of it
        // into a state the tool could work in.
        Assert.Equal(1, report.Failures);
        Assert.Equal(1, report.Repairs);
        Assert.Equal(TimeSpan.FromHours(1), report.MeanTimeToRepair);
        Assert.Equal(1, missing);
    }

    [Fact]
    public void Mapping_the_interlock_moves_that_hour_out_of_downtime()
    {
        var machine = Build(options =>
        {
            options.BlockedStates[Paused] = EquipmentState.Standby;

            // The same day as above, with the fab having said what an interlock is: a door left
            // open by an operator is nobody's idea of the tool being broken.
            options.BlockedStates[Interlock] = EquipmentState.Standby;
        });

        var missing = 0;
        machine.Bridge.MappingMissing += (_, _) => missing++;

        Assert.True(machine.Performance.BeginTask(Tool, Recipe, PerformanceTaskType.Process).IsAccepted);
        machine.Clock.Advance(TimeSpan.FromHours(8));
        Assert.True(machine.Performance.Block(Tool, Interlock).IsAccepted);
        machine.Clock.Advance(TimeSpan.FromHours(16));

        var report = machine.Productivity.Report();

        Assert.Equal(0, missing);
        Assert.Equal(TimeSpan.Zero, report.UnscheduledDowntime);
        Assert.Equal(0, report.Failures);
        Assert.Equal(1d, report.Availability);
    }

    [Fact]
    public void Null_arguments_throw()
    {
        var clock = new FakeTimeProvider(Start);
        var performance = new PerformanceTracker(clock);
        var productivity = new ProductivityTracker(clock);

        Assert.Throws<ArgumentNullException>(() =>
            new PerformanceProductivityBridge(null!, productivity, Tool));
        Assert.Throws<ArgumentNullException>(() =>
            new PerformanceProductivityBridge(performance, null!, Tool));
        Assert.Throws<ArgumentNullException>(() =>
            new PerformanceProductivityBridge(performance, productivity, null!));

        // Empty is the interesting one: there is no module called "", so a bridge built with it
        // would follow nothing for ever and report that it was fine.
        Assert.Throws<ArgumentException>(() =>
            new PerformanceProductivityBridge(performance, productivity, string.Empty));
    }
}
