# Barbatos.SecsGem.Substrates - API reference

Namespace `Barbatos.SecsGem.Substrates`. Concepts, the state diagrams and the provenance warning
live in [`README.md`](README.md); this page is member-by-member.

- [`SubstrateTracker`](#substratetracker)
- [The objects](#the-objects)
  - [`Substrate`](#substrate)
  - [`SubstrateVisit`](#substratevisit)
  - [`SubstrateLocation`](#substratelocation)
  - [`SubstrateBatchLocation`](#substratebatchlocation)
- [The states](#the-states)
- [`SubstrateResult`](#substrateresult)
- [`SubstrateObjectProvider`](#substrateobjectprovider)
- [Events](#events)
- [Registration](#registration)

## `SubstrateTracker`

`sealed class`. The substrates, the locations, and E90's rules. No connection and no messages,
because E90 has none: this is the package, and nearly all of its tests never open a link.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `SubstrateTracker(TimeProvider? timeProvider = null)` | The clock behind `Substrate.History`. |
| `HistoryCapacity` | `int { get; set; }` | How many places a history keeps, 256 unless set. When it is full the oldest but the first goes. Less than 2 throws. |
| `AllowsHostRegistration` | `bool { get; set; }` | Whether a host may register a substrate with S14F9 and have one forgotten with S14F11. `false` unless set. |
| `AllowsHostUpdates` | `bool { get; set; }` | Whether a host may tell of a substrate with `UpdateSubstrateObject`, an S14F19. `false` unless set. |
| `FormatTime` | `Func<DateTimeOffset, string> { get; set; }` | How a time in a history reads to a host. `SecsTime.Format`, sixteen characters, unless set. |
| `Substrates` | `IReadOnlyCollection<Substrate> { get; }` | A snapshot, taken under the lock. |
| `Locations` | `IReadOnlyCollection<SubstrateLocation> { get; }` | |
| `AddLocation` | `SubstrateLocation AddLocation(string locationId)` | Declares geography. Declaring twice returns the same location and resets nothing. |
| `BatchLocations` | `IReadOnlyCollection<SubstrateBatchLocation> { get; }` | Their positions are in `Locations` too. |
| `AddBatchLocation` | `SubstrateBatchLocation AddBatchLocation(string batchLocationId, int positions)` | Declares a place that holds several. Twice returns the same one; with another number of positions, or over a location that is there, it throws `ArgumentException`. |
| `FindBatchLocation` | `SubstrateBatchLocation? FindBatchLocation(string batchLocationId)` | |
| `FindSubstrate` | `Substrate? FindSubstrate(string substrateId)` | |
| `FindLocation` | `SubstrateLocation? FindLocation(string locationId)` | |
| `Add` | `SubstrateResult Add(string substrateId, string sourceLocationId, byte slotId = 0)` | Starts a substrate `AtSource` and `NeedsProcessing`. Refused for an unknown or occupied location, or a substrate already tracked. |
| `Describe` | `SubstrateResult Describe(string substrateId, string? lotId = null, SubstrateUsage? usage = null, SubstrateKind? kind = null, string? destinationLocationId = null, string? acquiredId = null, byte? materialStatus = null)` | The labels, settable at any time; `null` leaves one as it is. A destination naming no declared location is refused, and so is a kind that is none. |
| `MoveTo` | `SubstrateResult MoveTo(string substrateId, string locationId)` | Derives the transport state from where it went. Refused while `InProcess`, once `Lost`, or into an occupied location. |
| `AcknowledgeAtSource` | `SubstrateResult AcknowledgeAtSource(string substrateId)` | Transition 8: it is `AtDestination`, that is where it came from, and somebody says so. Nothing moves. |
| `BeginProcessing` | `SubstrateResult BeginProcessing(string substrateId)` | Only from `NeedsProcessing` and only while `AtWork`. |
| `EndProcessing` | `SubstrateResult EndProcessing(string substrateId, SubstrateProcessingState state)` | Only from `InProcess`. `state` must be `Processed`, `Aborted`, `Stopped` or `Rejected`, or `NeedsProcessing` when another step is to come; anything else throws `ArgumentOutOfRangeException`. |
| `Skip` | `SubstrateResult Skip(string substrateId)` | From `NeedsProcessing` or `InProcess`. |
| `Lose` | `SubstrateResult Lose(string substrateId)` | From `NeedsProcessing` or `InProcess`. Empties the location it was at. Refused once its work is over. |
| `Remove` | `SubstrateResult Remove(string substrateId)` | Only once `AtDestination` (transition 7) or `Lost` (9). |
| `AcknowledgeRemoval` | `SubstrateResult AcknowledgeRemoval(string substrateId)` | Transition 9, from anywhere: somebody says that it is gone. |
| `HasIdReader` | `bool { get; set; }` | Whether this machine reads the identifiers off its substrates. `false` unless set, and for the substrates that begin after it was. |
| `ReportId` | `SubstrateResult ReportId(string substrateId, string? acquiredId)` | What was read, `null` for nothing. Only from `NotConfirmed`. Another identifier is accepted, and waits for the host. |
| `Proceed`, `Cancel` | `SubstrateResult Proceed(string substrateId)` | The host's answer about one that is `WaitingForHost`: it is the one, or it is not. |
| `SetIdReaderAvailable` | `SubstrateResult SetIdReaderAvailable(bool isAvailable)` | Refused without `HasIdReader`. |
| `IsIdReaderAvailable` | `bool { get; }` | `true` until somebody says otherwise. |
| `SubstrateStateChanged` | `event EventHandler<SubstrateStateChangedEventArgs>?` | After the move, inside the lock. Two when a substrate begins, three with `HasIdReader`, and one after it is forgotten. |
| `SetEventsDisabled` | `SubstrateResult SetEventsDisabled(string locationId, bool isDisabled)` | Whether nobody is told when that location fills up or empties. A host sets the same as `DisableEvents`. Refused for a position in a batch location. |
| `SetBatchEventsDisabled` | `SubstrateResult SetBatchEventsDisabled(string batchLocationId, bool isDisabled)` | The same of a batch location. |
| `LocationChanged` | `event EventHandler<SubstrateLocationChangedEventArgs>?` | Not raised for a location whose events are disabled, nor for a position in a batch location. |
| `BatchLocationChanged` | `event EventHandler<SubstrateBatchLocationChangedEventArgs>?` | The first substrate came, or the last one left. |
| `IdReaderChanged` | `event EventHandler<SubstrateIdReaderChangedEventArgs>?` | `IsAvailable`. Once for each change. |

Every refusal carries a `Reason` naming the state that refused it. Handlers must not call back into
the tracker - the events are raised under its lock.

## The objects

### `Substrate`

`sealed class`. Public getters, **internal setters**: the only thing that can move a substrate is
the tracker.

`SubstrateId`, `TransportState`, `ProcessingState`, `LocationId`, `SourceLocationId`,
`DestinationLocationId`, `SlotId` (`byte`, for the application: a host has no attribute for it),
`LotId`, `MaterialStatus` (`byte?`), `Usage` (`SubstrateUsage?`), `Kind` (`SubstrateKind?`), `AcquiredId`, `IdState`
(`SubstrateIdState?`, `null` without a reader), `History` (`IReadOnlyList<SubstrateVisit>`), and `IsFinished` - true for every ending E90 names, `Skipped` and
`Lost` included.

### `SubstrateVisit`

`sealed record SubstrateVisit(string LocationId, DateTimeOffset TimeIn, DateTimeOffset? TimeOut = null)`.
One place in a history. `TimeOut` is `null` for the place the substrate is at. A list that was handed out
does not change; the next move makes another.

### `SubstrateLocation`

`sealed class`. `LocationId`, `State`, `SubstrateId` (`string?`), `AreEventsDisabled`, `Batch`
(`SubstrateBatchLocation?`, for a position in one) and `BatchPosition` (empty otherwise). One substrate at a
time; the state follows the substrates and cannot be assigned.

### `SubstrateBatchLocation`

`sealed class`. `BatchLocationId`, `Positions` (`IReadOnlyList<SubstrateLocation>`, in order, called
`BOAT.1` and on), `State`, `AreEventsDisabled`. Occupied while anything is in it.

## The states

| Enum | Members |
| --- | --- |
| `SubstrateTransportState` | `AtSource`, `AtWork`, `AtDestination` |
| `SubstrateProcessingState` | `NeedsProcessing`, `InProcess`, `Processed`, `Aborted`, `Stopped`, `Rejected`, `Lost`, `Skipped` |
| `SubstrateIdState` | `NotConfirmed`, `WaitingForHost`, `Confirmed`, `ConfirmationFailed` |
| `SubstrateLocationState` | `Unoccupied`, `Occupied` |
| `SubstrateKind : byte` | `Wafer = 0`, `FlatPanel = 1`, `CompactDisc = 2`, `MaskOrReticle = 3` |
| `SubstrateUsage : byte` | `Product = 0`, `Test = 1`, `Filler = 2`, `Cleaning = 3`. Any other number is a usage of the fab's own |
| `SubstrateStateMachine` | `TransportState`, `ProcessingState`, `IdState` - which enum an event's states belong to |
| `SubstrateTransition` | `CreatedAtSource = 1`, `SourceToWork = 2`, `WorkToSource = 3`, `WorkToWork = 4`, `WorkToDestination = 5`, `DestinationToWork = 6`, `RemovedFromDestination = 7`, `DestinationToSource = 8`, `Removed = 9`, `CreatedNeedsProcessing = 10`, `NeedsProcessingToInProcess = 11`, `InProcessToComplete = 12`, `InProcessToNeedsProcessing = 13`, `NeedsProcessingToComplete = 14`; and, numbered here and by neither manual, `CreatedNotConfirmed = 15`, `NotConfirmedToConfirmed = 16`, `NotConfirmedToWaitingWithAnother = 17`, `NotConfirmedToWaitingUnread = 18`, `WaitingToConfirmed = 19`, `WaitingToConfirmationFailed = 20` |

## `SubstrateResult`

`sealed class`. `IsAccepted` (`required bool`) and `Reason` (`string`).

No acknowledgement code, because E90 has no messages to carry one. An application that must answer
a host maps the reason to whatever code that message has.

## `SubstrateObjectProvider`

`sealed class : IObjectProvider` (from `Barbatos.SecsGem.Objects`). E90's entire wire presence.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `SubstrateObjectProvider(SubstrateTracker tracker)` | |
| `SubstrateType` | `const string` = `"Substrate"` | |
| `SubstrateLocationType` | `const string` = `"SubstLoc"` | |
| `BatchLocationType` | `const string` = `"BatchLoc"` | Among the types only on a machine that has one. |
| `UpdateService` | `const string` = `"UpdateSubstrateObject"` | |
| `UpdateRequest` | `static ObjectServiceRequest UpdateRequest(string substrateId, IReadOnlyList<ObjectAttribute> attributes)` | What a host gives to `ObjectServices.RequestServiceAsync`. `ObjID` is put in front of the attributes. |

The attributes, their formats and their codes are in the
[README](README.md#attributes-over-stream-14). A host may set `LotID`, `SubstType` and `SubstUsage`,
all through the tracker. Everything else is `ReadOnlyAttribute` or `UnknownAttributeName`, and a
value that cannot be read `InvalidAttributeValue`, all checked before anything is written; the three
are taken in one call, so a refused set changes nothing. Of either kind of location a host may set
`DisableEvents`.

`CreateAsync` and `DeleteAsync` answer `UnsupportedOption` unless `SubstrateTracker.AllowsHostRegistration`
is on, and always for a location. On, a substrate without an `ObjID` or a place is
`InsufficientParameters`, one with both kinds of place `ParametersImproperlySpecified`, one that is tracked already `ObjectIdentifierInUse`, and a value it cannot
begin with, or a place that is taken or not there, `InvalidAttributeValue`.

`RequestServiceAsync` answers `UnknownService` unless `SubstrateTracker.AllowsHostUpdates` is on. On, a
request that lacks something or holds what it may not is `InvalidParameter`, one that cannot be done
`NotCompleted`, and one that is done `Completed`. The reply has `ObjectLinkID` (0), `ObjectActionStatus`
(the acknowledgement) and `ObjectActionParameterResult`: what the substrate has now for each attribute
that was given, and nothing in it after a refusal.

## Events

`SubstrateStateChangedEventArgs`: `Substrate`, `StateMachine`, `Transition` (`SubstrateTransition`),
`Previous` (`int?`, `null` when it begins) and `Current` (`int?`, `null` when it is not tracked any
more) - the states as `int`, because two enums cannot share one property.
`SubstrateLocationChangedEventArgs`: `Location`, `Transition` (`int`: 1 filled up, 2 emptied),
`Previous`, `Current`, typed, because a location has one state machine.
`SubstrateBatchLocationChangedEventArgs`: `BatchLocation`, and the same three.

Raised after the move and inside the tracker's lock.

## Registration

Namespace `Microsoft.Extensions.DependencyInjection`. Extension on `ISecsGemBuilder`.

| Method | What it adds |
| --- | --- |
| `AddSubstrateTracking(Action<SubstrateTracker>? configure = null)` | `SubstrateTracker` (on the container's `TimeProvider`, locations declared in `configure`), `SubstrateObjectProvider` as an `IObjectProvider`, and the messages of object services. |

One method, because E90 has one side. It composes with `AddCarrierEquipment` and `AddControlJobs`:
every provider answers, through `CompositeObjectProvider`.

## Outliving the process

| Member | Signature | Notes |
| --- | --- | --- |
| `SubstrateTracker.Capture` | `SubstrateTrackerSnapshot Capture()` | A faithful record, taken under the lock. |
| `SubstrateTracker.Restore` | `SubstrateRestoreReport Restore(SubstrateTrackerSnapshot snapshot)` | Into a tracker with no substrates. Raises nothing. |

`SubstrateTrackerSnapshot` holds `Locations` (`IReadOnlyList<string>` - names only), `SilentLocations`
(those of them whose events were disabled), `BatchLocations`
(`IReadOnlyList<SubstrateBatchLocationSnapshot>`: `BatchLocationId`, `Positions`, `AreEventsDisabled`) and
`Substrates` (`IReadOnlyList<SubstrateSnapshot>`). `SubstrateSnapshot` carries every `Substrate`
property. `SubstrateRestoreReport` has the same shape as the other restore reports: `IsAccepted`,
`Reason`, `Restored`, `Adjusted`, `Count`.

**This is the one place in the stack where a snapshot keeps an observation** - a wafer's location
and transport state - because E90 has no way to re-sense where a wafer is and a tracker that forgot
would lose the lot. A substrate that was `InProcess` comes back `Stopped`. Both are explained in the
[README](README.md#outliving-the-process-and-the-one-exception-in-this-stack).
