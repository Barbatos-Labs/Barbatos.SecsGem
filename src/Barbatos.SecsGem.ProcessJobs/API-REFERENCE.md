# Barbatos.SecsGem.ProcessJobs - API reference

Namespace `Barbatos.SecsGem.ProcessJobs`, except where noted. Concepts, the state diagram and the
provenance note live in [`README.md`](README.md); this page is member-by-member.

- [`ProcessJobManager`](#processjobmanager)
- [`ProcessJobDefinition`, `ProcessJobParameter`](#processjobdefinition-processjobparameter)
- [`ProcessJobMaterial`, `ProcessJobCarrier`](#processjobmaterial-processjobcarrier)
- [`ProcessJob`](#processjob)
- [The states and the codes](#the-states-and-the-codes)
- [`ProcessJobResult`, `ProcessJobsResult`](#processjobresult-processjobsresult)
- [`ProcessJobCommands`](#processjobcommands)
- [`ProcessJobEquipment`](#processjobequipment)
- [`ProcessJobHost`](#processjobhost)
- [The reports](#the-reports)
- [`ProcessJobObjectProvider`](#processjobobjectprovider)
- [Registration](#registration)
- [Outliving the process](#outliving-the-process)

## `ProcessJobManager`

`sealed class`. The process jobs a machine has, and E40's rules. No connection and no messages:
`ProcessJobEquipment` puts stream 16 in front of this, and keeping them apart is what lets the
sequencing be tested without a wire.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `ProcessJobManager()` | |
| `JobSpace` | `ushort? { get; set; }` | How many jobs the machine holds. `null` is "no stated limit", not zero. Counts jobs, not queued jobs. |
| `RemainingSpace` | `ushort { get; }` | How many more can be created now - what S16F22 says. 65535 with no limit. |
| `CheckDefinition` | `Func<ProcessJobDefinition, ServiceError?>? { get; set; }` | The machine's own objection to a job, asked by `Create`, `Describe` and `SetRecipeVariables` after the rules have passed. |
| `Jobs` | `IReadOnlyCollection<ProcessJob> { get; }` | A snapshot, taken under the lock. |
| `Queue` | `IReadOnlyList<string> { get; }` | The jobs still `Queued`, in the order they will be taken up. A snapshot. |
| `Create` | `ProcessJobResult Create(ProcessJobDefinition definition)` | Starts a job `Queued`. With no name in the definition the machine gives one, which is in the result. |
| `Dequeue` | `ProcessJobResult Dequeue(string processJobId)` | Only a `Queued` job. It is gone, and the event says so. |
| `Remove` | `ProcessJobResult Remove(string processJobId)` | Only a `ProcessComplete` job, once its material has left: the milestone `Complete`. The machine's own; no message asks for it. |
| `Find` | `ProcessJob? Find(string processJobId)` | |
| `QueuePosition` | `ushort QueuePosition(string processJobId)` | Counting from one. Zero for a job that is not waiting. |
| `Reorder` | `ProcessJobResult Reorder(IReadOnlyList<string> processJobIds)` | Every queued job exactly once. |
| `Describe` | `ProcessJobResult Describe(string processJobId, string? recipeId = null, ProcessJobRecipeMethod? recipeMethod = null)` | Only while `Queued`. A `null` argument is "leave it". |
| `BindMaterial` | `ProcessJobResult BindMaterial(string processJobId, ProcessJobMaterial material)` | Only `Queued` or `SettingUp`. Replaces. |
| `SetStartMethod` | `ProcessJobResult SetStartMethod(string processJobId, bool startsAutomatically)` | Only `Queued` or `SettingUp`. |
| `KnowsEvent` | `Func<uint, bool>? { get; set; }` | Whether the machine has a collection event of that number. One it has not is refused with `ParametersImproperlySpecified`. `null` takes any. |
| `SetPauseEvents` | `ProcessJobResult SetPauseEvents(string processJobId, IReadOnlyList<uint> pauseEventIds)` | Any time before the job is over. Replaces. |
| `SetRecipeVariables` | `ProcessJobResult SetRecipeVariables(string processJobId, IReadOnlyList<ProcessJobParameter> parameters)` | Needs `WithVariableTuning`. A name the job has is replaced and another is added. All or none. |
| `MaterialOrder` | `ProcessJobMaterialOrder { get; }` | The machine's, and not a job's. |
| `SetMaterialOrder` | `bool SetMaterialOrder(ProcessJobMaterialOrder order)` | False for one not in `SupportedMaterialOrders`. |
| `SupportedMaterialOrders` | `IReadOnlyCollection<ProcessJobMaterialOrder> { get; set; }` | All three by default. |
| `Command` | `ProcessJobResult Command(string processJobId, string command)` | Dispatches one of [`ProcessJobCommands`](#processjobcommands), in any casing. |
| `Start` | `ProcessJobResult Start(string processJobId)` | Only from `WaitingForStart`. |
| `Pause` | `ProcessJobResult Pause(string processJobId)` | From `SettingUp`, `WaitingForStart` or `Processing`. Lands in `Pausing`. |
| `PauseOnEvent` | `IReadOnlyList<string> PauseOnEvent(uint eventId)` | A collection event has happened: `Pause` for the executing jobs that name it, and which they were. |
| `Resume` | `ProcessJobResult Resume(string processJobId)` | From `Pausing` or `Paused`, back to `PausedFrom`. |
| `Stop` | `ProcessJobResult Stop(string processJobId)` | From those five. Lands in `Stopping`. A `Queued` job is gone, as with `Cancel`. |
| `Abort` | `ProcessJobResult Abort(string processJobId)` | From those five and `Stopping`. Lands in `Aborting`. A `Queued` job is gone, as with `Cancel`. |
| `Cancel` | `ProcessJobResult Cancel(string processJobId)` | Only a `Queued` job. Does what `Dequeue` does. |
| `BeginSetup` | `ProcessJobResult BeginSetup(string processJobId)` | The machine's own: takes a queued job up and out of the queue. |
| `SetupComplete` | `ProcessJobResult SetupComplete(string processJobId)` | Goes to `Processing` or `WaitingForStart` by `StartsAutomatically`. |
| `PauseComplete` | `ProcessJobResult PauseComplete(string processJobId)` | `Pausing` → `Paused`. |
| `StopComplete` | `ProcessJobResult StopComplete(string processJobId)` | `Stopping` → `ProcessComplete`, completion `Stopped`. |
| `AbortComplete` | `ProcessJobResult AbortComplete(string processJobId)` | `Aborting` → `ProcessComplete`, completion `Aborted`. |
| `MaterialProcessed` | `ProcessJobResult MaterialProcessed(string processJobId)` | Only from `Processing`. Completion `Completed`. |
| `JobStateChanged` | `event EventHandler<ProcessJobStateChangedEventArgs>?` | After a job is created, moves or is gone. Inside the lock. |

Handlers must not call back into the manager: its events are raised under its lock, and so is
`CheckDefinition` asked.

## `ProcessJobDefinition`, `ProcessJobParameter`

`sealed class`es. What a job is asked to be; `Create` copies it.

| Member | Type | Item | Notes |
| --- | --- | --- | --- |
| `ProcessJobId` | `string?` | `PRJOBID` | `null` has the machine name it. |
| `RecipeId` | `required string` | `RCPSPEC` | |
| `RecipeMethod` | `ProcessJobRecipeMethod` | `PRRECIPEMETHOD` | `RecipeOnly` by default, which takes no parameters. |
| `Parameters` | `IReadOnlyList<ProcessJobParameter>` | `RCPPARNM`, `RCPPARVAL` | No name twice. |
| `Material` | `ProcessJobMaterial` | `MF` and what follows it | `None` by default. |
| `StartsAutomatically` | `bool` | `PRPROCESSSTART` | True by default. |
| `PauseEventIds` | `IReadOnlyList<uint>` | `PRPAUSEEVENT` | |

`ProcessJobParameter(string name, SecsItem value)` and `(string name, string value)`: a recipe
variable, or a command's parameter. The value is copied, in the format it came in, and may not be a
list; `Name` and `CreateValue()`, which returns a new item that is the caller's to dispose.

## `ProcessJobMaterial`, `ProcessJobCarrier`

`sealed class`es, immutable. A job's material is either carriers with their slots or a list of
names.

| Member | Signature | Notes |
| --- | --- | --- |
| `None` | `static ProcessJobMaterial` | |
| `InCarriers` | `static ProcessJobMaterial InCarriers(params IReadOnlyList<ProcessJobCarrier> carriers)` | |
| `Substrates` | `static ProcessJobMaterial Substrates(params IReadOnlyList<string> materialIds)` | |
| `Named` | `static ProcessJobMaterial Named(ProcessJobMaterialFormat format, IReadOnlyList<string> materialIds)` | Any format but `Carriers`. |
| `Format` | `ProcessJobMaterialFormat` | `MF`, which decides which of the next two is filled. |
| `Carriers` | `IReadOnlyList<ProcessJobCarrier>` | |
| `MaterialIds` | `IReadOnlyList<string>` | `MID`. |
| `IsEmpty` | `bool` | |

`ProcessJobCarrier(string carrierId, IReadOnlyList<byte>? slots = null)`: `CarrierId` and `Slots`.
No slots is the whole carrier.

## `ProcessJob`

`sealed class`. Public getters, **internal setters**: the only thing that can move a process job is
the manager. It has every member of `ProcessJobDefinition`, and `State`, `PausedFrom`
(`ProcessJobState?`, where a resume puts it back, `null` while it is not paused or pausing),
`Completion` (`ProcessJobCompletion?`, `null` while it has not ended), `IsFinished`, `StateCode` - `State` as the
attribute `PRJobState` has it, with 10 for stopped and 11 for aborted - and `IsActive` -
anything but `Queued` and `ProcessComplete`, so the job holds material. A job that was taken out of
the queue is finished, and its `State` stays the last it had.

## The states and the codes

| Enum | Members and values |
| --- | --- |
| `ProcessJobState : byte` | `Queued = 0`, `SettingUp = 1`, `WaitingForStart = 2`, `Processing = 3`, `ProcessComplete = 4`, `Pausing = 6`, `Paused = 7`, `Stopping = 8`, `Aborting = 9` - `PRSTATE`, which reserves 5 |
| `ProcessJobCompletion` | `Completed`, `Stopped`, `Aborted`, `Cancelled` - this library's, and no item's |
| `ProcessJobRecipeMethod : byte` | `RecipeOnly = 1`, `WithVariableTuning = 2` - `PRRECIPEMETHOD`, which has no zero |
| `ProcessJobMaterialOrder : byte` | `ArrivalSequence = 1`, `MaximizeThroughput = 2`, `ListedSequence = 3` - `PRMTRLORDER` |
| `ProcessJobMaterialFormat : byte` | `Wafers = 1` … `Carriers = 13`, `Substrates = 14` - `MF`'s fourteen codes |
| `ProcessJobGrant : byte` | `Granted = 0`, `Busy = 1`, `NoSpace = 2`, `DuplicateDataId = 3`, `Other = 4` - `GRANT`, whose reserved codes all read as `Other` |
| `ProcessJobTransition` | E40's eighteen, by number: `Created = 1`, `QueuedToSettingUp = 2`, `SettingUpToWaitingForStart = 3`, `SettingUpToProcessing = 4`, `WaitingForStartToProcessing = 5`, `ProcessingToProcessComplete = 6`, `ProcessCompleteToRemoved = 7`, `ExecutingToPausing = 8`, `PausingToPaused = 9`, `PauseToExecuting = 10`, `ExecutingToStopping = 11`, `PauseToStopping = 12`, `ExecutingToAborting = 13`, `StoppingToAborting = 14`, `PauseToAborting = 15`, `AbortingToAborted = 16`, `StoppingToStopped = 17`, `QueuedToRemoved = 18` |
| `ProcessJobMilestone : byte` | `Setup = 1`, `Processing = 2`, `ProcessingComplete = 3`, `Complete = 4`, `WaitingForStart = 5` - `PRJOBMILESTONE` |
| `ProcessJobEvent : byte` | `WaitingForMaterial = 1`, `StateChange = 2` - `PREVENTID` |

## `ProcessJobResult`, `ProcessJobsResult`

`sealed class`es, what the manager returns and what a host reads.

`ProcessJobResult`: `ProcessJobId` (the job, the machine's name for it included), `IsAccepted`
(`required bool`), `Errors` (`IReadOnlyList<ServiceError>`, from `Barbatos.SecsGem.Objects`), and
`Reason`, their texts in one string.

`ProcessJobsResult`: `ProcessJobIds`, the jobs it worked for; `IsAccepted`, true when that is all of
them; and `Errors`, one for each of the others.

## `ProcessJobCommands`

`static class`, six `const string`: `START`, `PAUSE`, `RESUME`, `STOP`, `ABORT`, `CANCEL` - the
values `PRCMDNAME` prints.

## `ProcessJobEquipment`

`sealed class`. Answers the host's eleven primaries out of a manager, and sends two of its own.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `ProcessJobEquipment(ProcessJobManager manager, HsmsConnection connection, TimeProvider? clock = null, ILogger<ProcessJobEquipment>? logger = null)` | The clock stamps both reports. |
| `HandledMessages` | `static IReadOnlyList<(byte Stream, byte Function)>` | S16F1, F3, F5, F11, F15, F17, F19, F21, F23, F25, F29. |
| `HandleAsync` | `ValueTask HandleAsync(SecsTransaction, CancellationToken = default)` | |
| `AnswerMultiBlockInquiry` | `Func<uint, uint, ProcessJobGrant> { get; set; }` | S16F1: `DATAID` and `DATALENGTH`. Grants by default, and nothing holds a host to it. |
| `TimeFormat` | `SecsTimeFormat { get; set; }` | Of `TIMESTAMP` in S16F7 and S16F9. Sixteen characters by default. GEM's `TimeFormat` constant does not reach it: see the Gem package. |
| `AcceptCommandParameters` | `Func<string, string, IReadOnlyList<ProcessJobParameter>, ServiceError?>? { get; set; }` | S16F5, asked before the command is performed when it has parameters. An error refuses it; so does having nobody here. |
| `AlertAsync` | `ValueTask AlertAsync(string processJobId, ProcessJobMilestone milestone, IReadOnlyList<ServiceError>? errors = null, CancellationToken = default)` | S16F7. Any error makes `ACKA` false. |
| `AlertAsync` | `ValueTask AlertAsync(ProcessJobStateChangedEventArgs change, CancellationToken = default)` | S16F7 when the change is a milestone, and nothing when it is not. |
| `NotifyAsync` | `ValueTask NotifyAsync(string processJobId, ProcessJobEvent processJobEvent, IReadOnlyList<ProcessJobVariable>? variables = null, CancellationToken = default)` | S16F9. |

A state change sends nothing by itself; the README shows the lines an application writes.

## `ProcessJobHost`

`sealed class`. Eleven out, two in. No state of its own. Every method takes a `CancellationToken`
last.

| Member | Signature | Message |
| --- | --- | --- |
| `HandledMessages` | `static IReadOnlyList<(byte Stream, byte Function)>` | S16F7, S16F9 |
| `InquireAsync` | `ValueTask<ProcessJobGrant> InquireAsync(uint dataId, uint dataLength)` | S16F1 |
| `CreateUnnamedAsync` | `ValueTask<ProcessJobResult> CreateUnnamedAsync(ProcessJobDefinition definition)` | S16F3, which has no room for a name, slots or pause events: a definition with any of them throws. |
| `CommandAsync` | `ValueTask<ProcessJobResult> CommandAsync(string processJobId, string command, IReadOnlyList<ProcessJobParameter>? parameters = null)` | S16F5 |
| `CreateAsync` | `ValueTask<ProcessJobResult> CreateAsync(ProcessJobDefinition definition)` | S16F11. The definition needs a name. |
| `CreateAllAsync` | `ValueTask<ProcessJobsResult> CreateAllAsync(IReadOnlyList<ProcessJobDefinition> definitions)` | S16F15 |
| `DequeueAsync` | `ValueTask<ProcessJobsResult> DequeueAsync(IReadOnlyList<string> processJobIds)` | S16F17 |
| `ListAsync` | `ValueTask<IReadOnlyList<ProcessJobStatus>> ListAsync()` | S16F19 |
| `GetSpaceAsync` | `ValueTask<ushort> GetSpaceAsync()` | S16F21 |
| `SetRecipeVariablesAsync` | `ValueTask<ProcessJobResult> SetRecipeVariablesAsync(string processJobId, IReadOnlyList<ProcessJobParameter> parameters)` | S16F23 |
| `SetStartMethodAsync` | `ValueTask<ProcessJobsResult> SetStartMethodAsync(IReadOnlyList<string> processJobIds, bool startsAutomatically)` | S16F25 |
| `SetMaterialOrderAsync` | `ValueTask<bool> SetMaterialOrderAsync(ProcessJobMaterialOrder order)` | S16F29 |
| `Alerted` | `event EventHandler<ProcessJobAlertEventArgs>?` | S16F7 arriving |
| `EventNotified` | `event EventHandler<ProcessJobEventEventArgs>?` | S16F9 arriving |

A reply that cannot be read is a `SecsException`, never a yes, a no or an empty list. A host that
subscribes to neither event still confirms both reports.

## The reports

Each says what could not be read rather than guessing it.

- `ProcessJobStatus`: `ProcessJobId`, `State` (`ProcessJobState?`) and `StateCode` (`byte?`). A code
  with no name has a `null` `State`; one that is no code has both `null`.
- `ProcessJobAlertEventArgs`: `At` (`DateTime?`), `ProcessJobId`, `Milestone`
  (`ProcessJobMilestone?`) and `MilestoneCode`, `IsSuccessful`, `Errors`.
- `ProcessJobEventEventArgs`: `At`, `ProcessJobId`, `Event` (`ProcessJobEvent?`) and `EventCode`,
  `Variables`.
- `ProcessJobVariable(uint variableId, SecsItem value)`: `VariableId` (`uint?`) and `CreateValue()`.
- `ProcessJobStateChangedEventArgs`, which the manager raises: `Job`, `Previous`
  (`ProcessJobState?`, `null` for a new job), `Current` (`ProcessJobState?`, `null` for one that is
  gone), `Completion` (`null` while it has not ended), `Transition` (`ProcessJobTransition`), and
  `Milestone` (`ProcessJobMilestone?`), `null` for a change that is none.

`At` is in UTC when the timestamp says so with an offset, and is taken for UTC when it does not.

## `ProcessJobObjectProvider`

`sealed class : IObjectProvider` (from `Barbatos.SecsGem.Objects`).

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `ProcessJobObjectProvider(ProcessJobManager manager)` | |
| `ProcessJobType` | `const string` = `"ProcessJob"` | |

The attributes are in the [README](README.md#the-job-as-an-object). A set is `ReadOnlyAttribute`, or
`UnknownAttributeName` for a name that is not one of them, and a create or a delete
`UnsupportedOption`: stream 16 does all of it.

## Registration

Namespace `Microsoft.Extensions.DependencyInjection`. Extensions on `ISecsGemBuilder`.

| Method | What it adds |
| --- | --- |
| `AddProcessJobEquipment(Action<ProcessJobManager>? configure = null)` | `ProcessJobManager` (set up in `configure`), `ProcessJobEquipment`, `ProcessJobObjectProvider` as an `IObjectProvider`, and handlers for stream 16's eleven and for object services. |
| `AddProcessJobHost()` | `ProcessJobHost`, handlers for S16F7 and S16F9, and `AddObjectServices` so a host can read a job's attributes. No provider. |

Calling either twice is harmless.
`AddProcessJobEquipment` composes with `AddCarrierEquipment`, `AddSubstrateTracking` and
`AddControlJobs` - four providers, one stream 14, through `CompositeObjectProvider`.

## Outliving the process

| Member | Signature | Notes |
| --- | --- | --- |
| `ProcessJobManager.Capture` | `ProcessJobManagerSnapshot Capture()` | Jobs and queue together, under the lock. `JobSpace` is deliberately not in it. |
| `ProcessJobManager.Restore` | `ProcessJobRestoreReport Restore(ProcessJobManagerSnapshot snapshot)` | Into a manager with no jobs. Raises nothing. |

`ProcessJobManagerSnapshot`: `Jobs`, `Queue`, `MaterialOrder`, and `NamedJobs`, how many names the
machine has given, so that it does not give one twice. `ProcessJobSnapshot` carries every
`ProcessJob` property, with the material as `MaterialFormat`, `Carriers` and `MaterialIds`, and each
parameter as a `ProcessJobParameterSnapshot`: `Name`, and `Value`, the item's own bytes.
`ProcessJobRestoreReport`: `IsAccepted`, `Reason`, `Restored`, `Adjusted`, `Count`.

A snapshot does not raise `JobSpace`: jobs past the limit are reported and skipped, and the queue
order decides which survive. A job whose material or parameters cannot be read back is skipped and
reported too. The table of endings is in the [README](README.md#outliving-the-process).
