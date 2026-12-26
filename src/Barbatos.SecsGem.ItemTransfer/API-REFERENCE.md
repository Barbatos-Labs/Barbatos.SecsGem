# Barbatos.SecsGem.ItemTransfer - API reference

Namespace `Barbatos.SecsGem.ItemTransfer`, except where noted. Concepts and worked examples live in
[`README.md`](README.md); this page is member-by-member.

- [`ItemTransferPeer`](#itemtransferpeer)
- [`ItemTransferOptions`](#itemtransferoptions)
- [`Item`, `ItemDescription` and `ItemContent`](#item-itemdescription-and-itemcontent)
- [`ItemType` and `ItemMessages`](#itemtype-and-itemmessages)
- [`ItemAcknowledgement`](#itemacknowledgement)
- [Answers](#answers)
- [`IItemStore`](#iitemstore)
- [`ItemInMemoryStore`](#iteminmemorystore)
- [`ItemFileStore`](#itemfilestore)
- [Registration](#registration)

## `ItemTransferPeer`

`sealed class ItemTransferPeer` - either end.

| Member | |
| --- | --- |
| `ItemTransferPeer(ItemTransferRole role, HsmsConnection connection, IItemStore store, ItemTransferOptions? options = null, TimeProvider? timeProvider = null, ILogger<ItemTransferPeer>? logger = null)` | |
| `ItemTransferRole Role` | `Host` or `Equipment`. |
| `static IReadOnlyList<(byte Stream, byte Function)> HandledMessages(ItemTransferRole role)` | S21F1, F3, F5, F7, F9, F13, F15, F17 and F19; for a machine F11 as well. |
| `ValueTask<ItemTypeListing> ListTypesAsync(CancellationToken cancellationToken = default)` | S21F9. |
| `ValueTask<ItemListing> ListAsync(string type, CancellationToken cancellationToken = default)` | S21F7. Throws when an entry cannot be read. |
| `ValueTask<IReadOnlyList<ItemTypeSupport>> GetSupportAsync(IReadOnlyList<string> types, CancellationToken cancellationToken = default)` | S21F19. No types is every type. |
| `ValueTask<ItemReply> InquireAsync(ItemDescription item, CancellationToken cancellationToken = default)` | S21F1. |
| `ValueTask<ItemReply> SendAsync(Item item, CancellationToken cancellationToken = default)` | S21F3. Throws `HsmsMessageTooLongException` when the item does not fit in a message of this connection. |
| `ValueTask<ItemData> RequestAsync(string type, string id, CancellationToken cancellationToken = default)` | S21F5. |
| `ValueTask<ItemReply> SendInPartsAsync(Item item, CancellationToken cancellationToken = default)` | S21F13, then S21F17 for each part. The answer is the first refusal, or what the last thing sent was answered with. Cancelling tells the other end. |
| `ValueTask<ItemData> RequestInPartsAsync(string type, string id, CancellationToken cancellationToken = default)` | S21F15, and then the other end sends. Throws `TimeoutException` when no part comes for `PartTimeout`, `InvalidOperationException` when this end is already waiting for that item, and `SecsException` when the parts are not what was promised or the other end gives up. Not to be awaited in a handler of the same connection. |
| `ValueTask<ItemDeletion> DeleteAsync(string type, IReadOnlyList<string> ids, CancellationToken cancellationToken = default)` | S21F11. Throws `ArgumentException` for no identifiers, and `InvalidOperationException` when this end is not the host. |
| `ValueTask<ItemDeletion> DeleteAllAsync(string type, CancellationToken cancellationToken = default)` | S21F11 with an empty list. |
| `ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)` | Answers one of `HandledMessages(Role)`. A body that cannot be read is logged and refused with the code of the field. A request with W=0 is carried out and not answered; one for an item is ignored. |

All that ask throw `SecsException` for a reply that cannot be read, or that names something else
than what was asked for. A refusal may leave the names out.

## `ItemTransferOptions`

`sealed class ItemTransferOptions`. Every setter throws `ArgumentOutOfRangeException` for a value
that makes no sense.

| Member | |
| --- | --- |
| `int PartSize` | 65 536, from 1 to that. |
| `bool SendsMarkers` | `true`: `ITEMINDEX` 0 follows the last part, and 4 294 967 295 says that the transfer was given up. |
| `int MaximumRetries` | 3, for one part. |
| `TimeSpan RetryDelay` | One second. |
| `TimeSpan PartTimeout` | 45 seconds. An item another end sends and stopped sending keeps its place at least this long, and until the place is needed. |
| `int MaximumArriving` | 8. |

## `Item`, `ItemDescription` and `ItemContent`

`Item` and `ItemDescription` are `sealed record`s.

| Member | |
| --- | --- |
| `Item`: `required string Type`, `required string Id`, `string Version`, `required ItemContent Content` | |
| `Item.Description` | The same without the content. |
| `ItemDescription`: `required string Type`, `required string Id`, `ulong Length`, `string Version` | |

`sealed class ItemContent` - bytes that do not change.

| Member | |
| --- | --- |
| `const int ChunkSize` | 65 536. |
| `static ItemContent Empty` | |
| `long Length` | |
| `IReadOnlyList<ReadOnlyMemory<byte>> Chunks` | The bytes in order. |
| `static ItemContent From(ReadOnlySpan<byte> bytes)` | Copies them. |
| `static ItemContent FromText(string text)` | UTF-8. |
| `static ValueTask<ItemContent> ReadFromAsync(Stream source, CancellationToken cancellationToken = default)` | To the end of the stream, which is left open. |
| `ValueTask WriteToAsync(Stream destination, CancellationToken cancellationToken = default)` | |
| `void CopyTo(Span<byte> destination)` | |
| `string GetText()` | UTF-8. |

## `ItemType` and `ItemMessages`

`sealed record ItemType`

| Member | |
| --- | --- |
| `required string Name`, `bool IsReadOnly` | |
| `static ItemType Writable(string name)`, `ReadOnly(string name)` | |
| `const string UnformattedProcessProgram` | `SEMI:UNFORMATTEDPROCESSPROGRAM` |
| `const string GemDocumentation` | `SEMI:GEMDOCUMENTATION` |
| `const string DataDictionary` | `SEMI:SEDD` |

`[Flags] enum ItemMessages : uint` is `ITEMTYPESUPPORT`: `Inquire` (1), `Send` (2), `Request` (4),
`List` (8), `ListTypes` (16), `Delete` (32), `InquireInParts` (64), `RequestInParts` (128) and
`SendPart` (256), for S21F1 to S21F17 in order. A bit with no name is kept.

## `ItemAcknowledgement`

`enum ItemAcknowledgement : byte` - `Accepted` 0, `InvalidType` 1, `InvalidId` 2, `InvalidPart` 3,
`TooLarge` 4, `Busy` 5, `AlreadyHere` 6, `PermissionDenied` 7, `UnknownItem` 8, `InvalidContent` 9,
`InvalidVersion` 10, `NoSpace` 11, `TooManyItems` 12, `Unspecified` 13, `TryAgain` 32. Any other
code that arrives is read as `Unspecified` and logged.

## Answers

Each is a `sealed record` with `ItemAcknowledgement Acknowledgement` and `bool IsAccepted`, and all
but `ItemDeletion` have `string Error`, of which at most 1024 characters are sent.

| Type | Members |
| --- | --- |
| `ItemReply` | `static Accepted`; `static Refused(ItemAcknowledgement acknowledgement, string error)` |
| `ItemData` | `Item? Item`, not `null` when `IsAccepted`; `static Found(Item item)`, `static Refused(ItemAcknowledgement acknowledgement, string error)` |
| `ItemListing` | `IReadOnlyList<ItemDescription> Items` |
| `ItemTypeListing` | `IReadOnlyList<string> Types` |
| `ItemTypeSupport` | `required string Type`, `ItemMessages Messages` |
| `ItemDeletion` | `IReadOnlyList<ItemFailure> Failures`; `static From(IReadOnlyList<ItemFailure> failures)`. Accepted only when there are no failures. |
| `ItemFailure` | `required string Id`, `required ItemAcknowledgement Acknowledgement`, `string Error`; no `IsAccepted` |

## `IItemStore`

What an end has.

| Member | |
| --- | --- |
| `ValueTask<IReadOnlyList<ItemType>> GetTypesAsync(CancellationToken cancellationToken)` | S21F9 and S21F19. Every type, whether or not there is an item of it. |
| `ValueTask<ItemListing> ListAsync(string type, CancellationToken cancellationToken)` | S21F7. |
| `ValueTask<ItemReply> InquireAsync(ItemDescription item, CancellationToken cancellationToken)` | S21F1 and S21F13. It promises nothing about later. |
| `ValueTask<ItemReply> SaveAsync(Item item, CancellationToken cancellationToken)` | S21F3, and the last part of an item in parts. A yes means it is kept. |
| `ValueTask<ItemData> GetAsync(string type, string id, CancellationToken cancellationToken)` | S21F5 and S21F15. |
| `ValueTask<ItemDeletion> DeleteAsync(string type, IReadOnlyList<string>? ids, CancellationToken cancellationToken)` | S21F11. **`null` is every item of the type; an empty list is none.** |

## `ItemInMemoryStore`

`sealed class ItemInMemoryStore : IItemStore`. Safe to use from several threads.

| Member | |
| --- | --- |
| `ItemInMemoryStore(params IEnumerable<ItemType> types)` | Throws `ArgumentException` for two of one name. |
| `ItemReply Put(Item item)` | Takes a read-only type as well. Replaces. |
| `int Count` | |
| `int MaximumItems`, `int MaximumLength` | 1000, and 128 MiB for each. Set when it is made. |

## `ItemFileStore`

`sealed class ItemFileStore : IItemStore, IDisposable`. Safe to use from several threads; one store
to a directory.

| Member | |
| --- | --- |
| `ItemFileStore(string directory, IEnumerable<ItemType> types, ILogger<ItemFileStore>? logger = null)` | Reads the descriptions of what is there. Throws `IOException` when the directory cannot be made or read. |
| `ValueTask<ItemReply> PutAsync(Item item, CancellationToken cancellationToken = default)` | Takes a read-only type as well. Replaces. |
| `string Directory` | |
| `int MaximumItems`, `int MaximumLength` | As above. |
| `const string RecordExtension` | `.item` |

A write the disk refuses throws `IOException` and leaves the store as it was.

## Registration

Namespace `Microsoft.Extensions.DependencyInjection`, class `ItemTransferServiceCollectionExtensions`.

| Method | |
| --- | --- |
| `AddItemTransferHost(this ISecsGemBuilder builder, IItemStore store, Action<ItemTransferOptions>? configure = null)` | The host's end over a store you made and dispose. |
| `AddItemTransferHost(this ISecsGemBuilder builder, Func<IServiceProvider, IItemStore> store, Action<ItemTransferOptions>? configure = null)` | The same over a store the container makes, and disposes. |
| `AddItemTransferEquipment(…)` | The machine's end, with the same two overloads. |

Each registers an `ItemTransferPeer` and declares what it answers, once however often it is called.
The store is added with `TryAdd`, so an `IItemStore` already in the container is the one used.
Adding both ends to one connection throws `InvalidOperationException`.
