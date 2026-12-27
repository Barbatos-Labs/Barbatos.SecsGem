# Barbatos.SecsGem.PerformanceTracking

Equipment performance tracking - **SEMI E116** - for **.NET 8, 9 and 10**: a machine's modules, the
three states E116 gives each of them, and where the time actually went. Every duration is measured
through a `TimeProvider`, from a monotonic timestamp, so an operator correcting the machine's clock
cannot push a chamber's utilisation above one.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern, allocation-conscious SECS-II / HSMS-SS / GEM stack
> for .NET 8, 9 and 10.

## Install

```
dotnet add package Barbatos.SecsGem.PerformanceTracking
```

Depends on `Barbatos.SecsGem.Objects` and `Barbatos.SecsGem.Hsms`. Not on GEM, and not on any of
the material-flow standards: a machine that wants to account for its time does not have to
implement carriers, substrates or jobs first.

## The one distinction the standard is for

A machine that is not working is either not working because nobody gave it anything to do, or not
working because something is stopping it. Those two have **different owners** - the first is the
factory's problem and the second is the machine's - and a number that adds them together cannot be
acted on by anybody. That is the whole of E116:

```
Idle         nothing to do, nothing in the way          the factory's problem
Busy         doing something, and it has a name         making product, or not: see task types
Blocked      something is in the way                    the machine's problem
```

The ways between them are numbered, one to nine, and a host is told the number:

| | From | To | When |
| --- | --- | --- | --- |
| 1 | no state | `Idle` | the machine came up |
| 2 | `Idle` | `Busy` | a task began |
| 3 | `Busy` | `Idle` | it is over, and nothing follows it |
| 4 | `Busy` | `Busy` | it is over, and the next one began |
| 5 | `Busy` | `Blocked` | something got in the way; **the task is kept** |
| 6 | `Blocked` | `Busy` | the way is clear and the task goes on |
| 7 | `Blocked` | `Idle` | the way is clear and there is no task to go on with |
| 8 | `Idle` | `Blocked` | something is in the way, and there was no task |
| 9 | `Blocked` | `Blocked` | still, and for another reason |

**How firm the numbers are.** Two public sources count the transitions one to nine, and one of them
says that a module is blocked after 5, 8 and 9 and after no other. Neither prints which transition
each single number is. Within those bounds the table is this library's: compare it with SEMI E116
before a host depends on it. [`PerformanceTransition`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.PerformanceTracking/PerformanceStates.cs) is the one place to
change.

## E116 has no messages

A module is an *object*, of type `EPTTracker`. What it is doing reaches a host through SECS-II
stream 14 object services, and the only other thing a host sees is whichever collection event the
equipment chose to define for the transitions. So there is no codec here, no equipment end answering
primaries and no host end sending them: there is a state machine that keeps the truth and a clock
that keeps the time, plus `PerformanceObjectProvider`, which is E116's entire wire presence.

**Where the names and the codes come from.** Every attribute's name, format and code is what the
manual of a parametric tester prints for its own `EPTTracker` objects (Tektronix KIGEM-901-01), and
another vendor's introduction to E116 has the same codes and ten of the fifteen names; it spells an
eleventh, the timestamp, `TransitionTimeStamp`. Neither is SEMI E116. What the calls below are
refused for is this library's own reading, and each refusal has a test that names it.

## A block keeps the task

The rule worth reading this package for. A chamber stopped half way through a job is still that
job's chamber, so the time it stands there belongs to the job:

```csharp
var tracker = new PerformanceTracker(timeProvider);

tracker.AddModule("PM1");                               // hardware is declared, not messaged into being

tracker.BeginTask("PM1", "RECIPE-7", PerformanceTaskType.Process);
// ... ten minutes of etching ...
tracker.Block("PM1", PerformanceBlockedReason.Paused, "waiting for the next wafer");
// ... five minutes of standing there ...
tracker.Unblock("PM1");                                 // back to Busy: the task survived
// ... five more minutes ...

tracker.TaskEnded += (_, e) =>
    Console.WriteLine($"{e.Task.Name} took {e.Elapsed}, {e.Blocked} of it blocked");

tracker.EndTask("PM1");                                 // RECIPE-7 took 00:20:00, 00:05:00 of it blocked
```

Twenty minutes to run a recipe that needs fifteen, and the difference has a name. That is the
difference between a recipe that is slow and a recipe that keeps waiting for something, and nothing
else in this stack can tell them apart.

## What "enforced" means

```csharp
var refused = tracker.EndTask("PM1");

// "module 'PM1' is Idle and has no task to end."
Console.WriteLine(refused.Reason);
```

The rules this package keeps:

- A task can **begin** on an idle module, or on a busy one. On a busy one the task it had is
  finished and the new one follows it in a single transition, and what the first one cost comes out
  of `TaskEnded` as completed. A task that was given up part way was not finished, so say `GoIdle`
  first. A blocked module must be unblocked first, because it is not available to be given work;
  that is what blocked means.
- A task needs a **name**, and a block needs a **reason**. An unnamed task and an unexplained block
  are both a machine refusing to say anything useful.
- A task can be **ended** by a blocked module: a job cancelled while the chamber is stuck has to be
  endable without first pretending the chamber came unstuck. The module **stays blocked** - an
  interlock does not close because a host cancelled a job - keeps its reason, loses its task, and
  reaches idle through `Unblock` when the obstruction really does go.
- **Blocking twice for the same reason in the same words** is refused: it says nothing, and a caller
  doing it has a bug. With another code or other words it is transition 9. The module stays blocked
  and `TimeBlocked` runs on across it; `StateSince` is when the new reason began.
- **Unblocking** goes back to busy when a task survived and to idle when none did - derived
  rather than asked for, because a caller that could choose could say the module resumed a task it
  does not have.
- `GoIdle` is the way out of anywhere and the only call that **abandons** a task, reported with
  `Completed` false. Refused when the module is already idle, because forgiving it is a clock that
  restarts whenever somebody asks a question.

## Where the time went

```csharp
var statistics = tracker.Statistics("PM1")!;

Console.WriteLine($"{statistics.TimeBusy} working, {statistics.TimeBlocked} stuck, "
                + $"{statistics.TimeIdle} waiting for work - {statistics.BusyShare:P0} utilised");
```

A snapshot taken at the moment it is asked for, so the state the module is in **now** has its
elapsed time counted in: the three figures add up to `Total`. `ResetStatistics` starts the window
again - a shift boundary, say - without moving the module or raising anything, and `StateSince`
still says when the module's last transition really was.

**Durations come from the monotonic timestamp; timestamps come from the wall clock.** Both are the
same `TimeProvider`, so a test drives them together, but they are read differently on purpose:
`StateSince` is a time of day because a host asked what time it was, while every figure in
`PerformanceStatistics` is measured with `TimeProvider.GetElapsedTime`. An operator correcting the
machine's clock by ten minutes must not be able to make a chamber's utilisation exceed one, or go
negative - and there is a test with a clock that slips backwards to prove it cannot. The honest
other half: `Since` is a wall-clock label, so after such a correction it is out by the correction
while the durations are not.

## Codes for a report, words for an operator

```csharp
tracker.BeginTask("PM1", "RECIPE-7", PerformanceTaskType.Process);
tracker.BeginTask("PM1", "PUMP-DOWN", PerformanceTaskType.Support);
tracker.BeginTask("PM1", "CHAMBER-CLEAN", PerformanceTaskType.EquipmentMaintenance);
tracker.BeginTask("PM1", "SPIN-DRY");                                // Unspecified
```

E116 has a code for what kind of task it is, and a code for what kind of thing is in the way. Both
are short lists, and both have a text beside them that is the machine's own:

- **Task types** split *busy* into time a wafer benefited from and time it did not. A module running
  a recipe and a module running its own clean are both busy, and only one is making product. There
  is no code for engineering work.
- **Blocked reasons** are six and three spare codes: unknown, a safety threshold, an error, a
  parameter out of range, aborted, paused. Which interlock and which pump go into the text. The
  three spare codes are reserved in one of the two sources and the user's to define in the other, so
  agree one with whoever reads it before using it.

A task's name and a reason's text can be as long as they are. An attribute carries eighty characters
and is cut there; the model and the events have all of it.

## Attributes over stream 14

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddPerformanceTracking(tracker =>
    {
        tracker.AddModule("EQUIPMENT", new() { ElementType = PerformanceElementType.Equipment });
        tracker.AddModule("PM1", new() { EventId = 11601 });
        tracker.AddModule("PM2", new() { DisabledTransitions = [PerformanceTransition.BusyToBusy] });
    })
    .RunAsHostedService();
```

That registers the tracker, the object provider, and the messages of object services -
which are the only messages E116 has, because they are stream 14's. The tracker takes the
container's `TimeProvider`, which `AddSecsGem` already registers as `TimeProvider.System` unless
the application put its own there first.

A host reads a module the way it reads anything else on stream 14:

```csharp
await objects.GetAttributesAsync("EPTTracker", "PM1", ["EPTState", "TaskName", "EPTStateTime"], values =>
{
    foreach (var attribute in values.Attributes)
    {
        Console.WriteLine($"{attribute.Name} = {attribute.Value}");
    }
});
```

| Attribute | Format | |
| --- | --- | --- |
| `BlockedReason` | `U1` | `PerformanceBlockedReason`; 0 when nothing is in the way |
| `BlockedReasonText` | `A` | zero-length when nothing is in the way |
| `DisableEventOnTransition` | list of `U1` | the transitions the equipment does not report |
| `EPTElementType` | `U1` | `PerformanceElementType`: the equipment, a production module, a load port |
| `EPTState` | `U1` | `PerformanceState`: 0 idle, 1 busy, 2 blocked |
| `EPTStateTime` | `U4` | seconds spent in the **previous** state |
| `EPTElementName` | `A` | what the factory calls it - **the one a host may set** |
| `PreviousEPTState` | `U1` | as `EPTState`, and 3 for no state: it has not moved since it came up |
| `PreviousTaskName`, `PreviousTaskType` | `A`, `U1` | the last task to have ended; zero-length and 0 for none |
| `TaskName`, `TaskType` | `A`, `U1` | the task in hand, blocked or not; zero-length and 0 for none |
| `EPTTransitionTimestamp` | `A` | when the last transition was, in UTC and in the form `PerformanceTracker.TimeFormat` says: 16 characters by default |
| `Transition` | `U1` | its number |
| `TrackerEventID` | `I4` | the `CEID` it is reported with; empty when the equipment gave none |

**`EPTStateTime` is about the state before this one.** A host told that a module has become idle is
told how long the work took. Nought until the first move.

**A host may set the name and nothing else.** A module's EPT state is an observation of a machine,
not an instruction to it: a host that could set `EPTState` could record a chamber as busy while it
stood empty, and then the utilisation this standard exists to produce would be a number the fab
wrote down itself. What the factory calls the chamber is the factory's to say. No two modules may
have the same name, though any number may have none. A create or a delete is refused: a module is
hardware.

**The totals are not here.** E116 reports each state as it ends and leaves the adding up to whoever
listens, and it has no attribute for them. An application that wants a host to read `Statistics`
puts it into status variables, under names of its own.

## Events, and why this does not depend on GEM

```csharp
tracker.StateChanged += (_, e) =>
{
    if (e.IsReported)
    {
        _ = equipment.TriggerEventAsync(StateChangeEvent);
    }
};
```

A collection event needs a `CEID`, a `CEID` belongs to the equipment that defines it, and nothing
here can know which number a machine gave to its state change. So the wiring is a few lines in an
application that has a GEM layer, and a machine without one can still account for its time.

Two events: `StateChanged` for a transition, all nine of them, and `TaskEnded` for the accounting a
finished or abandoned task produced. `IsReported` is false for a transition in the module's
`DisabledTransitions`; the event is raised all the same, because a machine's own books need every
one. They are raised **after** the state has moved and **inside** the tracker's lock, so a
handler reading the module sees the state the event announces - and must not call back in. Queue
the work.

## Outliving the process: the ledger comes back, the claim does not

```csharp
var snapshot = performance.Capture();
// ... the machine restarts ...
var report = performance.Restore(snapshot);
```

The three accumulated times and the two task counts are a **record of what happened**, so a restart
keeps them: a shift report that lost the morning because the machine was upgraded at lunch would be
worse than useless. What a module was *doing* is a **statement about now**, and after a restart it
is doing nothing - so every module is as `AddModule` left it: `Idle`, come from no state, with no
task before this one and no blocked reason.

**A name the factory gave a module comes back too**, because a host said it and will not say it
again. A name that came from the declaration is not in the snapshot, so an upgrade that declares a
module under a new one gets it.

**A task that was running was abandoned, and the count says so.** Nobody is ever going to call
`EndTask` for it. Leaving `TasksAbandoned` alone would make a machine that reboots mid-recipe look
like one that never fails to finish.

### The time the machine was off is charged to nothing

```csharp
report.Unaccounted;   // 02:00:00
```

E116 has three states - idle, busy, blocked - and **none of them means switched off**. So
there is nowhere honest to put those two hours, and they are handed back here instead, for the
application to record wherever it records downtime.

The consequence is worth knowing rather than discovering: after a restore the three times no longer
add up to `now - Since`, by exactly the outage. This README already says those two need not agree,
and this is the honest reason they do not.

**[`Barbatos.SecsGem.Productivity`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Productivity/README.md) answers the same
question the other way**, and the difference is about the standards rather than about taste: E10 has
six states, two of them are exactly "a tool nobody scheduled" and "a tool that was scheduled and
could not work", and every E10 ratio divides by some sum of its buckets - so an hour in none of them
would silently flatter one of them. E116 defines no ratio that the outage would distort, and no
state it belongs in.

A capture folds each module's open stretch into its total first, so a snapshot is a whole ledger
rather than one missing everything since the last transition. **A snapshot does not invent
hardware** - a module the snapshot has and this tracker does not is reported and skipped, the same
rule E87's load ports keep - and a tracker with a module that has already moved refuses, because two
ledgers added together are one wrong one.

## What is not here, and why

- **Nothing moves the equipment for you.** The machine as a whole is another module beside its
  parts, of type `Equipment`. `CombinedState()` works out what it should be: busy when any module
  does work that is not waiting, otherwise blocked when any is blocked, otherwise idle. Driving the
  module by it, and saying what the machine's task is called, is for the application, which knows.
  Whether a load port counts is a parameter, because the one source that speaks of it says both.
- **No E10 states, and no OEE.** E116 is the machine-observable layer underneath
  [E10](https://www.semi.org)'s six equipment states, and the step between them is not an
  observation: *engineering* versus *productive* is a statement about intent, and only the factory
  knows which one a given hour was. Mapping them is a decision with more than one right answer, and
  this package will not make it quietly. If a fab's answer is settled, it is the shape of a join -
  see [`Barbatos.SecsGem.MaterialFlow`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.MaterialFlow/README.md) for how this
  repository writes those down.
- **No history.** The tracker keeps the current state and the running totals and raises an event per
  transition, which is what an application needs to build a history in whatever it already stores.
- **No E116 collection events by number.** See above: the `CEID`s are the equipment's.

## Documentation

- Concepts and worked examples: this file.
- Member-by-member reference: [`API-REFERENCE.md`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.PerformanceTracking/API-REFERENCE.md).
- Repository overview: [Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

## Status

The public API may still change while the version is 0.x. What each version brings is in the
[changelog](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/CHANGELOG.md).
