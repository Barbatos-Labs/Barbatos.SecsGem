# Barbatos.SecsGem.ControlJobs

Control job management - **SEMI E94** - for **.NET 8, 9 and 10**: the control job object, the state
machine E94 gives it, and the commands that drive it. Enforced, with a refusal that names the state
that refused it.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern, allocation-conscious SECS-II / HSMS-SS / GEM stack
> for .NET 8, 9 and 10.

## Install

```
dotnet add package Barbatos.SecsGem.ControlJobs
```

Depends on `Barbatos.SecsGem.Objects` and `Barbatos.SecsGem.Hsms`. **Not on GEM, not on E87 and not
on E90**: a machine can run control jobs over whatever material model it already has, and a package
that insisted on carriers would be useless to a machine that does not implement them.

## What a control job is

A host's instruction to run some process jobs: *these, in this order, over the material in those
carriers, and put it there afterwards*. The state machine is how a host and a machine agree on
whether it has started, whether it may be paused, and whether it is over. It is the piece that turns
E87's carriers and E90's substrates into a lot somebody asked for.

## How a host reaches one

**One message commands it: S16F27**, with eight commands, and S16F28 says what was wrong. Everything
else is the job as an *object*: a host **creates** one with S14F9, **reads** it with S14F1,
**changes** a queued one with S14F3 and **forgets** a finished one with S14F11, through
[`Barbatos.SecsGem.Objects`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Objects/README.md).

> **Check this against your host or machine before you use it.** The body of S16F27 and the eight
> codes of its command come from the [catalogue](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Catalog/README.md), where two
> public sources print both; neither is SEMI E5. The attributes, their shapes and their codes are
> what the manuals of two equipment suites print, and so are the transitions below, the state each
> command is allowed from and the one parameter a command has; neither manual is SEMI E94.
> [`ControlJobManager.cs`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.ControlJobs/ControlJobManager.cs) is the one file to change when a fab disagrees.

## The state machine

```
Queued ---------- Select, for the head of the queue ---> Selected
Selected -------- Deselect ----------------------------> Queued, and the next one is Selected
    |     ------- its material is ready, host-initiated > WaitingForStart
    |     ------- its material is ready, automatic -----> Executing

WaitingForStart - Start -------------------------------> Executing
Executing <----- Pause / Resume ----------------------> Paused

Executing ------- all its material is done ------------> Completed
Selected, WaitingForStart, Executing, Paused   Abort / Stop --> Completed
Queued   Cancel / Abort / Stop -----------------------> gone
Completed         Delete, once its material has left --> gone
```

`Completed` is the only ending of a job that was selected, and *how* it ended is
`ControlJob.Completion` - `Completed`, `Aborted` or `Stopped` - rather than three terminal states.
The fourth completion, `Cancelled`, is only for a job that was still queued.

The difference between those four is the whole point. A job that worked through its material is not
a job somebody aborted. A host that only knew "finished" would chase wafers that were never loaded.

**A queued job that is ended is gone.** E94 has no state for it: it leaves the queue and there is no
such job, so its name is free at once and there is nothing to delete. `JobStateChanged` says that it
is gone and how it ended, and that is the only place a cancelled job is seen.

## What "enforced" means

```csharp
var manager = new ControlJobManager();

manager.Create("CJ-1", ["CAR-001", "CAR-002"], ControlJobStartMethod.HostInitiated);

var tooEarly = manager.Start("CJ-1");

// "control job 'CJ-1' is Queued; only one that is WaitingForStart can be started."
Console.WriteLine(tooEarly.Reason);

manager.Select("CJ-1");          // chosen to run next; its carriers are being brought in
manager.MaterialReady("CJ-1");   // the machine's own transition - now WaitingForStart
manager.Start("CJ-1");           // and now allowed
```

The rules this package keeps:

- **The head of the queue is next.** Only that job can be selected, and `SelectNext` selects it
  whichever it is. A machine that wants another one first moves it there, and the host is told.
- **One job runs, and one is selected to run next.** The next lot can be brought while this one runs, and
  no third job is selected meanwhile. See [below](#the-next-lot-while-this-one-runs).
- A job can only be **started** from `WaitingForStart`, **paused** from `Executing` and **resumed**
  from `Paused`.
- A job can only be **cancelled** while it is queued. It can be **stopped** or **aborted** until it
  is over.
- A **finished** job cannot be moved at all, and the ending it has is the ending it keeps.
- Only a `Selected` job can be **deselected**. It goes to the head of the queue and the job that was
  there is selected instead. One that has gone on from there is stopped or aborted.
- Only a **finished** job or a **queued** one can be deleted. Deleting one in between would leave
  its material with nothing to account for it. Deleting a queued job calls it off.
- A **full queue** takes no more jobs, on a machine that says in `QueueSpace` how many it holds.
- A job can be **changed** while it is not `Executing`: see [below](#until-when-a-job-can-be-changed).
- A **reorder** must name every queued job exactly once - one that left a job out would be a
  deletion wearing a reorder's clothes. **Head of queue** moves one queued job to the front.

`Queue` and `AvailableQueueSpace` are what E94 calls `QueuedCJobs` and `QueueAvailableSpace`, and a
machine that has GEM usually has a status variable for each. `ControlJobVariables` makes the values:

```csharp
var variables = new ControlJobVariables(manager);

model.AddStatusVariable(5402, "QueuedCJobs", variables.QueuedCJobs)
     .AddStatusVariable(5403, "QueueAvailableSpace", variables.QueueAvailableSpace);
```

`MaterialReady` is the machine's own transition, not a host command, and the one place
`StartMethod` decides anything: an automatic job starts there, a host-initiated one waits. What
*calls* it is the application, or
[`Barbatos.SecsGem.MaterialFlow`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.MaterialFlow/README.md) on a machine that
also implements E87 - see below.

### The next lot while this one runs

```csharp
manager.SelectNext();            // CJ-1
manager.MaterialReady("CJ-1");   // Executing

manager.SelectNext();            // CJ-2, whose carriers can come now
manager.MaterialReady("CJ-2");   // accepted, and still Selected: there is no room for it yet

manager.MaterialFinished("CJ-1"); // Completed, and CJ-2 is Executing
```

A job whose material is ready goes on by itself when another one is over, and `IsMaterialReady` says that
it has been waiting. A machine that runs several lots at a time says how many in `ConcurrentJobs`, and as
many again can be selected. One that waits for its start or is paused counts among those that run, because
its material is in the machine. One that is over does not, though it is there until somebody deletes it.

`CurrentJobs` has them all, and `Current` the first of them. One of the two manuals has this setting, with
one selected and one running for each. The other has an event for the last selected job having started, so
that a host can let the next be selected; here that is a handler of `JobStateChanged` which finds nobody
`Selected` in `CurrentJobs`.

Thread safety: one lock around every transition, with the event raised inside it after the state
has moved. A handler reading the job sees the state the event announces, and must not call back in.

## Over the wire

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddControlJobs()
    .RunAsHostedService();
```

That registers the manager, S16F27, the object provider and the primaries of object services.
`AddControlJobs(configure)` takes a callback for a machine that keeps its queue across a restart;
usually it is left empty, because a control job arrives as an S14F9. `AddControlJobHost()` is the
other end.

```csharp
var result = await host.CommandAsync("CJ-1", ControlJobCommand.Start);

if (!result.IsAccepted)
{
    // 17 control job 'CJ-1' is Queued; only one that is WaitingForStart can be started.
    Console.WriteLine(result.Error);
}
```

The code is one of `ServiceErrorCodes` in `Barbatos.SecsGem.Objects`: `UnknownObjectInstance` for a
job nobody created, `CommandNotValidForState`, `InvalidCommand` for a number with no name,
`SyntaxError` for a message this end could not read, which performs nothing.

**A cancel, a stop and an abort say what becomes of the process jobs**, in the one parameter that
the manuals print: `Action`, which is `SaveJobs` (0) or `RemoveJobs` (1).

```csharp
await host.CommandAsync("CJ-1", ControlJobCommand.Stop, ControlJobAction.SaveJobs);
```

This package has no process jobs, so it reads the action, refuses it with any other command, and
hands it on in `ControlJob.Action`. The name is read in upper or lower case, and the value as a
number or as its word, which one of the manuals also takes. One of them has the parameter as
required with these three commands: a host that means nothing by it still has to say something
there.

**A machine may have a parameter of its own**, and takes it in
`ControlJobEquipment.AcceptCommandParameter`; with nobody there a command that carries one is
refused, because performing it would tell the host it was obeyed. The message is printed with
exactly one parameter and one error, and does not say what stands there when there is none. This
library sends the pair with both items empty and reads an empty list the same way.

The rest of a job's life, on stream 14:

```csharp
// Queue it - S14F9. The machine names it, unless the host asked for a name.
var created = await objects.CreateAsync("ControlJob",
[
    new ObjectAttribute { Name = "ObjID", Value = SecsItem.A("CJ-1") },
    new ObjectAttribute { Name = "CarrierInputSpec", Value = SecsItem.L(SecsItem.A("CAR-001")) },
    new ObjectAttribute { Name = "StartMethod", Value = SecsItem.Boolean(false) },
    new ObjectAttribute
    {
        // Each process job, its control rules and its output rules.
        Name = "ProcessingCtrlSpec",
        Value = SecsItem.L(SecsItem.L(SecsItem.A("PJ-1"), SecsItem.L(), SecsItem.L())),
    },
]);

// Watch it - S14F1.
await objects.GetAttributesAsync("ControlJob", "CJ-1", ["State"], values =>
{
    Console.WriteLine((ControlJobState)values.Attributes[0].Value.FirstValueOrDefault<byte>());
});

// Forget it, once it is over or while it is queued - S14F11.
await objects.DeleteAsync(created.ObjectSpecification);
```

| Attribute | Format | |
| --- | --- | --- |
| `State` | `U1` | `ControlJobState`, 0 to 5 |
| `StartMethod` | `BOOLEAN` | True starts by itself, false waits for a host. Said when the job is created, and not changed after |
| `ProcessingCtrlSpec` | list of `{PRJobID, {{name, value}…}, {{MaterialStatus, value}…}}` | The process jobs, each with its control rules and its output rules. At least one |
| `CarrierInputSpec` | list of `A` | The carriers its material comes in |
| `ProcessOrderMgmt` | `U1` | `ControlJobProcessOrder`: 1 as material arrives, 2 as the machine finds best, 3 as listed |
| `MtrlOutSpec` | list of `{source, destination}` | Slot for slot, each side `{CarrierID, {slot…}}` or an empty list. None is everything back where it came from |
| `MtrlOutByStatus` | list of `{MaterialStatus, destination}` | Where material goes by what became of it. No slots is any slot |
| `PauseEvent` | list of `U4` | The collection events that pause it. See [below](#the-events-it-pauses-at) |
| `DataCollectionPlan` | `A` | |
| `CurrentPRJob` | list of `A` | The process jobs the machine has taken up and not finished. Only [where it says so](#how-far-its-process-jobs-are) |
| `PRJobStatusList` | list of `{PRJobID, U1 PRJobState}` | How far each of its process jobs is. The same |
| `Completion` | `A` | **This library's own**: how it ended, as a word. Zero-length until it has |

**States are readable and not writable.** `State` and `Completion` are the machine's: a host that
could write `State` would start a job by saying it had started. `StartMethod` is given in a create
and is read-only after it. The rest can be set [until the job runs](#until-when-a-job-can-be-changed).

**A create names the process jobs.** One without `ProcessingCtrlSpec` is `InsufficientParameters`,
and an empty one `InvalidAttributeValue`; everything else has a default. The process jobs need not
exist yet. This package has none, so a machine that wants them there, or knows which rules it can
follow, says so in `ControlJobManager.CheckProperties`, and its error is the one the host is given.
It is asked outside the manager's lock, so it may ask another manager.

**A set or a create is taken whole or not at all**, and refused where a value cannot be read. A list
of n is n, so one entry that is not what it should be refuses all of it.

**A rule's value is kept as it was sent**, format included, and goes back out the same. This package
acts on none of it: which rules there are, and what a material status means, are the machine's.
`MtrlOutSpec` and `MtrlOutByStatus` become the destinations of wafers in
[`MaterialFlow`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.MaterialFlow/README.md), for a machine that tracks them.

One of the two manuals spells `MtrlOutByStatus` with a small b, and names are compared exactly: a
host written for that spelling is told that there is no such attribute.

What the manager refuses is the error the host is given, code and sentence, on S14F4, S14F10 and
S14F12 as on S16F28.

**Stream 14 does not command a job.** It has nothing to say "start" with; S16F27 does.

## Commands

`ControlJobCommand` has the eight codes of `CTLJOBCMD`: start, pause, resume, cancel, deselect,
stop, abort and head of queue. There is none for select: a machine selects the next job by itself,
and a host that wants another one first moves it to the head of the queue.
`ControlJobManager.Select` is the machine's own.

## With the process jobs

By itself a stop ends the job at once, because nobody here can say what is still running. E94 says
more: the control job is over when the process jobs that were running have ended. Set
`ControlJobManager.EndsWithItsProcessJobs`, and a stop or an abort is kept in `ControlJob.Ending`,
the job stays in the state it was in, and `ProcessJobsFinished` ends it. Meanwhile only an abort is
taken, and `MaterialFinished` is refused, because it is the process jobs that say when the lot is
done.

[`Barbatos.SecsGem.MaterialFlow`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.MaterialFlow/README.md) does all of it on a
machine that has E40's jobs: `AddControlJobProcessBridge()`. It takes the commands through
`ControlJobEquipment.PerformCommand`, which is there for a machine that does it another way.

## With E87 and E90

A machine that does all three calls all three, and stream 14 answers for carriers, load ports,
substrates, substrate locations and control jobs together:

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddCarrierEquipment(manager => manager.AddPort(1))
    .AddSubstrateTracking(tracker => tracker.AddLocation("SLOT-1"))
    .AddControlJobs()
    .RunAsHostedService();
```

Three providers, one stream, one connection. `ControlJob.Carriers` is a list of plain strings
rather than E87 carrier objects, deliberately: a machine can run control jobs over whatever
material model it has, and a package that insisted on E87 would be useless to one that does not
implement it.

Correlating the two is therefore not this package's business - but it is
[`Barbatos.SecsGem.MaterialFlow`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.MaterialFlow/README.md)'s, which depends on
both and on neither's behalf. That is where `MaterialReady` and `MaterialFinished` get called
from on a machine that has both, and where the questions E94 cannot answer - whether an
identifier names a carrier at
all, whether a verified carrier has to be at a port, what a stopped carrier does to a lot - are
options rather than guesses. Nothing in *this* package knows E87 exists, which is the property
that makes the join possible at all.

## Until when a job can be changed

`Describe` changes what a job is for, and S14F3 goes through it. What the Mitsubishi manual prints is
the rule here: anything while the job is not `Executing` or over, and `MtrlOutSpec` also while it is
`Executing`. To change more of a job that runs, pause it.

| | `Queued`, `Selected` | `WaitingForStart` | `Executing` | `Paused` |
| --- | --- | --- | --- | --- |
| `MtrlOutSpec` | any | any | a destination that was left empty | a destination that was left empty |
| `CarrierInputSpec` | any | one more, and none less | no | one more, and none less |
| the other five | any | any | no | any |

The refusal is `CommandNotValidForState`, and `VerificationError` for an output that changes more than an
empty destination. The manual has that rule of the output before the job runs as well, where nothing has
been sent anywhere yet, and this library does not. That a carrier which has come in for a job cannot be taken
from it is this library's own, and so is refusing a job that is being ended.

`JobChanged` says that it happened, and what was said. A machine that has asked for the carriers of a
selected job looks at them again: one that is given a new carrier waits for `MaterialReady` once more.

## How far its process jobs are

This package has no process jobs, so `CurrentPRJob` and `PRJobStatusList` are there once a machine says
what becomes of one:

```csharp
manager.ProcessJobStatus = processJobId => processJobs.Find(processJobId) is { } job
    ? new ControlJobProcessStatus(job.StateCode, job.IsFinished)    // Barbatos.SecsGem.ProcessJobs
    : null;
```

[`MaterialFlow`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.MaterialFlow/README.md) does that by itself. Without it a host is told
that there are no attributes of those names: an empty list would tell it that nothing runs. A process job
that the machine does not have is left out of both, as the Mitsubishi manual says. So is one that a control
job let go of when it ended, which may be running for another by now.

That manual has both attributes, and the state in `U1`. Keithley's has `PRJobStatusList` alone, with the
state in `I4`.

## The events it pauses at

A host names collection events in `PauseEvent`, and the job is paused when one of them happens. This
package sees no collection event, so a machine tells it of each. With
[`Gem`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Gem/README.md) that is one line, and another says which there are:

```csharp
equipment.EventOccurred += (_, happened) => manager.PauseOnEvent(happened.EventId);
manager.KnowsEvent = equipment.Model.Events.ContainsKey;
```

A job that is not running is left as it is, and so is one that is being ended. `Resume` lets it go on, and
the next event of that number pauses it again. Whether a host has enabled the event has nothing to do with
it: the Mitsubishi manual says that `CEED` is ignored here.

An event that the machine does not have is `VerificationError`, and so is one named twice. A manager whose
`KnowsEvent` nobody set takes any number, and one that is no event never pauses anything.

## Events

```csharp
manager.JobStateChanged += (_, args) =>
{
    // 1 created ... 3 selected ... 10 completed, 11 stopped, 12 aborted, 13 gone
    var ceid = 5400u + (uint)args.Transition;                        // the CEIDs are the machine's
    reports.Writer.TryWrite((ceid, args.Job.ControlJobId));
};
```

E94 numbers its thirteen transitions, and an equipment maker's manual usually has a collection event
for each, named by the number. `Transition` is that number. As with E87 and E90, this package does
not publish them: a `CEID` belongs to the equipment that defines it. The event is raised inside the
manager's lock, so put it on a queue with the job's name and send from somewhere else: `Barbatos.SecsGem.Gem`
takes [what an event is about](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Gem/README.md#an-event-says-what-it-is-about) with the event.

`Previous` is `null` for a job that has just been created, and `Current` is `null` for one that is
gone. `Completion` says how the job ended, once it has.

`MovedToHead` is raised when a job was put at the head of the queue. That is no transition, and one
of the two manuals has a collection event for it, because nothing else says that the order has
changed. `JobChanged` is raised when what a job is for was changed, with what was said.

## Outliving the process

```csharp
var snapshot = jobs.Capture();
// ... the machine restarts ...
var report = jobs.Restore(snapshot);
```

A job's definition is a host instruction, so all of it comes back - the carriers it names, the start
method, the process jobs with their rules and order, where the material goes - and so does **the
order of the queue**, which is the whole reason a queue is worth writing down: a machine that came
back with its lots in a different order would run the wrong one next.

### A lot that was running does not come back running

`Queued` is the one state a restart can honestly keep. Everything else was in flight when the power
went, and E94 has exactly one ending with the reason recorded beside it - so that is where those go:

| It was | It comes back | Because |
| --- | --- | --- |
| `Queued` | `Queued` | it has not started, and it is still wanted |
| anything between, being ended or not | `Completed` · `Aborted` | it had been taken up and nobody finished it. Cancelled is only for a job that was still queued |
| `Completed` | itself, with its own completion | history, not a claim about now |

Putting an interrupted lot back in the **queue** would be worse than either: it would lose the fact
that some of the material has already been through, and a host reading `Queued` would reasonably
expect a fresh lot. A host reading `Aborted` knows to look.

Only jobs that really are queued go back in the queue, nothing is raised while restoring - a host
that heard "CJ-1 completed, aborted" as a transition would believe the machine had just aborted a
lot - and a manager that already has jobs refuses.

## What is not here yet

- **Running the process jobs it names.** `ControlJob.Processing` and `ProcessOrder` say which and in
  what order; taking them up is the machine's, with
  [`MaterialFlow`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.MaterialFlow/README.md) or without.
- **Deleting a job once its material has left.** E94 has the machine do that by itself, and what the
  material is, is not known here: `Barbatos.SecsGem.MaterialFlow` does it for a machine with carriers.
  Elsewhere `Delete` is the call, and its event is the thirteenth transition.
- **E30 remote commands** as a second way in. A GEM machine may also accept `PP-SELECT`, `START`
  and `STOP` over S2F41; mapping those onto this manager is a few lines in an application that has
  both.
- Writing the snapshot anywhere. `Capture` hands back a plain object and this package depends on no
  serializer; where it goes is the application's.

## Documentation

- Concepts and worked examples: this file.
- Member-by-member reference: [`API-REFERENCE.md`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.ControlJobs/API-REFERENCE.md).
- Repository overview: [Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

## Status

The public API may still change while the version is 0.x. What each version brings is in the
[changelog](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/CHANGELOG.md).
