# Barbatos.SecsGem.Substrates

Substrate tracking - **SEMI E90** - for **.NET 8, 9 and 10**: the substrate and substrate location
objects, the state machines E90 gives them, and the rules about which transition may follow which.
Enforced, with a refusal that names the state that refused it.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern, allocation-conscious SECS-II / HSMS-SS / GEM stack
> for .NET 8, 9 and 10.

## Install

```
dotnet add package Barbatos.SecsGem.Substrates
```

Depends on `Barbatos.SecsGem.Objects` and `Barbatos.SecsGem.Hsms`. Not on GEM, and **not on E87**:
a machine that tracks wafers without carriers can use this alone, and one that does both calls
both registrations.

## E90 has no messages

That is the fact the whole package is shaped by. E87 at least had S3F17; E90 has nothing. A
substrate is an *object*: its attributes reach a host through SECS-II stream 14 object services,
and the only other thing a host sees is whichever collection events the equipment chose to define
for the transitions.

So there is no codec in this package, no equipment end answering primaries and no host end sending
them. There is a state machine that keeps the truth, and `SubstrateObjectProvider`, which is E90's
entire wire presence.

It also means that no catalogue of messages can say whether any of this is right. What an attribute
is called, its format, its codes and which of them a host may set are what the manuals of two
equipment suites print, and they agree; **neither is SEMI E90**. The transitions are theirs as well,
and one of the two numbers them. What is refused beyond those is this library's own, and
[`SubstrateTracker.cs`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Substrates/SubstrateTracker.cs) is the one file to change when a fab disagrees.

## The state machines

```
SubstrateTransportState                          |  SubstrateProcessingState
 1  (none)        -> AtSource       Add          |  10  (none)          -> NeedsProcessing  Add
 2  AtSource      -> AtWork         MoveTo       |  11  NeedsProcessing -> InProcess        BeginProcessing
 3  AtWork        -> AtSource       MoveTo       |  12  InProcess       -> Processed | Aborted | Stopped |
 4  AtWork        -> AtWork         MoveTo       |                         Rejected         EndProcessing
 5  AtWork        -> AtDestination  MoveTo       |      InProcess       -> Skipped, Lost    Skip, Lose
 6  AtDestination -> AtWork         MoveTo       |  13  InProcess       -> NeedsProcessing  EndProcessing
 7  AtDestination -> (none)         Remove       |  14  NeedsProcessing -> Skipped, Lost    Skip, Lose
 8  AtDestination -> AtSource       AcknowledgeAtSource
 9  any           -> (none)         AcknowledgeRemoval, or Remove when it is lost

SubstrateLocationState    1  Unoccupied -> Occupied    2  Occupied -> Unoccupied
                          (follows the substrates; never set)
```

The numbers are E90's, and a host's reports are often built on them. `SubstrateStateChanged` says which
one it was in `Transition`. A machine that reads the identifiers off its wafers has
[a third](#is-it-the-wafer-it-was-taken-for).

Six of the processing states are endings, and the distinctions between them are why E90 exists: a
host that only knows "done" cannot tell a wafer that was processed from one that was skipped, and
the two mean different things for the lot. Nothing goes from one ending to another. A wafer that
disappears after it was processed is not `Lost`, because that would tell a host that it never was:
`AcknowledgeRemoval` says that it is gone.

## What "enforced" means

```csharp
var tracker = new SubstrateTracker();

tracker.AddLocation("SLOT-1");                 // geography is declared, not messaged into being
tracker.AddLocation("CHUCK");
tracker.Add("W01", "SLOT-1", slotId: 3);       // a mapped carrier turns into one of these per slot

var tooEarly = tracker.BeginProcessing("W01");

// "substrate 'W01' is AtSource and work can only start on one that is AtWork."
Console.WriteLine(tooEarly.Reason);

tracker.MoveTo("W01", "CHUCK");                // now AtWork, derived from where it went
tracker.BeginProcessing("W01");                // and now allowed
```

The rules this package keeps:

- Work can only **start** on a substrate that is `AtWork`. A wafer still in its carrier is not
  being processed, whatever a recipe thinks.
- A substrate that is `InProcess` cannot be **moved**. A wafer on a chuck with the recipe running
  is not available to a robot. One with another step to come in another chamber ends the first with
  `EndProcessing(id, SubstrateProcessingState.NeedsProcessing)`, and then it is.
- A substrate cannot move to an **occupied** location, and a location holds one substrate: anything
  with slots is several locations.
- Work cannot **start twice**, **end** without starting, or start again once it is **over**.
- **Skipping** is for a substrate whose work is not over: it will not be begun, or what is left of it
  will not be done. One whose work was broken off is *stopped*, which is a different thing to whoever
  reads the lot.
- `Remove` **forgets** a substrate only once it is at its destination or lost. Forgetting one still
  on a chuck is how a machine ends up with a wafer nobody is tracking. For a wafer that an operator
  took out, or that broke, somebody has to say so: that is `AcknowledgeRemoval`, and it is allowed
  from anywhere.

The transport state is **derived** rather than set: its destination makes it `AtDestination`, its
source `AtSource`, anywhere else `AtWork`. Asking a caller to keep the geography and the state in
step is asking for them to disagree.

**A wafer that goes back where it came from** has one place for both, and so has one that nobody gave
a destination: E90 has an empty destination mean the source. There the work decides. Put back with
its work over it is `AtDestination`, and put back with work still to do it is `AtSource`.

E90 has no way from a source straight to a destination. A `MoveTo` between two such places goes
through `AtWork` and raises both transitions, 2 and 5.

Occupancy is kept, not set. A move empties the location left and fills the one arrived at, in one
step under one lock, so there is no moment where a wafer is in two places or in none.

## Attributes over stream 14

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddSubstrateTracking(tracker =>
    {
        tracker.AddLocation("SLOT-1");
        tracker.AddLocation("CHUCK");
    })
    .RunAsHostedService();
```

That registers the tracker, the object provider, and the messages of object services -
which are the only messages E90 has, because they are stream 14's.

A host reads a substrate the way it reads anything else on stream 14:

```csharp
await objects.GetAttributesAsync("Substrate", "W01", ["SubstProcState"], values =>
{
    var state = (SubstrateProcessingState)values.Attributes[0].Value.FirstValueOrDefault<byte>();

    Console.WriteLine($"{values.ObjectId} is {state}");
});
```

| `Substrate` | Format | |
| --- | --- | --- |
| `SubstState` | `U1` | The transport state, which E90 calls the substrate state: 0 at source, 1 at work, 2 at destination |
| `SubstProcState` | `U1` | The processing state: 0 needs processing, 1 in process, 2 processed, 3 aborted, 4 stopped, 5 rejected, 6 lost, 7 skipped |
| `SubstLocID`, `SubstSource`, `SubstDestination` | `A` | Where it is, came from and is going. An empty destination is the source |
| `BatchLocID`, `SubstPosInBatch` | `A` | Which batch location it is in and at which position, when it is in one. `SubstLocID` is empty then. See [below](#a-place-that-holds-several) |
| `SubstHistory` | `L` | Where it has been: `L,3` for each place, with its name, the time in and the time out. See [below](#where-a-wafer-has-been) |
| `LotID` | `A` | A host may set it |
| `MaterialStatus` | `U1` | How its processing came out, in the machine's own numbers. Empty when nobody said. E94's `MtrlOutByStatus` sends material on by it |
| `SubstType` | `U1` | `SubstrateKind`: 0 wafer, 1 flat panel, 2 compact disc, 3 mask or reticle. A host may set it |
| `SubstUsage` | `U1` | `SubstrateUsage`: 0 product, 1 test, 2 filler, 3 cleaning, and a fab's own past those. A host may set it |
| `SubstIDStatus` | `U1` | `SubstrateIdState`: 0 not confirmed, 1 waiting for host, 2 confirmed, 3 confirmation failed. Empty on a machine that [reads none](#is-it-the-wafer-it-was-taken-for) |
| `AcquiredID` | `A` | What was read off it |

| `SubstLoc` | Format | |
| --- | --- | --- |
| `SubstLocState` | `U1` | 0 unoccupied, 1 occupied |
| `SubstID` | `A` | Who is in it. Empty when nobody is |
| `DisableEvents` | `BOOLEAN` | Whether nobody is told when it fills up or empties. A host may set it |

| `BatchLoc` | Format | |
| --- | --- | --- |
| `BatchLocState` | `U1` | 0 unoccupied, 1 occupied. One substrate is enough |
| `BatchSubstIDMap` | `L` | Who is in it: one `A` for each position, in order, and empty for an empty one |
| `DisableEvents` | `BOOLEAN` | Whether nobody is told when it fills up or empties. A host may set it |

All of them have `ObjType` and `ObjID`, which is the substrate's identifier or the location's name.

**A kind and a usage nobody gave are an empty item**, because nought is a wafer and nought is
product. Of the two manuals one prints code 3 for cleaning; the other leaves it to the fab.

`AcquiredID` is not `ObjID`, and E90 keeps them apart for a reason: one is what the system
calls this wafer and the other is what is scribed on it. A fab discovers they disagree exactly
once, and then wants both.

**States are readable and not writable.** Writing `SubstProcState` over S14F3 is refused as
read-only - it would mark a wafer processed without processing it. So are the history, and the
destination and the acquired identifier, which are the machine's: an application gives them to
`SubstrateTracker.Describe`. An empty lot is a value a host may set; a lot that arrives as a number,
or a code that is not one code, is refused, and the labels sent beside it are left alone.

**A host may silence a place** with `DisableEvents`, and the machine with
`SubstrateTracker.SetEventsDisabled`: an aligner that a wafer passes a hundred times an hour has little to
say. `LocationChanged` is not raised for it then, so a machine that reports that event says nothing
without looking. The wafer's own events are the wafer's, and are raised all the same. One of the two
manuals has the attribute and a host that sets it; the other has only a variable that shows it.

## A place that holds several

A furnace has a boat, and a wet bench a basket. E90 calls such a place a batch location.

```csharp
tracker.AddBatchLocation("BOAT", 100);

tracker.MoveTo("W01", "BOAT.1");
tracker.MoveTo("W02", "BOAT.2");
```

- **A position is a location like any other to the tracker**, called by the two names with a dot between
  them. That is how E90 writes one in a history. The first is `BOAT.1`: that they are numbered
  from one is this library's, and neither manual says.
- **It is none to a host.** There is no `SubstLoc` called `BOAT.1`, and `LocationChanged` is not raised
  for it. The wafer has an empty `SubstLocID`, `BOAT` in `BatchLocID` and `1` in `SubstPosInBatch`.
- **`BatchLocationChanged` is raised twice for a whole batch**: when the first wafer comes and when the
  last one leaves. The first of the two is too early to report who is in it. That is what the end of
  loading is for, which is the application's to know. A wafer that moves from one position to another has
  not left.
- `SetBatchEventsDisabled` silences it, and so does a host.

One of the two manuals has all of this. The other names the two attributes of a substrate and says that
its machine has no batch locations.

## Where a wafer has been

```csharp
foreach (var visit in tracker.FindSubstrate("W01")!.History)
{
    Console.WriteLine($"{visit.LocationId}: {visit.TimeIn} to {visit.TimeOut}");
}
```

E90 has a substrate keep its history, and both manuals print it as an attribute a host may read. The
first place is where the wafer was found, and the last is where it is, which has no time out: that is an
empty item. The tracker is told of a move once it has happened, so the time out of one place is the time
into the next. A wafer that is lost has left the last place it was seen at.

- The clock is the `TimeProvider` of the constructor, and with `AddSubstrateTracking` the container's.
- `FormatTime` is how a time reads to a host. It is sixteen characters of UTC by default. **A machine with
  GEM sets it**, because its clock may have been moved by the host and its times may have another form,
  and this package does not know GEM:

  ```csharp
  tracker.FormatTime = time => SecsTime.Format(
      time + (equipment.Now - TimeProvider.System.GetUtcNow().UtcDateTime),
      gemOptions.TimeFormat);
  ```

- `HistoryCapacity` is 256 places. A wafer sees fewer, and a filler that lives in the machine sees more
  than anybody wants to read: when it is full, the oldest but the first goes.

## Is it the wafer it was taken for

A slot map says that there is a wafer. What is scribed on it says which. A machine that reads it says so,
and then every substrate has a third state:

```
SubstrateIdState                    with HasIdReader
15  (none)         -> NotConfirmed        Add
16  NotConfirmed   -> Confirmed           ReportId, and it is the one
17  NotConfirmed   -> WaitingForHost      ReportId, and it is another
18  NotConfirmed   -> WaitingForHost      ReportId(id, null): nothing could be read
19  WaitingForHost -> Confirmed           Proceed
20  WaitingForHost -> ConfirmationFailed  Cancel
```

```csharp
var tracker = new SubstrateTracker { HasIdReader = true };

tracker.ReportId("W01", reader.Read());        // null when it could not
tracker.Proceed("W01");                        // the host says that it is W01 all the same
tracker.Cancel("W01");                         // or that it is not
```

- **There is no work on a wafer that may be another.** `BeginProcessing` is refused while one waits, and
  after a host said no. One that nobody has read yet is worked on, because a reader may be anywhere on
  the way. This rule is the library's. What the machine does with a cancelled wafer - `Skip` it, and take
  it back - is the machine's.
- **`SetIdReaderAvailable`** says that the reader is out of order or back, and raises `IdReaderChanged`.
  E90 wants a collection event for each from a machine that has a reader.
- **What it stands on is thinner than the rest.** One manual has the four states, their codes and the six
  transitions; the other names the state and the host's two services, and says that its machine has
  neither. Neither prints a number for the transitions, so 15 to 20 are this library's, in the order the
  first prints them. It has the way to `WaitingForHost` twice and does not say what sets the two apart.
  Neither prints a message for the host's two answers: `Proceed` and `Cancel` are for the application to
  call, from a remote command for example.

## A host that registers a wafer

E90 has two services beside its state model: a host may register a substrate, with S14F9, and say that
one is gone, with S14F11. Not every machine offers them. One of the two manuals has both; the other
prints both messages, and its table of what E90 asks for says that its machine does neither. This package
does not until it is told to, because it is a host's word for a wafer that the machine has not seen:

```csharp
.AddSubstrateTracking(tracker =>
{
    tracker.AddLocation("SLOT-1");
    tracker.AllowsHostRegistration = true;
})
```

The host then asks through object services:

```csharp
await objects.CreateAsync("Substrate",
[
    new ObjectAttribute { Name = "ObjID", Value = SecsItem.A("W01") },
    new ObjectAttribute { Name = "SubstLocID", Value = SecsItem.A("SLOT-1") },
    new ObjectAttribute { Name = "LotID", Value = SecsItem.A("LOT-7") },
]);

await objects.DeleteAsync(ObjectName.Format(new ObjectName("Substrate", "W01")));
```

- **`ObjID` and a place are needed**, and the rest has defaults. The place has to be one the machine has,
  and empty. It is `SubstLocID`, or `BatchLocID` and `SubstPosInBatch`, and not all three.
- **It begins like any other**, with E90's transitions 1 and 10, and it has its labels by the time they
  are raised. A host may give `SubstDestination` and `AcquiredID` here, which it may not set afterwards.
- **What it cannot begin as is refused**: a state other than at its source with everything to do, a
  source that is another place, a history with places in it. One of the manuals says that its machine
  takes the places of a history and drops their times. This one refuses, because it was not there.
- **One that a host says is gone is gone**, from whatever state it was in. That is
  `AcknowledgeRemoval`, and its transition is 9 unless the substrate was at its destination.

## A host that tells a machine about a wafer

`UpdateSubstrateObject` is a service of E90 that goes as an S14F19. With it a host puts a wafer somewhere,
labels it, and begins one that the machine does not have. This package does not serve it until it is told
to, and then S14F25 and S14F27 list it too:

```csharp
tracker.AllowsHostUpdates = true;
```

The host asks through object services, and `UpdateRequest` writes the parameters:

```csharp
var reply = await objects.RequestServiceAsync(SubstrateObjectProvider.UpdateRequest("W01",
[
    new ObjectAttribute { Name = "SubstType", Value = SecsItem.U1((byte)SubstrateKind.Wafer) },
    new ObjectAttribute { Name = "SubstProcState", Value = SecsItem.U1((byte)SubstrateProcessingState.Skipped) },
    new ObjectAttribute { Name = "SubstLocID", Value = SecsItem.A("SLOT-1") },
]));
```

- **`SubstType` and a state are needed**, `SubstState` or `SubstProcState`. The rest may be left out, and
  what is left out stays as it is. `MaterialStatus`, which S14F3 may not set, may be given here.
- **A state is compared and not written.** `SubstState` has to be what the wafer is at the place it is put,
  and `SubstProcState` what it is. A host cannot say that a wafer has been worked on. The one state it may
  change is of a wafer with everything to do, which it may call skipped.
- **A wafer it puts somewhere is moved** by the rules of `MoveTo`, and the events of a move are raised.
- **A wafer the machine does not have begins there**, by the rules of a [registered one](#a-host-that-registers-a-wafer),
  whether `AllowsHostRegistration` is on or not.
- **It is done whole or not at all.** The answer says why not: `InvalidParameter` for a request that is not
  one, and `NotCompleted` for one that the wafer or the machine does not allow.
- **What it stands on is one manual**, which prints the request and the answer. That a state is compared
  and not written is this library's rule.

## With E87

A machine that does both calls both, and stream 14 answers for carriers, load ports, substrates and
substrate locations together:

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddCarrierEquipment(manager => manager.AddPort(1))
    .AddSubstrateTracking(tracker => tracker.AddLocation("SLOT-1"))
    .RunAsHostedService();
```

Stream 14 has one provider for each connection, and the registrations compose theirs into it: see
`CompositeObjectProvider` in the object services package.

The two standards stay independent in code. A carrier's slot map is what the machine *read*; a
substrate is what the machine is *tracking*; correlating them is the application's business, and a
library that did it for you would be guessing which slot map a given wafer came from.

If your fab's guess is the usual one, it is written down:
[`Barbatos.SecsGem.MaterialFlow`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.MaterialFlow/README.md) turns a verified slot
map into one substrate per occupied slot and forgets them again when the carrier is done, with the
naming, the occupancy rule and the destination all replaceable. It depends on both packages, which
is why it is a third one - neither of these two may depend on the other.

## Events, and why this does not depend on GEM

```csharp
tracker.SubstrateStateChanged += (_, args) =>
{
    if (args.StateMachine is SubstrateStateMachine.ProcessingState
        && (SubstrateProcessingState)args.Current is SubstrateProcessingState.Processed)
    {
        _ = equipment.TriggerEventAsync(WaferProcessedEvent);
    }
};
```

`Transition` is E90's number, for an application whose collection events are numbered the same way:

```csharp
tracker.SubstrateStateChanged += (_, args) =>
    _ = equipment.TriggerEventAsync(
        FirstSubstrateEvent + (uint)args.Transition,
        new Dictionary<uint, Func<SecsItem>> { [SubstIdVariable] = () => SecsItem.A(args.Substrate.SubstrateId) });
```

A substrate begins with two events, 1 and 10, with `Previous` null, and with 15 as well where there is an
identifier to read. It ends with one, 7 or 9, with `Current` null. A location's event has a `Transition` too, 1 when it fills up and 2 when it empties.

A collection event needs a `CEID`, a `CEID` belongs to the equipment that defines it, and nothing
here can know which number a machine gave to "substrate processed". So the wiring is a few lines in
an application that has a GEM layer, and a machine without one can still track substrates.

Events are raised **after** the state has moved and **inside** the tracker's lock, so a handler
reading the substrate sees the state the event announces - and must not call back in. Queue the
work. A move is told in the order it happens: the place it left is empty, it is at work, the place it
went to is occupied, it has arrived. Until the third of those its `LocationId` is the place it left,
which is what one of the manuals prints for a wafer that is moving.

## Outliving the process, and the one exception in this stack

```csharp
var snapshot = substrates.Capture();
// ... the machine restarts ...
var report = substrates.Restore(snapshot);
```

Everywhere else in this stack the rule is that a host's instructions survive a restart and the
machine's observations do not: a carrier's label is read again, a load port's association is sensed
again. **A wafer's position cannot be.** Most tools have no way to find out what is on a chuck
without moving it, and a tracker that came back empty would have lost twenty-five wafers somewhere
inside a machine with nothing recording that they exist.

So `LocationId` and `TransportState` come back as recorded. That is the exception, it is the only
one, and it is written down here rather than left to be discovered.

### Work that was happening when the power went did not finish

A substrate restored as `InProcess` is one **nothing is ever coming back for**: E90 ends work only
from `InProcess`, and the recipe that would have ended it stopped running before the restart. So it
comes back `Stopped`, which is E90's own word for work that ended early - the same reading E87's
carrier takes, for the same reason.

```csharp
substrates.FindSubstrate("W01")!.ProcessingState;   // Stopped, not InProcess
report.Adjusted["W01"];                             // and why
```

Every other processing state is a record of work already finished or not yet begun, and comes back
as itself. A wafer nobody got to still `NeedsProcessing`.

The history comes back as well, because it is a record of what has happened. The restart is not in it.
And so does what is known of the identifier: most readers are at a place the wafer has left, and a host
that had not answered can still answer.

### Locations

They come back by name, as the machine's own geography, and **which of them is occupied is worked
out again from the substrates** rather than taken from the snapshot - so the two can never
disagree. A location a substrate names that the snapshot did not list is declared anyway, because a
wafer somewhere unnamed is worse than an extra name. A place that was silent still is, and one that a
host let speak again speaks, whatever the machine says of them when it starts.

A batch location comes back with as many positions as it had, unless the machine has declared it by then,
which wins. A wafer at a position that is not there any more stands at a location of that name, and the
report says so in `Adjusted`.

Restoring raises nothing and is refused for a tracker that already has substrates.

## What is not here yet

- Writing the snapshot anywhere. `Capture` hands back a plain object and this package depends on no
  serializer; where it goes is the application's.

## Documentation

- Concepts and worked examples: this file.
- Member-by-member reference: [`API-REFERENCE.md`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Substrates/API-REFERENCE.md).
- Repository overview: [Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

## Status

The public API may still change while the version is 0.x. What each version brings is in the
[changelog](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/CHANGELOG.md).
