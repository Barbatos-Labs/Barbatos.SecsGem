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

A host's instruction to run some material: *these carriers, in this order, with that recipe*. The
state machine is how a host and a machine agree on whether it has started, whether it may be
paused, and whether it is over. It is the piece that turns E87's carriers and E90's substrates into
a lot somebody asked for.

## How a host reaches one

**One message commands it: S16F27**, with eight commands, and S16F28 says what was wrong. Everything
else is the job as an *object*: a host **creates** one with S14F5, **reads** it with S14F1,
**changes** a queued one with S14F3 and **forgets** a finished one with S14F7, through
[`Barbatos.SecsGem.Objects`](../Barbatos.SecsGem.Objects/README.md).

> **Check this against your host or machine before you use it.** The body of S16F27 and the eight
codes > of its command come from the [catalogue](../Barbatos.SecsGem.Catalog/README.md), where one
public source > prints them and no second one confirms them. Which state each command is allowed
from, and what the > attributes are called, is E94 as this library understands it, held by tests
alone; > [`ControlJobManager.cs`](ControlJobManager.cs) is the one file to change when a fab
disagrees.

## The state machine

```
Queued ---------- Select ------------------------------> Selected
Selected -------- Deselect ----------------------------> Queued
    |     ------- its material is ready, host-initiated > WaitingForStart
    |     ------- its material is ready, automatic -----> Executing

WaitingForStart - Start -------------------------------> Executing
Executing <----- Pause / Resume ----------------------> Paused

Executing ------- all its material is done ------------> Completed
Executing, Paused  Abort / Stop ----------------------> Completed
Queued, Selected, WaitingForStart   Cancel -----------> Completed
```

`Completed` is the only ending, and *how* it ended is `ControlJob.Completion` -
`Completed`, `Aborted`, `Stopped` or `Cancelled` - rather than four terminal states. Nothing is
reachable from it.

The difference between those four is the whole point. A job that worked through its material is not
a job somebody aborted; a job that was cancelled before it ran touched no material at all. A host
that only knew "finished" would chase wafers that were never loaded.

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

- **One job at a time.** A job cannot be selected while another is selected, waiting or running.
  Two selected jobs are two things believing they own the material, which is the difference between
  a queue and a race.
- A job can only be **started** from `WaitingForStart`, **paused** from `Executing` and **resumed**
  from `Paused`.
- A job can only be **cancelled** before it has run, and only **aborted** or **stopped** after it
  has. That is E94 keeping the record honest.
- A **finished** job cannot be moved at all, and the ending it has is the ending it keeps.
- A **running** job cannot be deselected: it is stopped or aborted, which says *why*. Deselecting
  would leave material half processed with nothing recording it.
- Only a **finished** job can be deleted. Deleting a live one would leave its material with nothing
  to account for it.
- A queued job can be **changed**; a selected one cannot. Changing the material under a job whose
  carriers are already arriving is the kind of edit that loses wafers.
- A **reorder** must name every queued job exactly once - one that left a job out would be a
  deletion wearing a reorder's clothes. **Head of queue** moves one queued job to the front.

`MaterialReady` is the machine's own transition, not a host command, and the one place
`StartMethod` decides anything: an automatic job starts there, a host-initiated one waits. What
*calls* it is the application, or
[`Barbatos.SecsGem.MaterialFlow`](../Barbatos.SecsGem.MaterialFlow/README.md) on a machine that
also implements E87 - see below.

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
usually it is left empty, because a control job arrives as an S14F5. `AddControlJobHost()` is the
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

**A command may carry one parameter**, and no public source says which there are. A machine that has
some takes them in `ControlJobEquipment.AcceptCommandParameter`; with nobody there a command that
carries one is refused, because performing it would tell the host it was obeyed. The message is
printed with exactly one parameter and one error, and does not say what stands there when there is
none. This library sends the pair with both items empty and reads an empty list the same way.

The rest of a job's life, on stream 14:

```csharp
// Queue it - S14F5. The machine names it, unless the host asked for a name.
var created = await objects.CreateAsync("ControlJob",
[
    new ObjectAttribute { Name = "ObjID", Value = SecsItem.A("CJ-1") },
    new ObjectAttribute { Name = "CarrierInputSpec", Value = SecsItem.L(SecsItem.A("CAR-001")) },
    new ObjectAttribute { Name = "StartMethod", Value = SecsItem.A("HostInitiated") },
    new ObjectAttribute { Name = "ProcessingCtrlSpec", Value = SecsItem.A("RECIPE-A") },
]);

// It can be driven there as well - S14F9.
await objects.ActAsync(created.ObjectId, "ControlJob", ControlJobCommands.Select);
await objects.ActAsync(created.ObjectId, "ControlJob", ControlJobCommands.Start);

// Watch it - S14F1.
await objects.GetAttributesAsync(created.ObjectId, "ControlJob", ["State", "Completion"], values =>
{
    foreach (var attribute in values.Attributes)
    {
        Console.WriteLine($"{attribute.Name} = {attribute.Value.GetString()}");
    }
});

// Several at once - S14F27, which carries no object type at all.
await objects.ActAsync(["CJ-1", "CJ-2"], ControlJobCommands.Stop);

// Forget it, once it is over - S14F7.
await objects.DeleteAsync("CJ-1", "ControlJob");
```

Attributes: `ObjID`, `State`, `Completion`, `CarrierInputSpec`, `StartMethod`, `ProcessOrderMgmt`,
`ProcessingCtrlSpec`. A host discovers them with S14F17 rather than assuming them - with E94's
spelling unverifiable here, that is the only honest answer.

A job that has not ended says so with a **zero-length** `Completion`, not with a word that would
read as an ending.

**States are readable and not writable.** The settable attributes are `CarrierInputSpec`,
`StartMethod`, `ProcessOrderMgmt` and `ProcessingCtrlSpec`, and only while the job is `Queued`;
everything else is refused with `InvalidAttribute`. A host that could write `State` would start a
job by saying it had started.

**A value nobody can read refuses the set, and the create.** A `CarrierInputSpec` of n is n carriers,
so one entry that is not a name is `Error`; it used to be left out, and a list of one number emptied
the job of its material. A `StartMethod` that is neither of the two is `Error` as well; it used to be
`Automatic`, so a host that misspelt `HostInitiated` had a job that started by itself. Leaving the
attribute out of a create still means `Automatic`, and a zero-length list still means no carriers.

A refusal of an object action comes back as `OBJACK = Error`, which cannot say which state refused.
The reason stays on the equipment side, in `ControlJobResult.Reason`, where a log can have it.
S16F28 carries it to the host, which is why S16F27 is the better way to command a job.

## Commands

`ControlJobCommand` has the eight codes of `CTLJOBCMD`: start, pause, resume, cancel, deselect,
stop, abort and head of queue.

An object action is named with text, and no public source says which text. `ControlJobCommands`
spells the same eight in capitals, as `CTLJOBCMD` names them, and adds `SELECT`, which is this
library's own: a machine selects the next job by itself, and a host that wants another one first
moves it to the head of the queue. Casing is forgiven and surrounding space is not. A word or a
number the manager does not know is refused.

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
[`Barbatos.SecsGem.MaterialFlow`](../Barbatos.SecsGem.MaterialFlow/README.md)'s, which depends on
both and on neither's behalf. That is where `MaterialReady` and `MaterialFinished` get called
from on a machine that has both, and where the questions E94 cannot answer - whether an
identifier names a carrier at
all, whether a verified carrier has to be at a port, what a stopped carrier does to a lot - are
options rather than guesses. Nothing in *this* package knows E87 exists, which is the property
that makes the join possible at all.

## Events

```csharp
manager.JobStateChanged += (_, args) =>
{
    if (args.Current is ControlJobState.Completed)
    {
        _ = equipment.TriggerEventAsync(ControlJobCompletedEvent);   // the CEID is the machine's
    }
};
```

E94 defines collection events for these transitions, and this is where they come out. As with E87
and E90, this package does not publish them: a `CEID` belongs to the equipment that defines it, and
nothing here can know which number a machine gave to "control job completed". The completion rides
along on the one transition that is an ending, so a handler needs no second lookup.

## Outliving the process

```csharp
var snapshot = jobs.Capture();
// ... the machine restarts ...
var report = jobs.Restore(snapshot);
```

A job's definition is a host instruction, so all of it comes back - the carriers it names, the
start method, the process order, the recipe - and so does **the order of the queue**, which is the
whole reason a queue is worth writing down: a machine that came back with its lots in a different
order would run the wrong one next.

### A lot that was running does not come back running

`Queued` is the one state a restart can honestly keep. Everything else was in flight when the power
went, and E94 has exactly one ending with the reason recorded beside it - so that is where those go,
and the reason carries the difference:

| It was | It comes back | Because |
| --- | --- | --- |
| `Queued` | `Queued` | it has not started, and it is still wanted |
| `Selected`, `WaitingForStart` | `Completed` · `Cancelled` | material was being brought in and nothing was processed, which is what cancelled means in E94 |
| `Executing`, `Paused` | `Completed` · `Aborted` | part of the lot went through, and the record has to say so |
| `Completed` | itself, with its own completion | history, not a claim about now |

Putting an interrupted lot back in the **queue** would be worse than either: it would lose the fact
that some of the material has already been through, and a host reading `Queued` would reasonably
expect a fresh lot. A host reading `Aborted` knows to look.

Only jobs that really are queued go back in the queue, nothing is raised while restoring - a host
that heard "CJ-1 completed, aborted" as a transition would believe the machine had just aborted a
lot - and a manager that already has jobs refuses.

## What is not here yet

- **S14F5's relation to process jobs.** A control job names carriers and a specification in the
  fab's own words; which [process jobs](../Barbatos.SecsGem.ProcessJobs/README.md) it runs is not
  modelled.
- **A pause event.** E94 lets a host nominate an event that pauses a job when it happens; here a
  pause is something somebody asks for. The hook is there - handle the collection event and call
  `Pause` - and it is a few lines in an application that has a GEM layer, which is the same shape
  the events below have.
- **E30 remote commands** as a second way in. A GEM machine may also accept `PP-SELECT`, `START`
  and `STOP` over S2F41; mapping those onto this manager is a few lines in an application that has
  both.
- Writing the snapshot anywhere. `Capture` hands back a plain object and this package depends on no
  serializer; where it goes is the application's.

## Documentation

- Concepts and worked examples: this file.
- Member-by-member reference: [`API-REFERENCE.md`](API-REFERENCE.md).
- Repository overview: [Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

## Status

Version 0.1.0 - the public surface is still settling. See the roadmap in the
[repository README](https://github.com/Barbatos-Labs/Barbatos.SecsGem#roadmap).
