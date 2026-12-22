# Barbatos.SecsGem.Catalog

The SECS-II message set as reference data for **.NET 8, 9 and 10**: 524 stream/function pairs
across 20 streams, and 375 data items with their formats and standard code values.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern, allocation-conscious SECS-II / HSMS-SS / GEM stack
> for .NET 8, 9 and 10.

## Install

```
dotnet add package Barbatos.SecsGem.Catalog
```

## What it is for

A capture that reads `S6F11` makes you look it up. One that reads `S6F11 W Event Report Send` does
not.

```csharp
using var message = new SecsMessage(6, 11, replyExpected: true);

message.ToString();    // S6F11 W
message.Describe();    // S6F11 W Event Report Send
```

That is the whole point of the package. It is a lookup table, not a protocol: nothing here sends,
receives or validates anything.

```csharp
SecsCatalog.NameOf(2, 41);        // Host Command Send
SecsCatalog.Describe(5, 1);       // S5F1 Alarm Report Send

SecsCatalog.TryGetMessage(6, 11, out var info);
info.Direction;                   // EquipmentToHost
info.IsPrimary;                   // true
info.ReplyFunction;               // 12
info.DataItems;                   // DATAID, CEID, RPTID, V

SecsCatalog.TryGetDataItem("HCACK", out var hcack);
hcack.Format;                     // SecsFormat.Binary
hcack.MeaningOf("4");             // Acknowledge, command will be performed with completion signaled later
```

It also fills in the one field the binary wire format cannot carry:

```csharp
using var message = new SecsMessage(6, 11) { Name = SecsCatalog.NameOf(6, 11) };
Console.WriteLine(message.ToSml());   // EventReportSend: 'S6F11' W ...
```

## What it costs

One embedded 40 KB resource, parsed on the first call into frozen lookups. Referencing the package
costs nothing until you ask it something, and nothing uses reflection, so it trims and AOT-compiles
like the rest of the stack.

524 messages as generated C# would have been thousands of lines for the compiler to chew through on
every build, to produce a table that is read at most once per process.

## Where the data came from, and what that means

**It was not built from SEMI E5.** It was built from a public SECS-II reference tool, and E5 is the
standard - buy it if you are implementing against it. Provenance is in
[ThirdPartyNotices.txt](../../ThirdPartyNotices.txt).

Five things follow, and all five are visible in the API rather than buried here. A sixth - the
source's own hedge on its entries - is deliberately not in the API, and the section below named for
it says why.

### 405 of the 524 entries are a representative subset

The reference flags them itself, and the flag is carried through:

```csharp
info.IsRepresentative;   // true for 405 of 524
```

They cluster in the higher streams - all 54 of S15, 34 of S20, 28 of S16 - and S9 has none flagged
at all.

Treat a representative entry as a good index into E5, not as a definition to implement against. A
catalogue that presented all 524 with equal confidence would be claiming more than it knows.

### A second opinion

One source can be wrong without anything in this repository noticing, so chapter 116 asked two that
were written independently of it: the `secsgem` Python package, 0.3.0, and the default SDL file in
the documentation of Ignition's SECS/GEM module. Neither is E5 either. Between them they name 150 of
the 524 rows, and most of those only one of them does:

| here | covered there | the same transaction | another transaction |
| --- | --- | --- | --- |
| 119 definitions | 105 | **105** | 0 |
| 405 illustrations | 45 | 27 | **18** |

So the flag means what it says, and more sharply than "check it". A definition has held up every
time it could be checked. An illustration that could be checked was a different message two times in
five, and the other 360 could not be checked at all.

| Row | Here | There |
| --- | --- | --- |
| S3F25/F26 | read a carrier's identifier | port action: `PORTACTION`, `PTN`, parameters |
| S3F27/F28 | ask for a slot map | change access mode: `ACCESSMODE`, a list of `PTN` |
| S5F13/F14 | the machine says it is recovering | the **host asks** it to recover: `EXID`, `EXRECVRA` |
| S6F21/F22 | data cell report, which nothing here serves | annotated individual report, asked for by `RPTID` |
| S14F9/F10 | tell an object to do something | create an object |
| S16F1/F2 | create a process job | the inquire before a multi-block message |
| S16F15/F16 | add material to a job | create several process jobs |
| S16F17/F18 | change a job's parameters | **take jobs off the queue** - an empty list takes all of them |
| S16F19/F20 | where a job is in the queue | list every job with its state |

**Do not point a host built on one reading at a machine built on the other.** The function number is
all that says which message it is, and S16F17 is the pair to think about: a body that means "change
this job" on one side starts with the name of a job to remove on the other.

Other rows are the same transaction with a different body there: S3F17 begins with a `DATAID`
and ends with a list of attributes, S5F9, S5F11 and S5F15 carry more than here, S6F8 carries data
sets, and S14F1 to S14F4 name the objects by `OBJID` in a list of their own and answer with a list
of errors beside `OBJACK`. `SecsCatalogSecondOpinionTests` holds the list of 18, so correcting one
is a decision rather than an edit.

### Ask a stream, because that is the form the question comes in

```csharp
SecsCatalog.TryGetStream(16, out var stream);

stream.Provenance.MessageCount;              // 28
stream.Provenance.DefinedCount;              // 0
stream.Provenance.IsEntirelyRepresentative;  // true
stream.Provenance.UndefinedDataItems;        // JOBSTATE, MTRLID, PJACK, PJID, QPOSN
```

Nine streams have **no definitions at all** - 3, 4, 15, 16, 17, 18, 19, 20 and 21 - and this README
used to say that the streams this repository implements against were the well-covered ones. That
was wrong, and the property is what made it obvious: **stream 3 is E87's carrier actions and
stream 16 is E40's process jobs**, both implemented here, both entirely representative.

So `IsEntirelyRepresentative` is not a veto. It means *check this against something else*, and
there are two things to check against:

- **the dictionary**, through `UndefinedDataItems` - a body naming items the same catalogue defines
  can be read against them;
- **the standard's own subject matter**, which is a human reading and the reason this section
  exists rather than a confidence score.

Stream 16 passes both, **and passing them was not enough**: every one of its rows another
implementation could be asked about is a different message there, as the section above lists. Eight
of its thirteen item names are defined - `CMDA`, `CPNAME`, `CPVAL`, `HCACK`, `PPID`, `RCMD` among
them - and its 28 rows cover additional material, parameter change, queue position, queue reorder,
material binding and queue status, which is E40's subject and far more than a template would
produce.

### Stream 17 is the one that failed that check

The catalogue calls S17F1 a *Control Job Create Request*, and SEMI E94 is the control job
standard, so the table reads at a glance like E94's missing message set. **It is not one**, and
this repository implements none of it. Three findings, each pinned by a test:

**It is stream 16 with the nouns swapped.** Every function number, direction, reply partner and
item list in the control job half is stream 16's with `PJ` rewritten to `CJ`:

| | S16 | S17 |
| --- | --- | --- |
| F1 | Process Job Create Request · `PJID,PPID,MTRLID` | Control Job Create Request · `CJID,PJID` |
| F3 | Process Job Command Send · `PJID,RCMD` | Control Job Command Send · `CJID,RCMD` |
| F5 | Process Job Status Request · `PJID` | Control Job Status Request · `CJID` |
| F11 | Process Job Event Report Send · `PJID,JOBSTATE,TIME` | Control Job Event Report Send · `CJID,CJSTATE,TIME` |

And the other half is stream 2 the same way: `S17F9 Trace Request` carries `TRID,DSPER,TOTSMP,REPGSZ,SVID`,
which is `S2F23 Trace Initialize`'s body unchanged, same direction. Nothing in the stream goes
beyond either template.

**Its key items are defined nowhere.** `CJID`, `CJACK`, `CJSTATE` and `DCID` have no dictionary
entry. That was read for several chapters as "so there is no format to encode them as", and for
`CJID` it is not true: `CTLJOBID`, two lines below, is the dictionary's own control-job identifier
and a defined `A[n]`. What the four names really show is the disagreement in the next paragraph, and
the refusal rests on the subject matter rather than on them.

**And the two control job items the dictionary does define are named by no message at all.**
`CTLJOBID` is there, and `CTLJOBCMD` is there with E94's six command values - `START`, `STOP`,
`PAUSE`, `RESUME`, `CANCEL`, `ABORT`. No message row in the whole catalogue uses either. Two halves
of one reference disagreeing about one standard's own item names is what an extrapolation looks
like from the outside.

The content settles it. E94 creates a control job from its **material** - a carrier input
specification - and `S17F1` creates one from a `PJID`, which is backwards: process jobs are made
from a control job's material, not the other way round. `ControlJobManager.Create` takes carriers, a
process order and a processing specification, and none of those appears anywhere in stream 17.

So [`Barbatos.SecsGem.ControlJobs`](../Barbatos.SecsGem.ControlJobs/README.md) drives E94 over
stream 14 as object services, which is how E94 says a control job is created, commanded and read -
and a codec for stream 17 would be this library inventing a wire and calling it E94.

**That argument is a measure now, and it was not one for several chapters.** It sat here at length
while the partition filed these four rows under `CJID`, their undefined identifier - and `CJID` was
never the reason, because `CTLJOBID` is the dictionary's own control-job identifier and a defined
`A[n]`. The measure the partition was missing is this section: **the row describes a transaction the
standard it names does not have**, and all three of the facts above are in the catalogue rather than
in a reading of E94, so it can be checked. A rule stated in a README with no row in the record is a
rule that gets re-derived as something else.

#### And the three rows that are not about control jobs

All of the above is about four of stream 17's seven primaries. The other three are a different
subject: S17F7 is a data collection plan and S17F9 and S17F13 are **tracing**, which is E5's own
and which `Barbatos.SecsGem.Gem` already serves. Those two are the only pairs in the stream whose
every item is defined, so the argument above does not reach them and a re-read was owed.

| row | what decides it |
| --- | --- |
| S17F7/F8 | `DCID` is its whole body, undefined, and named by stream 17 alone - and the one addressing name left in the repository with no twin row and no definition to read a format off, where `RCPNS` and `CJID` both had one |
| S17F9/F10 | the same five items as **S2F23**, in the same order. One capability, two stream numbers, so serve one or the other - and S2F23 is one of the reference's **definitions** where S17F9 is one of its illustrations |
| S17F13/F14 | stopping a trace is S2F23 asking for no samples, which `GemHost.StopTraceAsync` sends. What this would add is a *reason* - `ACKA` with `ERRCODE` and `ERRTEXT`, where the dictionary gives `TIAACK` two codes and nowhere to put one |

That last one is the S1F19 argument, and it did let that row in: the only attribute get in the
reference that can say why it failed. For four chapters what differed was stated as a **ratio** -
S1F19 is one row of a stream this library serves almost entirely, where this would be one pair of
seven - and a refusal here states a name, not a figure. So the ratio has been replaced.

The name is the **acknowledgement**. S14F2, the row S1F19 duplicates, carries no acknowledgement
item at all: a failed get there had nothing whatever to say, and `ERRCODE` with `ERRTEXT` was the
difference between silence and an answer. S2F24 does carry one, and what this library puts on a wire
for it is E30's **six** codes with five distinguishable refusals - not the two of a dictionary entry
the reference itself says it inferred from the item's name. So S17F13 would add free text over five
named refusals, which is a smaller thing than the row it is being compared with.

The **routing table** reading that used to stand here - that declaring the stream turns an honest
S9F3 into an S9F5 for the rest, inviting a host to keep asking - is retired, and the reason it had
to go is that it was true of every partially served stream in the repository. Stream 15 answers S9F5
for four of its twenty-seven pairs and nobody calls that a claim - and stream 20, seven of whose rows
are served now, answers it for ten of its seventeen.
`SecsCatalogRefusalPartitionTests` records what replaced it, row by row, for all twenty-four rows it
used to hold.

`TRACK`, S17F10's acknowledgement, is also the last loose end of the `TIAACK` correction two
chapters earlier: GEM documents its trace acknowledgement under that name, S2F24 carries `TIAACK`,
and `TRACK` is a real `A[n]` with no table that belongs to **streams 4 and 17 and means something
different in each** - a transfer job acknowledgement twice in stream 4, a trace acknowledgement once
here. In stream 4 it at least sits beside an `ERRCODE` and an `ERRTEXT`. In S17F10 it is alone.

### One entry was wrong, and is corrected

The first comparison covered the 39 messages this repository implemented at the time, and 38 of them
matched the reference exactly. The exception was S6F11 and S6F12, which it had reversed - naming
S6F11 an "Event Report Request" travelling host to equipment.

It is the other way round: GEM equipment **sends** S6F11 and the host acknowledges with S6F12
carrying ACKC6. The GEM layer in this repository does exactly that, under test, and the sample does
it over a socket. So the catalogue carries the corrected pair, and a test pins it so that
refreshing the data cannot quietly put the error back.

That 38-of-39 ratio was the number to carry away for several chapters, and an audit of the whole
table has replaced it with a better one. All 524 rows were compared against the reference row by row
- whether the row exists, which way it travels, primary or secondary, which function answers which,
and the item list - and so were all 375 dictionary entries, down to every type, every length, every
coded value and the wording of each value's meaning. **520 rows and all 375 entries agree.** The
four that do not are this S6F11 fault and the S6F1 and S6F2 rows it displaced, which is one mistake
and not four.

So the transcription is better than 97%: 99.2% of the rows and the whole of the dictionary. The
conclusion is unchanged, because the limit was never transcription - it is the section after next.

The audit also found a **second witness** for this correction, and it is the better of the two
because it does not rest on this repository's code being right. The reference's own item dictionary
places `SMPLN` and `STIME` in S6F1 and `ACKC6` in S6F12, and its message table hands out the name
"Event Report Request" twice and "Event Report Data" twice. Under the reversed reading two tabled
definitions would be named by no row at all. The source disagrees with itself here, and the
catalogue sides with its dictionary.

And finding nothing else wrong is what made the method worth keeping. `SecsCatalogPairTests` pins
the three invariants the audit had to compute by hand, the sharpest being that a reply travels the
opposite way from its primary, across all 250 pairs - which was guarded nowhere, because every
direction assertion in the suite had named its own rows. A control that reverses one reply now fails
exactly one test of 213, and failed none at all before that file existed.

### One entry disagrees and is left alone

S6F23 and S6F24 are the spooling pair. The reference flags both as a representative subset and
gives S6F23's body as `DATAID`, with `RSDC` listed as `U2`. E30 has S6F23 carry `RSDC` - 0 to
transmit the spooled data, 1 to purge it - and `RSDA` comes back in S6F24.

`Barbatos.SecsGem.Gem` implements the E30 reading, and the catalogue still says what the reference
says. The reason used to be that there was only my reading of E30 against theirs, and rewriting
their data on that basis would make the catalogue look more authoritative than it is. The audit
retired half of that: **the reference has no reading of these two items to be against.** Its own
notes say both were *inferred* - `RSDC` as a wafer-map row-data count, `RSDA` by analogy with
`BINLT` and `RSINF`, both "exact SxFy not confirmed" - and no row in the reference names either, so
both sit among the 213 definitions below. A reading against an admitted blank is not reading
against reading.

What keeps the row as it is, is narrower and it is about the row: S6F23's body is a claim in the
**message table**, where the item notes have nothing to say, and the audit found no second witness
there either way - the S6F11 correction had two. So the catalogue carries the reference's row, the
GEM layer reads RSDC in any numeric format, and the item's own type binds nothing.

### The source hedges 151 of its own entries, and the hedge is not carried

151 of the 375 dictionary entries carry a note on the entry itself saying that the type, the code
table or the meaning is *best-effort*, *inferred*, or *not confirmed against official SEMI E5*. 33
of those 151 carry a full table of values anyway. None of it is in the data file, and that is a
decision rather than an oversight.

`IsRepresentative` is carried because it is the source reporting what **E5** says about a row - that
the body shown is a subset - which changes what you may conclude from the row. A per-item confidence
flag would report what the source says about **itself**, and carrying it would make the other 224
entries look verified, which is a stronger claim than this package can make about any of them. The
blanket statement that opens *Where the data came from* is the honest version, and it covers all
375 without pretending to know which of them is which.

So read the note at the source, in the one place it matters: where a decision rests on a single
entry. The chapter that paid for that rule is `TIAACK`. The dictionary gives it two codes, accepted
and denied, while `Barbatos.SecsGem.Gem` implements E30's six - which reads like this library
overruling the reference, until the note on the entry turns out to say the meaning was inferred from
the item's name, and inferred as *Track-In Acknowledge*. S2F24 is Trace Initialize Acknowledge, and
the reference's own `Streams` for the item reads `[2]`, where a track-in acknowledgement would be
stream 16's business. The source contradicts its own gloss, so the six codes are the better reading
and not the local one - and the interoperability caveat still holds, because a machine built from
that entry answers 1 for every denial. `GemAcknowledgementsAgreeWithTheReferenceTests` says all of
this at the assertion.

### 74 names appear in bodies with no dictionary entry

`ACKC2`, `RIACK`, `PRACK` and 71 others are named by a message body and not defined anywhere in the
reference. `TryGetDataItem` returns `false` for them. The count is pinned by a test, so a refresh
has to be looked at rather than skimmed.

### 213 definitions are named by no message, which is the other direction

```csharp
SecsCatalog.Provenance;
// 20 streams, 524 messages (405 representative), 375 items: 213 unused, 74 undefined

SecsCatalog.TryGetDataItem("LOCID", out var item);
item.IsNamedByNoMessage;   // true
```

Ask a stream how firm it is before implementing against it; ask this before **quoting the reference
at anybody**. The two are different questions, and this one cannot be assembled out of the
per-stream measures: whether a definition is attached to any message at all is a fact about the
whole table, because an item nothing names is invisible from every stream at once.

| | |
| --- | --- |
| 375 | item definitions |
| 236 | distinct item names the messages use |
| **162** | both defined and used |
| **213** | defined, and named by no message |
| **74** | named by a message, and defined nowhere |

So both unanchored sets are larger than the anchored one, and that is worth knowing before anybody
treats a dictionary entry as a specification.

**It is evidence, not a verdict.** A definition no message names may simply be an item this
reference documented without documenting its transactions, and several are exactly that:
`CARRIERSPEC`, `CATTRID`, `CATTRDATA`, `PORTACTION` and `PODID` are E87's object items, and
[`Barbatos.SecsGem.Carriers`](../Barbatos.SecsGem.Carriers/README.md) ships on other grounds -
stream 3's carrier half and the stream 14 object services, neither of which needs those five names.
What the flag does rule out is reading such an item **in context**, because the reference supplies
no context: no neighbours, no direction, no reply.

### The storage service standard that this measurement sank

E88 - a stocker, as a standard of its own - was asked for and is not here, and the reason is a
measurement rather than a preference:

- **No stream in the catalogue carries a storage service.** Twenty streams and 524 messages, and
  nothing names a stocker, a zone, a shelf or a storage capacity.
- **The two items it would be built on are defined and named by nothing.** `LOCID` (an `A` item)
  and `SLOTID` (a `U1`) are both in the 213. That is the same signature stream 17's control job
  items have, and it means there is no message to read either item *in*.
- **The storage model this stack has already exists**, in `Barbatos.SecsGem.Carriers`, because
  S3F31 demanded one: that transaction means *tell me about all of your storage locations*, so a
  package implementing it needed somewhere for a carrier to be that is not a load port. A second
  storage model in a second package would mean a machine with two answers about one shelf, and
  E87's stream 3 cannot hand storage over to E88 while S3F31/F32 is still its transaction to
  answer.

So a stocker here is a `CarrierStorageLocation`, addressed by `LOC`, reported by S3F31 and readable
as a stream 14 object - and what E88 adds on top of that, zones and capacities and a storage
service's own commands, is not in this reference in any form. That is a standard to buy and read,
not one to extrapolate, and [stream 17](#stream-17-is-the-one-that-failed-that-check) is what
extrapolating looks like when somebody else has done it.

## The third question: whose vocabulary is it?

Two measures were here before this one. `SecsStreamProvenance` answers *how much* of a stream the
source documented, and `SecsDataItemInfo.IsNamedByNoMessage` answers whether anything uses a
definition. Every chapter of this repository then went on to compute a third thing by hand, so it
is a property now:

```csharp
var nineteen = SecsCatalog.Streams.Single(stream => stream.Number == 19);

nineteen.Anchoring;                 // S19 5 borrowed anchor(s), 0 own, 1 shared gap(s), 5 own
nineteen.Anchoring.OwnGaps;         // CKSUM, RCPNS, RCPPNAME, RCPPVAL, RCPREV
nineteen.Anchoring.BorrowedAnchors; // LENGTH, PPBODY, RCPID, RMACK, TIME
```

Two independent facts about each item name a stream uses - does the dictionary define it, and does
any other stream name it - make four buckets that partition exactly:

| | defined | undefined |
| --- | --- | --- |
| **named by this stream alone** | `OwnAnchors` - its own documented vocabulary | `OwnGaps` - no other stream, no definition. *Not* the same as nothing to read them against |
| **shared with other streams** | `BorrowedAnchors` - firm ground, somebody else's | `SharedGaps` - the source's habit, not this stream's hole |

**The gap split has decided two questions, and the first of them twice.** `BLKNUM` is a shared
gap - one of seven block-transfer items this reference defines nowhere - so the blocked transfers
were left alone, because that vocabulary was never written down in a row. It was written down in a
*definition*: stream 21's own `ITEM` family holds a whole block vocabulary that no row names, so its
blocked half is served, and because an item name is the reference's and not a stream's, stream 8's
blocked request is served on the same reading (see below). `DSDATA` is an own gap, a hole in one row
of a stream whose siblings' payloads *are* defined, so a data set is carried untouched instead - and
that is what keeps stream 13's blocked send out, since blocks of a payload with no format have no
assembly. The older measure called both "undefined"; this one says which kind.

**The anchor split is evidence and not a verdict**, the same caveat the other two carry. Six
streams have no defined item of their own - 8, 15, 16, 17, 19 and 20 - and two of them are
implemented here: stream 8 because it is stream 7's design and its items read off `PPID` and
`PPBODY`, stream 16 because E40 defines the behaviour its rows carry. A stream with no vocabulary
of its own needs somewhere else to stand; it does not follow that there is nowhere.

And the per-item direction, which is the single most-reused measurement in this repository:

```csharp
SecsCatalog.TryGetDataItem("GRANT", out var grant);
grant.Streams;      // 2, 3, 4, 8, 21 - which is why two packages here serve it and a test agrees them

SecsCatalog.TryGetDataItem("RCPSPEC", out var specification);
specification.Streams;   // 15, 20 - and stream 19 calls the same thing RCPNS, which is undefined
```

## Three streams called Recipe Management, and two of them by the same name

The catalogue has one pair of streams that share a name, and finding it closed a question rather
than opening one:

```csharp
SecsCatalog.Provenance.StreamNameClashes;   // "Recipe Management" is S15 and S19
```

A shared name is not a fault. What sits underneath this one is:

- **108 rows across streams 15, 19 and 20, and not one of them a definition.** The source
  documented none of the recipe management it lists.
- **Streams 15 and 19 use all twenty of the same function numbers.** Four carry the identically
  named transaction - the directory pair and the download send pair - and two more differ by one
  word. The rest are shifted: **S19F11 is a recipe delete where S15F11 is a recipe verify.**
- **Four roles, two vocabularies.** The namespace is `RCPSPEC` in streams 15 and 20 and `RCPNS` in
  stream 19; the revision is `RCPVER` or `RCPREV`; the parameter pair is `RCPATTRNAME`/`RCPATTRVAL`
  or `RCPPNAME`/`RCPPVAL`; the checksum is `CHECKSUM` or `CKSUM`. Of those eight names the
  dictionary defines exactly one - `RCPSPEC`, the one stream 19 does not use.

That used to end: so a library implementing stream 19 would be choosing the undefined vocabulary
over the defined one, and would answer S19F11 as a delete where the other half of the same reference
means F11 as a verify - a recipe deleted when a host asked to check one. **Both halves of that are
withdrawn as reasons.** Item names never travel, because a SECS-II body is positional, so a
vocabulary is a choice of comment and not of bytes. And the function-number shift is between two
different stream numbers, each carried in its own header: a host cannot send one and be answered by
the other unless the router matches on the function alone. That is a real hazard and it is an
**implementation** one - `RecipeHostingTests.Nothing_in_this_package_claims_stream_19_and_two_rows_of_stream_20_are_all_it_claims_there`
is the test that keeps it from happening, and `SecsStreamNameClash`'s own remarks state it as a
library that picked one stream and guessed. What it is not is a reason the reference gives for
leaving these rows out, because the reference does not make a correct router do it. The section's own
last line had that right all along: the collision is a hazard for whoever reads a tool's manual.

And the vocabulary split turned out to be the opposite of a reason. `RCPSPEC` being the one defined
name of the eight is what gives `RCPNS` a format, since the reference puts the two in the same slot
in six rows it names twice; the per-row reasons are in the partition below, and three of stream
19's ten are rows [`Barbatos.SecsGem.Recipes`](../Barbatos.SecsGem.Recipes/README.md) already
answers under stream 15's numbers. A fourth, the directory, it now answers under stream 19's own,
because S19F4 turned out to carry a time no stream 15 row reports.

**Stream 15 is not**, and the difference came out of the measure below rather than out of this
section. The figure these three streams share - 108 rows, no definitions - is provenance, and
provenance is not a verdict: counting the pairs whose primary *and* reply are made entirely of
defined items gives stream 15 nine, stream 20 two and stream 19 none. So
[`Barbatos.SecsGem.Recipes`](../Barbatos.SecsGem.Recipes/README.md) serves those nine, and four
more whose single gap the rival measure below turned out to settle rather than block - thirteen of
twenty-seven when this paragraph was written, and the partition below has the count as it stands.
It says in its own README which standard it is, at length, because the name collision is a hazard
for whoever reads a tool's manual rather than for anything on the wire. **It serves six rows of
stream 20 as well** - the versioned download, S20F9 and S20F11, which is where a host sets a
recipe's version and the first stream 20 route anything here declared; the upload by version,
S20F13, which hands a recipe back only for the version it holds; and the three lock rows,
S20F3, S20F21 and S20F25, which put a recipe's lock state and its owner on the wire.

The one piece of good news is that all three carry a recipe as `PPBODY`, which stream 7 defines as
a `B` - so the payload was never the problem; the vocabulary around it was.

## The fourth question: did the source name it twice?

The three measures above are all about what is *missing*. This one is about what is **present
twice**, and it is the only measure here that has gone on to find a fault in shipping code.

```csharp
SecsCatalog.Provenance.RivalSpellings;
// RCPIDNEW (S15) is an anagram of RCPNEWID, which no message names
// RCPSTATE (S15,S19,S20) extends RCPSTAT, which no message names
// VALACK (S15) is an anagram of VLAACK, which messages also use
// ... eight in all

SecsCatalog.Streams.Single(stream => stream.Number == 15).RivalSpellings.Count;   // 7
SecsCatalog.Streams.Single(stream => stream.Number == 21).RivalSpellings.Count;   // 0
```

`UndefinedDataItems` and `UnusedDefinitions` are the two unanchored sets - 74 names messages use
with no definition, 213 definitions no message names. This measure is **the overlap the names
themselves reveal**: a gap whose field the source did write down, under a different spelling.

**That changes what a gap means.** A gap with no rival is a field the source never recorded, so a
package can carry it untouched and say so - which is what `Barbatos.SecsGem.DataSets` does with
`DSDATA` and `Barbatos.SecsGem.ItemTransfer` with `ITEMDATA`. A gap *with* a rival cannot be
treated that way: reading a format off a sibling would mean choosing between two spellings of one
item while the source's own spelling sits in the dictionary unused, and that is correcting the
reference rather than reading it.

**Eight rivals in twenty streams, and every one of them is a recipe name.** That is the finding,
and it is why nine packages were built before anybody met this hazard. Stream 15 carries seven of
the eight, which is what kept its rename and its copy out of `Barbatos.SecsGem.Recipes` after the
chapter had planned to implement both.

Two relations are reported, and the difference matters:

| relation | example | worth |
| --- | --- | --- |
| `Anagram` | `RCPIDNEW` / `RCPNEWID` | hard to reach by coincidence - three in the whole reference |
| prefix, either way | `RCPSTATE` / `RCPSTAT` | a candidate, not a conclusion |

And `IsDefinitionUsedElsewhere` splits them again. Four of the eight name a definition that
messages *also* use, which is worse: then both spellings are live and nothing suggests they mean
the same thing. `VALACK` against `VLAACK` is an anagram of an item in active service - and it
turned out to decide nothing at S15F44, which is served: an untabled acknowledgement reads zero as
accepted whichever of the two it is, and `VLAACK`'s table says the same of zero.

### Specified in full, wired to nothing

The companion figure, and the one that explains several standing refusals at once:

```csharp
SecsCatalog.Provenance.DetailedUnusedDefinitions.Count;   // 44
```

A bare unused name might be an editing leftover. **Forty-four of the 213 carry a full table of code
values** - a capability the source specified in detail and then gave no message. Three worth
knowing about:

- **`ACKC15`**: accepted, denied busy, denied invalid recipe ID, denied invalid data. The reasons a
  recipe download can be refused - and no row names the item, so stream 15 carries `RMACK` instead,
  which has one refusal and no reason at all.
- **`RMNSCMD`**: create, delete, rename and list a namespace, in one item. Stream 15 spends four
  separate pairs reaching three of those four and has no clean pair for the rename.
- **`PRSTATE`** and **`CTLJOBCMD`**: the process job states and the control job commands, which
  `Barbatos.SecsGem.ProcessJobs` and `Barbatos.SecsGem.ControlJobs` model from E40 and E94 instead.

### The first measure that audits this repository

Those last two are why this chapter reaches outside the Catalog. Both packages state a vocabulary
the reference also states, from a different source, with nothing connecting the two - which is the
shape of mistake that let a stale `GRANT` figure survive a chapter. So two test files now make them
meet:

- `PRSTATE` has ten rows with **5 reserved**, and `ProcessJobState` is numbered `0..4, 6..9` -
  it agrees exactly, hole and all. An enum written by counting would have put `Pausing` at 5 and
  every later state one too low.
- `CTLJOBCMD` names six commands, and `ControlJobCommands` already said of two of its members that
  they are "not one of `CTLJOBCMD`'s six" - a claim in a doc comment with nothing asserting it.
  Now the six are driven through `ControlJobManager.Command` and the two extras are named.

Those test projects reference this package; the libraries themselves do not and must not. The
dependency belongs to the test, not to the layer.

### All forty-four, filed

The sweep that followed is written down rather than left to be redone, because a sweep nobody
recorded is one the next reader has to repeat. `SecsCatalogSweepTests` partitions the forty-four
into three groups and asserts the partition, so a refreshed reference with a forty-fifth makes
somebody classify it instead of quietly enlarging a count:

| group | how many | what they are |
| --- | --- | --- |
| audited against shipped code | 6 | a package here states the same vocabulary from its own standard, and the two now meet in a test |
| the reference's unused alternative | 4 | a package here serves a *different* item in the same role, and the rows name the one in service |
| describes nothing implemented here | 34 | checked and passed over - mostly acknowledgements for messages no package serves |

**Five of the six audited agreed; one did not.** `ACCESSMODE` is numbered 0 automatic and 1 manual
where `Barbatos.SecsGem.Carriers` has `Manual = 0`. The numbers never cross the link - that package
carries an access mode as text, which its own test establishes - so the disagreement cannot bite,
and saying so is the point: an undefended numbering is how a later chapter serialises it as the
`U1` the dictionary describes and inverts every load port in a fab.

The four alternatives are the group worth checking first in any future sweep. `ACKC15` names four
reasons a recipe download can be refused where the `RMACK` the rows carry has one; `RMGRNT`
separates space from authority where `RMACK` does not; `ACKC7A` is a second acknowledgement for
stream 7, whose every row carries `ACKC7`; `WRACK` is a data-write acknowledgement where S18F8
carries `SSACK`. Each time, the package here had to pick the item the rows name rather than the
fuller one the dictionary defines - and each time it did.

## Not a structural template

`DataItems` is a list of names, in the order they appear in the body. It does **not** record
nesting, repetition or which items are optional:

```csharp
SecsCatalog.TryGetMessage(2, 41, out var hostCommand);
hostCommand.DataItems;   // RCMD, CPNAME, CPVAL
```

The real S2F41 body is `<L[2] <A RCMD> <L[n] <L[2] <A CPNAME> <CPVAL>>>>`. The catalogue answers
"what appears in an S2F41 body", not "what shape is an S2F41 body", and a reader that treated it as
the second would build the wrong message. Use [`Barbatos.SecsGem.Gem`](../Barbatos.SecsGem.Gem/README.md)
for bodies that are actually built and parsed.

## What this repository does not serve, and which measure decides it

Thirty-five of the reference's **274 primaries** are declared by nothing in this repository, and 239
are. After eleven chapters spent re-reading those refusals one group at a time, the list is written
down in one place and asserted as a **partition**: every refused primary appears exactly once, under
the one measure that decides it. A row with two reasons is filed under the one that would still
refuse it if the other were answered - which is the lesson of the refusals that fell, because in
every one of those the weaker reason was doing the work.

| the measure | rows | and what it says |
| --- | --- | --- |
| the field the row turns on | 6 | The undefined name is what the message is *for*, **and the row really does turn on it** - which only three of the twelve this measure held ever did alone, and one of those three, S2F19's `RSTC`, turned out to be a definition no row names. `CELLNAME`'s slot holds a `U4` and a `U4` is not what a name can be; the `RCPSTATE` that streams 15, 19 and 20 all report is a whole reply, and its twin `RCPSTAT` is a `U1` with no table - a format and no vocabulary, for a state the host has to act on; and `XFRSTAT` is a status, and the nearest unused family gives verdicts. Two verdict rows were refused here for the **attribute names** beside the verdict, where nothing declares what a recipe's attributes are - a reason that would have refused S15F4, S15F27 and S15F29, all served, so the validate is served and the revision compare moved |
| producer and reader | 5 | Some code at the far end must *act* on the value, and **no family anywhere says what it means**: a checksum the receiver has to **recompute** and compare - `CHECKSUM` in streams 15 and 20, `CKSUM` in stream 19, `CHKSUM` in stream 21, and defined under none of the three names: one function implemented at two ends, which is why S19F9, the one checksum the machine mints, stayed when it was re-read for that - compared with an earlier value it asks what S19F3's served `TIME` answers, and compared with the host's own copy it is recomputed there; and S15F48's third column, a value with no name beside it where both served attribute replies carry the pair. Every block row has left: stream 21's blocked half and both of stream 8's block rows are served, `BLKNUM` reading wherever it is named as stream 21's family reads it and S8F7's missing `BLKEND` turning out to be the grant's `LENGTH`; and S13F9's `DSDATA` - a payload with no format whose blocks were said to have no assembly - reads off the stream's own S13F3, where it is one item, so a block is a run of that item's values. `SPACEAVAIL` and `SPACETOTAL` were here as a quantity in a unit nobody states, until the refusal's own words named the comparison that states it |
| a name with no second instance | 2 | S7F21: its object, *Reference*, appears in two of 524 row names - this row and its own acknowledgement. And S14F23, which enables attribute change reporting: twenty-four rows name an attribute and **not one reports a change**, so it enables something nothing can send, and its reply is only an `OBJACK` |
| a firmer row does the job | 16 | Still the largest, and it means the **capability** rather than the body: of its twenty-two rows only three were ever item for item the row they cite. S17F9 and S17F13 against **S2F23**, and eight of stream 20's seventeen against the rows this repository serves - the namespace list, the attribute get and set, the delete, the namespace create, the unlock and the two event rows. **Six of stream 19's ten** go the same way, once you see that its undefined `RCPNS` stands where the defined `RCPSPEC` stands in six rows the reference names twice, and that its *parameter* pair is the *attribute* pair under the other of the two spellings the dictionary writes; its download send cites stream 20's, the one other row that sets a version, and its upload cites stream 20's too, which binds the version it hands back. Its directory was the seventh until the bodies were diffed: S19F4 carries a defined `TIME` per recipe that no served row reports, so it is served. Where two rows do one job, the better-documented source wins - and where **neither** is better documented, which is twelve of the sixteen, the reason is that a served row already does the job, and the tie-break breaks nothing |
| the addition is unobservable | 1 | S15F45's compare: every field reads, `CMPRESULT` standing where S15F44's served `VALACK` stands, and what it adds is a **second revision** of one recipe - which no served row creates or lists, and which S15F46 does not echo. S20F9 and S20F13 sat beside them and both are served, for one reason: neither reply echoes the version, and neither needs to, because the store binds it - the send must carry the version its grant named, and the upload hands a body back only for the version held. And S20F15, the rename that also moves, sat here because its atomicity hides behind `RMACK`'s one refusal code - which is the reply of S15F19 and S15F21 too, both served because the store renames or copies in one step; it moves in one step as well, so it is served |
| the standard is contradicted | 4 | Stream 17's control-job four. The bodies are stream 16's with `PJ` rewritten to `CJ`, S17F1 builds a control job from a `PJID` where E94 builds one from its material, and the only two control-job items the dictionary defines are named by no row - so a codec for them would be this library inventing a wire and calling it E94 |
| the addressing is missing | 1 | S17F7 alone. `DCID` is its whole body, undefined, named by stream 17 alone, and - unlike `RCPNS` and `CJID`, which both had a defined item in their slot - with no twin row anywhere to read a format off |

**Five of the thirty-five are gap-free**, and the figure is measured rather than asserted: S7F21,
S17F9, S17F13, S20F17 and S20F33. Four of those five are refused because a firmer row does their
job and the fifth for a name, so no gap-free row anywhere here is refused on a field - and nothing
anywhere is refused on a shape, there being no such measure left. S20F15 used to sit beside them,
readable without being gap-free, and is served.

That paragraph used to read **twenty-five**, counting the rows filed under the retired stream
measure as rows whose every field reads. It had never been checked against an item: twenty of
those twenty-four carry an undefined name. Re-reading them one at a time is what retired the
measure, and it is why the table above grew two rows before it shrank again.

The table had nine rows at its widest, and the second new one came from re-reading the measure that
had just grown. **"The addressing is missing" held fifteen rows and holds one.** `RCPNS` addresses all ten of
stream 19's pairs and `CJID` addresses stream 17's control-job four, both undefined, both true - and
neither a reason, because each has a defined item to be read against: the reference writes six row
names in both stream 15 and stream 19 and puts `RCPSPEC` exactly where `RCPNS` goes, and `CTLJOBID`
is the dictionary's own control-job identifier. Reading a format off a slot is what stream 8 did for
`CPBODY`, and `SecsStreamAnchoring`'s own remarks said so - *"it is evidence and not a verdict"* -
with stream 8 as the example. Nobody applied it to stream 19 for two chapters.

A third measure is retired outright by the chapter after that: **"two readings, different bytes"**
held seven rows and holds none. `RCPATTRVAL` really does have two candidate readings that disagree -
the RCP family's own `RCPATTRDATA` is an `A[n]` and E39's `ATTRDATA` an `L[n]` - and it decides
nothing wherever this library never has to choose, because **a SECS-II item carries its own format**.
The value a host sets at S15F29 comes back at S15F27 as the item it was sent as, so
[`Barbatos.SecsGem.Recipes`](../Barbatos.SecsGem.Recipes/README.md) serves that pair now; stream
20's copy of it follows stream 15's to a firmer row. What the measure looked right about is the two
rows that only *report* an attribute - a **namespace** attribute has no set anywhere in the
reference, so the machine would be minting a value the host must parse, and those two moved to
producer and reader; the chapter that read *that* measure one row at a time served them both. And
S15F43's `VALACK` moved to the field the row turns on, because a code with no values is a number
whatever its format - which two later chapters took back, one finding that this repository reads an
untabled code's zero four times over and the other serving the row.

So **both measures that named a stream rather than a row have now collapsed**, between them
thirty-eight of what were then fifty-nine rows. There is no stream-level measure left, and the
chapter after went at the largest row-level one instead - *the field the row turns on*, fifteen rows
- with the question those two had sharpened: **what stands in the gap's slot?** It answered both
ways. S6F29 is S2F37 item for item, so `NRED` stands where the defined `BOOLEAN CEED` stands, and
the row is **served** - the first time a chapter here has taken a row out of this table rather than
moving it. S6F21 is S6F11 item for item, so `CELLNAME`'s slot holds `RPTID`, a `U4`, and a `U4` is
not what a name can be: a slot that contradicts the item's own name has told you nothing, and that
row stays. Two more moved to a firmer row once their flags turned out to be readable, and the
namespace space moved to producer and reader - `RMSPACE` gives it a format and nothing gives it a
**unit**, which looked fatal where the host does arithmetic with the number, and was not: the
arithmetic is a comparison, and a comparison supplies the unit. See below.

**And the chapter after that retired the fourth measure, which leaves the table at seven rows:
"a shape" held six and holds none.** It had lost twice already without anybody going at it on
purpose - S6F25 and S7F35 were each refused because no served sibling settled a nesting, and each
is served - so the question was only which served row plays the same part. For a recipe directory
that row is **S7F36**, the formatted process program directory: a list of entries, one per program,
each entry being its row's items in order and ending in a nested list of the group that repeats.
S15F4 is that with a recipe's columns, so `Barbatos.SecsGem.Recipes` serves S15F3 now; S19F3 was
then a duplicate of it until its time column was read, and S20F3 until its lock column could be; stream 19's *parameter* rows are stream 15's *attribute* rows,
which the item dictionary writes twice - `RCPATTRID`/`RCPATTRDATA` on one side and
`RCPPARNM`/`RCPPARVAL` on the other, all four defined and all four named by no message; and the
revision history keeps a reason about a field rather than about a nesting, its third column being an
`RCPATTRVAL` with no `RCPATTRNAME` beside it. So **nothing in this repository is refused for the
shape of its body**, and all three measures that have been retired outright went the same way: by
being read one row at a time.

**The fifth measure read that way is the first to survive it, four rows shorter.** *Producer and
reader* held sixteen - the largest count in the table - and holds twelve. The rule is right and had
been applied past its edge: it says an undefined field may be carried opaquely when the end that
must read it is the end that produced it, and it was being read as refusing any undefined field
that crosses from one end to the other. Those come apart wherever **nothing has to read the field**.

- `RCPOWNER` is named by **exactly one row** in the whole reference, so no message anywhere asks who
  owns a recipe and E5 never says what owning one prevents. No parser depends on the format: the
  store keeps whichever item arrived - a name, or the `BOOLEAN` its unused rival `RCPOWCODE`
  suggests - and the application decides what ownership means, which is the recipe lock's own
  position. S15F49 is served.
- A **namespace attribute** was refused because the reference gives it no set row, so the machine
  would be minting the value. Stream 21's item attributes have no set row either - `ATTRDATA`
  appears in one row of that stream and it is the *reply* - and
  [`Barbatos.SecsGem.ItemTransfer`](../Barbatos.SecsGem.ItemTransfer/README.md) serves the get with
  the value coming off its store as an item the application put there. The machine mints nothing.
  S15F51 is served.
- Stream 20's two moved to a firmer row rather than out, which is the other half of reading a
  measure per row: `OWNERID` *is* read back, at S20F26, so it is not a producer-and-reader field
  either - but S20F21 is S15F23 with that one item added, and S20F26 was refused for the field it
  turns on. That held until `RCPLOCK` was read as a flag; both pairs are served now.

What survives is the rows where some code must **act** on the value: a checksum both ends compute,
and a column whose name is not on the wire. A block number the receiver orders by was a third and a
quantity a host does arithmetic with a fourth, and both are served now - the block number read as
the item it is, the arithmetic naming its own unit. Stream 7 shows what the alternative to a
checksum looks like - its three verify rows send the whole body and compare bytes, and all three
are served.

**And the checksum is the first refusal here to survive every question asked of it.** S19F9 was
re-read last, because it is the one checksum the machine *mints*: a host that only compared one
`CKSUM` with an earlier one would need no algorithm. But no other row names `CKSUM`, so that host
is asking whether a recipe has changed, which S19F3's `TIME` already answers - and the row's name is
the one the reference gives S15F11 and S20F19, whose five fellow verify pairs all carry the host's
copy for the machine to compare. So a verify compares with the verifier's own copy, and a checksum
is **one function implemented at two ends** whichever end compares, where every vocabulary served
here as the machine's own - `SFCD`, `RIC`, the recipe validator - is implemented at one. The reply
was never the obstacle: `VFACK` is undefined, and `VERIFYRSPSTAT`, a `B[1]` verdict no row names,
fills its slot as `RAC` fills S2F20's. `SecsCatalogRefusalPartitionTests` measures all of it.

**The sixth measure read that way had never been checked against an item at all**, which is the
fault this file records about the retired stream measure happening again one measure along. "A
firmer row does the job" held twenty-two and holds sixteen. Of the twenty-two, exactly **three** are
item for item the row they cite - S20F17, S20F33 and S20F7 - and three more differ only by a name
the dictionary spells twice. So the measure means the **capability**, not the body, and each row's
additions have to be read on their own:

- an addition a host cannot read leaves it standing: S20F5's `RMACK` says only what S15F28
  already says with a zero-length value. S20F3's `RCPLOCK` was the other example, read back nowhere
  while S20F25 was refused, and it left with S20F25 - see the last paragraph below.
- an addition a host **can** read means the cited row does *less*. There were two, and both were
  filed under the unobservable addition; both are served now, for the reasons below.
- `RCPVER` is the field in question, and the reading turned up something about this repository
  rather than about the reference: **S19F7 and S20F11 are the only two rows anywhere that carry a
  recipe version beside a body**, so nothing served sets one, and every `RCPVER`
  [`Barbatos.SecsGem.Recipes`](../Barbatos.SecsGem.Recipes/README.md) ever sent was a zero-length
  item. Both stores there hold one now, through their own door - stream 21's position for an item
  attribute.

**Read a third time, the measure was asked whether its tie-break could break anything - and it
lost a row and took one with it.** A tie-break needs one of the two rows to be *firmer*, and of the
twenty only four cite a row the reference documented: S2F23 twice, S2F37 and S6F11. The other
sixteen cite stream 15, and stream 15 is illustrated end to end exactly as streams 19 and 20 are.
For those the measure is "a served row already does the job", which is sound wherever the two rows
really do one job. **S20F11 is the row where they do not**: it sets a version a host reads back at
S15F4 and S15F36, and S15F7 sets none - so the one argument left against it was "one capability
under three stream numbers", which is the retired routing-table measure in other words.
`Barbatos.SecsGem.Recipes` serves S20F11 now, and **S20F9** with it: what made the version on a
grant unobservable was that no send was served, and the store binds the version a grant names to
the send that must follow it. S19F7, the only other row in the reference that sets a version,
cites S20F11 now - which is the one place on that side where the tie-break *does* break, the
defined `RCPSPEC` against the undefined `RCPNS`.

**And then the measure was measured, which the first reading had said of it and not done.** All
seventeen bodies it held were diffed against the rows they cite: seven are that row item for item
or differ only by a name the dictionary spells twice, S17F9 shares S2F23's primary and differs in
the reply, seven add something the partition had already argued about - and two add a column nobody
had read. **S19F4** is S15F4's directory with `RCPREV` where `RCPVER` stands and a `TIME`, which is
not a gap at all: an `A[16]`, the item S2F18 carries, and no served row of the three recipe streams
reports one for a recipe - S15F48 and S19F20 are the only others, both replies to refused rows. So
S15F3 does less and `Barbatos.SecsGem.Recipes` serves S19F3, the first stream 19 route in this
repository. **S19F6** echoes the version beside the body, so S15F9 does less too - but S20F13 binds
the version a host names to the one held, so an Accepted body is the version asked for, and S19F5
adds only a round trip: it cites S20F13 now and stays.

**And the one citation that was wrong in kind.** S20F31 was refused against S6F11 because an event
report with any reports can carry a recipe change - true of S6F11 and of every report row in the
reference, so it proves too much: by it S7F29, a process program change notify, would be refused
too, and `Barbatos.SecsGem.Gem` serves that row. What discriminates is the **key**: all eighteen
rows in the reference that name `CEID` are event-model rows, and that model is GEM's here, where
S2F37 enables an event and S6F11 reports one. S7F29 and S7F39 carry no `CEID` at all, just a
`PPID`, which is why a plain notify is served as its own row and an event report is not. S20F29
cites S2F37 now, the enable it duplicates, rather than stream 6's own re-addressing of it.

**The seventh measure read row by row had been read once before, and not for this question.** "The
field the row turns on" was re-read for *what stands in the gap's slot*; what nobody had asked is
whether the row turns on the field at all. Of the twelve it held, only **three** carry it alone -
`RSTC` is the whole of S2F19, and `RCPSTATE` and `RCPEXIST` are whole replies - and the other nine
are one column among several. For the two flags among those nine, the reference answers the slot
question by itself:

> Every item the reference defines as a `BOOLEAN` is a yes-or-no flag, and there are **fifteen** -
> three of them the recipe family's own that no row names: `RCPOWCODE`, `RCPRENAME`, `RCPUPDT`.

So `RCPEXIST` and `AUTOSEL` read off a family the way `ACKC8`'s zero read off eight defined `ACKCn`
siblings, and a boolean needs no code table to be told from its opposite - which is what S6F29's
`NRED` went in on, reached there by the narrower route of a slot in a twin row.
[`Barbatos.SecsGem.Recipes`](../Barbatos.SecsGem.Recipes/README.md) serves both pairs. And two more
rows had their reason replaced rather than removed: S15F43 and S15F45 pair a verdict with a list of
**attribute names**, and the verdict was never what refused them - an untabled code's zero reads off
a family here four times over - where nothing in the reference declares what a recipe's attributes
are. That replacement did not last either; see below. S14F23 moved to a different box altogether: its `ENABLE` is a flag like the other two, and what
it has no second instance of is the *report* it enables.

**The eighth measure read row by row is the one that had carried a reason since the beginning**, and
it is the oldest refusal in this repository: no blocked transfer, because `BLKNUM`, `BLKEND` and
`BLKSIZE` are written by the sending end and read by the receiving one - "the one thing an opaque
field cannot be". True, and never the question. **Nothing had to be carried opaquely if the format
could be read**, and the measure had stopped at "every block-transfer name is undefined" without
asking whether the reference writes a block vocabulary down somewhere else.

For **stream 21** it does, seven definitions deep, every one in that stream's own `ITEM` family and
every one named by no row:

| | | |
| --- | --- | --- |
| `ITEMPART` | `B` | a block, which settles the assembly: byte slices, not items of their own |
| `ITEMPARTLENGTH` | `U4[1]` | `BLKSIZE` |
| `ITEMPARTCOUNT` | `U4` | how many |
| `ITEMINDEX` | `U4` | `BLKNUM` |
| `ITEMLENGTH` | `U4` | the whole |
| `ITEMACK` | `B[1]` | `BLKACK`, beside the forty-one tabled `*ACK` siblings whose zero is accepted |
| `ITEMERROR` | `U1` | an error code |

So [`Barbatos.SecsGem.ItemTransfer`](../Barbatos.SecsGem.ItemTransfer/README.md) serves S21F9 and
S21F11 now. **Streams 8 and 13 have no such family** - the whole of stream 8's `CP*` vocabulary is
an acknowledgement and two remote-command parameters, and stream 13's `DS*` is an identifier, a name
and a period - and for nine chapters that kept their blocked rows out as a **shared gap**, a
vocabulary the source never wrote down anywhere. The sentence is true and it is about a stream,
where the gap is an item; the block request below is what reading it that way found, and the block
send after it is what asking where its end is found. The transfer status moved
to the field the row turns on, because `XFRSTAT` is the one kind of undefined code with no family at
all - a flag is a `BOOLEAN` fifteen times out of fifteen, an untabled `*ACK` reads zero off
forty-one siblings, and `ITEMERROR` is an error code rather than a transfer state.

**The field measure was read a third time, with the eighth measure's question**, and it moved the
row this table had called its clearest: S2F19, whose **entire body** is `RSTC` and whose reply is an
`RIACK`, both undefined - the only row of stream 2 where both halves are gaps. The dictionary
defines both, under names no row uses:

| | | |
| --- | --- | --- |
| `RIC` | `B[1]` | no table - the reset code |
| `RAC` | `U1[1]` | 0 OK, 1 Denied - in the `*AC` family beside S2F16's `EAC` |

Nothing else wants either: the reference's other reset and initialize rows - S2F23, S2F43, S17F13
and their replies - carry defined items of their own. The rival measure sees neither pair, since
neither is an anagram or a prefix of its twin. What is left once the slot is filled is a code with
no table, and that is **the machine's own vocabulary** rather than the thing the message is for -
exactly what S1F5's `SFCD` has been since stream 1 went in, an untabled `B[1]` that is the whole
body. So [`Barbatos.SecsGem.Gem`](../Barbatos.SecsGem.Gem/README.md) serves S2F19 the way it
serves S1F5, with the codes declared in the equipment model, and stream 2 is served whole.

**The same question asked of the field measure's other nine moved one more, and two firmer-row
citations fell with it.** S20F25, the lock status, turns on `RCPLOCK`, a lock state nobody defines -
and "cannot tell locked from unlocked" is the sentence `RCPEXIST` and `AUTOSEL` were refused on
before the fifteen `BOOLEAN`s were counted. A lock state is a flag, so it reads off the same family,
and S20F26's other two columns are cases this repository already serves: the owner is the host's
own label, kept as the item that arrived like `RCPOWNER`, and the token is `RCPLOCKID`'s, in the
same slot. S20F3 and S20F21 had been filed as duplicates of S15F3 and S15F23 because what each adds
- the lock column, the owner - was read back only at S20F26; with that served, both additions are
columns a host can read, and the stream 15 rows do *less*.
[`Barbatos.SecsGem.Recipes`](../Barbatos.SecsGem.Recipes/README.md) serves all three.

The other eight answered the question the other way, each for its own reason. `RCPSTATE`'s rival
`RCPSTAT` is a `U1[1]` named by no row and with no table: the slot gets a format and no vocabulary,
and unlike `RIC` the end that would have to act on a recipe's state is the host, which did not write
the codes. No unused definition names a cell. `XFRSTAT`'s nearest unused family is the six
`*RSPSTAT` items, whose tables are verdicts rather than transfer states. And `RCPATTRID` gives
S15F43's and S15F45's `RCPATTRNAME` a format that was never in doubt - what was left of those two
was the question the next chapter asked, because S15F4, served, already lists a recipe's
attributes.

**It asked whether the reason would refuse a row already served, and it would have.** "Nothing
declares what a recipe's attributes are" is as true of S15F4, S15F27 and S15F29 as of S15F43, and
all three are served - the names a host sets at S15F29 are the names the directory lists and the
validate would report. So the validate is served: `VALACK` as an untabled acknowledgement, the
reply's shape S2F46's - an acknowledgement and then a list - and what makes a recipe valid left to
the application, with "not confirmed" the answer of a machine that supplied no rules. That last
part is what keeps it clear of S7F21: a yes the library cannot stand behind would be a claim, and
"not confirmed" is true of a machine with no rules. The revision compare did not follow it in. Its
fields all read now, and what it adds is a second revision of one recipe - which no served row
creates, lists or fetches, the two that would being S15F47 and S20F13, both refused - so it sat
beside S20F13 under the unobservable addition. **Ask a reason whether it would refuse a row already
served**: one that would is not a reason.

**The next chapter asked S20F13 the same thing, and it would have refused S20F9.** The upload by
version was out because S20F14 does not echo the version it hands back, so a host told Accepted
could not learn which one it got; S20F10, the grant, echoes nothing at all, and S20F9 is served
because the store binds the version and refuses a send naming another. The same binding answers the
upload: the body comes back only for the version held, so the question the host asked is what tells
it which version it got. A recipe holding no version - which a stream 15 send leaves behind and
S15F4 reports as a zero-length item - is matched by an empty `RCPVER` and by nothing else. So
S20F13 is served, and the sentence above that called it one of the two rows that would show a second
revision was true only of a store keeping several: against one version per recipe, which is what
every served row treats a recipe as, it fetches the current revision by another key. S15F45 stays
where it is, and S15F47's history is the row that would list revisions.

**And a third time, of the measure's other row: the rename that also moves.** S20F15 does in one
transaction what stream 15 does with a copy and a delete, and it was refused because the atomicity
that buys cannot be reported - `RMACK` has one refusal code, so a host told *Rejected* cannot learn
whether the source survived. S15F20 and S15F22 are that same one code, and a host told *Rejected*
there learns that nothing changed only because the store renames or copies in one step. So the
guarantee was always the store's, and the advantage does show on a wire: a locked recipe copies,
because a copy is a read, and then refuses the delete - two recipes where the host meant one - while
S20F15 refuses and leaves one. Both stores in
[`Barbatos.SecsGem.Recipes`](../Barbatos.SecsGem.Recipes/README.md) move in one step, from the
method their rename uses. S15F45 holds the measure alone.

**Then the second-largest measure was asked the two newest questions as a whole, and the namespace
space left it.** Question three - does the reference write the vocabulary down somewhere else? -
answered half of it: the RM family defines `RMSPACE`, a `U4`, and `RMGRNT`, whose code 1 is
"Denied - insufficient space", and no row names either. So the format was never in doubt, and the
family says what the figure is *for*: predicting that refusal. What was left was the unit, and
question four - would this reason refuse a row already served? - answered that. The refusal said a
host compares the space left with the size of what it means to send; **a comparison has the unit of
its other operand**, and the other operand is `LENGTH`, which the reference gives no unit either and
which every grant in this repository already compares with the room a store has: `PPGNT`'s
"No space" at S7F2, `GRANT`'s "No space available" at S8F2 and S21F2, and stream 15's own S15F6. A
measure that refused S15F39 for an unstated unit refused all four. In
[`Barbatos.SecsGem.Recipes`](../Barbatos.SecsGem.Recipes/README.md) `LENGTH` is a `PPBODY`'s byte
count, so the space is bytes of recipe body, and a store that reports it reserves each grant's
length so the comparison a host makes is one the machine keeps. Producer and reader held eight.
**So when a refusal names the arithmetic a host would do, ask what the arithmetic compares the
number with** - the other operand may already carry the answer.

**Then the block rows' reason was read back, and it named a stream where the gap was an item.**
"Streams 8 and 13 have no block family of their own" kept S8F7, S8F9 and S13F9 out for nine chapters
after stream 21's family let its own blocked half in - and `BLKNUM` is not stream 21's. It is one
entry the reference leaves undefined and three streams name, so the `U4` S21F11 reads it as -
`ITEMINDEX`'s - is the reading wherever it is named: **one item does not mean two things in one
repository**, which is why `GRANT` is asserted to agree across three packages. `BLKEND`, named by
streams 8 and 21, was never stream 21's either, and reads as a `BOOLEAN` off the reference's fifteen
flags. So S8F9 is served in
[`Barbatos.SecsGem.ControlPrograms`](../Barbatos.SecsGem.ControlPrograms/README.md): the host asks
for a block of a named program, and the reply carries the block and whether it was the last. That
left one question S21F11 never had, because there a receiver appends and here a host **names** a
block: where counting starts. The reference does not say, and the answer is the base whose mismatch
is loud. Counting from one, a host that counts from nought asks for block nought and is told there
is none; a machine counting from nought would hand a host that counts from one its second block
first and lose the first without a word. The other two stayed, refiled on what they are: S8F7
because nothing in it tells a receiver the last block has arrived, and S13F9 because blocks of a
`DSDATA` have no assembly. Producer and reader held seven. **So when a refusal says a stream lacks
something, ask whether the thing is the stream's at all** - an item name is the reference's.

**And then S8F7's own reason was read back, and it had stopped one message short.** "Nothing in it
tells a receiver the last block has arrived" is true of the row and not of the transfer: S8F1 told
the receiver how long the program is before the first block was sent. Counted over the whole
reference, the rule is exact. Four messages carry a block - a `BLKNUM` beside a payload - and
`BLKEND` is named by the two whose receiver was never told a length and by neither of the two whose
receiver was:

| block | what opened the transfer | a length first | `BLKEND` |
| --- | --- | --- | --- |
| S8F7 | S8F1 `LENGTH` / S8F2 `GRANT` | yes | no |
| S13F9 | S13F1 `DSID, LENGTH` / S13F2 `GRANT6` | yes | no |
| S8F10 | S8F9 `CPID, BLKNUM` | no | yes |
| S21F11 | S21F9 `ITEMID, DATAID, BLKSIZE` / S21F10 `GRANT, BLKSIZE` | no | yes |

A declared length is an end given in advance, and the reference never wrote the flag where the
length had already said it: stream 21 negotiates a block **size** and never a total, and nothing in
stream 8 ever tells a host how long a named program is - S8F1 is the stream's only `LENGTH`, and it
is the host's. So S8F7 is served, the block that brings what has arrived to the granted length
storing the program, and stream 8 is served whole. S13F9 stayed where it was for one chapter more,
its end never having been what was missing. **So when a refusal says a row lacks something, ask
whether the transfer it belongs to said it earlier.**

**And S13F9's own reason was read back the chapter after, and its answer was in its own stream.**
It was held for its payload: `DSDATA` has no format, so the blocks of one could be a list of
several items, one item whose values were split, or the bytes of one encoding cut in two. S13F3
chooses. `DSDATA` is one item there, so it is one item here - bytes of an encoding would make one
name mean two things in one stream - and a block is a piece of a whole, so one block must be the
whole, which a list of blocks is not. A run of the whole's values in the whole's format is what is
left, and it is what the two block sends already served are at the one format their streams fix:

| block | whole send | payload | its format | a block is |
| --- | --- | --- | --- | --- |
| S8F7 | S8F3 | `CPBODY` | `B`, read off `PPBODY`'s slot | a run of the bytes |
| S21F11 | S21F7 | `ITEMDATA`, in blocks of `ITEMPART` | `B`, `ITEMPART`'s own | a run of the bytes |
| S13F9 | S13F3 | `DSDATA` | none - the item that arrived | a run of the values, in the whole's format |

Its end is S13F1's `LENGTH` counted in values, which is how `Barbatos.SecsGem.ItemTransfer` already
reads the same item. So S13F9 is served and stream 13 is served whole. Producer and reader holds
five, and none of them is a block row. **So when a refusal says a field has no format, ask what the
stream's own whole-body row already reads it as.**

The eight streams that hold them are 6, 7, 14, 15, 17, 19, 20 and 21; the other twelve are
served whole. `SecsCatalogRefusalPartitionTests` holds the table and the arithmetic, and each
package asserts separately that its own leave-outs reach no routing table.

## Internal consistency, checked

The data is third-party, so the tests assert the invariants rather than assuming them. All of these
hold across the 524:

| Invariant | |
| --- | --- |
| An odd function is a primary; an even one is a secondary | no violations |
| A primary's reply is the next function up, and that message exists | no violations |
| A secondary points back at the primary it answers | no violations |
| A Stream 9 report has no reply | no violations |
| Every message belongs to a stream the catalogue knows | no violations |
| Every data item carries a parseable E5 format token | no violations |
| Both halves of a pair travel in opposite directions, across all 250 pairs | no violations |
| A row answered by nothing is a primary - 24 of them, in streams 4, 9, 10 and 12 | no violations |
| No message names one item twice | no violations |

There is no stream 11, because E5 does not define one. A test asserts that too, so the gap reads as
the standard's rather than the parser's.

## Documentation

- Concepts and worked examples: this file.
- Member-by-member reference: [`API-REFERENCE.md`](API-REFERENCE.md).
- Repository overview: [Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

The host sample uses it to make an error report legible. It asks the equipment for a stream that is
not there, and prints what comes back:

```
dotnet run --project samples/Barbatos.SecsGem.Samples.Host
```

```
S9F3 Unrecognized Stream Type came back: S7F1 Process Program Load Inquire is not implemented
```

Without the catalogue that line reads `S9F3 came back: S7F1 [0x7B2D347A] is not implemented` -
correct, and it makes you go and look both of them up.

## Status

Version 0.1.0 - the public surface is still settling. See the roadmap in the
[repository README](https://github.com/Barbatos-Labs/Barbatos.SecsGem#roadmap).
