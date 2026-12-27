# Barbatos.SecsGem.ItemTransfer

Item transfer - SECS-II **stream 21**, all twenty messages of it - for **.NET 8, 9 and 10**: files
of any type and size between a host and a machine, whole or in parts, either way.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern,
> allocation-conscious SECS-II / HSMS-SS / GEM stack for .NET 8, 9 and 10.

> **Check this against the other end before you use it.** The messages are those of the
> [catalogue](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Catalog/README.md), which is not SEMI E5. Two public sources
> print every body but those of S21F19 and S21F20, which one prints.
> [The last section](#what-the-messages-do-not-say) says what is in neither.

## Install

```
dotnet add package Barbatos.SecsGem.ItemTransfer
```

Depends on `Barbatos.SecsGem.Hsms` and **not on GEM**. No other package here answers stream 21, so
this one goes beside any of them.

## Ten questions, nine of them from either side

An **item** is some bytes with a type, an identifier and a version: a process program, a manual, a
data dictionary, a log. What the bytes are is up to the type, and this library does not look.

| Out | In | What | Method of `ItemTransferPeer` |
| --- | --- | --- | --- |
| S21F9 | S21F10 | which types of item there are | `ListTypesAsync` |
| S21F7 | S21F8 | which items of one type | `ListAsync` |
| S21F19 | S21F20 | what can be done with a type | `GetSupportAsync` |
| S21F1 | S21F2 | may this item be sent whole | `InquireAsync` |
| S21F3 | S21F4 | here is an item | `SendAsync` |
| S21F5 | S21F6 | give me an item | `RequestAsync` |
| S21F13 | S21F14 | may this item be sent in parts | `SendInPartsAsync` |
| S21F15 | S21F16 | give me an item in parts | `RequestInPartsAsync` |
| S21F17 | S21F18 | here is one part | both of the last two |
| S21F11 | S21F12 | delete items; **host only** | `DeleteAsync`, `DeleteAllAsync` |

Both ends are an `ItemTransferPeer` with a store of its own, and a role that says which one may
delete.

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddItemTransferHost(new ItemInMemoryStore(ItemType.Writable("LINE7:LOG")))
    .RunAsHostedService();
```

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddItemTransferEquipment(provider => new ItemFileStore(
        "/var/lib/etcher/items",
        [
            ItemType.Writable(ItemType.UnformattedProcessProgram),
            ItemType.ReadOnly(ItemType.GemDocumentation),
        ],
        provider.GetService<ILogger<ItemFileStore>>()))
    .RunAsHostedService();
```

## Whole or in parts

```csharp
var peer = provider.GetRequiredService<ItemTransferPeer>();

var program = new Item
{
    Type = ItemType.UnformattedProcessProgram,
    Id = "ETCH-7",
    Version = "2026122608300000",
    Content = ItemContent.From(bytes),
};

if ((await peer.InquireAsync(program.Description)).IsAccepted)
{
    var reply = await peer.SendAsync(program);
}

var answer = await peer.SendInPartsAsync(program);      // asks by itself
var fetched = await peer.RequestInPartsAsync(ItemType.GemDocumentation, "manual.pdf");
```

**Whole**, an item is one message, and `MaxMessageLength` of both ends has to have room for it. A
longer message closes the link, so ask first: this library answers `TooLarge` to an item its own
connection has no room for, and to a request for one. **In parts**, each part is a message of its
own, sent once the one before was answered, and only the size of the item counts. When in doubt,
send in parts.

`ItemTransferOptions` says how:

| Option | Default | |
| --- | --- | --- |
| `PartSize` | 65 536 | Bytes in each part but the last. That is also the most. |
| `MaximumRetries`, `RetryDelay` | 3, 1 s | For a part answered `TryAgain`. |
| `SendsMarkers` | `true` | See [below](#what-the-messages-do-not-say). |
| `PartTimeout` | 45 s | How long an item in parts may be quiet. |
| `MaximumArriving` | 8 | Items arriving at one time. One more is answered `Busy`. |

An item asked for in parts goes to who asked and not into this end's store. The parts are messages
from the other end, and a connection gives its handlers one message at a time, so **do not await
`RequestInPartsAsync` in a handler of the same connection**. The other methods may be.

`ItemContent` keeps bytes in chunks of 64 KB, so that a large item is never one large array.
`From`, `FromText` and `ReadFromAsync` make one; `Chunks`, `CopyTo`, `GetText` and `WriteToAsync`
read it.

## Answers

**A refusal is a result, not an exception.** Each has an `ItemAcknowledgement`, which is `ITEMACK`,
and an `Error` for a person to read.

| Code | Member | Answered here when |
| --- | --- | --- |
| 0 | `Accepted` | |
| 1 | `InvalidType` | the store has no such type |
| 2 | `InvalidId` | the identifier could not be read |
| 3 | `InvalidPart` | a part could not be read or came out of turn |
| 4 | `TooLarge` | it does not fit in a message, or in the store |
| 5 | `Busy` | too many are arriving, or that item is on its way |
| 6 | `AlreadyHere` | never: the same name replaces |
| 7 | `PermissionDenied` | the type is read-only, or nobody agreed to the part |
| 8 | `UnknownItem` | there is no such item |
| 9 | `InvalidContent` | the bytes are not as many as were promised |
| 10 | `InvalidVersion` | the version could not be read |
| 11 | `NoSpace` | never: a disk that refuses is `Unspecified` |
| 12 | `TooManyItems` | the store is full |
| 13 | `Unspecified` | it could not be done, or the message could not be read |
| 32 | `TryAgain` | never |

What throws `SecsException` is a reply that cannot be read, one about another item or type than was
asked for, and an item with more or fewer bytes than it says.

### Deleting

```csharp
var deletion = await peer.DeleteAsync(ItemType.UnformattedProcessProgram, ["ETCH-7", "ETCH-8"]);

foreach (var failure in deletion.Failures)
{
    // Only what was not deleted is in the answer.
    Console.WriteLine($"{failure.Id}: {failure.Acknowledgement}, {failure.Error}");
}

await peer.DeleteAllAsync(ItemType.UnformattedProcessProgram);
```

**On the wire an empty list deletes every item of the type.** `DeleteAsync` therefore throws for
one, and `DeleteAllAsync` is a method of its own. A machine that finds one identifier it cannot
read deletes nothing: without that one the list might have been empty.

## Stores

`IItemStore` is what an end has. A store is given the types it has a place for, and refuses the
others. A type is **writable** or **read-only**; the other end can list and fetch a read-only one,
and only its own application can put something there, with `Put` or `PutAsync`.

- **`ItemInMemoryStore`** keeps items until the process ends.
- **`ItemFileStore`** keeps each in a file of its own, written beside the old one and renamed over
  it, so that a power cut leaves one or the other. Only the descriptions are in memory. The name of
  a file is a number: an identifier is never part of a path. Files of another version of this
  package, and items whose type the store was not given, are left alone.

Both hold at most `MaximumItems` (1000) of at most `MaximumLength` bytes (128 MiB).

Your own store can check what it is given - whether a program is one the machine can run - and
refuse with any code. It is called for one message at a time, while the other end waits. One that
throws is answered `Unspecified` and logged.

## What the messages do not say

- **How an item in parts ends.** `ITEMINDEX` counts from 1. One source gives it two more values, 0
  for the end and 4 294 967 295 for giving up; the other does not have them. This package keeps
  the item when the last part is there, and then sends the 0 and counts the answer to it, because
  the other end may keep the item only then. **If the other end refuses the 0**, set
  `SendsMarkers = false`. Both are understood when they arrive, whatever the setting is.
- **What a version looks like.** One source says that it is usually the time of the last change, as
  `YYYYMMDDhhmmsscc`. It is any text here, and nothing is compared with it.
- **Whether a part is bytes or text.** `ITEMPART` may be either. Parts are sent as bytes, and text
  is taken as one byte for each character.
- **What a number is as an identifier.** `ITEMID` may be one. It is read as its digits and sent
  back as text.
- **Which types there are.** Three have names from SEMI, and `ItemType` has them. The rest are
  agreed between the two ends. Names are compared exactly, capitals included.
- **S21F19 and S21F20 are from 2022**, and an older machine answers S9F5.

## Documentation

- Concepts and worked examples: this file.
- Member-by-member reference: [`API-REFERENCE.md`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.ItemTransfer/API-REFERENCE.md).
- Repository overview: [Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

## Status

The public API may still change while the version is 0.x. What each version brings is in the
[changelog](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/CHANGELOG.md).
