# Barbatos.SecsGem.ControlJobs - API reference

Namespace `Barbatos.SecsGem.ControlJobs`. Concepts, the state diagram and the provenance warning
live in [`README.md`](README.md); this page is member-by-member.

- [`ControlJobManager`](#controljobmanager)
- [`ControlJob`](#controljob)
- [`ControlJobProperties`](#controljobproperties)
- [The states](#the-states)
- [`ControlJobResult`](#controljobresult)
- [The commands](#the-commands)
- [`ControlJobEquipment`, `ControlJobHost`](#controljobequipment-controljobhost)
- [`ControlJobObjectProvider`](#controljobobjectprovider)
- [Events](#events)
- [Registration](#registration)

## `ControlJobManager`

`sealed class`. The control jobs a machine has, and E94's rules about what may happen to them. No
connection and no messages: nearly all of its tests never open a link.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `ControlJobManager()` | |
| `Jobs` | `IReadOnlyCollection<ControlJob> { get; }` | A snapshot, taken under the lock. |
| `Queue` | `IReadOnlyList<string> { get; }` | The jobs waiting their turn, in the order they will be offered. A snapshot. |
| `QueueSpace` | `ushort? { get; set; }` | How many jobs the queue holds. `null` is "no stated limit". Only queued jobs count. |
| `AvailableQueueSpace` | `ushort { get; }` | How many more can be created now: `QueueAvailableSpace`. 65535 with no stated limit. |
| `ConcurrentJobs` | `int { get; set; }` | How many jobs run at a time, 1 unless set. As many again can be selected meanwhile. Raising it starts what waits for room; lowering it ends nothing. Less than 1 throws. |
| `CurrentJobs` | `IReadOnlyList<ControlJob> { get; }` | Those that are selected, waiting for their start or running. Those that run come first. |
| `Current` | `ControlJob? { get; }` | The first of them: the one that runs, or else the one that is selected. |
| `Create` | `ControlJobResult Create(string controlJobId, ControlJobProperties properties)` | Starts a job `Queued`, at the back of the queue. Refused for a name already taken or an empty one, a blank carrier, a start method or an order there is none of, a full queue, and whatever `CheckProperties` says. Every list is copied. |
| `Create` | `ControlJobResult Create(string controlJobId, IReadOnlyList<string>? carriers = null, ControlJobStartMethod startMethod = Automatic)` | The same for a machine that has carriers and nothing more to say. |
| `CheckProperties` | `Func<string, ControlJobProperties, ServiceError?>? { get; set; }` | The machine's own objection, asked by `Create` and `Describe` with the job's name and what was said. Called outside the lock. |
| `Delete` | `ControlJobResult Delete(string controlJobId)` | Only a finished job, or a `Queued` one, which is called off. |
| `Find` | `ControlJob? Find(string controlJobId)` | |
| `Reorder` | `ControlJobResult Reorder(IReadOnlyList<string> controlJobIds)` | Every queued job exactly once; naming one twice, leaving one out, or naming one that is not in the queue is refused. |
| `Describe` | `ControlJobResult Describe(string controlJobId, ControlJobProperties properties)` | Until the job runs, with [three things narrower](README.md#until-when-a-job-can-be-changed). A property that is `null` is left as it is; an empty list is none. Raises `JobChanged`. |
| `Command` | `ControlJobResult Command(string controlJobId, ControlJobCommand command, ControlJobAction? action = null)` | Does what S16F27 asks. A number with no name is refused, not thrown, and so is an action with a command that ends nothing. |
| `MoveToHead` | `ControlJobResult MoveToHead(string controlJobId)` | Only a `Queued` job. Raises `MovedToHead`. |
| `SelectNext` | `ControlJobResult SelectNext()` | The head of the queue, whichever that is. `Busy` while as many are selected as `ConcurrentJobs`. |
| `Select` | `ControlJobResult Select(string controlJobId)` | Only the head of the queue, and only when nothing else is selected, waiting or running. |
| `Deselect` | `ControlJobResult Deselect(string controlJobId)` | Only from `Selected`. Goes to the **head** of the queue, and the job that was there is selected. |
| `MaterialReady` | `ControlJobResult MaterialReady(string controlJobId)` | The machine's own transition, only from `Selected`. Goes to `Executing` or `WaitingForStart` by `StartMethod`. |
| `Start` | `ControlJobResult Start(string controlJobId)` | Only from `WaitingForStart`. |
| `Pause` | `ControlJobResult Pause(string controlJobId)` | Only from `Executing`. |
| `PauseOnEvent` | `IReadOnlyList<string> PauseOnEvent(uint eventId)` | A collection event has happened: pauses the executing jobs that name it in `PauseEventIds`, and says which. |
| `ProcessJobStatus` | `Func<string, ControlJobProcessStatus?>? { get; set; }` | What becomes of a process job, by its name; `null` for one the machine does not have. With it a control job has `CurrentPRJob` and `PRJobStatusList`. |
| `KnowsEvent` | `Func<uint, bool>? { get; set; }` | Whether the machine has a collection event of that number. `Create` and `Describe` refuse one it has not with `VerificationError`. `null` takes any. |
| `Resume` | `ControlJobResult Resume(string controlJobId)` | Only from `Paused`. |
| `MaterialFinished` | `ControlJobResult MaterialFinished(string controlJobId)` | The machine's own ending, only from `Executing`. Completion `Completed`. Refused for a job that ends with its process jobs. |
| `EndsWithItsProcessJobs` | `bool { get; set; }` | `false`. When set, a stop or an abort of a job that lists process jobs waits in `Ending` for the next member. |
| `ProcessJobsFinished` | `ControlJobResult ProcessJobsFinished(string controlJobId)` | Ends a job that is being ended, from any state, the way `Ending` says; and an `Executing` one as `Completed`. |
| `JobStateChanged` | `event EventHandler<ControlJobStateChangedEventArgs>?` | After a job is created, moves or is gone. Inside the lock. |
| `MovedToHead` | `event EventHandler<ControlJobEventArgs>?` | After each successful `MoveToHead`, inside the lock. |
| `JobChanged` | `event EventHandler<ControlJobChangedEventArgs>?` | After each successful `Describe`, inside the lock. |

`Abort`, `Stop` and `Cancel` have no method of their own: they arrive through `Command`, because
all three are one transition with three reasons. A cancel needs a `Queued` job; an abort and a stop
need one that is not over. A queued job ended by any of them is forgotten at once.

Every refusal carries a `Reason` naming the state that refused it. Handlers must not call back into
the manager - the events are raised under its lock.

## `ControlJob`

`sealed class`. Public getters, **internal setters**: the only thing that can move a control job is
the manager.

| Member | Type | Notes |
| --- | --- | --- |
| `ControlJobId` | `string` | Its `OBJID`. |
| `State` | `ControlJobState` | |
| `Completion` | `ControlJobCompletion?` | `null` while it has not ended. |
| `Ending` | `ControlJobCompletion?` | How it is being ended, while its process jobs are. |
| `Action` | `ControlJobAction?` | What the command that ended it said is to become of its process jobs. |
| `Carriers` | `IReadOnlyList<string>` | E94's carrier input specification. Identifiers, deliberately not E87 objects. |
| `StartMethod` | `ControlJobStartMethod` | |
| `ProcessOrder` | `ControlJobProcessOrder` | `List` unless said. |
| `Processing` | `IReadOnlyList<ControlJobProcessing>` | The process jobs, by name, each with its rules. |
| `MaterialOutput` | `IReadOnlyList<ControlJobMaterialMove>` | Empty is everything back where it came from. |
| `MaterialOutputByStatus` | `IReadOnlyList<ControlJobStatusOutput>` | |
| `PauseEventIds` | `IReadOnlyList<uint>` | `PauseOnEvent` goes by them. |
| `DataCollectionPlan` | `string` | |
| `IsFinished` | `bool` | It has ended. A job ended while it was queued keeps `State` `Queued`. |
| `IsMaterialReady` | `bool` | `MaterialReady` was called for it. With `Selected`, it waits for another job to be over. |
| `IsActive` | `bool` | `Executing` or `Paused` - a paused job still owns its material. |

## `ControlJobProperties`

`sealed class`. What a host says about a job: `Processing`, `Carriers`, `StartMethod`,
`ProcessOrder`, `MaterialOutput`, `MaterialOutputByStatus`, `PauseEventIds` and
`DataCollectionPlan`, all `init` and all nullable. `null` is what was not said: a create takes the
default and a change leaves it.

| Type | Members |
| --- | --- |
| `ControlJobProcessing(string processJobId, controlRules?, outputRules?)` | `ProcessJobId`, `ControlRules`, `OutputRules`. An empty name throws. |
| `ControlJobControlRule` | `Name`, `Value` (one encoded item), `static Of(string name, SecsItem value)`, `CreateValue()` |
| `ControlJobOutputRule` | `MaterialStatus` (`byte`), `Value`, `static Of(byte materialStatus, SecsItem value)`, `CreateValue()` |
| `ControlJobSlots(string carrierId, IReadOnlyList<byte>? slots = null)` | `CarrierId`, `Slots`. None is any slot. |
| `ControlJobMaterialMove(ControlJobSlots? source, ControlJobSlots? destination)` | `Source`, `Destination`. `null` is a side that was left empty. |
| `ControlJobStatusOutput(byte materialStatus, ControlJobSlots? destination)` | `MaterialStatus`, `Destination` |

A rule copies its value, so the item is still the caller's; `CreateValue()` makes a new one each
time, which is the caller's to dispose. A value that is a list throws.

## The states

| Enum | Members |
| --- | --- |
| `ControlJobState` | `Queued`, `Selected`, `WaitingForStart`, `Executing`, `Paused`, `Completed` |
| `ControlJobCompletion` | `Completed`, `Aborted`, `Stopped`, `Cancelled` |
| `ControlJobStartMethod` | `Automatic`, `HostInitiated` |
| `ControlJobProcessOrder : byte` | `Arrival = 1`, `Optimize = 2`, `List = 3` |

One terminal state, with the reason beside it in `ControlJob.Completion`.

## `ControlJobResult`

`sealed class`. `IsAccepted` (`required bool`), `Error` (`ServiceError?`, from
`Barbatos.SecsGem.Objects`) and `Reason`, its text. `Error` is `null` when accepted, and on a host
when a refusal said nothing at all. On stream 14 the provider gives the host the same `Error`.

## The commands

`ControlJobCommand : byte`: `Start = 1`, `Pause = 2`, `Resume = 3`, `Cancel = 4`, `Deselect = 5`,
`Stop = 6`, `Abort = 7`, `HeadOfQueue = 8` - the codes of `CTLJOBCMD`.

`ControlJobAction : byte`: `SaveJobs = 0`, `RemoveJobs = 1` - the `CPVAL` of the parameter `Action`,
which goes with a cancel, a stop and an abort.

`ControlJobCommandParameter(string name, SecsItem value)`: `Name`, and `CreateValue()`, a new item
that is the caller's to dispose. The value is copied; an empty name and a list are refused. It is
for a parameter of the machine's own. `ActionName` is the name of the other one, `"Action"`.

## `ControlJobEquipment`, `ControlJobHost`

`sealed class`es, the two ends of S16F27.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `ControlJobEquipment(ControlJobManager manager, ILogger<ControlJobEquipment>? logger = null)` | |
| `HandledMessages` | `static IReadOnlyList<(byte Stream, byte Function)>` | S16F27. |
| `AcceptCommandParameter` | `Func<string, ControlJobCommand, ControlJobCommandParameter, ServiceError?>? { get; set; }` | Asked before a command that has a parameter is performed. An error refuses it; so does having nobody here. Not asked about `Action`. |
| `PerformCommand` | `Func<string, ControlJobCommand, ControlJobAction?, ControlJobResult>? { get; set; }` | Who performs a command, instead of the manager. Called outside every lock. |
| `HandleAsync` | `ValueTask HandleAsync(SecsTransaction, CancellationToken = default)` | |
| constructor | `ControlJobHost(HsmsConnection connection)` | |
| `CommandAsync` | `ValueTask<ControlJobResult> CommandAsync(string controlJobId, ControlJobCommand command, ControlJobCommandParameter? parameter = null, CancellationToken = default)` | A reply that cannot be read is a `SecsException`. |
| `CommandAsync` | `ValueTask<ControlJobResult> CommandAsync(string controlJobId, ControlJobCommand command, ControlJobAction action, CancellationToken = default)` | The same for a cancel, a stop or an abort that says what becomes of the process jobs. |

## `ControlJobObjectProvider`

`sealed class : IObjectProvider` (from `Barbatos.SecsGem.Objects`). The job as an object.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `ControlJobObjectProvider(ControlJobManager manager)` | |
| `ControlJobType` | `const string` = `"ControlJob"` | |

| Message | What it does |
| --- | --- |
| S14F9 | Creates a job, `Queued`, under the `ObjID` the host sent or a name the machine makes up. Without `ProcessingCtrlSpec` it is `InsufficientParameters`. An unknown attribute or a value that cannot be read refuses all of it. |
| S14F11 | Deletes a finished job or a queued one. One in between is refused with `CommandNotValidForState`. |
| S14F1, S1F19 | Reads the ten attributes in the [README](README.md#over-the-wire), and the two about process jobs where `ControlJobManager.ProcessJobStatus` is set. A job that has not ended reads a zero-length `Completion`. |
| S14F3 | Writes seven of them, through the manager, so mostly until the job runs. `State`, `Completion`, `StartMethod` and the two about process jobs are `ReadOnlyAttribute`, any other name `UnknownAttributeName`, and a value that cannot be read `InvalidAttributeValue`. They are taken in one call or not at all. |

Finished jobs are among the instances until a host deletes them.

`ControlJobProcessStatus(byte State, bool IsFinished)`: `readonly record struct`. `State` is
`PRJobState`'s number, and `IsActive` is taken up and not over.

A machine that also does E87 and E90 composes: each provider answers for its own types.

Numbers are read from any integer format. A list has to be a list, a name has to be text that is not
blank, and `StartMethod` one flag.

## `ControlJobVariables`

`sealed class`. Each method makes a new item and is a reader for a status variable.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `ControlJobVariables(ControlJobManager manager)` | |
| `QueuedCJobs` | `SecsItem QueuedCJobs()` | `L,n` of `A`, the next job first. |
| `QueueAvailableSpace` | `SecsItem QueueAvailableSpace()` | `U2`. 65535 for a machine that has stated no limit. |

## Events

`ControlJobStateChangedEventArgs`: `Job`, `Previous` (`ControlJobState?`, `null` for a new job),
`Current` (`ControlJobState?`, `null` for one that is gone), `Completion` (`null` while it has not
ended) and `Transition`. Raised after the move and inside the manager's lock, so a handler reading the
job sees the state the event announces.

`ControlJobTransition`: E94's thirteen, by number. `Created = 1`, `QueuedToRemoved = 2`,
`QueuedToSelected = 3`, `SelectedToQueued = 4`, `SelectedToExecuting = 5`,
`SelectedToWaitingForStart = 6`, `WaitingForStartToExecuting = 7`, `ExecutingToPaused = 8`,
`PausedToExecuting = 9`, `ExecutingToCompleted = 10`, `ActiveToStopped = 11`, `ActiveToAborted = 12`,
`CompletedToRemoved = 13`.

`ControlJobEventArgs`: `Job`. For `MovedToHead`.

`ControlJobChangedEventArgs`: `Job`, as it is now, and `Properties`, what was said. For `JobChanged`.

## Registration

Namespace `Microsoft.Extensions.DependencyInjection`. Extensions on `ISecsGemBuilder`.

| Method | What it adds |
| --- | --- |
| `AddControlJobs(Action<ControlJobManager>? configure = null)` | `ControlJobManager` (jobs queued in `configure`), `ControlJobEquipment`, `ControlJobObjectProvider` as an `IObjectProvider`, and handlers for S16F27 and for object services. |
| `AddControlJobHost()` | `ControlJobHost`, and object services with no objects. |

`AddControlJobs` composes with `AddCarrierEquipment` and
`AddSubstrateTracking`: all three providers answer, through `CompositeObjectProvider`.

## Outliving the process

| Member | Signature | Notes |
| --- | --- | --- |
| `ControlJobManager.Capture` | `ControlJobManagerSnapshot Capture()` | Jobs and queue together, under the lock, so they cannot disagree. |
| `ControlJobManager.Restore` | `ControlJobRestoreReport Restore(ControlJobManagerSnapshot snapshot)` | Into a manager with no jobs. Raises nothing. |

`ControlJobManagerSnapshot` holds `Jobs` (`IReadOnlyList<ControlJobSnapshot>`) and `Queue`
(`IReadOnlyList<string>`, in order). `ControlJobSnapshot` carries every `ControlJob` property.
`ControlJobRestoreReport`: `IsAccepted`, `Reason`, `Restored`, `Adjusted`, `Count`.

Only `Queued` survives as itself; a job that was in flight ends `Completed`, aborted. The table is
in the [README](README.md#outliving-the-process).
