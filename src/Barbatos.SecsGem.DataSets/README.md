# Barbatos.SecsGem.DataSets

Data set transfer - SECS-II stream 13 - for **.NET 8, 9 and 10**: open for send or for read, send
whole or in blocks, get, close, the directory and the status request, with both code tables as enums
rather than bytes.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern, allocation-conscious SECS-II / HSMS-SS / GEM stack
> for .NET 8, 9 and 10.

> **Do not build on this package yet: it is being rewritten.** Its messages were read from a
> reference that turned out to be wrong about stream 13, and most of these function numbers mean
> something else in SECS-II: S13F3 opens a data set, S13F5 reads it by checkpoint and S13F7 closes
> it. Two ends built on this package understand each other and nothing else will. See [what the
> catalogue replaced](../Barbatos.SecsGem.Catalog/README.md#what-it-replaced).

## Install

```
dotnet add package Barbatos.SecsGem.DataSets
```

It depends on `Barbatos.SecsGem.Hsms` and **not** on `Barbatos.SecsGem.Gem`. Stream 13 is E5 and is
no part of E30: GEM asks for streams 1, 2, 5, 6, 7, 9 and 10 and never mentions a data set. A
machine that moves files to a host without implementing GEM can use this on its own, and one that
does both adds it beside `AddGemEquipment` on the same connection.

## Stream 13 runs one way

Six streams in this stack, four answers to the question of who begins:

| | who sends the primaries |
| --- | --- |
| Stream 3, material status | both ends |
| Stream 18, subsystem control | both ends - six at the equipment and two at the host |
| Stream 4, material handoff | either end - every row travels both ways |
| Stream 12, wafer mapping | the equipment |
| **Stream 13, data set transfer** | **the host, and only the host** |
| Stream 8, control program transfer | the host, and only the host |

All eight primaries are marked host to equipment in the catalogue and all eight replies the other
way. Nothing in stream 13 ever arrives at a host unasked: there is no report, no error message, and
**no primary that says a new data set exists**. So `DataSetHost.HandledMessages` is empty and
`AddDataSetHost` adds no route to the message table - the only registration in this repository that
does not. A host finds out what is there by asking.

The other consequence is quieter: `DataSetEquipment` takes **no connection**. It has no primary to
send, so there is no cycle between the end, the connection and the router for the DI registration
to break.

| | |
| --- | --- |
| S13F1 / F2 | host offers a data set and its length, equipment grants or refuses |
| S13F3 / F4 | host sends it, equipment acknowledges |
| S13F5 / F6 | host asks to read one, equipment grants and says how long it is |
| S13F7 / F8 | host fetches it, equipment hands it over |
| S13F9 / F10 | host sends it a block at a time, equipment acknowledges each |
| S13F11 / F12 | host asks what there is, equipment lists it |
| S13F13 / F14 | host closes, equipment acknowledges |
| S13F15 / F16 | host asks whether one is there and how big, equipment says |

## The host

```csharp
services
    .AddSecsGem(configure: link =>
    {
        link.DeviceId = 0;
        link.Mode = HsmsConnectionMode.Active;
    })
    .UseTcpTransport("192.168.0.30", 5000)
    .AddDataSetHost();
```

Ask before committing, which is what the status request is for:

```csharp
var host = provider.GetRequiredService<DataSetHost>();

var status = await host.StatusAsync(dataSetId: 41, cancellationToken);

if (!status.Exists)
{
    // The one transaction in stream 13 that can say "I have not got that" in so many words.
    return;
}

var opening = await host.OpenAsync(41, DataSetOpenMode.Request, cancellationToken: cancellationToken);

if (opening.IsGranted)
{
    var payload = await host.GetAsync(41, cancellationToken);   // null when there is none
    await host.CloseAsync(41, cancellationToken);
}
```

Sending is the same shape in reverse, and the length goes in the open rather than with the data:

```csharp
using var contents = SecsItem.L(
    SecsItem.A("recipe-7"),
    SecsItem.B(File.ReadAllBytes("recipe-7.bin")));

var opening = await host.OpenAsync(41, DataSetOpenMode.Send, length: 4096, cancellationToken);

if (opening.IsGranted)
{
    var acknowledgement = await host.SendAsync(41, contents, cancellationToken);
    await host.CloseAsync(41, cancellationToken);
}
```

`SendAsync` **takes** the item: it becomes part of the outgoing message and is released with it,
the contract `Barbatos.SecsGem.Objects` already states for an attribute value handed to this
library. To send the same data set twice, hand it a `DataSetPayload` instead - that overload
decodes a fresh item each time and leaves the payload alone.

## The equipment

```csharp
services
    .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
    .UseTcpTransport(listenPort: 5000)
    .AddDataSetEquipment();                 // or AddDataSetEquipment<MyStore>()
```

`IDataSetStore` is seven methods and they are the whole of what an equipment does in this stream:
`OpenAsync`, `SaveAsync`, `SaveBlockAsync`, `LoadAsync`, `ListAsync`, `CloseAsync`, `StatusAsync`.
`SaveBlockAsync` has a default that answers `NotAvailable`, so a store written before the blocked
send was served still compiles and says truthfully that it does not take one. Each is awaited
inside the transaction the host is waiting on, so none of them should be slow - writing a megabyte
to a database while a host holds its T3 open is how a transfer times out.

There is no event beside those methods. An application that cares about a data set needs the data
set, and a store method already has it, can refuse it, and is awaited before the acknowledgement
goes back - none of which an event raised beside the transaction could do.

## A data set has no format, so this library never gives it one

This is the thing to understand about the package, and it comes out of the provenance rather than
out of taste.

The catalogue marks four of stream 13's sixteen rows as definitions and twelve as a representative
subset, which is the firmest showing of any stream nothing in this repository had implemented. Of
the seven item names the stream uses, five have dictionary entries and they cover every field this
package writes except two:

```
DSID     U4   defined
DATAID   U4   defined - and already served as a U4 by three other packages here
LENGTH   U4   defined
GRANT6   B[1] defined, three codes and a reserved range
ACKC13   B[1] defined, four codes and no reserved range
BLKNUM   U4   defined nowhere - read as stream 21's ITEM family reads a block number
DSDATA   --   defined nowhere
```

`DSDATA` is the payload, and nothing in the reference says what shape it is. The catalogue *does*
define payloads when it has them - `PPBODY` is a `B`, `ATTRDATA` is an `L` - so this is a gap in
the row rather than a habit of the source. But a payload needs no definition to be carried
honestly: carry the item that arrived, untouched. A list, a block of bytes, a string, a nested
structure - all of them cross unaltered, and this library has no opinion about which one a data set
is.

So a data set travels as a **`DataSetPayload`**: the item *as encoded*, format header and length
header and payload, exactly the bytes that crossed the wire. `Decode()` turns them back into a
`SecsItem` whenever anybody wants to look.

```csharp
var payload = await host.GetAsync(41, cancellationToken);

using var item = payload?.Decode();      // the caller's to dispose

if (item?.Format == SecsFormat.List)
{
    // whatever the machine at the other end decided a data set is
}
```

### Why a copy, and not the item that arrived

A `SecsItem` decoded off the wire borrows pooled memory and is released when its message is
disposed, and there is no clone on it. A store that kept the item would be holding a buffer the
next message is about to write into. The spool in `Barbatos.SecsGem.Gem` met this first and
answered it the same way - `GemSpooledMessage.Body` is the encoded item tree for exactly this
reason - and `Barbatos.SecsGem.Objects` makes the same copy to keep an attribute value past its
message.

Taking ownership costs one copy, which is the price of the item not being yours.
`DataSetPayload.FromEncoded` is the way in for a store that already owns its bytes and should not
pay it twice.

### It is not a process program body, and the same C# type for both is a trap

`Barbatos.SecsGem.Gem` hands a process program about as a `ReadOnlyMemory<byte>` because `PPBODY`
**is** defined, as a `B` - so there those bytes are the recipe. Here they are an item tree, header
and all. Code that assumed stream 7's meaning would find two spare bytes in front of its data and a
format byte it never wrote. Hence a named type rather than a bare `ReadOnlyMemory<byte>`.

### And it is why `LENGTH` is not checked against a whole send

S13F1 declares how long the data set is so the equipment can refuse for space before the bytes are
on the wire, and that part works: the number is handed to the store, which is the only thing that
knows whether it has room.

What a whole send does not do is compare it with what then arrives. `ACKC13` has no length error
code to report a mismatch with - stream 7 checks the equivalent because `ACKC7` has one - and a
data set sent in one message is complete whatever its count, so a store that refused one for its
length would be refusing a data set it has in full. A store with its own definition of length
refuses a mismatch with `DataSetAcknowledgement.InvalidData`; the shipped ones do not.

**A blocked send is where `LENGTH` does work**, because there it is the only thing that marks the
last block - see below. What it counts there is **values**: the elements of a list, the characters
of text, the numbers of anything numeric. That is the reading `Barbatos.SecsGem.ItemTransfer` gives
the same item and says so, and it agrees with every other stream here that reads it, a byte of a
`B` being one of its values.

### An empty payload is how "I have not got it" arrives

S13F8 carries a `DSID`, a `DATAID` and a `DSDATA` and **no acknowledgement code at all**, so an
empty `DSDATA` is the only way an equipment can say it does not have the data set asked for.
`GetAsync` returns `null` for one.

The trap in implementing that: an encoded empty item is **not zero bytes**. A zero-length list
still has a format byte and a length byte in front of it, so it encodes to two.
`DataSetPayload.IsEmpty` asks about the values, not the bytes - and the first version of this
package got it the other way round, which a test caught on the first run.

## `GRANT6` has no word for "no such data set"

Its three codes are permission granted, busy, and not interested or no space. So an equipment asked
to open a data set it has never heard of can only answer `NoSpace`, in the table's second reading
of it - and a refusal to a `DataSetOpenMode.Request` tells a host nothing about which of the two
happened.

That is why **S13F15 is the transaction to send first**. Of stream 13's eight replies it is the
only one carrying a length and an acknowledgement together, and `ACKC13` *does* have a word for a
data set that is not there.

The two tables differ in one more way worth knowing, because it changes what `Other` means:

- `GRANT6` declares **3 to 63** reserved and equipment-specific, so `DataSetGrant.Other` is that
  range, quoted.
- `ACKC13` lists four codes and **stops**. `DataSetAcknowledgement.Other` is therefore this library
  covering for a table rather than quoting one. It is not evidence that 4 cannot arrive: of the 88
  code tables in `Barbatos.SecsGem.Catalog`, 53 declare no range either, so silence is this
  source's habit. The item is a `B[1]`, and 252 of its 256 values are unnamed.

Either way a code outside the table never reads as the zero of its enum, which for `GRANT6` would
turn somebody else's refusal into permission to send.

**`GRANT6` is now served from two packages.** `Barbatos.SecsGem.Gem` reads it for S6F6, the
multi-block inquire, and its `GemMultiBlockGrant` has these four members under these four names -
`Ok`, `Busy`, `NoSpace`, `Other`. The repository's rule for an item two packages read is that each
side is asserted against the reference's own table rather than against the other enum, which is
what keeps the agreement standing if a third ever serves it; the member *names* are the one half a
table cannot settle, so a test on each side pins those directly.

And it is still not `GRANT`, which four packages here read: four named codes and a range from 4,
against this item's three and a range from 3. One code's difference, and an enum copied from the
wrong one puts its catch-all a code too high.

## The sequence is documented and not enforced

E5 names the steps - open, then send or get, then close - and gives stream 13 **no state model**.
So neither end here polices an order nothing in the reference defines: that is the choice
`Barbatos.SecsGem.Material` makes about streams 3 and 4, and the opposite of the one
`Barbatos.SecsGem.Carriers` makes about E87, and the difference is always what there is to check
against. E87 defines state machines; stream 13 is sixteen message rows.

What makes that liveable here, and did not in stream 4, is that `ACKC13` has a word for the
refusal. A store that wants the sequence kept answers `InvalidDataSet` for a data set nothing
opened - which is what `GemProcessProgramAcknowledgement.PermissionNotGranted` is for in stream 7,
and what `DataSetInMemoryStore` does:

- `SaveAsync` refuses a data set that was not opened for send, with `InvalidDataSet`.
- `LoadAsync` hands back nothing for one that was not opened for read.
- An open for read of a data set that was **declared and never sent** is refused with `NoSpace`: a
  length with nothing behind it is not a data set, which S13F16 already said. The in-memory store
  granted it until the blocked send's chapter wrote the same rules for both stores and compared
  them - the file store had refused it all along.
- A **close is not a delete**. Stream 13 has no message that removes a data set, so one that
  deleted would be this library inventing one.
- The length it reports is **the length it was given** - the `LENGTH` the open declared, or
  whatever `Add` was passed. Never computed from the payload, because the encoded size of an item
  is this library's measure of a thing the dictionary never defined.

A store that does not care about any of this simply does not do it. The decision sits in the store
and not in `DataSetEquipment` on purpose.

## A body that cannot be read is refused, not dropped - where there is somewhere to refuse

The differences here are E5's, not this package's:

- **S13F4 and S13F14** carry an `ACKC13`, so an unreadable send or close is answered in the
  transaction the host is already waiting on - `InvalidData` and `InvalidDataSet`.
- **S13F2 and S13F6** carry a `GRANT6`, whose only final refusal is `NoSpace`. Not `Busy`, which
  would invite a retry of a message that will break again.
- **S13F8 and S13F16** carry no code at all, so an unreadable request is answered with a
  zero-length body. The reply cannot name a data set whose identifier this end failed to read, and
  naming data set zero would answer a question nobody asked.

Reading is more generous than writing, as everywhere in this stack. Each body is written one way
and read in every shape a machine might plausibly send it in: a grant with or without a length
beside it, an open that declared no length, a directory as a list of items or as one numeric item
carrying every identifier at once. One place is deliberately **not** generous - a send body of two
items is refused rather than guessed at, because the second of two could be the correlation number
or it could be the data, and `DSDATA` has no format to tell them apart by.

**And a number is read as itself or not at all**, which is the other place the generosity stops.
Every number in this stream - a `DSID`, a `DATAID`, a `LENGTH`, a `BLKNUM` - is a `U4`, and one no
`U4` holds used to be clamped onto 4294967295, so data set 4294967296 was opened, stored and
answered as data set 4294967295. The rule that did it said refusing would hide which data set the
sender's bug was about; the clamp named another instead. A clamp keeps order and loses identity, and
each of these numbers is matched rather than ordered, so one that wide is an unreadable body now and
is refused as above. So is a `LENGTH` or a `DATAID` that is there and is not a number, where it used
to read as nought: only a body that leaves one off reads as zero.

**A directory of n is n, or no answer.** `ListAsync` throws `SecsException` for an entry with no
identifier in it - not a number, or one no `U4` holds - where it used to leave the entry out and log
how many. What a host does with a directory is compare it with its own, so a data set missing from
it is one the machine does not have, and nobody said that. An empty reply is still a machine with
none.

**The length beside a grant is reported, so it is nullable.** This end hands S13F6's `LENGTH` to the
caller and neither matches nor orders by it, so an unreadable one costs the figure and not the open:
`DataSetOpening.Length` is `null` where the field is empty, is not a number or is past any `U4`, and
on every S13F2, which has no such field. It used to be a `uint` that read as nought there - a data
set with nothing in it, which is a figure S13F6 may really carry.

## `DATAID`, and the one inference

The dictionary gives `DATAID` a format and no description, so two readings are open: a number the
host invents to match a reply to its request, or a name for one piece of data inside the set.

The rows settle it. Stream 13 has a **separate item for which piece** - `BLKNUM`, in the blocked
send - so `DATAID` is not that. And every one of the thirty-two messages in
the catalogue that names `DATAID` is a report, a request or a multi-block inquire, which is where a
correlation number belongs; three packages in this repository already serve it that way, all three
as a `U4`, agreeing with the dictionary.

So `DataSetHost` generates it, one per send, get or blocked run, and it is a parameter only of
`SendBlockAsync`, whose caller is the one who knows which run a block belongs to. S13F8 is checked for
echoing back the identifiers it was asked with - the rule `Barbatos.SecsGem.Objects` keeps on
S2F64, and the only correlation stream 13 offers. Another `DSID` throws `SecsException`: the payload
comes back alone, and a host would have filed one data set's contents under another's identifier.
Another `DATAID` is logged and the data returned, because the number is this end's own and names
nothing the caller asked about.

## A data set too large for one message

```csharp
var payload = DataSetPayload.From(contents);          // a copy; the item stays yours

var (grant, acknowledgement) = await host.SendInBlocksAsync(41, payload, cancellationToken: cancellationToken);

if (grant == DataSetGrant.Ok && acknowledgement == DataSetAcknowledgement.Accepted)
{
    await host.CloseAsync(41, cancellationToken);
}
```

`SendInBlocksAsync` opens the data set with its **value count** as the length, cuts it into blocks
of at most 64 KiB of values - never splitting a value, so a list is cut between its elements - and
sends them as S13F9s under one `DATAID`, numbered from `DataSetBlock.FirstNumber`, stopping at the
first refusal. `SendBlockAsync` sends one block, for a host that cuts its own.

**What a block is had to be read, because `DSDATA` has no format.** Two blocks of one could be the
bytes of one encoding cut in two, two items that join into a list, or two items of the whole's
format each carrying a run of its values. The stream's own whole send settles it. `DSDATA` is one
item at S13F3 - this package has carried it as the encoded item that arrived since the stream went
in - and one name does not mean two things in one stream, so a block is an item too, which retires
the bytes. And a block is a piece of a whole, so **one block must be the whole**, which retires the
list: a data set sent in a single block would come back as a list of one. What is left is a run of
the whole's values in the whole's format, and it is what both blocked sends this repository already
serves are at the one format their streams fix - S8F7's `CPBODY` and S21F11's block are runs of a
`B`'s bytes.

| a block of | carries | the blocks join into |
| --- | --- | --- |
| a list | a run of its elements, whole | one list |
| text or a number array | a run of its values | one item of that format |
| a `B` | a run of its bytes | one `B` - S8F7 and S21F11 exactly |

**The end is the open's `LENGTH`.** S13F9 carries no `BLKEND`, and of the reference's four block
messages the flag is named by exactly the two whose receiver was never told a length - S8F10 and
S21F11. S13F1 told this one, so the block that brings the values taken to the declared count is the
last, and the data set is stored with it as S13F3 would store it.

The shipped stores take blocks by one set of rules:

- The first block after an open for send begins the run: its number is the base, its format the
  format, its `DATAID` the run's.
- Every later block carries the next number, the same format and the same `DATAID`, and may not
  take the count past `LENGTH`.
- **A refused block changes nothing** - `InvalidDataSet` for a data set not open for send,
  `InvalidData` for any other. "Nothing happened" is the one meaning a host can always act on: send
  the right block, or open again.
- An S13F3 or a close in the middle of a run is refused with `InvalidData`, changing nothing: what
  has arrived is fewer values than were declared, and is not the data set.
- A granted open of either kind abandons the run - stream 13 has no abort, and an open begins a new
  transfer. A refused open changes nothing.
- Until the last block, nothing a host can ask sees the run: the directory, the status and a read
  all report what was there before.

The stores join blocks **at the level of the encoding** - the lengths summed into one new header,
the bodies end to end - and never decode one, so a run costs what its bytes cost. Its progress is
reported by `DataSetInMemoryStore.ReceivedCount` and `DataSetFileStore.ReceivedCountAsync`, for an
operator wondering why a close was refused; nothing on the wire reports it.

## A store that outlives the process

```csharp
services
    .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
    .UseTcpTransport(listenPort: 5000)
    .AddDataSetFileEquipment(Path.Combine(AppContext.BaseDirectory, "datasets"));
```

A data set is whatever the two ends agreed it is, which is exactly why it is worth writing down: the
machine cannot regenerate one and the host has no reason to think it needs sending twice.
`DataSetFileStore` keeps each one in a file - written through, committed with a rename, the
identifier and the length *inside* the record - and adopts whatever is in the directory when it is
constructed. The mechanism is shared source with the control program, recipe and item stores.

| | survives | why |
| --- | --- | --- |
| a data set with contents | yes | what a host sent |
| the length it reports | yes | written **with** the payload - see below |
| an open | **no** | a transaction in flight: `OpenCount` is zero on every open of the store |
| a declared length with no data | **no** | the same thing from the other side |
| a blocked send part way through | **no** | in flight like the open it belongs to; the record is written whole by the last block |

**The last row is the sharp one.** S13F1 is where a host says how long a data set will be, because
S13F3 does not carry a length - so between the open and the data there is a number and no data set.
`DataSetInMemoryStore` keeps that as an entry whose contents are null. This store keeps it in memory
only, and writes the length *with* the payload or not at all, because **a record whose length field
disagreed with its own payload would be a machine reporting S13F16 figures it cannot stand behind**.
An open for send that declares 900 over a data set holding 300 and then never sends still reports
300 after a restart.

Two differences from the in-memory store, both deliberate and **neither visible to a host**: `Count`
is what is on the disk, so an open with no data yet is not in it; and `CloseAsync` forgets the
declaration as well as the open, so a slot an open took comes back - where the in-memory store keeps
it for the life of the process with nothing behind it. Every rule a host can observe is the same in
both: what an open grants, what a save needs, what the directory lists, what the status reports.

`AddAsync` puts a data set in without a transaction, which is how an equipment offers one for a host
to fetch: stream 13 has no "I have a new data set" primary, so a host finds out with S13F11.

## Documentation

- Concepts and worked examples: this file.
- Member-by-member reference: [`API-REFERENCE.md`](API-REFERENCE.md).
- Repository overview: [Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

## Status

Version 0.1.0 - the public surface is still settling. See the roadmap in the
[repository README](https://github.com/Barbatos-Labs/Barbatos.SecsGem#roadmap).
