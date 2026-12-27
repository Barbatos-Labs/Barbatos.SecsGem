# Barbatos.SecsGem.ProcessJobs

Processing management - **SEMI E40** - for **.NET 8, 9 and 10**: the process job, its nine states
and the eighteen numbered transitions between them, and SECS-II **stream 16** at both ends. Every
transition is enforced, and every refusal names the state that refused it.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern, allocation-conscious SECS-II / HSMS-SS / GEM stack
> for .NET 8, 9 and 10.

> **Check this against your host or machine before you use it.** The messages are those of the
> [catalogue](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Catalog/README.md), where two public sources print every body this
> package sends; neither is SEMI E5. The state machine and its eighteen numbered transitions are
> what two equipment vendors' manuals print of E40; neither is E40 itself.

## Install

```
dotnet add package Barbatos.SecsGem.ProcessJobs
```

Depends on `Barbatos.SecsGem.Objects` and `Barbatos.SecsGem.Hsms`. **Not on GEM, E87, E90 or
E94**: a machine can run process jobs over whatever material and lot model it already has.

## What a process job is

One piece of work: *this material, through this recipe, once*. A control job (E94) is a host
asking for a lot to run; a process job is the machine actually running part of it. They are
separate standards because a lot can be several jobs, a job can outlive the reason it was asked
for, and a tool with four chambers runs four jobs at a time while running one lot.

## The state machine

```
Queued ---------- the machine takes it up ------------> SettingUp
SettingUp ------- set up, host-initiated -------------> WaitingForStart
    |      ------ set up, starts by itself -----------> Processing

WaitingForStart - START ------------------------------> Processing
Processing ------ its material is all processed ------> ProcessComplete

executing ------- PAUSE -------> Pausing -------------> Paused
Pausing, Paused - RESUME -----------------------------> where it was paused
executing, Pausing, Paused ------------ STOP ---------> Stopping ---> ProcessComplete
executing, Pausing, Paused, Stopping -- ABORT --------> Aborting ---> ProcessComplete

Queued ---------- CANCEL, STOP, ABORT or a dequeue ---> gone
ProcessComplete - its material has left --------------> gone
```

*Executing* is E40's word for `SettingUp`, `WaitingForStart` and `Processing` together. A pause
holds a job wherever it was executing, `ProcessJob.PausedFrom` says where that was, and a resume
puts it back there: a job paused while its recipe was going down goes on being set up, and has not
started.

The nine states and their numbers are `PRSTATE`'s: `U1`, with code 5 reserved, so `ProcessJobState`
has a gap where 5 would be. They go on the wire in S16F20.

`ProcessComplete` is the only ending, with how it ended in `ProcessJob.Completion` - `Completed`,
`Stopped`, `Aborted` or `Cancelled`, which are this library's four names for a thing no item says.
`Cancelled` is a job that was taken out of the queue. The manager no longer has that one, and it is
only in the event that says so.

### The transient states are states, not moments

`Pausing`, `Stopping` and `Aborting` are where this reading of E40 does most of its work. A machine
asked to pause has to reach a point where pausing is safe, and the interval between the command and
that point is the one a host most wants to see. So a pause lands in `Pausing` and only the machine
takes it further:

```csharp
manager.Pause("PJ-1");            // Pausing - the command was accepted, not completed
manager.PauseComplete("PJ-1");    // Paused  - the machine says it is there
```

A transient state leaves either that way or by being overtaken: a **stop may overtake a pause**, and
an **abort may overtake either**, because a tidy stop that hangs is exactly when somebody reaches
for the other kind. A resume may take back a pause that has not landed yet.

## What "enforced" means

```csharp
var manager = new ProcessJobManager { JobSpace = 4 };   // how many jobs this tool holds

manager.Create(new ProcessJobDefinition
{
    ProcessJobId = "PJ-1",                                               // null has the machine name it
    RecipeId = "RECIPE-7",
    Material = ProcessJobMaterial.InCarriers(new ProcessJobCarrier("CAR-001", [1, 2, 3])),
    StartsAutomatically = true,
});

var tooEarly = manager.Start("PJ-1");

// "process job 'PJ-1' is Queued; only one that is WaitingForStart can be started."
Console.WriteLine(tooEarly.Reason);

manager.BeginSetup("PJ-1");       // the machine takes it up: recipe down, material in
manager.SetupComplete("PJ-1");    // and it starts itself
manager.MaterialProcessed("PJ-1");
```

The rules this package keeps:

- A job starts only from `WaitingForStart`, pauses only while it is executing, resumes only from a
  pause, and only the machine finishes a pause, a stop or an abort.
- A job is **cancelled** only while it is queued. Once the machine has taken it up it is **stopped
  or aborted**, because there is something to undo: a recipe loaded, material on its way.
- A **queued** job that is cancelled, dequeued, stopped or aborted is gone at once. Nothing of it
  had begun, so there is nothing to wait for.
- A job that is **over** cannot be moved at all, and keeps the ending it has until `Remove`, which
  the machine calls when the material has left.
- A **create** is refused for an empty name, no recipe, a name already taken, a machine already
  holding `JobSpace` jobs, and whatever `CheckDefinition` objects to - a recipe the machine does not
  have, say.
- A **reorder** must name every queued job exactly once.

What may still be changed, and until when:

| What | Until |
| --- | --- |
| the recipe and the recipe method - `Describe` | the machine takes the job up |
| the material - `BindMaterial`; who starts it - `SetStartMethod` | setup is complete |
| recipe variables - `SetRecipeVariables` | the job is being stopped or aborted, or is over |
| the events it pauses on - `SetPauseEvents` | the job is over |

Recipe variables need a job whose method is `WithVariableTuning`; one that runs its recipe as it is
takes none, at its creation or later. All of a call's variables are set or none is.

**The events it pauses on are the machine's to tell**, because this package sees none. With
[`Gem`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Gem/README.md) that is one line, and another says which there are:

```csharp
equipment.EventOccurred += (_, happened) => manager.PauseOnEvent(happened.EventId);
manager.KnowsEvent = equipment.Model.Events.ContainsKey;
```

`PauseOnEvent` is `Pause` for each executing job that names the event, and answers with their names. The
machine calls `PauseComplete` for them when it has got there, as after any pause. An event the machine does
not have is refused with `ParametersImproperlySpecified`, at a create and in `SetPauseEvents`.

`JobSpace` is `null` by default, which is "no stated limit" and is told to a host as 65535, the most
its item holds. **And no "one at a time"**: E94's manager refuses to select a second control job,
and nothing here refuses a second process job, because a four-chamber tool runs four.

## Stream 16, both ends

```csharp
// The machine
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddProcessJobEquipment(manager => manager.JobSpace = 4)
    .RunAsHostedService();

// The host
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddProcessJobHost()
    .RunAsHostedService();
```

Eleven transactions start at the host:

| Out | In | What | On `ProcessJobHost` |
| --- | --- | --- | --- |
| S16F1 | S16F2 | may I send a long message? | `InquireAsync` |
| S16F3 | S16F4 | create a job the machine names | `CreateUnnamedAsync` |
| S16F5 | S16F6 | a command, with parameters | `CommandAsync` |
| S16F11 | S16F12 | create a job, with a name, slots and pause events | `CreateAsync` |
| S16F15 | S16F16 | create several | `CreateAllAsync` |
| S16F17 | S16F18 | take jobs out of the queue | `DequeueAsync` |
| S16F19 | S16F20 | every job and its state | `ListAsync` |
| S16F21 | S16F22 | how many more jobs there is room for | `GetSpaceAsync` |
| S16F23 | S16F24 | set recipe variables | `SetRecipeVariablesAsync` |
| S16F25 | S16F26 | set who starts these jobs | `SetStartMethodAsync` |
| S16F29 | S16F30 | set the order material is worked through | `SetMaterialOrderAsync` |

And two start at the equipment, each confirmed with a header only: **S16F7**, a job reached a
milestone, and **S16F9**, something happened to one.

```csharp
using var pressure = SecsItem.F4(1013.5f);

var created = await host.CreateAsync(new ProcessJobDefinition
{
    ProcessJobId = "PJ-1",
    RecipeId = "RECIPE-7",
    Material = ProcessJobMaterial.InCarriers(
        new ProcessJobCarrier("CAR-001", [1, 2, 3]),
        new ProcessJobCarrier("CAR-002")),               // no slots: the whole carrier
    RecipeMethod = ProcessJobRecipeMethod.WithVariableTuning,
    Parameters = [new("PRESSURE", pressure), new("MODE", "SLOW")],
    StartsAutomatically = false,
    PauseEventIds = [2500],
});

if (!created.IsAccepted)
{
    Console.WriteLine(string.Join(", ", created.Errors));     // 11 process job 'PJ-1' already exists.
}

await host.CommandAsync("PJ-1", ProcessJobCommands.Start);
```

### A refusal says what was wrong

Every answer but three carries `ACKA`, a yes or no, and a list of errors, each with an `ERRCODE` and
a text. The code comes from the manager and is one of `ServiceErrorCodes` in
`Barbatos.SecsGem.Objects`: `UnknownObjectInstance` for a job nobody created,
`CommandNotValidForState` for one that is not there yet, `InvalidCommand` for a word that is no
command, `Busy` for no room. The text names the state.

S16F2 answers with a grant, S16F22 with a number, and S16F30 with `ACKA` alone, so why an order was
refused is in the machine's log.

**A request for several jobs can work for some of them.** S16F16, F18 and F26 list the jobs it
worked for, `ACKA` is true only when that is all of them, and there is an error for each of the
others. Nothing is rolled back.

**Parameters of a command are taken by somebody or refused.** No public source says what a command's
parameters are, so `ProcessJobEquipment.AcceptCommandParameters` is where a machine that has some
takes them. With nobody there a command that carries any is refused: performing it would tell the
host they were obeyed.

### What a message is read as

An equipment takes a request whole or refuses it, with `SyntaxError` and nothing changed. A slot
that cannot be read, a material format the item reserves, a start method sent as a number: a job
created around any of those would be another job than the one asked for. In S16F15 one job that
cannot be read refuses the message, because nobody can say which of the others it was. An empty list
where jobs belong is refused as well, rather than read as every job.

A host reads an answer whole or throws a `SecsException`. `ACKA` is read from a `BOOLEAN` only: in
most acknowledgements of this protocol nought is a yes, so a number there could mean either. A
report it cannot read is confirmed, logged, and raised to nobody; a timestamp, milestone, event or
variable identifier it cannot read is `null` beside the job the report is about.

Two readings are this library's, because the rows do not say:

- A carrier with an **empty list of slots** is the whole carrier.
- The number in S16F22 is how many **more** jobs can be created now.

## The job as an object

A job is also an object on stream 14, so what it was given can be read back:

```csharp
await objects.GetAttributesAsync("ProcessJob", "PJ-1", ["PRJobState", "RecID"], values => …);
```

| Attribute | Format | |
| --- | --- | --- |
| `PRJobState` | `U1` | `PRSTATE`'s numbers, and two more: 10 stopped, 11 aborted |
| `PRMtlType` | `B` | 13 carriers and their slots, 14 pieces by name. Empty for a job with no material |
| `PRMtlNameList` | list | `{CarrierID, {slot…}}` for each carrier, or a name for each piece |
| `RecID` | `A` | |
| `PRRecipeMethod` | `U1` | 1 the recipe as it is, 2 with its variables |
| `RecVariableList` | list of `{name, value}` | Each value in the format it was sent in |
| `PRProcessStart` | `BOOLEAN` | True starts by itself |
| `PauseEvent` | list of `U4` | The collection events that pause it |

**Nothing here can be set.** What a host may change of a job has a message on stream 16: the recipe
variables, the start method and the order of the queue. A host that wants another recipe takes the
queued job out and creates another. Create and delete are refused for the same reason.

**The attribute says how a job ended, and `PRSTATE` does not.** S16F20 lists a job that was aborted
as complete, because its table has nothing past aborting; `PRJobState` reads 11. A job called off
before it ran has no number in either, and reads as complete.

The names and formats are what the manuals of two equipment suites print; neither is SEMI E40. They
differ on a job with no material, whose `PRMtlType` is empty in one and nought in the other, and
here it is empty. They are not the names of the items on stream 16.

## With E87, E90 and E94

A machine that does all four calls all four, and stream 14 answers for six object types:

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddCarrierEquipment(manager => manager.AddPort(1))
    .AddSubstrateTracking(tracker => tracker.AddLocation("SLOT-1"))
    .AddControlJobs()
    .AddProcessJobEquipment()
    .RunAsHostedService();
```

Carriers, load ports, substrates, substrate locations, control jobs and process jobs - four
providers, one stream, one connection. `ProcessJob.Material` names carriers, slots, substrates or
whatever else `MF` counts, and holds no E87 or E90 object: correlating the two is the application's
business.

Where that correlation is the usual one, it is written down in
[`Barbatos.SecsGem.MaterialFlow`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.MaterialFlow/README.md), which turns a
verified slot map into substrates, finds the ones a job's carriers and slots mean - and carries this
package's endings back the other way, so a stopped job stops the work in progress and skips the
wafers nobody got to rather than leaving a lot half tracked. Nothing here depends on it.

## Telling a host what happened

```csharp
var changes = Channel.CreateUnbounded<ProcessJobStateChangedEventArgs>();

manager.JobStateChanged += (_, change) => changes.Writer.TryWrite(change);

// Somewhere that outlives the event, and one at a time.
await foreach (var change in changes.Reader.ReadAllAsync(stopping))
{
    await equipment.AlertAsync(change, stopping);
}
```

These lines are the application's and not the package's. The manager raises its event inside its own
lock, so a send started there would hold the lock across the start of a transaction; and one task
per change would let `Processing` overtake `Setup` on its way to the host.

`AlertAsync(change)` sends an S16F7 for a change that is one of the five milestones - setup, waiting
for start, processing, processing complete, job complete - and nothing for one that is not.

**Processing complete is the material, and job complete is the job being gone.** The first comes
from `MaterialProcessed` and the second from `Remove`, so a machine that never removes its jobs
never tells a host that one is complete. A job that was stopped, aborted or cancelled is complete
with `ACKA` false and the error that says which.

### Which transition it was

E40 numbers its transitions, and an equipment maker's manual usually has a collection event for
each, named by the number. `change.Transition` is that number, so an application that reports them
over S6F11 needs no table of states:

```csharp
manager.JobStateChanged += (_, change) =>
{
    // 1 created ... 6 processing complete ... 18 taken out of the queue
    var ceid = 5300u + (uint)change.Transition;
    reports.Writer.TryWrite((ceid, change.Job.ProcessJobId));
};
```

And where the queue is read:

```csharp
await foreach (var (ceid, processJobId) in reports.Reader.ReadAllAsync(stoppingToken))
{
    // The job goes with the event: by now the machine may be at another one.
    await equipment.TriggerEventAsync(
        ceid,
        new Dictionary<uint, Func<SecsItem>> { [PrJobIdVariable] = () => SecsItem.A(processJobId) },
        stoppingToken);
}
```

`change.Previous` is `null` for a job that has just been created and `change.Current` is `null` for
one that is gone. The two manuals print the same eighteen and differ about one thing: whether a job
that was stopped or aborted is gone at once, or is kept until its material has left. This package
keeps it.

`NotifyAsync` sends S16F9, that a job waits for material or has changed state, with whatever
variables the application puts beside it. Nothing sends one by itself.

## Outliving the process

The same rule E94's queue follows, because it is the same question. A job's definition comes back
whole - recipe, method, variables, material, start method, the events it pauses on - and so do the
queue's order and the order material is worked through.

| It was | It comes back | Because |
| --- | --- | --- |
| `Queued` | `Queued` | it has not started |
| `SettingUp`, `WaitingForStart`, `Processing`, `Pausing`, `Paused`, `Stopping`, `Aborting` | `ProcessComplete` · `Aborted` | a restarted machine is running nothing |
| `ProcessComplete` | itself, with its own completion | history |

A job recorded as `Cancelled` does not come back: it was gone already. Only an older record has one.

### A snapshot does not raise the job space

If more jobs were captured than `JobSpace` now allows - a machine reconfigured downwards between
runs - the ones past the limit are reported in `Adjusted` and skipped rather than loaded. The limit
is the machine's statement about itself and a restart is not an argument against it. The **queue
order decides which ones survive**, so the jobs a host put first are the jobs that are kept.

`JobSpace` itself is deliberately not in the snapshot: how many jobs a machine can hold is its own
configuration, not something a host set, and a snapshot that carried it could put a restarted
machine's limit back to whatever it was two upgrades ago.

### Nothing is raised while restoring

An application sends an **S16F7** for `JobStateChanged`, so a raised transition would tell a host
the machine had just aborted a job it never started.

## What is not here yet

- **S16F13 and S16F14**, which duplicate a job. No public source says what their bodies are.
- **S16F27 and S16F28**, which command a *control* job, are in
  [`Barbatos.SecsGem.ControlJobs`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.ControlJobs/README.md).
- **E30 remote commands** as a second way in. A GEM machine may also accept `PP-SELECT`, `START`
  and `STOP` over S2F41; mapping those onto this manager is a few lines in an application that has
  both.
- Writing the snapshot anywhere. `Capture` hands back a plain object and this package depends on no
  serializer; where it goes is the application's.
- **A scheduler.** `BeginSetup` is the machine's decision and this package does not make it: which
  job to take up next, and whether two may process at once, is the equipment's own business.

## Documentation

- Concepts and worked examples: this file.
- Member-by-member reference: [`API-REFERENCE.md`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.ProcessJobs/API-REFERENCE.md).
- Repository overview: [Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

## Status

The public API may still change while the version is 0.x. What each version brings is in the
[changelog](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/CHANGELOG.md).
