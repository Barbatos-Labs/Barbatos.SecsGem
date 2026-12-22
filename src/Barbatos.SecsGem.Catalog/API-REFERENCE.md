# Barbatos.SecsGem.Catalog - API reference

Every public type and member. The [README](README.md) says what the package is for and where the
data came from.

## `SecsCatalog`

Static. Loaded from one embedded resource on first use.

| Member | |
| --- | --- |
| `IReadOnlyList<SecsStreamInfo> Streams` | Every stream, ordered by number. |
| `IReadOnlyList<SecsMessageInfo> Messages` | Every message, ordered by stream and function. |
| `IReadOnlyList<SecsDataItemInfo> DataItems` | Every data item, ordered by name. |
| `bool TryGetStream(byte stream, out SecsStreamInfo? info)` | Finds a stream. |
| `bool TryGetMessage(byte stream, byte function, out SecsMessageInfo? info)` | Finds a message. |
| `bool TryGetDataItem(string name, out SecsDataItemInfo? info)` | Finds an item. Case-sensitive. |
| `string? NameOf(byte stream, byte function)` | The standard name, or `null`. |
| `string Describe(byte stream, byte function)` | `S6F11 Event Report Send`, or `S6F11` when unknown. |

## `SecsCatalogExtensions`

| Member | |
| --- | --- |
| `string Describe(this SecsMessage message)` | One line with the W bit: `S6F11 W Event Report Send`. |
| `SecsMessageInfo? Catalogued(this SecsMessage message)` | The message's entry, or `null`. |

## `SecsStreamInfo`

| Member | |
| --- | --- |
| `byte Number` | The stream number. |
| `string Name` | For example `Data Collection`. |
| `IReadOnlyList<SecsMessageInfo> Messages` | Its messages, ordered by function. |
| `int ConfirmedCount` | How many of them a second source prints the same way. |

## `SecsMessageInfo`

| Member | |
| --- | --- |
| `byte Stream`, `byte Function` | Which message. |
| `string Name` | The standard name. |
| `SecsMessageDirection Direction` | Which way it travels. |
| `bool IsPrimary` | An odd function. |
| `byte? ReplyFunction` | The function that answers it, or that it answers. `null` when nothing does. |
| `SecsBodyStructure Body` | How the body is nested. |
| `IReadOnlyList<string> DataItems` | The item names in the body, each once, in order of appearance. |
| `bool IsConfirmed` | A second, independent source prints the same items in the same layers. |
| `string? FindMismatch(SecsMessage message)` | What is wrong with a message's body, or `null`. Throws `ArgumentException` for another stream or function. |

## `SecsBodyStructure`

A tree. Its text is the notation the README describes.

| Member | |
| --- | --- |
| `SecsBodyNodeKind Kind` | What this node stands for. |
| `string? ItemName` | The data item, when `Kind` is `Item`. |
| `IReadOnlyList<SecsBodyStructure> Children` | Positions, the repeated element, or the choices. |
| `int RequiredCount` | How many leading children a list has to carry. |
| `string? FindMismatch(SecsItem? body)` | What is wrong with a body and where, or `null` when it fits. |

## `SecsBodyNodeKind`

| Member | |
| --- | --- |
| `HeaderOnly` | No body. |
| `Item` | One data item. |
| `List` | A list of a fixed layout: one child per position. |
| `Repeat` | A list of any number of elements, all built like the single child. |
| `Choice` | One position with two permitted layouts. |
| `Open` | The layout is agreed outside the standard. |

## `SecsMessageDirection`

| Member | |
| --- | --- |
| `HostToEquipment` | The host sends it. |
| `EquipmentToHost` | The equipment sends it. |
| `Either` | Either end may. |

## `SecsDataItemInfo`

| Member | |
| --- | --- |
| `string Name` | For example `COMMACK`. |
| `IReadOnlyList<SecsFormat> Formats` | The formats the item may be carried in. |
| `IReadOnlyList<byte> Streams` | The streams whose messages carry it. |
| `IReadOnlyList<SecsDataItemCode> Codes` | Its standard values, or an empty list. |
| `bool IsCoded` | Whether there are any. |
| `bool AreCodesConfirmed` | Whether an independent source gives the same values. |
| `string? MeaningOf(string value)` | The meaning of a value. Exact match: `7` is not found in `7-63`. |

## `SecsDataItemCode`

| Member | |
| --- | --- |
| `string Value` | The value as text, sometimes a range such as `7-63`. |
| `string Meaning` | What it means. |
