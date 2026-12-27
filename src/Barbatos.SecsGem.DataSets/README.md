# Barbatos.SecsGem.DataSets

Data sets and tables - SECS-II **stream 13**, all sixteen messages of it - and the **large process
programs** of S7F37 to S7F44, for **.NET 8, 9 and 10**.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern,
> allocation-conscious SECS-II / HSMS-SS / GEM stack for .NET 8, 9 and 10.

> **Check this against the other end before you use it.** The messages are those of the
> [catalogue](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Catalog/README.md), which is not SEMI E5. Two public sources
> print every one of these bodies. [The last section](#what-the-messages-do-not-say) says what is in
> neither.

## Install

```
dotnet add package Barbatos.SecsGem.DataSets
```

Depends on `Barbatos.SecsGem.Hsms` and `Barbatos.SecsGem.Objects`, whose attributes and service
errors a table carries, and **not on GEM**. `Barbatos.SecsGem.Gem` does not answer S7F37 to S7F44,
so the two go side by side.

## The end that wants it reads it

A **data set** has a name and some bytes, which may be divided into records. One end opens it, reads
a block at a time and closes it, as with a file. No message is larger than a block, so the size of
the data set does not matter.

| Out | In | What | Method of `DataSetPeer` |
| --- | --- | --- | --- |
| S13F1 | S13F2 | I have a data set for you | `OfferAsync` |
| S13F3 | S13F4 | open one | `OpenAsync`, `ReceiveAsync` |
| S13F5 | S13F6 | read on | `DataSetReader.ReadAsync` |
| S13F7 | S13F8 | close it | `DataSetReader.CloseAsync`, or dispose it |
| S13F9 | S13F10 | close everything | `ResetAsync` |
| S7F37 | S7F38 | I have a process program for you | `OfferProgramAsync` |
| S7F39 | S7F40 | the same for a formatted one | `OfferProgramAsync` |
| S7F41 | S7F42 | have a process program ready for me | `RequestProgramAsync` |
| S7F43 | S7F44 | the same for a formatted one | `RequestProgramAsync` |

**Sending is an offer.** Nothing here pushes bytes at the other end: S13F1 says that there is a data
set of some name, and the other end, if it wants it, opens and reads it. Every message goes either
way, so both ends are the same type, with a store each.

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddDataSets(provider => new DataSetFileStore(
        "/var/lib/etcher/datasets",
        provider.GetService<ILogger<DataSetFileStore>>()))
    .RunAsHostedService();
```

## Reading

```csharp
var peer = provider.GetRequiredService<DataSetPeer>();

var log = await peer.ReceiveAsync("CHAMBER-LOG");

if (log.IsAccepted)
{
    for (var i = 0; i < log.DataSet.Content.RecordCount; i++)
    {
        Console.WriteLine(log.DataSet.Content.GetRecordText(i));
    }
}
```

`ReceiveAsync` does all of it and gives the data set to its caller, not to this end's store. To read
in your own time, or to go on where an earlier reader stopped, open it yourself:

```csharp
var opening = await peer.OpenAsync("CHAMBER-LOG", checkpoint);

if (opening.IsAccepted)
{
    await using var reader = opening.Reader;

    for (var block = await reader.ReadAsync(); block.IsAccepted; block = await reader.ReadAsync())
    {
        await block.Content.WriteToAsync(file);
        checkpoint = block.Checkpoint ?? checkpoint;

        if (block.IsEnd)
        {
            break;
        }
    }
}
```

The end is an answer of its own, `EndOfData`, usually with nothing in it. A machine that sends the
last of the data together with it is understood.

**Stream or records.** `RTYPE` says which when a data set is opened. A stream gives as many bytes as
were asked for. Records come whole, as many as fit in what was asked for, and each keeps its
boundary, an empty one included. `DataSetContent.From` makes the one and `FromRecords` the other.

## Large process programs

A program that does not fit in S7F3 or S7F23 goes as a data set whose name is its `PPID`.

```csharp
// Down: say that it is here, and the machine comes for it.
var taken = await host.OfferProgramAsync("ETCH-7");

// Up: ask first, so that the machine can say no before anything is open.
if (await host.RequestProgramAsync("ETCH-9") == LargeProcessProgramAcknowledgement.Accepted)
{
    var program = await host.ReceiveAsync("ETCH-9", DataSetKind.ProcessProgram);
}
```

`DataSetKind.FormattedProcessProgram` makes them S7F39 and S7F43. Whether a machine could use what
it got is for S7F27 or S7F29 to say, which are `Barbatos.SecsGem.Gem`'s.

## When one is offered

The store is asked whether it wants the data set, the offer is answered, and after a yes this end
fetches it in the background and gives it to the store.

```csharp
peer.Received += (_, args) => Console.WriteLine(args.IsSaved
    ? $"{args.Name} is here"
    : $"{args.Name} is not: {args.Acknowledgement} {args.Error?.Message}");
```

**The end that offered is not told how that went.** No message says it. What it sees is its own
`Closed` event, which says whether the reader got to the end. A second offer of a name that is still
on its way is answered `PendingTransaction`, and in stream 7 `PermissionNotGranted`.

## Answers

**A refusal is a result, not an exception.** `ACKC13` is `DataSetAcknowledgement`:

| Code | Member | Answered here when |
| --- | --- | --- |
| 0 | `Accepted` | |
| 1 | `TryLater` | only when your store says so |
| 2 | `UnknownDataSet` | there is none of that name, or the name could not be read |
| 3 | `IllegalCheckpoint` | it is past the end, or could not be read |
| 4 | `TooManyOpen` | `MaximumOpen` are open |
| 5 | `OpenTooManyTimes` | this one is open `MaximumOpenPerDataSet` times |
| 6 | `NotOpen` | nothing is open under the handle, or it could not be read |
| 7 | `CannotContinue` | the store failed, takes no offers or is full; a record does not fit; a length could not be read |
| 8 | `EndOfData` | everything has been read |
| 9 | `HandleInUse` | |
| 10 | `PendingTransaction` | the same name is on its way already |

`ACKC7` is `LargeProcessProgramAcknowledgement`. `ReceiveAsync` asks again after `TryLater`,
`MaximumRetries` times.

What throws `SecsException` is a reply that cannot be read, one about another handle or name than
was asked for, a read that is accepted and gives nothing, and a data set longer than
`MaximumLength`.

`DataSetOptions` has the limits:

| Option | Default | |
| --- | --- | --- |
| `ReadLength` | 16 384 | What this end asks for in one read. It asks for more when a record is longer. |
| `MaximumReadLength` | 65 536 | What this end gives in one read, less when the link has no room for it. |
| `MaximumLength` | 128 MiB | The longest data set this end reads. |
| `MaximumOpen`, `MaximumOpenPerDataSet` | 16, 4 | What the other end may have open here. |
| `OpenTimeout` | 1 min | How long an open data set may be left alone. |
| `MaximumRetries`, `RetryDelay` | 10, 1 s | For `TryLater`. |

What the other end has open is closed when the link goes, when either end resets, and when it has
been left alone for `OpenTimeout`. A reader that comes back opens the data set again at its last
checkpoint. **An open data set is in memory** and does not change under its reader, whatever happens
in the store.

## Stores

`IDataSetStore` is what an end has. One end has one data set of a name, whatever kind it is, because
the name is all that S13F3 gives.

- **`DataSetInMemoryStore`** keeps data sets until the process ends.
- **`DataSetFileStore`** keeps each in a file of its own, written beside the old one and renamed
  over it, so that a power cut leaves one or the other. Only the descriptions are in memory. The
  name of a file is a number: a name the other end chose is never part of a path. Files of the
  earlier version of this package are left alone.

Both hold at most `MaximumDataSets` (1000). An offer replaces a data set of the same name. Set
`AcceptsOffers = false` for an end that only gives. A store of your own can want some names and not
others, and check a program before it keeps it.

## Tables

S13F11 to S13F16 share the stream and nothing else. A **table** is rows of items under named
columns, sent in one message. SEMI's own standards use them for things like the slots of a carrier;
which tables a machine has is in its manual.

| Out | In | What | Method of `DataTablePeer` |
| --- | --- | --- | --- |
| S13F11 | S13F12 | may a long table come | `InquireAsync` |
| S13F13 | S13F14 | here is a table | `SendAsync` |
| S13F15 | S13F16 | give me a table | `RequestAsync` |

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddDataTables(new MachineTables());        // or AddDataTables() for an end that only asks
```

```csharp
var tables = provider.GetRequiredService<DataTablePeer>();
var pressures = new List<double>();

var reply = await tables.RequestAsync(
    new DataTableRequest { Type = "SETPOINTS", Id = "ETCH", Columns = ["Pressure"] },
    table => pressures.AddRange(table.Rows.Select(row => row[0].FirstValue<double>())));
```

**The items of a table are gone when the callback returns**, and those given to `IDataTableService`
when its method has completed: copy what you keep. Items you send are disposed with the message, so
make them for it. The first element of a row is its key, by which a row is replaced or asked for.

`IDataTableService` has no implementation here, because what a table means is the machine's own. A
message with a field that cannot be read is refused with the name of the field, and does not reach
it: an empty list of columns is all of them, so one that could not be read must not become one.

## What the messages do not say

- **What a checkpoint counts.** Here it is bytes of a stream, or records. A reader has only to give
  back what it was given, so another end may count as it likes.
- **What `RECLEN` is for a stream.** This package sends how much it gives in one read, as the one
  implementation we could look at does, and does not rely on what it is sent.
- **Whether `S13F1` has a list around its name.** Newer editions print one and older ones do not. It
  is sent with the list and read either way.
- **How long a data set is.** Nothing says it, which is what `MaximumLength` is for.
- **What there is.** No message lists data sets. An end has to know the name, or be offered it.
- **What the bytes of a formatted process program are** when it goes as a data set. Agree it with
  the other end; this package moves them.
- **Whether data is bytes or text.** `FILDAT` may be either. It is sent as bytes, and text is taken
  as one byte for each character.
- **How to say that an offer is not allowed.** `ACKC13` has no code for it, so an end that takes no
  offers answers `CannotContinue`.

## Documentation

- Concepts and worked examples: this file.
- Member-by-member reference: [`API-REFERENCE.md`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.DataSets/API-REFERENCE.md).
- Repository overview: [Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

## Status

The public API may still change while the version is 0.x. What each version brings is in the
[changelog](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/CHANGELOG.md).
