# Barbatos.SecsGem.Carriers - API reference

Namespace `Barbatos.SecsGem.Carriers`, except where noted. Concepts, the state diagrams and the
provenance note live in [`README.md`](README.md); this page is member-by-member.

- [`CarrierManager`](#carriermanager)
- [`Carrier`, `LoadPort`, `CarrierStorageLocation`](#carrier-loadport-carrierstoragelocation)
- [What a host says of a carrier](#what-a-host-says-of-a-carrier)
- [The states and the codes](#the-states-and-the-codes)
- [Actions](#actions)
- [Results](#results)
- [Tags](#tags)
- [`CarrierEquipment`](#carrierequipment)
- [`CarrierHost`](#carrierhost)
- [`CarrierObjectProvider`](#carrierobjectprovider)
- [Events](#events)
- [Registration](#registration)
- [Outliving the process](#outliving-the-process)

## `CarrierManager`

`sealed class`. The carriers, the ports and the buffer, and E87's rules. No connection and no
messages: `CarrierEquipment` puts stream 3 in front of this.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `CarrierManager()` | |
| `Carriers` | `IReadOnlyCollection<Carrier> { get; }` | A snapshot. Those that are only expected are in it. |
| `Ports` | `IReadOnlyCollection<LoadPort> { get; }` | By number. |
| `StorageLocations` | `IReadOnlyCollection<CarrierStorageLocation> { get; }` | By name. Empty for a machine with no buffer. |
| `CarrierOutQueue` | `IReadOnlyList<CarrierOutRequest> { get; }` | What the host wants out of the buffer, in the order it asked. |
| `BypassReadId` | `bool { get; set; }` | `BypassReadID`: a bound carrier is agreed when there is no reader to check it. `false` by default. Not in a snapshot. |
| `AddPort` | `LoadPort AddPort(byte portId, string? locationId = null)` | Out of service until told otherwise. The place is `LP1` for port 1 by default. Twice returns the same port. |
| `AddStorageLocation` | `CarrierStorageLocation AddStorageLocation(string locationId)` | A name is one place: `ArgumentException` when a port has it. |
| `FindCarrier`, `FindPort`, `FindStorageLocation` | | `null` when there is none. |

What the machine itself says:

| Member | Signature | Notes |
| --- | --- | --- |
| `SetServiceStatus` | `CarrierActionResult SetServiceStatus(byte portId, bool inService)` | Not out of service with a carrier on it or on its way, or reserved. In service is `TransferBlocked`. |
| `SetTransferState` | `CarrierActionResult SetTransferState(byte portId, PortTransferState state)` | The three in-service states. Has to fit what is on the port. |
| `BeginTransfer` | `CarrierActionResult BeginTransfer(byte portId)` | From `ReadyToLoad` or `ReadyToUnload`. The port is `TransferBlocked` until the carrier is there or gone. |
| `FailTransfer` | `CarrierActionResult FailTransfer(byte portId)` | Only after `BeginTransfer`. The port is ready for the same transfer again. |
| `SetIdReaderAvailable` | `CarrierActionResult SetIdReaderAvailable(byte portId, bool isAvailable)` | Whether the reader of a port works. |
| `PlaceCarrier` | `CarrierActionResult PlaceCarrier(byte portId)` | From `ReadyToLoad`, or after `BeginTransfer` from there. Uses up the reservation. |
| `ReadCarrierId` | `CarrierActionResult ReadCarrierId(byte portId, string? carrierId)` | `null` for a label nobody could read, or that there is no reader for. |
| `ReadSlotMap` | `CarrierActionResult ReadSlotMap(string carrierId, IReadOnlyList<CarrierSlotState>? slotMap)` | Once the identifier is agreed, once. `null` for one that could not be read. |
| `BeginAccess` | `CarrierActionResult BeginAccess(string carrierId)` | Refused unless both verifications are agreed. |
| `EndAccess` | `CarrierActionResult EndAccess(string carrierId, bool stopped = false)` | |
| `RemoveCarrier` | `CarrierActionResult RemoveCarrier(byte portId)` | From `ReadyToUnload`, or after `BeginTransfer` from there. The carrier ends. |
| `StoreCarrier` | `CarrierActionResult StoreCarrier(string locationId, string carrierId)` | From a port, another place, or - after a restart - from nowhere. |
| `FetchCarrier` | `CarrierActionResult FetchCarrier(string locationId, byte portId)` | To a port that is ready to load and nobody's. Takes the carrier out of the queue. |

What a host asks:

| Member | Signature | Notes |
| --- | --- | --- |
| `Perform` | `CarrierActionResult Perform(CarrierActionRequest request)` | S3F17. |
| `Perform` | `CarrierActionResult Perform(PortActionRequest request)` | S3F25. |
| `CancelAllCarrierOut` | `CarrierActionResult CancelAllCarrierOut()` | S3F19. An empty queue is done. |
| `ChangeAccess` | `ChangeAccessResult ChangeAccess(PortAccessMode mode, IReadOnlyList<byte> portIds)` | S3F27. An empty list is every port. Not a port that is reserved or `TransferBlocked`. |

`Capture` and `Restore` are [below](#outliving-the-process), the [events](#events) too. A refusal
changes nothing.

## `Carrier`, `LoadPort`, `CarrierStorageLocation`

`sealed class`es. Public getters, **internal setters**: the only thing that moves one is the
manager.

| `Carrier` | Type | Notes |
| --- | --- | --- |
| `CarrierId` | `string` | `CARRIERID` |
| `IdStatus`, `SlotMapStatus`, `AccessStatus` | enums | |
| `SlotMapReason` | `CarrierReason?` | Why the slot map waits or waited; `null` when it never did. |
| `IsVerified` | `bool` | Both are agreed. |
| `PortId`, `LocationId` | `byte?`, `string` | Where it is. A carrier in the buffer has no port, and one that is only expected neither. |
| `Capacity`, `SubstrateCount` | `byte` | `DefaultCapacity` is 25. Follow the slot map once that is read. |
| `SlotMap`, `ContentMap` | `IReadOnlyList<…>` | The host's until the machine has read its own. |
| `Usage` | `string` | |

`LoadPort`: `PortId`, `LocationId`, `TransferState`, `AccessMode`, `AssociationState`,
`ReservationState`, `AssociatedCarrierId` (`string?`), `IsOccupied`, `IsTransferring`,
`IsIdReaderAvailable` and `IsInService`. A port that is associated and not occupied is bound to a
carrier that is coming.

`CarrierStorageLocation`: `LocationId`, `CarrierId` (`string?`), `IsOccupied`.

## What a host says of a carrier

`CarrierProperties`, `sealed class`. Each is `null` when nothing is said of it.

| Member | Type |
| --- | --- |
| `Capacity`, `SubstrateCount` | `byte?` |
| `ContentMap` | `IReadOnlyList<CarrierContent>?` - `CarrierContent(string lotId, string substrateId)` for each slot |
| `SlotMap` | `IReadOnlyList<CarrierSlotState>?` |
| `Usage` | `string?` |

On the wire each is an attribute of S3F17 under its own name: numbers as `U1`, the slot map as a
list of `U1`, the content map as a list of pairs.

## The states and the codes

| Enum | Members and values |
| --- | --- |
| `CarrierIdStatus` | `IdNotRead = 0`, `WaitingForHost = 1`, `IdVerificationOk = 2`, `IdVerificationFailed = 3` |
| `CarrierSlotMapStatus` | `SlotMapNotRead = 0`, `WaitingForHost = 1`, `SlotMapVerificationOk = 2`, `SlotMapVerificationFailed = 3` |
| `CarrierReason : byte` | `VerificationNeeded = 0`, `VerificationByEquipmentUnsuccessful = 1`, `ReadFail = 2`, `ImproperSubstratePosition = 3`, `WrongPort = 4`, `CancelledByHost = 5` |
| `CarrierSlotState : byte` | `Undefined = 0`, `Empty = 1`, `NotEmpty = 2`, `CorrectlyOccupied = 3`, `DoubleSlotted = 4`, `CrossSlotted = 5` |
| `CarrierAccessStatus` | `NotAccessed = 0`, `InAccess = 1`, `CarrierComplete = 2`, `CarrierStopped = 3` |
| `PortTransferState` | `OutOfService = 0`, `TransferBlocked = 1`, `ReadyToLoad = 2`, `ReadyToUnload = 3` |
| `PortAccessMode` | `Manual = 0`, `Auto = 1` - `ACCESSMODE` |
| `PortAssociationState` | `NotAssociated = 0`, `Associated = 1` |
| `PortReservationState` | `NotReserved = 0`, `Reserved = 1` |
| `CarrierAcknowledgement : byte` | `Performed = 0`, `InvalidCommand = 1`, `CannotPerformNow = 2`, `InvalidData = 3`, `WillBePerformed = 4`, `Rejected = 5`, `PerformedWithErrors = 6`, `Other = 7` - `CAACK`, whose reserved codes all read as `Other` |

`CarrierTransition` has E87's own numbers:

| | |
| --- | --- |
| begins and ends | `Created = 1`, `Removed = 21` |
| the label | `BeginsIdNotRead = 2`, `BeginsWaitingForHost = 3`, `BeginsIdVerificationOk = 4`, `BeginsIdVerificationFailed = 5`, `IdNotReadToVerificationOk = 6`, `IdNotReadToWaitingForHost = 7`, `IdWaitingForHostToVerificationOk = 8`, `IdWaitingForHostToVerificationFailed = 9`, `IdNotReadToWaitingForHostWithoutReader = 10`, `IdNotReadToVerificationOkWithoutReader = 11` |
| the slot map | `BeginsSlotMapNotRead = 12`, `SlotMapNotReadToVerificationOk = 13`, `SlotMapNotReadToWaitingForHost = 14`, `SlotMapWaitingForHostToVerificationOk = 15`, `SlotMapWaitingForHostToVerificationFailed = 16` |
| access | `BeginsNotAccessed = 17`, `NotAccessedToInAccess = 18`, `InAccessToComplete = 19`, `InAccessToStopped = 20` |

Only `ACCESSMODE` and `CAACK` are items with a table in the catalogue. The other numbers are what
the manual named in the README gives the status variables, and here they are what stream 14 answers.

## Actions

| Type | Members |
| --- | --- |
| `CarrierActions` | `static class`, twelve `const string`: `Bind`, `CancelBind`, `CarrierNotification`, `CancelCarrierNotification`, `ProceedWithCarrier`, `CancelCarrier`, `CancelCarrierAtPort`, `CarrierOut`, `CancelCarrierOut`, `CarrierIn`, `CarrierReCreate`, `CarrierRelease` |
| `PortActions` | `static class`: `ChangeServiceStatus`, `ReserveAtPort`, `CancelReservationAtPort` |
| `CarrierActionRequest` | `required Action`, `CarrierId`, `PortId` (`byte?`), `Properties` (`CarrierProperties?`), `OtherAttributes` |
| `PortActionRequest` | `required Action`, `PortId` (`byte?`), `InService` (`bool?`), `OtherParameters` |
| `CarrierOutRequest` | `CarrierId`, `PortId` (`byte?`), `null` when any port will do |

Actions are compared ordinally. `Properties` belong to `Bind`, `CarrierNotification`,
`ProceedWithCarrier` and `CarrierReCreate`; the others pass over them. `OtherAttributes` and
`OtherParameters` are `ObjectAttribute`s of `Barbatos.SecsGem.Objects`, for a machine with names of
its own; `CarrierManager` has none and refuses them by name. Sending takes their items: build new
ones for each request.

## Results

| Type | Members |
| --- | --- |
| `CarrierActionResult` | `required Acknowledgement`, `Errors` (`IReadOnlyList<ServiceError>`), `IsAccepted` |
| `ChangeAccessResult` | `required Acknowledgement`, `Errors` (`IReadOnlyList<PortError>`), `IsAccepted` |
| `PortError` | `PortError(byte? portId, ServiceError error)`; `PortId` is `null` for one that could not be read |

`IsAccepted` is true for `Performed` and `WillBePerformed` alone. `ToString()` is the code and every
error.

## Tags

`ICarrierTagAccess`: `ReadAsync(CarrierTagRequest, CancellationToken)` returns a
`CarrierTagReadResult` (`required Result`, `Data`), and `WriteAsync(CarrierTagRequest, string data,
CancellationToken)` a `CarrierActionResult`. `CarrierTagRequest` has `LocationId` (`LOCID`),
`CarrierSpecification` (`CARRIERSPEC`), `DataSegment` (`DATASEG`) and `DataLength` (`uint?`,
`DATALENGTH`), and which of them a machine needs is the machine's to say.

## `CarrierEquipment`

`sealed class`. Answers a host's six primaries out of a manager.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `CarrierEquipment(CarrierManager manager, ICarrierTagAccess? tags = null, ILogger<CarrierEquipment>? logger = null)` | Without `tags` S3F29 and S3F31 are refused with `UnsupportedOption`. |
| `HandledMessages` | `static IReadOnlyList<(byte Stream, byte Function)>` | S3F17, F19, F25, F27, F29, F31. |
| `HandleAsync` | `ValueTask HandleAsync(SecsTransaction, CancellationToken = default)` | |

A request that cannot be read is refused with `InvalidData` and `SyntaxError`, and logged.

## `CarrierHost`

`sealed class`, `CarrierHost(HsmsConnection connection)`. Nothing arrives at it, so it declares no
handler. Every method takes a `CancellationToken` last.

| Member | Signature | Message |
| --- | --- | --- |
| `PerformAsync` | `ValueTask<CarrierActionResult> PerformAsync(CarrierActionRequest request)` | S3F17 |
| `BindAsync` | `… BindAsync(string carrierId, byte portId, CarrierProperties? properties = null)` | S3F17 |
| `NotifyAsync` | `… NotifyAsync(string carrierId, CarrierProperties? properties = null)` | S3F17 |
| `ProceedWithCarrierAsync` | `… ProceedWithCarrierAsync(string carrierId, byte? portId = null, CarrierProperties? properties = null)` | S3F17 |
| `CancelCarrierAsync` | `… CancelCarrierAsync(string carrierId, byte? portId = null)` | S3F17 |
| `CarrierOutAsync` | `… CarrierOutAsync(string carrierId, byte? portId = null)` | S3F17 |
| `CancelAllCarrierOutAsync` | `… CancelAllCarrierOutAsync()` | S3F19 |
| `PerformAsync` | `… PerformAsync(PortActionRequest request)` | S3F25 |
| `ReserveAtPortAsync`, `CancelReservationAtPortAsync` | `… (byte portId)` | S3F25 |
| `ChangeServiceStatusAsync` | `… ChangeServiceStatusAsync(byte portId, bool inService)` | S3F25 |
| `ChangeAccessAsync` | `ValueTask<ChangeAccessResult> ChangeAccessAsync(PortAccessMode mode, IReadOnlyList<byte> portIds)` | S3F27 |
| `ReadTagAsync` | `ValueTask<CarrierTagReadResult> ReadTagAsync(CarrierTagRequest request)` | S3F29 |
| `WriteTagAsync` | `ValueTask<CarrierActionResult> WriteTagAsync(CarrierTagRequest request, string data)` | S3F31 |

A reply that cannot be read is a `SecsException`, never a yes or a no.

## `CarrierObjectProvider`

`sealed class : IObjectProvider` (from `Barbatos.SecsGem.Objects`). Read-only.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `CarrierObjectProvider(CarrierManager manager)` | |
| `CarrierType`, `LoadPortType`, `StorageLocationType` | `const string` | `Carrier`, `LoadPort`, `StorageLocation`. The third is a type only where there is a buffer. |
| `PortObjectId` | `static string PortObjectId(byte portId)` | `1`. A place in the buffer is called by its own name. |

The attributes are in the README. States and counts are `U1`, names `A`, `SlotMap` a list of `U1`
and `ContentMap` a list of `{lot, substrate}`. `Reason` is a `U1` with no value for a map that never
waited, because nought is a reason. A set is answered `ReadOnlyAttribute`, and a create or a
delete `UnsupportedOption`.

## `CarrierVariables`

`sealed class`. Each method makes a new item, read at one moment, and is a reader for a status variable.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `CarrierVariables(CarrierManager manager)` | |
| `TransferStateFirst` | `bool { get; init; }` | The order inside `PortStateInfo`. `false`: the association state first. |
| `CarrierLocationMatrix` | `SecsItem CarrierLocationMatrix()` | `L,n` of `L,2` `{A, A}`: the ports by number, then the buffer by name. |
| `PortList` | `SecsItem PortList()` | `L,n` of `U1`, by number, as each of the lists below. |
| `PortAccessModeList` | `SecsItem PortAccessModeList()` | |
| `PortAssociationStateList` | `SecsItem PortAssociationStateList()` | |
| `LoadPortReservationStateList` | `SecsItem LoadPortReservationStateList()` | |
| `PortTransferStateList` | `SecsItem PortTransferStateList()` | |
| `PortStateInfoList` | `SecsItem PortStateInfoList()` | `L,n` of `L,2` of `U1`. |
| `PortStateInfo` | `SecsItem PortStateInfo(LoadPort port)` | One port's, for the report of its event. |
| `CarrierOutQueue` | `SecsItem CarrierOutQueue()` | `L,n` of `L,2` `{A, U1}`. The `U1` has no value where the host left the port open. |

## Events

All on `CarrierManager`, after the move and inside its lock.

| Event | Arguments |
| --- | --- |
| `CarrierCreated`, `CarrierRemoved` | `CarrierEventArgs`: `Carrier`. A removed carrier is nowhere by then. |
| `CarrierStateChanged` | `CarrierStateChangedEventArgs`: `Carrier`, `StateMachine` (`CarrierStateMachine`), `Transition` (`CarrierTransition`), `Previous` (`int?`), `Current`, `Reason` (`CarrierReason?`) |
| `PortStateChanged` | `PortStateChangedEventArgs`: `Port`, `StateMachine` (`PortStateMachine`), `Transitions` (`IReadOnlyList<int>`), `Previous` (`int?`), `Current` |
| `CarrierLocationChanged` | `CarrierLocationChangedEventArgs`: `Carrier`, `Previous`, `Current`. From one place in the machine to another. |
| `CarrierIdReadFailed`, `UnknownCarrierId`, `IdReaderChanged` | `PortEventArgs`: `Port` |
| `DuplicateCarrierId` | `PortEventArgs`: `Port`, and in `Carrier` the one that already has the name |
| `ActionAccepted` | `CarrierActionEventArgs`: `Action`, `CarrierId`, `PortId`. What the machine now has to do. S3F19 raises a `CancelCarrierOut` for each carrier that was waiting. |

`Previous` and `Current` are the numbers of the state machine's own enum, and `Previous` is `null`
for a state something begins in. A port is begun by `AddPort`.

What the numbers in `Transitions` are, by `StateMachine`:

| | |
| --- | --- |
| `TransferState` | 1 begins; 2 into service, 3 out of it; 4 from in service to blocked; 5 from ready for a transfer to ready to load or to unload; 6 from ready to load and 7 from ready to unload to blocked; 8 and 9 back again; 10 from blocked to ready for a transfer, because one failed |
| `AccessMode` | 1 begins; 2 to auto; 3 to manual |
| `AssociationState` | 1 begins; 2 associated; 3 not associated; 4 with another carrier than before |
| `ReservationState` | 1 begins; 2 reserved; 3 not reserved |

## Registration

Namespace `Microsoft.Extensions.DependencyInjection`. Extensions on `ISecsGemBuilder`.

| Method | What it adds |
| --- | --- |
| `AddCarrierEquipment(Action<CarrierManager>? configure = null)` | `CarrierManager` (set up in `configure`), `CarrierEquipment`, `CarrierObjectProvider` as an `IObjectProvider`, and handlers for the six primaries and for object services. Takes an `ICarrierTagAccess` from the container when there is one. |
| `AddCarrierHost()` | `CarrierHost`, and `AddObjectServices` so a host can read attributes. |

Calling either twice is harmless. `AddCarrierEquipment` composes with `AddSubstrateTracking`,
`AddControlJobs` and `AddProcessJobEquipment`, through `CompositeObjectProvider`.

## Outliving the process

| Member | Signature | Notes |
| --- | --- | --- |
| `CarrierManager.Capture` | `CarrierManagerSnapshot Capture()` | Everything, under the lock. |
| `CarrierManager.Restore` | `CarrierRestoreReport Restore(CarrierManagerSnapshot snapshot)` | Into a manager with its ports declared and no carriers. Raises nothing. |

`CarrierManagerSnapshot`: `Ports` (`LoadPortSnapshot`), `Carriers` (`CarrierSnapshot`, with
`CarrierContentSnapshot`) and `CarrierOutQueue` (`CarrierOutSnapshot`). They carry what the objects
do, with nothing a serializer cannot write.

`CarrierRestoreReport`: `IsAccepted`, `Reason`, `Restored`, `Count`, and `Adjusted`, from what it is
to why it did not come back as it was. A port the manager does not have is there and is not
invented.
