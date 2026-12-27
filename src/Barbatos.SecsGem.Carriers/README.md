# Barbatos.SecsGem.Carriers

Carrier management - **SEMI E87** - for **.NET 8, 9 and 10**: the carrier, the load port and the
machine's buffer, E87's state machines for them, and the carrier half of SECS-II **stream 3** at
both ends. Every transition is enforced, and every refusal says which state refused it.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern,
> allocation-conscious SECS-II / HSMS-SS / GEM stack for .NET 8, 9 and 10.

> **Check this against your host or machine before you use it.** The messages are those of the
> [catalogue](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Catalog/README.md), where two public sources print every body this
> package sends; neither is SEMI E5, and nobody here has read SEMI E87. What each action needs, which
> states it is allowed from and which code refuses it follow a manufacturer's published manual for
> its own E87 software. Where that is silent the rule is this library's, and is named below.

## Install

```
dotnet add package Barbatos.SecsGem.Carriers
```

Depends on `Barbatos.SecsGem.Objects` and `Barbatos.SecsGem.Hsms`. **Not on GEM**: what a machine
reports to its host about any of this it reports through collection events, which it already has.

## What there is to manage

A **carrier** is a box of substrates with a name. Three things are known about it, and each has a
state machine: whether its **identifier** is believed, whether its **slot map** is believed, and how
far the machine has got with what is in it. A **load port** is where it is put down and picked up,
and has four: whether a carrier can be moved, whether a person or a vehicle may move it, whether it
is **reserved**, and whether it is **associated** with a carrier by name.

```
Identifier    IdNotRead -> WaitingForHost -> IdVerificationOk | IdVerificationFailed
Slot map      SlotMapNotRead -> WaitingForHost -> SlotMapVerificationOk | SlotMapVerificationFailed
Access        NotAccessed -> InAccess -> CarrierComplete | CarrierStopped

Transfer      OutOfService | TransferBlocked | ReadyToLoad | ReadyToUnload
Access mode   Manual | Auto
Association   NotAssociated | Associated
Reservation   NotReserved | Reserved
```

A carrier the machine has only been told about is a carrier as well: it has a name, and no place
yet.

## What "enforced" means

The machine says what happened, and not what it thinks of it. `CarrierManager` compares that with
what the host said before, and whatever is not expected waits for the host.

```csharp
var manager = new CarrierManager();

manager.AddPort(1);                                              // hardware, so it is declared
manager.SetServiceStatus(1, inService: true);
manager.SetTransferState(1, PortTransferState.ReadyToLoad);

manager.PlaceCarrier(1);                                         // something was put down
manager.ReadCarrierId(1, "CAR-001");                             // and this is on its label

manager.FindCarrier("CAR-001")!.IdStatus;                        // WaitingForHost: nobody announced it

manager.Perform(new CarrierActionRequest
{
    Action = CarrierActions.ProceedWithCarrier,
    CarrierId = "CAR-001",
});

manager.ReadSlotMap("CAR-001", slots);                           // one CarrierSlotState a slot
var tooEarly = manager.BeginAccess("CAR-001");

// CannotPerformNow: 17 carrier 'CAR-001' is not verified: identifier IdVerificationOk, slot map WaitingForHost.
Console.WriteLine(tooEarly);
```

A machine that runs without a host gives the host's answer itself, with `Perform`.

### Which carrier it is

| What the machine reads | On a port bound to a carrier | On any other port |
| --- | --- | --- |
| the name that was expected | agreed | agreed, when the host has announced the carrier |
| another name | the expected carrier ends, and the one that came waits for the host | waits for the host |
| nothing it can read - `null` | the expected carrier waits for the host | nothing has a name, which `CarrierIdReadFailed` says; the host gives it one with `ProceedWithCarrier` or `CancelCarrier`, naming the port |
| nothing, because there is no reader - `null` | the expected carrier waits for the host, or with `BypassReadId` is agreed | the same, and `UnknownCarrierId` says it |

`SetIdReaderAvailable` says that a port has no reader, or none that works. `BypassReadId` is the
equipment constant E87 calls `BypassReadID`: a host sets it over stream 2, and the application hands
it on.

A name is in one place at a time: reading one that is already here is refused, and
`DuplicateCarrierId` is raised with the carrier that has it and the port it turned up at again.

### What is in it

The slot map the machine reads is compared with the one the host gave, by **whether there is
something in each slot**: a host says `NotEmpty` of what a machine that has looked calls
`CorrectlyOccupied`. When they agree nobody has to be asked. Otherwise it waits, with a
`SlotMapReason`:

| | |
| --- | --- |
| `VerificationNeeded` | the host gave no map to compare with |
| `VerificationByEquipmentUnsuccessful` | the maps differ, or the machine cannot speak for a slot |
| `ReadFail` | the map could not be read: `ReadSlotMap(id, null)` |
| `ImproperSubstratePosition` | two wafers in a slot, or one across two |

The reason stays after the host has agreed, as what it was agreed in spite of.

What a host may say about a carrier is `CarrierProperties`: `Capacity`, `SubstrateCount`,
`ContentMap` (a lot and a substrate for each slot), `SlotMap` and `Usage`. It has to agree with
itself and with what was said before - as many slots in each map as the capacity, no more substrates
than slots - or the action is refused with every contradiction it has.

### How it gets there

`PlaceCarrier` and `RemoveCarrier` say that a carrier has arrived and has gone, and block the port
as they do. E87 blocks it when the transfer begins, so a machine that sees that says so first:

```csharp
manager.BeginTransfer(1);              // from ready to load, or to unload: the port is blocked
manager.PlaceCarrier(1);               // it is there

manager.FailTransfer(1);               // or it is not, and the port is ready for it again
```

`StoreCarrier` and `FetchCarrier` end a transfer as well. Nobody can bind, reserve or take out of
service a port in between.

### When it is done with

`BeginAccess` needs both verifications; `EndAccess` ends it as complete or stopped, and it is not
begun again. `RemoveCarrier` takes a carrier from a port that is `ReadyToUnload`, and then the
manager forgets it: the next carrier of that name is another carrier.

## What a host asks for

```csharp
services.AddSecsGem(builder.Configuration)                       // the machine
    .UseTcp()
    .AddCarrierEquipment(manager =>
    {
        manager.AddPort(1);
        manager.AddPort(2);
        manager.AddStorageLocation("BUFFER-1");                  // only for one that has a buffer
    })
    .RunAsHostedService();

services.AddSecsGem(builder.Configuration)                       // the host
    .UseTcp()
    .AddCarrierHost()
    .RunAsHostedService();
```

| Out | In | What | On `CarrierHost` |
| --- | --- | --- | --- |
| S3F17 | S3F18 | something is to be done with a carrier | `PerformAsync`, and a method for the usual ones |
| S3F19 | S3F20 | forget every carrier asked out of the buffer | `CancelAllCarrierOutAsync` |
| S3F25 | S3F26 | something is to be done with a port | `ReserveAtPortAsync`, `ChangeServiceStatusAsync`, … |
| S3F27 | S3F28 | who moves carriers at these ports | `ChangeAccessAsync` |
| S3F29 | S3F30 | read a carrier's tag | `ReadTagAsync` |
| S3F31 | S3F32 | write one | `WriteTagAsync` |

```csharp
var bound = await host.BindAsync("CAR-001", portId: 1, new CarrierProperties
{
    Capacity = 25,
    SlotMap = expected,
    ContentMap = contents,
});

if (!bound.IsAccepted)
{
    Console.WriteLine(bound);        // Rejected: 49 port 1 is bound to carrier 'CAR-000'.
}
```

The twelve actions of S3F17 are the constants of `CarrierActions`:

| Action | Needs | What it does |
| --- | --- | --- |
| `Bind` | carrier and port | holds a port for one carrier by name |
| `CancelBind` | carrier or port | undoes that, until the carrier is there |
| `CarrierNotification` | carrier | says that it is coming, to no port in particular |
| `CancelCarrierNotification` | carrier | takes that back |
| `ProceedWithCarrier` | carrier; the port too when nobody could read the label | settles what waits, in its favour |
| `CancelCarrier` | the same | settles it against the carrier, which is then to be unloaded |
| `CancelCarrierAtPort` | port | unload whatever is there |
| `CarrierOut` | carrier, and a port if it matters | moves it from the buffer to a port, in turn |
| `CancelCarrierOut` | carrier | undoes that, until it has moved |
| `CarrierIn` | carrier | moves one that is ready to be unloaded back into the buffer |
| `CarrierReCreate` | carrier | starts over with one that is ready to be unloaded |
| `CarrierRelease` | carrier or port | lets go of what the port holds |

`CARRIERACTION` is text, so a host may send a word of its own, and `CarrierManager` refuses what it
does not know. Reserving a port and putting it in service are port actions, S3F25; the access mode
is S3F27, where an empty list of ports is every port.

### A yes comes in two kinds

`IsAccepted` is true for `Performed` and for `WillBePerformed`, which a machine answers when
something has to move first: the four that unload or move a carrier. **The manager moves nothing.**
`ActionAccepted` says what was asked, the application drives the hardware, and then it says what
happened - `SetTransferState`, `RemoveCarrier`, `FetchCarrier`, `StoreCarrier`.

### A refusal says what was wrong

Every answer has a `CAACK` and a list of errors, each with a code of `ServiceErrorCodes` and a text.
The `CAACK` follows from the code:

| `CAACK` | for |
| --- | --- |
| `CannotPerformNow` | a state it is not allowed from; the text names it |
| `Rejected` | a port there is none of or that is taken, a carrier that is not there, a name in use |
| `InvalidData` | something missing, unreadable or contradictory, a carrier nobody knows |
| `InvalidCommand` | a word that is no action, a service this machine does not have |

`ChangeAccess` can work for some ports: `PerformedWithErrors`, and an entry for each it did not work
for. Nothing is rolled back.

## A buffer

A machine with at least one `AddStorageLocation` is what E87 calls internal buffer equipment.
`StoreCarrier` moves a carrier from its port to a place and frees the port, `FetchCarrier` brings it
back, and `CarrierOutQueue` is what the host has asked for and in which order. Without a buffer
`CarrierOut`, `CancelCarrierOut`, `CarrierIn` and S3F19 are refused.

## Tags

What is on a tag, and what reads it, is the machine's. One that can register an `ICarrierTagAccess`
is asked by S3F29 and S3F31; without it both are refused with `UnsupportedOption`. The data is text
and crosses as it is, blanks included.

## What a message is read as

An equipment takes a request whole or refuses it, with `SyntaxError` and nothing changed. An
attribute whose value cannot be read refuses the action by name: to leave it out would tell the host
that it had been obeyed. A port that is not given and port nought are two things, and so are a tag
length that is not given and one of nought. Numbers are read in any unsigned format, and signed when
not negative.

A host reads an answer whole or throws a `SecsException`. A `CAACK` that is reserved is `Other`,
which is not a yes. In S3F28 an entry whose port cannot be read keeps its place, with a `null` for
the port.

## The attributes, over stream 14

```csharp
await objects.GetAttributesAsync("Carrier", "CAR-001", ["SlotMap", "ContentMap"], read => …);
```

| Object | Called | Attributes |
| --- | --- | --- |
| `Carrier` | its identifier | `Capacity`, `SubstrateCount`, `ContentMap`, `SlotMap`, `Usage`, `CarrierIDStatus`, `CarrierAccessingStatus`, `SlotMapStatus`, `LocationID`, `Reason` |
| `LoadPort` | its number | `PTN`, `LocationID`, `CarrierID`, `PortTransferState`, `AccessMode`, `PortAssociationState`, `LoadPortReservationState`, `CarrierIDReaderStatus` |
| `StorageLocation` | its name | `CarrierID` |

All three have `ObjType` and `ObjID`. The carrier's attributes are what the manuals of two equipment
suites print, which agree; neither is SEMI E87. Each prints load ports of its own, so the other two
are this library's, for a host that would rather ask than keep status variables. **None can be
set**: what a host decides about a carrier it says with S3F17, where an answer has a reason.

## Telling a host what happened

E87's events are collection events, and the identifiers are the machine's. So the manager raises
.NET events, and which report goes with which is the application's to say, with
`Barbatos.SecsGem.Gem`. They are raised **inside the manager's lock**: put the work on a queue, and
do not call back in.

E87 numbers its transitions, and an equipment maker's manual usually has a collection event for
each, named by the number. `Transition` is that number:

```csharp
manager.CarrierStateChanged += (_, args) =>
{
    // 6 the label is the expected one ... 14 the slot map waits, and args.Reason says why
    var ceid = 5110u + (uint)args.Transition;                    // the CEIDs are the machine's
    reports.Writer.TryWrite((ceid, args.Carrier.CarrierId));
};
```

And where the queue is read:

```csharp
await foreach (var (ceid, carrierId) in reports.Reader.ReadAllAsync(stoppingToken))
{
    // The carrier goes with the event: by now the machine may be at another one.
    await equipment.TriggerEventAsync(
        ceid,
        new Dictionary<uint, Func<SecsItem>> { [CarrierIdVariable] = () => SecsItem.A(carrierId) },
        stoppingToken);
}
```

| Event | Which of E87's |
| --- | --- |
| `CarrierCreated`, `CarrierRemoved` | carrier 1 and 21 |
| `CarrierStateChanged` | carrier 2 to 20. A new carrier raises three, for the states it begins in, with `Previous` `null` |
| `PortStateChanged` | the four state machines of a port, each numbered from 1: transfer to 10, association to 4, access mode and reservation to 3 |
| `CarrierIdReadFailed`, `UnknownCarrierId`, `DuplicateCarrierId` | the three that no transition says |
| `IdReaderChanged`, `CarrierLocationChanged` | a reader that stopped or works again; a carrier moved inside the machine |

A port raises **one** event with **two** numbers where E87's model has a state between: 2 and 4 when
it goes into service, 10 and 5 when a transfer failed. `Transitions` has them in order.

`Reason` goes with carrier 7 and 14, where something waits for the host, and with 9 and 16, where the
host refused it. One of the two manuals reports it with all four, and the other with 14.

## The variables a host reads

E87 names status variables for where the carriers are and what the ports do, and a host asks for them
with S1F3 or has them in its reports. `CarrierVariables` makes each of them, for a machine that has
`Barbatos.SecsGem.Gem`. The `VID`s are the machine's:

```csharp
services.AddSecsGem().AddGemEquipment((model, provider) =>
{
    var variables = new CarrierVariables(provider.GetRequiredService<CarrierManager>());

    model.AddStatusVariable(5109, "CarrierLocationMatrix", variables.CarrierLocationMatrix)
         .AddStatusVariable(5143, "PortTransferStateList", variables.PortTransferStateList);
});
```

| Method | Value |
| --- | --- |
| `CarrierLocationMatrix` | for each port, and then each place in the buffer, `{LocationID, CarrierID}`. Zero-length for a place with nothing in it that has a name |
| `PortList` | `PTN` of each port |
| `PortAccessModeList` | the access mode of each |
| `PortAssociationStateList` | the association state of each |
| `LoadPortReservationStateList` | the reservation state of each. One vendor calls it `PortReservationStateList` |
| `PortTransferStateList` | the transfer state of each |
| `PortStateInfoList` | for each port, two of them: `{PortAssociationState, PortTransferState}` |
| `CarrierOutQueue` | `{CarrierID, PortID}` of each carrier that the host wants out of the buffer |

`PortList`, `PortAccessModeList` and `CarrierOutQueue` are printed by one vendor, and the other five by
two.

**The two vendors differ about the order inside `PortStateInfo`.** Two manuals of one have the
association state first, which is the default. The other's has the transfer state first, and
`TransferStateFirst` makes it that. Nothing in the value says which it is, so a host has to be told.

What belongs to one event, such as its `CarrierID` or a port's `PortStateInfo`, goes with the event: see
[above](#telling-a-host-what-happened).

## Outliving the process

`Capture` writes down everything, as a plain object the application stores where it likes, and
`Restore` reads it into an empty manager and raises nothing. What a **host said** comes back; what
the **machine sensed** does not, because a machine that has just started has read nothing.

| It was | It comes back |
| --- | --- |
| announced or bound, with whatever the host said is in it | the same |
| a port's access mode, reservation and service | the same; in service is `TransferBlocked` |
| a carrier on a port or in the buffer | known, and nowhere until the machine finds it |
| a label or a slot map the machine read | unread; the map goes with it |
| `InAccess` | `CarrierStopped`: what is in it has been touched |
| asked out of the buffer | still asked |

Each thing that did not come back as it was is in the report's `Adjusted`, with the reason.

## With E90, E94 and E40

Where the correlation is the usual one it is written down in
[`Barbatos.SecsGem.MaterialFlow`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.MaterialFlow/README.md): an agreed slot map
becomes tracked substrates, and a control job learns that its carriers are here. Nothing here
depends on it.

## What is not here

- **The events that are only the machine's to know**: a carrier clamped or unclamped, opened or
  closed, one that will be complete soon, a buffer whose capacity changed. The manuals have a
  collection event for each. There is no state here that they change and nothing to refuse, so an
  application sends them itself.
- **When a carrier will be ready to unload**, which one manual numbers 22 to 28 and does not support.

- **The variables of a buffer's partitions**, `BufferCapacityList` and those in it. One manual prints
  them, and here a buffer has places and no partitions.
- **S3F21 to F24, port groups.** Their bodies are printed twice, and no public source says what the
  group actions are or do.
- **S3F33 to F36, pods and reticles**, which belong to another standard.
- **S3F1 to F16, material that is not a carrier**, in
  [`Barbatos.SecsGem.Material`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Material/README.md).
- **The control state.** With `GemEquipment` on the same connection, an off-line machine aborts these
  requests before they get here. Local or remote this package cannot see: a machine that takes them
  in remote only refuses them itself.
- **The hand-off with a vehicle**, which is parallel wires and SEMI E84.

## Documentation

- Concepts and worked examples: this file.
- Member-by-member reference: [`API-REFERENCE.md`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Carriers/API-REFERENCE.md).
- Repository overview: [Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

## Status

The public API may still change while the version is 0.x. What each version brings is in the
[changelog](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/CHANGELOG.md).
