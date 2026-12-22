# Barbatos.SecsGem.ControlJobs - API reference

Namespace `Barbatos.SecsGem.ControlJobs`. Concepts, the state diagram and the provenance warning
live in [`README.md`](README.md); this page is member-by-member.

- [`ControlJobManager`](#controljobmanager)
- [`ControlJob`](#controljob)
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
| `Current` | `ControlJob? { get; }` | The one that is selected, waiting or running. At most one: a machine runs one control job at a time. |
| `Create` | `ControlJobResult Create(string controlJobId, IReadOnlyList<string>? carriers = null, ControlJobStartMethod startMethod = Automatic, string processOrder = "", string processingSpecification = "")` | Starts a job `Queued`, at the back of the queue. Refused for a name already taken or an empty one. The carrier list is copied. |
| `Delete` | `ControlJobResult Delete(string controlJobId)` | Only a finished job. |
| `Find` | `ControlJob? Find(string controlJobId)` | |
| `Reorder` | `ControlJobResult Reorder(IReadOnlyList<string> controlJobIds)` | Every queued job exactly once; naming one twice, leaving one out, or naming one that is not in the queue is refused. |
| `Describe` | `ControlJobResult Describe(string controlJobId, IReadOnlyList<string>? carriers = null, ControlJobStartMethod? startMethod = null, string? processOrder = null, string? processingSpecification = null)` | Only while `Queued`. A `null` argument means "leave it", not "clear it". |
| `Command` | `ControlJobResult Command(string controlJobId, string command)` | Dispatches one of [`ControlJobCommands`](#the-commands). Any casing of a defined spelling; space around it is not trimmed. A command this library does not know is refused, not thrown. |
| `Command` | `ControlJobResult Command(string controlJobId, ControlJobCommand command)` | The same by number. |
| `MoveToHead` | `ControlJobResult MoveToHead(string controlJobId)` | Only a `Queued` job. Raises nothing. |
| `Select` | `ControlJobResult Select(string controlJobId)` | Only from `Queued`, and only when nothing else is selected, waiting or running. |
| `Deselect` | `ControlJobResult Deselect(string controlJobId)` | Only from `Selected` or `WaitingForStart`. Goes back to the **front** of the queue. |
| `MaterialReady` | `ControlJobResult MaterialReady(string controlJobId)` | The machine's own transition, only from `Selected`. Goes to `Executing` or `WaitingForStart` by `StartMethod`. |
| `Start` | `ControlJobResult Start(string controlJobId)` | Only from `WaitingForStart`. |
| `Pause` | `ControlJobResult Pause(string controlJobId)` | Only from `Executing`. |
| `Resume` | `ControlJobResult Resume(string controlJobId)` | Only from `Paused`. |
| `MaterialFinished` | `ControlJobResult MaterialFinished(string controlJobId)` | The machine's own ending, only from `Executing`. Completion `Completed`. |
| `JobStateChanged` | `event EventHandler<ControlJobStateChangedEventArgs>?` | After the move, inside the lock. |

`Abort`, `Stop` and `Cancel` have no method of their own: they arrive through `Command`, because
all three are one transition with three reasons. Abort and stop need a job that has run; cancel
needs one that has not.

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
| `Carriers` | `IReadOnlyList<string>` | E94's carrier input specification. Identifiers, deliberately not E87 objects. |
| `StartMethod` | `ControlJobStartMethod` | |
| `ProcessOrder` | `string` | E94's process order management, in the fab's own words. |
| `ProcessingSpecification` | `string` | The recipe or process job specification. |
| `IsFinished` | `bool` | `State is Completed`. |
| `IsActive` | `bool` | `Executing` or `Paused` - a paused job still owns its material. |

## The states

| Enum | Members |
| --- | --- |
| `ControlJobState` | `Queued`, `Selected`, `WaitingForStart`, `Executing`, `Paused`, `Completed` |
| `ControlJobCompletion` | `Completed`, `Aborted`, `Stopped`, `Cancelled` |
| `ControlJobStartMethod` | `Automatic`, `HostInitiated` |

One terminal state, with the reason beside it in `ControlJob.Completion`.

## `ControlJobResult`

`sealed class`. `IsAccepted` (`required bool`), `Error` (`ServiceError?`, from
`Barbatos.SecsGem.Objects`) and `Reason`, its text. `Error` is `null` when accepted, and on a host
when a refusal said nothing at all. On stream 14 the provider maps a refusal to `OBJACK = Error`.

## The commands

`ControlJobCommand : byte`: `Start = 1`, `Pause = 2`, `Resume = 3`, `Cancel = 4`, `Deselect = 5`,
`Stop = 6`, `Abort = 7`, `HeadOfQueue = 8` - the codes of `CTLJOBCMD`.

`ControlJobCommands`, `static class`: the same eight as `const string` for an object action -
`START` … `ABORT`, `HEADOFQUEUE` - and `SELECT`, this library's own.

`ControlJobCommandParameter(string name, SecsItem value)`: `Name`, and `CreateValue()`, a new item
that is the caller's to dispose. The value is copied; an empty name and a list are refused.

## `ControlJobEquipment`, `ControlJobHost`

`sealed class`es, the two ends of S16F27.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `ControlJobEquipment(ControlJobManager manager, ILogger<ControlJobEquipment>? logger = null)` | |
| `HandledMessages` | `static IReadOnlyList<(byte Stream, byte Function)>` | S16F27. |
| `AcceptCommandParameter` | `Func<string, ControlJobCommand, ControlJobCommandParameter, ServiceError?>? { get; set; }` | Asked before a command that has a parameter is performed. An error refuses it; so does having nobody here. |
| `HandleAsync` | `ValueTask HandleAsync(SecsTransaction, CancellationToken = default)` | |
| constructor | `ControlJobHost(HsmsConnection connection)` | |
| `CommandAsync` | `ValueTask<ControlJobResult> CommandAsync(string controlJobId, ControlJobCommand command, ControlJobCommandParameter? parameter = null, CancellationToken = default)` | A reply that cannot be read is a `SecsException`. |

## `ControlJobObjectProvider`

`sealed class : IObjectProvider` (from `Barbatos.SecsGem.Objects`). The job as an object.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `ControlJobObjectProvider(ControlJobManager manager)` | |
| `ControlJobType` | `const string` = `"ControlJob"` | |

| Message | What it does |
| --- | --- |
| S14F5 | Creates a job, `Queued`. Named from an `ObjID`, `ObjectID` or `ControlJobID` attribute, else by the machine - S14F6 carries the name back. An unknown attribute refuses the whole create; so does a value this end cannot read, with `Error` - an `ObjID` that is not text included, where the machine used to name the job itself; and so does any object type but `ControlJob`, an empty one included. |
| S14F7 | Deletes a finished job. `InvalidObjectInstance` for one nobody created, `Error` for one that is not over. |
| S14F9, S14F27 | `RCMD` goes to `ControlJobManager.Command` unchanged. `Successful`, or `Error` when the state refuses it. |
| S14F1, S14F19 | Reads `ObjID`, `State`, `Completion`, `CarrierInputSpec`, `StartMethod`, `ProcessOrderMgmt`, `ProcessingCtrlSpec`. A job that has not ended reads a zero-length `Completion`. |
| S14F3, S14F21 | Writes `CarrierInputSpec`, `StartMethod`, `ProcessOrderMgmt`, `ProcessingCtrlSpec`, through the manager, so only while the job is `Queued`. Everything else is `InvalidAttribute` and a value this end cannot read is `Error`, both checked before anything is written; the four are taken in one call or not at all. |
| S14F13, S14F15, S14F17 | The type, its instances - finished jobs included, until a host deletes them - and the attribute names. |

An object this provider does not have is **left out** of its answers rather than refused, so a
machine that also does E87 and E90 composes: each provider answers for its own objects, and
`ObjectServices` reports the rest as `InvalidObjectInstance`.

Tolerant read, exact write. `CarrierInputSpec` is written as a list and read from a list or from a
bare item, every entry a name; `StartMethod` is written as a name and read from a name or from 0 and
1 in any integer format. Anything else is not read.

## Events

`ControlJobStateChangedEventArgs`: `Job`, `Previous`, `Current`, and `Completion` - set on the one
transition that is an ending, `null` on every other. Raised after the move and inside the manager's
lock, so a handler reading the job sees the state the event announces.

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

Only `Queued` survives as itself; a job that was in flight ends `Completed`, cancelled when nothing
was processed and aborted when something was. The table is in the
[README](README.md#outliving-the-process).
