// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.PerformanceTracking;
using Barbatos.SecsGem.Productivity;

namespace Barbatos.SecsGem.PerformanceFlow;

/// <summary>
/// One module's E116 state driving the tool's E10 accounting.
/// </summary>
/// <remarks>
/// <para>
/// E116 says what a chamber is doing this minute and E10 says what the tool was for the shift, and
/// nothing in either standard carries the first into the second. Without this a fab runs the two
/// side by side and types the second one in by hand off the first - which is where a day's
/// availability stops being a measurement.
/// </para>
/// <para>
/// <strong>Three things only a fab can say, and the bridge asks for all three.</strong> Which
/// module <em>is</em> the tool, which is this class's one required argument because E116 tracks
/// many modules and E10 measures one piece of equipment. What the machine's tasks and blocked
/// reasons mean, which is <see cref="PerformanceProductivityOptions"/>. And whether the tool is
/// scheduled at all, which is not about the tool.
/// </para>
/// <para>
/// What it does <em>not</em> ask for is the part the machine already knows: <strong>E116 records what
/// kind of task it is</strong>. A module busy with a <see cref="PerformanceTaskType.Process"/> task is
/// adding value, which is what E10 calls productive. The states alone could never have said that; the
/// task behind the state can.
/// </para>
/// <para>
/// <strong>Lock order: performance first, productivity last, always.</strong> E116 raises its
/// events inside its own lock, so an attached bridge runs there and then takes E10's. Nothing in
/// this stack goes the other way and nothing may start - the same rule the two material joins
/// follow, for the same reason.
/// </para>
/// </remarks>
public sealed class PerformanceProductivityBridge
{
    private readonly PerformanceTracker _performance;
    private readonly ProductivityTracker _productivity;
#if NET9_0_OR_GREATER
    private readonly Lock _gate = new();
#else
    private readonly object _gate = new();
#endif
    private EventHandler<PerformanceStateChangedEventArgs>? _stateHandler;
    private EventHandler<PerformanceTaskEndedEventArgs>? _taskHandler;

    /// <summary>Joins one E116 module to an E10 tool.</summary>
    /// <param name="performance">E116's modules.</param>
    /// <param name="productivity">E10's accounting for the tool.</param>
    /// <param name="moduleId">
    /// Which module <em>is</em> the tool. Required, and there is no default that could be right:
    /// E116 tracks many modules and E10 measures one machine. A machine that declares itself as a
    /// module of type <see cref="PerformanceElementType.Equipment"/> - as the samples here do - names
    /// that one.
    /// </param>
    /// <param name="options">The conventions. <see langword="null"/> takes the defaults.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="moduleId"/> is empty.</exception>
    public PerformanceProductivityBridge(
        PerformanceTracker performance,
        ProductivityTracker productivity,
        string moduleId,
        PerformanceProductivityOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(performance);
        ArgumentNullException.ThrowIfNull(productivity);
        ArgumentException.ThrowIfNullOrEmpty(moduleId);

        _performance = performance;
        _productivity = productivity;
        ModuleId = moduleId;
        Options = options ?? new PerformanceProductivityOptions();
    }

    /// <summary>Raised after the bridge has moved the tool, or tried to.</summary>
    /// <remarks>Raised inside the performance tracker's lock while attached. Queue the work.</remarks>
    public event EventHandler<PerformanceProductivityAppliedEventArgs>? Applied;

    /// <summary>Raised whenever nothing said what a task or a blocked reason means.</summary>
    /// <remarks>
    /// Every time, not once. A fab whose mapping is half finished should watch this count grow
    /// rather than get one warning at start-up and a quietly wrong shift report afterwards.
    /// </remarks>
    public event EventHandler<PerformanceProductivityMappingEventArgs>? MappingMissing;

    /// <summary>Gets the module this bridge watches.</summary>
    public string ModuleId { get; }

    /// <summary>Gets the conventions this bridge follows.</summary>
    public PerformanceProductivityOptions Options { get; }

    /// <summary>Gets a value indicating whether this bridge is listening to the performance tracker.</summary>
    public bool IsAttached => _stateHandler is not null;

    /// <summary>Listens to the module, so the tool's E10 state follows it by itself.</summary>
    /// <remarks>
    /// <para>
    /// Attaching twice does nothing the second time. It listens for the module's transitions - including the
    /// two that leave E116's state as it was, because a new task or a new reason can be a different E10
    /// state - and, when <see cref="PerformanceProductivityOptions.CountsTasksAsCycles"/> is on, for a task
    /// ending.
    /// </para>
    /// <para>
    /// Attaching does not bring the tool in line with where the module already is; call
    /// <see cref="Apply"/> for that, which is what the registration does.
    /// </para>
    /// </remarks>
    public void Attach()
    {
        lock (_gate)
        {
            if (_stateHandler is not null)
            {
                return;
            }

            _stateHandler = OnStateChanged;
            _taskHandler = OnTaskEnded;

            _performance.StateChanged += _stateHandler;
            _performance.TaskEnded += _taskHandler;
        }
    }

    /// <summary>Stops listening.</summary>
    /// <remarks>
    /// The tool stays where the bridge last put it. A bridge that reset a shift's accounting on
    /// being detached would be a worse surprise than one that did not - the same rule the material
    /// joins follow.
    /// </remarks>
    public void Detach()
    {
        lock (_gate)
        {
            if (_stateHandler is null)
            {
                return;
            }

            _performance.StateChanged -= _stateHandler;
            _performance.TaskEnded -= _taskHandler;

            _stateHandler = null;
            _taskHandler = null;
        }
    }

    /// <summary>Brings the tool's E10 state in line with where the module is now.</summary>
    /// <returns>What came of it, including the state it mapped to when the move was refused.</returns>
    /// <remarks>
    /// For start-up, and for a bridge driven by hand rather than attached. A tool already in the
    /// state the module implies comes back refused, with E10's own words for why - which is not a
    /// failure and <see cref="PerformanceProductivityResult.State"/> says what it is.
    /// </remarks>
    public PerformanceProductivityResult Apply()
    {
        if (_performance.FindModule(ModuleId) is not { } module)
        {
            return new PerformanceProductivityResult
            {
                IsAccepted = false,
                Reason = $"there is no module '{ModuleId}' to follow.",
                State = _productivity.State,
            };
        }

        return Follow(module);
    }

    /// <summary>Works out what an E116 state means in E10's terms, without moving anything.</summary>
    /// <param name="state">What the module is doing.</param>
    /// <param name="taskType">Its task's type, when it has one.</param>
    /// <param name="blockedReason">What is in its way, when something is.</param>
    /// <param name="taskName">Its task's name.</param>
    /// <param name="blockedReasonText">What the machine says about what is in its way.</param>
    /// <returns>The E10 state, and whether it came from the options or a fallback.</returns>
    /// <remarks>
    /// Public because it is the whole of the decision, and a fab checking that its mapping says
    /// what it thinks should not have to drive a clock to find out.
    /// </remarks>
    public (EquipmentState State, bool FromFallback) Map(
        PerformanceState state,
        PerformanceTaskType taskType = PerformanceTaskType.NoTask,
        PerformanceBlockedReason blockedReason = PerformanceBlockedReason.NotBlocked,
        string taskName = "",
        string blockedReasonText = "")
    {
        switch (state)
        {
            case PerformanceState.Busy:
            {
                if (Options.TaskStateOf?.Invoke(taskType, taskName) is { } said)
                {
                    return (said, false);
                }

                return Options.TaskStates.TryGetValue(taskType, out var mapped)
                    ? (mapped, false)
                    : (Options.UnmappedTaskState, true);
            }

            case PerformanceState.Blocked:
            {
                if (Options.BlockedStateOf?.Invoke(blockedReason, blockedReasonText) is { } said)
                {
                    return (said, false);
                }

                return Options.BlockedStates.TryGetValue(blockedReason, out var mapped)
                    ? (mapped, false)
                    : (Options.UnmappedBlockedState, true);
            }

            default:
            {
                // The one decision that is not about the tool at all: an idle module is on standby
                // if the factory wanted the tool and non-scheduled if it did not.
                return (Options.IsScheduled() ? EquipmentState.Standby : EquipmentState.NonScheduled, false);
            }
        }
    }

    private void OnStateChanged(object? sender, PerformanceStateChangedEventArgs e)
    {
        if (string.Equals(e.Module.ModuleId, ModuleId, StringComparison.Ordinal))
        {
            Follow(e.Module);
        }
    }

    private void OnTaskEnded(object? sender, PerformanceTaskEndedEventArgs e)
    {
        if (!Options.CountsTasksAsCycles
            || !string.Equals(e.Module.ModuleId, ModuleId, StringComparison.Ordinal))
        {
            return;
        }

        _productivity.RecordCycles();
    }

    private PerformanceProductivityResult Follow(PerformanceModule module)
    {
        var state = module.State;
        var task = module.CurrentTask;
        var blocked = module.BlockedReason;
        var (mapped, fromFallback) = Map(
            state,
            task?.TaskType ?? PerformanceTaskType.NoTask,
            blocked?.Code ?? PerformanceBlockedReason.NotBlocked,
            task?.Name ?? string.Empty,
            blocked?.Text ?? string.Empty);

        if (fromFallback)
        {
            MappingMissing?.Invoke(this, new PerformanceProductivityMappingEventArgs
            {
                ModuleId = ModuleId,
                PerformanceState = state,
                TaskType = task?.TaskType ?? PerformanceTaskType.NoTask,
                TaskName = task?.Name ?? string.Empty,
                BlockedReason = blocked?.Code ?? PerformanceBlockedReason.NotBlocked,
                BlockedReasonText = blocked?.Text ?? string.Empty,
                Charged = mapped,
            });
        }

        var moved = _productivity.MoveTo(mapped, Reason(state, mapped, task, blocked));

        var result = new PerformanceProductivityResult
        {
            IsAccepted = moved.IsAccepted,
            Reason = moved.Reason,
            State = mapped,
            FromFallback = fromFallback,
        };

        Applied?.Invoke(this, new PerformanceProductivityAppliedEventArgs
        {
            ModuleId = ModuleId,
            PerformanceState = state,
            Result = result,
        });

        return result;
    }

    /// <summary>
    /// The words E10 shows for a state the bridge chose.
    /// </summary>
    /// <remarks>
    /// E10 requires a reason for its two downtime states, so this cannot return nothing for them.
    /// With <see cref="PerformanceProductivityOptions.CarriesReasons"/> on it is the machine's own
    /// words - a blocked reason, a task name - because that is what somebody reading a
    /// downtime wants. With it off the bridge says only where the figure came from, which is worse
    /// but still answers E10.
    /// </remarks>
    private string Reason(
        PerformanceState state,
        EquipmentState mapped,
        PerformanceTask? task,
        BlockedReason? blocked)
    {
        if (!Options.CarriesReasons)
        {
            return mapped is EquipmentState.UnscheduledDowntime or EquipmentState.ScheduledDowntime
                ? $"{ModuleId} is {state}"
                : string.Empty;
        }

        return state switch
        {
            PerformanceState.Blocked when blocked is not null => $"{ModuleId}: {blocked.Code}"
                + (blocked.Text.Length > 0 ? $" ({blocked.Text})" : string.Empty),
            PerformanceState.Busy when task is not null => $"{ModuleId}: {task.Name} ({task.TaskType})",
            _ => mapped is EquipmentState.UnscheduledDowntime or EquipmentState.ScheduledDowntime
                ? $"{ModuleId} is {state}"
                : string.Empty,
        };
    }
}
