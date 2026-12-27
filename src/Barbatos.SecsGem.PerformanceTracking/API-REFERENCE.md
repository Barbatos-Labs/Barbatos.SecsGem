# Barbatos.SecsGem.PerformanceTracking - API reference

Namespace `Barbatos.SecsGem.PerformanceTracking`. Concepts, the state diagram and the provenance
warning live in [`README.md`](README.md); this page is member-by-member.

- [`PerformanceTracker`](#performancetracker)
- [The objects](#the-objects)
  - [`PerformanceModule`](#performancemodule)
  - [`PerformanceModuleOptions`](#performancemoduleoptions)
  - [`PerformanceTask`](#performancetask)
  - [`BlockedReason`](#blockedreason)
- [The codes](#the-codes)
- [`PerformanceResult`](#performanceresult)
- [`PerformanceStatistics`](#performancestatistics)
- [`PerformanceObjectProvider`](#performanceobjectprovider)
- [Events](#events)
- [Registration](#registration)

## `PerformanceTracker`

`sealed class`. The modules, E116's rules, and the clock. No connection and no messages, because
E116 has none: this is the package, and every one of its tests runs without a link.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `PerformanceTracker(TimeProvider? clock = null)` | `null` means `TimeProvider.System`. A test passes `FakeTimeProvider` and advances it. |
| `Modules` | `IReadOnlyCollection<PerformanceModule> { get; }` | A snapshot, taken under the lock. |
| `TimeFormat` | `SecsTimeFormat { get; set; }` | Of `EPTTransitionTimestamp`. Sixteen characters by default. |
| `MaximumNameLength` | `const int` = 80 | Of a module's identifier and of its element name. |
| `AddModule` | `PerformanceModule AddModule(string moduleId, PerformanceModuleOptions? options = null)` | Declares hardware, and raises transition 1. Declaring twice returns the same module, resets nothing and does not look at the options. `ArgumentException` for a name that is empty, too long or another module's, and for a code there is none of. |
| `FindModule` | `PerformanceModule? FindModule(string moduleId)` | |
| `Rename` | `PerformanceResult Rename(string moduleId, string elementName)` | What a host does by setting `EPTElementName`. Refused when it is too long or another module's; empty is no name. |
| `CombinedState` | `PerformanceState? CombinedState(bool includeLoadPorts = true)` | What the machine as a whole is doing, from its modules other than the equipment itself. Moves nothing. `null` when there is no module. |
| `BeginTask` | `PerformanceResult BeginTask(string moduleId, string taskName, PerformanceTaskType taskType = PerformanceTaskType.Unspecified)` | From `Idle`, or from `Busy`, where the task in hand is finished and this one follows in one transition. Refused while `Blocked`, for an empty name, and for `NoTask` or a code there is none of. |
| `EndTask` | `PerformanceResult EndTask(string moduleId)` | Only for a module that has a task. From `Busy` it lands `Idle`; from `Blocked` the module **stays blocked** and keeps its reason. |
| `Block` | `PerformanceResult Block(string moduleId, PerformanceBlockedReason reasonCode, string reasonText = "")` | Keeps a task in hand. Refused for `NotBlocked`, and for the same code and text twice. Another code or text is transition 9. |
| `Unblock` | `PerformanceResult Unblock(string moduleId)` | Only from `Blocked`. Goes to `Busy` when a task survived and `Idle` when none did - derived, not chosen. |
| `GoIdle` | `PerformanceResult GoIdle(string moduleId)` | The way out of anywhere. Abandons a task in hand (`Completed` false) and clears a block. Refused when already `Idle`. |
| `Statistics` | `PerformanceStatistics? Statistics(string moduleId)` | A snapshot taken now; `null` for a module nobody declared. |
| `ResetStatistics` | `PerformanceResult ResetStatistics(string moduleId)` | Starts the window again. Moves no state and raises nothing. |
| `StateChanged` | `event EventHandler<PerformanceStateChangedEventArgs>?` | All nine transitions, after the move, inside the lock. |
| `TaskEnded` | `event EventHandler<PerformanceTaskEndedEventArgs>?` | After `StateChanged` when the ending moved the module; alone when it did not. |

Every refusal carries a `Reason` naming the state that refused it. Handlers must not call back into
the tracker - the events are raised under its lock.

**Durations come from `TimeProvider.GetElapsedTime`; timestamps come from `GetUtcNow`.** A clock
correction cannot move the accounting; it can move `Statistics.Since`, which is a label.

## The objects

### `PerformanceModule`

`sealed class`. Public getters, **internal setters**: the only thing that can move a module is the
tracker. A module whose state could be assigned could be made to look productive while it stood
still.

| Member | Type | Notes |
| --- | --- | --- |
| `ModuleId` | `string` | The object identifier. The equipment's to define. |
| `ElementType` | `PerformanceElementType` | |
| `ElementName` | `string` | The factory's label. The identifier until somebody says otherwise. |
| `EventId` | `int?` | The `CEID` its transitions are reported with. |
| `DisabledTransitions` | `IReadOnlyList<PerformanceTransition>` | The ones that are not reported, in order. |
| `State` | `PerformanceState` | |
| `PreviousState` | `PerformanceState` | `NoState` until the module first moves. |
| `PreviousStateTime` | `TimeSpan` | How long it was in that one. |
| `Transition` | `PerformanceTransition` | The one that brought it here. |
| `StateSince` | `DateTimeOffset` | When that was. Wall clock, because a host asked what time it was. |
| `CurrentTask` | `PerformanceTask?` | Not `null` exactly when `Busy`, or `Blocked` having been `Busy`. |
| `PreviousTask` | `PerformanceTask?` | The last one to have ended, however it ended. |
| `BlockedReason` | `BlockedReason?` | Not `null` exactly when `Blocked`. |
| `HasTask` | `bool` | True while blocked half way through one, which is the point. |

### `PerformanceModuleOptions`

`sealed class`, all `init`: `ElementType` (a production module), `ElementName` (`null` for the
identifier), `EventId` (`null`), `DisabledTransitions` (none). Configuration, so none of it is in a
snapshot.

### `PerformanceTask`

`sealed class`. `Name`, `TaskType` (`Unspecified` when the machine did not say), `StartedAt`. A task
survives a block, so one task can gather several stretches of being stuck; the total comes out on
`PerformanceTaskEndedEventArgs.Blocked`.

### `BlockedReason`

`sealed class`. `Code`, `Text`, `Since`. A reason that replaces another is a transition, so `Since`
and the module's `StateSince` move together.

## The codes

| Type | Members |
| --- | --- |
| `PerformanceState` | `Idle` 0, `Busy` 1, `Blocked` 2, `NoState` 3 (a previous state only) |
| `PerformanceTransition` | `PowerUp` 1, `IdleToBusy` 2, `BusyToIdle` 3, `BusyToBusy` 4, `BusyToBlocked` 5, `BlockedToBusy` 6, `BlockedToIdle` 7, `IdleToBlocked` 8, `BlockedToBlocked` 9 |
| `PerformanceTaskType` | `NoTask` 0, `Unspecified` 1, `Process` 2, `Support` 3, `EquipmentMaintenance` 4, `EquipmentDiagnostics` 5, `Waiting` 6 |
| `PerformanceBlockedReason` | `NotBlocked` 0, `Unknown` 1, `SafetyThreshold` 2, `ErrorCondition` 3, `ParametricException` 4, `Aborted` 5, `Paused` 6, `Spare7` 7, `Spare8` 8, `Spare9` 9 |
| `PerformanceElementType` | `Equipment` 0, `ProductionModule` 1, `LoadPortModule` 2 |

The numbers go onto the wire as they are. The
[README](README.md#the-one-distinction-the-standard-is-for) says how firm those of
`PerformanceTransition` are.

## `PerformanceResult`

`sealed class`. `IsAccepted` (`required bool`) and `Reason` (`string`).

No acknowledgement code, because E116 has no messages to carry one. An application that must answer
a host maps the reason to whatever code that message has.

## `PerformanceStatistics`

`sealed class`, all `required init`. A snapshot at the moment it was asked for.

| Member | Type | Notes |
| --- | --- | --- |
| `ModuleId` | `string` | |
| `State` | `PerformanceState` | |
| `Since` | `DateTimeOffset` | When the module was declared, or last reset. |
| `TimeInState` | `TimeSpan` | Since the last transition, counting only the part inside this window. |
| `TimeIdle` / `TimeBusy` / `TimeBlocked` | `TimeSpan` | The current state's elapsed time is counted in, so these add up to `Total`. |
| `TasksCompleted` / `TasksAbandoned` | `int` | |
| `Total` | `TimeSpan` | The three added together. |
| `BusyShare` | `double` | Between zero and one; zero for an empty window rather than a division by zero. |

## `PerformanceObjectProvider`

`sealed class : IObjectProvider` (from `Barbatos.SecsGem.Objects`). E116's entire wire presence.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `PerformanceObjectProvider(PerformanceTracker tracker)` | |
| `TrackerType` | `const string` = `"EPTTracker"` | The `OBJTYPE` on the wire. |

The fifteen attributes are listed in the [README](README.md#attributes-over-stream-14). **Writable:
`EPTElementName`.** Any other is `ReadOnlyAttribute` and sets nothing, a name that is too long,
another module's or no text is `InvalidAttributeValue`, and a create or a delete is
`UnsupportedOption`: a module is hardware.

## Events

| Type | Members |
| --- | --- |
| `PerformanceStateChangedEventArgs` | `Module`, `Previous`, `Current`, `Transition`, `IsReported` |
| `PerformanceTaskEndedEventArgs` | `Module`, `Task`, `Elapsed`, `Blocked`, `Completed` |

Raised after the state has moved and inside the tracker's lock. `TaskEnded` is the one this package
exists to raise: every task's end is one of these, including one that ended because the next began.

## Registration

Namespace `Microsoft.Extensions.DependencyInjection`. Extension on `ISecsGemBuilder`.

| Method | What it adds |
| --- | --- |
| `AddPerformanceTracking(Action<PerformanceTracker>? configure = null)` | `PerformanceTracker` (modules declared in `configure`, clock from the container), `PerformanceObjectProvider` as an `IObjectProvider`, and the eleven primaries of object services. |

One method, because E116 has one side. It composes with `AddCarrierEquipment`,
`AddSubstrateTracking`, `AddControlJobs` and `AddProcessJobEquipment`: every provider answers,
through `CompositeObjectProvider`. Calling it twice is not a start-up failure.

## Outliving the process

| Member | Signature | Notes |
| --- | --- | --- |
| `PerformanceTracker.Capture` | `PerformanceTrackerSnapshot Capture()` | Folds each module's open stretch into its total, so a snapshot is a whole ledger. |
| `PerformanceTracker.Restore` | `PerformanceRestoreReport Restore(PerformanceTrackerSnapshot snapshot)` | Into a tracker no module of which has moved. Raises nothing. |

`PerformanceTrackerSnapshot` holds `CapturedAt` (`DateTimeOffset`) and `Modules`
(`IReadOnlyList<PerformanceModuleSnapshot>`). `PerformanceModuleSnapshot` carries the three totals,
the two counts, `AccountingSince`, the name somebody gave the module (`null` when it is the declared
one), the state and when it began, and the task and blocked reason as a code and a text each.

`PerformanceRestoreReport`: `IsAccepted`, `Reason`, `Restored`, `Adjusted`, `Count` and
**`Unaccounted`** (`TimeSpan`) - the interval between the capture and the restore, which is charged
to **nothing**, because E116 has no state that means switched off. See the
[README](README.md#outliving-the-process-the-ledger-comes-back-the-claim-does-not), which also says
why `Barbatos.SecsGem.Productivity` answers that the other way.
