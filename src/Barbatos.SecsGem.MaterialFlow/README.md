# Barbatos.SecsGem.MaterialFlow

The joins between the material-flow standards for **.NET 8, 9 and 10** - the ones none of those
standards makes itself:

- **E87 to E90**: a carrier's verified slot map becomes one tracked substrate per occupied slot,
  and they are forgotten again when the carrier is done with.
- **E40 to E90**: a process job's ending reaches the wafers it was running, so a stopped job stops
  the work in progress and skips what nobody got to.
- **E87 to E94**: a control job finds out that the carriers it named have arrived and been agreed,
  which is the one transition E94 leaves to the machine and cannot see for itself.
- **E94 to E40**: a control job starts the process jobs it lists in the order it asks for, ends when
  they have, and passes a cancel, a stop and an abort on to them.
- **E94 to E90**: the wafers of a control job get the destinations its host asked for, slot for slot or
  by how they came out.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern, allocation-conscious SECS-II / HSMS-SS / GEM stack
> for .NET 8, 9 and 10.

## Install

```
dotnet add package Barbatos.SecsGem.MaterialFlow
```

Depends on `Barbatos.SecsGem.Carriers`, `Barbatos.SecsGem.Substrates`,
`Barbatos.SecsGem.ProcessJobs` and `Barbatos.SecsGem.ControlJobs` - four standards, none of which
depends on another, which is the whole reason this package exists. A machine may
have any of the five bridges, all of them or none. The fifth needs the first, whose wafers it sends.

## Why this is a package and not a method

E87 reads a slot map: one byte a slot, the codes the machine's own, `SLOTMAP` with no dictionary
entry anywhere in the catalogue. E90 tracks substrates: one object a wafer, at a location, with a
state. **Neither standard refers to the other**, and the two packages here do not either - a
machine can implement carrier management without substrate tracking, or the other way round, and
making either depend on the other would take that away.

So every application that implements both writes the same loop: walk the slot map, name a location
for each occupied slot, name the wafer in it, add it to the tracker. This repository's own sample
wrote it twice before this package existed. The E87 and E90 READMEs say correlating the two is the
application's business, and that is still true - this is one application's answer, written down,
tested, and replaceable in the places where fabs differ.

## What it does

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddCarrierEquipment(manager => manager.AddPort(1))
    .AddSubstrateTracking(tracker => tracker.AddLocation("CHUCK"))
    .AddCarrierSubstrateBridge()
    .RunAsHostedService();
```

That is the whole wiring. From then on, a carrier whose slot map the host has agreed turns into
substrates by itself:

```csharp
// The host bound CAR-001 to port 1 and said what is in it.
carriers.PlaceCarrier(1);
carriers.ReadCarrierId(1, "CAR-001");
carriers.ReadSlotMap("CAR-001", slotMap);   // 25 slots, two of them empty, as the host said

substrates.Substrates.Count;        // 23
substrates.FindSubstrate("CAR-001-03");
// at CAR-001-SLOT-03, slot 3, lot LOT-7, destination CAR-001-SLOT-03, AtSource, NeedsProcessing
```

By hand, for a machine that would rather decide when:

```csharp
var result = bridge.Open("CAR-001");

result.Count;        // 23
result.Refused;      // slot -> why, for the ones the tracker would not take

// ... the lot runs, and every wafer gets back to its slot ...

bridge.Close("CAR-001");    // forgets them, and reports the ones E90 will not let go of yet
```

## The rule it keeps

**Substrates are only created from a slot map the host has agreed** -
`CarrierSlotMapStatus.SlotMapVerificationOk`. A map that is unread, waiting or refused is not a
bill of materials, and tracking wafers from one would have the machine believing in wafers nobody
confirmed. That is E87's whole reason for giving a slot map a state machine, carried over to this
side of the join.

Everything else it refuses is of the same kind: a carrier the manager does not have, and a carrier
this bridge has already opened - opening twice would either collide with its own substrates or
quietly track a wafer twice.

A slot the tracker refuses is **reported and the rest go on**. Nothing is rolled back to tidy it
up: a wafer already tracked under that name is somebody else's wafer, and removing it to make room
would be worse than saying so. A carrier where one slot was refused is still twenty-four wafers a
machine needs to know about.

## The convention, and how to replace it

Every decision this package makes is a property of `CarrierSubstrateOptions`, because every one of
them is a convention rather than a rule:

| Option | Default | What it decides |
| --- | --- | --- |
| `SlotLocationName` | `CAR-001-SLOT-03` | What a slot is called as an E90 location |
| `SubstrateName` | `CAR-001-03` | What the wafer in it is called |
| `IsOccupied` | anything but `Undefined` and `Empty` | Which `CarrierSlotState` means a wafer is there |
| `ReturnsToItsOwnSlot` | `true` | Whether the wafer's destination is the slot it came out of |
| `CopiesLotId` | `true` | Whether the lot the host gave for a slot goes onto the wafer in it |
| `UsageOf` | by the word | What the carrier's usage makes its substrates for |
| `SubstrateKind` | `null` | What kind of substrate these are |
| `OpensWhenSlotMapVerified` | `true` | Whether a verified map creates the substrates by itself |
| `ClosesWhenCarrierFinished` | `false` | Whether a finished carrier forgets them |
| `ClosesWhenCarrierRemoved` | `true` | Whether a carrier that has left the machine does |

```csharp
.AddCarrierSubstrateBridge(options =>
{
    options.SlotLocationName = (carrier, slot) => $"{carrier}/{slot}";
    options.SubstrateName = (carrier, slot) => $"W{slot:00}@{carrier}";
    options.IsOccupied = state => state is CarrierSlotState.CorrectlyOccupied;
    options.SubstrateKind = SubstrateKind.Wafer;
})
```

Some of those defaults are worth a sentence each.

**`IsOccupied` is anything that is there**, a wafer across two slots included: a host that agrees
such a map wants the wafers in it accounted for. It is also what the E87 package counts as
`SubstrateCount`.

**`CopiesLotId` is by slot.** A carrier can hold two lots, so E87 gives the lot in the content map,
one for each slot, and a carrier nobody described gives none.

**`ReturnsToItsOwnSlot` is on**, because a carrier in is usually the carrier out. It sets the
wafer's destination, so that a host reading `SubstDestination` is told where the wafer will be, and it
does *not* make the wafer `AtDestination` on the spot, because a destination is where a wafer is
going. It is there when it is back with its work over; put back with nothing done, it is `AtSource`.
Off, the attribute is empty, which E90 has mean the same place. A wafer that a
host sends to another carrier gets another destination, from the fifth join or from the machine's own
`Describe`.

**A wafer that changed carriers belongs to the one it is in.** `Close`, and a carrier that leaves, look
where each wafer is first. One in a slot of another carrier that is here is that carrier's from then on:
it stays when the one it came in leaves, and goes with the one that has it.

**`UsageOf` turns a word into a code**, because E87's usage is a word and E90's is a number:
`PRODUCT`, `TEST`, `FILLER` or `DUMMY`, and `CLEANING`, in any case. Another word leaves the usage
unsaid. A fab with words of its own sets this, and one that wants nothing copied has it answer
`null`.

**`SubstrateKind` is `null`, not a wafer.** A package that guessed would put its guess in a host's
reports.

**`ClosesWhenCarrierFinished` is off**, which is the cautious way round: a finished carrier still
has its records, and plenty of applications want them. Turned on, the substrates still have to be
somewhere E90 allows forgetting from - at their destination, or lost - so a close while the lot is
being worked on forgets nothing and says which slots it kept. It can be called again later. A wafer
that somebody has said is gone holds nothing open: its entry goes at the next close.

**`ClosesWhenCarrierRemoved` is on**, because E87 forgets a carrier that has left and the next one
of that name is another. Every wafer in its own slot goes with it, worked on or not: one that is not
at its destination is told as E90's transition 9, which is somebody saying that it is gone. A wafer
that is somewhere else in the machine stays tracked. While one does, that name cannot be opened
again: a wafer left behind is somebody's to look for, and `Close` lets go once it is dealt with.

## Slot locations are declared as they are needed

An application does not have to know a carrier's capacity up front: `Open` declares the location
for each occupied slot before adding the wafer to it, and declaring a location twice is harmless.
A twenty-five slot carrier with two empties leaves twenty-three locations, not twenty-five -
because a slot with no wafer needs no location, and two empty ones would show up in every report.

## The second join: a job's ending reaches its wafers

E40 ends a job as completed, stopped or aborted. E90 ends work on a wafer as processed,
aborted, stopped or rejected, or lets it be skipped. **Two of those words are the same word** - and
nothing joins them, so a job somebody stopped leaves the wafer on the chuck `InProcess` and the
rest of the lot `NeedsProcessing`, for ever: E90's own rules mean nothing can move them afterwards,
because work ends only from `InProcess` and skipping is only from `NeedsProcessing`, and nobody is
coming back to those on behalf of a job that is already over.

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddSubstrateTracking(tracker => tracker.AddLocation("CHUCK"))
    .AddProcessJobEquipment()
    .AddProcessJobSubstrateBridge()
    .RunAsHostedService();
```

From then on:

```csharp
// W01 is on the chuck, being processed; W02 and W03 are still in the carrier.
jobs.Command("PJ-1", ProcessJobCommands.Stop);
jobs.StopComplete("PJ-1");

substrates.FindSubstrate("W01")!.ProcessingState;   // Stopped  - the job's own word
substrates.FindSubstrate("W02")!.ProcessingState;   // Skipped  - nobody got to it
```

Stopped for stopped and aborted for aborted is the one mapping in this package that needed no
choosing. Skipping the untouched ones is E90's word for exactly that case, and both halves are
options: `EndsWorkInProgress` and `SkipsUntouched`.

**A job taken out of the queue settles nothing**, whether it was dequeued or cancelled. The machine
never took it up, and its wafers still need processing: a host that takes a job back often sends it
again with another recipe, and a skipped wafer could not be processed any more. A machine that will
not process them says so with `SubstrateTracker.Skip`.

**What it will not do is tidy up.** A job the machine called complete with a wafer still in process is
a machine telling two different stories - and that comes back in `Unexpected`, untouched:

```csharp
var result = bridge.Settle("PJ-1");

result.Ended;        // the wafers whose work this bridge ended
result.Skipped;      // the ones it skipped
result.Unexpected;   // substrate -> what does not fit, and nothing done about it
```

A bridge that quietly picked one story would destroy the evidence of the other, and the evidence is
the only thing anybody can act on.

**A job names its material by carrier and slot, or by name**, and either reaches the same wafers. A
slot is the substrate that `SubstrateName(carrier, slot)` names, `CAR-001-03` by default, which is
what the first join calls it too; a fab that changes one changes the other. A carrier named with no
slots is every wafer tracked in it.

It also checks, when a job starts setting up, that the tracker has the material the job names - E40
knows nothing about substrates, so a job can name a wafer nothing is tracking and the machine would
process material it cannot account for. The check cannot *refuse* the transition, because it hears
about it afterwards; it raises `MaterialMissing`, and a host that wants to refuse calls `Check`
before it tells the machine to set the job up.

## The third join: a lot learning that its boxes turned up

E94 gives a control job two transitions the machine makes rather than the host - *its material is
ready*, and *its material is all dealt with*. The E94 package has both of them,
`MaterialReady` and `MaterialFinished`, and **nothing that calls either**, because E94 does not say
what the material is. E87 does: a carrier at a port, its identifier agreed, its slot map agreed.

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddCarrierEquipment(manager => manager.AddPort(1))
    .AddControlJobs()
    .AddControlJobCarrierBridge()
    .RunAsHostedService();
```

From then on a selected job starts when the last of its carriers is agreed, and not before:

```csharp
jobs.Create("CJ-1", ["CAR-001", "CAR-002"]);
jobs.Select("CJ-1");

carriers.PlaceCarrier(1);
carriers.ReadCarrierId(1, "CAR-001");
carriers.ReadSlotMap("CAR-001", slotMap);       // as the host said it would be

jobs.Find("CJ-1")!.State;      // Selected - one box short

carriers.PlaceCarrier(2);
carriers.ReadCarrierId(2, "CAR-002");
carriers.ReadSlotMap("CAR-002", slotMap);

jobs.Find("CJ-1")!.State;      // Executing
```

And when a job will not start, the answer says which box:

```csharp
var answer = bridge.Check("CJ-1");

answer.IsAccepted;   // false
answer.Carriers;     // CAR-001
answer.Refused;      // CAR-002 -> "carrier 'CAR-002' is not verified: identifier WaitingForHost, ..."
```

This bullet used to read *"They do not bridge E94 ... correlating them is a decision with more than
one sensible answer, and until one of them is clearly the usual one this package is not the place
to guess."* That is still true of the parts a fab has to decide, and those are now
`ControlJobCarrierOptions` rather than a refusal. What turned out to need no guessing is the shape:
E94 asks whether the material is ready, E87 is the only thing in this stack that can answer, and
the answer is a quorum over a list of identifiers E94 already keeps.

| Option | Default | What it decides |
| --- | --- | --- |
| `IsCarrier` | everything is | Which of a job's identifiers name E87 carriers at all |
| `RequiresCarrierAtPort` | `true` | Whether a verified carrier has to be docked to count as arrived |
| `ReadiesWhenCarriersVerified` | `true` | Whether the last carrier to be agreed starts the lot |
| `FinishesWhenCarriersComplete` | `true` | Whether the last carrier to be finished ends the lot |
| `ForgetsWhenCarriersLeave` | `true` | Whether a job that is over is deleted when the last of its carriers has left |
| `CountsStoppedCarriers` | `false` | Whether a stopped carrier counts as dealt with |
| `EndsCarriersEarly` | anything but `Completed` | Which endings leave a carrier `CarrierStopped` |

**`IsCarrier` is a predicate and not a flag, and that is the one thing this bridge got wrong
first.** It began life as `RequiresEveryCarrier`, a flag meaning "tolerate identifiers you do not
know", for the machine whose jobs name a reticle as well as a box. But the carrier manager cannot
tell an identifier it is not responsible for from **a carrier that has not arrived yet** - both are
simply absent from it. So the flag also tolerated a lot whose second carrier was still on a
conveyor somewhere, and started it. A negative control found that by deleting the flag's effect and
watching six tests fail instead of one. A predicate puts the distinction where the only thing that
knows it lives, which is how the fab spells its own material:

```csharp
.AddControlJobCarrierBridge(options =>
    options.IsCarrier = id => id.StartsWith("CAR-", StringComparison.Ordinal))
```

Everything the default does not know about is therefore a carrier that has not turned up, and the
lot waits. That is the cautious way round in every one of these: `RequiresCarrierAtPort` is on
because a carrier a host merely said was coming is not material anybody can process, and
`CountsStoppedCarriers` is off because `MaterialFinished` records `Completed` and a stopped carrier
says the opposite.

### A stopped carrier does not quietly finish a lot

Every carrier accounted for and one of them stopped is **not** a completed lot, so the job stays
where it is and waits for the host to stop or abort it - which is the ending that tells the truth.
The bridge does not keep that to itself, because a job that quietly never ends is worse than one
that complains:

```csharp
bridge.Stalled += (_, args) => log.LogWarning(
    "control job {Job} is waiting on {Reason}", args.Result.ControlJobId, args.Result.Reason);
```

**A carrier may leave before the lot is over.** E87 forgets it then, so an attached bridge remembers
how each carrier of the current job ended and still counts it when the last one is done. One that
left untouched is still to come, and one that was finished for an earlier job counts for nothing
here.

### A job that is over goes with its material

E94 has the machine delete a control job by itself once it is over and its material is not in the machine
any more. That is its thirteenth transition, and both manuals print it. So when the last carrier of a job
that has ended leaves, an attached bridge deletes the job, and `JobStateChanged` says so.

- **Its carriers are those it came in and those it goes out in**: `CarrierInputSpec`, and the destinations
  of `MtrlOutSpec` and of its form by status.
- **`Forget` is the same by hand**, and its answer names the carriers that are still here. A job that ends
  after its carriers have gone needs it, because this bridge does not hear of that: see the section on
  the locks.
- One that names no carrier is the application's to delete. E94 has that happen as soon as it is over.
- A carrier the host has created again on its port counts as one that left. What begins there is another
  carrier with the same name, and the job was for the first.

A machine that keeps its jobs for a host that asks late sets `ForgetsWhenCarriersLeave` to `false`.

### The other direction is called, not listened for

`ClaimCarriers` puts a running job's carriers into access and `ReleaseCarriers` ends that access
the way the job ended - complete for a completed job, stopped for every other ending:

```csharp
bridge.ClaimCarriers("CJ-1");            // both carriers InAccess
// ... the lot runs, and the host aborts it ...
jobs.Command("CJ-1", ControlJobCommand.Abort);
bridge.ReleaseCarriers("CJ-1");          // both carriers CarrierStopped
```

A carrier that another job names which is not over stays in access, and comes back in `Refused`. E87 gives
a carrier one access, and the other job is for other wafers in it: the last of them lets it go.

Those are methods and not an event subscription, and the next section is why.

A machine may bring the next lot while this one runs, and several lots may run at once: see
`ConcurrentJobs` in the control jobs package. Each carrier and each process job is told to the job, or
the jobs, that name it. A lot whose carriers are all agreed while another runs starts when that one is
over, and nobody has to ask again.

## The fourth join: a lot and the process jobs it lists

A control job is a list of process jobs and an order to run them in, and the E94 package has only
their names. Three things follow from that, and this bridge does them:

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddProcessJobEquipment()
    .AddControlJobs()
    .AddControlJobProcessBridge()
    .RunAsHostedService();
```

**It says which process job is next.** The machine knows when it has room for another one, so it
asks:

```csharp
var next = bridge.BeginNext("CJ-1");

next.ProcessJobs;    // PJ-1, which is now SettingUp - or none
next.Refused;        // PJ-2 -> "its material is not ready."
```

With the order `List` the first one that has not started is the only one that can be next, and the
others wait for it. With `Arrival` and `Optimize` it is the first whose material is ready; a machine
with a better idea for the second begins them itself. E94 keeps a process job that is for a carrier
waiting until the identifier and the slot map of that carrier are verified, and on a machine that
has E87 as well that is what "ready" means here. Anything else is `MaterialIsReady`.

**It ends the control job when its process jobs are over**, which is what E94 says the end of a lot
is. `ControlJobManager.MaterialFinished` is refused from then on, so on a machine with the third
join too, the last carrier does not end a lot whose process jobs are still running.

**It passes a cancel, a stop and an abort on**, and S16F27 comes through it:

| A process job that is | On a stop | On an abort |
| --- | --- | --- |
| queued | kept, or taken out of the queue: the host says which | the same |
| being set up, waiting for a start, processing, pausing or paused | stopped | aborted |
| stopping | left | aborted |
| over | left | left |

The control job is over when the last one that was running is. Until then it keeps the state it was
in, and `ControlJob.Ending` says what is happening to it:

```csharp
bridge.Command("CJ-1", ControlJobCommand.Stop, ControlJobAction.SaveJobs);

controlJobs.Find("CJ-1")!.State;       // Executing
controlJobs.Find("CJ-1")!.Ending;      // Stopped
processJobs.Find("PJ-1")!.State;       // Stopping

processJobs.StopComplete("PJ-1");      // the machine has stopped it

controlJobs.Find("CJ-1")!.Completion;  // Stopped
processJobs.Find("PJ-2")!.State;       // Queued - kept, and free for another control job
```

`SaveJobs` and `RemoveJobs` are the host's to say, in the parameter `Action` of S16F27. One that
says nothing gets `ActionWhenUnsaid`, which is `SaveJobs`: a process job that was kept can still be
dequeued, and one that was removed has to be sent again.

**A pause is not passed on.** A paused control job starts no more process jobs and the running ones
go on. A host that wants those held as well sends each an S16F5. The manuals this follows say only
that a resume goes back to starting process jobs.

**A control job may list only process jobs this machine has**, still queued, once each, and in no
other control job. When a host changes the list of a paused job, those that were in it may be further than
that, and one that is running has to stay. `Check` is that rule, and the registration puts it in
`ControlJobManager.CheckProperties` when nothing is there. It means that a host creates the process
jobs first, which is the order both manuals show.

**A host that reads the control job is told how far they are**, in `CurrentPRJob` and
`PRJobStatusList`. `Status` is where that comes from, and the registration puts it in
`ControlJobManager.ProcessJobStatus` when nothing is there.

**What it does not do.** A process job that is over stays until the application removes it. A
process job that a host takes out of the queue raises no event, so a control job that was waiting
for just that one ends at the next `BeginNext`, or when the application calls `Finish`. If a host
takes out every one of them before any has run, the lot is not complete, and the host stops it.

Like the other bridges it works once it has been resolved: a machine asks the container for
`ControlJobProcessBridge` when it starts.

| Option | Default | What it decides |
| --- | --- | --- |
| `ActionWhenUnsaid` | `SaveJobs` | What becomes of queued process jobs when the host did not say |
| `MaterialIsReady` | the carriers are verified, where there is E87; else always | Whether a process job can be begun |

## The fifth join: where a wafer goes when it is done

E94 has a host say where material goes, in two attributes of a control job. E90 has a destination for
each wafer. This bridge writes the first into the second:

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddCarrierEquipment(manager => manager.AddPort(1))
    .AddSubstrateTracking(tracker => tracker.AddLocation("CHUCK"))
    .AddControlJobs()
    .AddCarrierSubstrateBridge()
    .AddControlJobSubstrateBridge()
    .RunAsHostedService();
```

**`MtrlOutSpec` is slot for slot**, and is followed when the job starts. The wafers of a carrier that
comes in while the job is running or paused are sent when they are made. `Direct` is the same thing by
hand, for a machine that wants it earlier.

| The host says | The wafers go |
| --- | --- |
| nothing | nowhere else: each has the destination it had |
| `CAR-1[1,2]` to `CAR-2[7,3]` | 1 to 7, and 2 to 3 |
| `CAR-1` to `CAR-2` | each to the slot of the same number |
| `CAR-1[1,2]` to `CAR-2` | 1 to 1, and 2 to 2 |
| `CAR-1` to `CAR-2[7,3]` | slot 1 to 7, slot 2 to 3, whether there is a wafer in them or not; a wafer in any other is in `Refused` |
| `CAR-1[1,2]` to nothing | not said yet: they are in `Undecided` and keep the destination they had |

**`MtrlOutByStatus` is by how a wafer came out**, which only the machine knows, in numbers that are its
own. So it says so, wafer by wafer:

```csharp
var sent = bridge.Grade("CJ-1", "CAR-1-05", materialStatus: 4);

sent.Destinations;   // CAR-1-05 -> REJECTS-SLOT-02
sent.Refused;        // or why it has no place
```

The slot is the first in the host's order that no other wafer is in or on its way to. A host that names a
carrier and no slots means any free one, and how many it has is in its slot map, so it has to be here with
the map agreed. A wafer that has such a place is passed over by `Direct`: how it came out is the later
word. A status the job says nothing about is written down and the destination stays.

**An output that cannot be followed is refused** when the job is created or changed, with the error
`ParametersImproperlySpecified`: a destination with no source, a source that is not one of the job's
carriers where it names any, two sides with another number of slots, and a slot named twice on one side.
The first three are what the Mitsubishi manual prints, and the last is this library's. `Check` is that
rule, and the registration puts it in `ControlJobManager.CheckProperties`, behind the one of the fourth
join.

**What it does not do.** It moves no wafer, and it does not look for one that a host sends to a slot with
somebody in it: `MtrlOutSpec` may name a slot that will be empty by then, and `MoveTo` refuses if it is
not.

**A host that left a destination open can say it later**, also while the job runs. An attached bridge
sends the wafers then.

## What none of the bridges does

- **They do not touch a wire.** All five are state machines meeting; every test in this package's
  suite runs without a link, and the package declares no message. A join that invented a
  transaction would be inventing a standard.
- **They do not schedule anything.** Which wafer goes to a chuck, and when there is room for another
  process job, is the machine's.
- **They do not move a wafer.** A destination is where one is to go. `MoveTo` is the machine's.
- **They keep no history.** `Close` forgets, and a substrate's own `History` goes with it. An
  application that wants one for longer takes it from `Substrates` before that, or from the events.

## Locks, and the one order that matters

Each bridge holds a lock of its own only over its own bookkeeping; the work is calls into two
managers that each hold theirs. Attached, a bridge runs **inside the lock of the manager it listens
to** - the carrier-to-substrate one is called from `CarrierStateChanged`, the process job one from
`JobStateChanged`, the first control-job one from `CarrierStateChanged` again and the second from
the process jobs' `JobStateChanged` - and from there it calls the other manager. The fifth is called
from the control jobs' `JobStateChanged` and from the first one's `Opened`, and calls only the
substrates. So there is one order in this package: carriers and process jobs first, **control jobs
after them, and substrates last**, and never the other way round.

That is the rule to keep if an application adds handlers of its own. Two locks taken in two orders
is the one deadlock a stack like this can build for itself, and this package is the only place
where its locks meet.

### Why two bridges are half event and half method

The E87-to-E94 bridge subscribes to the carrier manager and **not** to the control job manager,
which is not an omission. Both managers raise their events *inside their own lock*, and both say so
in their own documentation: queue the work, do not call back in. So a handler of
`CarrierStateChanged` holds E87's lock and takes E94's, and a handler of `JobStateChanged` would
hold E94's and take E87's. On a machine those are two real threads - the link's receive loop
carrying a host command into the job manager, and the machine's own control software reading a
carrier at a port - and a bridge that listened to both would be the deadlock above, built by the
very package that exists to prevent it.

So the direction that listens is the one whose trigger nobody outside can see: a job's material
becomes ready when the **last** of its carriers is agreed, and only something watching every
transition knows which one that was. The other direction's triggers are calls the application just
made itself - `Start`, `Command(ABORT)` - so `ClaimCarriers` and `ReleaseCarriers` are methods, and
they hold no lock at all when they begin: they read the job, E94's lock is released, and only then
do they call E87.

An application that wants a host-driven ending to reach the carriers by itself puts the job
identifier on a queue from its own `JobStateChanged` handler and calls `ReleaseCarriers` from
outside it - which is what both managers already ask of every handler they have.

The E94-to-E40 bridge is built the same way. It listens to the process jobs, because the last of
them to end is what nobody outside can see, and `Command` and `BeginNext` are called. S16F27 is such
a call: the equipment hands the command to the bridge and holds no lock while it does. **So never
call that bridge, or the process jobs, from a handler of the control jobs' `JobStateChanged`.** A
machine that starts its first process job when the control job starts puts that on a queue.

`Grade` of the fifth is a call too: it asks the carriers. So it is not for a handler of the control jobs
or of the substrates either.

**The rule costs the third join one thing, and here it is.** A job selected when its carriers are
*already* at their ports and agreed has no carrier transition left to happen, so nothing wakes the
bridge and the job sits in `Selected`. Noticing that would mean listening for the selection, which
is the direction that cannot listen. So call `Ready` once after selecting:

```csharp
jobs.Select("CJ-1");
bridge.Ready("CJ-1");     // quiet when the material is not there, so it needs no condition
```

That is the whole of it. Both orders then work: material first, or lot first.

## Documentation

- Concepts and worked examples: this file.
- Member-by-member reference: [`API-REFERENCE.md`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.MaterialFlow/API-REFERENCE.md).
- Repository overview: [Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

## Status

The public API may still change while the version is 0.x. What each version brings is in the
[changelog](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/CHANGELOG.md).
