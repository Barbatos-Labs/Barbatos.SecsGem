# Barbatos.SecsGem

A modern SECS-II / HSMS-SS / GEM stack for **.NET 8, 9 and 10** - allocation-conscious,
Native AOT friendly, and built around `System.IO.Pipelines`, `System.Threading.Channels`,
`Span<T>` and `ReadOnlySequence<byte>`.

Two things set it apart from what came before:

1. **A protocol layer that finishes the job.** Every HSMS timer is real and tested, T8 included -
   scoped the way SEMI E37 scopes it, to the gap *between bytes of one message*, never to an idle
   link and never to a peer that is merely slow. That is the timer secs4net documents and never
   wires up; its `StartT8Timer` has no callers at all. The connection state machine is a
   single-threaded actor, so no transition can re-enter another - which is exactly what secs4net
   does when a timer callback calls `Disconnect()` and then `Start()`. S9F1/F3/F5/F7/F9/F11 are
   emitted automatically, driven by the routing table rather than by guesswork.
2. **Universal serialization.** One hub (`SecsMessage`/`SecsItem`), many spokes:
   SECS-II binary, `.sml`, `.json`, `.xml`, `.ini` and plain C# objects, each
   convertible to any other. All twenty-five ordered pairs are tested, and every conversion
   reports what the target format could not carry rather than losing it quietly. Adding a format
   never touches `Barbatos.SecsGem.Core`.

## Packages

| Package | What it owns |
| --- | --- |
| `Barbatos.SecsGem.Core` | `SecsItem`/`SecsMessage` AST, binary codec, serialization contracts. No sockets. |
| `Barbatos.SecsGem.Hsms` | HSMS-SS state machine, dual-path pipe codec, T3-T8, automatic S9Fx, hosting and DI. |
| `Barbatos.SecsGem` | Metapackage: Core + Hsms + SML. |
| `Barbatos.SecsGem.Serialization.Sml` | `.sml` reader/writer. |
| `Barbatos.SecsGem.Serialization.Json` | `.json` reader/writer on `Utf8JsonReader`. |
| `Barbatos.SecsGem.Serialization.Xml` | `.xml` reader/writer. |
| `Barbatos.SecsGem.Serialization.Ini` | `.ini` reader/writer, path-addressed keys. |
| `Barbatos.SecsGem.Catalog` | Reference data: 514 messages with the nesting of every body, 388 data items with their formats and code values, and a check that holds a real message against its structure. Says which rows and tables a second source confirms. Optional. |
| `Barbatos.SecsGem.Mapper` | `SecsSerializer`: C# objects <-> `SecsItem`, convention over configuration. |
| `Barbatos.SecsGem.SourceGenerators` | Roslyn generator and analyzer BSG001 behind the mapper's exact property order. Optional. |
| `Barbatos.SecsGem.Gem` | GEM (E30), both ends: the equipment's state models, host-configured reporting, alarms, remote commands, process programs, spooling - every one of its five stores with a file-backed implementation - process programs in three shapes, service programs and the spool - so a recipe a host validated survives the controller being upgraded, while the results of a service program run deliberately do not - and `GemHost`, which drives all of it from the other side. |
| `Barbatos.SecsGem.WaferMap` | Wafer mapping (E5 stream 12), both ends: map setup, the three map data formats, the transmit handshake, maps in either direction. Depends on Hsms, not on Gem. Optional. |
| `Barbatos.SecsGem.ControlPrograms` | Control program transfer (E5 stream 8, all four messages of it) - firmware rather than recipes. Either end asks the other for its boot program or its executive program, so both ends are one type. A program is handed to a callback as the bytes that arrived, without another copy, up to the sixteen megabytes one item holds. Depends on Hsms, not on Gem. Optional. |
| `Barbatos.SecsGem.Recipes` | Recipe management (E5 stream 15, with S6F25): a host downloads recipes to a machine, has them verified, selects them and gets them back, and one too large for a message goes by stream 13. The machine's store is in memory, or a file for each recipe, with what is selected there again after a restart. Either end can work with the recipe namespaces the other has, through an interface with no implementation here. Not needed for stream 7's process programs, which are in Gem. Depends on Hsms and Objects, not on Gem. Optional. |
| `Barbatos.SecsGem.ProcessDefinitions` | Recipe and parameter management (E5 stream 19, the messages of SEMI E139): a host lists the process definition elements a machine has, fetches and sends them, and has them verified, resolved and deleted. The elements travel in containers that go by stream 13, so an application adds `DataSets`; what is inside one is the application's, through two interfaces. Both ends are one type. Few machines have this stream: process programs are stream 7's, in Gem. Depends on Hsms, not on Gem. Optional. |
| `Barbatos.SecsGem.ItemTransfer` | Item transfer (E5 stream 21, all twenty messages of it): files of any type and size between a host and a machine, whole in one message or in parts, either way. Lists the types an end has and the items of each, says what can be done with a type, and lets the host delete. Both ends are one type with a store of its own: in memory, or a file for each item that is there after a restart. Depends on Hsms, not on Gem. Optional. |
| `Barbatos.SecsGem.Subsystems` | Subsystem control and data (E5 stream 18, all sixteen messages of it): the messages of a **carrier ID reader and writer** (SEMI E99) and of a wafer ID reader. A host reads and writes identifiers, tag data and attributes, sends commands, and reads a 2D code with its condition; the reader only answers. Both ends are here, with a reader made of memory for simulators. Depends on Hsms, not on Gem. Optional. |
| `Barbatos.SecsGem.DataSets` | Data sets and tables (E5 stream 13, all sixteen messages of it) and the large process programs of S7F37 to F44. The end that wants a data set opens it by name, reads it a block at a time, as bytes or as records, and closes it; the end that has one offers it. Both ends are one type with a store of its own: in memory, or a file for each data set that is there after a restart. Tables are rows of items under named columns, in one message. Depends on Hsms and Objects, not on Gem. Optional. |
| `Barbatos.SecsGem.Material` | Material (E5 **streams 3 and 4**), both ends: what a machine holds and where, how long it still needs, found, lost and renamed material, and what is at a port; the handshake between a sender and a receiver at a port; transfer jobs a host gives; and what two machines say to each other while they carry one out. Carriers are E87's and in their own package. Optional. |
| `Barbatos.SecsGem.Objects` | Object services (**SEMI E39**): all of **stream 14** in either direction - read and set attributes of the objects that meet a condition, list types and what they have, create, delete, attach, act, and services that end later - and S1F19. S2F49: a remote command addressed to one object, because a cluster tool has four chambers and S2F41 has nowhere to say which one. The protocol only; the objects are your application's and the material standards', behind one interface. Optional. |
| `Barbatos.SecsGem.Carriers` | Carrier management (**SEMI E87**): carriers, load ports and the machine's buffer, the state machines for them, and the carrier half of **stream 3** at both ends: bind, notify, proceed, cancel, carrier in and out, port reservation, service and access mode, and tags. A label or a slot map that is not what the host said waits for it. A refusal carries a standard code and names the state. Attributes, the slot map among them, are on stream 14. Survives a restart: `Capture` and `Restore`. Optional. |
| `Barbatos.SecsGem.Substrates` | Substrate tracking (**SEMI E90**): where each wafer is and what has happened to it, enforced. E90 has no messages of its own, so a substrate is an object and stream 14 is its whole wire presence. Composes with E87. Survives a restart: `Capture` and `Restore`. Optional. |
| `Barbatos.SecsGem.ControlJobs` | Control jobs (**SEMI E94**): the host's instruction to run some material - select, start, pause, abort - with every transition enforced, the next one selected while this one runs, and as many at a time as the machine says. S16F27 commands one, says what becomes of its process jobs, and says why it was refused; as an object a job is created, read and forgotten on stream 14. Composes with E87 and E90. Survives a restart: `Capture` and `Restore`. Optional. |
| `Barbatos.SecsGem.MaterialFlow` | The **joins none of the material standards makes itself**. E87 to E90: a verified slot map becomes one tracked substrate per occupied slot, forgotten when the carrier is done. E40 to E90: a job's ending reaches its wafers, so a stopped job stops the work in progress and skips what nobody got to. E87 to E94: a control job learns that the carriers it named have arrived and been agreed, which is the one transition E94 leaves to the machine and cannot see for itself. E94 to E40: a control job starts the process jobs it lists in the order it asks for, ends when they have, and passes a stop on to them. E94 to E90: the wafers of a control job get the destinations its host asked for. The conventions are replaceable. Optional. |
| `Barbatos.SecsGem.ProcessJobs` | Processing management (**SEMI E40**): one piece of work - this material, this recipe, once - its nine-state machine, and **stream 16** at both ends: create one or several, command, dequeue, list, tune, and the alerts and events a machine sends. Material is named by carrier and slot or by name, and a refusal carries its code. Composes with E87, E90 and E94. Survives a restart: `Capture` and `Restore`. Optional. |
| `Barbatos.SecsGem.PerformanceFlow` | The join between the **equipment-performance standards**, which neither makes itself: one E116 module's state drives the tool's six E10 states, so a shift report is measured rather than typed in. What makes it possible is the task type, and the three things only a fab can say are all asked for: which module is the tool, what its tasks and blocked reasons mean, and whether anybody staffed the shift. Optional. |
| `Barbatos.SecsGem.Productivity` | Equipment productivity (**SEMI E10** and **E79**): the six basic equipment states, how they roll up, and the arithmetic over them - availability, utilisation, MTBF, MTBI, MTTR, MCBF, and OEE with all four of its factors. Standby is not downtime, and every ratio comes in an operations form and a total form. The counts are the transitions, so a failure is an entry into unscheduled downtime and a repair is an exit from it into a state the tool can work in. Neither standard defines a message, so this one has no wire presence on purpose. Survives a restart: `Capture` and `Restore`. Optional. |
| `Barbatos.SecsGem.PerformanceTracking` | Equipment performance tracking (**SEMI E116**): a machine's modules, the three states that separate having nothing to do from being stopped by something, and where the time went. A block keeps the task it interrupted, so a job is charged the delay it waited through. Durations are monotonic, through `TimeProvider`. An `EPTTracker` on stream 14, of which a host may set the name and nothing else. Survives a restart: `Capture` and `Restore`. Optional. |

## Quick start

```csharp
// The engine and its transport. Binds "Barbatos:SecsGem" and validates on start, so a T8
// longer than T3 fails the host rather than the first stalled message. The routing table is
// also the declaration of what this entity understands, which is what lets the connection
// answer S9F5 for anything else without being told to.
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .OnPrimary(1, 1, async (transaction, token) =>
    {
        using var reply = new SecsMessage(1, 2, replyExpected: false)
        {
            Item = SecsItem.L(SecsItem.A("BRBTOS", 6), SecsItem.A("0.1.0")),
        };

        await transaction.ReplyAsync(reply, token);   // the system bytes are not yours to copy
    })
    .RunAsHostedService();

// The format spokes and the object mapper. Each lives in its own package and extends
// IServiceCollection rather than the builder - which is exactly why adding a format never
// needs a change to Barbatos.SecsGem.Core.
services.AddSecsSml().AddSecsJson().AddSecsXml().AddSecsIni().AddSecsMapper();
```

`services` there belongs to a host builder, and `Microsoft.Extensions.Hosting` brings the container
with it. A console tool that builds its own `ServiceCollection` references
`Microsoft.Extensions.DependencyInjection` itself: every package here depends on the DI
*abstractions* and never on a container - and `Barbatos.SecsGem.Core` depends on neither.

Converting files needs none of the protocol stack:

```csharp
services.AddSecsSml().AddSecsJson();

var transcoder = provider.GetRequiredService<SecsTranscoder>();
var report = await transcoder.TranscodeFileAsync("recipe.sml", "recipe.json");
Console.WriteLine(report);   // sml -> json: 1 message(s), 2 warning(s)
```

Mapping an object needs no attributes:

```csharp
public sealed record Person(string Name, int Age, string[] Emails);

using var item = SecsSerializer.Serialize(new Person("Hung", 36, ["a@x.com"]));
// <L [3] <A [4] 'Hung'> <I4 [1] 36> <L [1] <A [7] 'a@x.com'> > >
```

Add `Barbatos.SecsGem.SourceGenerators` and that same mapping is read from the syntax tree at
compile time instead of from reflection - exact declaration order, direct delegates, trim-safe.
No attribute, no partial class, no context type, and not one line of the code above changes.

## Build

```
dotnet build Barbatos.SecsGem.slnx
dotnet test  Barbatos.SecsGem.slnx
dotnet pack  Barbatos.SecsGem.slnx -c Release -o artifacts
```

Do not pass `-f` at the solution level: it forces that framework onto every project, including
the `netstandard2.0` Roslyn component, which then fails with `NETSDK1005`. To narrow to one
runtime, pass `-f` to a single project:

```
dotnet test tests/Barbatos.SecsGem.Core.UnitTests -f net10.0
```

Runnable demos. A host and a piece of equipment, both running their own state machine, selecting
each other and completing a GEM opening sequence in one process with no port:

```
dotnet run --project samples/Barbatos.SecsGem.Samples.Host
```

The same two over a real socket, in two terminals:

```
dotnet run --project samples/Barbatos.SecsGem.Samples.Equipment
```

```
dotnet run --project samples/Barbatos.SecsGem.Samples.Host -- --tcp
```

Format conversion and object mapping, end to end:

```
dotnet run --project samples/Barbatos.SecsGem.Samples.Transcode
```

The benchmarks, which are where the allocation claims above are kept honest - read the allocation
column before the timings, and see [benchmarks/README.md](benchmarks/README.md) for the invariants
that are supposed to hold on any machine:

```
dotnet run -c Release --project benchmarks/Barbatos.SecsGem.Benchmarks -- --filter "*"
```

## Coverage, and what is not here

The message set is checked against
[`Barbatos.SecsGem.Catalog`](src/Barbatos.SecsGem.Catalog/README.md), which was rebuilt on public
sources in chapter 117 because the single source before it was wrong about most of the higher
streams. Two of its four sources now print 501 of the 514 bodies the same way. It is still not SEMI
E5: have a copy of the standard before certifying anything or
delivering to a fab.

Building the new catalogue showed which packages send the messages everybody else means by those
numbers, and which do not:

| Packages | Against the catalogue |
| --- | --- |
| `Core`, `Hsms`, `Serialization.*`, `Mapper` | Not affected: they carry any message. |
| `Gem` | The messages GEM requires are right. Exceptions (stream 5) are corrected. Reading back what a host configured (S2F51 to F64) is served. So are the event reports (stream 6), data reports one at a time and traces of them (stream 17), formatted process programs with their check (S7F17 to F34), and which program is for which material (S7F7 to F16, S7F35), with a machine able to ask its host the same. Large programs as data sets (S7F37 to F44) are in `DataSets`. |
| `WaferMap` | Every message of stream 12 fits its row, and every code table is the item's own. |
| `Material` | Every message of stream 3 to F16 and of stream 4 fits its row, and every code table is the item's own. One entry of S4F27 has no name in any source. |
| `Substrates`, `MaterialFlow` | E90 has no messages. Its attributes, their formats and their codes are what two manuals print. |
| `PerformanceTracking`, `Productivity`, `PerformanceFlow` | The state machines do not depend on message numbers; what they put on stream 14 fits its rows. E116's names and codes are the ones two equipment vendors print, and the numbers of its transitions are this library's within what those say. |
| `ProcessJobs`, `ControlJobs` | Every message of stream 16 they send fits its row. S16F13 and F14, duplicating a job, are not served: no source says what is in them. A job's attributes on stream 14, the transitions of a process job and of a control job and the one parameter of S16F27 are what two manuals print. |
| `Carriers` | Every message of stream 3 it sends fits its row. Port groups (S3F21 to F24) are not served: no source says what their actions do. A carrier's attributes on stream 14 are what two manuals print. |
| `Objects` | Every message of stream 14, S1F19 and S2F49 fits its row, and every code table is the item's own. `OBJCMD` has only one source. |
| `ControlPrograms` | All four messages of stream 8 fit their rows. What an end with no program answers is in no source; an empty item is this library's reading. |
| `Subsystems` | All sixteen messages of stream 18 fit their rows. What the fields hold is from one maker's reader manual: `STATUS` is a list with no names, and nothing says what a `CONDITION` means. |
| `ItemTransfer` | All twenty messages of stream 21 fit their rows. S21F19 and F20 are in one source, and so are the two numbers that end an item sent in parts. |
| `DataSets` | All sixteen messages of stream 13, and S7F37 to F44, fit their rows. What a checkpoint counts and what a formatted process program looks like as a data set are in no source. |
| `Recipes` | S15F1 to F36, S15F49 to F54 and S6F25 fit their rows. S15F18 is in one source. S15F37 to F48, a namespace kept in several places, are not served, and nothing public says how a recipe identifier is formed. |
| `ProcessDefinitions` | All twenty messages of stream 19 fit their rows. S19F13 is printed in two forms: one is sent and both are read. What is inside a container, and what `SENDRESULT` means, are in no source. |

No package has stream 20, SEMI E170's. Its messages and codes are printed in two places, and what an
operation, an operator session or a recipe space is, in none: a package would have to invent what it
does. Its messages are in the catalogue, and any message can be sent and answered through
`HsmsConnection`.

## Roadmap

Every chapter is written up in [`CHAPTERS.md`](CHAPTERS.md) - what it built, what it measured,
and which earlier reason it overturned. This table groups them by what they delivered. It used to
have a row per chapter, and stopped at 47 while the chapters went on: by then its rows had become
arguments rather than milestones, and an argument belongs in a log.

| Chapters | What they delivered | Status |
| --- | --- | --- |
| 0-6 | **The foundation.** The repository and its build, the Core AST and binary codec, the serialization contracts and all four format spokes, the HSMS frame codec and connection state machine with T3/T5/T6/T7 on `TimeProvider`, the 25-pair round-trip matrix with committed fixtures, the source generator and its analyzer, the benchmarks, and a README and API reference for every package. | Done |
| 7-16 | **GEM, E30.** Both state models, the standard message set, host-defined reports, alarms and remote commands gated on the control state; namelists, process programs and formatted ones; spooling, and a spool that survives a restart; `GemHost` for every primary the equipment answers; terminal services, trace data collection and limits monitoring. Also `Barbatos.SecsGem.Catalog`, the 524-row reference table, and the consumer that restores the packed `.nupkg` files. | Done |
| 17-19, 27 | **The message sets beside GEM.** Wafer mapping (stream 12), material status (stream 3), object services (stream 14), and the rest of E39 on the enhanced half of stream 2 and S1F19. | Done |
| 20-26, 28-37 | **The standards that are behaviour.** E87 carriers, E90 substrates, E94 control jobs, E40 process jobs, E116 performance tracking, E10 and E79 productivity; the first four joins between them, in `MaterialFlow` and `PerformanceFlow`; `Capture` and `Restore` across all six state machines; E87's half of stream 3 completed. Two refused on measurement: stream 17 and E88. | Done |
| 38-44 | **A stream at a time, chosen by measurement.** Stream 4's interlocked handoff, then streams 13, 18, 8, 21 and 15 as packages of their own; stream 19 refused. | Done |
| 45-47 | **The repository audited against the reference.** Rival spellings and the definitions no row names; every acknowledgement enum compared with its item's table and the reserved ranges folded; one item served from several packages asserted against one table. | Done |
| 48-54 | **Every row argued about.** The last primaries the reference documents, stream 7's illustrated rows, stream 4's handoff protocol, stream 14's last two pairs, the gapless streams, and streams 6 and 2 finished - after which every primary was either served or refused with a reason on the record. | Done |
| 55-66 | **Refusals re-read, row by row.** Streams 17, 19 and 20 re-read and their reasons replaced; stream 4's job half, stream 7's command cancel, formatted directory and matrix family, stream 15's rename, copy, lock and current recipe, stream 1's last row and stream 6's notification report served; S7F21 confirmed. | Done |
| 67, 73-76 | **The refusals as one partition.** Every refused primary filed once under the measure that decides it, all 524 rows audited against the reference, two measures retired or emptied, and S6F29 served. | Done |
| 68-72 | **Nothing a host sends is held only in memory.** Durable file stores for recipes, control programs, data sets, items, stream 7's three program kinds and service programs, on one shared record directory that the GEM spool now writes through as well. | Done |
| 77-83 | **The measures read against items.** Stream 15 to twenty-one pairs of twenty-seven - its attribute pair, directory, owner, namespace attribute, version and two flags - a `SecsItem` lifetime sweep across all twenty-seven packages, and stream 21's blocked transfer. | Done |
| 84-85 | **The record kept honest.** The suite green on Linux as well as Windows - a JSON writer that writes the newline a caller asks for on every runtime, and a file-store test that asks each platform for a refused delete in its own terms - and this log moved out of the table into `CHAPTERS.md`, with every partition figure the prose repeats read back by a test. | Done |
| 86 | **Stream 20's versioned download.** The firmer-row measure asked whether its tie-break could break anything, and S20F11 - which sets a recipe version, where the stream 15 row it was refused against sets none - turned out to have lost to a row no firmer than itself. S20F9 and S20F11 served at both ends and in both stores, the grant binding the version to the send. | Done |
| 87 | **Stream 2 served whole.** The field measure asked whether the reference writes a vocabulary down somewhere else, at the row it had called its clearest refusal: S2F19's `RSTC` and S2F20's `RIACK` are both undefined, and the dictionary defines `RIC` and `RAC` with no row naming either. Reset and initialize served - the codes declared in the equipment model like S1F5's, the reset performed after S2F20 is flushed - with `GemHost.ResetAsync` at the other end. | Done |
| 88 | **Stream 20's lock rows.** The field measure's question - does the reference write the vocabulary down elsewhere - asked of its other nine rows: `RCPLOCK` is a flag, and every flag the reference defines is a `BOOLEAN`. S20F25 served, and S20F3 and S20F21 with it, since the lock column and the owner they add are read back there; a lock and its owner kept together in both stores, the file store adopting an owner only beside the lock it was written for. | Done |
| 89 | **Stream 15's validate.** A refusal asked whether it would refuse a row already served: "nothing declares what a recipe's attributes are" kept S15F43 out while S15F4, S15F27 and S15F29 listed, got and set them. S15F43 served at both ends and in both stores - `VALACK` read as an untabled acknowledgement, the shape S2F46's, the rules an application validator and "not confirmed" without one - and the revision compare refiled under the unobservable addition. | Done |
| 90 | **Stream 20's versioned upload.** The same question asked of the row the revision compare had moved beside: "S20F14 does not echo the version" refused S20F9's served grant as surely, since S20F10 echoes nothing either. S20F13 served at both ends and in both stores, Accepted only for the version held - `RecipeVersion.AreSame` counting no version and an empty item as one answer, which is what S15F4 reports - and the compare's sentence restated, since a one-version store shows no second revision. | Done |
| 91 | **Stream 20's rename that moves.** The same question a third time, of the unobservable addition's other row: "`RMACK` has one refusal code, so a host told Rejected cannot learn whether the source survived" refused S15F19 and S15F21 as surely, both served and both answered by that code. S20F15 served at both ends and in both stores, the rename and the move one method in each; a locked recipe moved by copy and delete becomes two, moved by S20F15 stays one. And the file store's rename put right where the disk refuses a write - the index moved back when the record write fails, and moved with the record before the side files are written. | Done |
| 92 | **Stream 19's timed directory.** The firmer-row measure's seventeen bodies diffed against the rows they cite, as the seventh chapter said nobody had: seven the same or spelled twice, one sharing a primary, seven adding what the partition had argued, and two adding a column nobody had read. S19F4 is S15F4's directory with a `TIME` per recipe, defined and reported by no served row, so S19F3 is served at both ends and in both stores - the time set by every send, carried by a rename, move and copy, and durable in the file store - the first stream 19 route here. S19F5 stays, citing S20F13. | Done |
| 93 | **Stream 15's namespace space.** The second-largest measure asked both newest questions at once: does the reference write the vocabulary down elsewhere, and would the reason refuse a served row? S15F39 was refused for a unit nobody states, and the refusal named the comparison that states it - the `LENGTH` a host is about to declare, which every grant here already compares with a store's room. S15F39 served at both ends and in both stores, in bytes of recipe body with `RMSPACE`'s `U4`, each grant reserving its length against an opt-in `NamespaceCapacity`. | Done |
| 94 | **Stream 8's blocked request.** The block rows' own reason read back: "streams 8 and 13 have no block family of their own" was a claim about a stream, and `BLKNUM` is an item three streams name, which S21F11 already reads as a `U4` beside `BLKEND`'s `BOOLEAN`. S8F9 served at both ends and in both stores, blocks counted from one - the base whose mismatch is loud - in a size the machine chooses, and the file store reading only the block asked for off the disk. S8F7 refiled on its missing end, S13F9 on `DSDATA`. | Done |
| 95 | **Stream 8's blocked send.** Its end read off the grant: of the reference's four block-carrying messages, `BLKEND` is named by exactly the two whose receiver was never told a length, and S8F7 follows S8F1's `LENGTH`. S8F7 served at both ends and in both stores - the block that reaches the granted length stores the program, a refused block changes nothing, the abort's `CPID` names the run - and the file store writes the blocks one after another into one atomic record. Stream 8 served whole. | Done |
| 96 | **Stream 13's blocked send.** Its payload read off the stream's own whole send: `DSDATA` is one item at S13F3, so a block is an item too, and one block must be the whole - which leaves a run of the whole's values in the whole's format, what S8F7 and S21F11 already are for a `B`. S13F9 served at both ends and in both stores, ending at S13F1's `LENGTH` counted in values; the stores join blocks at the level of the encoding, a refused block changes nothing, and the host cuts a data set between its values. Writing the rules for both stores found the in-memory one granting a read of a declared length with nothing behind it. Stream 13 served whole. | Done |
| 97 | **Stream 19's checksum, kept.** The lead asked what a host does with the one checksum the machine mints, and the first re-read here moved no row. Compared with an earlier `CKSUM` - no other row names one - it asks what S19F3's served `TIME` answers; compared with the host's own copy, which is what the reference's other five verify pairs all carry, it is recomputed there. A checksum is one function implemented at two ends and the reference names none, where every vocabulary served as the machine's own is implemented at one. `VFACK` reads off `VERIFYRSPSTAT` and moves nothing. Pinned in one test. | Done |
| 98 | **A list of n is n.** The padded-identifier sweep found the empty identifier harmless and one step to the side a defect class: list readers that skipped an element they could not read, so a list of one unreadable identifier became the list of none - which S1F3, S2F37, S2F33, S2F35, S7F17, S2F43, the enhanced value and alarm rows, S14F1, S14F19, S1F19 and S21F3 all read as *every*. Five single-identifier rows read an unreadable one as zero. Only the host's own empty list means every now: a write refuses the element, a read keeps its place with a zero-length item. | Done |
| 99 | **A list of n parameters is n.** S2F41 and S7F41 skipped a parameter pair they could not read and kept the last of a repeated name, so a command ran with fewer parameters than the host sent and was answered Accepted; S18F1, S16F17 and the wafer map data rows did the same. ProcessJobs' material and job lists dropped a blank or a number, so S16F25 with one unreadable `MID` unbound every piece of material and S16F27 read every parameter. Each row now refuses with its own code - `HCACK` 3 naming each refused `CPNAME`, one `CPACK` per entry, `PJACK` 1 - and a command runs with what the host sent or not at all. | Done |
| 100 | **A reply's list of n is n.** `GemHost.SendCommandAsync` returned S2F42's `HCACK` and dropped the parameters chapter 99 had taught the equipment to name; `SendHostCommandAsync` returns `GemHostCommandResult`, the code and a `GemCommandParameterFault` per entry, and the old method is its `Acknowledgement`. `SubsystemHost` had the same defect at S18F2, keeping only the entries with a readable code; both hosts now keep every entry in order, an unreadable code as `Other`. | Done |
| 101 | **The last parameter reader and its reply.** Objects' S2F49 read an entry of more than two items as its first two, a list `CPVAL` as text and an unreadable `DATAID` as nought or 4294967295; it now answers `HCACK` 3 naming each parameter with its `CPACK`, as GEM's S2F41 does, and refuses an identifier no `U4` holds at S2F49, S2F51 and S2F63 rather than clamping it. `EnhancedServicesHost.CommandAsync` keeps every S2F50 entry in order, reads an unreadable or reserved `CPACK` as `Error` and a reserved `HCACK` as the new `Other`, and both enums are asserted against the reference - Objects is the fourth reader of each. | Done |
| 102 | **A clamp keeps order and loses identity.** Sixty-eight `Math.Min(..., MaxValue)` sites were classified by whether this end matches the number or only orders it. In the four transfer packages every identifier, correlation `DATAID`, block number and declared length is now read as itself or refused with the row's own code for an unreadable body - S8F9's block 4294967296 used to come back as block 4294967295, and S13F1's `DSID` that wide opened another data set. A field that is there and unreadable refuses; one that is absent keeps its default. The space and block-size clamps stay because they are only ordered; Gem's and the material packages' sites are classified in [`HANDOVER.md`](HANDOVER.md) for chapters 103 and 104. | Done |
| 103 | **An event is raised only when its arguments can say what was not read.** Gem's twenty-two matched numbers, both ends: a `SPID` at S2F1, S2F5, S2F7 and S2F9, S2F39's `DATAID`, the host's `DATAID`, `TRID` and `SMPLN` are read as themselves or refused - S2F5 used to hand back program 4294967295 - and a length no store can be told about is `NoSpace`. The name-lists echo as themselves, a `U8` where they must. Every stream 6 primary the host cannot read whole is refused and raised to nobody, where it used to fire with nought for the number it could not read; S6F28 and S2F12 throw rather than return a shorter list. An unreadable S2F1 now takes back the previous grant. S5F18's `ERRCODE` keeps its clamp as a reported number. | Done |
| 104 | **The event rule had stopped a stream short.** Subsystems' and Material's matched numbers, both ends: every `SSID`, `VID`, `CEID`, `ALID` and `STATUS` in stream 18 and every `LOC`, `DESTLOC`, `MATLSTATUS`, port, `MCINDEX` and `DATAID` in streams 3 and 4 is read as itself or refused - an S3F11 to destination 4294967296 used to move the lot to 4294967295. Hosts answer a report they cannot read with their refusal and raise nothing, and throw on a reply entry they cannot read; Subsystems' unreadable report is `Other` where it was `Accepted`. S4F1 and S4F17 answer an unreadable port rather than leaving the sender on T3, a handoff notice with no code is not raised, and S4F21's and S4F29's parameters are every pair or none. `GemHost`'s S5F1, S10F1 and S10F7 no longer raise alarm or terminal nought. `QUA`, `TTC` and stream 4's `ERRCODE` keep their clamp as reported numbers. | Done |
| 105 | **Nought is an answer.** The clamp's last three packages, WaferMap, ProcessJobs and Carriers, both ends. The readers that clamped a wide number gave nought for one they could not read, and nought there is *map correctly received*, a job created, a command performed, `Queued` and not waiting; in Carriers an unread port was "on no port". Every field is read as itself or its body refused, ProcessJobs' reply lists are whole or a `SecsException`, and `HCACK` and `CPACK` there gain `Other`. WaferMap's reason for clamping - "visible in the data" - was the first one written and wrong: a clamped count is a count the field holds | Done |
| 106 | **A reported number says when it was not read.** The third case the clamp chapters left open: a number handed to the caller, neither matched nor ordered. `LENGTH` in three directories and opens, `QUA`, `TTC` and five rows' `ERRCODE` are nullable now - `null` costs that number alone, the entry, the refusal and the event stand, and it goes back out as a zero-length item. `Objects` had no clamp to grep for and four defects: S1F20 and S14F26 read a code they could not read as *nothing wrong*, S2F52 and S2F54 accepted a `U2` of 256, no provider outside the library could make an `ObjectAttributeError`, and `CompositeObjectProvider` inherited the interface's default for an error and for a query | Done |
| 107 | **A listing of n is n, or no answer.** A host compares a directory with its own copy, so an entry left out of it says the machine does not hold that recipe. S8F12, S13F12, S15F2, S15F4, S19F4, S20F4, S21F2 and S21F4 dropped an entry they could not name and logged it; the host throws now, as six other packages already did. S15F44's names are a fault list and keep their places, and S13F12 packed into one item reads in every unsigned width | Done |
| 108 | **GEM's listings are n, or no answer.** Eleven of `GemHost`'s listings skipped an entry they could not read, and an alarm with an unreadable `ALCD` was one that had cleared. They throw now, and leave out only a zero-length entry where the host asked by name - the machine's own way of saying it has no such thing. S2F44 and S2F46 are fault lists and keep every place, a `LIMITACK` the table does not name is `Other`, and a `VID` no `U4` holds is no longer cast onto another variable | Done |
| 109 | **`null` is the machine's answer.** A row that fetches one thing says "I do not have it" with a zero-length body, and sixteen host methods in Gem, Recipes, ControlPrograms and Subsystems said the same for a body they could not read - so a recipe in an unfamiliar format was one the machine did not hold. They throw now. An S18F7 whose value could not be read used to clear the variable and answer `Accepted`; it is refused | Done |
| 110 | **A value nobody could read is not the mildest value.** An S14F3 whose value could not be read cleared a lot, emptied a control job of its carriers or made it start by itself, and was answered `Successful`. The carrier, substrate, control job and process job providers refuse it now, and a refused set changes nothing | Done |
| 111 | **An empty name is a real name.** An object type, a recipe namespace, an item type or a piece of material that arrived as something other than text was read as the empty string, which in each of those fields means something: any type, the unnamed namespace, every item, a wafer nobody has identified. Each is refused now, and a terminal message with a line that is not text is not shown in part | Done |
| 112 | **A name in a reply is read or the reply is not.** A create that said Successful and named the object with something that is not text came back as a success with an empty name, and so did a transfer job. Both throw now, with what came beside the name, and so does attribute data, a control program or a code reading filed under a name nobody can read | Done |
| 113 | **An answer about something else is not an answer.** A process program, a control program's revision, a data set, a subsystem's state or variable, an item's attributes and a recipe's or a namespace's came back with no name beside them even when the machine had named another one, which was logged at best. Each throws now; where the answer carries its own name it is still handed over | Done |
| 114 | **Values with no names are as many as were asked for.** A reply that carries values by position - S1F4, S2F14 and the three enhanced reads - with one missing put every later value under the wrong variable, and was handed over with at most a log line. It throws now; an empty one is still an answer | Done |
| 115 | **A trace group is one list, and the host knows how to divide it.** S6F1 carries one list of `SV` however many samples it holds; this library wrote a list for each sample and read the same, so its two ends agreed with each other and with nobody else. The equipment writes the one list now, and the host divides it by the trace it started and refuses a group that does not divide | Done |
| 116 | **Two other implementations were asked.** The catalogue has one source, so its rows were compared with two written independently of it. All 105 definitions they cover are the same message; 18 of the 45 illustrations are not, stream 16's worst of all. Recorded, pinned and written into the READMEs; nothing on the wire has changed | Done |
| 117 | **The catalogue rebuilt.** Its one source was wrong about 289 of the 383 rows it illustrated. Three sources now, every body with its nesting, each row and code table marked when a second source prints it, and `FindMismatch`, which holds a real message against its row | Done |
| 118 | **Gem is held against the catalogue message by message.** A witness reads every frame both ends write; what does not fit its row is on a list that may only get shorter. Exceptions come off it first: S5F13 is the host asking for a recovery, the confirmations are headers, and S5F5 names its alarms in one item. |
| 119 | **Limits and spooling, the right way round.** S2F43 chooses what is held for a host that is away, where this library read it as what not to hold; a limit is one threshold with a deadband rather than a window; and one fault in either message refuses all of it. An equipment maker's GEM manual, a source the catalogue was not built from, prints the same bodies and says what they mean. |
| 120 | **Service programs are bytes with a name.** `SPID` is text and `SPD` binary, where this library had a number and a string; the send and the run answer with an item each, and results come back in the format they were produced in. S2F27 asks for a program, a place and the material rather than a program alone, a reset code and `CMDA` are numbers, and every acknowledgement a host reads keeps its reserved range. |
| 121 | **A host can read back what it configured.** S2F51 to F64 ask a machine for its reports, event links, enabled events, spooling and traces, and `Gem` answers all seven. `Objects` had been sending those functions as per-object reads that no other implementation knows; they are gone, and its S2F50 answers with `CEPACK`, the item the row has. | Done |
| 122 | **An event report in each of its three forms.** S6F3 names each value, S6F13 numbers it, S6F11 has the values alone, and a machine chooses one. S6F3 had been a bare notification with no data in it, and S6F9, F17 and F18 were other messages. S6F25, F27 and F29 are gone: they belong to recipes and to stream 17's traces. | Done |
| 123 | **A machine says what it takes in a recipe, and checks one.** S7F21 describes the commands and their parameters, S7F31 has a program checked, S7F27 brings what was found, and S7F33 says in which forms a program is held. This library had used those numbers for other messages. A `CCODE` is two bytes and a parameter keeps its format. S7F7, F9, F35 and F37 to F44 are gone. | Done |
| 124 | **Which program is for which material.** S7F7 to F16 and S7F35 are the matrix of programs and lots, kept in memory or in a file. S10F7 says that a terminal cannot show several blocks, and not that it cannot be reached. Every message `Gem` sends now fits its row. | Done |
| 125 | **A wafer map that means what it says.** Stream 12 had the right nesting and the wrong words: eight code tables, the notch in degrees, a row that starts at x, y and runs one way or the other, bins as numbers or characters. S12F19 is always an error. | Done |
| 126 | **A job is what stream 16 says it is.** Create, command, dequeue, list, tune and the two reports are the rows' messages now, material is named by carrier and slot, and a refusal carries the code and the reason. A control job is commanded with S16F27, which this library had left out. | Done |
| 127 | **A fourth source reads every row.** Somebody else's message tables have 512 of the 514 bodies; 500 are now the same in two sources, layer for layer, where 150 were, and 85 of the 109 code tables, where 49 of 102 were. Seven bodies were wrong and are corrected, twelve items that had no format have one, and the fourteen rows the sources do not agree on are named, each with the reason. | Done |
| 128 | **A carrier the host can speak about.** Stream 3 from F17 is the rows' messages now: a host says what is in a carrier, slot by slot, binds it to a port, settles what the machine could not, reserves ports, changes who may load them, and reads and writes tags. The machine says what it read and the manager judges it; a refusal carries a standard code and the state. | Done |
| 129 | **Material is found, lost and handed over.** S3F9 to F13 say that one piece has two names and ask what is at a port; this library had used them for a search and a transfer, and S3F35 for a movement, which it is not. A transfer job is many movements, its id is one byte and its acknowledgement a BOOLEAN. What two machines say to each other has a type of its own. | Done |
| 130 | **A field that is always empty was never checked.** S1F10's two statuses are codes of one byte, and went out as text: the test that holds `Gem` against the catalogue sent them empty, and an empty item fits any row. The witness names such fields now, and all six rewritten packages fill every one. The catalogue has 28 more code tables. | Done |
| 131 | **An object is what stream 14 says it is.** Nearly every message from S14F5 up had gone out under another one's number, and the first four in another shape. All fourteen pairs are the rows' now: a get names several objects or a condition, every reply says how it ended, and an object can be attached to and asked for a service that ends later. A provider answers four small questions and the library does the rest. A control job is commanded with S16F27 only. | Done |
| 132 | **The attributes two manuals print.** A substrate, its location, a control job and a process job had guessed names and states in words. They have the names, formats and codes of two equipment manuals now, and a control job says which process jobs it runs, under which rules, in what order, and where the material goes. A process job is read on stream 14 and changed on stream 16. | Done |
| 133 | **E116 in its own codes.** The object is `EPTTracker`; states, the nine transitions, task types and blocked reasons are the numbers equipment manuals print, not words. | Done |
| 134 | **Stream 8 is two questions.** `ControlPrograms` asks for a boot program or an executive program, at either end, and answers both; the names, blocks, directory and stores built on S8F1 to F16 are gone. | Done |
| 135 | **Stream 18 is a carrier ID reader.** `Subsystems` reads and writes identifiers, tag data and attributes and sends a reader's four commands, on the rows' own messages; the variables, events, alarms and lists it had are gone. A text item keeps bytes above 7F now, which it used to read as question marks. | Done |
| 136 | **Stream 21 moves files.** `ItemTransfer` sends and fetches items of any size, whole or in parts, lists them and says what an end can do with each type, on the rows' own messages; the attributes, grants and block numbers it had are gone. An empty list deletes everything on the wire, so that is a method of its own. | Done |
| 137 | **Whoever wants a data set reads it.** `DataSets` opens one by name, reads it in blocks or records and closes it, at either end, and sends by offering; large process programs go the same way, and tables are the other half of the stream. The numbers, grants, directory and whole sends it had are gone. | Done |
| 138 | **A machine takes a recipe, checks it, and uses it.** `Recipes` is on stream 15's own messages: download, verify, select, upload and delete at the machine, namespaces at whoever has them, large recipes through stream 13, and S6F25 when something happened to one. The locks, versions and directories it had, on streams 19 and 20 as well, are gone. | Done |
| 139 | **A trace of whole reports, from one event to another.** `Gem` serves stream 17 and S6F27 to F30: a host makes, links and deletes data reports one at a time with a reason for each refusal, and has them sampled on an interval, in groups, all of them or only what changed. | Done |
| 140 | **Elements in containers.** `ProcessDefinitions`, the twenty-eighth package, serves stream 19: a directory with conditions, elements fetched and sent in containers of stream 13, and verified, resolved and deleted at the machine. Stream 20 stays unserved, because no source says what its operations and sessions are. | Done |
| 141 | **A lot runs its process jobs.** The fourth join in `MaterialFlow`: a control job starts the process jobs it lists, ends when they have, and passes a stop on to them. S16F27's one parameter, which says whether the ones that have not started are kept, and the state each command is allowed from are what two manuals print. | Done |
| 142 | **A machine asks its host for a program.** The nine messages of stream 7 that either end may send now go both ways: a machine asks which program a lot needs, fetches it, and sends back what an operator changed, and a host answers from stores of its own. No host to ask is an exception, never "no such program". | Done |
| 143 | **A refusal ends the wait.** Function 0 is no longer read as an empty reply, which said "no such thing" for a machine that was off-line. An S9F1, S9F3, S9F5, S9F7 or S9F11 about a message, or a reply that does not decode, ends its wait at once and not when T3 does. Two ends with different device ids no longer answer each other's S9F1. | Done |
| 144 | **An off-line machine takes no part.** It aborts every question but S1F13 and S1F17, on every stream of the link, reports nothing and spools nothing. Losing the link no longer moves the control state, and the equipment reports its own changes of it with three events. | Done |
| 145 | **A machine asks before it goes on-line.** The operator's switch sends S1F1 and waits. S1F2 puts the machine on-line; a refusal, T3 or a lost link leaves it in the off-line state it is configured for. A machine may start in any of the five control states. | Done |
| 146 | **A host has no model name.** It sends a list of nothing in S1F2, S1F13 and S1F14, where a machine gives its own. `GemHostOptions.ModelName` and `SoftwareRevision` are gone. | Done |
| 147 | **A machine asks its host for the time.** S2F17 travels either way: `SynchronizeClockAsync` sends it from the machine, and `GemHost` answers it. | Done |
| 148 | **A spool keeps the order.** A host that comes back gets what it missed before anything new, and nothing until it has asked with S6F23. Full lasts until the spool is empty, and three events say that spooling began, ended, or could not be sent. | Done |
| 149 | **The variables GEM names.** Clock, control state, what is enabled, which alarms are set, what the spool holds and since when: an application gives each a number, and the library reads it. | Done |
| 150 | **A refused S2F15 changes nothing.** A host sets several constants at once, and one the machine would not take used to leave the ones before it changed. | Done |
| 151 | **The constants GEM names.** A host sets the retry interval, the spool and the W bits with S2F15: an application gives each a number, and the library obeys it. | Done |
| 152 | **What an operator does is an event.** Reading the host's message, changing a constant, creating, editing or deleting a process program: the application says when, and the report says which. | Done |
| 153 | **The form of the time.** A host chooses between twelve characters, sixteen and the extended form, and every time the equipment sends follows. | Done |
| 154 | **A process job goes where E40 says.** It can be held, stopped or aborted while it is being set up and is let go where it was held; one taken out of the queue is gone; and every event says which of the eighteen transitions it is. | Done |
| 155 | **A control job goes where E94 says.** Its events say which of the thirteen transitions they are, creation and deletion among them; the head of the queue is the one that is selected; and the queue says how much room it has. | Done |
| 156 | **A carrier goes where E87 says.** Its events and its load port's say which of the numbered transitions they are and why a carrier waits; a port may have no reader, a transfer may fail, and a carrier that moves in the machine says so. | Done |
| 157 | **A wafer goes where E90 says.** Its events say which of the fourteen transitions they are, one that is back is done or only put back by what was done to it, work may have more steps than one, and a carrier that leaves takes the wafers nobody touched along. | Done |
| 158 | **A wafer knows where it has been.** E90's history: each place, with the times in and out, for the application, for a host that asks and across a restart. | Done |
| 159 | **A host may register a wafer.** E90's two services beside its state model, S14F9 and S14F11, on a machine that says it takes a host's word for them. | Done |
| 160 | **A host says which object it means.** The attributes of an S14F11 are what the object has to be, and one that is something else is not deleted. | Done |
| 161 | **Is it the wafer it was taken for?** E90's state of an identifier: read and right, read and another, not read, and what the host says then. | Done |
| 162 | **A host may silence a place.** E90's `DisableEvents` of a location, for the aligner that every wafer goes past. | Done |
| 163 | **A place that holds several.** E90's batch location, for the boat of a furnace: its state, who is at which position, and the two names of a wafer's place in it. | Done |
| 164 | **The next lot while this one runs.** E94 selects the next control job before the last is over, and a machine may run several: `ConcurrentJobs`. | Done |
| 165 | **A lot that is over goes with its material.** E94's thirteenth transition: a control job is deleted by itself when the last of its carriers has left the machine. | Done |
| 166 | **What the build machines had been saying.** CI had failed since chapter 117: a line ending on Windows, and six tests that failed now and then. Four of those had found three defects of the library. | Done |
| 167 | **A host tells a machine about a wafer.** E90's `UpdateSubstrateObject`, an S14F19 that moves a substrate, labels it, or begins one; and a substrate's `MaterialStatus`. | Done |
| 168 | **Where a wafer goes when it is done.** The fifth join in `MaterialFlow`: E94's `MtrlOutSpec` and `MtrlOutByStatus` become the destinations of E90's wafers, and a wafer that changed carriers leaves with the one it is in. | Done |
| 169 | **A job stops at the event its host named.** `PauseEvent` and `PRPAUSEEVENT` were kept and reported. `GemEquipment.EventOccurred` tells the machine of its own collection events, and both job managers pause by them. | Done |
| 170 | **A control job says how far its process jobs are.** `CurrentPRJob` and `PRJobStatusList` were left out, because `ControlJobs` has no process jobs. A machine that has says so, and `MaterialFlow` does it for one. | Done |
| 171 | **A control job can be changed until it runs.** Only a queued one could be. A paused one can be now, and a running one can be told a destination that was left empty, which sends its wafers there. | Done |
| 172 | **An event says what it is about.** A data variable was read from the machine, so an event that waited or happened beside another had the other's carrier. `TriggerEventAsync` takes the values that belong to the event. | Done |
| 173 | **The variables E87 and E94 name.** Where each carrier is, what each port does and which jobs wait: `CarrierVariables` and `ControlJobVariables` make the values, for a status variable of the machine's. | Done |
| 174 | **An item that has given its memory back says so.** Reading one gave what was in the buffer by then, which is another message's. It throws, and the buffer goes back once however many threads let go of it. | Done |
| next | **The last of the standards' tables.** The variables, events and constants the two manuals print for substrates, beside the packages here. See [`HANDOVER.md`](HANDOVER.md). | Open |

## Licence

MIT. See [LICENSE.md](LICENSE.md).