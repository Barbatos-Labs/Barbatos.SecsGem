# Barbatos.SecsGem - working agreement

A family of NuGet packages implementing SECS-II (SEMI E5), HSMS-SS (E37) and GEM (E30) for
.NET 8/9/10. Everything here is a **library**: the public API is the product, and a careless
signature is a breaking change in somebody's fab.

## Repository map

```
src/          twenty-seven shipping packages, one folder each (+ README.md, API-REFERENCE.md)
src/Shared/   compile-linked source, not a package: the serialization hub registration, and the
              durable record directory seven stores in five packages keep their files with
samples/      equipment (passive), host (active), transcode CLI
tests/        one xUnit project per package + IntegrationTests
benchmarks/   BenchmarkDotNet
build/        package icons, strong-name key (git-ignored), the package smoke test
assets/       SML/JSON conformance fixtures
```

## Layering - do not break this

```
Core  <-  Hsms  <-  Gem
            ^----  Subsystems (E5 stream 18, and nothing else. Both ends send primaries, and the
                               two sets are DISJOINT - six and two - so the routing table cannot
                               catch a machine that declares the wrong one; a test does. Six of
                               its eight pairs are GEM's own rows re-addressed by an SSID, which
                               is the same capability Objects serves on the enhanced half of
                               stream 2 by an OBJSPEC: serve one or the other, and E39's is the
                               firmer of the two because S2F49/F50 are definitions where every
                               stream 18 row is representative. SSID and SSSTATE are defined
                               nowhere; SubsystemId carries both readings of the first, and the
                               second is written as text and says so.)
            ^----  Recipes    (E5 stream 15, seven rows of stream 20 and ONE of stream 19, which
                               is also called "Recipe Management", uses all twenty of the same
                               function numbers and means different transactions: S15F11 verifies
                               where S19F11 deletes, and S20F11 sends. Stream 19's one is its
                               TIMED DIRECTORY, S19F3, and a test says no other stream 19 route
                               is declared: S19F4 is S15F4's directory with RCPREV in RCPVER's
                               slot and a TIME - defined, an A[16], GEM's clock item - that no
                               served row reports for a recipe, so S15F3 does less. The time is
                               when the body was stored: every send sets it, a rename, move or
                               copy carries it as the version is carried, and the file store
                               keeps it, because it is a fact about a record a host sent - the
                               spool's oldest-message timestamp is the precedent - and never the
                               restart's, so an older directory reports none. Stream 20's seven are its
                               LOCK rows, its VERSIONED download and upload, and its RENAME THAT
                               MOVES. The lock rows are S20F3,
                               S20F21 and S20F25: RCPLOCK is a flag and reads as a BOOLEAN off the
                               family RCPEXIST does, OWNERID is the host's own label read back only
                               by a host, LOCKID is RCPLOCKID's slot - so S20F25, the one row in
                               the reference that asks whether a recipe is locked and by whom, is
                               served, and the two whose additions only it read back are no longer
                               duplicates. S20F26 hands the token back: it is the recovery path the
                               lock never had. The download is S20F9 and S20F11: S20F11 is one of the only two
                               rows anywhere that set a recipe version beside a body, so stream
                               15's download does less rather than the same, and the tie-break
                               that refused it needed a FIRMER row where both are illustrated. The
                               grant binds the version and the send must carry the same one.
                               The upload is S20F13, refused because S20F14 does not echo the
                               version - true of S20F10 too, and the same binding answers both:
                               the body comes back Accepted only for the version the machine holds,
                               and an empty RCPVER names a recipe holding none, as S15F4 reports it.
                               The move is S20F15, refused because its atomicity hides behind
                               RMACK's one refusal code - as S15F19's and S15F21's would, the same
                               code, and both are served because the store renames or copies in one
                               step. Both stores move in one step too, so Rejected means nothing
                               changed, and a move within one namespace is the rename exactly.
                               S20F17 and S20F33 stay out the other way: every item defined, item
                               for item the S15F13 and S15F15 this package already serves - two
                               stream numbers, one capability, serve one or the other.
                               Twenty-three of twenty-seven pairs. Nine have a primary and a reply made
                               entirely of defined items - which is what overturned chapter 42's
                               sweep of this stream into stream 19's refusal, since stream 19 has
                               none and provenance is not a veto. The body is PPBODY, stream 7's
                               own defined B in rows the reference documented, so a recipe is plain
                               bytes like a control program and LENGTH can be checked against what
                               arrives. RMACK is defined WITH a table, so the enum's Other is
                               honest the way GRANT's is. The other FOUR carry one undefined name
                               each and were refused for six chapters on the rival measure, which
                               reports a relation and was read as a verdict: RCPIDNEW, RCPSPECDST
                               and RCPIDDST each extend a name that is IN THE SAME BODY two
                               positions earlier, and RCPLOCKID is a lock token the machine mints
                               and reads back, carried as the encoded item. THREE more went in on
                               a shape rather than on an item. S15F36 is the current recipe, two
                               items and no acknowledgement, and the sibling a nesting comes from
                               need not be in this package - S7F6 is an identifier and a second
                               field, flat. Its RCPVER is carried untouched, because a version is a
                               label a host prints - and so is the OWNER now, for a sharper reason
                               than the one that kept it out: nothing in the reference reads an
                               owner, RCPOWNER being named by exactly one row. The DIRECTORY is the third
                               and it retired the measure: S15F4 is a list of entries whose last
                               column repeats, which is S7F36 exactly - the formatted process
                               program directory, served here, entry by entry its row's items in
                               order and then a nested list. Every item of S15F4 was already
                               carried in the package, so the nesting was all that was left. TWO
                               more came in when producer and reader was read row by row - the
                               OWNER above and the NAMESPACE ATTRIBUTE, whose refusal said the
                               machine would mint a value no row sets, where stream 21's item
                               attributes have no set row either and the value comes off the store.
                               ONE more thing came out of reading the firmer-row measure, and it
                               is about this package rather than about the reference: S19F7 and
                               S20F11 are the ONLY two rows anywhere that carry a recipe version
                               beside a body, so nothing served sets one and every RCPVER this
                               package sent was a zero-length item. Both stores hold one now,
                               through their own door - stream 21's position for an item
                               attribute, and durable in the file store because a version tracks
                               a body a host sent where a namespace attribute is configuration a
                               start-up puts back - and through S20F11 itself since it was
                               served, where a stream 15 send clears it: a version describes a
                               body, and the new one came without one. TWO more came in when "the field the row turns
                               on" was read for whether the row turns on the field at all: the
                               EXISTENCE question and the AUTO-SELECT flag, whose RCPEXIST and
                               AUTOSEL read as BOOLEANs off the fifteen the reference defines -
                               every one a yes-or-no flag, three of them this family's own that no
                               row names. ONE more came in when a refusal was asked whether it
                               would refuse a row already served: the VALIDATE, kept out because
                               "nothing declares what a recipe's attributes are" while S15F4,
                               S15F27 and S15F29 list, get and set them. VALACK reads as an
                               untabled *ACK, zero accepted, and what makes a recipe valid is the
                               application's validator - "not confirmed" without one. ONE more
                               came in when a refusal's own words were read back: the NAMESPACE
                               SPACE, kept out as "a quantity with no unit" while the refusal named
                               what a host compares it with - LENGTH, bytes here, and compared with
                               a store's room by every grant already served. RMSPACE gives the U4,
                               and a store with a capacity reserves each grant's length. The four
                               still out are refused three ways and the README gives them row by
                               row: one turns on a field nothing defines, two need a value only
                               the machine could produce - a checksum it must RECOMPUTE and a
                               column with no name beside it - and the revision compare adds a
                               second revision no served row can show.
                               Only stream here with a TWO-LEVEL space, so the store checks the
                               namespace at the grant AND at the send, and refuses to delete one
                               that still holds recipes - and the only one with a LOCK, whose
                               every consequence is the store's invention because E5 defines the
                               transaction and never says what it prevents.)
            ^----  ControlPrograms (E5 stream 8: stream 7's transfer design applied to firmware
                               rather than recipes, which is where its two undefined items come
                               from - CPID is read off PPID's slot and CPBODY off PPBODY's, so the
                               body is plain bytes here where stream 13's is an encoded item. The
                               blocked REQUEST, S8F9/F10, is served: BLKNUM and BLKEND are ITEMS,
                               named by several streams, and S21F11 already reads them as a U4 and
                               a BOOLEAN - "stream 8 has no block vocabulary of its own" was a
                               claim about a stream. The host names a block, so where counting
                               starts matters here as it never did at S21F11; the stores count
                               from ONE, the base whose mismatch is loud. The blocked SEND, S8F7,
                               is served too, and carries no BLKEND because it needs none: the
                               reference names that flag only where the receiver was never told a
                               LENGTH, and S8F7 follows S8F1's - so the block that brings what has
                               arrived to the granted length is the last. It is the stream's one
                               row that creates a named program. GRANT agrees with Material's
                               enum member for member and a test says so; ACKC8 has no table at
                               all, so zero is accepted - read off eight defined ACKCn siblings -
                               and everything else is a refusal with no reason.)
            ^----  ItemTransfer (E5 stream 21, and nothing else. ONE end type, because every row
                               travels either way - the second such type here after stream 4's
                               MaterialHandoff - so one registration, the same eight primaries in
                               both routing tables, and a store at both ends: a process that only
                               sends still answers a directory request. Three inferences, each by
                               a route already in use. ITEMDATA is the encoded item that arrived,
                               stream 13's answer rather than stream 8's, because stream 21 is
                               nobody's copy and there is no slot to read a format off. The S21F4
                               body follows S14F2's nesting, since ATTRID and ATTRDATA are E39's
                               and Objects already writes them that way. ACKC21/ABTACK/DELACK have
                               no tables, so zero is accepted off 41 of the reference's 42 tabled
                               *ACK items - the exception, CPACK, names a bad parameter rather
                               than a refused message. LENGTH has no units anywhere, so the store
                               reports a value count and says so, and ToString does not print
                               "bytes". The BLOCKED half is in - S21F9 and S21F11 - because this
                               stream's own ITEM family defines the whole of it and no row names
                               any of it: ITEMPART a B, ITEMPARTLENGTH, ITEMPARTCOUNT, ITEMINDEX
                               and ITEMLENGTH U4s, ITEMACK a B[1], ITEMERROR a U1. ITEMPART being
                               a B settles the assembly: a block is a byte slice and the whole is
                               one B, so the blocked half carries byte strings where S21F7 carries
                               any item. Blocks arrive IN ORDER and the first one sets the base,
                               both this store's rules and the first forced - no row carries an
                               offset. S21F13 stays out on XFRSTAT, a status with no family, and
                               S21F19/F20 on CHKSUM, the one undefined value that cannot be
                               carried opaquely. Every figure is pinned in
                               SecsCatalogStream21Tests.)
            ^----  DataSets   (E5 stream 13, and nothing else: one of two streams here whose every
                               primary is the host's, stream 8 being the other, so the host end
                               declares no message at all.
                               Its payload item DSDATA is defined nowhere, which is why a data set
                               is carried as the encoded item rather than as a chosen format. The
                               blocked send, S13F9/F10, is served by reading a block off the
                               stream's OWN whole send: DSDATA is one item at S13F3, so a block is
                               an item too, carrying a run of the whole's values in the whole's
                               format - the only assembly under which one block IS the whole, and
                               the one S8F7 and S21F11 already are at the format their streams fix,
                               a B. Its end is S13F1's LENGTH counted in values, which is how
                               ItemTransfer reads the same item. The stores join blocks at the
                               level of the encoding - headers added, bodies end to end - and never
                               decode one.)
            ^----  WaferMap, Material, Objects   (E5 streams 12 and 3, and E39's two - stream 14
                                                 plus the OBJSPEC half of stream 2, S2F49-S2F64;
                                                 all three deliberately not on Gem, so the
                                                 enhanced commands' control-state gate is the
                                                 application's and says so)
                                 ^-- (Objects also serves stream 1's ONE E39 row, S1F19/F20, whose
                                     items are stream 14's - so it is E39's and not GEM's, and Gem
                                     must not depend on this package. Worth serving beside S14F1
                                     rather than refusing as a duplicate because S1F20 carries
                                     ERRCODE and ERRTEXT where S14F2 carries no acknowledgement at
                                     all: it is the only attribute get in the reference that can
                                     say why it failed.)
                                 ^-- Carriers, Substrates, ControlJobs, ProcessJobs
                                     (E87, E90, E94, E40, on Objects: their attributes are
                                     stream 14; E90 and E94 have no messages of their own -
                                     the catalogue's stream 17 "control job" rows are an
                                     extrapolation of stream 16, see Catalog's README - E87
                                     borrows S3F17, and E40 has stream 16 of its own)
                                            ^-- MaterialFlow   (the E87-E90, E40-E90 and
                                                                E87-E94 joins)
                                 ^-- PerformanceTracking  (E116, on Objects and on nothing else
                                     here: not a material standard, no messages, and no mapping
                                     onto E10 - that one is the factory's to make, not ours)
            ^----  Productivity   (E10 + E79, on Hsms for one thing: the container's TimeProvider.
                                   No messages, no items, no object type - these two standards
                                   define measurements, so there is nothing to put on a wire.
                                   Deliberately NOT on PerformanceTracking: see below.)
                       ^-- PerformanceFlow  (the E116-E10 join, on PerformanceTracking and
                           Productivity)
  ^-- Serialization.{Sml,Json,Xml,Ini}
  ^-- Mapper  <-- SourceGenerators (analyzer only)
```

**Two join packages**, `MaterialFlow` and `PerformanceFlow`, and they are the only packages here
that depend on several standards. The rule both keep: **none of the standards a join package joins
may depend on another.** A join lives in its own package precisely so the standards it connects
stay usable apart, and so the conventions it has to invent are visible in one place instead of
buried in whichever package got there first. A new join between standards one of them already
joins goes **into that package**, not into a new one - `MaterialFlow` holds three.

A join package also owns the lock order between the managers it connects, because that is a fact
about the pair and about nothing else. Every manager in this repository raises its events inside
its own lock and says so. So a bridge may listen to **one** of the two it joins, never both: one
that listened to both would hold each manager's lock while taking the other's, in two orders, from
two real threads. The direction that listens is the one whose trigger nothing outside can see;
the other direction is methods, which hold no lock when they begin.

- `Core` must never reference a socket, a pipe transport or `Microsoft.Extensions.*`.
  Its only third-party dependency is `CommunityToolkit.HighPerformance`.
- A new format is a new assembly implementing `ISecsFormatReader`/`ISecsFormatWriter` plus an
  `AddSecsXxx()` method. **If adding a format edits `Core`, the design is wrong.**

## State that outlives the process

Every state machine here - E87's carriers, E90's substrates, E94's and E40's queues, E116's modules,
E10's buckets - has `Capture()` and `Restore()`. Two rules hold across all six, and a new one must
keep them:

- **The snapshot is faithful; the judgement is in `Restore`.** The record says what was true,
  including the states a restart will not claim again. Putting the filtering in `Capture` would hide
  the rules in the file instead of in testable code.
- **What a host told the machine comes back; what the machine observed does not.** A reboot does not
  change what anybody asked for, and it says nothing about where the material is now. There is
  exactly one exception, E90's wafer positions, because nothing can re-sense them - and it is
  documented as an exception rather than left to be found.

Three corollaries worth stating because each has a test: a snapshot **does not invent hardware**
(ports and modules come from configuration, so unknown ones are reported and skipped); anything that
was **in progress ends the way an interruption ends**, never the way it started; and `Restore`
**raises nothing**, because a host hearing those as transitions would believe the machine had just
made them. What was not restored as recorded comes back in the report's `Adjusted`.

Where the time a machine was switched off goes is the standard's answer, not a house style: E10
charges it to a bucket the caller names, because every E10 ratio divides by some sum of them, and
E116 charges it to nothing and hands it back, because its three states have nowhere honest to put
it. Both are written down in those packages' READMEs.

**The GEM spool is not one of these, and is already durable.** A spooled report is not state the
machine is claiming about itself; it is a message it owes a host, so it survives a restart through
an implementation rather than through a snapshot - `GemFileSpool` writes one record per message,
write-through and renamed into place, adopts what it finds on reopen, and reports
`SpoolStartTime` as the oldest held message's own timestamp rather than the restart. An application
that keeps its own store writes an `IGemSpool` instead; that interface and `GemSpooledMessage` are
the whole contract. Do not add `Capture`/`Restore` to a spool - it would be a third mechanism over
two, duplicating the drain and refill `IGemSpool` already has. The Gem README's *"A spool that
outlives the process"* heading introduces this, and is not an open gap.

**`RecipeFileStore` is the second of those, so it is a pattern now and not an exception**: a store
is durable through an implementation, and gets no snapshot pair either. What it added is a rule the
spool had no need of - **identity belongs inside the record, not in the file name.** A spooled
message is the machine's own; a recipe is named by the host, and `RCPID` is an `A[n]` that nothing
constrains. So a file name is a sequence number and nothing else, which buys two things at once: no
name a host chose is ever part of a path, so `CON`, `../escape` and two identifiers differing only
in case are three ordinary recipes rather than three defects; and because the name says nothing
about which recipe the file holds, a rename is **one atomic rewrite** where moving a file would be
two operations with a window between them, and a recipe can never have two records for a later start
to choose between. Reach for this whenever a durable store keys on something the far end chose.

**And the three rules above apply to a store and not only to a state machine.** The one that bites
is the second: a download grant is a transaction in flight, so nothing is written for it and
`GrantedCount` is zero on every open - an S15F5 answered and an S15F7 that never came ends the way
an interruption ends, and the host asks again. Everything else there is what a host told the machine
and comes back: the recipes, the namespaces, the locks and the selection. The judgement stays in the
reading rather than the writing, too - a lock or a selection naming a recipe that is no longer on
the disk is dropped on adoption, where filtering at the write would have hidden the rule in the
file.

**Every store here that keeps what a host sent is durable now, and the mechanism is one file:
`src/Shared/DurableRecordDirectory.cs`.** Eight of them in five packages: streams 8, 13, 15 and 21
have one apiece, stream 7 has three, and stream 2's service programs are the eighth. Nothing a host
sends this library is held only in memory any more, which is a claim worth keeping true - the next
store added to this repository is the one that breaks it.

**Service programs are where the rule about what comes back had to be applied to something the
machine made.** The text is `SPD`, which the reference *defines*, so it is text a host wrote and the
record keeps it. The **results of a run are not written down at all**: a result is what the machine
produced by running code, and a restarted machine has run nothing, so answering S2F9 out of a file
would be claiming a run that never happened - the host sends S2F7 again, and the program is there to
run. The in-memory store already made the smaller version of that argument, clearing a program's
results when the program is replaced because they are the output of code that is no longer there; a
restart is the same argument one step further. And the `Run` delegate is not durable either, for a
different reason: it is not state but the machine's own wiring, supplied on every start like the
directory. What they share is a mechanism rather than a rule -
write through under a temporary name, commit with a rename, name the file by a sequence number
alone, adopt the directory on the next construction. It is **shared source and not a package**
because no one of the five may depend on another: the four transfer packages sit side by side on
Hsms and a machine serving recipes must not drag in GEM, so the only package all of them could take
it from is the transport, which has no business holding a file format.
`SecsSerializationRegistration` is the same arrangement for a related reason. The argument for
sharing rather than copying is not taste either - the first draft of `RecipeFileStore.TryDelete`
caught `IOException` where `GemFileSpool`'s catches `UnauthorizedAccessException` too, which is a
read-only file throwing out of a transaction in one store and not the other.

**The spool shares the bottom half of it and not the top, which took two re-reads to get right.**
The structural argument holds and always did: a spool is a queue with an order, a head, a capacity
and an overflow policy that never parses a record to know what it holds, where the seven keyed
stores parse every record on the way in because the key is inside it. So **the record format stays
the spool's own** - a twenty-four byte header, its own reader - and none of the field-and-tail layer
is any use to it. What that argument never covered is the **atomic write and the directory scan**,
which are identical, and which the spool duplicated for two chapters. It takes `Records()`,
`PathFor`, `Delete` and `WriteAtomicAsync` now, and is eighty lines shorter for it. The line to draw
is therefore: **the disk mechanics are shared, the record format is not.**

The move cost exactly what the previous re-read said it would, which is why that paragraph was worth
writing down: `GemFileSpool.PartialExtension` is `.spooling` and **public**, so the shared directory
took an optional `partialExtension` parameter rather than the constant being changed. One
consequence is visible on a disk and nowhere else - a partial is named by appending, so it reads
`<sequence>.spool.spooling` where it used to read `<sequence>.spooling`. Both shapes are swept,
because the sweep is a pattern on the extension, and a test covers each: the older one is what a
directory written by an earlier version of this library contains.

**A record is a list of fields and an optional payload, which is what lets one format serve four
stores.** A control program is an identifier and a revision, a data set a number and a declared
length, a recipe a namespace and an identifier, an item an identifier, a type, a length and any
number of attributes - no fixed header fits all four, and a count plus length-prefixed fields fits
each. A field's meaning is its position, which is what a SECS-II body is. The **tail** is the one
field written straight from the caller's memory rather than copied in beside the others, and whether
a record has one is in the header - so stream 21 can tell an item that was listed from one whose
contents are empty.

**What each store writes down differs, and in every case the question is which end said it.** The
grants (stream 8's single anonymous one, stream 21's per item) and stream 13's open are transactions
in flight, so none of them is written. Stream 13 went further and is the sharpest case: between an
S13F1 and the data there is **a declared length and no data set**, and that length is written *with
the payload or not at all*, because a record whose length field disagrees with its own payload is a
machine reporting S13F16 figures it cannot stand behind. Where a store is deliberately tidier than
its in-memory sibling - `DataSetFileStore.CloseAsync` forgetting the declaration, `Count` being what
is on the disk - it says so and no host can see the difference.

**And two of the three found something the stream cannot do.** Stream 8 has **no row that gives a
program a revision**: S8F3 is anonymous and S8F7, which names one, carries no `SOFTREV`, so a
control program with a revision can only come from the store's own `AddAsync`. (This sentence said
"no row that names a program" until S8F7 was served - true of the rows served then, and not of the
stream.) Stream 21 has no row that sets an **attribute**: S21F3 only asks. So `AddAsync` on those
two is not the convenience `Add` is on the in-memory stores - it is the only door, and a durable
store without one could serve only what was already on the disk. Which is also why the equipment
sample seeds through the store API and asks first: a seed that overwrote what the last host left
would make the durability pointless.

**Stream 7 has three stores, and on a disk their records are indistinguishable - so the extension
is load-bearing.** A plain program, a formatted one and a matrix are each an identifier and a
payload, which is why the records carry `.processprogram`, `.formattedprogram` and `.matrix`: a
store pointed at the wrong directory then finds **nothing** rather than finding somebody else's
recipes and answering S7F5 with them. That is the matrix chapter's separation - a duplicate body
separates the stores rather than refusing the rows - carried onto the disk, where the same mistake
is available again and quieter. One directory per store is still the recommendation, because the
sweep of unfinished writes is directory-wide; sharing one is tested and safe at start-up.

**Two more things stream 7 settled.** Its grant is **computed, not remembered** - `InquireAsync`
answers from what is held - so unlike every other store here it has nothing in flight for a restart
to end, and a machine that comes back says `AlreadyHave` for a recipe it still has. And a
**formatted program is written down as the body S7F23 carries**, through the codec that already
writes it for the wire: the in-memory store's remarks had said structure would be *easier* to
persist than bytes, and it is the other way round - bytes are one field and a payload, where
structure needs a nesting, so the honest format for structure is the one the standard already
defines. The alternative was a second format for the disk, kept in step with the first by hand.

**And writing a second implementation is what finds a code nothing ever sent.** `ACKC7` code 3 is
`MatrixOverflow`, the one code in that table belonging to the matrix rows rather than the plain
ones; the member had been in the enum since the sweep that matched every enum to its table, and the
in-memory matrix store answered the generic `PermissionNotGranted` at capacity, so nothing in the
repository ever sent it. Both stores answer it now and a test drives it over the wire. The rule
that found it is the mirror of the reserved-code one: **compare what a new implementation answers
with what its sibling answers, member by member**, because a member nothing sends passes every
comparison of an enum against a table.

## Non-negotiables

- **.NET 8, 9, 10 only.** Never add `netstandard` or a `net6`/`net7` shim. TFMs come from
  `$(BarbatosTargetFrameworks)` in `Directory.Build.props` - never hard-coded in a `.csproj`.
  `net11.0` lands there once the SDK is installed.
- **No obsolete I/O.** No `BinaryFormatter`, no blocking `NetworkStream`, no `byte[]`
  allocation that can land on the Large Object Heap. Socket async, `System.IO.Pipelines`,
  `System.Threading.Channels`, `Span<T>`, `ReadOnlySequence<byte>`, `ArrayPool`.
- **Timers go through `TimeProvider`.** A test that waits on a wall clock is a flaky test.
- **C# 14, three runtimes.** Compiler-only features are fine everywhere; a type that ships with
  the runtime (`System.Threading.Lock`) needs `#if NET9_0_OR_GREATER`.
- **No `InternalsVisibleTo`.** If a test needs internal behaviour, that behaviour becomes
  documented public API, or the test goes through the public surface.
- **Public API discipline.** XML docs on every public member, `<remarks>` for the *why*; new
  types are `sealed`; a rename keeps the old member as `[Obsolete]`.
- **Central Package Management.** Every version lives in `Directory.Packages.props`.
- `.editorconfig` is the style authority, including the MIT header on every new `.cs` file.

## Build and test

```
dotnet build Barbatos.SecsGem.slnx
dotnet test tests/Barbatos.SecsGem.Core.UnitTests -f net10.0
```

Run one target framework at a time.

**And run it on Linux as well as Windows**, because CI has a leg on each and the suite was green on
one and red on the other. Two things were hiding there. The JSON writer passed `Utf8JsonWriter`'s
host newline through, so the committed fixtures matched only the machine they were written on -
while `SecsWriteOptions.NewLine`'s own remarks said it existed to stop exactly that, and the
fixtures are older than this repository's git history. And a file-store test from chapter 70 made
the disk refuse a delete by holding the file open, which Windows honours and POSIX ignores. A test
that needs a refusal from the platform asks for it in the platform's own terms, probes that it got
one, and **skips rather than passes** where it cannot - an administrator deletes from a read-only
directory, and a container usually runs as one.

Before implementing against a stream, ask the catalogue how firm it is -
`SecsCatalog.TryGetStream(n, out var s)` then `s.Provenance` - and say so in the package's docs
rather than implying the standard was quoted. Then ask `s.Anchoring`, which is the question that
has actually decided the last several chapters: of the names the stream uses, which are its own and
which are borrowed, and are its gaps its own or the whole reference's. A **shared** gap is a
vocabulary the source never wrote down, so leave those rows alone - and **check what that means
before believing it**, because `Anchoring` measures the names the MESSAGE ROWS use: stream 21's
block names are shared gaps and its own `ITEM` family defines the whole transfer anyway, in seven
items no row names, so its blocked half is served - and since an item name is the reference's and
not a stream's, that reading reaches every row naming those items, which is how stream 8's blocked
request came in after it. An **own** gap is a hole in one row, so carry the field untouched and say
so.
And `i.Streams` on an item answers the other direction: one named by a single stream has nothing to
check against, and one named by several usually has a package here serving it already, which a test
must then agree with.

Then ask `s.RivalSpellings`, which is the newest measure and the one that changes what a gap means.
A gap with no rival is a field the source never wrote down, so carry it untouched. A gap **with** a
rival is a field the source wrote down under another spelling - and the next question is the one
that took six chapters to ask: **`IsDefinitionUsedElsewhere`.** Four of the reference's eight rivals
name a definition the messages THEMSELVES use, and in three of those the definition sits in the same
body two positions earlier: that is a **modifier, not a misspelling**, and its format is read off
the row rather than chosen. Only a rival whose definition nothing names is a second spelling of one
field, and even then the question is whether the two readings **differ** - `RCPIDNEW` has both
relations at once and both of its candidates are an `A[n]`, so the rivalry puts no byte in doubt. A
SECS-II body is positional; item names never travel, so a wrong spelling mislabels a comment.
The measure has exactly **two textual relations**, anagram and prefix in either direction, and it
is blind in two directions because of it. A definition that extends a used name at the *front* is
invisible: `SPACK` against `RSPACK` is a suffix pair and the measure reports nothing. So is a
**tail-divergent twin**, a used name and a definition sharing a long stem and then parting, where
neither is a prefix of the other - there are **ten** of those, seven of them recipe names, and they
were read for several chapters as keeping seven of stream 15's pairs out, because `RCPATTRVAL`
against `RCPATTRDATA` and `RCPOWNER` against `RCPOWCODE` are readings that DIFFER: a list against
text, text against a BOOLEAN. **Both of those are still true and only the second is still a
reason.** A twin's two readings matter when something has to CHOOSE: `RCPOWNER` travels host to
machine and the machine must parse it, where a recipe attribute is set by a host and read back by a
host, and a SECS-II item carries its own format - so the value goes back as the item it arrived as
and neither reading is picked. S15F27 and S15F29 are served on that, and the measure is retired.
Ask `i.Streams` as well, which is what found the front-extension one. There are eight rivals in
twenty streams and every one is a recipe name, which is why stream 15 ships twenty-three pairs
of twenty-seven and why it shipped only nine for six chapters.

`Provenance.DetailedUnusedDefinitions` is the companion:
44 definitions carry a full table of values and no message names them, so a capability being
**specified** in the reference does not mean anything can carry it.

**And when a refusal quotes a statistic, ask what it was measured over.** Stream 15's rested on a
real figure: of the thirty pairs where the dictionary defines a name and that name plus a suffix,
only thirteen keep the format, which is worse than a coin flip. But **exactly one of those thirty is
ever named by a single message** - `SV` and `SVNAME`, in S1F8 - and it keeps its format. The
statistic is about names that never stand beside each other, where a format has to be guessed from
the dictionary instead of read off the row, and all three of stream 15's cases stand beside their
base. A figure can be true of its population and silent about the case in hand.

**An undefined field may be carried opaquely when the end that must read it is the end that produced
it.** That is what let stream 15's lock in: a lock token is minted by the machine in S15F24 and
handed back to it in S15F25, so nothing in between needs to know what it is - the same shape as
`DSDATA` and `ITEMDATA`, which are the sender's own data stored whole.

**And the rule's hard half is "must read", not "crosses" - which is what reading it row by row
found.** It had been applied as refusing any undefined field that travels from one end to the other,
and it kept S15F49's owner out on exactly that: the host chooses a format the machine would have to
parse, and `RCPOWNER`'s two readings differ as sharply as any pair in the reference - a name against
`RCPOWCODE`, a defined `BOOLEAN` no row names. Both halves are still true and neither is the reason,
because **`RCPOWNER` is named by exactly one row in the whole reference**. No message asks who owns
a recipe and E5 never says what owning one prevents, so there is no parser anywhere whose format the
host's choice could break; the store keeps the item that arrived and the application decides what
ownership means, which is the recipe lock's own position. The same question served S15F51: a
namespace attribute has no set row, which had been read as "the machine would mint the value", and
stream 21's item attributes have no set row either - `Barbatos.SecsGem.ItemTransfer` serves that get
with the value coming off its store as an item the application put there. **So ask what would have
to read the field, and whether anything in the reference ever does** - a field nobody reads is the
sender's own data however it travels. What the measure keeps is the rows where some code must *act*
on the value: a checksum both ends compute, and a column whose name is not on the wire. A block
number the receiver orders by and a quantity a host does arithmetic with were the other two, and
each turned out to be readable. Stream 7 is the control - its three verify rows send the whole body
and compare bytes rather than a checksum, and all three are served.

**A capability whose other half is the store's API is this repository's normal shape.** Stream 8 has
no row that gives a control program a revision, stream 21 none that sets an attribute, stream 15
none that either sets a namespace attribute or reads an owner back. The first two were already
served that way; the third pair is two more, and the asymmetry between them is worth keeping in
mind: the owner has the WRITE on the wire and the read in the store, the namespace attribute the
other way round.

`IsEntirelyRepresentative` is true for nine streams and three of them are implemented here, so it
is not a veto: check the stream against the item dictionary and against its standard's subject
matter, and record which check it passed. Stream 17 is the one that failed both - **as a stream,
which is the trap, because stream 17 is not one thing**: four of its seven primaries are the control
job extrapolation those checks are about, and the other three are a data collection plan and two
tracing rows whose every item is defined. A verdict about a stream does not reach the rows that are
not what the stream is about, so re-read it per row. And provenance
alone is not a verdict either - stream 15 was swept into stream 19's refusal on a shared figure and
the dictionary overturned it, and two more refusals have been reopened since.


**The seventh chapter went at the largest measure left and found it had never been checked against
an item** - which is the retired stream measure's fault happening again one measure along. "A
firmer row does the job" held twenty-two and holds sixteen, and of the twenty-two exactly THREE were
item for item the row they cite, three more differing only by a name the dictionary spells twice.
So the measure means the CAPABILITY and not the body, and each row's additions have to be read on
their own: one a host cannot read leaves it standing, one a host CAN read means the cited row does
*less*. Two rows went that way, to the unobservable addition, and both have since been served. **So before refusing a row as a
duplicate, diff the two bodies** - the measure that sounds the most mechanical here was the one
nobody had measured. It is still the largest, at sixteen.

**The sixteenth chapter did what that sentence asked, for all seventeen rows the measure held.**
Seven are the row they cite item for item, or differ only by a name the dictionary spells twice;
S17F9 shares S2F23's primary and differs in the reply; seven add something the partition had
already argued about. And two added a column **nobody had read**. S19F4 is S15F4's directory with
`RCPREV` in `RCPVER`'s slot and a `TIME` - not a gap at all, an `A[16]`, the item GEM's clock row
carries - which no served row reports for a recipe; so S15F3 does less and S19F3 is served, **the
first stream 19 route here**. S19F6 echoes the version beside the body, so S15F9 does less too -
but S20F13 binds the version a host names to the one held, so S19F5 adds only a round trip and
cites S20F13 now. **So a refusal filed as "the same rows under another number" is a claim about
every row's body, and has to be diffed per row** - stream 19 had been read as stream 15 spelled
differently since the addressing measure fell, and one of its replies is not.

**The seventeenth chapter asked the second-largest measure the two newest questions at once, and
the namespace space left it.** Producer and reader held S15F39 as "a quantity with no unit that a
host does arithmetic with" - true, and the sentence named the arithmetic: the host compares the
space left with the size of what it means to send. **A comparison has the unit of its other
operand**, and the other operand is `LENGTH`, read here as a `PPBODY`'s byte count. Question four
finished it: `LENGTH` has no unit in the reference either, and every grant this repository serves
compares a declared one with the room a store has - `PPGNT` "No space" at S7F2, `GRANT` "No space
available" at S8F2 and S21F2, and S15F6 itself - so "nobody sets the unit" refused four served rows.
Question three gave the rest: the RM family's unused `RMSPACE` is a `U4`, and its unused `RMGRNT`
names the refusal the figure exists to predict, "Denied - insufficient space". So both figures count
bytes of recipe body, and a store that reports them **reserves each grant's length**, which makes
the host's comparison a promise the machine keeps. The other eight stayed: a block number the
receiver orders by, a checksum it recomputes, a column with no name beside it. **So when a refusal
names the arithmetic, ask what the number is compared with** - the other operand may already carry
the answer the refusal said was missing.

**The eighteenth chapter read the block rows' reason back and found it named a stream where the
gap was an item.** "Streams 8 and 13 have no block family of their own" kept S8F7, S8F9 and S13F9
for nine chapters after stream 21's family let its own blocked half in - and `BLKNUM` is not stream
21's: it is one entry the reference leaves undefined and three streams name, so the `U4` that S21F11
reads it as is the reading wherever it is named. **One item does not mean two things in one
repository**, which is why `GRANT` is asserted to agree across three packages; the rule had simply
never been applied to an item nobody defines. `BLKEND` was never stream 21's either - it reads as a
`BOOLEAN` off the reference's fifteen flags, which no stream owns. So S8F9 went in, the host asking
for a block of a NAMED program with the end in the reply, and it left one question S21F11 never had:
**where counting starts**, because a host names a block here where a receiver there only appends.
The reference does not say, and the answer is the base **whose mismatch is loud** - a host counting
from nought asks for block nought and is told there is none, where a machine counting from nought
would hand a host that counts from one its second block first and lose the first without a word.
The other two block rows stayed, refiled on what they are: S8F7 because a receiver must learn the
last block and nothing tells it, S13F9 because `DSDATA` has no format and blocks of an encoded item
have no assembly. **So when a refusal says a stream lacks something, ask whether the thing is the
stream's at all** - an item name is the reference's.

**The nineteenth chapter read S8F7's new reason back and found it stopped one message short.**
"Nothing tells the receiver the last block has arrived" is true of the ROW and not of the TRANSFER:
S8F1 told the receiver the program's length before the first block was sent. Counted over the whole
reference the rule is exact - four messages carry a block, and `BLKEND` is named by the two whose
receiver was never told a length (S8F10, S21F11) and by neither of the two whose receiver was (S8F7,
S13F9). A declared length is an end given in advance; stream 21 negotiates a block SIZE and never a
total, and nothing in stream 8 ever tells a host how long a named program is, which is why the two
that carry the flag need it. So S8F7 is served, the block that reaches the granted length storing
the program, and **stream 8 is served whole**. Two things fell out of serving it. The served S8F13
had named a `CPID` and aborted the anonymous grant whatever it said - an abort of a NAMED transfer,
in a stream whose only named transfer was refused - and now it names the run. And a refused block
changes nothing, the rename's rule from chapter 91, because `ACKC8` has one refusal and "nothing
happened" is the one meaning a host can always act on. **So when a refusal says a row lacks
something, ask whether the transfer it belongs to said it earlier** - and
`SecsCatalogRefusalPartitionTests` counts the four rows so the rule cannot drift into a story.

**The twentieth chapter asked S13F9 which served row plays its part, and the answer was in its own
stream.** It was the last block row left, held for its PAYLOAD: `DSDATA` has no format, so two
blocks of one could be a list of two items, one item whose values were split, or the bytes of one
encoding cut in two, and stream 13's DS* family chooses nothing. S13F3 chooses. `DSDATA` is one item
there - this repository has carried it as the encoded item that arrived since the stream went in -
and **one name does not mean two things in one stream**, so a block's `DSDATA` is an item too, which
retires the bytes reading. And a block is a piece of a whole, so **one block must be the whole**,
which retires the list reading: a data set sent in one block would come back as a list of one. What
is left is a run of the whole's values in the whole's format, and both block sends already served
are exactly that at the one format their streams fix - S8F7's `CPBODY` and S21F11's block, which
stream 21's own `ITEMPART` makes a `B`, are runs of a `B`'s bytes. Its end needed nothing new: S13F1
names `LENGTH`, the nineteenth chapter's rule puts the end there, and `LENGTH` counts values
everywhere this repository reads it - `Barbatos.SecsGem.ItemTransfer` says so outright, and a byte
of a `B` is one of its values. So **stream 13 is served whole**, and the producer-and-reader measure
holds no block row at all. Writing a second store found one defect, by the rule the stream 7 matrix
chapter wrote down: the in-memory store granted an open for read of a data set that had been
declared and never sent, where the file store, the status reply and the in-memory store's own
remarks all said a declared length with nothing behind it is not a data set. **So when the measure
says a field has no format, ask what the stream's own whole-body row already reads it as** - a block
is a piece of something, and the stream usually serves the something.

**The twenty-first chapter asked the last checksum row what its reader does with the value, and it
is the first re-read here that moved nothing.** S19F9 was the lead because it is the one checksum
the MACHINE mints - S19F10 hands the host a `CKSUM`, where S15F11 and S20F19 hand the machine a
`CHECKSUM` and S21F19's receiver recomputes what its sender sent - so a host that only compared one
`CKSUM` with an earlier one would need neither a format nor an algorithm, the lock token's position
with the ends swapped. But no other row anywhere carries the name, so the earlier value is the same
machine's and what is asked is whether the recipe changed - which S19F3's `TIME`, served since
chapter 92 and set by every send, already answers. **A reading that makes a row redundant is a
reading to doubt**, stream 7's rule, and the row's name says which reading the reference meant: of
its six verify pairs, every primary the host's, the other five carry the host's copy for the machine
to compare, so a verify compares with the verifier's own copy and at S19F10 the verifier is the
host. That reading recomputes the machine's checksum, and the reason the four rows share came out
sharper rather than weaker: **a checksum is one function implemented at two ends**, whichever end
compares, and the reference names no function. Question 4 is what keeps it a reason - every
vocabulary served here as the machine's own is implemented at ONE end: `SFCD` and `RIC` are codes
the host names and the machine performs, the validator a rule only the machine applies, and stream
7's verifies need no agreement because they compare the body whole, under the identity, which is
the only function the reference fixes. Question 3 found the reply a reading - `VFACK` is the only
undefined verify acknowledgement, and `VERIFYRSPSTAT`, a `B[1]` verdict no row names, fills its slot
as `RAC` fills `RIACK`'s - and that moves nothing while the primary carries the checksum. **So when
a refusal survives every question, write down which question it survived and why** - the reading
that keeps a row is the half nobody records, and the next chapter would otherwise re-derive the one
that seemed to move it.

**The eighth chapter re-read a measure that had already been re-read once - and not for this
question.** "The field the row turns on" was read for WHAT STANDS IN THE GAP'S SLOT; what nobody
had asked is whether the row turns on the field at all. Of its twelve rows only THREE carry it
alone, and the other nine are one column among several. **So ask whether the row turns on the field
before asking what the field reads as** - a measure can be re-read twice and the second question be
the one that moves rows.

**And for a FLAG the reference answers the slot question itself: every one of the fifteen items it
defines as a BOOLEAN is a yes-or-no flag**, three of them the recipe family's own that no row names
- `RCPOWCODE`, `RCPRENAME`, `RCPUPDT`. So `RCPEXIST` and `AUTOSEL` read off a family the way
`ACKC8`'s zero read off eight defined `ACKCn` siblings, and a boolean needs no code table to be told
from its opposite. That is S6F29's finding reached without a slot, and it retires the narrower route:
a flag does not need a twin row. Two pairs went in on it, and `ENABLE` at S14F23 became readable too
- which moved that row rather than serving it, because twenty-four rows of the reference name an
attribute and **not one reports a change**, so it enables something nothing can send and its reply
is only an `OBJACK`. S7F21's position, filed beside it.

**An untabled code's zero reads off a family too, and that had been written down and then
contradicted.** S15F43 and S15F45 were refused because a verdict with no values is a number - while
stream 8's `ACKC8` and stream 21's `ACKC21`, `ABTACK` and `DELACK` are all read as zero-is-accepted
off their families in this very repository. So the verdict was never the reason; what refused both
rows was the **list of attribute names** beside it, where nothing in the reference declares what a
recipe's attributes are - and the thirteenth chapter found that reason contradicted too, below.
**When a refusal says a code cannot be read, check whether this repository already reads one like
it.**

**The ninth chapter went at the OLDEST refusal here and found the same fault one layer down.** "No
blocked transfer, because `BLKNUM`, `BLKEND` and `BLKSIZE` are written by the sending end and read
by the receiving one - the one thing an opaque field cannot be." True, and never the question:
nothing had to be carried opaquely if the format could be READ, and the measure had stopped at
"every block-transfer name is undefined" without asking whether the reference writes a block
vocabulary down somewhere else. **For stream 21 it does - seven definitions deep, in that stream's
own ITEM family, and no row names one of them**: ITEMPART a B, ITEMPARTLENGTH a U4[1],
ITEMPARTCOUNT and ITEMINDEX and ITEMLENGTH U4s, ITEMACK a B[1], ITEMERROR a U1. So a block number
is ITEMINDEX's format, a block size is ITEMPARTLENGTH's, and ITEMPART being a **B** settles the
assembly: a block is a byte slice and the whole is one B, where the other reading - each block an
item of its own, the whole a list - is a nesting that definition contradicts. S21F9 and S21F11 are
served.

**And streams 8 and 13 stayed out for having no such family** - for nine chapters, until the
eighteenth noticed that the sentence was about a stream and the gap was an item. Stream 8's CP*
vocabulary is an acknowledgement and two remote-command parameters and stream 13's DS* an
identifier, a name and a period, and both are true; but `BLKNUM` is ONE item that three streams
name, and once S21F11 read its format the format was read everywhere it is named - see that
chapter's paragraph. S8F7 needed no family argument and was held one chapter longer on its missing
BLKEND, until the nineteenth found its end in the grant's LENGTH; S13F9 one more, until the
twentieth read its payload off S13F3. **So before leaving a shared gap
alone, ask whether the stream's own family defines the vocabulary and simply never uses it** - that
is the difference between the two kinds of gap, and it had been read off the message rows alone.

**A STATUS is the one undefined code with no family**, which is where the measure's last block row
went. A flag is a BOOLEAN fifteen times out of fifteen; an untabled *ACK reads zero off forty-one
tabled siblings; a count is a U-type seventy-nine times over. XFRSTAT at S21F13 is none of those,
and this stream's own ITEMERROR is an error code rather than a transfer state - so a blocked
transfer here reports its progress to nobody, which is a real loss and an honest one.

**And a GENERIC CARRIER is not a firmer row**, which is the other half of that chapter. S20F31 was
refused against S6F11 because an event report with any reports can carry a recipe change: true of
S6F11 and of every report row in the reference, so it proves too much - by it S7F29, a process
program change notify, would be refused too, and `Barbatos.SecsGem.Gem` serves that row. What
discriminates is the **key**: all eighteen rows in the reference that name `CEID` are event-model
rows, and that model is GEM's here. S7F29 and S7F39 carry no `CEID` at all, just a `PPID`, which is
why a plain notify is served as its own row and an event report is not. So ask what a citation
would refuse if it were applied everywhere.

**The tenth chapter re-read the firmer-row measure a second time and asked whether its tie-break
could break anything.** A tie-break needs one side to be FIRMER, and of the twenty rows it held only
four cite a row the reference documented - S2F23 twice, S2F37, S6F11. The other sixteen cite stream
15, illustrated end to end exactly as streams 19 and 20 are, so for them the measure is "a served
row already does the job": sound wherever the two rows really do one job, and S20F11 is the row
where they do not. It SETS a version a host reads back at S15F4 and S15F36; S15F7 sets none; and
the one argument left against it was "one capability under three stream numbers", which is the
retired routing-table measure in other words. So S20F9 and S20F11 are served - **the first stream 20
routes in this repository**, reversing a rule the layering diagram had stated since stream 15 went in
- with the grant binding the version and the send required to carry the same one. S19F7, the only
other row that sets a version, cites S20F11 now, and there the tie-break does break: the defined
`RCPSPEC` against the undefined `RCPNS`. **So when a refusal cites a firmer row, check that it is
firmer**; where it is not, the refusal holds only if the served row does everything the refused
one does.

**The eleventh chapter asked the field measure whether the reference writes its vocabulary down
somewhere else, and it moved the row that measure had called its clearest.** S2F19's `RSTC` is the
whole body and S2F20's `RIACK` is undefined too, the only row of stream 2 where both halves are gaps
- and the dictionary defines both, under names no row uses: `RIC`, a `B[1]` with no table, and
`RAC`, a `U1[1]` whose table is OK and Denied. Nothing else wants them: the reference's other reset
and initialize rows - S2F23, S2F43, S17F13 and their replies - carry defined items of their own,
and `RAC` sits in the `*AC` family beside S2F16's `EAC`. The rival measure sees neither pair, since
neither is an anagram or a prefix. So the gap was a definition the row never named, and what is left
is a code with no table - which is not the thing the message is for but **the machine's own
vocabulary**, exactly what S1F5's `SFCD` has been since stream 1 went in: an untabled `B[1]` that is
the whole body, served by having the equipment model declare its codes. A reset code is declared the
same way, with what performing it means, and the reset runs after S2F20 is flushed - S6F23's order.
**So before calling an undefined name the thing a message is for, look for an unused definition that
would fill its slot** - the ninth chapter's `ITEM` family again, one stream along and two items
deep. Stream 2 is served whole.

**The twelfth chapter asked the same question of the field measure's other nine, and the answer
differed row by row.** `RCPLOCK` at S20F25 is a lock state, and "a lock status whose lock state is
undefined cannot tell locked from unlocked" is the sentence `RCPEXIST` and `AUTOSEL` were refused on
before the fifteen `BOOLEAN`s were counted: a lock state is a flag, so it reads off the same family.
The reply's other two columns were cases already served - `OWNERID` is `RCPOWNER`'s position, the
host's label read back only by a host, and `LOCKID` stands in `RCPLOCKID`'s slot. And two firmer-row
citations fell with it, which is the measure's own rule from the seventh chapter: S20F3 and S20F21
had been duplicates of S15F3 and S15F23 because their additions - the lock column, the owner - were
read back only at the row the table refused. **So when a row leaves a measure, re-read every
citation that leaned on it being refused**: an addition that was unreadable because its reader was
refused becomes readable the moment the reader is served. The other eight answered the question the
other way, each for a reason worth keeping: `RCPSTATE`'s rival `RCPSTAT` is a `U1` with no table,
which gives a format and no vocabulary for a state the HOST has to act on - where `RIC`'s untabled
codes are the machine's own, declared by the machine that performs them; no unused definition names
a cell; `XFRSTAT`'s nearest family, the six `*RSPSTAT`, gives verdicts rather than states; and
`RCPATTRID` gives `RCPATTRNAME` a format that was never in doubt. That last one had a fourth
question left - S15F4, served, already lists a recipe's attributes, so "nothing declares what a
recipe's attributes are" would refuse a row this repository answers - and it was the next chapter's.

**The thirteenth chapter asked that fourth question - would this reason refuse a row already
served? - and it served S15F43.** The validate's list of names is `RCPATTRNAME`, the same names
S15F4 lists and S15F27 and S15F29 get and set, all three served; the reason refused S15F4 as surely
as it refused S15F43, and nobody had applied it there. `VALACK` reads as an untabled `*ACK`, zero
accepted, and its anagram `VLAACK` - defined at S2F46, which `Barbatos.SecsGem.Gem` serves - says
the same of zero whether it is the same item or a collision, so the rivalry puts no byte in doubt.
The shape is S2F46's: an acknowledgement and then a list. What makes a recipe valid is defined
nowhere, so it is the application's, supplied as a validator - and **without one the answer is
`VALACK` 1, "not confirmed"**, which is the line S7F21 is refused on: an acknowledgement that says
yes to a judgement the library cannot make would be a claim, where "not confirmed" is true of a
machine with no rules. The revision compare leaned on the same sentence and did not go in with it:
every field of S15F45 now reads - `CMPRESULT` stands in `VALACK`'s served slot - and what it adds
is a **second revision** of one recipe, which no served row creates, lists or fetches. So it moved
to the unobservable addition, beside S20F13 - which the next chapter served, and S15F45 stayed.
**So ask a refusal whether it would also refuse a row already served** - a reason that
does is not a reason, however long it has stood.

**The fourteenth chapter asked the same question of the row S15F45 had moved beside, and it served
S20F13.** The upload by version was refused because S20F14 does not echo the version it hands back,
so a host told Accepted could not learn which version it got - and S20F10 echoes nothing either, one
`RMACK`, while S20F9 has been served since the tenth chapter because the store **binds** the version
and refuses a send that names another. The same binding makes the upload observable: Accepted only
when the version named is the version held, so what the host learns about the version is the
question it asked. What had to be decided was a recipe holding **none** - a stream 15 send clears
it - and S15F4 reports that absence as a zero-length item, so a host echoing the directory's column
must be told it named the recipe it is looking at. `RecipeVersion.AreSame` counts null, no bytes and
an empty item of either format as one answer, where the grant's comparison stays strict because
there the host names one version twice. The revision compare did not follow it, and the partition's
sentence saying it would had to be re-read with it: against a store that holds one version per
recipe the upload fetches the current revision by another key, so it shows no second one. **So when
a refusal's reason is a reply that does not echo, ask whether the store can bind the question
instead** - a reply that says yes to a condition is an echo of it.

**The fifteenth chapter asked it a third time, of the unobservable addition's other row, and it
served S20F15.** The rename that also moves was refused because what it adds over a copy and a
delete is atomicity, and `RMACK` has one refusal code - "a host told Rejected cannot learn whether
the source survived". Applied everywhere, that refuses S15F19 and S15F21, both served and both
answered by the same one code: a host told Rejected at S15F20 learns the recipe kept its old name
only because the store renames in one step or not at all. So the guarantee was always the store's,
and the advantage **is** visible on a wire - a locked recipe copies, because a copy is a read, and
refuses the delete, so stream 15's way round leaves two where S20F15 refuses and leaves one. The
file store's rename was already one atomic rewrite of a record whose namespace sits beside its
identifier, so a move to another namespace rewrites one more field of the same record; identity
inside the record is what made the row free. Both stores answer the rename and the move from one
method, so the two cannot drift. **And checking that one step for what it leaves behind when the
disk refuses it found a defect in the rename**: the attributes, owner, version and flag were moved
in memory before the record write, and a write that threw left them filed under a name the disk
never got; the index also followed the record only after the side files, so a refused side file
left the running store and a restart disagreeing about where the recipe was. Both are put right
and each has a test that makes the disk refuse in its own terms - a directory where the temporary
file must go, which refuses an administrator too. S15F45 holds the measure alone. **So when a
refusal says the wire cannot report something, ask what the wire reports for the rows already
served** - one refusal code has been enough for them all along, because a store that does a thing
in one step makes "refused" mean "nothing happened".

**A lock status hands out the token, and that is a decision worth its paragraph.** The in-memory
store's remarks had said handing a token to whoever asks would make it worthless. What a token is
worth is naming ONE lock instance - an unlock with a stale token from an earlier lock is refused -
and on an HSMS-SS link there is one host to keep it from. S20F26 carries it by design, and it is the
recovery path stream 15 never had: a host that lost its token can ask, and release. A store that
would rather not answers with no token and the reply carries a zero-length `LOCKID`.

**The pair of measures that has actually decided it is gaps and own anchors.** Measured across all
twenty streams they never disagree: seven streams have no gaps of either kind, six have no
vocabulary of their own, and **no stream is both rootless and whole**. Every stream refused here is
in the second list - 15, 17, 19, 20 - and streams 4 and 7 are in the first, which is why both had
refusals overturned once somebody asked. So the question to ask of a stream is not how much of it
the reference documents; it is whether its gaps and its anchors agree, and `SecsCatalogGaplessTests`
asserts the whole partition so a later chapter cannot drift from it.

**All seven gapless streams are now served whole**, with no exceptions left: streams 1, 4, 5, 7,
9, 10 and 12 have every row served. The last one out was S1F9/F10, refused because its two items
are text with no tables named by stream 1 alone - and that is `TRACK`'s mistake again, since both
are *defined*. Everything still unimplemented is in a stream with gaps, which means **the group
measure is spent and what is left needs measuring row by row**.
Stream 2 had seven gaps and stream 6 four; neither could be done as a batch the way the gapless
streams were. Both are finished now - stream 6 served five of its last seven pairs, stream 2 all
ten of its last ten - so **every row of every stream has either been served or refused with a reason on
the record**, and there is nothing left that nobody has argued about.

**And the record is one table now: `SecsCatalogRefusalPartitionTests`.** 239 of the reference's 274
primaries are declared and the other **thirty-five are a partition** - each appears exactly once,
under the one measure that decides it, and a row with two reasons is filed under the one that would
still refuse it if the other were answered. The **seven** measures and their counts: the field the
row turns on (6), producer and reader (5), a name with no second instance (2), a firmer row does
the job (16), the addition is unobservable (1), the standard is contradicted (4), the addressing is
missing (1). Eight streams hold them and the other
twelve are served whole. **Five of the thirty-five are gap-free** - S7F21, S17F9, S17F13, S20F17 and
S20F33 - and four of those five are refused because a firmer row does their job, so no gap-free row
here is refused on a field; and nothing anywhere is refused on a shape, there being no such measure
left.

**Every figure in that paragraph is read back by `SecsCatalogDocumentedFiguresTests`**, and so are
the same figures in the root README, the Catalog README and the two package READMEs that count
their own stream. They are computed from the partition, never typed, so a chapter that moves a row
fails at every sentence that still says the old number - and a sentence reworded so its anchor no
longer matches fails too, because a figure that vanished from the prose is a decision somebody has
to make on purpose. The handover that asked for it had just found four of these figures a chapter
stale; writing it found two more, both about stream 15, one of them stale for seven chapters. A new
sentence that states a partition figure gets a site in that file in the same commit.

Re-read a refusal by starting from its row in that table, and if the table is what turns out to be
wrong, that is the chapter - which is how it came to have nine measures at its widest and seven
now, and why the figure above reads five where it read twenty-five. **Twenty-one chapters have
re-read a measure, and twenty of them moved rows out of it** - the twenty-first moved none, and its
paragraph says why. The sixth was the first where the measure survived: producer and reader held sixteen, the largest count in the table, and holds five. So a
measure can be right and still be reaching rows it does not decide, and the way to tell is to read
its own words back - this one says "must read", and two of its rows had nothing that reads the
field. Two were stream-level verdicts holding
thirty-eight rows between them and both collapsed, which retired the rule they taught: a measure
that names a stream rather than a row is the one to re-read next, and there is none left. The third
went at the largest row-level measure with the question those two had sharpened - what stands in the
gap's slot - and it was the first chapter to take a row **out** of the table rather than moving it.
The fourth retired a measure outright: **"two readings, different bytes"** held seven rows and holds
none, because `RCPATTRVAL`'s two candidate readings - an `A[n]` from the RCP family and an `L[n]`
from E39 - decide nothing where this library never chooses. **A SECS-II item carries its own
format**, so the value a host sets comes back as the item it was sent as, and S15F27 and S15F29 are
served. The exceptions are what the measure was right about: a code with no values is a number
whatever its format, and a value the machine must MINT has to be given a format the far end can
parse - which is producer and reader, not a second measure. **So ask whether anything has to choose
before counting two readings as a reason.**

**The fifth retired "a shape", which held six rows, and it is the measure that had already lost
twice without anybody going at it on purpose** - S6F25 and S7F35 were each refused because no served
sibling settled a nesting, and each is served. So the only question left was which served row plays
the same part in the same kind of pair, and for a recipe directory that row is **S7F36**: a list of
entries, one per program, each entry being its row's items in order and ending in a nested list of
the group that repeats. S15F4 is that with a recipe's columns, so S15F3 is served; S19F3 and S20F3
were then duplicates of it until their time and lock columns were read, stream 19's parameter rows are stream 15's attribute rows under the other
of the two spellings the dictionary writes, and the revision history keeps a reason about a field.
**Three measures have now been retired outright and all three went the same way, one row at a
time** - a verdict about a group has never once survived being read per row here, which is why the
next chapter should look for the largest remaining measure rather than the oldest refusal.

What a new chapter does is
therefore re-read a refusal rather than find a row, and four of those have been overturned
already - stream 4's job half, stream 7's command cancel, formatted directory and matrix family,
five pairs of stream 15, stream 1's material transfer status and stream 6's notification report.

**A refusal with two reasons needs both of them re-read, and the weaker one is usually the one
that was doing the work.** S1F9/F10 had two. The first was an item argument and wrong the way
`TRACK` was wrong. The second was that the subject - material transfer - is served properly in
stream 3 and in E87, so two strings nobody gives a vocabulary would be an API with nothing behind
it. That half is where the chapter had to think, and it loses to the tie-break from stream 17:
E87's port status row carries `PORTSTATUS`, which has **no dictionary entry at all**, and
`Barbatos.SecsGem.Carriers` serves it by choosing a meaning and saying so. Two rows, one job, and
the firmer source wins - so the repository was serving the weaker of the pair and refusing the
better. **Ask what the row this one duplicates is made of before refusing it as a duplicate.**

**Two of the three measures do not scale into verdicts, which a sweep of all 66 remaining
refusals established.** `RivalSpellings` reads, because its relations are exact: an anagram or a
prefix either way. The **tail-divergent twin** does not - it pairs a used name with any definition
sharing a long stem, and half of those pairs are family members rather than spellings of one field.
`RCPATTRVAL` against `RCPATTRID` pairs a value with an identifier. So a twin **marks a place to
look** and settles nothing, and a chapter that read it mechanically would reopen seven refusals it
should not. `SecsCatalogMeasureLimitTests` pins that, and the companion finding: the
**producer-and-reader** question does scale, and it explained a standing refusal that had been
argued from a count: no blocked transfer, because `BLKNUM`, `BLKEND` and `BLKSIZE` are written by
the end that is sending and read by the end that is receiving - the one thing an opaque field cannot
be. **That sentence is true and was not the reason**, which the chapter nine turns later found: a
field whose format can be READ needs no opacity, and stream 21's own family defines a block seven
items over. It held streams 8's and 13's blocked halves for nine chapters more, and holds no block
row now: the item was the reference's and not a stream's, stream 8's end was its grant's `LENGTH`,
and stream 13's payload was what its own S13F3 already carries. Stream 20's lock
passes that test exactly as stream 15's does, and was refused for what its stream claims instead,
plus an `OWNERID` the host would mint - both reasons since replaced, and the lock rows served once
`RCPLOCK` read as a flag and `OWNERID` as a label nothing but a host reads back.
Streams 19 and 20 have had that re-read and neither yielded a row, but **both stated reasons were
wrong and have been replaced** - which is the normal outcome and still worth the chapter, because a
refusal argued from the wrong place is the thing that gets re-derived.

**A refusal states a name, not a figure - and then somebody has to check the name.** Stream 19 was
refused as rootless, which was true of it and of six other streams, so the reason was restated as
one name: `RCPNS`, the recipe namespace, undefined, with no rival spelling the measure can see, and
addressing all ten of its pairs. Every word of that is still true and it is **still not the
reason**. The reference writes **six row names in both stream 15 and stream 19**, and in every one
of the six `RCPNS` stands exactly where the defined `RCPSPEC` stands - so the format is read off
the row, which is what stream 8 did for `CPBODY` off `PPBODY`'s slot, and item names never travel
anyway. What keeps stream 19 out is per row: **four of its ten are rows this repository already
answers** under stream 15's numbers, and the other six carry a checksum under a third spelling, a
state their row turns on, or a list whose nesting no served sibling settles. That sentence has
moved twice since and is worth reading as it now stands: the nesting went when S15F4 was served,
and the first of the four - the directory - went when its reply was diffed and turned out to carry
a time nothing else reports. Nine are out and one is served. So re-reading a
refusal has three steps and not two: ask which name stops it, ask whether anything here already
does the job - and **ask what is in that name's slot in the row next door**.

**The same question emptied the measure's other half.** Stream 17's control-job four were filed on
`CJID`, undefined and addressing every control-job transaction, and `CTLJOBID` is the dictionary's
own control-job identifier - a defined `A[n]` that no row names. So the name was not the reason
there either. What refuses those rows is that they are not E94: the bodies are stream 16's with
`PJ` rewritten to `CJ`, S17F1 builds a control job from a `PJID` where E94 builds one from its
material, and the two control-job items the dictionary defines are named by no row at all. That
argument was in the Catalog README at length and the partition had no box for it, which is the
second time a stated rule with nowhere to be filed turned into a mis-filed row. `AddressingMissing`
is down to **one** row, S17F7, whose `DCID` has neither a definition nor a twin row to read a slot
off - and that is the whole of what the measure now claims.

**Stream 20 has been re-read twice and the second time moved two of its own reasons.** Its readable
rows are **three** and not two: S20F17 and S20F33 are item for item the delete and the namespace
create this repository serves, and **S20F15 is readable without being gap-free** - `NEWRCPSPEC` and
`NEWRCPID` are each a defined name with a word in front, sitting in the same body two positions
earlier, which is `RCPIDNEW`'s position exactly. The rival measure sees neither, because its
relations are anagram and prefix and these extend at the **front**: the `RSPACK` blindness again.
And the sentence that said *a rival makes a refusal firmer* is gone, because two chapters overturned
it for the identical cases - `RCPIDNEW` is served and `RCPVER` is carried untouched at S15F36. Of
stream 20's three rival-spelled gaps only `RCPSTATE` still stands, and for the other reason: its
twin `RCPSTAT` is a `U1[1]` with **no code table**, so the two readings differ and one is a number
with no meanings.

**What kept those three out was one argument and not a mix, and it held for two of them.** S20F15
is the only one of the three that is not a duplicate - a rename *and* a move, where stream 15's
rename cannot leave its namespace and its copy leaves the original behind - so a host did it as a
copy and a delete. What the single transaction adds is **atomicity**, and it was refused because
`RMACK` has one refusal code: a host told Rejected cannot learn whether the source survived. That
is as true of S15F19 and S15F21, and the fifteenth chapter served S20F15 on it - see that paragraph.
S20F17 and S20F33 stay out as duplicates. And the gap count decides nothing either way:
eighteen of stream 20's thirty-four rows carry an undefined name against twenty-two of stream 15's
fifty-four, so the stream this repository serves has *more* gapped rows than the one it refuses.
**Which is how three of stream 20's rows came to be served without being among its readable three**:
S20F9, S20F11 and S20F13 all carry the undefined `RCPVER`, and a version is readable - it is carried
untouched at S15F36 - so a gap that a served row already reads is no reason at all. Readable and
served were never the same list, and S20F15 is now on both.

**When every row of a stream carries the same items, the item measures go quiet and the row's name
is the evidence.** Stream 7 is where that happens: nine of its rows carry `PPID, PPBODY` and six are
served, seven of its primaries carry `PPID` alone and six are served. So "every item in this row is
defined" was true of all six of its refusals and discriminated none of them. What decides is
whether the name names an **action on the row's fields**: S7F43's does - cancel the command that
`PPID` and `RCMD` named - and it went in. S7F21 is the one row of the stream still out, and the
measure had to be sharpened for it, because its name has a verb too - **Send**. What it has no
second instance of is its **object**: of the reference's 524 row names, exactly two say
*Reference*, and they are this row and its own acknowledgement. The dictionary wrote a name for the
idea and no message carries it - `PDEREF`, defined as text, one of the 213 - so there is no sibling
row and no item anywhere to read the word off, where the matrix family had three rows to read its
verb off. So ask whether the name's **object** has a second instance, not only whether the name has
a verb.

**And a row answered by nothing but an acknowledgement has to name what it does**, because the
acknowledgement is the whole of what the host gets back. That is the rule a stale comparison had
been hiding: S7F21's refusal used to end "the same position S1F9 is in", and S1F9 has been served
since the chapter that read `TRACK` properly - its reply carries two items of data, so that row
*reports* where this one *acts*. Serving S7F21 would mean answering `ACKC7` 0 - done - to an
instruction this library cannot perform, where S9F5 says "I do not do that function" and is true.

**A family was also refused for what it has no rows for, and that one was wrong - because a verify
is a read.** The matrix pairs are a send, a load inquire and a verify with **no request and no
directory anywhere**, which was taken for "a matrix can be written and never read". But the refusal
had measured whether any row's *name* says Request or Directory; S7F15 says Verify, and a verify
answers the only question a host that already holds the bytes has. The plain and formatted halves
are served for exactly that row, at S7F9 and S7F27 - and a capability with no read-back at all has
been here since stream 10, where `IGemTerminal` has one method and nothing reads a terminal. So ask
what the family's rows *do* before concluding nothing can come back out of it.

**The second half of that refusal was true of a shared store and not of the rows.** A matrix kept
in the plain store would come back from S7F5 under its own `PPID` as a plain program, because the
rows are item for item the plain ones. Giving the matrix its own store, its own opt-in list and no
place in S7F17, S7F19 or S7F31 is what makes that not happen - the same separation the formatted
half has had since it was written, and the reason `GemEquipment` now takes six optional
capabilities. So **a duplicate body is a reason to separate the stores, not to refuse the rows**;
and once they are separate, S7F13 and S7F1 no longer do one job, which is what the firmer-source
tie-break had been applied to.

**And the item measures were not spent in that stream after all - the question was which item, not
whether it is defined.** S7F35's reply names `PPBODY` where the reference's other two directory
replies name `PPID` alone, and all three primaries are the same row three times: no items at all.
`PPBODY` is named by nine rows of stream 7 and seven are served, in every one of them carrying the
program - three unformatted rows carrying bytes and four formatted ones, where this library writes
`PPID`, `MDLN`, `SOFTREV` and a list of commands under that one recorded name. So the record speaks
at this row and is silent at its siblings, and the silence is evidence about them. The other
reading would have refused the row instead of shaping it: a formatted directory of identifiers
alone does the job S7F20 does, S7F20 is a definition where this is an illustration, and the firmer
source wins - so **a reading that makes a row redundant is a reading to doubt**, because the
reference wrote the row anyway. Being flagged representative is no veto, and this stream settled
that too: S7F33 was left out for exactly that reason, and the paragraph saying so sat in
`IGemFormattedProcessProgramStore`'s remarks for chapters after the row was served.

**"A routing table is a claim about the stream, not about the row" has been retired, and it held
twenty-four of the fifty-nine refusals** - every primary of streams 17 and 20 - on the ground that
declaring any one of them answers S9F5 for the rest and invites a host to keep asking. Reading those
twenty-four one at a time dissolved it, and two things killed it. It was true of every partially
served stream here: stream 15 answered S9F5 for thirteen of its twenty-seven pairs then, answers it
for four now, and nobody calls that a claim. And it could not be stated without a ratio - one row of a stream served almost
entirely against one pair of seven - where **a refusal states a name**. Every one of the twenty-four
has a name now: five of stream 17's were filed on `CJID` and have since moved again, because that
name had a definition to be read against too; eight have their job done already by a
better-documented row here, six of them item for item under stream 15's numbers; the rest turn on a
name an item measure already decided. **Twenty of
the twenty-four carry an undefined name**, which the sentence "every field of these rows reads" had
asserted of all of them without once looking at an item. So before refusing a row for what its
stream would claim, ask whether the claim is also true of a stream you already serve.

**The row that measure was really carrying is S17F13, and its name is the acknowledgement.** The
S1F19 precedent is the same "it can say why" argument and it did let that row in - because S14F2,
the row S1F19 duplicates, carries **no acknowledgement item at all**, so `ERRCODE` and `ERRTEXT`
were the difference between silence and an answer. S2F24 carries one, and in the reading this
repository puts on a wire it carries six codes with five distinguishable refusals, not the two of a
dictionary entry the reference says it inferred from the item's name. The addition is therefore free
text over five named refusals. And the single row left on nothing else, S20F15, was refused because
what it adds - atomicity for a rename that also moves - was said to be invisible on a wire, `RMACK`
having one refusal code; the fifteenth chapter served it, because the served rename and copy answer
with that same one code. Two new boxes in the partition, both names: a firmer row does the job, and
the addition is unobservable.

**And where two rows do one job, the firmer source wins.** S17F9 carries S2F23's five items in
S2F23's order, and S2F23 is one of the reference's definitions where S17F9 is one of its
illustrations - the same tie-break that gave E39's half of stream 2 priority over stream 18's
re-addressed rows. "It duplicates something we serve" is not the end of the argument; which of the
two the reference documents better is. This was a rule here for chapters before the partition had a
box for it, which is how twenty-four rows ended up filed under a stream instead: **eight** of them
were this, and a measure the working agreement states and the record cannot file is a measure that
will be re-derived.

**Three streams here are called Recipe Management and one concept can be spelled three ways.** The
rename is `RCPIDNEW` in stream 15, `NEWRCPID` in stream 20 and `RCPNEWID` in the definition neither
uses. The verify is `CHECKSUM` in streams 15 and 20, `CKSUM` in stream 19 and `CHKSUM` in stream 21
- and the reference defines **none** of those three, so unlike the rename there is nothing to be a
rival of and nothing to correct: it simply never says what a recipe checksum is. All three verify
rows are refused, consistently, under three names, and `SecsCatalogRecipeRegionTests` is where that
is said in one breath rather than once per package.

**Stream 2 is where the gap count stopped predicting anything.** It has the most undefined names of
any stream in the reference and every row of it is served now: nine of its last ten went in in one
chapter, because six carried no gap at all and three carried one that was only the acknowledgement.
Three of its seven gaps were already being carried before that chapter started, by
`Barbatos.SecsGem.Objects` on the enhanced half. So the number to look at was never the stream's
total; it was where each gap sits in its row. The tenth, S2F19/F20, was refused as the clearest
case in the reference - `RSTC` the **entire body** of S2F19 and `RIACK` undefined
too, so no second field to anchor a reading against - and that was true and not the reason: the
dictionary defines both under names no row uses, `RIC` and `RAC`, and the eleventh chapter above served the
pair off them. **A row whose every field is a gap is still worth one look at the
dictionary's unused definitions** before it is filed as unreadable.

**Stream 6 is where an item list stopped being readable as a body.** The catalogue records, per
row, the names that row's table mentions - and that is not a description of the message. S6F11 is
recorded with four items and S6F16 with two, and both carry a whole event report; this repository
builds them from one method. So a row's nesting has always come from a served sibling and never
from the catalogue, which is fine while the siblings agree. S6F25 was the one row where they did
not - recorded exactly as S6F16 is - and it was refused on that, the first refusal here about a
*shape* instead of a field, on the ground that **a body guessed wrong is unparseable rather than
merely uninterpretable**.

**The way to break a shape tie is to ask why the sibling's body exceeds its record.** S6F16's does
because S6F15 is the Event Report *Request*: a reply to a request for a report has to carry one,
and S6F16 is the only row of the stream served carrying an `RPTID` its own record does not name.
Nothing asks a primary for anything, and no primary of the stream is served that way - and three
rows of stream 6 carry S6F25's record, the only secondary among them being the explained one, while
the primary among them is S6F3, served as exactly those two items since the chapter that measured
`DVNAME` and `DVVAL`. The second half is the item that would do the carrying: `RPTID` is named by
S6F11, by S6F13 and - in S6F25's own family - by S6F28, and by none of that family's other three
rows, which also kills the reading that would have given the row a list of identifiers. So
**compare a row with the sibling that plays the same part in its pair, and make the odd one explain
itself**; where nothing explains it the shape really is open. S6F25/F26 is served, and S7F35 one
chapter later, so **no refusal among the gap-free rows rested on a shape any more** - which was not
the same as none anywhere, and the first draft of this paragraph said the stronger thing. Stream 15
had three shape refusals of its own, all on rows that carry an item gap as well. All three have
since gone, which makes the stronger claim true after all: **nothing anywhere here is refused for
the shape of its body.**

**A shape needs a size, which is what that chapter found - and a size is read off a sibling, which
is what the next one found.** S15F36 is a flat body of two items and has one reading; stream 15's
directory and revision history are **lists of entries**, and a list has as many readings as there
are nestings, which is why those two stayed out while the current recipe went in. The directory
went in two chapters later on the sibling question instead: S7F36 is a directory reply whose entries
end in a nested list, so the recipe directory has a nesting to read off and the revision history
never needed one - S15F48 is three flat items, and what refuses it is its third column, a value
with no name beside it that nothing in the stream sets. So **ask which served row plays the same
part before calling a nesting open**, and count the readings only of the row that has no such
sibling. The other half of the same finding: **a reply with no acknowledgement item says no
with a zero-length body**, and that is not an invention anywhere - S7F6, S7F26, S6F16, S6F20 and
S6F28 all do it, in three packages. A refusal that says "there is no way to read no" has to count
those first.

**An undefined item's format is sometimes stated elsewhere and sometimes not, and the difference is
worth checking before inventing anything.** Stream 8's `CPBODY` has no definition, so
`Barbatos.SecsGem.ControlPrograms` read its format off `PPBODY`'s slot. Stream 2's `SPD` *is*
defined - an `A[n]` - which is why a service program is text in this library and a control program
is bytes, and why nothing had to be inferred for it. Ask the dictionary for the payload item by
name before reaching for a sibling; the answer is not predictable from the stream.

**A refusal that gets overturned leaves a table row behind it.** The spool chapter removed `RSPACK`
from `GemAcknowledgementsAgreeWithTheReferenceTests`' guarded table, because the table it asserted
belonged to S2F44 - a row nothing served - while the row being read carried an undefined `SPACK`.
The next chapter served S2F44, so `RSPACK` is read at the row that defines it and the entry belongs
there again. When a chapter serves a row that an earlier one cited as unreachable, grep that row's
items across the test projects: the citation will be stale in both directions.

**Stream 14 is the worked example of a gap measured per row**, and it is why the rule above is a
rule rather than a nuisance: it has exactly one undefined name in twenty-eight rows, so two of its
last three went in and the third did not. Which means an own gap is read twice - once for whether
the field is defined, and once for **what the field is to the message**. The normal answer is to
carry it untouched, and three packages here do. It does not apply when the undefined field is the
one the message turns on: `ENABLE` is the enable-or-disable flag of S14F23, so carrying it opaquely
would leave the library unable to tell the two apart, which is the same reason stream 21's
S21F19 stays out on `CHKSUM`. Look at where the gap sits in the row, not just at how many there
are.

**And then read it a THIRD time, for what stands in the gap's slot.** That is what emptied a
quarter of the field measure. S6F29's `NRED` was the twin of `ENABLE` in every citation here - an
enable-or-disable flag nobody defined - and S6F29 is S2F37 item for item, same order and same
direction, so `NRED` stands where the defined `BOOLEAN CEED` stands. **A flag read as a boolean
needs no code table to be told from its opposite**, so the row went in. The same question answers
the other way at S6F21, which is the sharper half: `CELLNAME`'s slot is not empty either - S6F21 is
S6F11 item for item, so the slot holds `RPTID`, a `U4` - and a `U4` is not what a thing called
`CELLNAME` can be. **A slot that contradicts the item's own name has told you nothing**, which is
the one place in this repository where the slot question answers against the row. So the field
measure now means: the row turns on this field, AND nothing stands in its slot that could be read.

**A refusal's stated reason is part of the API and goes stale like the rest of it.** Both stream 4
refusals were argued from the message rows when the answer was in the item dictionary: one said a
transfer job has no state model anywhere in the reference, where `TRJOBMS` names six states; the
other said only S4F19 can mint a `TRLINK`, where S4F27 carries one and travels either way. So when
a chapter reopens a stream, re-read every reason that stream's packages give for leaving something
out, and replace the wrong ones rather than deleting them.

**That paragraph's own example went stale, which is the best argument for it there is.** It used to
end "the job half of stream 4 is still refused, on `TRACK`, and saying so is what stops the next
chapter re-deriving it." The next chapter but four asked what `TRACK` is and found an `A[n]` in the
dictionary: **untabled is not undefined.** All four remaining pairs of stream 4 went in, and stream
4 is now served whole. Three refusals, three wrong reasons, all three argued from the message rows
while the answer sat in the dictionary - so when a refusal names an item, look the item up before
believing it.

**And the half-right part of that refusal became a design rule.** `TRACK` has no values and
`ERRCODE` has none either, so S4F20 carries no tabled item and a host cannot read a verdict off it.
That is a reason to invent no verdict, not a reason to leave the row out: carrying a field nobody
defined is what this repository does for every own gap, and a row is refused for an uninterpretable
field only when that field is the one the message turns on - `ENABLE`, `CELLNAME`, `CHKSUM`. What S4F19
turns on is its job and its link, and both are defined. So `ERRCODE` is a **reason, never a
verdict**: where a row carries a tabled item, read that and put `ERRCODE` beside it, as
`GemExceptionAbortResult` does with `ACKA`; where it carries none, hand all the fields back
untouched. `Barbatos.SecsGem.Objects` and `Barbatos.SecsGem.Material` both said so already, and the
first draft of the transfer job code contradicted them before a re-read of their own remarks caught
it.

**Check the item NAME before the table, because a true table can belong to another row.** This has
now happened twice and both times the comparison passed. GEM documents its trace acknowledgement
as `TRACK` where S2F24 carries `TIAACK`; and the spool reply was read as `RSPACK`, whose table is
real and whose row is S2F44, which nothing here serves - while S6F24 carries `SPACK`, undefined,
and this package's own two ends called the byte `RSDA` on the wire and `RSPACK` in the reader. One
byte, three names, and a green suite. So when a package says which item it is reading, ask
`i.Streams` on that name and check the answer contains the stream the row is in; where the row's
own item has no table, say which sibling the codes are grounded on - `ACKC6`, here, four rows of
the same stream with an identical table, which is why the correction moved a name and not a byte.

**Read that item's own note too, which is the finding of the audit the next paragraph is about.**
The reference hedges itself in prose the data file cannot carry: 151 of its 375 entries carry a note
saying the type, the table or the meaning is best-effort or unconfirmed, and 33 of those give a full
table of values anyway. The hedge is deliberately not imported - a per-item flag would make the
other 224 entries look verified - so the rule is to read the note at the source wherever a decision
rests on one entry. `TIAACK` is the case that paid for it. Its two codes were read here as a rival
reading of E5 that `Barbatos.SecsGem.Gem` overrules with E30's six; the note says the meaning was
*inferred from the item's name*, and inferred as "Track-In Acknowledge", where S2F24 is Trace
Initialize Acknowledge and the item's own `Streams` reads `[2]`. A placeholder, not a rival - which
makes the six codes the better reading rather than the local one, and is one more stated reason that
was right about the bytes and wrong about why.

**A whole-table audit earns its chapter even when it finds nothing, because what it leaves behind is
the check it had to do by hand.** All 524 rows and all 375 dictionary entries were compared against
the reference they came from - whether the row exists, which way it travels, primary or secondary,
which function answers which, the item list, and every type, length and coded value down to the
wording of each meaning. 520 rows and the whole dictionary agree, and the four that do not are the
S6F11 fault that was already corrected and pinned - for which the audit found a second witness that
does not depend on this repository's code: the reference's own dictionary puts `SMPLN` and `STIME`
in S6F1, so the reversed reading leaves two tabled definitions named by no row. The data being
right is what made the rest of it worth keeping: three of the ten invariants the audit computed were
guarded nowhere, the sharpest being that **a reply travels the opposite way from its primary**,
across all 250 pairs, where every direction assertion in the suite had named its own rows. Reversing
one reply fails exactly one test of 213 now and failed none at all before `SecsCatalogPairTests`. So
an invariant that holds over every row is not tested by assertions about some of them.

**Where a package states a vocabulary the reference also states, make them meet** - against the
reference's own table, never against another package's enum, because that is what makes the
agreement transitive when three packages serve one item. All six of the tabled items served from
more than one package here are asserted that way: GRANT in Material, ControlPrograms and
ItemTransfer; HCACK and CPACK each in Gem, Subsystems, ProcessJobs and Objects; CMDA in Gem and
ProcessJobs; GRANT6 in Gem and DataSets; and ALCD in the one package that reads it.
So are `PRSTATE` against `PRSTATE`, `ControlJobCommands` against `CTLJOBCMD`, and every one of GEM's
acknowledgement enums against its item's code table.

The last two of those became shared when the coverage sweep served S2F22 and S6F6, **and the
comparison found a defect in both halves of CMDA** - neither `Barbatos.SecsGem.Gem`'s new enum nor
`Barbatos.SecsGem.ProcessJobs`' older one had a member at 3, where the table reserves 3 to 63, and
ProcessJobs folded the range onto its refusal with the reasoning written down. The rule that found
it is the one above. So: when a chapter brings a second reader to a tabled item, compare the two
*names* as well as the two tables, because member names are the half a table cannot settle - and
re-read whatever each side says about the other, since one of those remarks will now be stale.

**Two packages may read one item differently if each says so and each is asserted.** There is one:
CPACK has no code zero, because the list in S18F2 and S2F42 carries the parameters that were wrong -
so `Barbatos.SecsGem.Subsystems` has no member at zero, and nor has `Barbatos.SecsGem.Gem` since it
began reading S2F42's list. `Barbatos.SecsGem.ProcessJobs` reads S16F18 as one code per parameter
named, successes included, so it has one - and so has `Barbatos.SecsGem.Objects` for S2F50, because
its provider may list a parameter it accepted and its own equipment writes the zero it is given.
Neither shape can be had from the catalogue, which records the items a row carries and not how the
row is built. What would be wrong is one package reading it both ways, or either side not mentioning
the other. Those test projects reference `Barbatos.SecsGem.Catalog` while the libraries do not and
must not - the dependency is the test's, not the layer's.

**And counting the reader sites is the only thing that finds an undriven one.** The matrix chapter
added two `ACKC7` readers and one `PPGNT` reader, counted what was there, and found **four readers
that had never been driven at all**: the plain verify, the formatted verify, the availability
question and the formatted load inquire. None of them was wrong - a comparison of enum against table
passes whether or not a call exists - so what was missing was the proof, and four chapters had each
added a reader without adding its line. The counts are in the Gem package's API reference so a sweep
can check them: `ACKC7` at seven sites, `PPGNT` at four, `CMDA` at four, `GRANT` at two, `CPACK` at
one.

**An acknowledgement item with a reserved range needs a member at the first reserved code**, and the
reader has to fold the range onto it rather than casting. Sixteen of GEM's sixteen such items do;
twelve of them did not until a sweep found them all at once, and `(SomeAcknowledgement)ReadCode(...)`
is the shape to look for. Comparing the enum with the table is not enough on its own - drive a
machine that answers a reserved code, because a boundary that is right in the enum and unused in the
reader passes every comparison.

**And a new enum escapes both checks**, which the chapter after that sweep proved by writing CMDA
without the member. The comparison file is a list somebody has to add a row to, and the author of a
fresh enum is the author of its reader in the same sitting, so nothing disagrees with them. Adding
the row is therefore part of adding the enum, not a follow-up - and folding a reserved code onto an
existing refusal is not a substitute for the member, because it reports a refusal the machine never
made.

**So does a new READER of an old item**, which the stream 7 chapter proved the very next turn: CMDA
had its member and its row in the comparison, and the two new sites that read it were undriven, so
a control moved the boundary at one of them with the whole suite green. ACKC7 had the same hole
once, with one of three sites driven. The rule is per site and not per item - `ReadNamedCode` and
its siblings are easy to grep for, and `GemReservedAcknowledgementTests` is where each new one gets
a line, and the stream 6 chapter found one that had been undriven since it was written - the spool
reply's, which no drive had ever covered, and the matrix chapter then found four at once. The
counts live in that package's API reference so a sweep can check them, and in the paragraph that
records how those four were found.

**And `GemReservedAcknowledgementTests` could itself hang rather than fail**, which the stream 7
chapter found the way everything here gets found: a control made a host send the wrong function, the
hand-built machine had nothing to answer it, and the run died on a T3 the `FakeTimeProvider` never
advances - so the file built to catch an undriven reader reported nothing at all. Its `DriveAsync`
is bounded on the real clock now. That is the fourth place this trap has been found and the pattern
is always the same, so it is worth stating as a rule: **in a suite on a fake clock, every await of a
reply needs a real-clock bound**, because the failure mode of not having one is silence rather than
a red test. A control runner that counts "Failed: 0" must also notice a run with no summary line.

**There is a blanket version of that bound and it costs one token per test**: `[Fact(Timeout = n)]`.
xUnit v3 races the test against a delay and reports a real failure - verified here, not assumed -
and it also cancels `TestContext.Current.CancellationToken`, so it catches awaits inside the library
as well as the ones a test can see. The one cost is xUnit1069, which wants each such test to name
`TestContext.Current.CancellationToken` itself and cannot see that a pair helper already is it, so
the project suppresses the analyser in its `.csproj` with the reason written down.

**`Barbatos.SecsGem.Recipes.UnitTests` and `Barbatos.SecsGem.Gem.UnitTests` both carry it on every
test now**, the second because the **fifth** instance turned up there one chapter later and could
not be fixed per-await: a control that removed S1F9 from the equipment's routing table left the
host waiting on a T3, and the await was a plain `GemHost` call in a test rather than a pair helper.
**A per-await bound has to be added at every site, and that is why it keeps failing** - this trap
has never once been caught by the bound someone remembered to write. Put the attribute on a new
test project from the start, and on an old one the first time it bites. **And bound the control
runner's own `dotnet build` and test exe**, because a hung run makes the runner sit forever: mine
sat for fifty minutes before anybody looked.

**The sixth was `Barbatos.SecsGem.ControlPrograms.UnitTests`, and it is a project that HAD the
attribute** - on the file store tests and the new block tests, the two files a chapter had written
since, and on none of the five older ones. Three of the block request's controls hung, every one of
them in an older file that called the new method: a host waiting on a block the equipment could no
longer send. So "on an old project the first time it bites" means **every test in the project**,
not the files the chapter touched - the hang is in whichever test calls what the control broke,
and a chapter that adds a method adds it to the older tests' every-primary sweep too.

**A wait on the harness's record of a message is not a wait on the handler's log**, and that is a
flake eight tests in four packages were carrying. The pair helpers enqueue `(stream, function)` in
the route *before* calling the end under test, so a test that waits for `Asked.Count > 0` and then
asserts a warning is asserting something the handler may not have written yet. The suite won that
race every time for months and lost it once under load, in a full 24-project sweep - which is the
only place it can be found, because each file passes on its own however often it is run. **Wait for
the thing the assertion reads.** Every one of those waits now has a second one after it, on the
log's own count.

**A log assertion matched on a short identifier can be satisfied by the temporary directory's own
name.** The durable stores log the identifier they could not read, and the shared record directory
logs the *path* beside it - and a directory named `barbatos-sp-<guid>` contains almost any digit you
care to look for. So `line.Contains("7")` passed with the store's own warning deleted, and only a
control found it. Match on the store's own words - `"service program 7"`, `"data set 42"` - and treat
any assertion a stray hex character could satisfy as no assertion at all.

**An item handed to a `SecsMessage` becomes that message's, and a store's own item is not the
message's to dispose.** Two defects, both in the recipe attribute pair, both found by the chapter
that added a second reader of it. `RecipeCodec.AttributeBody` put the store's `SecsItem` straight
into S15F28, and the reply disposed it on its way out - so the first host that read an attribute
destroyed it. And `TryReadAttributeSet` handed the arriving item to the store, which then kept it
past the transaction that owned it, where `TryReadRecipeBody` two methods away had been copying for
exactly that reason. Every other body in these packages is built from fresh items - a version and a
lock token each decode a new one out of their bytes - so the rule was already universal and had one
exception.

**What hid both for a chapter is the FORMAT.** An `A[n]` decodes into a `StringItem` holding a
string, which owns nothing and survives any dispose; only an array format above
`SecsCodecOptions.PooledPayloadThreshold` - 1024 bytes - borrows a buffer the codec hands back. Every
test of the pair set text, so nothing could fail. So **a test that means to prove a lifetime needs a
format that actually pools**: the first draft of this one used a 4 KiB `A[n]` and passed with every
copy removed. It also has to read the value *after* the pool has been churned, and to churn it by
hand - a second exchange decodes the same bytes into the same size class and writes the value back
unchanged, which is a control passing for the wrong reason. And `ArrayPool` keeps one buffer per
bucket in the returning thread's own slot where nobody else can rent it, and the thread that
disposes a message is never the test's, so **one large value hides in that slot and two do not**.
The test sets two, and ten controls land on it.

**And the item has to come from the CODEC, not from the test's own array** - which is the same
mistake one layer down, found by the chapter after. `SecsItem.B(someArray)` borrows nothing however
large it is: only an item the codec decoded owns a pooled buffer. So a test that hands a store
`SecsItem.B(new byte[4096])` and then proves the reply did not eat it proves nothing, and the
control passes with every copy removed. `SecsItem.Decode(item.ToByteArray())` is how a test gets a
pooled one by hand, and it is worth knowing which rows can even reach the hazard: a value that only
ever arrives from an application - a namespace attribute, since no row in the reference sets one -
is never pooled unless the application decoded it, where a value a host sends always is.

**And the churn is load-bearing only where the store holds BYTES**, which the sweep below found out
by running the control without it. A store that re-decodes a value answers the second request from
the bytes and writes the borrowed buffer back unchanged, so nothing fails unless the pool is churned
between the two reads; a store that holds the ITEM has nothing to restore it, and the next exchange
rents the buffer and writes its own frame into it - the value comes back as somebody else's HSMS
header, with no churn at all. So **keep the churn and do not trust it**: which half of the hazard a
test is sitting on decides whether its absence is visible, and only a control says which.

**Both mistakes were then swept for in all twenty-seven packages, and the reply half was found once
more: `Barbatos.SecsGem.ItemTransfer` put a store's own `ATTRDATA` into S21F4.** The same two E39
items, the same hand-off, one package along - and its own remarks had *described* the hazard and
called it the caller's, asking an application not to dispose an attribute "while the store holds
it" when the reply doing the disposing was the library's. So **a stated reason can be right about
the bytes and wrong about whose job it is**, which is a second way for a reason to go stale: not
out of date, but aimed at the wrong party from the start. The fix is the recipe one, and it belongs
in the codec rather than in the two stores shipped with the package, because `IItemStore` is public
- a store an application writes cannot be made to keep bytes, and the body builder is the one place
every store's answer passes through.

**The sweep's other half is where it found nothing, and the reason is the same sentence three times
over: a store that keeps what a host sent keeps BYTES.** `Barbatos.SecsGem.DataSets`
(`DataSetPayload`), `Barbatos.SecsGem.Objects` (`ObjectAttributeStore`, which wrote the rule down
first and whose `EchoListBody` already copied the one body that echoes a request),
`Barbatos.SecsGem.ControlPrograms` (`CPBODY` copied with `ToArray`), `Barbatos.SecsGem.Recipes`'
lock and version, and every one of the eight durable stores through `DurableRecordDirectory` - none
of them can hold an item, so none can lose one. `Barbatos.SecsGem.Gem` carries items at twelve
public surfaces and states at each which end owns what: a variable's `Read` returns a fresh item
the message takes, a constant's `Write` is handed one it must not keep, a remote command's
parameters and every received report, trace sample and unformatted datum are views whose life is
the handler, and `TraceRun` disposes the group it is filling. `Material`, `WaferMap`, `Carriers`,
`Substrates`, `ControlJobs`, `ProcessJobs`, `Subsystems` and `PerformanceTracking` carry **no
opaque item at all** - every body they build is made of parsed values - which is why the four
object providers on stream 14 are safe without having to say so. And the keeping half cannot happen
in stream 21 at all: **no row sets an attribute**, so `Add` is the only door and nothing a peer
sends reaches it.

**One thing the fix costs, written down because it is a consequence and not a defect.** A store
that holds bytes decodes a fresh item per request, the codec copies it, and the fresh one is read
once and dropped - so the rented buffer behind a large attribute is never handed back and the pool
allocates another. Decoding unpooled instead would trade the rental for a plain array, and a large
enough attribute would land on the Large Object Heap, which is a non-negotiable here. So the rental
is the cheaper reading, and **it is not observable on a wire**: a buffer nobody returns is never
lent out again, which is why there is no test for it and only a remark in both file stores.

**A list of n is n, and only the host's own empty list means every.** Chapter 98 went looking for
padded identifiers and found list readers that skipped what they could not read - a zero-length
`U4`, text where a number belongs, a number no `U4` holds, a blank name - so a list of one
unreadable element came out as the list of none, which rows in three packages read as
*every*: every status variable, every event switched, every program deleted, every attribute. And
five single-identifier rows read an unreadable one as zero, a real identifier. A row that changes
something refuses the element with the code it already has; a row that answers keeps the position
with a zero-length item, E5's answer for an identifier the machine lacks; a provider is never
handed an empty list nobody sent. **So when a reader skips an element, ask what the shorter list
means** - and drive a bare value as well as a list, because the bare branch is the one a control
removed unseen.

**A list of n parameters is n too, and a command runs with what the host sent or not at all.**
Chapter 99 asked the same of every parameter list and found the shorter list doing the other harm:
not *every*, but *less* - S2F41 ran START with three of the host's four parameters and answered
`Accepted`, S16F17's reply was one code short and every code after the gap named the wrong
parameter, a wafer map came back a row short. The row's own codes refuse it - `HCACK` 3 naming each
`CPNAME` with its `CPACK`, one `CPACK` per entry, `PJACK` 1 - and a repeated name is refused where
the handler gets a dictionary and kept where the store gets a list. **And chapter 98's sweep had
missed one of its own class**, because it searched for the loop it had already seen: `ProcessJobs`
reads its identifier lists through a helper with another name, and S16F25 with one unreadable
material identifier unbound all of them. So a sweep for a defect is a sweep for **what the code
does** - every reader of a list - and not for the shape of the first instance.

**And a reply's list of n is n at the end that reads it.** Chapter 100 gave the host the S2F42
list chapter 99 had the equipment fill: `GemHost.SendCommandAsync` returned `HCACK` alone, so the
refusals the equipment had just learned to name went nowhere a host could see them. Reading it
whole found the same defect at `SubsystemHost`, one package along: S18F2's faults kept only the
entries of two with a code it could read, so a machine that refused a parameter without a code was
reported as having refused the others alone. A fault list is the machine's answer, and an entry
it cannot read keeps its place as `Other`. **So when an equipment end starts saying something new,
read the host end that has to hear it** - a reply nothing surfaces is a refusal nobody learns of.

**And a listing of n is n, or no answer**, which chapter 107 decided for the four transfer packages
after six others had already taken it. A host compares a directory with its own copy, so an entry
left out is not a row lost: it is the claim that the machine does not hold that recipe, and the host
acts on it - it sends the recipe again or creates the namespace. All four had logged the shortfall
and returned the rest, on the ground that "a directory missing one row is still a directory", and a
log line is not something a caller can branch on. So a host-side listing throws when an entry's
**identity** cannot be read. Two things do not throw: a column that is only absent or only reported,
which costs itself (chapter 106), and a **fault list**, where the verdict stands without the name and
the entry keeps its place. **So before choosing between throwing, skipping and keeping a place, ask
what the caller concludes from what is missing.**

**And skipping is right where the machine is what said it**, which chapter 108 found by asking that
of `GemHost`'s own rows. This library's S5F6 answers an alarm it does not have with a zero-length
item in the alarm's place, E5's own convention, so a host that threw for every entry it could not
name would have thrown at this library. A zero-length entry says "no such thing" and leaving it out
says the same - but only where the host asked by name, because a machine listing what it has names
each of them. **So read the equipment end's writer before tightening the host end's reader.** The
same chapter found a cast doing what the clamp chapters had grepped `Math.Min` for: `(uint)` on an
identifier no `U4` holds is not a clamped number but a small one, so variable 4294967297 came back
as variable 1. A narrowing is found by grepping for the cast as well as for the clamp.

**And a `null` that means "no such thing" is the machine's to say**, which chapter 109 asked of
every row that fetches one thing. Those rows carry no acknowledgement, so a zero-length body is how
they say no - and sixteen host methods in four packages said the same for a body they could not
read, so a recipe in a format this end does not represent was a recipe the machine did not have, and
a host sends one of those. The zero-length body is `null` and everything else that cannot be read
throws. **So when a method returns `null`, list the bodies that produce it**: one of them is the
machine's answer, and each of the others is this end's failure wearing it. The same question found
the harm at an equipment end, where the word nobody could read was not `null` but the empty string:
S18F7 wrote it, and answered `Accepted` to a host whose float had just cleared the variable.

**A value nobody could read is not the mildest value.** Chapter 110 read the stream 14 providers for
the empty string and found it was the smaller half: a control job's `StartMethod` nobody could read
was `Automatic`, a process job's order was arrival sequence, its flag was true and its pause event
was event nought. Each had a remark calling it the safe answer, and a misspelt `HostInitiated` made
a job start by itself. "Safe" was judged for the machine; the host was told `Successful` for
something it had not asked for. **So where a row has a code to refuse with, a default belongs to a
field nobody sent**, never to one that arrived and could not be read. And read every value before
writing any: three of the four wrote one attribute at a time, so a refused set left its first half
behind.

**An empty name is a real name, so an unreadable one must not become it.** Chapter 111 finished the
codecs, and in each the empty string already meant something: any type to E39, every type to stream
21, the unnamed namespace to stream 15, a wafer nobody has identified to stream 3. So a delete, a
copy or a move whose name nobody could read was carried out on whatever the empty name stood for.
**So ask what the empty string means in a field before letting a helper return it** - and let only
an item with nothing in it say so. Two of its kind came with it: a `U4` of two values is not the
name the first of them spells, and a line an operator is to read is not left out of the message
silently. **A reply's own names went the same way in chapter 112**, and what decides there is what
the name is for: one the far end minted - S14F6's `OBJID`, S4F20's `TRJOBID` - is the only way to
address what was just made, so a success without one is thrown with whatever came beside it; one the
reply is filed under refuses the reply; one beside a verdict or shown to somebody costs itself.

**And an echo that names something else is the caller's to see, or it is no answer.** Eleven host
rows compared the name in a reply with the one they had asked about, logged a difference and handed
the answer over, "the same choice `Barbatos.SecsGem.Objects` makes about S2F64" - and that choice is
about a `DATAID`, this end's own number, where chapter 113 found it applied to names. What decides
is what the method RETURNS: a program, a block or a status carries the machine's own name for it, so
another one is there to be compared; a revision, a state, a payload or a list of attributes comes
back alone, and there a caller files one thing's contents under another's name with nothing but a
log line to say so. **So ask of a method that returns a bare value how its caller would learn it
belongs to something else** - and grep for the readers that never looked, because the worst three
were not on the list: S7F6 handed over a recipe's bytes and S15F28 and S15F52 an attribute's value
without reading the name beside them at all. An empty name is a machine that did not say, a padded
one is the same name, and an `SSID` spelled as text where it was asked as a number names the same
subsystem.

**And where the place is the only name, the count is the echo.** S1F4, S2F14, S2F56, S2F58 and S2F60
carry values and no identifiers, so chapter 114 made a list of another length than was asked for
throw: the code had said such a reply "cannot be lined up", logged it, and handed it over to be
lined up. An empty list stays an answer, because it lines up with nothing. A list whose entries name
themselves is the other case - S14F20, S14F22 and S16F24 - and there one left out is visible to a
caller who looks by name, so the documentation says to: every entry being a success is not every
object having been done.

**Two ends of one library agree with each other whatever they write.** Chapter 115 went to count an
S6F1's samples and found there was no list for each sample to count: the row carries one list of
`SV`, as S1F4 does, and this repository's equipment had nested one per sample since the row went in,
with its own host reading the same nesting and every trace test green. The catalogue records names
and not nestings, so nothing here could object; two independent implementations that publish the
body settled it. **So where a nesting was inferred, find somebody else who wrote it down** - and
test the message, not the round trip. The count then came from the end that knows: the host that
sent S2F23 remembers the width, keeps it after the trace ends because a spooled group arrives late,
and says it does not know where it does not.

**One source agreeing with itself is not evidence, and a hundred chapters measured one source.**
Chapter 116 compared the catalogue with two independent implementations. All 105 definitions they
cover are the same transaction; of the 45 illustrations, 18 are another one - S16F17 takes jobs off
the queue there and changes a job's parameters here. Every measure in this file asks how the
reference agrees with itself, and stream 16 passed all of them, because a consistent invention
passes a consistency check. **So before serving or refusing an illustrated row, ask a second source
what the number means**, and say in the package when nobody could be asked.
`SecsCatalogSecondOpinionTests` holds the 18.

**And a list of the packages that read an item is a claim about every package.** Chapter 101
closed S2F49's tolerances in `Barbatos.SecsGem.Objects` and found that package had read `HCACK` and
`CPACK` off S2F50 since the enhanced half went in - while the agreement sentence above named three
readers of each, and the fourth was asserted nowhere: its `HCACK` enum had no member at the first
reserved code, and its host read a zero-length one as success. The same chapter found HANDOVER
saying chapter 98 had refused the clamp onto 4294967295 everywhere else, and a grep for
`Math.Min(..., MaxValue)` finds about seventy sites in eleven packages. **So a sentence that says
*every* or *everywhere* is checked with a grep before it is written, and again before it is
believed** - the grep for an item is its name across `src/`, not the packages somebody remembers.

**A clamp keeps order and loses identity.** Chapter 102 classified the sixty-eight `Math.Min(...,
MaxValue)` sites that grep found, and one question sorted every one: does this end *match* the
number or only *order* it? A space compared with a `LENGTH`, a block size a receiver grants or
reduces, a code compared with a table that stops short of 255 - each comes out of every comparison
the same at 4294967295 as above it, so the clamp loses nothing. An identifier, a correlation
`DATAID`, a block number, a length the body is checked against - each is another number once
clamped. The codecs' own reason, that refusing "would hide which data set the sender's bug is
about", was copied from package to package and defeats itself there: **the clamp does not hide the
data set, it names a different one**, and a refusal is what leaves the sender's number in the trace.
So a matched number is read as itself or the row refuses with the code it already has for a body it
cannot read; a field that is there and unreadable refuses, and only one that is absent keeps its
documented default. HANDOVER carries the classification, and the nine clamps still there.

**And a reported number is a third case**: a directory's length column, a `QUA`, a `TTC` or an
`ERRCODE`, handed to the caller and neither ordered nor matched by this end. Refusing the body for
one would throw away an answer over a column nobody acts on, and a `uint` property cannot say
"unreadable" - so chapter 106 made the properties nullable. **`null` is a number nobody gave or
nobody could read, and it costs that number alone**: the entry is still listed, the refusal still
stands, the event is still raised. It goes back out as a zero-length item, so a store or a delegate
that does not know can say so too. Give a new reported number a nullable type from the start.

**And look past the clamp for the code that decides whether there is an error at all.** The same
chapter grepped for `ERRCODE` instead of for `Math.Min` and found `Barbatos.SecsGem.Objects`, which
had no clamp to find: S1F20 and S14F26 read a code in a format they did not know as nought, and
nought there is *nothing wrong* - and S2F52 and S2F54 cast a `U2` of 256 to a byte, which is an
acceptance. Two more came from asking who could ever *send* one: `ObjectAttributeError`'s
constructor was internal, so no provider outside the library could report an error, and
`CompositeObjectProvider` inherited two of the interface's defaults, so with two standards
registered neither an error nor a provider's own comparison got through. **So a type an interface
returns needs a public way to make one, and a composite needs an override for every default its
interface has** - neither fails to compile, and a test that uses the library's own provider sees
nothing. A test compares the composite with the interface member by member now.

**An event is raised only when its arguments can say what was not read.** Chapter 103 found every
stream 6 primary a host answers raising its event for a body it could not read, with the refusal
already set and nought where the number was - so a handler that set its own answer, accepting what
it stored or granting what fits, acted on a `DATAID` nobody sent, and a length of nought fits any
room. An exception post is still raised when it cannot be read, because its identifier is a string
that can be empty and its time a value that can be null; a `DATAID` is a number, and nought is a
real one. **So when a handler refuses a body, ask whether the event it raises could be told from
one that arrived whole** - if not, the refusal goes on the wire, the reason goes in the log, and
nothing is raised.

**And that rule had stopped one stream short**, which chapter 104 found through S18F13 - S5F1
re-addressed by an `SSID`. `GemHost` still raised S5F1 as alarm nought, cleared, S10F1 as a blank
message from terminal nought and S10F7 as the main console gone. A rule applied stream by stream
has to be re-asked of every row that shares a shape with one it reached, in whichever package
serves it. Two corollaries came with it. **The refusal is the one code that claims nothing**:
`Barbatos.SecsGem.Subsystems` answered an unreadable report with its configured acknowledgement,
`Accepted` by default, where `Other` says only that it was not taken. And **a primary that has a
reply gets one even when nothing in it can be read**: S4F1 and S4F17 with no readable port were
logged and dropped like the seven posted handoff steps, and the sender sat out its T3.

**Ask what nought means before letting it mean unreadable.** Chapter 105 did the last three
packages, and the clamp was the smaller half of each: the reader that clamped a wide number gave
nought for a word, a list or a negative one. In stream 12 nought is *map correctly received*, in
stream 16 it is accepted, performed, `Queued` and "not waiting", and in `Carriers` the absent value
did the same work - an unread port was "on no port", an unread location "no such carrier". So a
reader has three answers and not two: the value, **absent**, and **unreadable**, and only the caller
knows which of the first two an absence is. The reason the first clamp was written with went with
it: WaferMap's README said a clamped count "is visible in the data", and a clamped count is a number
the field holds, which is exactly what makes it invisible. **And a name is not a number spelled
out**: `Enum.TryParse` reads the text "77" as a state no member of the enum is, so read digits as a
code first and match names against the names.

**Rebuild after a control run before trusting the suite.** A runner restores the *sources* it
mutated and leaves the build output of its last control behind, and the catalogue's data file is
embedded in the assembly - so the first run after a control sweep can report a failure that is not
in the tree, and could as easily hide one that is. The S7F21 chapter spent a confused minute on
exactly that.

Older files here are **CRLF** where the newer ones are LF, `GemHost.cs` among them. A multi-line
mini-patch against one of those matches zero times until the patch text is converted, which has now
cost two chapters a confusing round of "the control found nothing".

After touching a `.csproj`, `Directory.Build.*`, `Directory.Packages.props` or anything else that
changes what gets packed:

```
pwsh build/package-smoke/verify-packages.ps1
```

It packs, then builds a consumer against the `.nupkg` files. A `ProjectReference` build resolves
assemblies from `bin/` and cannot see a packaging mistake - both found so far were invisible to the
whole test suite.

## Documentation is part of the change

A public API change is not done until the package's `README.md` (the nuget.org landing page)
and `API-REFERENCE.md` are both updated, plus the sample that demonstrates it.

**A chapter is not done until `CHAPTERS.md` has it.** The next number, the commit's subject as the
heading and its message as the body - the message is already written as the chapter's own account,
so nothing is re-derived. Its hash cannot be in its own commit, so the next chapter adds it. Then
check that the README's roadmap has a group the chapter belongs to. The roadmap used to have a row
per chapter and stopped at 47 while thirty-six more landed, because a row was a summary somebody
had to write; a log that is the commit message costs nothing to keep.