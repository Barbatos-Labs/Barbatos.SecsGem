# Barbatos.SecsGem.ControlPrograms

Control program transfer - SECS-II stream 8, **all of it** - for **.NET 8, 9 and 10**: the load
inquire and grant, the boot program send, a named control program sent a block at a time and
requested back whole or a block at a time, the directory, the transfer abort and the software
revision.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern, allocation-conscious SECS-II / HSMS-SS / GEM stack
> for .NET 8, 9 and 10.

> **Do not build on this package yet: it is being rewritten.** Its messages were read from a
> reference that turned out to be wrong about stream 8, and most of these function numbers mean
> something else in SECS-II: S8F1 to S8F4 are a boot program request and an executive program
> request, and there is no S8F5. Two ends built on this package understand each other and nothing
> else will. See [what the catalogue
> replaced](../Barbatos.SecsGem.Catalog/README.md#what-it-replaced).

## Install

```
dotnet add package Barbatos.SecsGem.ControlPrograms
```

It depends on `Barbatos.SecsGem.Hsms` and **not** on `Barbatos.SecsGem.Gem`. Stream 8 is E5 and no
part of E30 - GEM asks for streams 1, 2, 5, 6, 7, 9 and 10 - so a controller that takes firmware
over a SECS link without implementing GEM can use this on its own. A machine that does both adds it
beside `AddGemEquipment`, which answers stream 7: the design stream 8 borrows.

## Stream 8 is stream 7 for firmware, and that is where the undefined items come from

This is the whole of the chapter that produced the package, so it comes first.

Stream 8 has sixteen rows, four of which the reference documented and twelve of which are a
representative subset - and eight item names, **three defined and five not**. Three of the five are
`CPID`, `CPBODY` and `ACKC8`, which is to say the identifier, the program and the acknowledgement:
on the face of it, everything that matters. The other two are `BLKNUM` and `BLKEND`, the block
rows' number and end, and they are undefined in every stream that names them - see
[blocks](#a-program-a-block-at-a-time) for why that turned out not to matter. (This README said
"five defined and three not" until the block request was served: it had counted the items of the
rows it served and called them the stream's.)

What rescues it is that stream 8 is **stream 7's transfer design applied to a different kind of
program**:

| stream 8 | stream 7 |
| --- | --- |
| S8F1 `LENGTH` → S8F2 `GRANT` | S7F1 `PPID, LENGTH` → S7F2 `PPGNT` |
| S8F3 `CPBODY` → S8F4 `ACKC8` | S7F3 `PPID, PPBODY` → S7F4 `ACKC7` |
| S8F5 `CPID` → S8F6 `CPID, CPBODY` | S7F5 `PPID` → S7F6 `PPID, PPBODY` |
| S8F11 → S8F12 `CPID` | S7F19 → S7F20 `PPID` |
| S8F13 `CPID` → S8F14 `ACKC8` | S7F17 `PPID` → S7F18 `ACKC7` |
| S8F15 `CPID` → S8F16 `CPID, SOFTREV` | — |
| S8F9 `CPID, BLKNUM` → S8F10 `CPID, BLKNUM, BLKEND, CPBODY` | — (the block names read as S21F11 reads them) |
| S8F7 `CPID, BLKNUM, CPBODY` → S8F8 `ACKC8` | — (the end is S8F1's `LENGTH`) |

So `CPID` sits where `PPID` sits and `CPBODY` sits where `PPBODY` sits. **`PPID` is an `A[120]` and
`PPBODY` is a `B`**, and those are the formats this package writes. That is an inference, it is
named as one, and two tests pin it on the wire rather than through this package's own reader -
because a round trip through a tolerant reader cannot tell a `B` from an `A`, which is how the
first version of this suite let a negative control find nothing.

### Why that is a different answer from stream 13's

`Barbatos.SecsGem.DataSets` has the same problem and solves it differently: `DSDATA` is also an
undefined payload, and there a data set travels as the **encoded item** that carried it. The
difference is the template. Stream 13 is nobody's copy, so there was no slot to read a format off
and the honest move was to choose none. Here there is one.

The consequence is in the types, and it is the thing most easily got wrong by anybody moving
between the two packages:

```csharp
// stream 13: bytes that are an encoded SecsItem, header and all
DataSetPayload payload = await dataSetHost.GetAsync(41, token);
using var item = payload?.Decode();

// stream 8: bytes that are the program
ControlProgram? program = await controlProgramHost.RequestAsync("BOOT-A", token);
await File.WriteAllBytesAsync("boot.bin", program!.Body.ToArray(), token);
```

Same C# type, two different things, one package apart.

### And it is not `CPNAME`

Those two letters mean **control program** here and **command parameter** in S2F41 and S18F1. The
catalogue defines `CPNAME` and `CPVAL` while leaving `CPID` and `CPBODY` undefined. Unrelated items
that happen to share a prefix.

## The firm half of the stream is the half with no identifier

Worth noticing, because it is not a coincidence: **S8F1 to S8F4 are exactly the four rows the
reference documented, and they are exactly the rows that carry no `CPID`.**

- **S8F1 to S8F4** are the *boot* program. The inquire carries only a `LENGTH` and the send carries
  only a `CPBODY` - so the program being sent is **anonymous**, because a machine has one of it.
- **S8F5 to S8F16** name a `CPID`, and every one of them is a representative subset.

The practical shape of that: **you cannot name what you send whole, and you must name what you ask
for.** `IControlProgramStore.SaveAsync` therefore takes bytes and no identifier, and
`ControlProgramInMemoryStore` holds the result under the empty identifier - which is that class's
choice, not E5's, and is why the boot program is **not** in the directory. S8F12 lists what a host
can ask for by name, and a nameless program is not one of those. The one row that names what a host
sends is the blocked one, S8F7 - [below](#and-a-program-sent-a-block-at-a-time).

## Stream 8 runs one way

All eight primaries are the host's and all eight replies the equipment's. Nothing in this stream
ever arrives at a host unasked - no report, and no message saying a machine's firmware changed. So
`ControlProgramHost.HandledMessages` is empty and `AddControlProgramHost` adds no route;
`Barbatos.SecsGem.DataSets` is the other package here that can say that, those two being the
one-way streams. `ControlProgramEquipment` accordingly takes **no connection**.

## The host

```csharp
services
    .AddSecsGem(configure: link =>
    {
        link.DeviceId = 0;
        link.Mode = HsmsConnectionMode.Active;
    })
    .UseTcpTransport("192.168.0.30", 5000)
    .AddControlProgramHost();
```

Sending is two transactions, and this package keeps them two:

```csharp
var host = provider.GetRequiredService<ControlProgramHost>();
var firmware = await File.ReadAllBytesAsync("boot-1.4.2.bin", token);

var grant = await host.InquireAsync((uint)firmware.Length, token);

if (grant == ControlProgramGrant.Accepted)
{
    var acknowledgement = await host.SendAsync(firmware, token);
}
```

`InquireAsync` and `SendAsync` are separate because a host that wants to see the grant before
committing megabytes is the entire reason the inquire exists, and a method that did both would
throw the grant away. `SendProgramAsync` is there for a caller who has the whole program in hand
and nothing to decide in between - it returns the grant and, when there was one to get, the
acknowledgement:

```csharp
var (grant, acknowledgement) = await host.SendProgramAsync(firmware, token);

// acknowledgement is null when the inquire was refused: there was no S8F3, so there is no ACKC8.
```

A **named** program goes a block at a time, against the same grant:

```csharp
var (grant, acknowledgement) = await host.SendProgramInBlocksAsync(
    "BOOT-A", firmware, blockSize: 16 * 1024, token);
```

Fetching is one:

```csharp
foreach (var id in await host.ListAsync(token))
{
    Console.WriteLine($"{id} is at {await host.RevisionAsync(id, token)}");
}

var program = await host.RequestAsync("BOOT-A", token);   // null when the machine has none
await host.AbortAsync("BOOT-A", token);
```

**Ask the revision first** when all you need is whether a program is there. S8F16 carries a
`SOFTREV` that is either present or not, where S8F6 carries no acknowledgement code at all - so a
request for a program the machine does not have looks exactly like a successful one with an empty
body.

## A program a block at a time

S8F5 hands a program back in one message, which is one array at each end however large the
firmware is. S8F9 asks for **one block** of a named program, and S8F10 carries it with the flag
that says whether it was the last:

```csharp
using var assembled = new MemoryStream();

for (var number = ControlProgramBlock.FirstNumber; ; number++)
{
    var block = await host.RequestBlockAsync("BOOT-A", number, token)
        ?? throw new InvalidOperationException($"the machine has no block {number} of BOOT-A");

    if (block.Number != number || block.ControlProgramId != "BOOT-A")
    {
        throw new InvalidOperationException($"asked for block {number} and was sent {block}");
    }

    assembled.Write(block.Body.Span);

    if (block.IsLast)
    {
        break;
    }
}
```

**Every field of the row reads, and the two block names are read where another stream already
reads them.** `BLKNUM` and `BLKEND` have no dictionary entry anywhere, and for nine chapters that
kept the row out on the ground that stream 8 has no block vocabulary of its own - which is true, and
is a sentence about a stream where the gap is an **item**. `BLKNUM` is one item that streams 8, 13
and 21 name, and `Barbatos.SecsGem.ItemTransfer` already serves S21F11 with it as a `U4`, read off
stream 21's own `ITEMINDEX`, beside `BLKEND` as a `BOOLEAN`, read off the reference's fifteen
flags. One item does not mean two things in one repository - the same rule that has `GRANT`
asserted to agree across three packages - so this package writes them the same way.

**What the reference never says is where counting starts**, and S21F11 never needed it: a receiver
that appends needs only the order. Here the host *names* a block and the machine must find it, so
the base matters, and the shipped stores count from **one**
(`ControlProgramBlock.FirstNumber`) because it is the base whose mismatch is loud. A host that
counts from nought asks for block nought and is told there is none. Were the machine counting from
nought, a host that counts from one would never ask for block nought, and would assemble a program
without its first block and no message to say so. A host that does not know a machine's base can
ask for block nought first: a machine that counts from one says it has none, and nothing is lost by
asking. It is the base of the one sequence number this library already writes for a host to read,
too - a trace's first sample goes out as `SMPLN` 1.

- **The block size is the machine's own and never travels.** `BlockSize` on either store, 64 KiB by
  default and at most - the largest power of two that keeps a block off the large object heap. A
  host never needs it, because every reply carries its own bytes, and `IsLast` says when to stop.
- **A zero-length reply says no**, the shape every reply here with no acknowledgement item says no
  with: no such program, a number below the first block or past the last, or a request this end
  could not read. An **empty program** has one block, empty and the last, so the two are told
  apart.
- **The boot program has no blocks a host can ask for**, for the reason it cannot be asked for at
  S8F5: an empty `CPID` names nothing.
- **Check the echo.** S8F10 repeats the identifier and the number, which is the only correlation
  the row has; `RequestBlockAsync` logs a mismatch and returns the block as it arrived, the rule
  S8F6 keeps, so the caller assembling a program decides that a block it did not ask for is not the
  next one.
- **The file store reads only the block.** Its index keeps each program's length beside its
  revision, so the block is chosen before the file is opened and the record is walked with
  positioned reads to the one slice - where reading the whole record per block, as S8F5 does, would
  read a four-megabyte program sixty-four times to send it once. A record whose length disagrees
  with the index is refused and logged.

`IControlProgramStore.LoadBlockAsync` is one of the two block methods and is **defaulted** to "no
such block", which is true of a store that cuts none - so a store written before it still compiles
and still answers S8F5.

### And a program sent a block at a time

S8F7 is the other direction - `CPID, BLKNUM, CPBODY`, answered by an `ACKC8` - and it is the one row
of the stream that names a program a host *sends*:

```csharp
var grant = await host.InquireAsync((uint)firmware.Length, token);          // the whole length

if (grant == ControlProgramGrant.Accepted)
{
    var number = ControlProgramBlock.FirstNumber;

    for (var offset = 0; offset < firmware.Length; offset += 16 * 1024, number++)
    {
        var block = firmware.AsMemory(offset, Math.Min(16 * 1024, firmware.Length - offset));

        var acknowledgement = await host.SendBlockAsync("BOOT-A", number, block, token);

        if (acknowledgement != ControlProgramAcknowledgement.Accepted)
        {
            await host.AbortAsync("BOOT-A", token);
            break;
        }
    }
}
```

**It carries no `BLKEND`, and it needs none - the grant's `LENGTH` is its end.** That was the reason
it stayed out a chapter longer than the request: "nothing in it tells a receiver the last block has
arrived". True of the row, not of the transfer, and the reference is exact about which rows carry
the flag. Four of its messages carry a block, and `BLKEND` is named by the two whose receiver was
never told a length and by neither of the two whose receiver was:

| block | opened by | a length first | `BLKEND` |
| --- | --- | --- | --- |
| S8F7 | S8F1 `LENGTH` | yes | no |
| S13F9 | S13F1 `DSID, LENGTH` | yes | no |
| S8F10 | S8F9 `CPID, BLKNUM` | no | yes |
| S21F11 | S21F9 `ITEMID, DATAID, BLKSIZE` | no | yes |

A declared length is an end given in advance. So a store takes blocks until what has arrived reaches
the length it granted, stores the program with that block, and refuses one that would carry the
total past it. And so the inquire is not only the boot program's: its row is the
"Boot/*Control* Program Load Inquire", and the grant is for the next transfer, whichever row brings
it.

- **Inquire with the whole program's length**, not a block's.
- **A refused block changes nothing.** `ACKC8` has one refusal and no reason, so the one meaning a
  host can always act on is "nothing happened": the grant and the blocks already taken stand, and
  the host sends the right block, aborts, or inquires again - a new grant begins a new transfer and
  drops what the old one had taken.
- **In order, and the first block sets the base** - S21F11's two rules, for its reason: a receiver
  that appends needs only the order, and no row carries an offset. Where counting starts mattered at
  S8F9 because there the host names a block the machine has to find; here the machine finds nothing.
  `SendProgramInBlocksAsync` counts from `ControlProgramBlock.FirstNumber` all the same, so a host
  numbers its blocks the way it asks for them back.
- **One program per grant.** The first block names it, and a block naming another while the run is
  open is a second transfer on one grant and is refused, as an S8F3 is.
- **The abort names the run.** S8F13 carries a `CPID`, and a blocked send is the one transfer in the
  stream that has one - S8F3 is anonymous and S8F9 holds nothing between requests. So an abort that
  names the program being sent drops the grant and what was taken; one that names another program is
  refused; and a grant no block has named yet is aborted under any name, as it always was.
- **A program sent this way has no revision.** S8F7 carries no `SOFTREV`, and the one a replaced
  program had described the bytes it replaced. `AddAsync` is the way a program with a revision
  gets in.
- **`Capacity` is checked at the first block**, the first moment a name is known.

`IControlProgramStore.SaveBlockAsync` is the eighth method and is **defaulted** to a refusal, which
is true of a store that takes no blocks - so a store written before it still compiles.

## The equipment

```csharp
services
    .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
    .UseTcpTransport(listenPort: 5000)
    .AddControlProgramEquipment();          // or AddControlProgramEquipment<MyStore>()
```

`IControlProgramStore` is eight methods, one per primary: `InquireAsync`, `SaveAsync`,
`SaveBlockAsync`, `LoadAsync`, `LoadBlockAsync`, `ListAsync`, `AbortAsync`, `RevisionAsync`. Each is
awaited inside the transaction the host is waiting on, so none should be slow - writing a megabyte
to flash while a host holds its T3 open is how a transfer times out. There is no event beside them:
an application that cares about a program needs the program, and a store method already has it, can
refuse it, and is awaited before the acknowledgement goes back.

A body read off the wire is **copied** before it reaches the store, because the item it arrived in
borrows pooled memory and is released with its message. That is the same trap stream 13 met; here
it costs a `byte[]` rather than a type, because the format is known.

## `LENGTH` can be checked here, and in stream 13 it could not

S8F1 declares how long the program is so the equipment can refuse for space before the bytes
arrive - and, unlike stream 13, this package can also compare it with what then **arrives**,
because `CPBODY` has a format and therefore a byte count. `ControlProgramInMemoryStore` does, and
refuses a mismatch. For a blocked send the same comparison is what finds the **end**: the block that
brings the count to the declared length is the last, and one that would pass it is refused.

That is the clearest single consequence of the two streams' different provenance.
`Barbatos.SecsGem.DataSets` documents the opposite: `LENGTH` goes to the store and is never
compared, because `DSDATA` has no format to measure and `ACKC13` has no length-error code anyway.

## What can be refused, and what cannot

- **S8F2** carries a `GRANT`, whose four codes are quoted - and from a row that is a definition.
  `GRANT` is named by seven messages across five streams and **S8F2 is the only one of the seven the
  reference documented**, so the table is anchored on this stream's own row. An unreadable inquire
  is refused `DuplicateOrInvalid`, the second half of whose meaning - "or not one this end
  recognises" - is the nearest the table comes to "that made no sense". Not `Busy`, which would
  invite a retry of a message that will break again, and not `NoSpace`, which would be a lie about
  the machine.
- **S8F4, S8F8 and S8F14** carry an `ACKC8`, whose single refusal carries **no reason**, because the
  item has no table to put one in.
- **S8F6, S8F10, S8F12 and S8F16** carry no code at all. A program, a block, a directory and a
  revision are data and nothing else, so an unreadable request is answered with an empty body: the
  reply cannot name a program whose identifier this end failed to read. A `CPID` of several numbers
  is one of those, where it used to be the program the first of them names. **At the host only that
  empty item is "no such program"**: a `CPBODY`, a `SOFTREV` or a `CPID` that is there, in a format
  this end does not read, throws `SecsException`. It used to come back `null`, which told a host to
  flash a machine that had the program, and a block nobody could read came back empty and left a
  hole in the program being assembled.

**A number is read as itself or not at all.** A length or a block number no `U4` holds is a body
this end cannot read, refused as above. Both used to be clamped onto 4294967295, under a rule every
E5 package here stated - that refusing would hide which program the sender's bug was about - and
the clamp named another instead: S8F9's block 4294967296 was answered with block 4294967295, and an
S8F1 length that wide granted an end S8F7's last block could never reach. A clamp keeps order and
loses identity, and both numbers here are matched: a block number names one block, and a length is
the end the last block is recognised by. At the host, an S8F10 whose number no `U4` holds is a reply
this end cannot read, and throws.

`Barbatos.SecsGem.Material` serves the same `GRANT` item for S3F16, and these five names and
numbers match `MaterialGrant` member for member. One item cannot mean two things in one repository,
so a test asserts it rather than leaving it to the eye.

## `ACKC8` has no table at all, so zero is read off its siblings

This is the one reading in the package that is quoted from nowhere. `ACKC8` has no dictionary entry
and therefore no code values - and three of the nine `ACKCn` items messages use are like that, the
three belonging to streams 2, 8 and 21.

What makes it a small inference rather than a guess is a family measurement: the catalogue defines
**eight** items named `ACKCn` - `ACKC3`, `ACKC5`, `ACKC6`, `ACKC7`, `ACKC7A`, `ACKC10`, `ACKC13`
and `ACKC15` - and **every one of them has 0 = accepted**. Eight for eight.

So zero is accepted, and that is as far as the evidence goes. Nothing names anything above it, so
every non-zero code is a refusal with no reason and the arriving code goes to the log, which is the
only place left for it. `ControlProgramAcknowledgement` has **two members and deliberately no
`Other`**: with one named code, a third member would be inventing a distinction between kinds of
silence.

## What is not here yet

- Nothing of stream 8 itself: all eight pairs are served. What follows is what the stream has no row
  for.
- A revision for a program a host sends. Neither S8F3 nor S8F7 carries a `SOFTREV`, so a program
  sent over the wire reports none at S8F16 until the machine's own software gives it one.
- Any message that deletes a control program. Stream 7 has S7F17 for a process program and stream 8
  has no equivalent, so an abort that threw one away would be this library inventing a message.

## A store that outlives the process

```csharp
services
    .AddSecsGem(configure: link => link.Mode = HsmsConnectionMode.Passive)
    .UseTcpTransport(listenPort: 5000)
    .AddControlProgramFileEquipment(Path.Combine(AppContext.BaseDirectory, "programs"));
```

Firmware is the thing in this stack it would hurt most to lose: a machine that came back from a
power cut with no boot program needs a host to send it again before it can run.
`ControlProgramFileStore` keeps each program in a file - written through, committed with a rename,
the identifier and the revision *inside* the record so `CPID` never becomes part of a path - and
adopts whatever is in the directory when it is constructed. The mechanism is shared source with the
recipe, data set and item stores, and the README of `Barbatos.SecsGem.Recipes` sets it out at
length.

| | survives | why |
| --- | --- | --- |
| the programs | yes | what a host sent |
| their revisions | yes | what the machine was told they are |
| the grant | **no** | an S8F1 answered and an S8F3 that never came is a transaction in flight |
| a blocked send half way through | **no** | the same transaction with some bytes in it: they are held in memory until the last block, and the record is written then |
| `Capacity`, `MaxLength`, `BlockSize` | no | this machine's configuration, not anything a host said |

**`AddAsync` is the only way a program with a revision gets in, and that is stream 8's doing rather
than this package's.** S8F3 sends a program with **no name** - the anonymous download held under
`BootProgramId` - and S8F7, the one row that names a program a host creates, carries no `SOFTREV`.
So where `RecipeInMemoryStore.Add` is a convenience, this is the only door for a program a host can
ask the revision of. (Until S8F7 was served it was the only door for a named program at all.)

**A program sent in blocks is written in one atomic record when its last block arrives**, the blocks
written one after another behind one length - never joined into one buffer first, so a program a
host cut small to keep each message off the large object heap is not put on it by its store. A disk
that refuses the write changes nothing: the run still waits for that last block, and the grant
stands.

And one consequence of the same gap, pinned by a test rather than left to be discovered: **the boot
program is write-only over the wire.** A host can send it and cannot ask for it back, because the
only name it has is this library's own convention for a slot and an empty `CPID` names nothing. The
machine has it either way, through `LoadAsync`.

That sentence was not quite true until the block request's chapter, and a negative control is what
said so. Text is read with its trailing padding trimmed - `CPID` sits in `PPID`'s slot, an `A[120]`
that a host writing fixed-width fields pads - so a `CPID` of **spaces** trimmed to the empty
identifier, and S8F5 handed the boot program to any host that sent one. The test above had pinned a
zero-length `CPID` and nothing else. **A name that trims to nothing is no name now**, in every row
that reads one - S8F5, S8F9, S8F13, S8F15 and the directory - and each answers it as the body it
could not read.

## Documentation

- Concepts and worked examples: this file.
- Member-by-member reference: [`API-REFERENCE.md`](API-REFERENCE.md).
- Repository overview: [Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

## Status

Version 0.1.0 - the public surface is still settling. See the roadmap in the
[repository README](https://github.com/Barbatos-Labs/Barbatos.SecsGem#roadmap).
