# Barbatos.SecsGem.WaferMap - API reference

Namespace `Barbatos.SecsGem.WaferMap`, except where noted. Concepts and worked examples live in
[`README.md`](README.md); this page is member-by-member.

- [The two ends](#the-two-ends)
  - [`WaferMapEquipment`](#wafermapequipment)
  - [`WaferMapHost`](#wafermaphost)
- [The store](#the-store)
  - [`IWaferMapStore`](#iwafermapstore)
  - [`WaferMapInMemoryStore`](#wafermapinmemorystore)
- [Setup data](#setup-data)
  - [`WaferMapSetup`](#wafermapsetup)
  - [`WaferMapSetupRequest`](#wafermapsetuprequest)
  - [`WaferMapTransmitInquiry`](#wafermaptransmitinquiry)
- [Map data](#map-data)
  - [`WaferMapPosition`](#wafermapposition)
  - [`WaferMapRow`](#wafermaprow)
  - [`WaferMapRowData`](#wafermaprowdata)
  - [`WaferMapArrayData`](#wafermaparraydata)
  - [`WaferMapPoint`](#wafermappoint)
  - [`WaferMapPointData`](#wafermappointdata)
  - [`WaferMapDataRequest`](#wafermapdatarequest)
- [Codes](#codes)
  - [`WaferMapIdType`](#wafermapidtype)
  - [`WaferMapFormat`](#wafermapformat)
  - [`WaferMapOrigin`](#wafermaporigin)
  - [`WaferMapProcessAxis`](#wafermapprocessaxis)
  - [`WaferMapBinFormat`](#wafermapbinformat)
  - [`WaferMapSetupAcknowledgement`](#wafermapsetupacknowledgement)
  - [`WaferMapDataAcknowledgement`](#wafermapdataacknowledgement)
  - [`WaferMapTransmitGrant`](#wafermaptransmitgrant)
  - [`WaferMapBinSelection`](#wafermapbinselection)
  - [`WaferMapError`](#wafermaperror)
  - [`WaferMapErrorEventArgs`](#wafermaperroreventargs)
- [Registration](#registration)

## The two ends

### `WaferMapEquipment`

`sealed class`. The end that sends maps and asks for them: every odd function of stream 12. Not
disposable - it holds nothing that needs releasing.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `WaferMapEquipment(HsmsConnection connection, ILogger<WaferMapEquipment>? logger = null)` | Does not run the connection; uses it. |
| `HandledMessages` | `static IReadOnlyList<(byte Stream, byte Function)>` | One pair: S12F19. |
| `ErrorReported` | `event EventHandler<WaferMapErrorEventArgs>?` | Raised for an arriving S12F19. A reserved code is raised as `Other` and logged; one whose code or location cannot be read is logged and not raised. |
| `HandleAsync` | `ValueTask HandleAsync(SecsTransaction, CancellationToken = default)` | Answers S12F19 by raising the event. Sends nothing back: it has no reply. |
| `SendSetupAsync` | `ValueTask<WaferMapSetupAcknowledgement> SendSetupAsync(WaferMapSetup, CancellationToken = default)` | S12F1. Throws `SecsException` if S12F2 carried no `SDACK`. |
| `RequestSetupAsync` | `ValueTask<WaferMapSetup?> RequestSetupAsync(WaferMapSetupRequest, CancellationToken = default)` | S12F3. `null` means the host has no setup for that material. |
| `InquireTransmitAsync` | `ValueTask<WaferMapTransmitGrant> InquireTransmitAsync(WaferMapTransmitInquiry, CancellationToken = default)` | S12F5. Throws `SecsException` if S12F6 carried no `GRNT1`. |
| `SendRowDataAsync` | `ValueTask<WaferMapDataAcknowledgement> SendRowDataAsync(WaferMapRowData, CancellationToken = default)` | S12F7, map data type 1. |
| `SendArrayDataAsync` | `ValueTask<WaferMapDataAcknowledgement> SendArrayDataAsync(WaferMapArrayData, CancellationToken = default)` | S12F9, map data type 2. |
| `SendPointDataAsync` | `ValueTask<WaferMapDataAcknowledgement> SendPointDataAsync(WaferMapPointData, CancellationToken = default)` | S12F11, map data type 3. |
| `RequestRowDataAsync` | `ValueTask<WaferMapRowData?> RequestRowDataAsync(WaferMapDataRequest, CancellationToken = default)` | S12F13. `null` means no map. |
| `RequestArrayDataAsync` | `ValueTask<WaferMapArrayData?> RequestArrayDataAsync(WaferMapDataRequest, CancellationToken = default)` | S12F15. |
| `RequestPointDataAsync` | `ValueTask<WaferMapPointData?> RequestPointDataAsync(WaferMapDataRequest, CancellationToken = default)` | S12F17. The one request that carries `SDBIN`. |
| `ReportErrorAsync` | `ValueTask ReportErrorAsync(WaferMapError, byte? location = null, CancellationToken = default)` | S12F19. Posted, not sent: no reply is expected. |

The three `Send...DataAsync` methods and `SendSetupAsync` throw `ArgumentOutOfRangeException` for a
bin that is to travel as text and has no character, and `SendSetupAsync` for a die size that is
negative or not a number. A reply whose body is not that message's is a `SecsException`, never a
zero that reads as accepted.

### `WaferMapHost`

`sealed class`. The end that answers: all ten primaries, decoded and handed to an
[`IWaferMapStore`](#iwafermapstore). Not disposable.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `WaferMapHost(IWaferMapStore store, HsmsConnection connection, ILogger<WaferMapHost>? logger = null)` | The connection is for S12F19, the only primary this end sends. |
| `HandledMessages` | `static IReadOnlyList<(byte Stream, byte Function)>` | Ten pairs: S12F1, F3, F5, F7, F9, F11, F13, F15, F17, F19. |
| `ErrorReported` | `event EventHandler<WaferMapErrorEventArgs>?` | Raised for an arriving S12F19, on the same terms as the equipment's. |
| `HandleAsync` | `ValueTask HandleAsync(SecsTransaction, CancellationToken = default)` | Asks the store, then replies. The store is asked before the reply bit is looked at, so a map sent without it is still stored. |
| `ReportErrorAsync` | `ValueTask ReportErrorAsync(WaferMapError, byte? location = null, CancellationToken = default)` | S12F19. Says where a map is wrong, or that there is none for a material. |

A body this end cannot read is answered `Rejected` on S12F2 and `FormatError` on S12F8, S12F10 and
S12F12. On S12F6 it is `MaterialNotFound` for the material, `UnknownFormat` for the format and
`NoSpace` for the length. S12F4, S12F14, S12F16 and S12F18 carry data and no code, so they answer a
zero-length list.

## The store

### `IWaferMapStore`

`interface`. Nine methods, and between them the whole of what a host does in stream 12. Each is
asked inside a transaction the equipment is waiting on, so none should take long.

| Member | Signature | Message |
| --- | --- | --- |
| `SaveSetupAsync` | `ValueTask<WaferMapSetupAcknowledgement> SaveSetupAsync(WaferMapSetup, CancellationToken)` | S12F1 |
| `LoadSetupAsync` | `ValueTask<WaferMapSetup?> LoadSetupAsync(WaferMapSetupRequest, CancellationToken)` | S12F3; `null` answers a zero-length list |
| `InquireTransmitAsync` | `ValueTask<WaferMapTransmitGrant> InquireTransmitAsync(WaferMapTransmitInquiry, CancellationToken)` | S12F5 |
| `SaveRowDataAsync` | `ValueTask<WaferMapDataAcknowledgement> SaveRowDataAsync(WaferMapRowData, CancellationToken)` | S12F7 |
| `SaveArrayDataAsync` | `ValueTask<WaferMapDataAcknowledgement> SaveArrayDataAsync(WaferMapArrayData, CancellationToken)` | S12F9 |
| `SavePointDataAsync` | `ValueTask<WaferMapDataAcknowledgement> SavePointDataAsync(WaferMapPointData, CancellationToken)` | S12F11 |
| `LoadRowDataAsync` | `ValueTask<WaferMapRowData?> LoadRowDataAsync(WaferMapDataRequest, CancellationToken)` | S12F13 |
| `LoadArrayDataAsync` | `ValueTask<WaferMapArrayData?> LoadArrayDataAsync(WaferMapDataRequest, CancellationToken)` | S12F15 |
| `LoadPointDataAsync` | `ValueTask<WaferMapPointData?> LoadPointDataAsync(WaferMapDataRequest, CancellationToken)` | S12F17; reads `BinSelection` |

### `WaferMapInMemoryStore`

`sealed class : IWaferMapStore`. Keyed by material identifier, compared with
`StringComparer.Ordinal`.

| Member | Signature | Notes |
| --- | --- | --- |
| `Capacity` | `int { get; set; }` | 64 by default. A map beyond it is answered `Discarded` and a setup `Rejected`. |
| `Count` | `int { get; }` | How many materials have a setup or a map held. |
| `Grant` | `WaferMapTransmitGrant { get; set; }` | `Granted` by default. Set it to `Busy` to exercise the other end of the handshake. |
| `Clear` | `void Clear()` | Forgets everything. |

It does not convert between the three formats: a map saved as rows is handed back by
`LoadRowDataAsync` and `LoadArrayDataAsync` answers `null`. For `WithoutBins`, `LoadPointDataAsync`
answers one point for each position, stepping along the process axis of the setup it holds for that
material, or along X increasing when it holds none.

## Setup data

### `WaferMapSetup`

`sealed class`. Carried by S12F1 and S12F4, which are not the same fifteen fields:

```
S12F1  equipment -> host   MID IDTYP FNLOC FFROT ORLOC RPSEL REFP DUTMS XDIES YDIES ROWCT COLCT NULBC PRDCT PRAXI
S12F4  host -> equipment   MID IDTYP FNLOC       ORLOC RPSEL REFP DUTMS XDIES YDIES ROWCT COLCT PRDCT BCEQU NULBC MLCL
```

A member that is `null` was not given, and travels as a zero-length item.

| Member | Type | Item | Notes |
| --- | --- | --- | --- |
| `MaterialId` | `required string` | `MID` | |
| `IdType` | `WaferMapIdType` | `IDTYP` | |
| `FlatNotchLocation` | `ushort?` | `FNLOC` | Degrees clockwise from the bottom. |
| `FilmFrameRotation` | `ushort?` | `FFROT` | Degrees clockwise from the bottom. **S12F1 only.** |
| `Origin` | `WaferMapOrigin?` | `ORLOC` | Which die is nought, nought. |
| `ReferencePointSelection` | `byte?` | `RPSEL` | |
| `ReferencePoints` | `IReadOnlyList<WaferMapPosition>` | `REFP` | One item for each point. |
| `DieUnits` | `string` | `DUTMS` | Free text. |
| `DieSizeX`, `DieSizeY` | `double?` | `XDIES`, `YDIES` | In `DieUnits`. `U4` when whole and it fits, `F8` otherwise. |
| `RowCount`, `ColumnCount` | `uint?` | `ROWCT`, `COLCT` | |
| `NullBinCode` | `byte?` | `NULBC` | The bin that means there is no die. |
| `ProcessDieCount` | `uint?` | `PRDCT` | How many die are to be processed. |
| `ProcessAxis` | `WaferMapProcessAxis?` | `PRAXI` | **S12F1 only.** |
| `BinCodeEquivalents` | `ReadOnlyMemory<byte>` | `BCEQU` | **S12F4 only.** |
| `MessageLength` | `uint?` | `MLCL` | **S12F4 only.** |
| `BinFormat` | `WaferMapBinFormat` | | How `NULBC` and `BCEQU` travel. |

### `WaferMapSetupRequest`

`sealed class`. S12F3: the conventions the equipment wants the answer in. `MaterialId`
(`required string`), `IdType`, `MapFormat` (`WaferMapFormat?`), `FlatNotchLocation`,
`FilmFrameRotation`, `Origin`, `ProcessAxis`, `BinCodeEquivalents`, `NullBinCode` and `BinFormat`,
typed as in `WaferMapSetup`.

### `WaferMapTransmitInquiry`

`sealed class`. S12F5: `MaterialId` (`required string`), `IdType`, `MapFormat` (`WaferMapFormat?`),
`MessageLength` (`uint?`, `MLCL`). A length past a `uint` arrives as the largest one, because it is
only ever compared.

## Map data

### `WaferMapPosition`

`readonly record struct WaferMapPosition(int X, int Y)`. A coordinate, with value semantics. Written
as `I4`, and read from any integer format that fits.

### `WaferMapRow`

`sealed class`. One row or column: `Start` (`required WaferMapPosition`) and `IsDecreasing`
(`bool`), which together are `RSINF`, and `Bins` (`ReadOnlyMemory<byte>`, `BINLT`).

### `WaferMapRowData`

`sealed class`. Map data type 1, carried by S12F7 and S12F14: `MaterialId` (`required string`),
`IdType`, `Rows` (`IReadOnlyList<WaferMapRow>`), `BinFormat`.

### `WaferMapArrayData`

`sealed class`. Map data type 2, carried by S12F9 and S12F16: `MaterialId` (`required string`),
`IdType`, `Start` (`WaferMapPosition`, `STRP`), `Bins` (`ReadOnlyMemory<byte>`), `BinFormat`.

### `WaferMapPoint`

`sealed class`. `Position` (`required WaferMapPosition`, `XYPOS`) and `Bins`
(`ReadOnlyMemory<byte>`). `Bins` is a run and not one value: it goes on from `Position` along the
process axis.

### `WaferMapPointData`

`sealed class`. Map data type 3, carried by S12F11 and S12F18: `MaterialId` (`required string`),
`IdType`, `Points` (`IReadOnlyList<WaferMapPoint>`), `BinFormat`.

### `WaferMapDataRequest`

`sealed class`. S12F13, S12F15 and S12F17: `MaterialId` (`required string`), `IdType`,
`BinSelection` (`WaferMapBinSelection`). Only S12F17 carries `BinSelection`.

## Codes

Every table is the item's own, member by member. In an acknowledgement or an error report a reserved
code reads as `Other` and is logged. In any other body it refuses the body.

### `WaferMapIdType`

`enum : byte` - `IDTYP`. `WaferId = 0`, `WaferCassetteId = 1`, `FilmFrameId = 2`.

### `WaferMapFormat`

`enum : byte` - `MAPFT`. `Rows = 0`, `Array = 1`, `Coordinates = 2`.

### `WaferMapOrigin`

`enum : byte` - `ORLOC`. `CenterDie = 0`, `UpperRight = 1`, `UpperLeft = 2`, `LowerLeft = 3`,
`LowerRight = 4`.

### `WaferMapProcessAxis`

`enum : byte` - `PRAXI`. `RowsFromTopIncreasing = 0`, `RowsFromTopDecreasing = 1`,
`RowsFromBottomIncreasing = 2`, `RowsFromBottomDecreasing = 3`, `ColumnsFromLeftIncreasing = 4`,
`ColumnsFromLeftDecreasing = 5`, `ColumnsFromRightIncreasing = 6`, `ColumnsFromRightDecreasing = 7`.

### `WaferMapBinFormat`

`enum`. `Number` is `U1` and the default; `Text` is `A`. A map that arrived with some of each is
`Number`, which holds both.

### `WaferMapSetupAcknowledgement`

`enum : byte` - `SDACK`. `Accepted = 0`, `Rejected = 1`. Every code from 1 up is an error and none
has a name, so all of them read as `Rejected` and one above 1 is logged.

### `WaferMapDataAcknowledgement`

`enum : byte` - `MDACK`. `Accepted = 0`, `FormatError = 1`, `NoIdMatch = 2`, `Discarded = 3`,
`Other = 4`.

### `WaferMapTransmitGrant`

`enum : byte` - `GRNT1`. `Granted = 0`, `Busy = 1`, `NoSpace = 2`, `MapTooLarge = 3`,
`DuplicateId = 4`, `MaterialNotFound = 5`, `UnknownFormat = 6`, `Other = 7`.

### `WaferMapBinSelection`

`enum : byte` - `SDBIN`. `WithBins = 0`, `WithoutBins = 1`.

### `WaferMapError`

`enum : byte` - `MAPER`. `IdNotFound = 0`, `InvalidData = 1`, `FormatError = 2`, `Other = 3`. There
is no code for a map that arrived correctly.

### `WaferMapErrorEventArgs`

`sealed class : EventArgs`. `Error` (`required WaferMapError`) and `Location` (`required byte?`,
`DATLC`), `null` when the report gives no place.

## Registration

Namespace `Microsoft.Extensions.DependencyInjection`. Extensions on `ISecsGemBuilder`, the type
`AddSecsGem` returns.

| Method | What it adds |
| --- | --- |
| `AddWaferMapEquipment()` | `WaferMapEquipment` as a singleton, and a handler for S12F19. |
| `AddWaferMapHost()` | `WaferMapHost`, `WaferMapInMemoryStore` as `IWaferMapStore`, and a handler for all ten primaries. |
| `AddWaferMapHost<TStore>()` | The same with a store of your own. `TryAdd`, so an `IWaferMapStore` already registered wins. |

Either called twice is harmless - the messages go in through the builder's `DeclareOnce` - but
**do not call both on one builder**: both declare S12F19, and two different sets claiming one
message is a conflict rather than a duplicate, so the routing table still refuses it. That is the
distinction `DeclareOnce` keeps on purpose, and here it is doing its job.

Either sits happily beside `AddGemEquipment` or `AddGemHost`, which share no stream and function
pair with stream 12.
