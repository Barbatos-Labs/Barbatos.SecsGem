# Barbatos.SecsGem.ItemTransfer - API reference

Namespace `Barbatos.SecsGem.ItemTransfer`, except where noted. Concepts and worked examples live in
[`README.md`](README.md); this page is member-by-member.

- [The end](#the-end)
  - [`ItemTransferPeer`](#itemtransferpeer)
- [The store](#the-store)
  - [`IItemStore`](#iitemstore)
  - [`ItemInMemoryStore`](#iteminmemorystore)
- [The item](#the-item)
  - [`Item`](#item)
  - [`ItemPayload`](#itempayload)
  - [`ItemAttribute`](#itemattribute)
  - [`ItemAttributeRequest`](#itemattributerequest)
  - [`ItemTransferRequest`](#itemtransferrequest)
- [Codes](#codes)
  - [`ItemTransferGrant`](#itemtransfergrant)
  - [`ItemAcknowledgement`](#itemacknowledgement)
- [Registration](#registration)
- [What is not here](#what-is-not-here)

## The end

There is one, because every row of stream 21 travels either way. `Barbatos.SecsGem.Material` for
stream 4 is the only other package here that can say that.

### `ItemTransferPeer`

`sealed class ItemTransferPeer`

| Member | Notes |
| --- | --- |
| `ItemTransferPeer(IItemStore store, HsmsConnection connection, ILogger<ItemTransferPeer>? logger = null)` | Throws `ArgumentNullException` for a null store or connection. |
| `static IReadOnlyList<(byte Stream, byte Function)> HandledMessages` | S21F1, F3, F5, F7, F9, F11, F15 and F17 - eight of stream 21's ten pairs. **Both what this end sends and what it answers**, which is true of one other list in this stack. |
| `ValueTask<IReadOnlyList<Item>> ListAsync(string itemType = "", CancellationToken = default)` | S21F1. Empty `itemType` asks for every kind. **Throws `SecsException`** when the reply is not a directory, or an entry is short of its three fields or names no item. |
| `ValueTask<T> AttributesAsync<T>(ItemAttributeRequest request, Func<IReadOnlyList<ItemAttribute>, T> read, CancellationToken = default)` | S21F3. **The callback is the contract**: each value is a view into the reply, which is disposed when this returns. `SecsException` when S21F4 carried no attribute list, or an attribute in it had no name or no value, or its `ITEMID` is there and is not a word - and then `read` is not called. |
| `ValueTask<(ItemTransferGrant Grant, uint DataId)> RequestAsync(string itemId, uint length, CancellationToken = default)` | S21F5. The correlation number comes back because the send has to quote the same one; it is this end's own, incremented per request. `SecsException` when the reply carried no `GRANT`. |
| `ValueTask<ItemAcknowledgement> SendAsync(string itemId, uint dataId, SecsItem data, CancellationToken = default)` | S21F7. The item is **taken**: it goes into the message and is disposed with it. |
| `ValueTask<ItemAcknowledgement> SendAsync(string itemId, uint dataId, ItemPayload data, CancellationToken = default)` | S21F7. The overload for forwarding - the payload stays the caller's and may be sent again. |
| `ValueTask<(ItemBlockGrant Grant, uint DataId)> RequestBlocksAsync(string itemId, uint blockSize, CancellationToken = default)` | S21F9. **Send blocks of the size that comes back**: S21F10 may reduce it. A granted size larger than the one offered is logged and the offered one kept. |
| `ValueTask<(uint BlockNumber, ItemAcknowledgement Acknowledgement)> SendBlockAsync(string itemId, uint blockNumber, bool last, ReadOnlyMemory<byte> block, CancellationToken = default)` | S21F11. A block is bytes, because `ITEMPART` is a `B`; the number S21F12 echoes comes back. `SecsException` when the reply carries no `BLKACK`, or a number no `U4` holds - an echo this end would otherwise have read as another block. |
| `ValueTask<ItemAcknowledgement> AbortAsync(string itemId, uint dataId, CancellationToken = default)` | S21F15. Aborting is not deleting. |
| `ValueTask<ItemAcknowledgement> DeleteAsync(string itemId, CancellationToken = default)` | S21F17. **The one destructive message in this package**, and the only one in the stream. |
| `ValueTask HandleAsync(SecsTransaction transaction, CancellationToken = default)` | Answers one of the six. The store is asked **before** the reply bit is looked at, so an item sent without it is still stored. |

A reply that answers for a different `ITEMID` is **logged and still returned** - the same choice
`Barbatos.SecsGem.Objects` makes about an S2F64 echoing the wrong `DATAID`. A caller that wants to
act on the mismatch has the log; one that wanted the attributes has them.

An acknowledgement code above 1 is a refusal and the code goes to the log, because none of this
stream's three acknowledgement items has a table of values to interpret it with. A code of exactly
1 is the refusal this package names, so nothing is logged for it.

## The store

### `IItemStore`

Six methods, one per implemented primary. Each is awaited inside the transaction the other end is
waiting on.

| Member | Notes |
| --- | --- |
| `ValueTask<IReadOnlyList<Item>> ListAsync(string itemType, CancellationToken)` | S21F1. Empty asks for every kind. `ITEMTYPE` has no vocabulary in the reference, so what a type means is the two ends' own business. |
| `ValueTask<IReadOnlyList<ItemAttribute>> AttributesAsync(ItemAttributeRequest request, CancellationToken)` | S21F3. An empty attribute list asks for all of them, which is S14F1's reading of the same item - and only the requester's own zero-length list: a blank name is a name that matches nothing, and a bare `ATTRID` is a list of one. Empty is the only refusal S21F4 has. **Whatever is handed back stays the store's**: the codec copies each value into the reply and disposes nothing. |
| `ValueTask<ItemTransferGrant> RequestAsync(ItemTransferRequest request, CancellationToken)` | S21F5. The cheap place to say no: after the grant, the next message is the whole item. |
| `ValueTask<ItemAcknowledgement> SaveAsync(string itemId, uint dataId, ItemPayload data, CancellationToken)` | S21F7. The payload is already copied out of the arriving message. |
| `ValueTask<ItemAcknowledgement> AbortAsync(string itemId, uint dataId, CancellationToken)` | S21F15. |
| `ValueTask<ItemAcknowledgement> DeleteAsync(string itemId, CancellationToken)` | S21F17. |

### `ItemInMemoryStore`

`sealed class ItemInMemoryStore : IItemStore`

| Member | Notes |
| --- | --- |
| `int Capacity { get; set; }` | How many items may be held. Default 64. A request beyond it is refused `NoSpace`. |
| `int Count { get; }` | How many are held. |
| `int GrantedCount { get; }` | How many transfers have been granted and not yet sent. |
| `void Add(Item item, ItemPayload? data = null, IReadOnlyList<ItemAttribute>? attributes = null)` | Puts an item in without a transaction. **How a peer offers one**: stream 21 has no "I have a new item" primary, so the other end finds out with S21F1. The attribute values are **kept, not copied** - do not dispose one while the store holds it. No S21F3 reaches into them: the codec copies. |
| `Item? Find(string itemId)` | `null` when there is none. |
| `ItemPayload? Contents(string itemId)` | `null` when there are none. |

Three of its rules are **its own choices, not E5's**, and each is tested where it is made:

- **A transfer must be requested before it is sent**, quoting the correlation number the grant
  carried. Two transfers of one item can be in flight.
- **`LENGTH` counts values, not bytes.** The reference says nothing about what it counts.
- **A received item keeps the type it was listed with**, because nothing in stream 21 carries
  `ITEMTYPE` on a send.

No `Capture`/`Restore` pair, on purpose: an item is not state a machine claims about itself.

### `ItemFileStore`

`sealed class ItemFileStore : IItemStore`

One file per item, written through and renamed into place, adopting whatever is in the directory when
it is constructed. The mechanism is `DurableRecordDirectory`, shared as source with the control
program, data set and recipe stores. **One store per directory** - and since both ends of stream 21
have a store, two peers in one process need two directories.

| Member | Notes |
| --- | --- |
| `ItemFileStore(string directory, ILogger<ItemFileStore>? logger = null)` | Creates and scans the directory **here** rather than on first use. `Capacity` is not enforced on what is adopted. |
| `string Directory { get; }` | Where the records live, as a full path. |
| `int Capacity { get; set; }` | As the in-memory store's, and not durable. |
| `int Count { get; }` | How many items are held, contents or no contents. |
| `int GrantedCount { get; }` | **Zero on every open**: a grant is a transaction in flight. |
| `Item? Find(string itemId)` | Out of the index and not off the disk, so a directory request is not a scan of every record. |
| `ValueTask<ItemPayload?> ContentsAsync(string itemId, CancellationToken cancellationToken = default)` | Asynchronous where `ItemInMemoryStore.Contents` is not, the contents being in a file. Null for an item that was only listed **and** for a record that will not read - the second is logged. |
| `ValueTask AddAsync(Item item, ItemPayload? data = null, IReadOnlyList<ItemAttribute>? attributes = null, CancellationToken cancellationToken = default)` | **The only way an item gets attributes**, no row of stream 21 setting one. **Copies** the attribute values, where `ItemInMemoryStore.Add` keeps the caller's items - so the caller may dispose what it built. The items `AttributesAsync` then decodes are read once and dropped, which the codec's copy makes unavoidable; see the type's remarks for why that is cheaper than decoding unpooled. |
| `const string RecordExtension`, `PartialExtension` | `.item` and `.writing`. |

A record is a list of fields and an **optional** payload, so an item that was listed and described
and never sent is a record with no payload at all - a state of its own in this stream, not a
half-finished one. Every attribute request decodes the stored bytes afresh, so the items handed back
are the caller's and may be disposed with the reply they go into.

No `Capture`/`Restore` pair, for the in-memory store's reason and because this is durable through an
implementation.

## The item

### `Item`

`sealed class Item`

| Member | Notes |
| --- | --- |
| `required string Id { get; init; }` | `ITEMID`, an `A` - stream 21's own vocabulary. |
| `string Type { get; init; }` | `ITEMTYPE`. Empty means unfiled; the reference gives no values. |
| `uint? Length { get; init; }` | `LENGTH`. What it counts is the store's statement, not E5's. `null` when no length was given or none could be read, and sent as a zero-length item. |

### `ItemPayload`

`sealed class ItemPayload`

The contents of an item, as **the encoded item that carried them**. A deliberate near-copy of
`DataSetPayload` rather than a shared type, so the two packages stay usable apart.

| Member | Notes |
| --- | --- |
| `ReadOnlyMemory<byte> Encoded { get; }` | The bytes, header and all. |
| `SecsFormat? Format { get; }` | What arrived, when it is known. |
| `int? Count { get; }` | How many values arrived. |
| `bool IsEmpty { get; }` | True when there are no bytes **or no values** - an encoded `L,0` is two bytes, so asking about bytes alone would call an empty item present. |
| `static ItemPayload From(SecsItem item)` | **Copies.** The item borrows pooled memory and is released with its message. |
| `static ItemPayload FromEncoded(ReadOnlyMemory<byte> encoded, SecsFormat? format = null, int? count = null)` | For a payload read back out of a store. |
| `SecsItem? Decode()` | A fresh item the caller owns and disposes. `null` when there are no bytes. |

### `ItemAttribute`

`sealed class ItemAttribute`

| Member | Notes |
| --- | --- |
| `required string Name { get; init; }` | `ATTRID`, an `A` - E39's item. |
| `required SecsItem Value { get; init; }` | `ATTRDATA`, an `L`. **A view into the reply** when it came from `AttributesAsync`, and **the caller's own item** when it was handed to a store. Nothing here disposes a value it did not decode; see *Whose item is it* in the README. |

### `ItemAttributeRequest`

`sealed class ItemAttributeRequest`

| Member | Notes |
| --- | --- |
| `required string ItemId { get; init; }` | Which item. |
| `IReadOnlyList<string> Attributes { get; init; }` | Which attributes. **Empty asks for all of them.** On the answering end it is empty only when the requester sent a zero-length list: a blank `ATTRID` arrives here as `""` rather than being dropped. |

### `ItemTransferRequest`

`sealed class ItemTransferRequest`

| Member | Notes |
| --- | --- |
| `required string ItemId { get; init; }` | Which item. |
| `required uint DataId { get; init; }` | The sender's correlation number. |
| `uint Length { get; init; }` | How large the sender says it is. A request that left it off reads as zero. |

## Codes

### `ItemTransferGrant`

`enum ItemTransferGrant : byte` - `GRANT`, quoted from a defined table.

| Member | Value | Notes |
| --- | --- | --- |
| `Accepted` | 0 | |
| `Busy` | 1 | |
| `NoSpace` | 2 | |
| `DuplicateOrInvalid` | 3 | Also what an unreadable S21F5 is refused with - the nearest the table comes to "that made no sense". |
| `Other` | 4 | Everything in the reserved range 4 to 63, logged. |

The same five names and numbers as `MaterialGrant` and `ControlProgramGrant`, and a test asserts
all three agree member for member. One item cannot mean two things in one repository.

### `ItemAcknowledgement`

`enum ItemAcknowledgement : byte` - `ACKC21`, `ABTACK` and `DELACK`, none of which is defined.

| Member | Value | Notes |
| --- | --- | --- |
| `Accepted` | 0 | Read off the family: 41 of the reference's 42 tabled `*ACK` items have 0 = accepted. |
| `Denied` | 1 | And so is everything above it, with the code logged. |

**Deliberately no `Other`**: with one named code, a third member would be inventing a distinction
between kinds of silence. An acknowledgement item carrying *no value* throws instead of reading as
a zero.

## Registration

Namespace `Microsoft.Extensions.DependencyInjection`.

| Member | Notes |
| --- | --- |
| `ISecsGemBuilder AddItemTransfer(this ISecsGemBuilder builder)` | Backed by `ItemInMemoryStore`. |
| `ISecsGemBuilder AddItemFileTransfer(this ISecsGemBuilder builder, string directory)` | Backed by `ItemFileStore`, which outlives the process. Either end may want it, both calling the same registration. |
| `ISecsGemBuilder AddItemTransfer<TStore>(this ISecsGemBuilder builder) where TStore : class, IItemStore` | Backed by a store of your own. |
| `ISecsGemBuilder AddItemTransfer(this ISecsGemBuilder builder, IItemStore store)` | Backed by a store you have already built - one with a capacity of its own, or one a peer has put items and attributes into. |

**One method, because there is one kind of end** - both ends of a link call it and both declare the
same eight primaries. The store goes in with `TryAdd`, so an `IItemStore` already in the container
wins; the end is resolved inside the handler rather than inside the factory, which is what lets the
cycle between the end, the connection and the router close.

## What is not here

- **S21F13/F14**, the transfer status. Its other two columns read - `BLKNUM` off `ITEMINDEX`,
  `LENGTH` outright - and `XFRSTAT` is what the row is for: a **status**, the one kind of undefined
  code with no family to read off, where a flag is a `BOOLEAN` fifteen times out of fifteen and an
  untabled `*ACK` reads zero off forty-one siblings.
- **S21F19/F20**, the transfer complete: `CHKSUM` and `XFRACK`, both undefined, and a checksum
  cannot be carried opaquely.
- A store that outlives the process.
