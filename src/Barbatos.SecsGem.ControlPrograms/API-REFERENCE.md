# Barbatos.SecsGem.ControlPrograms - API reference

Namespace `Barbatos.SecsGem.ControlPrograms`, except where noted. Concepts and worked examples live
in [`README.md`](README.md); this page is member-by-member.

- [The two ends](#the-two-ends)
  - [`ControlProgramHost`](#controlprogramhost)
  - [`ControlProgramEquipment`](#controlprogramequipment)
- [The store](#the-store)
  - [`IControlProgramStore`](#icontrolprogramstore)
  - [`ControlProgramInMemoryStore`](#controlprograminmemorystore)
  - [`ControlProgramFileStore`](#controlprogramfilestore)
- [The program](#the-program)
  - [`ControlProgram`](#controlprogram)
  - [`ControlProgramBlock`](#controlprogramblock)
- [Codes](#codes)
  - [`ControlProgramGrant`](#controlprogramgrant)
  - [`ControlProgramAcknowledgement`](#controlprogramacknowledgement)
- [Registration](#registration)
- [What is not here](#what-is-not-here)

## The two ends

Stream 8 runs one way: the host sends all eight primaries and the equipment sends all eight
replies.

### `ControlProgramHost`

`sealed class ControlProgramHost`

| Member | Notes |
| --- | --- |
| `ControlProgramHost(HsmsConnection connection, ILogger<ControlProgramHost>? logger = null)` | Throws `ArgumentNullException` for a null connection. |
| `static IReadOnlyList<(byte Stream, byte Function)> HandledMessages` | **Empty.** Nothing in stream 8 arrives at a host unasked; public so the claim can be asserted. |
| `ValueTask<ControlProgramGrant> InquireAsync(uint length, CancellationToken = default)` | S8F1. Names nothing: the grant is for the next transfer, the anonymous boot program by `SendAsync` or a named one by `SendBlockAsync`. For a blocked send the length is also the end, so declare the whole program's. `SecsException` when the reply carries no `GRANT`. |
| `ValueTask<ControlProgramAcknowledgement> SendAsync(ReadOnlyMemory<byte> body, CancellationToken = default)` | S8F3. Written as a `B`. **Plain bytes, not an encoded item.** |
| `ValueTask<(ControlProgramGrant Grant, ControlProgramAcknowledgement? Acknowledgement)> SendProgramAsync(ReadOnlyMemory<byte> body, CancellationToken = default)` | S8F1 then S8F3. The acknowledgement is `null` when the inquire was refused - there was no S8F3, so there is no `ACKC8`. |
| `ValueTask<ControlProgramAcknowledgement> SendBlockAsync(string controlProgramId, uint blockNumber, ReadOnlyMemory<byte> block, CancellationToken = default)` | S8F7. One block of a **named** program, against the outstanding grant: the machine stores the program with the block that brings what it has taken to the granted `LENGTH`, because S8F7 carries no `BLKEND`. A refusal changes nothing on this library's equipment - send the right block, abort, or inquire again. |
| `ValueTask<(ControlProgramGrant Grant, ControlProgramAcknowledgement? Acknowledgement)> SendProgramInBlocksAsync(string controlProgramId, ReadOnlyMemory<byte> body, int blockSize = ControlProgramBlock.MaximumSize, CancellationToken = default)` | S8F1 with `body.Length`, then S8F7 from `ControlProgramBlock.FirstNumber` until the program is sent or a block is refused. An empty program is one empty block. `ArgumentOutOfRangeException` for a block size below one or above `MaximumSize`. The acknowledgement is the last block's, `null` when the inquire was refused. |
| `ValueTask<ControlProgram?> RequestAsync(string controlProgramId, CancellationToken = default)` | S8F5. `null` when the machine has none, which S8F6 says with an empty `CPBODY` because it has no code to refuse with. `SecsException` for a `CPBODY` that is there and is neither bytes nor text. |
| `ValueTask<ControlProgramBlock?> RequestBlockAsync(string controlProgramId, uint blockNumber, CancellationToken = default)` | S8F9. `null` for a zero-length reply: no such program, or a number below the first block or past the last. `SecsException` when the reply is neither that nor a block, `BLKEND` included as a `BOOLEAN`, `BLKNUM` as a number a `U4` holds and `CPBODY` as bytes or text. Pass the number the machine counts from - this library's counts from `ControlProgramBlock.FirstNumber`. |
| `ValueTask<IReadOnlyList<string>> ListAsync(CancellationToken = default)` | S8F11. **Throws `SecsException`** for an entry that names no program - blank, a list, or a number of several values - because a directory without it says the machine does not hold that program. |
| `ValueTask<ControlProgramAcknowledgement> AbortAsync(string controlProgramId, CancellationToken = default)` | S8F13. Aborting is not deleting. The `CPID` names a blocked send's program - the one transfer that has a name - and a grant no block has named yet is aborted under any. |
| `ValueTask<string?> RevisionAsync(string controlProgramId, CancellationToken = default)` | S8F15. The one transaction stream 8 has that stream 7 does not, and the cheap way to find out whether a program is there: `null` for an empty `SOFTREV`. `SecsException` for one that is there and is neither text nor an unsigned number. |

A program or a block under a different `CPID` - or, at S8F10, a different `BLKNUM` - is **logged and
still returned**, because it comes back under the name it was sent with and the caller can compare
it. A revision comes back alone, so an S8F16 about another program throws `SecsException`. An empty
`CPID` is a machine that did not say and is logged. One that is there and is not a word is not
another name but none, and throws at all three.

### `ControlProgramEquipment`

`sealed class ControlProgramEquipment`

Takes **no connection**: it has no primary to send.

| Member | Notes |
| --- | --- |
| `ControlProgramEquipment(IControlProgramStore store, ILogger<ControlProgramEquipment>? logger = null)` | Throws `ArgumentNullException` for a null store. |
| `static IReadOnlyList<(byte Stream, byte Function)> HandledMessages` | S8F1, F3, F5, F7, F9, F11, F13 and F15 - **all eight** of stream 8's pairs. |
| `ValueTask HandleAsync(SecsTransaction transaction, CancellationToken = default)` | Answers one of the eight. The store is asked before the reply bit is looked at. S8F10 goes out with the block's own `CPID` and `BLKNUM`, so a store that answers another block is caught by the host's echo check. A `CPID` that is empty **or nothing but padding** is a body this end could not read, in every row that carries one - so the boot program, held under the empty identifier, cannot be fetched by a `CPID` of spaces. |

## The store

### `IControlProgramStore`

`interface IControlProgramStore`

| Member | Message |
| --- | --- |
| `ValueTask<ControlProgramGrant> InquireAsync(uint length, CancellationToken)` | S8F1 |
| `ValueTask<ControlProgramAcknowledgement> SaveAsync(ReadOnlyMemory<byte> body, CancellationToken)` | S8F3 - **no identifier**, because S8F3 carries none |
| `ValueTask<ControlProgramAcknowledgement> SaveBlockAsync(string controlProgramId, uint blockNumber, ReadOnlyMemory<byte> block, CancellationToken)` | S8F7 - **defaulted** to a refusal, true of a store that takes no blocks. The end is the granted `LENGTH`: the block that reaches it stores the program, one that would pass it is refused. The shipped stores take blocks in order with the first setting the base, refuse a second program on one grant and the empty `CPID`, and change nothing when they refuse |
| `ValueTask<ReadOnlyMemory<byte>?> LoadAsync(string controlProgramId, CancellationToken)` | S8F5 - `null` goes out as a zero-length `CPBODY` |
| `ValueTask<ControlProgramBlock?> LoadBlockAsync(string controlProgramId, uint blockNumber, CancellationToken)` | S8F9 - **defaulted** to `null`, which goes out as a zero-length list: "no such block", true of a store that cuts none. The store decides where counting starts and how long a block is |
| `ValueTask<IReadOnlyList<string>> ListAsync(CancellationToken)` | S8F11 |
| `ValueTask<ControlProgramAcknowledgement> AbortAsync(string controlProgramId, CancellationToken)` | S8F13 - the shipped stores abort a blocked send only when it names the run's program |
| `ValueTask<string?> RevisionAsync(string controlProgramId, CancellationToken)` | S8F15 - `null` goes out as an empty `SOFTREV` |

Four can refuse and four cannot: S8F2, S8F4, S8F8 and S8F14 carry a code, and S8F6, S8F10, S8F12
and S8F16 carry none.

### `ControlProgramInMemoryStore`

`sealed class ControlProgramInMemoryStore : IControlProgramStore`

| Member | Notes |
| --- | --- |
| `const string BootProgramId` | The empty string. S8F3 sends a program with no name and something has to be done with it; this class's choice, not E5's. |
| `int Capacity { get; set; }` | Default 16, counting the named programs only. |
| `int MaxLength { get; set; }` | Default 4 MiB; zero means no limit. Checked against the declared `LENGTH`. |
| `int Count { get; }` | Programs held, the boot program included. |
| `uint? GrantedLength { get; }` | What the last granted inquire declared, so `SaveAsync` can compare it with what arrives and `SaveBlockAsync` knows the last block. |
| `string? ReceivingProgramId { get; }` | The program a blocked send has begun to fill - its first block's `CPID` - or `null`. |
| `long ReceivedLength { get; }` | How many bytes that blocked send has taken; nought when there is none. |
| `ValueTask<ControlProgramAcknowledgement> SaveBlockAsync(string controlProgramId, uint blockNumber, ReadOnlyMemory<byte> block, CancellationToken)` | Holds the blocks as they came and joins them into one array with the last - the shape every program here is held in. The program has no revision. `Capacity` is checked at the first block. |
| `int BlockSize { get; set; }` | How long a block is, in bytes: default and maximum `ControlProgramBlock.MaximumSize`. `ArgumentOutOfRangeException` below one or above it. Never travels. |
| `ValueTask<ControlProgramBlock?> LoadBlockAsync(string controlProgramId, uint blockNumber, CancellationToken)` | Counts from `ControlProgramBlock.FirstNumber`. An empty program is one empty block, the last; the boot program has none a host can ask for. |
| `void Add(string controlProgramId, ReadOnlyMemory<byte> body, string revision = "")` | Puts a named program in without a transaction. |
| `ControlProgram? Find(string controlProgramId)` | What is held. |

It enforces inquire-before-send, **checks the declared length against the bytes that arrive** - the
thing stream 13 cannot do, and for a blocked send the thing that finds the last block - keeps what
is stored when a transfer is aborted, drops a blocked send's bytes when a new grant is given, and
leaves the boot program out of the directory because it has no name a host could ask with.

### `ControlProgramFileStore`

`sealed class ControlProgramFileStore : IControlProgramStore`

One file per program, written through and renamed into place, adopting whatever is in the directory
when it is constructed. The mechanism is `DurableRecordDirectory`, shared as source with the recipe,
data set and item stores. **One store per directory.**

| Member | Notes |
| --- | --- |
| `ControlProgramFileStore(string directory, ILogger<ControlProgramFileStore>? logger = null)` | Creates and scans the directory **here** rather than on first use, so a wrong path fails at start-up. `Capacity` is not enforced on what is adopted. |
| `string Directory { get; }` | Where the records live, as a full path. |
| `int Capacity { get; set; }`, `int MaxLength { get; set; }`, `int BlockSize { get; set; }` | As the in-memory store's, and **not durable**: this machine's configuration, not anything a host said. |
| `ValueTask<ControlProgramBlock?> LoadBlockAsync(string controlProgramId, uint blockNumber, CancellationToken)` | The same arithmetic as the in-memory store's, and **reads only the block off the disk**: the index keeps each program's length, so the slice is chosen before the file is opened. A record whose length disagrees with the index is refused and logged. |
| `int Count { get; }` | How many programs are held, the boot program included. |
| `uint? GrantedLength { get; }` | What the last inquire declared. **Null on every open** - a grant is a transaction in flight. |
| `string? ReceivingProgramId { get; }`, `long ReceivedLength { get; }` | As the in-memory store's, and **never on the disk**: a blocked send half way through is the same transaction with some bytes in it. |
| `ValueTask<ControlProgramAcknowledgement> SaveBlockAsync(string controlProgramId, uint blockNumber, ReadOnlyMemory<byte> block, CancellationToken)` | Writes nothing until the last block, then **one atomic record** with the blocks written one after another - never joined into one buffer. A write that throws changes nothing: the run still waits for that block. |
| `bool Has(string controlProgramId)` | Whether a program is held, where `ControlProgramInMemoryStore.Find` hands back the program: the body is in a file, so existence and bytes are two costs and two members. |
| `ValueTask AddAsync(string controlProgramId, ReadOnlyMemory<byte> body, string revision = "", CancellationToken cancellationToken = default)` | **The only way a program with a revision gets in**: S8F3 is anonymous, and S8F7 - the one row that creates a named program - carries no `SOFTREV`. Replaces one of the same name by rewriting its own record. |
| `const string RecordExtension`, `PartialExtension` | `.program` and `.writing`. |
| `const string BootProgramId` | Defined from `ControlProgramInMemoryStore.BootProgramId`, so a machine swapping one store for the other finds its boot program in the same place. |

No `Capture`/`Restore` pair, and for two reasons now: a control program is not state a machine
claims about itself, and this is durable through an implementation, so a snapshot would be a third
mechanism over two.

## The program

### `ControlProgram`

| Member | Item |
| --- | --- |
| `required string Id` | `CPID` - undefined, written `A`, read off `PPID`'s slot |
| `required ReadOnlyMemory<byte> Body` | `CPBODY` - undefined, written `B`, read off `PPBODY`'s slot |
| `bool IsEmpty` | How S8F6 says the machine has no such program |
| `override string ToString()` | `BOOT-A, 8 byte(s)`, or `the boot program, 8 byte(s)` |

**`Body` is the program, not an encoded item.** `Barbatos.SecsGem.DataSets` uses the same C# type
for the opposite thing, because its payload has no format to read off.

### `ControlProgramBlock`

`sealed class ControlProgramBlock` - one block of a named program, what S8F10 carries.

| Member | Item |
| --- | --- |
| `const uint FirstNumber` | 1 - the base the shipped stores count from, chosen because its mismatch is loud: a host counting from nought asks for block nought and is told there is none, where the other way round loses the first block silently |
| `const int MaximumSize` | 64 KiB - the largest block the shipped stores cut, the largest power of two off the large object heap |
| `required string ControlProgramId` | `CPID` |
| `required uint Number` | `BLKNUM` - undefined, written `U4`, as S21F11 writes it off `ITEMINDEX` |
| `required bool IsLast` | `BLKEND` - undefined, written `BOOLEAN`, as S21F11 writes it off the reference's fifteen flags |
| `required ReadOnlyMemory<byte> Body` | `CPBODY` - a slice of the program; empty only for the one block of an empty program |
| `override string ToString()` | `block 2 of BOOT-A, 3 byte(s), the last` |

## Codes

### `ControlProgramGrant`

`GRANT`, quoted - and from S8F2, the only one of the seven messages that name `GRANT` the reference
documented. Agrees with `MaterialGrant` member for member, which a test asserts.

| Member | Value |
| --- | --- |
| `Accepted` | 0 |
| `Busy` | 1 |
| `NoSpace` | 2 |
| `DuplicateOrInvalid` | 3 - and the nearest the table comes to "that made no sense" |
| `Other` | 4 - the table's own reserved range, 4 to 63 |

### `ControlProgramAcknowledgement`

`ACKC8`, which has **no dictionary entry and no table of values**.

| Member | Value |
| --- | --- |
| `Accepted` | 0 - read off eight defined `ACKCn` siblings, all of which have 0 = accepted |
| `Denied` | 1 - and every code above it, logged, because nothing names any of them |

**No `Other` member, deliberately.** With one named code, a third member would be inventing a
distinction between kinds of silence.

## Registration

Namespace `Microsoft.Extensions.DependencyInjection`.

| Member | Notes |
| --- | --- |
| `ISecsGemBuilder AddControlProgramEquipment(this ISecsGemBuilder)` | The equipment side with `ControlProgramInMemoryStore`. |
| `ISecsGemBuilder AddControlProgramFileEquipment(this ISecsGemBuilder, string directory)` | With `ControlProgramFileStore`, which outlives the process. The directory is a parameter because this package has no options type. |
| `ISecsGemBuilder AddControlProgramEquipment<TStore>(this ISecsGemBuilder)` | With a store of your own. `TryAdd`, so one already in the container wins. Declares all eight. |
| `ISecsGemBuilder AddControlProgramEquipment(this ISecsGemBuilder, IControlProgramStore store)` | With a store you have already built - one with limits of its own, or one a machine has loaded a named program into. |
| `ISecsGemBuilder AddControlProgramHost(this ISecsGemBuilder)` | Registers `ControlProgramHost` and **nothing else** - one of two registrations here that add no route, the other being `AddDataSetHost`. |

No deferred factory on the equipment side: it takes no connection, so there is no cycle to break.

## What is not here

- Nothing of stream 8: all eight pairs are served, the blocked send last - its end is the granted
  `LENGTH`, which is why it carries no `BLKEND`.
- A revision for a program a host sends. Neither S8F3 nor S8F7 carries a `SOFTREV`.
- Any message that deletes a control program. Stream 8 has none; stream 7 has S7F17 and stream 8 has
  no equivalent.
- A snapshot pair. `ControlProgramFileStore` is durable through an implementation, as every store
  here that keeps what a host sent is.
