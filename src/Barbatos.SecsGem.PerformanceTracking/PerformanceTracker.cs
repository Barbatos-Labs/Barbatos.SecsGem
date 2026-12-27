// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.PerformanceTracking;

/// <summary>
/// The modules a machine accounts for, E116's rules about what each may do next, and where its
/// time went.
/// </summary>
/// <remarks>
/// <para>
/// The whole package, and it has no connection, no transport and no messages - because E116 has
/// none either. A module reaches a host as an object with attributes on stream 14 and as whatever
/// collection events the equipment defines; what this class does is keep the states true and the
/// clock honest while that happens.
/// </para>
/// <para>
/// <strong>The rules.</strong> Every arc is one of E116's nine - see <see cref="PerformanceTransition"/> -
/// and what is refused is what none of them is. A blocked module cannot begin a task: it must be
/// unblocked first. A task can only be ended by a module that has one - which includes a blocked
/// module, because a job cancelled while a chamber is stuck is a thing that happens, and ending it
/// does not unstick the chamber. Blocking needs a reason; blocking an already-blocked module for the
/// same reason in the same words is refused, and for another it is a transition that stays where it
/// is. Unblocking returns a module to <see cref="PerformanceState.Busy"/> when a task survived and to
/// <see cref="PerformanceState.Idle"/> when none did, which is derived rather than asked for - the
/// same choice the E90 package made for a substrate's transport state. Each of those is a test that
/// names the rule and shows the refusal.
/// </para>
/// <para>
/// <strong>Durations come from the monotonic timestamp, timestamps from the wall clock.</strong>
/// Both are the same <see cref="TimeProvider"/>, so a test drives them together, but they are read
/// differently on purpose: <see cref="PerformanceModule.StateSince"/> is a time of day because a
/// host asked what time it was, while every figure in <see cref="PerformanceStatistics"/> is
/// measured with <see cref="TimeProvider.GetElapsedTime(long, long)"/>. An operator correcting the
/// machine's clock by ten minutes must not be able to make a chamber's utilisation exceed one, or
/// go negative.
/// </para>
/// <para>
/// Thread safety: one lock around every transition. The events are raised inside it, after the
/// state has moved, so a handler must queue rather than call back in.
/// </para>
/// </remarks>
public sealed class PerformanceTracker
{
    /// <summary>The longest name a module can have, and the longest a factory can give it.</summary>
    /// <remarks>
    /// The names this package looks a module up by, so they are held to what the attributes carry. A
    /// task's name and a reason's text may be longer: refusing to record that a chamber is blocked
    /// because the sentence was long would lose the fact for the sake of the words.
    /// </remarks>
    public const int MaximumNameLength = 80;

    private readonly Dictionary<string, PerformanceModule> _modules = new(StringComparer.Ordinal);
    private readonly TimeProvider _clock;
#if NET9_0_OR_GREATER
    private readonly Lock _gate = new();
#else
    private readonly object _gate = new();
#endif

    /// <summary>Tracks a machine's modules.</summary>
    /// <param name="clock">
    /// The clock, which is every duration this package reports.
    /// <see langword="null"/> means <see cref="TimeProvider.System"/>.
    /// </param>
    /// <remarks>
    /// The one constructor parameter, and it is not optional in spirit: a package whose whole
    /// output is durations has to be testable without waiting, so a test passes
    /// <c>FakeTimeProvider</c> and advances it.
    /// </remarks>
    public PerformanceTracker(TimeProvider? clock = null) => _clock = clock ?? TimeProvider.System;

    /// <summary>Gets or sets the form <see cref="PerformanceObjectProvider"/> gives <c>EPTTransitionTimestamp</c>.</summary>
    /// <remarks>
    /// Here because an application has the tracker, and the provider is the container's. Keithley's manual
    /// has GEM's <c>TimeFormat</c> constant decide it. This package does not know that constant: an
    /// application that has it sets both.
    /// </remarks>
    public SecsTimeFormat TimeFormat { get; set; } = SecsTimeFormat.Characters16;

    /// <summary>Raised after a module makes one of E116's nine transitions.</summary>
    /// <remarks>
    /// <para>
    /// Including the first, from <see cref="AddModule"/>, and the two that leave the state as it was: a
    /// busy module that begins its next task, and a blocked one that is blocked for another reason.
    /// </para>
    /// <para>Raised inside the tracker's lock. Queue the work; do not call back in.</para>
    /// </remarks>
    public event EventHandler<PerformanceStateChangedEventArgs>? StateChanged;

    /// <summary>Raised after a task ends, finished or abandoned, with what it cost.</summary>
    /// <remarks>
    /// Raised after <see cref="StateChanged"/> when the ending moved the module, because the state
    /// is the fact and the accounting is the consequence. A task ended on a module that stays
    /// blocked raises this one alone.
    /// </remarks>
    public event EventHandler<PerformanceTaskEndedEventArgs>? TaskEnded;

    /// <summary>Gets the modules being accounted for.</summary>
    public IReadOnlyCollection<PerformanceModule> Modules
    {
        get
        {
            lock (_gate)
            {
                return [.. _modules.Values];
            }
        }
    }

    /// <summary>Declares a part of the machine whose time is to be accounted for.</summary>
    /// <param name="moduleId">What to call it.</param>
    /// <param name="options">What it is, and how its transitions are reported. <see langword="null"/> is a production module.</param>
    /// <returns>The module.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="moduleId"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// A name is empty or longer than <see cref="MaximumNameLength"/>, another module has the element name,
    /// or an option holds a code E116 does not have.
    /// </exception>
    /// <remarks>
    /// <para>
    /// Modules are hardware, so they are declared rather than created by a message. Declaring one
    /// twice returns the same module and resets nothing - a second <c>AddModule</c> in a start-up
    /// path must not silently throw away a shift's accounting - and the second call's options are not
    /// looked at.
    /// </para>
    /// <para>
    /// This is the first of the nine transitions, <see cref="PerformanceTransition.PowerUp"/>, and it is
    /// raised like the others. A handler attached after the modules were declared does not see it.
    /// </para>
    /// </remarks>
    public PerformanceModule AddModule(string moduleId, PerformanceModuleOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(moduleId);

        lock (_gate)
        {
            if (_modules.TryGetValue(moduleId, out var existing))
            {
                return existing;
            }

            if (moduleId.Length is 0 or > MaximumNameLength)
            {
                throw new ArgumentException(
                    $"a module's name is between 1 and {MaximumNameLength} characters, and this has {moduleId.Length}.",
                    nameof(moduleId));
            }

            options ??= new PerformanceModuleOptions();

            if (!Enum.IsDefined(options.ElementType) || !options.DisabledTransitions.All(Enum.IsDefined))
            {
                throw new ArgumentException($"module '{moduleId}' is declared with a code E116 does not have.", nameof(options));
            }

            if (Unnameable(moduleId, options.ElementName ?? moduleId) is { } reason)
            {
                throw new ArgumentException(reason, nameof(options));
            }

            var module = new PerformanceModule(moduleId, options, _clock.GetUtcNow(), _clock.GetTimestamp());
            _modules[moduleId] = module;

            RaiseStateChanged(module);

            return module;
        }
    }

    /// <summary>Gives a module the name the factory uses.</summary>
    /// <param name="moduleId">Which module.</param>
    /// <param name="elementName">What to call it. Empty for no name.</param>
    /// <returns>Whether it was allowed, and why not.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// What a host does by setting <c>EPTElementName</c>. A label: every call here still wants
    /// <see cref="PerformanceModule.ModuleId"/>. Refused when it is too long or another module has it,
    /// because a name two modules share tells a report nothing.
    /// </remarks>
    public PerformanceResult Rename(string moduleId, string elementName)
    {
        ArgumentNullException.ThrowIfNull(moduleId);
        ArgumentNullException.ThrowIfNull(elementName);

        lock (_gate)
        {
            if (!_modules.TryGetValue(moduleId, out var module))
            {
                return Missing(moduleId);
            }

            if (Unnameable(moduleId, elementName) is { } reason)
            {
                return PerformanceResult.Refused(reason);
            }

            module.ElementName = elementName;
            module.IsRenamed = true;

            return PerformanceResult.Ok;
        }
    }

    /// <summary>What the machine as a whole is doing, worked out from its modules.</summary>
    /// <param name="includeLoadPorts">Whether load ports count.</param>
    /// <returns>The state, or <see langword="null"/> when there is no module to work it out from.</returns>
    /// <remarks>
    /// <para>
    /// <see cref="PerformanceState.Busy"/> when any module is busy with a task that is not
    /// <see cref="PerformanceTaskType.Waiting"/>; otherwise <see cref="PerformanceState.Blocked"/> when any
    /// is blocked; otherwise <see cref="PerformanceState.Idle"/>. That is how a published introduction to
    /// E116 puts it. A module of type <see cref="PerformanceElementType.Equipment"/> is what this is the
    /// answer for, so it is not part of the question.
    /// </para>
    /// <para>
    /// It moves nothing. An application that declares the machine as a module drives that module, and
    /// this is what to drive it by.
    /// </para>
    /// <para>
    /// Whether load ports count is not settled by what this library could read: the same manual says a
    /// load port acts like any other module here, and in another place that it does not affect the
    /// equipment. They count unless you say otherwise.
    /// </para>
    /// </remarks>
    public PerformanceState? CombinedState(bool includeLoadPorts = true)
    {
        lock (_gate)
        {
            PerformanceState? combined = null;

            foreach (var module in _modules.Values)
            {
                if (module.ElementType is PerformanceElementType.Equipment
                    || (module.ElementType is PerformanceElementType.LoadPortModule && !includeLoadPorts))
                {
                    continue;
                }

                if (module.State is PerformanceState.Busy && module.CurrentTask?.TaskType is not PerformanceTaskType.Waiting)
                {
                    return PerformanceState.Busy;
                }

                if (module.State is PerformanceState.Blocked)
                {
                    combined = PerformanceState.Blocked;
                }

                combined ??= PerformanceState.Idle;
            }

            return combined;
        }
    }

    // --------------------------------------------------------- outliving the process

    /// <summary>Writes down everything this tracker holds.</summary>
    /// <returns>A faithful record of every module's ledger and of what each was doing.</returns>
    /// <remarks>
    /// <para>
    /// Taken under the tracker's lock, and stamped, because the stamp is what makes the outage
    /// measurable on the way back in.
    /// </para>
    /// <para>
    /// The stretch each module is in the middle of is folded into its total first, the same way
    /// <see cref="Statistics"/> reports it - so a snapshot is a whole ledger rather than one
    /// missing everything since the last transition. A module that has been idle all shift has a
    /// zero idle total and a very long open stretch, and a capture that read only the total would
    /// have thrown the shift away.
    /// </para>
    /// </remarks>
    public PerformanceTrackerSnapshot Capture()
    {
        lock (_gate)
        {
            var stamp = _clock.GetTimestamp();

            return new PerformanceTrackerSnapshot
            {
                CapturedAt = _clock.GetUtcNow(),
                Modules = [.. _modules.Values
                    .OrderBy(module => module.ModuleId, StringComparer.Ordinal)
                    .Select(module =>
                    {
                        var elapsed = _clock.GetElapsedTime(module.StateStamp, stamp);

                        return new PerformanceModuleSnapshot
                        {
                            ModuleId = module.ModuleId,
                            ElementName = module.IsRenamed ? module.ElementName : null,
                            State = module.State,
                            PreviousState = module.PreviousState,
                            StateSince = module.StateSince,
                            AccountingSince = module.AccountingSince,
                            TaskName = module.CurrentTask?.Name ?? string.Empty,
                            TaskType = module.CurrentTask?.TaskType ?? PerformanceTaskType.NoTask,
                            BlockedReasonCode = module.BlockedReason?.Code ?? PerformanceBlockedReason.NotBlocked,
                            BlockedReasonText = module.BlockedReason?.Text ?? string.Empty,
                            IdleTotal = module.IdleTotal + Only(module, PerformanceState.Idle, elapsed),
                            BusyTotal = module.BusyTotal + Only(module, PerformanceState.Busy, elapsed),
                            BlockedTotal = module.BlockedTotal + Only(module, PerformanceState.Blocked, elapsed),
                            TasksCompleted = module.TasksCompleted,
                            TasksAbandoned = module.TasksAbandoned,
                        };
                    })],
            };
        }
    }

    /// <summary>Reads a snapshot back into a tracker whose modules have accounted for nothing yet.</summary>
    /// <param name="snapshot">What <see cref="Capture"/> wrote.</param>
    /// <returns>What came back, what was not claimed again, and how long nothing was accounted for.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// <strong>The ledger comes back and the claim does not.</strong> The three accumulated times
    /// and the two task counts are a record of what happened, so a restart keeps them - a shift
    /// report that lost the morning because the machine was upgraded at lunch would be worse than
    /// useless. What a module was <em>doing</em> is a statement about now, and after a restart it
    /// is doing nothing: every module is as <see cref="AddModule"/> left it,
    /// <see cref="PerformanceState.Idle"/> and come from <see cref="PerformanceState.NoState"/>, with no
    /// task before this one and no blocked reason.
    /// </para>
    /// <para>
    /// <strong>A name the factory gave a module comes back</strong>, because a host said it and will not
    /// say it again. If the machine has since been declared with a module that has that name, the
    /// declaration stands and <see cref="PerformanceRestoreReport.Adjusted"/> says so.
    /// </para>
    /// <para>
    /// <strong>A task that was running was abandoned, and the count says so.</strong> That is what
    /// <see cref="PerformanceStatistics.TasksAbandoned"/> is for, and a restart is the plainest
    /// case of it there is: the recipe did not finish, and nobody is going to call
    /// <see cref="EndTask"/> for it. Leaving the count alone would make a machine that reboots
    /// mid-recipe look like one that never fails to finish.
    /// </para>
    /// <para>
    /// <strong>The time the machine was off is charged to nothing</strong> and handed back as
    /// <see cref="PerformanceRestoreReport.Unaccounted"/>. E116 has three states and none of them
    /// means switched off, so there is nowhere honest to put it; see that property for what
    /// follows from that, and for why
    /// <c>Barbatos.SecsGem.Productivity</c> answers the same question differently.
    /// </para>
    /// <para>
    /// <strong>A snapshot does not invent hardware.</strong> Modules are declared with
    /// <see cref="AddModule"/>, from configuration, so a module in the snapshot this tracker does
    /// not have is reported and skipped - the same rule E87's load ports keep.
    /// </para>
    /// <para>
    /// Refused outright for a tracker with a module that has already moved, because adding one ledger to
    /// another would double a shift, and because a door found open since the machine came up is not the
    /// snapshot's to close. Nothing is raised while restoring.
    /// </para>
    /// </remarks>
    public PerformanceRestoreReport Restore(PerformanceTrackerSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        lock (_gate)
        {
            foreach (var module in _modules.Values)
            {
                if (module.Transition is not PerformanceTransition.PowerUp)
                {
                    return PerformanceRestoreReport.Denied(
                        $"module '{module.ModuleId}' has already accounted for something; a snapshot is read "
                        + "into a tracker that has not, because two ledgers added together are one wrong one.");
                }
            }

            var now = _clock.GetUtcNow();
            var stamp = _clock.GetTimestamp();
            List<string> restored = [];
            Dictionary<string, string> adjusted = new(StringComparer.Ordinal);

            void Adjust(string moduleId, string reason)
                => adjusted[moduleId] = adjusted.TryGetValue(moduleId, out var earlier) ? $"{earlier} {reason}" : reason;

            // Every restored name is let go before the first is given, so two modules a factory named after
            // each other get their names back whichever comes first.
            Dictionary<string, string> declared = new(StringComparer.Ordinal);

            foreach (var saved in snapshot.Modules)
            {
                if (saved.ElementName is not null && _modules.TryGetValue(saved.ModuleId, out var renamed))
                {
                    declared[saved.ModuleId] = renamed.ElementName;
                    renamed.ElementName = string.Empty;
                }
            }

            foreach (var saved in snapshot.Modules)
            {
                if (!_modules.TryGetValue(saved.ModuleId, out var module))
                {
                    adjusted[saved.ModuleId] =
                        "the snapshot has this module and this tracker does not; modules are declared from "
                        + "configuration, so it was skipped rather than invented.";
                    continue;
                }

                module.IdleTotal = saved.IdleTotal;
                module.BusyTotal = saved.BusyTotal;
                module.BlockedTotal = saved.BlockedTotal;
                module.TasksCompleted = saved.TasksCompleted;
                module.TasksAbandoned = saved.TasksAbandoned
                    + (saved.TaskName.Length > 0 ? 1 : 0);
                module.AccountingSince = saved.AccountingSince;
                module.StateStamp = stamp;

                if (saved.ElementName is { } elementName)
                {
                    if (Unnameable(saved.ModuleId, elementName) is { } reason)
                    {
                        var kept = declared[saved.ModuleId];

                        module.ElementName = Unnameable(saved.ModuleId, kept) is null ? kept : string.Empty;
                        Adjust(saved.ModuleId, $"{reason} It is called '{module.ElementName}'.");
                    }
                    else
                    {
                        module.ElementName = elementName;
                        module.IsRenamed = true;
                    }
                }

                if (saved.TaskName.Length > 0)
                {
                    Adjust(
                        saved.ModuleId,
                        $"was {saved.State} running '{saved.TaskName}'; the task was abandoned by the restart "
                        + $"and counted as such, and the module comes back {PerformanceState.Idle}.");
                }
                else if (saved.State is not PerformanceState.Idle)
                {
                    Adjust(
                        saved.ModuleId,
                        $"was {saved.State}"
                        + (saved.BlockedReasonCode is PerformanceBlockedReason.NotBlocked ? string.Empty : $" ({saved.BlockedReasonCode})")
                        + $"; a restarted module is {PerformanceState.Idle} until something tells it otherwise.");
                }

                restored.Add(saved.ModuleId);
            }

            return new PerformanceRestoreReport
            {
                IsAccepted = true,
                Restored = restored,
                Adjusted = adjusted,
                Unaccounted = snapshot.CapturedAt == default || now <= snapshot.CapturedAt
                    ? TimeSpan.Zero
                    : now - snapshot.CapturedAt,
            };
        }
    }

    /// <summary>Finds a module.</summary>
    /// <param name="moduleId">Which one.</param>
    /// <returns>The module, or <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="moduleId"/> is <see langword="null"/>.</exception>
    public PerformanceModule? FindModule(string moduleId)
    {
        ArgumentNullException.ThrowIfNull(moduleId);

        lock (_gate)
        {
            return _modules.GetValueOrDefault(moduleId);
        }
    }

    /// <summary>A module starts working on something.</summary>
    /// <param name="moduleId">Which module.</param>
    /// <param name="taskName">What the work is called.</param>
    /// <param name="taskType">What kind of work it is.</param>
    /// <returns>Whether it was allowed, and why not.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="moduleId"/> or <paramref name="taskName"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// <strong>On a busy module the task it has is finished and this one follows it</strong>, in one
    /// transition: <see cref="PerformanceTransition.BusyToBusy"/>. The first task's accounting comes out
    /// of <see cref="TaskEnded"/> as completed. A task that was given up part way is not finished, so say
    /// <see cref="GoIdle"/> first.
    /// </para>
    /// <para>
    /// Refused from <see cref="PerformanceState.Blocked"/>, because a blocked module is not available
    /// to be given work - that is what blocked means. Refused as well for
    /// <see cref="PerformanceTaskType.NoTask"/>, which is what a module without one reports.
    /// </para>
    /// </remarks>
    public PerformanceResult BeginTask(
        string moduleId,
        string taskName,
        PerformanceTaskType taskType = PerformanceTaskType.Unspecified)
    {
        ArgumentNullException.ThrowIfNull(moduleId);
        ArgumentNullException.ThrowIfNull(taskName);

        lock (_gate)
        {
            if (!_modules.TryGetValue(moduleId, out var module))
            {
                return Missing(moduleId);
            }

            if (taskName.Length == 0)
            {
                return PerformanceResult.Refused($"module '{moduleId}' cannot begin a task with no name.");
            }

            if (taskType is PerformanceTaskType.NoTask || !Enum.IsDefined(taskType))
            {
                return PerformanceResult.Refused($"module '{moduleId}' cannot begin a task of type {(int)taskType}.");
            }

            // Being blocked and having a reason are the same fact, so this is one check and not
            // two - the redundancy the E40 join taught us to look for.
            if (module.BlockedReason is { } blocking)
            {
                return PerformanceResult.Refused(
                    $"module '{moduleId}' is {PerformanceState.Blocked} ({Words(blocking)}); unblock it before it can begin a task.");
            }

            var now = _clock.GetUtcNow();
            var stamp = _clock.GetTimestamp();
            var finished = module.CurrentTask;

            Move(
                module,
                finished is null ? PerformanceTransition.IdleToBusy : PerformanceTransition.BusyToBusy,
                PerformanceState.Busy,
                now,
                stamp);

            if (finished is not null)
            {
                module.PreviousTask = finished;
                module.TasksCompleted++;
            }

            module.CurrentTask = new PerformanceTask(taskName, taskType, now, stamp);

            RaiseStateChanged(module);

            if (finished is not null)
            {
                RaiseTaskEnded(module, finished, stamp, completed: true);
            }

            return PerformanceResult.Ok;
        }
    }

    /// <summary>A module finishes what it was working on.</summary>
    /// <param name="moduleId">Which module.</param>
    /// <returns>Whether it was allowed, and why not.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="moduleId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// Allowed from <see cref="PerformanceState.Blocked"/> as well as from
    /// <see cref="PerformanceState.Busy"/>, and that is not a loosening: a job cancelled
    /// while the chamber is stuck has to be endable without first pretending the chamber came
    /// unstuck.
    /// </para>
    /// <para>
    /// <strong>Which is why a blocked module stays blocked.</strong> Ending a task says the work
    /// is over and says nothing about whatever is in the way - an interlock does not close because
    /// a host cancelled a job - so the module keeps its state and its reason, loses its task, and
    /// reaches <see cref="PerformanceState.Idle"/> through <see cref="Unblock"/> when the
    /// obstruction really does go. From <see cref="PerformanceState.Busy"/> it lands
    /// <see cref="PerformanceState.Idle"/> at once.
    /// </para>
    /// </remarks>
    public PerformanceResult EndTask(string moduleId)
    {
        ArgumentNullException.ThrowIfNull(moduleId);

        lock (_gate)
        {
            if (!_modules.TryGetValue(moduleId, out var module))
            {
                return Missing(moduleId);
            }

            if (module.CurrentTask is not { } task)
            {
                return PerformanceResult.Refused($"module '{moduleId}' is {module.State} and has no task to end.");
            }

            Finish(module, task, completed: true, landIdle: module.State is not PerformanceState.Blocked);

            return PerformanceResult.Ok;
        }
    }

    /// <summary>Something is in a module's way.</summary>
    /// <param name="moduleId">Which module.</param>
    /// <param name="reasonCode">What kind of obstruction.</param>
    /// <param name="reasonText">What to tell somebody about it: which interlock, which gas, which alarm.</param>
    /// <returns>Whether it was allowed, and why not.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// A task in hand survives, so the time spent stuck is charged to the task as well as to the
    /// module - see <see cref="PerformanceTaskEndedEventArgs.Blocked"/>.
    /// </para>
    /// <para>
    /// Blocking a module that is already blocked for the <em>same</em> reason in the same words is
    /// refused, because it would say nothing and a caller doing it twice has a bug. With another code or
    /// other words it is E116's ninth transition, <see cref="PerformanceTransition.BlockedToBlocked"/>:
    /// the module does not move, and the blocked time runs on across the change.
    /// </para>
    /// <para>
    /// Refused for <see cref="PerformanceBlockedReason.NotBlocked"/>. When the machine cannot tell what is
    /// wrong there is <see cref="PerformanceBlockedReason.Unknown"/>.
    /// </para>
    /// </remarks>
    public PerformanceResult Block(string moduleId, PerformanceBlockedReason reasonCode, string reasonText = "")
    {
        ArgumentNullException.ThrowIfNull(moduleId);
        ArgumentNullException.ThrowIfNull(reasonText);

        lock (_gate)
        {
            if (!_modules.TryGetValue(moduleId, out var module))
            {
                return Missing(moduleId);
            }

            if (reasonCode is PerformanceBlockedReason.NotBlocked || !Enum.IsDefined(reasonCode))
            {
                return PerformanceResult.Refused(
                    $"module '{moduleId}' cannot be {PerformanceState.Blocked} for reason {(int)reasonCode}.");
            }

            var now = _clock.GetUtcNow();

            if (module.BlockedReason is { } standing
                && standing.Code == reasonCode
                && string.Equals(standing.Text, reasonText, StringComparison.Ordinal))
            {
                return PerformanceResult.Refused(
                    $"module '{moduleId}' is already {PerformanceState.Blocked} ({Words(standing)}).");
            }

            Move(
                module,
                module.State switch
                {
                    PerformanceState.Idle => PerformanceTransition.IdleToBlocked,
                    PerformanceState.Busy => PerformanceTransition.BusyToBlocked,
                    _ => PerformanceTransition.BlockedToBlocked,
                },
                PerformanceState.Blocked,
                now,
                _clock.GetTimestamp());

            module.BlockedReason = new BlockedReason(reasonCode, reasonText, now);

            RaiseStateChanged(module);

            return PerformanceResult.Ok;
        }
    }

    /// <summary>Whatever was in the module's way is gone.</summary>
    /// <param name="moduleId">Which module.</param>
    /// <returns>Whether it was allowed, and why not.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="moduleId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Where the module goes is derived from whether it still has a task, rather than being an
    /// argument: a module blocked half way through a job resumes
    /// <see cref="PerformanceState.Busy"/> with it, and one with nothing in hand - because it was
    /// idle when it got blocked, or because its task was ended while it was - goes to
    /// <see cref="PerformanceState.Idle"/>. A caller that could choose could say the module
    /// resumed a task it does not have.
    /// </remarks>
    public PerformanceResult Unblock(string moduleId)
    {
        ArgumentNullException.ThrowIfNull(moduleId);

        lock (_gate)
        {
            if (!_modules.TryGetValue(moduleId, out var module))
            {
                return Missing(moduleId);
            }

            if (module.BlockedReason is null)
            {
                return PerformanceResult.Refused(
                    $"module '{moduleId}' is {module.State}, not {PerformanceState.Blocked}.");
            }

            Move(
                module,
                module.HasTask ? PerformanceTransition.BlockedToBusy : PerformanceTransition.BlockedToIdle,
                module.HasTask ? PerformanceState.Busy : PerformanceState.Idle,
                _clock.GetUtcNow(),
                _clock.GetTimestamp());

            module.BlockedReason = null;

            RaiseStateChanged(module);

            return PerformanceResult.Ok;
        }
    }

    /// <summary>A module has nothing to do.</summary>
    /// <param name="moduleId">Which module.</param>
    /// <returns>Whether it was allowed, and why not.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="moduleId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// An assertion about the end state rather than about the work, which is what separates it
    /// from <see cref="EndTask"/>: it always lands <see cref="PerformanceState.Idle"/>, it drops
    /// any blocked reason, and it is the only call that abandons a task - reported with
    /// <see cref="PerformanceTaskEndedEventArgs.Completed"/> false, which is how an aborted recipe
    /// is told from a finished one in the accounting. Refused when the module is already idle,
    /// because the alternative is a clock that restarts every time somebody asks a question.
    /// </remarks>
    public PerformanceResult GoIdle(string moduleId)
    {
        ArgumentNullException.ThrowIfNull(moduleId);

        lock (_gate)
        {
            if (!_modules.TryGetValue(moduleId, out var module))
            {
                return Missing(moduleId);
            }

            if (module.State is PerformanceState.Idle)
            {
                return PerformanceResult.Refused($"module '{moduleId}' is already {PerformanceState.Idle}.");
            }

            if (module.CurrentTask is { } task)
            {
                Finish(module, task, completed: false, landIdle: true);

                return PerformanceResult.Ok;
            }

            Move(module, PerformanceTransition.BlockedToIdle, PerformanceState.Idle, _clock.GetUtcNow(), _clock.GetTimestamp());

            module.BlockedReason = null;

            RaiseStateChanged(module);

            return PerformanceResult.Ok;
        }
    }

    /// <summary>Where a module's time has gone.</summary>
    /// <param name="moduleId">Which module.</param>
    /// <returns>A snapshot taken now, or <see langword="null"/> when there is no such module.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="moduleId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// The current state's elapsed time is counted in, so the three figures always add up to the
    /// window. Asking twice without the module moving gives two different answers, and both are
    /// right.
    /// </remarks>
    public PerformanceStatistics? Statistics(string moduleId)
    {
        ArgumentNullException.ThrowIfNull(moduleId);

        lock (_gate)
        {
            if (!_modules.TryGetValue(moduleId, out var module))
            {
                return null;
            }

            var elapsed = _clock.GetElapsedTime(module.StateStamp, _clock.GetTimestamp());

            return new PerformanceStatistics
            {
                ModuleId = module.ModuleId,
                State = module.State,
                Since = module.AccountingSince,
                TimeInState = elapsed,
                TimeIdle = module.IdleTotal + Only(module, PerformanceState.Idle, elapsed),
                TimeBusy = module.BusyTotal + Only(module, PerformanceState.Busy, elapsed),
                TimeBlocked = module.BlockedTotal + Only(module, PerformanceState.Blocked, elapsed),
                TasksCompleted = module.TasksCompleted,
                TasksAbandoned = module.TasksAbandoned,
            };
        }
    }

    /// <summary>Starts a module's accounting again from now.</summary>
    /// <param name="moduleId">Which module.</param>
    /// <returns>Whether there was such a module.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="moduleId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// For a shift boundary, or a report that covers a period. It changes nothing about what the
    /// module is doing: no state moves, no event is raised, and
    /// <see cref="PerformanceModule.StateSince"/> still says when the module really entered the
    /// state it is in. A task running across the reset keeps its own start, so the figures it
    /// reports when it ends can be longer than the window - which is the truth about that task.
    /// </remarks>
    public PerformanceResult ResetStatistics(string moduleId)
    {
        ArgumentNullException.ThrowIfNull(moduleId);

        lock (_gate)
        {
            if (!_modules.TryGetValue(moduleId, out var module))
            {
                return Missing(moduleId);
            }

            var stamp = _clock.GetTimestamp();

            // The task's share of a block is the task's and not the window's, so what has run up so far is
            // settled before the stamp it is measured from moves.
            if (module.State is PerformanceState.Blocked && module.CurrentTask is { } task)
            {
                task.BlockedTotal += _clock.GetElapsedTime(module.StateStamp, stamp);
            }

            module.IdleTotal = TimeSpan.Zero;
            module.BusyTotal = TimeSpan.Zero;
            module.BlockedTotal = TimeSpan.Zero;
            module.TasksCompleted = 0;
            module.TasksAbandoned = 0;
            module.AccountingSince = _clock.GetUtcNow();
            module.StateStamp = stamp;

            return PerformanceResult.Ok;
        }
    }

    /// <summary>Reads a module with nothing moving it meanwhile.</summary>
    /// <remarks>
    /// For the object provider: a state read before a transition and a reason read after it would tell a host
    /// about a module that never was.
    /// </remarks>
    internal T? Look<T>(string moduleId, Func<PerformanceModule, T> read)
        where T : class
    {
        lock (_gate)
        {
            return _modules.TryGetValue(moduleId, out var module) ? read(module) : null;
        }
    }

    /// <summary>Why a module cannot have a name, or <see langword="null"/> when it can.</summary>
    private string? Unnameable(string moduleId, string elementName)
    {
        if (elementName.Length > MaximumNameLength)
        {
            return $"module '{moduleId}' cannot have a name of {elementName.Length} characters; {MaximumNameLength} is the most.";
        }

        if (elementName.Length == 0)
        {
            return null;
        }

        foreach (var other in _modules.Values)
        {
            if (other.ModuleId != moduleId && string.Equals(other.ElementName, elementName, StringComparison.Ordinal))
            {
                return $"module '{moduleId}' cannot be called '{elementName}', which is what '{other.ModuleId}' is called.";
            }
        }

        return null;
    }

    private static string Words(BlockedReason reason)
        => reason.Text.Length > 0 ? $"{reason.Code}: {reason.Text}" : reason.Code.ToString();

    private static PerformanceResult Missing(string moduleId)
        => PerformanceResult.Refused($"there is no module '{moduleId}'.");

    private static TimeSpan Only(PerformanceModule module, PerformanceState state, TimeSpan elapsed)
        => module.State == state ? elapsed : TimeSpan.Zero;

    /// <summary>
    /// Ends a task and reports it, moving the module to idle only when it should.
    /// </summary>
    /// <remarks>
    /// Shared by <see cref="EndTask"/> and <see cref="GoIdle"/>, because the difference between
    /// them is where the module lands and one boolean on the event. When it does not land - a
    /// blocked module whose task was ended - the task's share of the blocked time is settled here
    /// instead, since after this there is no task for <see cref="Move"/> to charge, while the
    /// module's own blocked clock keeps running from the timestamp it already had.
    /// </remarks>
    private void Finish(PerformanceModule module, PerformanceTask task, bool completed, bool landIdle)
    {
        var now = _clock.GetUtcNow();
        var stamp = _clock.GetTimestamp();

        if (landIdle)
        {
            Move(
                module,
                module.State is PerformanceState.Blocked ? PerformanceTransition.BlockedToIdle : PerformanceTransition.BusyToIdle,
                PerformanceState.Idle,
                now,
                stamp);
            module.BlockedReason = null;
        }
        else
        {
            task.BlockedTotal += _clock.GetElapsedTime(module.StateStamp, stamp);
        }

        module.CurrentTask = null;
        module.PreviousTask = task;

        if (completed)
        {
            module.TasksCompleted++;
        }
        else
        {
            module.TasksAbandoned++;
        }

        if (landIdle)
        {
            RaiseStateChanged(module);
        }

        RaiseTaskEnded(module, task, stamp, completed);
    }

    private void RaiseTaskEnded(PerformanceModule module, PerformanceTask task, long stamp, bool completed)
        => TaskEnded?.Invoke(this, new PerformanceTaskEndedEventArgs
        {
            Module = module,
            Task = task,
            Elapsed = _clock.GetElapsedTime(task.StartStamp, stamp),
            Blocked = task.BlockedTotal,
            Completed = completed,
        });

    /// <summary>
    /// Charges the time since the last transition to the state being left, then moves.
    /// </summary>
    /// <remarks>
    /// The one place a bucket is added to, which is why the three of them cannot drift apart from
    /// the window. Time spent <see cref="PerformanceState.Blocked"/> while a task was in hand is
    /// charged twice over - once to the module and once to the task - and that is deliberate: they
    /// answer different questions.
    /// </remarks>
    private void Move(
        PerformanceModule module,
        PerformanceTransition transition,
        PerformanceState to,
        DateTimeOffset now,
        long stamp)
    {
        var previous = module.State;
        var elapsed = _clock.GetElapsedTime(module.StateStamp, stamp);

        switch (previous)
        {
            case PerformanceState.Idle:
                module.IdleTotal += elapsed;
                break;

            case PerformanceState.Busy:
                module.BusyTotal += elapsed;
                break;

            default:
                module.BlockedTotal += elapsed;

                if (module.CurrentTask is { } blocked)
                {
                    blocked.BlockedTotal += elapsed;
                }

                break;
        }

        module.PreviousState = previous;
        module.PreviousStateTime = _clock.GetElapsedTime(module.TransitionStamp, stamp);
        module.Transition = transition;
        module.State = to;
        module.StateSince = now;
        module.StateStamp = stamp;
        module.TransitionStamp = stamp;
    }

    private void RaiseStateChanged(PerformanceModule module)
        => StateChanged?.Invoke(this, new PerformanceStateChangedEventArgs
        {
            Module = module,
            Previous = module.PreviousState,
            Current = module.State,
            Transition = module.Transition,
            IsReported = !module.DisabledTransitions.Contains(module.Transition),
        });
}
