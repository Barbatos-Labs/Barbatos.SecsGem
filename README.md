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
| `Barbatos.SecsGem.Catalog` | Reference data: 524 stream/function pairs, 375 data items with formats and code values - and four provenance measures, because the source documented only 119 of those pairs and says which: `Provenance` per stream for how much, `Anchoring` per stream for whose vocabulary it is, `Streams` per item for who names it, and `RivalSpellings` for the gaps the source wrote down twice under different spellings - eight of those, every one a recipe name, and reading them properly is what decided how much of stream 15 could ship. **Each rival says whether the definition it names is one the messages also use**, and four of the eight are: for those the other spelling is a live item sitting in the same body, which is a modifier and not a misspelling. Reading the relation as a verdict kept four of stream 15's pairs out for six chapters. `DetailedUnusedDefinitions` counts the 44 definitions specified with a full code table that no message names at all. Optional. |
| `Barbatos.SecsGem.Mapper` | `SecsSerializer`: C# objects <-> `SecsItem`, convention over configuration. |
| `Barbatos.SecsGem.SourceGenerators` | Roslyn generator and analyzer BSG001 behind the mapper's exact property order. Optional. |
| `Barbatos.SecsGem.Gem` | GEM (E30), both ends: the equipment's state models, host-configured reporting, alarms, remote commands, process programs, spooling - every one of its five stores with a file-backed implementation - process programs in three shapes, service programs and the spool - so a recipe a host validated survives the controller being upgraded, while the results of a service program run deliberately do not - and `GemHost`, which drives all of it from the other side. |
| `Barbatos.SecsGem.WaferMap` | Wafer mapping (E5 stream 12), both ends: map setup, the three map data formats, the transmit handshake, maps in either direction. Depends on Hsms, not on Gem. Optional. |
| `Barbatos.SecsGem.ControlPrograms` | Control program transfer (E5 stream 8), both ends - firmware rather than recipes, and the second stream here that runs entirely one way: the host inquires, sends, fetches by name, lists, aborts and asks a revision, and the machine only answers. Stream 8 is **stream 7's transfer design** for a different kind of program, which is where its two undefined items come from - `CPID` is read off `PPID`'s slot and `CPBODY` off `PPBODY`'s, so a program here is plain bytes where stream 13's payload is an encoded item. `ACKC8` has no table at all, so zero is accepted on the strength of eight defined `ACKCn` siblings and everything else is a refusal with no reason. **Both block rows are served.** The request, S8F9, because `BLKNUM` and `BLKEND` are items several streams name and stream 21 already reads them, as a `U4` and a `BOOLEAN`; the host names a block counted from one, and the reply says whether it is the last. The send, S8F7, carries no `BLKEND` and needs none: the reference writes that flag exactly where the receiver was never told a length, and S8F7 follows S8F1's `LENGTH` - so the block that brings what has arrived to the granted length is the last, and it is the one row of the stream that creates a named program. **Two stores**, the second of them durable: one file per program, written through and renamed into place, with the identifier and the revision *inside* the record, and a program sent in blocks written block by block in one atomic record when its last arrives. `AddAsync` is still the only way a program with a revision gets in, since no row carries one, and the boot program is write-only over the wire because an empty `CPID` names nothing. Depends on Hsms, not on Gem. Optional. |
| `Barbatos.SecsGem.Recipes` | Recipe management (E5 stream 15, seven rows of stream 20 and one of stream 19), both ends - the fourth stream here that runs entirely one way: the host lists namespaces, creates and deletes them, lists the recipes in one, downloads a recipe in two transactions with or without a version, uploads, deletes, renames, copies, moves between namespaces, locks with or without an owner, unlocks, asks who holds a lock, reads and sets a recipe's attribute, reads a namespace's, records who owns a recipe, selects, asks which recipe is selected, asks whether one is valid, asks how much room a namespace has left and aborts, and the machine only answers. **Twenty-three of the stream's twenty-seven pairs.** And **seven of stream 20's seventeen**: S20F9 and S20F11, the versioned download, which is where a host sets a recipe's version beside its body - the grant names the version and the send must carry the same one, and a stream 15 download clears it because a version describes the body it came with; S20F13, the upload by version, which hands a recipe back only when the version named is the one held; S20F15, which renames a recipe and moves it to another namespace in one step, so Rejected means nothing changed - the guarantee stream 15's rename and copy already rest on with the same single refusal code; and S20F3, S20F21 and S20F25, which put a recipe's **lock** on the wire - a lock column in the directory, a lock taken in an owner's name, and the one row in the reference that asks whether a recipe is locked and by whom. And **one of stream 19's ten**: S19F3, a directory whose every entry carries `TIME`, when the recipe's body was stored - the one thing no served row reports, a defined `A[16]` written as GEM writes its clock, carried by a rename, a move and a copy, and kept by the file store because it is a fact about a record a host sent. `RCPLOCK` is a flag and reads as a `BOOLEAN` off the same family the two flags below read off, and `OWNERID` is the host's own label, kept as the item it arrived as. Of stream 15's, nine need no inference at all - every field of each is a defined item - and fourteen carry one or more undefined names, served on grounds the package README gives row by row. The recipe body is `PPBODY`, **stream 7's own defined `B`** in a row whose stream 7 siblings the reference documented, so a recipe is plain bytes like a control program rather than an encoded item like a data set - and `LENGTH` can therefore be checked against what arrives. `RMACK` is defined with a table, so after three chapters of inferred acknowledgements this one is quoted. A **lock token** travels as the encoded item it arrived in, because `RCPLOCKID` is a spelling of nothing and the end that must read it is the end that wrote it. The **directory** is the row that closed the last real gap - a host could list namespaces and not the recipes in one - and its nesting came from S7F36, a served row that plays the same part in the same kind of pair: a list of entries, each entry ending in a nested list of the group that repeats. An **owner** and a **namespace attribute** are the latest two, and both went in the same way: `RCPOWNER` is named by exactly one row in the whole reference, so nothing reads an owner back and no parser depends on the format, and a namespace attribute has no set row anywhere - which is stream 21's position for an item attribute, where the value comes off the store rather than being minted. The two **flags** are the latest in, on a family measure: every one of the fifteen items the reference defines as a `BOOLEAN` is a yes-or-no flag, three of them the recipe family's own that no row names, so `RCPEXIST` and `AUTOSEL` need no slot to be read. The **validate** is the latest, on the question whether a refusal would also refuse a row already served: it was kept out because nothing declares what a recipe's attributes are, while the directory and the attribute pair list, get and set them. `VALACK` reads as an untabled acknowledgement, zero accepted, and what makes a recipe valid is the application's validator - "not confirmed" without one. The **namespace space** is the latest, on reading a refusal's own words back: it was kept out as a quantity with no unit, while the refusal named what a host compares it with - the `LENGTH` it is about to declare, which every grant here already compares with a store's room - so both figures are bytes of recipe body, and a store with a capacity reserves each grant's length so the comparison holds. The other four pairs stay out for three reasons: two need a value only the machine could produce for a host to act on - a checksum the reference never defines under any spelling, and a revision column with no name beside it - one turns on a recipe state with no vocabulary, and the revision compare adds a second revision no served row can create, list or fetch. **Two stores**, and the second outlives the process: one file per recipe, written through and renamed into place, with the namespace and identifier *inside* the record rather than in the file name - so no name a host chose is ever part of a path, a rename or a move is one atomic rewrite and a recipe never has two records. The recipes, the namespaces, the locks, the selection and when each recipe was stored come back after a power cut; a download grant does not, because a transaction in flight ends the way an interruption ends. **Read the package README on the name collision with stream 19 before wiring anything up.** Depends on Hsms, not on Gem. Optional. |
| `Barbatos.SecsGem.ItemTransfer` | Item transfer (E5 stream 21), **one end type** - every row of the stream travels either way, so there is no host half and no equipment half: both ends of a link call one registration, both declare the same eight primaries, and both need an `IItemStore`, because a process that only ever sends still has to answer a directory request. The item directory, an item's attributes - which are E39's `ATTRID` and `ATTRDATA`, so the S21F4 body is nested the way S14F2 is - the transfer request and grant, the data send, the transfer abort and the **one destructive message either of the other two transfer streams lacks**, an item delete. The payload is carried as the encoded item that arrived, stream 13's answer rather than stream 8's, because `ITEMDATA` is named by this stream alone and so has no sibling slot to read a format off. The **blocked half is served** - S21F9 and S21F11 - because this stream's own `ITEM` family defines every block of it, in seven definitions no row names, and `ITEMPART` being a `B` settles the assembly: a block is a byte slice and the whole is one `B`. The transfer status stays out on `XFRSTAT`, a status being the one undefined code with no family to read it off, and the transfer complete on `CHKSUM`. **Two stores**, the second of them durable: a record is the identifier, the type, the length and any number of attributes as fields, plus the contents as an *optional* payload - so an item listed and described but never sent is a state the disk can hold. Either end may want it, both ends calling the same registration. Depends on Hsms, not on Gem. Optional. |
| `Barbatos.SecsGem.Subsystems` | Subsystem control and data (E5 stream 18), both ends - and both ends send primaries: a host commands one sub-part of a machine, reads and writes its variables, asks its state and lists them, while the machine reports that sub-part's events and alarms. Stream 18 is GEM's own message set re-addressed by an `SSID`, so six of its eight pairs are the same capability E39's enhanced stream 2 gives by another route - this package says so, says which is firmer, and earns its place on the three things E39 does not reach: a variable write per subsystem, a list of them with their states, and the 2D code condition read. The identifier carries either reading because the dictionary defines none. Depends on Hsms, not on Gem. Optional. |
| `Barbatos.SecsGem.DataSets` | Data set transfer (E5 stream 13), both ends - and the only stream here that runs one way: the host opens, sends, fetches, lists, closes and asks after a data set, and the equipment answers out of an `IDataSetStore`. The payload is the one item stream 13 needs that the dictionary never defines, so a data set travels as the encoded item that carried it rather than as a format this library chose. **Two stores**, the second of them durable: one file per data set, and the length an open declared is written *with* the payload or not at all, because a stored length describing nothing would be a figure the machine could not stand behind - so an open ends the way an interruption ends. Depends on Hsms, not on Gem: stream 13 is no part of E30. Optional. |
| `Barbatos.SecsGem.Material` | Material status (E5 stream 3), both ends - and here both ends send: what the machine holds, time to completion, found and lost, location and transfer, status changes and movements. The carrier half of the stream is E87's and is not here. Optional. |
| `Barbatos.SecsGem.Objects` | Object services (**SEMI E39**), both streams it uses. Stream 14: `GetAttr` and `SetAttr` for one object or many, the three namelists, and the actionable half - create, delete, act. The enhanced half of stream 2: GEM's own questions addressed to one object - a command, a report binding, constants, status and data variables, alarms, diagnostics - because a cluster tool has four chambers and S1F3 has nowhere to put "which one". The protocol only; the data is your application's, behind one interface per half. Optional. |
| `Barbatos.SecsGem.Carriers` | Carrier management (**SEMI E87**): the carrier and load port objects, the seven state machines, and the actions that drive them, over all nine of E87's stream 3 transactions. States are enforced, not described - a refusal names the state that refused it. Attributes, the slot map among them, ride on stream 14. Storage locations - the places inside a machine that are not ports - are reported by S3F31 and are a stream 14 object type of their own. Survives a restart: `Capture` and `Restore`. Optional. |
| `Barbatos.SecsGem.Substrates` | Substrate tracking (**SEMI E90**): where each wafer is and what has happened to it, enforced. E90 has no messages of its own, so a substrate is an object and stream 14 is its whole wire presence. Composes with E87. Survives a restart: `Capture` and `Restore`. Optional. |
| `Barbatos.SecsGem.ControlJobs` | Control jobs (**SEMI E94**): the host's instruction to run some material - select, start, pause, abort - with every transition enforced and one job running at a time. E94 has no messages either: a job is created with S14F5 and commanded with S14F9. Composes with E87 and E90. Survives a restart: `Capture` and `Restore`. Optional. |
| `Barbatos.SecsGem.MaterialFlow` | The **joins none of the material standards makes itself**. E87 to E90: a verified slot map becomes one tracked substrate per occupied slot, forgotten when the carrier is done. E40 to E90: a job's ending reaches its wafers, so a stopped job stops the work in progress and skips what nobody got to. E87 to E94: a control job learns that the carriers it named have arrived and been agreed, which is the one transition E94 leaves to the machine and cannot see for itself. Every convention in all three is replaceable. Optional. |
| `Barbatos.SecsGem.ProcessJobs` | Processing management (**SEMI E40**): one piece of work - this material, this recipe, once - its nine-state machine, and **stream 16** at both ends: create, command, status, list, material, parameters, queue. The states and their numbers are the catalogue's own. Composes with E87, E90 and E94. Survives a restart: `Capture` and `Restore`. Optional. |
| `Barbatos.SecsGem.PerformanceFlow` | The join between the **equipment-performance standards**, which neither makes itself: one E116 module's state drives the tool's six E10 states, so a shift report is measured rather than typed in. What makes it possible is the task type - E116 records the intent E10 asks after - and the three things only a fab can say are all asked for: which module is the tool, what its task types and blocked reasons mean, and whether anybody staffed the shift. Optional. |
| `Barbatos.SecsGem.Productivity` | Equipment productivity (**SEMI E10** and **E79**): the six basic equipment states, how they roll up, and the arithmetic over them - availability, utilisation, MTBF, MTBI, MTTR, MCBF, and OEE with all four of its factors. Standby is not downtime, and every ratio comes in an operations form and a total form. The counts are the transitions, so a failure is an entry into unscheduled downtime and a repair is an exit from it into a state the tool can work in. Neither standard defines a message, so this one has no wire presence on purpose. Survives a restart: `Capture` and `Restore`. Optional. |
| `Barbatos.SecsGem.PerformanceTracking` | Equipment performance tracking (**SEMI E116**): a machine's modules, the three states that separate having nothing to do from being stopped by something, and where the time went. A block keeps the task it interrupted, so a job is charged the delay it waited through. Durations are monotonic, through `TimeProvider`. Read-only on stream 14, on purpose. Survives a restart: `Capture` and `Restore`. Optional. |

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

**Which message is which has been checked against two other implementations for what GEM needs, and
it agrees; for the material standards most of it could not be checked, and part of it does not
agree.** Of the 119 rows the reference defines, 105 could be
compared and every one is the same message. Of the 405 it only illustrates, 45 could be compared and
**18 are another message**, eight of them in stream 16. Read
[the list](src/Barbatos.SecsGem.Catalog/README.md#a-second-opinion)
before you connect `ProcessJobs`, `Carriers`, `Objects` or the exception recovery rows to a host or
a machine that was not built on this library.

**239 of the reference's 274 primaries are declared.** The other thirty-five are not "rows nobody
has got to": each is refused for a stated reason, written down once and asserted as a partition -
every refused primary appears exactly once, under the one measure that decides it.

| the measure | rows |
| --- | --- |
| the field the row turns on is undefined, and the row really does turn on it | 6 |
| some code at the far end must act on the value, and no family says what it means | 5 |
| the name's object appears nowhere else, and the reply is only an acknowledgement | 2 |
| a row this repository already serves does the same job, from a firmer source where one is firmer | 16 |
| every field reads and the job is new, but what it adds cannot be seen on the wire | 1 |
| the row describes a transaction the standard it names does not have | 4 |
| one undefined name addresses the capability, and nothing anywhere reads it | 1 |

Five of the thirty-five are gap-free, and four of those five are refused because a firmer row does
their job - so the frontier is rows whose fields cannot honestly go on a wire, and rows that would
say a second time what this repository already says. **Three measures have been retired outright**,
holding thirty-seven of these rows between them: what declaring a stream claims, two readings of one
item that differ, and a body whose nesting no served row settles. All three went the same way - by
reading their rows one at a time instead of taking the verdict - and the table also lost fourteen of
the fifteen rows that a missing addressing item used to hold. A fifth measure read that way is the
first to survive it, four rows shorter: "producer and reader" asks *which end must read the field*,
and two of its rows had none - nothing in the reference reads a recipe's owner back, and a namespace
attribute's value comes from the application rather than from the machine, which is stream 21's
position for an item attribute. A sixth and a seventh followed: "a firmer row does the job" means
the *capability* and not the body, because only three of its twenty-two rows were ever item for item
the row they cite; and "the field the row turns on" had never been asked whether the row turns on
the field at all, where only three of twelve carried it alone - and for the two flags among the
rest, the reference answers it, defining every one of its fifteen `BOOLEAN` items as a yes-or-no
flag. An eighth took the oldest refusal here - no blocked transfer, because a block number is
written by one end and read by the other - and asked whether the reference writes a block vocabulary
down somewhere else: for stream 21 it does, seven definitions deep in that stream's own `ITEM`
family and not one of them named by a row, so its blocked half is served. A ninth reading went back
to the sixth measure and asked whether its tie-break could break anything: only four of its twenty
rows cite a row the reference documented, and one of the rest - stream 20's download send - sets a
recipe version that nothing served could set. So S20F9 and S20F11 are served, the first stream 20
routes in this repository. A tenth took the eighth's question back to the field measure, at the row
it had called its clearest: S2F19's whole body `RSTC` and its reply's `RIACK` are both undefined,
and the dictionary defines both under names no row uses - `RIC`, an untabled `B[1]`, and `RAC`, OK
or Denied. A code with no table is then the machine's own vocabulary, declared in its model the way
S1F5's status form codes already are, so S2F19 is served and stream 2 with it. An eleventh asked the
same question of the rest of the field measure and moved one more: stream 20's lock status turns on
`RCPLOCK`, and a lock state is a flag, which the reference defines fifteen times out of fifteen as a
`BOOLEAN`. S20F25 is served, and S20F3 and S20F21 with it - both had been filed as duplicates of
stream 15 rows because what each adds was read back only at S20F25. The other eight answered the
question the other way, and the partition says how for each. A twelfth asked one of those eight a
fourth question - would its reason refuse a row already served? - and it did: S15F43 was refused
because nothing declares what a recipe's attributes are, and S15F4, S15F27 and S15F29, all served,
list, get and set them. So the validate is served, with the rules the application's, and the
revision compare beside it moved to the unobservable addition: every field of it reads, and the
second revision it compares against is one no served row can show. A thirteenth asked the same
question of the row that compare had moved beside: stream 20's upload by version was refused because
its reply does not echo the version, and neither does the reply to stream 20's download grant,
served because the store binds the version and refuses a send that names another. The same binding
serves the upload - the body comes back only for the version held, an empty version naming a recipe
that holds none - and the compare stays out, since a store holding one version per recipe still
shows nobody a second. A fourteenth asked it a third time, of the last row the unobservable addition
held beside the compare: stream 20's rename that also moves was refused because its atomicity hides
behind one refusal code, and stream 15's rename and copy answer with that same code and are served,
because a store that does each in one step makes "refused" mean "nothing changed". Both stores move
in one step as well - and checking that step for what it leaves behind when the disk refuses it put
right a rename that had left its attributes under a name the disk never got. A fifteenth did what
the seventh had said nobody did, for every row the firmer-row measure held: it diffed each body
against the row it cites. Stream 19's directory had been filed as stream 15's under another number,
and its reply carries a `TIME` per recipe - defined, and reported by no served row - so the stream
15 row does less and S19F3 is served, the first stream 19 route here; stream 19's upload stays,
citing stream 20's, which binds the version it hands back. A sixteenth asked the second-largest
measure the two newest questions at once, and moved the namespace space out of it: refused as a
quantity in a unit nobody states, its refusal named what a host compares the figure with - the
length it is about to declare, which the reference gives no unit either and which every grant here
already compares with a store's room. A comparison has the unit of its other operand, so S15F39 is
served in bytes of recipe body, with `RMSPACE`'s format and each grant's length reserved so the
comparison holds. A seventeenth read the block rows' own reason back - streams 8 and 13 "have no
block family of their own" - and found it named a stream where the gap was an item: `BLKNUM` is one
entry the reference leaves undefined and three streams name, and once stream 21's family reads it as
a `U4` it reads so wherever it is named, `BLKEND` reading as a `BOOLEAN` off the fifteen flags. So
stream 8's blocked request is served - the host names a block of a named program and the reply says
whether it was the last - and the one question S21F11 never had is answered by the base whose
mismatch is loud: blocks count from one, so a host counting from nought is told there is no block
nought rather than silently losing the first. An eighteenth asked where the blocked send's end is,
since "nothing tells the receiver the last block has arrived" was the reason it stayed: something
does, before the first block. Of the reference's four messages that carry a block, the two that name
`BLKEND` are the two whose receiver was never told a length, and S8F7 follows S8F1's `LENGTH` - a
declared length is an end given in advance. So S8F7 is served, the block that reaches the grant
storing the program, and stream 8 is served whole. A nineteenth asked stream 13's blocked send,
held for a payload with no format to assemble blocks of, which served row plays its part - and the
answer was its own stream's whole send. `DSDATA` is one item at S13F3, so a block of it is an item
too, carrying a run of the whole's values in the whole's format: the only assembly under which one
block is the whole, and the one S8F7 and S21F11 already are at the `B` their streams fix. Its end
is S13F1's `LENGTH` counted in values, and stream 13 is served whole. Eight of the reference's
twenty streams hold the thirty-five; the other twelve are served whole. The table, the arithmetic and the per-row reasons are
in
[`Barbatos.SecsGem.Catalog`](src/Barbatos.SecsGem.Catalog/README.md#what-this-repository-does-not-serve-and-which-measure-decides-it).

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
| 20-26, 28-37 | **The standards that are behaviour.** E87 carriers, E90 substrates, E94 control jobs, E40 process jobs, E116 performance tracking, E10 and E79 productivity; the four joins between them, in `MaterialFlow` and `PerformanceFlow`; `Capture` and `Restore` across all six state machines; E87's half of stream 3 completed. Two refused on measurement: stream 17 and E88. | Done |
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
| next | **The thirty-five refused primaries**, re-read one measure at a time. The largest is "a firmer row does the job"; see [Coverage](#coverage-and-what-is-not-here) above and [`HANDOVER.md`](HANDOVER.md) for where to start. | Open |

## Licence

MIT. See [LICENSE.md](LICENSE.md).