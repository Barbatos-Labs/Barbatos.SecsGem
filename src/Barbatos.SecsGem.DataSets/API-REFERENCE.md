# Barbatos.SecsGem.DataSets - API reference

Namespace `Barbatos.SecsGem.DataSets`, except where noted. Concepts and worked examples live in
[`README.md`](README.md); this page is member-by-member.

- [The two ends](#the-two-ends)
  - [`DataSetHost`](#datasethost)
  - [`DataSetEquipment`](#datasetequipment)
- [The store](#the-store)
  - [`IDataSetStore`](#idatasetstore)
  - [`DataSetInMemoryStore`](#datasetinmemorystore)
  - [`DataSetFileStore`](#datasetfilestore)
- [The payload](#the-payload)
  - [`DataSetPayload`](#datasetpayload)
  - [`DataSetBlock`](#datasetblock)
- [Bodies](#bodies)
  - [`DataSetOpenRequest`](#datasetopenrequest)
  - [`DataSetOpening`](#datasetopening)
  - [`DataSetContent`](#datasetcontent)
  - [`DataSetRequest`](#datasetrequest)
  - [`DataSetStatus`](#datasetstatus)
- [Codes](#codes)
  - [`DataSetGrant`](#datasetgrant)
  - [`DataSetAcknowledgement`](#datasetacknowledgement)
  - [`DataSetOpenMode`](#datasetopenmode)
- [Registration](#registration)
  - [`DataSetServiceCollectionExtensions`](#datasetservicecollectionextensions)
- [What is not here](#what-is-not-here)

## The two ends

Stream 13 runs one way, as stream 8 does: the host sends all eight primaries and the equipment
sends all eight replies.

### `DataSetHost`

`sealed class DataSetHost`

The end that drives every transaction.

| Member | Notes |
| --- | --- |
| `DataSetHost(HsmsConnection connection, ILogger<DataSetHost>? logger = null)` | Throws `ArgumentNullException` for a null connection. |
| `static IReadOnlyList<(byte Stream, byte Function)> HandledMessages` | **Empty.** Nothing in stream 13 arrives at a host unasked; public so the claim can be asserted in a test. |
| `ValueTask<DataSetOpening> OpenAsync(uint dataSetId, DataSetOpenMode mode, uint length = 0, CancellationToken = default)` | S13F1 or S13F5. `ArgumentOutOfRangeException` for a mode that is neither; `SecsException` when the reply carries no `GRANT6`. |
| `ValueTask<DataSetAcknowledgement> SendAsync(uint dataSetId, SecsItem data, CancellationToken = default)` | S13F3. **Takes** the item: it becomes part of the message and is released with it. |
| `ValueTask<DataSetAcknowledgement> SendAsync(uint dataSetId, DataSetPayload data, CancellationToken = default)` | S13F3 from bytes already held. Leaves the payload alone, so it may be sent again - the overload to use when forwarding. |
| `ValueTask<DataSetAcknowledgement> SendBlockAsync(uint dataSetId, uint dataId, uint blockNumber, SecsItem data, CancellationToken = default)` | S13F9, one block. **Takes** the item. `DATAID` is a parameter here because only the caller knows which run a block belongs to. Open first, with the whole data set's value count as the length. |
| `ValueTask<(DataSetGrant Grant, DataSetAcknowledgement? Acknowledgement)> SendInBlocksAsync(uint dataSetId, DataSetPayload data, int blockSize = DataSetBlock.MaximumSize, CancellationToken = default)` | S13F1 with the value count as `LENGTH`, then the data set cut into S13F9s of at most `blockSize` bytes of values under one `DATAID`, numbered from `DataSetBlock.FirstNumber`. A value is never split. Stops at the first refused block; `Acknowledgement` is `null` when the open was refused. Does not close. `ArgumentOutOfRangeException` for a block size below one or above `MaximumSize`; `SecsException` before anything is sent for a payload that is not one well-formed item. |
| `ValueTask<DataSetPayload?> GetAsync(uint dataSetId, CancellationToken = default)` | S13F7. `null` when the equipment has none, which is what an empty `DSDATA` means. `SecsException` when the reply is not a data set. |
| `ValueTask<IReadOnlyList<uint>> ListAsync(CancellationToken = default)` | S13F11. A list of identifiers, or every one in a single item of any unsigned width. **Throws `SecsException`** for an entry that is not a number or that no `U4` holds, because a directory without it says the machine has no such data set. |
| `ValueTask<DataSetAcknowledgement> CloseAsync(uint dataSetId, CancellationToken = default)` | S13F13. Closing is not deleting. |
| `ValueTask<DataSetStatus> StatusAsync(uint dataSetId, CancellationToken = default)` | S13F15. The transaction to send first; `SecsException` when the reply is not a status, including one whose `DSID` or `LENGTH` no `U4` holds. |

`DATAID` is this end's own, incremented per send, get or blocked run, and a parameter only of
`SendBlockAsync` - see [`DataSetRequest.DataId`](#datasetrequest) for why it is a correlation
number. S13F8 and S13F16 are checked for echoing the identifiers they were asked with, and an S13F8
about another `DSID` throws `SecsException`, because its payload comes back alone. Another `DATAID`
is logged, and so is an S13F16 about another data set, whose status names the one it is about.

### `DataSetEquipment`

`sealed class DataSetEquipment`

The end that answers. Takes **no connection**: it has no primary to send.

| Member | Notes |
| --- | --- |
| `DataSetEquipment(IDataSetStore store, ILogger<DataSetEquipment>? logger = null)` | Throws `ArgumentNullException` for a null store. |
| `static IReadOnlyList<(byte Stream, byte Function)> HandledMessages` | S13F1, F3, F5, F7, F9, F11, F13 and F15. |
| `ValueTask HandleAsync(SecsTransaction transaction, CancellationToken = default)` | Answers one of the eight. The store is asked before the reply bit is looked at. An S13F9 body that is not four items is refused `InvalidData` and logged. |

No events: the store's own methods are the arrival point.

## The store

### `IDataSetStore`

`interface IDataSetStore`

| Member | Message |
| --- | --- |
| `ValueTask<DataSetOpening> OpenAsync(DataSetOpenRequest request, CancellationToken)` | S13F1 and S13F5 |
| `ValueTask<DataSetAcknowledgement> SaveAsync(DataSetContent content, CancellationToken)` | S13F3 |
| `ValueTask<DataSetAcknowledgement> SaveBlockAsync(DataSetBlock block, CancellationToken)` | S13F9 - **defaulted**, and the default answers `NotAvailable`, so an older store compiles and says truthfully that it does not take blocks |
| `ValueTask<DataSetPayload?> LoadAsync(DataSetRequest request, CancellationToken)` | S13F7 - `null` is answered with an empty `DSDATA` |
| `ValueTask<IReadOnlyList<uint>> ListAsync(CancellationToken)` | S13F11 |
| `ValueTask<DataSetAcknowledgement> CloseAsync(uint dataSetId, CancellationToken)` | S13F13 |
| `ValueTask<DataSetStatus> StatusAsync(uint dataSetId, CancellationToken)` | S13F15 |

Every method is awaited inside the transaction the host is waiting on. Enforcing the open-then-send
sequence is the store's decision, not the package's.

### `DataSetInMemoryStore`

`sealed class DataSetInMemoryStore : IDataSetStore`

| Member | Notes |
| --- | --- |
| `int Capacity { get; set; }` | Default 64. An open for send beyond it is refused `NoSpace`. |
| `int Count { get; }` | Data sets held. |
| `int OpenCount { get; }` | Data sets open. |
| `void Add(uint dataSetId, DataSetPayload data, uint length = 0)` | Puts one in without a transaction - how an equipment offers a data set, since stream 13 has no primary that announces one. |
| `DataSetPayload? Get(uint dataSetId)` | What is held. |
| `bool IsOpen(uint dataSetId, out DataSetOpenMode mode)` | Whether, and how. |
| `long? ReceivedCount(uint dataSetId)` | Values of a blocked send taken so far; `null` when no run is in progress. Nothing on the wire reports it. |

It enforces the sequence, reports the length it was given rather than one computed from the
payload, and treats an open for send with nothing behind it as not a data set - neither the
directory nor the status admits to one, and an open for read of one is refused `NoSpace`. No
`Capture` / `Restore`: see the README.

**Blocks**, by rules the file store shares: the first block after an open for send sets the run's
base number, format and `DATAID`; each later one must carry the next number, the same format and
the same `DATAID` without taking the value count past `LENGTH`; the block that reaches `LENGTH`
stores the data set. A refused block changes nothing - `InvalidDataSet` when the data set is not
open for send, `InvalidData` otherwise - and an S13F3 or a close in the middle of a run is refused
`InvalidData`. A granted open of either kind abandons the run. Until the last block the directory,
the status and a read report what was there before.

### `DataSetFileStore`

`sealed class DataSetFileStore : IDataSetStore`

One file per data set, written through and renamed into place, adopting whatever is in the directory
when it is constructed. The mechanism is `DurableRecordDirectory`, shared as source with the control
program, recipe and item stores. **One store per directory.**

| Member | Notes |
| --- | --- |
| `DataSetFileStore(string directory, ILogger<DataSetFileStore>? logger = null)` | Creates and scans the directory **here** rather than on first use. `Capacity` is not enforced on what is adopted. |
| `string Directory { get; }` | Where the records live, as a full path. |
| `int Capacity { get; set; }` | As the in-memory store's, and not durable. A declaration with no data yet counts against it, as it does there. |
| `int Count { get; }` | What is on the disk. An open for send whose data has not arrived is **not** one, where the in-memory store counts that entry. |
| `int OpenCount { get; }` | **Zero on every open of the store**: an open is a transaction in flight. |
| `bool IsOpen(uint dataSetId, out DataSetOpenMode mode)` | Whether it is open, and how. |
| `bool Has(uint dataSetId)` | Whether a data set is held, contents and all - where `DataSetInMemoryStore.Get` hands the contents back. |
| `ValueTask AddAsync(uint dataSetId, DataSetPayload data, uint length = 0, CancellationToken cancellationToken = default)` | How an equipment offers a data set for a host to fetch, stream 13 having no primary that announces one. |
| `ValueTask<long?> ReceivedCountAsync(uint dataSetId, CancellationToken cancellationToken = default)` | As the in-memory store's `ReceivedCount`. |
| `const string RecordExtension`, `PartialExtension` | `.dataset` and `.writing`. |

**The length is written with the payload or not at all.** S13F1 declares it and S13F3 does not carry
it, so between the open and the data there is a number and no data set - kept in memory, never on
the disk, because a record whose length field disagreed with its own payload would be a machine
reporting S13F16 figures it cannot stand behind. `CloseAsync` forgets such a declaration, which the
in-memory store does not; no host can see the difference.

**A blocked send is not written until its last block**, by the in-memory store's rules: a run in
progress is a transaction in flight, like the open it belongs to, and the record is written once,
whole, from the pieces as they arrived. A write the disk refuses leaves the run waiting and the
previous record standing.

No `Capture`/`Restore` pair, for the in-memory store's reason and because this is durable through an
implementation.

## The payload

### `DataSetPayload`

`sealed class DataSetPayload`

A data set's contents - `DSDATA` - as the encoded item that carried them. This type exists because
`DSDATA` is the one payload stream 13 needs that the catalogue never defines, and because a
`SecsItem` from an arriving message is released with that message and has no clone.

| Member | Notes |
| --- | --- |
| `ReadOnlyMemory<byte> Encoded { get; }` | The encoded item: format header, length header and payload. |
| `SecsFormat? Format { get; }` | The arriving item's format. `null` for a payload built by `FromEncoded` without one. |
| `int? Count { get; }` | How many values the item carried. `null` under the same condition. |
| `bool IsEmpty { get; }` | **No bytes, or no values.** Not the same as having no bytes - a zero-length list encodes to two. |
| `static DataSetPayload From(SecsItem item)` | One copy. The item stays the caller's to dispose. |
| `static DataSetPayload FromEncoded(ReadOnlyMemory<byte> encoded, SecsFormat? format = null, int? count = null)` | No copy, for a store that already owns its bytes. |
| `SecsItem? Decode()` | A fresh item the caller disposes. `null` only when there are no bytes - an item carrying no values still decodes. |
| `override string ToString()` | `ASCII[4], 6 encoded bytes`. |

It is **not** a process program body. `Barbatos.SecsGem.Gem` hands one of those about as plain
bytes because `PPBODY` is defined as a `B`; these bytes are an item tree.

### `DataSetBlock`

`sealed class DataSetBlock` - what S13F9 carried, as `IDataSetStore.SaveBlockAsync` receives it.

| Member | Item / notes |
| --- | --- |
| `const uint FirstNumber` | 1 - what `SendInBlocksAsync` numbers from, as stream 8's blocks are numbered. The shipped stores take a run's first number as its base, whatever it is. |
| `const int MaximumSize` | 65,536 - the most bytes of values `SendInBlocksAsync` puts in one block, off the large object heap. |
| `required uint DataSetId` | `DSID` |
| `required uint DataId` | `DATAID` - one per run |
| `required uint Number` | `BLKNUM`, a `U4` as S8F7's and S21F11's |
| `required DataSetPayload Data` | `DSDATA` - an item of the whole data set's format carrying a run of its values |
| `override string ToString()` | `data set 41 #7, block 2: U4[300], 1203 encoded bytes`. |

A block is an item of the whole's format because `DSDATA` is one item at S13F3 and so one block
must be the whole; the end is S13F1's `LENGTH` counted in values, the reading
`Barbatos.SecsGem.ItemTransfer` gives the same item. The README has the argument.

## Bodies

### `DataSetOpenRequest`

| Member | Item |
| --- | --- |
| `required uint DataSetId` | `DSID` |
| `required DataSetOpenMode Mode` | which open |
| `uint Length` | `LENGTH`, S13F1 only - handed to the store and **not checked**; see the README |

### `DataSetOpening`

| Member | Item |
| --- | --- |
| `required DataSetGrant Grant` | `GRANT6` |
| `uint? Length` | `LENGTH`, carried by S13F6 only. `null` when no length was given or none could be read, and on every S13F2; a store that leaves it `null` sends a zero-length item |
| `bool IsGranted` | `Grant == Ok` |

### `DataSetContent`

| Member | Item |
| --- | --- |
| `required uint DataSetId` | `DSID` |
| `required uint DataId` | `DATAID` |
| `required DataSetPayload Data` | `DSDATA` - the store's to keep |

### `DataSetRequest`

| Member | Item |
| --- | --- |
| `required uint DataSetId` | `DSID` |
| `required uint DataId` | `DATAID`, echoed in S13F8 |

`DataId` is taken to be a correlation number rather than a name for part of a data set, which is
the one inference in this package's reading of the rows: stream 13 has a *separate* item for which
part, and three other packages here already serve `DATAID` the same way.

### `DataSetStatus`

| Member | Item |
| --- | --- |
| `required uint DataSetId` | `DSID` |
| `uint Length` | `LENGTH` |
| `required DataSetAcknowledgement Acknowledgement` | `ACKC13` |
| `bool Exists` | `Acknowledgement == Accepted` |

## Codes

### `DataSetGrant`

`GRANT6`, quoted from the dictionary's own table.

| Member | Value |
| --- | --- |
| `Ok` | 0 |
| `Busy` | 1 |
| `NoSpace` | 2 - also the only refusal available for a data set the equipment does not have |
| `Other` | 3 - the table's own reserved range, 3 to 63 |

### `DataSetAcknowledgement`

`ACKC13`, whose four codes `ACKC15` corroborates exactly.

| Member | Value |
| --- | --- |
| `Accepted` | 0 |
| `NotAvailable` | 1 |
| `InvalidDataSet` | 2 - no such data set, and the code a store refuses an unopened one with |
| `InvalidData` | 3 - including a length mismatch under the store's own definition of length |
| `Other` | 4 - **not** a reserved range: this table declares none, so this is the library covering for it |

### `DataSetOpenMode`

Valued by function number.

| Member | Value |
| --- | --- |
| `Send` | 1 - S13F1 |
| `Request` | 5 - S13F5 |

## Registration

### `DataSetServiceCollectionExtensions`

Namespace `Microsoft.Extensions.DependencyInjection`.

| Member | Notes |
| --- | --- |
| `ISecsGemBuilder AddDataSetEquipment(this ISecsGemBuilder)` | The equipment side with `DataSetInMemoryStore`. |
| `ISecsGemBuilder AddDataSetFileEquipment(this ISecsGemBuilder, string directory)` | With `DataSetFileStore`, which outlives the process. The directory is a parameter because this package has no options type. |
| `ISecsGemBuilder AddDataSetEquipment<TStore>(this ISecsGemBuilder)` | With a store of your own. `TryAdd`, so one already in the container wins. Declares all eight primaries. |
| `ISecsGemBuilder AddDataSetEquipment(this ISecsGemBuilder, IDataSetStore store)` | With a store you have already built - one with a capacity of its own, or one an equipment has put a data set into. |
| `ISecsGemBuilder AddDataSetHost(this ISecsGemBuilder)` | Registers `DataSetHost` and **nothing else** - one of two registrations in this repository that add no route, the other being `AddControlProgramHost`. |

No deferred factory on the equipment side, unlike every other end here: it takes no connection, so
there is no cycle to break.

## What is not here

- Any message that announces a data set. Stream 13 has none; `ListAsync` and `StatusAsync` are how
  a host finds out.
- A snapshot pair. `DataSetFileStore` is durable through an implementation, as every store here
  that keeps what a host sent is.
