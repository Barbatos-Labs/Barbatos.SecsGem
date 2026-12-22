# Handover

Where this repository stands, and what is unfinished. Written at commit `2e9c1af`, the blocked
transfer chapter, and brought up to date by chapter 112. **Read [`CLAUDE.md`](CLAUDE.md) first** -
it is the working agreement and it holds the reasoning this file only points at. Every chapter's own
account is in [`CHAPTERS.md`](CHAPTERS.md).

## The state, measured

| | |
| --- | --- |
| Packages | 27 shipping, one folder each under `src/` |
| Test projects | 24 under `tests/`, **4385 tests, 0 failures** on net10.0, one skipped when run as root |
| Target frameworks | net8.0, net9.0, net10.0 - the touched projects are run on all three each chapter |
| Platforms | green on Linux as well as Windows since chapter 84; CI runs both |
| Package smoke test | green on all three (`build/package-smoke/verify-packages.ps1`) |
| Samples | both modes run and print `OK` |
| Working tree | clean at each chapter's commit |

**The reference's 274 primaries: 239 declared, 35 refused.** Every refused row appears exactly once
in `SecsCatalogRefusalPartitionTests`, under the one measure that decides it:

| measure | rows |
| --- | --- |
| the field the row turns on | 6 |
| producer and reader | 5 |
| a name with no second instance | 2 |
| a firmer row does the job | 16 |
| the addition is unobservable | 1 |
| the standard is contradicted | 4 |
| the addressing is missing | 1 |

Eight streams hold those 35; the other twelve are served whole - stream 2 joined them in chapter 87,
stream 8 in chapter 95 and stream 13 in chapter 96. One
stream is refused whole, 17 - stream 20 stopped being the third when its versioned download was
served, and stream 19 stopped being the second in chapter 92, when its timed directory was. Seven of
stream 20's seventeen are served, one of stream 19's ten, and twenty-three of stream 15's
twenty-seven.

## What is unfinished

### 1. The roadmap and the figures - done in chapters 84 and 85

The handover's first two items are closed. The roadmap is twelve groups pointing at
[`CHAPTERS.md`](CHAPTERS.md), where chapters 0 to 47 are the old rows and 48 on are the commit
messages; `CLAUDE.md` says a chapter is not done until that file has it, and that the next chapter
adds the previous one's hash. And `SecsCatalogDocumentedFiguresTests` reads every partition figure
in `CLAUDE.md`, the root README, the Catalog README and the Recipes and Gem READMEs back against the
partition, computed - so **a chapter that moves a row now fails at every stale sentence** instead of
having to grep for them. Writing it found two more stale figures, both about stream 15.

Chapter 84 was found on the way: the suite had been red on Linux in two projects, the JSON writer
ignoring `SecsWriteOptions.NewLine` and a file-store test relying on Windows file locking. Both are
fixed and `CLAUDE.md` says to run on both platforms.

### 2. The firmer-row measure, re-read a second time - done in chapter 86

Of the four questions below, the fourth moved rows, asked of the measure's own tie-break: **a
tie-break needs one side to be firmer**, and of the twenty rows only four cite a row the reference
documented. The other sixteen cite stream 15, illustrated exactly as streams 19 and 20 are - so for
them the measure is "a served row already does the job", sound wherever the rows really do one job.
S20F11 is the row where they do not: it **sets** a recipe version a host reads back at S15F4 and
S15F36, and S15F7 sets none. So **S20F9 and S20F11 are served**, the first stream 20 routes in this
repository - which reverses a rule this file listed as "genuinely open" one chapter ago, and the
layering diagram had stated since stream 15 went in. If that reversal is unwanted, the chapter is
one commit and reverts cleanly; the argument for it is in `CLAUDE.md`'s tenth re-read paragraph.

### 3. Claims go stale silently - the figures are tested now, a capability claim is not

Two passes over this found nine stale things in two files, all corrected in the handover commits:

- **`CLAUDE.md`**, four partition figures a chapter out of date - the declared count, the refused
  count, two measure counts, and a "holds twelve" that holds nine. The patch script that should
  have written them died on a later anchor and took its earlier edits with it, because it only
  writes the file at the end.
- **`CLAUDE.md`**, a sentence split in half by an inserted paragraph, leaving two contradicting
  counts in one note ("eight still out" and "six still out"). Merged to the one the package README
  records.
- **`CLAUDE.md`**, two retired measures still stated as current - the ControlPrograms and DataSets
  notes both refused their blocked halves "on the block-item measurement", which the blocked
  transfer chapter replaced with the shared-gap reason.
- **The root `README.md`**, the `ItemTransfer` row: "six primaries" where the peer declares eight,
  and - the worst kind - **"the blocked half stays out" where the shipped code serves it**.

So the thing that drifts is not only a number. Chapter 85 closed the numeric half:
`SecsCatalogDocumentedFiguresTests` reads the partition figures back out of `CLAUDE.md`, the root
`README.md`, `src/Barbatos.SecsGem.Catalog/README.md` and the Recipes and Gem READMEs, so the
counts in the first bullet would fail a test today. **A capability claim still cannot be caught
that way**: "the blocked half stays out" carries no figure, and nothing reads it against a routing
table. So a chapter that serves a row still sweeps those documents, and each served package's own
two, for any sentence naming that row or the capability it carries - and a sentence that states a
partition figure gets a site in the figures test in the same commit.

**And a single-line grep is not a sweep.** `CLAUDE.md`'s repository map is hard-wrapped inside a
code fence, so a phrase splits across lines: `grep "block-item measurement"` reported the file
clean while the words sat on consecutive lines. Sweep that file with a whitespace-tolerant pattern:

```
perl -0777 -ne 'print "HIT\n" if /block-item\s+measurement/' CLAUDE.md
```

The chapter log's historical entries are the exception and were deliberately left alone: entry 41
states the block-item measurement as that chapter's conclusion, which it was. A log records what
was decided, so the supersession is in entry 83, the blocked transfer's own, and not in a rewrite
of entry 41.

### 4. S15F43, by question 4 - done in chapter 89

The reason did not hold, as this section predicted: "nothing declares what a recipe's attributes
are" refused S15F4, S15F27 and S15F29 exactly as surely, and all three are served. So **S15F43 is
served** - `VALACK` read as an untabled `*ACK`, zero accepted, its anagram `VLAACK` at S2F46 saying
the same of zero; the reply shaped as S2F46 is, an acknowledgement and then a list of names; and
what makes a recipe valid left to the application as a `Validator` on either store. The question
this section said had to be decided - what a validation means with no schema - was answered by not
answering it: **with no validator the reply is `VALACK` 1, "not confirmed"**, which is true of a
machine with no rules and is the line S7F21 is refused on. S15F45 stayed out as predicted, but not
for the predicted reason: every field of it reads now, and it moved to **the addition is
unobservable** - a second revision no served row creates, lists or fetches - beside S20F13.

### 5. S20F13, by question 4 again - done in chapter 90

The reason fell the way section 5 of the previous handover said it would: "S20F14 does not echo
`RCPVER`" refused S20F9 as surely, S20F10 being one `RMACK` that echoes nothing, and S20F9 is served
because the store binds the version. So **S20F13 is served** at both ends and in both stores:
`Accepted` and the body only when the version named is the version held, `Rejected` otherwise -
including for a missing recipe, since `RMACK` has one refusal code. The open decision was a recipe
with no version, and it went the way S15F4 already answers it: that column reports the absence as a
zero-length item, so **a zero-length `RCPVER` matches a recipe holding none, and nothing else does**
- not "whatever is held", which would have made an empty version a wildcard. `RecipeVersion.AreSame`
is the comparison, public so an application store can use it; the grant's comparison stays strict,
because there the host names one version twice. A lock does not refuse the upload, which is a read.
S15F45's partition sentence was re-read in the same chapter, as asked: S20F13 shows no second
revision against a one-version store, so the compare stays, now beside S20F15.

### 6. S20F15, by question 4 a third time - done in chapter 91

The reason fell as predicted: "`RMACK` has one refusal code, so a host told `Rejected` cannot learn
whether the source survived" refused S15F19 and S15F21 as surely, both served and both answered by
that one code. So **S20F15 is served** at both ends and in both stores, from one method that the
rename now goes through as well, so the two cannot drift. The two open decisions went the way the
served rows already answer them: **everything the rename carries moves** - attributes, owner,
version, auto-select flag, selection - and a grant for the old name is forgotten; and **a
destination namespace that does not exist is refused**, because S15F15 creates one and a move is not
a create. A locked source and a taken destination, its own name included, are refused before
anything moves. And the advantage is visible on a wire after all: a locked recipe **copies** - a
copy is a read - and then refuses the delete, so stream 15's way round leaves two recipes where
S20F15 refuses and leaves one; a test drives exactly that.

**Checking the one step for what it leaves behind found a defect in the file store's rename**, which
the chapter fixed: the attributes, owner, version and flag were moved in memory before the record
write and stayed moved if that write threw, so the store filed under the new name what the disk
still held under the old; and the index followed the record only after the side files, so a
refused side-file write left the running store and a restart disagreeing about where the recipe
was. Both have a test that makes the disk refuse in its own terms - a directory where the temporary
file must go, which refuses an administrator too. S15F45 is now alone in its measure.

### 7. The firmer-row bodies, diffed - done in chapter 92

All seventeen bodies the measure held were diffed against the rows they cite. Seven are that row
item for item or differ only by a name the dictionary spells twice; S17F9 shares S2F23's primary and
differs in the reply; seven add something the partition had already argued about, each in its own
comment; and **two added a column nobody had read**. S19F4 is S15F4's directory with `RCPREV` in
`RCPVER`'s slot and a `TIME` - defined, an `A[16]`, the item GEM's clock row carries - that no served
row reports for a recipe. So S15F3 does less and **S19F3 is served** at both ends and in both stores,
the first stream 19 route here: the time is when the body was stored, set by every send, carried by
a rename, a move and a copy as the version is, left alone by everything that is not a body, and
**durable in the file store** in a `times` file - a fact about a record a host sent, on the GEM
spool's precedent, so a restart reports the send's time and an older directory reports none rather
than the restart's. S19F6 echoes the version beside the body, so S15F9 did less there too - but
S20F13 binds the version a host names, so S19F5 adds only a round trip and **cites S20F13 now**.

### 8. The producer-and-reader rows, by questions 3 and 4 - done in chapter 93

The second-largest measure was asked the two newest questions as a whole, and **one of its nine
left: S15F39, the namespace space**. It was refused as "a quantity with no unit that a host does
arithmetic with" - and the refusal named the arithmetic: the host compares the space left with the
size of what it means to send. **A comparison has the unit of its other operand**, which is
`LENGTH`, read in `Barbatos.SecsGem.Recipes` as a `PPBODY`'s byte count. Question 4: `LENGTH` has
no unit in the reference either, and every grant here compares a declared one with a store's room -
`PPGNT` "No space" at S7F2, `GRANT` "No space available" at S8F2 and S21F2, and S15F6 - so the
reason refused four served rows. Question 3: the RM family's unused `RMSPACE` is a `U4`, and its
unused `RMGRNT` names "Denied - insufficient space", the refusal the figure exists to predict.

So **S15F39 is served** at both ends and in both stores. Both figures are bytes of recipe body;
`NamespaceCapacity` is an opt-in budget per namespace (null - no limit and no account, and an empty
S15F40); the space left is the capacity less the bodies held and the lengths granted, because **a
grant reserves its length** so the host's comparison is a promise the machine keeps; the grant,
the copy and a move into another namespace are checked, a rename and the application's `Add` are
not. The file store does not write the capacity down (configuration) and does not keep the
reservations (grants are transactions in flight), so a restart gives back reserved space.

The other eight stayed, and the partition's comments say why: three block numbers in streams with no
block family - a reason chapter 94 found was about a stream rather than an item, see below - four checksums the machine would have to recompute under four spellings defined
nowhere, and S15F48's unnamed column. Two stale figures turned up on the way and are fixed: the
Recipes README's count of served rows carrying an undefined name read twenty-one where the catalogue
gives twenty-six, and its census of the replies read fifteen, three and nine of twenty-seven where
it is sixteen, four and ten of thirty-one. And `SecsCatalogStream15Tests` listed fourteen
implemented pairs, a figure nine chapters stale.

### 9. Stream 8's blocked request, by question 2 - done in chapter 94

The lead held: "streams 8 and 13 have no block family of their own" is true and is a sentence about
a **stream**, where the gap is an **item**. `BLKNUM` is one entry the reference leaves undefined and
streams 8, 13 and 21 name, so the `U4` S21F11 reads it as is the reading wherever it is named - the
rule `GRANT` is asserted on across three packages - and `BLKEND`, named by streams 8 and 21, reads
as a `BOOLEAN` off the fifteen flags. So **S8F9 is served** at both ends and in both stores: the
host names a block of a named program, S8F10 carries the block, its number and whether it was the
last, and an empty program is one empty block, the last.

The decision the row forced was **where counting starts**, which S21F11 never needed because a
receiver there appends. The shipped stores count from **one** (`ControlProgramBlock.FirstNumber`),
the base whose mismatch is loud: a host counting from nought asks for block nought and is told there
is none, where a machine counting from nought would hand a host counting from one its second block
first and lose the first silently. GEM's `SMPLN` already starts at one. The block size is the
machine's (`BlockSize`, 64 KiB by default and at most, off the large object heap) and never
travels; the file store keeps each program's length in its index and reads only the block asked for
off the disk, through a positioned read added to the shared record directory.

S8F7 and S13F9 stayed and are refiled on what is really theirs: S8F7 on its missing end (no
`BLKEND`, and the inquire before it names nothing), S13F9 on `DSDATA` - blocks of a payload with no
format have no assembly, and its end is not what is missing, S13F13 closing the data set. Writing
the row found the ControlPrograms README counting stream 8's items the wrong way round since the
package shipped - "five defined and three not", where the catalogue gives three and five - because
it had counted the rows it served and called them the stream; a test pins the count now. And two
ItemTransfer remarks still said the blocked half was out, ten chapters after it went in.

**The controls found a defect older than the chapter.** A control removing S8F9's empty-identifier
guard was missed, and asking what the guard was for found that text is read with its padding
trimmed: a `CPID` of spaces trimmed to the empty identifier, the boot program's slot, and **S8F5
handed the boot program to any host that sent one** - while the README called it write-only over
the wire and a test pinned that for a zero-length `CPID` only. `TryReadId` now refuses a name that
trims to nothing, for S8F5, S8F9, S8F13, S8F15 and the directory alike, and the duplicate guards
behind it came out. Two more controls were the arithmetic's: `blockNumber - FirstNumber` in `uint`
wrapped block nought round to a number past any end, so the base guard was decorative until the
index was a `long` - a control on the `uint` form is kept as the demonstration and is the run's one
expected miss. And three controls **hung**: the project carried `Timeout` on the two newest files
only, and every hang was in an older file whose every-primary sweep calls the new method. Every
test in that project carries the attribute now, and `CLAUDE.md` records it as the sixth instance.

### 10. Stream 8's blocked send, by question 4 and the binding - done in chapter 95

The lead held, and from a direction it had not named. "Nothing tells the receiver the last block has
arrived" is true of the **row** and not of the **transfer**: S8F1 told the receiver the length
before the first block was sent. Counted over the whole reference the rule is exact - four messages
carry a block (`BLKNUM` beside a payload), and `BLKEND` is named by the two whose receiver was never
told a length (S8F10, S21F11) and by neither of the two whose receiver was (S8F7 after S8F1, S13F9
after S13F1). `SecsCatalogRefusalPartitionTests` counts the four so the rule cannot drift into a
story. So **S8F7 is served** at both ends and in both stores, and **stream 8 is served whole**.

The decisions the row forced, each with a test:

- **The grant binds to the next transfer**, an S8F3 or a run of S8F7s, and the first block names
  the program. S8F3 is refused while a run is open, a block naming another program is refused, and
  a new grant drops the run - it begins a new transfer.
- **The end is the granted length**: the block that reaches it stores the program, one that would
  pass it is refused. In order, the first block setting the base - S21F11's two rules - and the
  run counts in a `long`, so the number after `uint.MaxValue` does not wrap to nought.
- **A refused block changes nothing** - the rename's rule from chapter 91, because `ACKC8` has one
  refusal. The file store writes nothing until the last block, then one atomic record with the
  blocks written one after another (a new pieces overload in `DurableRecordDirectory`, never
  joined, so no large object heap); a write the disk refuses leaves the run waiting for that same
  block. A test pins the record as byte for byte the one `AddAsync` writes.
- **The served S8F13 had been aborting the anonymous grant whatever `CPID` it named** - an abort of
  a named transfer in a stream whose only named transfer was refused. It names the run now: Denied
  for another program's name, and an unbound grant still aborts under any.
- **A program sent this way has no revision**, because S8F7 carries no `SOFTREV` - so a
  replacement clears the old one, as a stream 15 send clears a recipe's version. Which changed two
  statements in four documents: the boot program is still write-only over the wire, but `AddAsync`
  is no longer the only door for a named program, only for one with a revision.

### 11. Stream 13's blocked send, by question 2 - done in chapter 96

The lead held, and its own counter-argument was what decided it. Reading a block as a `B` slice of
the encoded bytes - stream 21's assembly - would make `DSDATA` an item at S13F3 and a `B` at S13F9,
one name meaning two things in one stream, and stream 21 had `ITEMPART` to carry the slice where
stream 13 has nothing. So a block's `DSDATA` is an **item**, read off S13F3. And a block is a piece
of a whole, so **one block must be the whole** - which retires the reading where blocks are the
elements of a list, since a data set sent in one block would come back a list of one. What is left
is a run of the whole's values in the whole's format, and S8F7 and S21F11 are exactly that at the
one format their streams fix, a `B`. Its end is S13F1's `LENGTH` counted in values, which is how
`Barbatos.SecsGem.ItemTransfer` reads the item. **Stream 13 is served whole**, and the
producer-and-reader measure holds no block row.

The decisions the row forced, each with a test:

- **The first block sets the run** - its number as the base, its format, its `DATAID` - and each
  later one must carry the next number, the same format and the same `DATAID`, without taking the
  value count past `LENGTH`. The block that reaches `LENGTH` stores the data set.
- **A refused block changes nothing**: `InvalidDataSet` when the data set is not open for send,
  `InvalidData` otherwise. S13F3 or a close mid-run is refused `InvalidData`, because fewer values
  than were declared are not the data set; a granted open of either kind abandons the run, stream
  13 having no abort.
- **The stores join at the level of the encoding** - lengths summed into one new header, bodies end
  to end - and never decode a block. The file store writes one record from the pieces at the last
  block, through the pieces overload chapter 95 added, and a test pins a join that needs a three-byte
  length header.
- **The host cuts a data set into blocks itself** (`SendInBlocksAsync`): a list between its
  elements, an array in whole values, an empty data set as one empty block, and a payload that is
  not one well-formed item refused before the open, so the equipment is never told a length for a
  data set that will not arrive.
- **Writing the rules for both stores found a defect in the older one**: `DataSetInMemoryStore`
  granted an open for read of a data set declared and never sent, where the file store, S13F16 and
  the in-memory store's own remarks all said a length with nothing behind it is not a data set. The
  CLAUDE.md rule from the matrix chapter - compare a second implementation with its sibling member
  by member - found it again.

### 12. S19F9's checksum, by what its reader does - done in chapter 97, and nothing moved

**The first re-read in this repository that moved no row**, and the lead's own counter-argument is
what held. S19F9 is the one checksum the machine mints, so a host that only compared one `CKSUM`
with an earlier one would need no algorithm - the lock token's position with the ends swapped. But
**no other row anywhere names `CKSUM`**, so the earlier value is the same machine's and what that
host is asking is whether the recipe changed - which S19F3's `TIME`, served since chapter 92 and set
by every send, already answers. A reading that makes a row redundant is a reading to doubt. And the
row's **name** decides the other reading: the reference has six verify pairs, every primary the
host's, and the other five carry the host's copy for the machine to compare - stream 7's three the
whole body, S15F11 and S20F19 a checksum. A verify compares with the verifier's own copy, and at
S19F10 the verifier is the host, which must then recompute the machine's checksum.

So the four checksum rows keep the reason they share, and it is sharper for the re-read: **a
checksum is one function implemented at two ends**, whichever end compares, and the reference names
no function - none of the three spellings is defined, no item has `SUM` in its name, and the unused
`VERIFY*` family gives a type as untabled text, a depth, a verdict and a flag. **Question 4 is what
keeps it a reason**: every vocabulary served here as the machine's own is implemented at one end -
`SFCD` and `RIC` are codes the host names and the machine performs, the validator a rule only the
machine applies - and stream 7's verifies need no agreement because they compare the body whole,
under the identity, the only function the reference fixes. A host that wants S19F9's capability has
it already: S15F9 and S20F13 upload the body.

**Question 3 found a reading for the reply, and it moves nothing**: `VFACK` is the only undefined
verify acknowledgement, and `VERIFYRSPSTAT` - a `B[1]` with OK, Denied and Verification failed,
named by no row, zero agreeing with every tabled `*ACK` - fills its slot as `RAC` fills `RIACK`'s.
`VERIFYSUCCESS` cannot be the reading, because a `BOOLEAN`'s zero is false. It is the primary's
checksum that refuses S15F11 and S20F19. All of this is one test in
`SecsCatalogRefusalPartitionTests`, so the reason cannot drift back into a count.

Two stale figures turned up on the way: the partition file's own header still said thirty-eight
refused where the table holds thirty-five, and two comments counted four spellings of the checksum
where there are three in four rows.

### 13. The padded-identifier sweep, and the list readers it found - done in chapter 98

**The lead asked what each codec's empty identifier means, and the answer was mostly harmless.** A
field of spaces trimmed to the empty one reads as empty, and every package that gives the empty
field a meaning gives it the standard's: `ITEMTYPE` empty at S21F1, a reserve with no carrier at
E87, a recipe identifier the store treats like any other. Gem's stream 7 stores refuse an empty
`PPID` on every write. No other package gives the empty identifier a slot, as stream 8 did.

**What the sweep found instead was one step to the side: list readers that dropped what they could
not read.** A zero-length `U4`, text that is not digits, a number no `U4` holds, a `PPID` or `ATTRID`
that is not text, a blank name - each was skipped, so **a list of one unreadable element became the
list of none**, and the list of none is the request for every one. S1F3 answered with every status
variable, S2F37 switched every event, S2F33 deleted the report it was defining, S2F35 unlinked every
report from the event, S7F17 deleted every program (from a list of one empty `PPID`, one number, or
no body at all), S2F43 suppressed the whole stream, S2F55 to S2F61 handed a provider the empty list,
S14F1, S14F19 and S1F19 asked for every attribute through every stream 14 provider, and S21F3 did
the same in `ItemTransfer`. The single-identifier rows had the other half of it: S6F7, S6F15, S6F17,
S6F19 and S6F27 read an absent or unreadable identifier as **zero**, which is a real identifier a
model may declare. And two casts wrapped `2^32` onto zero, where `Objects` clamped it onto the
largest `U4`.

**The rule now: a list of n is n.** Only the host's own zero-length list means every. A row that
changes something refuses an element it cannot read with the code it already has for a bad element;
a row that answers keeps the position with a zero-length item, E5's answer for an identifier the
machine does not have; a single-identifier row answers an unreadable identifier as an unknown one;
and a provider is never handed an empty list the host did not send. Thirty-nine tests in three new
files (`GemListPositionTests`, `ObjectListPositionTests`, `ItemListPositionTests`) and twenty-four
controls, every one caught - one only after a test for a **bare** unreadable identifier was added,
because the first draft drove lists alone and the bare branch was the one a control removed unseen.

One stale figure turned up on the way and is pinned now: the root README's roadmap still said
**thirty-six** refused primaries where the partition holds thirty-five, in the one sentence
`SecsCatalogDocumentedFiguresTests` had no site for.

### 14. The command parameters, and the material lists beside them - done in chapter 99

**The lead chapter 98 left was the same defect one reader along, and it was.** S2F41's parameter
list skipped a pair it could not read - a name with no value, a name that was not text, a list where
a pair belongs - and a repeated name kept the last value, so a command ran with fewer parameters
than the host sent and S2F42 said `Accepted`. S7F41 carries the same list through the same reader.
`Subsystems` did it at S18F1 and read a value that was not text as the empty string. In
`ProcessJobs` S16F17 dropped an entry, so its reply was shorter than the request and every code
after the gap answered the wrong name. `WaferMap` skipped a map element that fit none of its three
shapes, so a map of five rows with one malformed came back as four rows.

**And chapter 98's sweep had missed a list reader of its own class**, because it looked for the
`Entries` loops and `ProcessJobs` reads identifier lists through `ReadMaterial`, which dropped a
blank or a non-text element. S16F25 with one unreadable `MID` unbound **every** piece of material,
S16F27 with one unreadable name read **every** parameter, S16F1 and S16F15 took less material than
the host named, S16F21 reordered a shorter queue and S16F23 commanded fewer jobs.

**The rule is chapter 98's, carried to parameters: a list of n is n, and a command runs with what
the host sent or not at all.** Each row refuses with the code it already has: `HCACK` 3 at S2F42
with a `CPNAME`/`CPACK` entry per refused parameter (1 a name that is not text, echoed as it
arrived; 2 a name given twice; 3 no value or more than one), `CMDA` `CannotPerformNow` at S7F42,
`HCACK` 3 with the faults at S18F2, one `CPACK` per entry at S16F18 with the unreadable ones not
applied, `PJACK` 1 at S16F2, F16 and F26, `HCACK` 3 at S16F22, an empty S16F24, an empty S16F28, and
for a map `MDACK` `Rejected` or a `SecsException`, whichever end is reading it. `Objects` was
already strict - S2F49, S14F9 and S14F27 refuse the whole message - and was the precedent. Forty-one
tests in four new files (`GemCommandParameterTests`, `SubsystemParameterTests`,
`ProcessJobListPositionTests`, `WaferMapEntryCountTests`) and twenty-six controls, every one caught
- one only after a test sent a material list **bare**, which is chapter 98's lesson repeated a
chapter later.

**Two readings were chosen rather than found, and both are written down.** Gem's handler is given a
dictionary, so a repeated name is refused - keeping either value would be choosing for the host -
where `Subsystems` hands its store a list and keeps both. And a blank name is a name at both ends; a
blank *identifier* in a list that changes something is refused, because a blank names nothing the
machine could have.

### 15. S2F42 read whole at the host - done in chapter 100

**Chapter 99 taught the equipment to name the parameters it refused, and nothing could hear it.**
`GemHost.SendCommandAsync` returned `HCACK` and dropped S2F42's list, so a host told 3 learned which
parameter only from a trace. `SendHostCommandAsync` sends the same message and returns
`GemHostCommandResult` - the code, `IsAccepted` (0 or 4), and a `GemCommandParameterFault` per entry
of the list - and the old method is that one's `.Acknowledgement`, so the two cannot drift.
`GemCommandParameterAcknowledgement` is `CPACK`'s third enum here and the second with **no zero**,
asserted against the reference's table and name for name with `Subsystems`'; the equipment writes
its codes through it now rather than through three private bytes.

**Reading the list whole found the same defect one package along.** `SubsystemHost` kept only the
S18F2 entries of two with a code it could read, and read a name echoed as a number as the empty
string, so a machine that refused a parameter without a code beside it was reported as having
refused the others alone. Both hosts now keep every entry in order: a `CPACK` outside the table -
zero included - or missing reads as `Other`, a reserved one is logged, and a numeric name reads as
its digits. Eight tests (`GemHostCommandResultTests`, one CPACK agreement test, two in
`SubsystemParameterTests`) and sixteen controls, every one caught; the host sample sends a
repeated `LOTID` and prints the fault, and the smoke consumer touches the new types from the
packed assembly.

### 16. S2F49 and S2F50 read whole in Objects - done in chapter 101

**The last parameter reader carrying something the host did not send, and the reply it answers
with.** `ObjectCodec.TryReadParameterList` read an entry of three items as its first two, a `CPVAL`
that was a list as the empty string, and one of several values as its first. S2F49 now refuses each
with `HCACK` 3 and names the parameter in S2F50 - `CPACK` 3, or 1 for a name that is a number,
named by its digits - as GEM's S2F41 has since chapter 99; a pair with nothing to name it by refuses
with an empty list. S14F9 and S14F27 share the reader and refuse the whole message. A `DATAID` that
is not a `U4` refuses the command; a report that wide is not bound; a diagnostic that wide is
answered with a zero-length `DATAID`, where nought was a number the host may have used.

**At the host, S2F50 is read the way chapter 100 read S2F42 and S18F2**: every entry kept in order,
an unreadable or missing `CPACK` as `Error` - the first reserved code, which every reserved one
folds onto, logged - and an `HCACK` that cannot be read is no answer, where a zero-length one used
to read as `Accepted`. `EnhancedCommandAcknowledgement` gained `Other` at 7. Both enums are asserted
against the reference in `EnhancedCodesAgreeWithTheReferenceTests`, making Objects the fourth reader
of each, and `CPACK`'s zero is kept as this package's own reading because a provider may list a
parameter it accepted. The alarm row lost its clamps too: an application alarm wider than a `U4` is
filed and written as itself (a `U8`), where two of them replaced each other under 4294967295, and an
entry whose `ALID` or `ALCD` cannot be read fails the reply instead of reading as alarm nought or a
cleared alarm. 36 tests in two new files and 33 controls.

### 17. The clamp onto a type's maximum - done in chapters 102 to 105, and the reported numbers in 106

**A clamp keeps order and loses identity**, and that one sentence sorts all sixty-eight sites a grep
for `Math.Min(..., MaxValue)` finds under `src/`. A number this end only *orders* - a namespace's
free space compared with a `LENGTH`, a block size a receiver grants or reduces, a code compared with
a table that stops short of 255 - comes out of every comparison the same at 4294967295 as above it,
so the clamp loses nothing and stays. A number this end *matches* - an identifier, a correlation
`DATAID`, a block number, a declared length the body is checked against - is another number once
clamped, and filing it names something the host never sent. The reason the codecs gave for clamping,
that refusing "would hide which data set the sender's bug is about", defeats itself exactly there:
the clamp does not hide the data set, it names a different one. A refusal leaves the sender's own
number in the trace, where the bug is.

Chapter 102 fixed the four transfer packages: every matched number is read as itself, and a row that
cannot read one answers with the code it already has for a body it cannot read. **A field that is
there and unreadable refuses; a field that is absent keeps its documented default of nought** -
S13F1 and S21F5 with no `LENGTH`, S13F7 and S21F15 with no `DATAID`. 21 tests in four new files, two
older ones restated, and 43 controls. The whole classification, so the next two chapters start from
it rather than from the grep:

- **Fixed in chapter 102.** ControlPrograms: S8F1 `LENGTH`, and `BLKNUM` at S8F7, S8F9 and the
  host's S8F10. DataSets: every `DSID`, `DATAID`, `LENGTH` and block number at S13F1, F3, F5, F7,
  F9, F13 and F15, and at the host's S13F8, S13F12 (an entry no `U4` holds is left out and
  *counted*, and the count is logged) and S13F16. ItemTransfer: S21F5's `DATAID` and `LENGTH`,
  S21F7's and S21F9's `DATAID`, `BLKNUM` at S21F11 and the host's S21F12, S21F15's `DATAID`.
  Recipes: S15F5's and S20F9's `LENGTH`.

- **Kept, because only ordered.** Recipes' S15F40 space, ItemTransfer's `BLKSIZE` at S21F9 and
  S21F10, Objects' `ATTRRELN` (clamped onto 255 and then refused against a table that does not
  define it), and the numbers this end computed rather than received - Carriers' two, MaterialFlow's
  slot - which lose nothing because nobody sent them.

- **Fixed in chapter 106: the reported numbers, nine of them in seven packages.** S13F6's `LENGTH`
  (`DataSetOpening.Length`), S21F2's (`Item.Length`), S15F4's and S20F4's
  (`RecipeDirectoryEntry.Length`), S5F18's `ERRCODE` (`GemExceptionAbortResult`), S3F2's `QUA`,
  S3F4's `TTC`, stream 4's `ERRCODE` on its three types, and - which this list had never held,
  because it was made by grepping for a clamp - S3F18's (`CarrierActionResult`) and the `ERRCODE` of
  S1F20 and S14F26 (`ObjectAttributeError.Code`). Each property is nullable now: `null` is a number
  nobody gave or nobody could read, it costs that number and nothing beside it, and it is sent as a
  zero-length item. It is a source break for a caller that assigned one to a `uint`, taken before
  any version has been released. WaferMap's `FFROT`, `PRAXI` and `MLCL` were nullable already and
  written as nought; they go out empty. Four defects were found in `Objects` on the way, and
  CLAUDE.md's paragraph after the reported numbers has them.

- **Fixed in chapter 103: Gem, both ends, twenty-two of the twenty-three sites.** The equipment:
  S2F1, S2F5, S2F7 and S2F9 read their `SPID` as itself and refuse one no `U4` holds with the code
  each already had; S2F39 refuses a wide `DATAID` as `DuplicateOrInvalid` and a wide `DATALENGTH`
  as `NoSpace`, neither asking the delegate; S2F1, S7F1 and S7F13 answer a length no `int` holds
  `NoSpace` without asking the store; the four name-lists echo as itself, a `U8` where it must be.
  The host: S6F28 and S2F12 throw for an entry they cannot read, skipped or wide; and every stream 6
  primary it answers - S6F1, F3, F5, F9, F11, F13, F25 - refuses a body it cannot read whole and
  **raises nothing**. Two things came out of reading the sites rather than the plan. An S2F1 this
  end could not read left the previous inquire's grant standing, so the S2F3 after it was filed under
  a program the host had not named. And S6F11 skipped a report it could not read and acknowledged
  the rest as Accepted - a list of n read as fewer, one host primary chapter 98's sweep never
  reached. The line on raising is **what the arguments can say**: `ExceptionReceived` still fires for
  an unreadable post because a string can be empty and a time null, and S6F1 still raises a group
  whose time will not parse; a `DATAID` is a number and nought is a real one. 31 tests in
  `GemNumberTests`, one older test restated (S6F5's, which had asserted the raise), 44 controls.

- **Fixed in chapter 104: Subsystems and Material, both ends.** Every `SSID` that travels as a
  number, the S18F5-F7 `VID`s, S18F11's `CEID`, S18F13's `ALID` and S18F16's `STATUS`; every `LOC`,
  `DESTLOC`, `MATLSTATUS`, `PTN`, `MCINDEX` and `DATAID` in streams 3 and 4, and S4F25's
  `DATALENGTH`, which is ordered and so is `NoSpace` past any `U4` rather than refused. The
  equipment ends refuse with the code each row has and never ask the store or a delegate; the host
  ends answer a report they cannot read with their refusal and **raise nothing**, and throw on a
  reply entry they cannot read - `ListAsync`, `RequestStatusAsync`, `RequestTimeToCompletionAsync`.
  Reading the sites found five defects beyond the clamp. Subsystems answered a report it could not
  read with `Accepted`, its configured code, where `Other` is the one that claims nothing. S4F1 and
  S4F17 with no readable port got no reply at all and left the sender on its T3; they answer
  `InvalidPort` and `Denied` now. A handoff notice with its `HOACK` missing read as nought, the
  favourable answer. Chapter 99's parameter sweep had missed `Material`'s two lists, S4F21's and
  S4F29's, which still dropped a malformed pair. And chapter 103's rule had stopped at stream 6 -
  `GemHost` still raised S5F1 as alarm nought, S10F1 as a message from terminal nought and S10F7 as
  the main console gone, found through S18F13, which is S5F1 re-addressed. 85 tests in three
  new files, four older ones restated, 51 controls.

- **Fixed in chapter 105: WaferMap, ProcessJobs and Carriers, both ends.** WaferMap is where the
  rule started, so its reason was re-read first: "the clamp is visible in the data" is false of a
  count, because 65535 is a count a machine may send. Every field of stream 12 is read as itself or
  its body refused; the one clamp kept is S12F5's `MLCL`, only ever compared with a host's room.
  The larger half was nought, which those readers gave for anything unreadable: S12F19's *map
  correctly received*, `PJACK`, `CMDA` and `HCACK` accepted, `JOBSTATE` `Queued`, `QPOSN` not
  waiting - and in Carriers the absent value, "on no port" and "no such carrier". ProcessJobs' five
  list readers dropped entries too, and are n or an exception now; its `HCACK` and `CPACK` enums
  gained the `Other` that CMDA's had.
  154 tests in three new files, one older one restated, 130 controls.

- **What is left: nine sites, found by grepping `Math.Min(.*MaxValue)` under `src/`**, and none is
  owed anything. Six only order - `ATTRRELN` twice in Objects, S15F40's space twice in Recipes,
  `MLCL` in WaferMap, ItemTransfer's `BLKSIZE` - and three are numbers this end computed, two in
  Carriers and one in MaterialFlow.

### 18. What the next chapter would be

The partition is the frontier, and the largest measure is still **"a firmer row does the job", at
16** - read three times, and what is left in it is four rows citing a documented row and twelve citing a
served row no better documented than their own. **"The field the row turns on"** holds 6 now, and
questions 3 and 4 below have been asked of every row in it. Chapter 87 moved S2F19 on it
(`RIC` and `RAC`, definitions no row names); chapter 88 moved S20F25 (`RCPLOCK` is a flag, and the
reference's fifteen `BOOLEAN`s are all flags), and S20F3 and S20F21 left the firmer-row measure with
it, because what each adds was read back only at S20F25. The other eight answered the question the
other way, and the partition's comments say how for each: `RCPSTATE`'s rival `RCPSTAT` is a `U1`
with no table - a format and no vocabulary, for a state the host must act on; nothing names a cell;
the `*RSPSTAT` family is verdicts, not transfer states.

**No block row is left anywhere, and the producer-and-reader measure holds five** - the four
checksum rows under three spellings (S15F11, S20F19, S19F9, S21F19) and S15F47's nameless column -
and since chapter 97 the checksum four have been asked every question below and stayed. The
partition has now had a chapter that moved nothing, which is a signal worth taking: what is left
in it is mostly what this library cannot honestly put on a wire.

So the lead for the next chapter is the measure with the least reading behind it, **"a name with no
second instance"** (S7F21, S14F23). S7F21 has had question 3 in effect - its object is written down,
as `PDEREF`, one of the 213 definitions nothing names, and that is the refusal - but S14F23 has not:
does the dictionary write an attribute change report down somewhere no row uses?

Off the partition there is one lead, and it is the nearer of the two: **a reply that names something
other than what was asked, handed over with nothing but a log line**. Eleven host rows compare the
echo and warn. Where what they return carries the name - `ControlProgram.Id`, `ControlProgramBlock`,
`SubsystemCodeCondition.TargetId`, S13F16's status - a caller can see it. Where it does not, the
caller is given somebody else's answer as its own, and chapter 107 decided a log line is not
something a caller can branch on:

- `Barbatos.SecsGem.ControlPrograms`: `RevisionAsync`, a bare `string?`.
- `Barbatos.SecsGem.ItemTransfer`: `AttributesAsync`, whose callback gets the attributes alone.
- `Barbatos.SecsGem.DataSets`: S13F8's data.
- `Barbatos.SecsGem.Subsystems`: S18F4's state and S18F6's value.
- `Barbatos.SecsGem.Objects`: S14F2 and S14F20 carry the name and compare nothing, so not even the
  log says.

The case for leaving them is that HSMS already matches a reply to its primary by system bytes, so a
different name is more often a machine that spells it differently than one that answered another
question - and `DataSets` has a test that says so on purpose. Whatever is decided, decide it once
for all of them.

The questions that have actually moved rows, in the order they have worked:

1. **Does the row turn on that field at all**, or is the field one column among several?
2. **What stands in the gap's slot** in the row next door?
3. **Does the reference write the vocabulary down somewhere else** - the stream's own family, a
   definition no row names? This is the newest and it moved the oldest refusal in the repository.
4. **Would this citation refuse rows we serve** if it were applied everywhere?
5. **Is the cited row actually firmer?** A tie-break between two illustrations breaks nothing,
   and then the refusal holds only if the served row does everything the refused one does.

Three rows worth naming, because each is a refusal that has survived a re-read and would be the
first thing a sceptical reader asks about:

- **S21F13** - the transfer status. Its `XFRSTAT` is a *status*, and a status is the one kind of
  undefined code with no family: a flag is a `BOOLEAN` fifteen times out of fifteen, an untabled
  `*ACK` reads zero off forty-one siblings, a count is a U-type seventy-nine times over. Nothing
  covers a state. A blocked transfer therefore reports its progress to nobody.
- **S19F9** - the one checksum the machine mints, re-read in chapter 97 and still out: compared
  with an earlier value it asks what S19F3's `TIME` answers, and compared with the host's copy it is
  one function at two ends that the reference never names. Section 12 has the whole argument.
- **S15F45** - the revision compare. Every field reads since the validate went in - `CMPRESULT`
  stands where `VALACK` stands - and what it adds is a **second revision** of one recipe: no served
  row creates one, S15F4 lists one version per recipe, and S20F11 replaces the version it carries.
  If a store ever keeps several versions, this row and S15F47 are the two to reopen together -
  S20F13 is served already and answers for whichever version a store holds.

### 19. Smaller, genuinely open

- **A recipe's revision history** (S15F47). Nothing served creates a revision, so the history has
  nothing to report. The per-recipe `TIME` that used to sit beside it in this bullet is served since
  chapter 92, through S19F3 - and S15F48 carries a `TIME` per revision too, so a store that ever
  keeps history has the time half of that row already.
- **`ItemTransfer`'s blocked half carries byte strings only**, because `ITEMPART` is defined as a
  `B`. A sender with a list to move sends it whole. That is the dictionary's constraint, not a
  shortcut, and it is documented - but it is a real asymmetry with S21F7, and since chapter 96 with
  stream 13 too, whose blocks carry any format because `DSDATA` has none to fix.
- **A blocked data set send does not survive a restart part way through**, by design - a run is a
  transaction in flight, as an open is. A host that loses the connection mid-run opens again and
  sends from the first block; nothing on the wire reports how far a run got.
- **One stream 19 route is declared**, S19F3, and tests assert it is the only one; stream 20 has seven,
  S20F3, S20F9, S20F11, S20F13, S20F15, S20F21 and S20F25, and a test asserts those are all. Three streams are about recipe management and
  two are called that; the package README's first section exists to stop a reader wiring up the
  wrong one, and the equipment dispatches on the stream before the function because S20F11 sends
  where S15F11 verifies and S19F11 deletes.
- **A versioned upload against a store keeping history.** Both shipped stores hold one version per
  recipe, so S20F13 fetches the current one by another key. An application store that keeps older
  revisions may answer it for them, and nothing served tells a host which labels exist - that is
  S15F47's job, still refused.

- **`Objects`' relation query compares attribute text untrimmed** (S14F11's `ATTRDATA` against the
  provider's). It is data rather than an identifier, so padding may be meant - but a fixed-width
  host would find nothing, and nobody has decided which.
- **One failure nobody could reproduce.** During chapter 100's control sweep,
  `GemMessageTests.A_remote_command_runs_and_sees_its_parameters` failed once, in 22 ms, beside a
  control that changes nothing it calls - a raw S2F41 over `GemLink`, asserting the parameters the
  handler saw. That control run again alone, and the suite seventeen times, never repeated it. The
  runner records names and not messages, so which assertion failed is not known; if it shows up
  again, capture the message before rerunning.

- **S20F26 discloses the lock token**, by the row's design and on purpose: it is how a host that
  lost one releases the lock without an operator. A store can keep it back (`Token` null, a
  zero-length `LOCKID`), and both shipped stores disclose. If a deployment ever has more than one
  host per machine, that is the decision to revisit.

## How a chapter runs here

Worth knowing before touching anything, because the suite's value is in the controls and not in the
green:

1. **Measure before building.** Ask the catalogue - `Provenance`, `Anchoring`, `RivalSpellings`,
   `i.Streams` - and record in the package's docs which check the row passed.
2. **Negative controls are the deliverable.** Break each new rule singly, assert the patch matched
   exactly once, check *which* test failed, restore from a pristine copy, and **rebuild afterwards**
   (the catalogue's data file is an embedded resource, so a control run leaves stale output).
   Twelve to thirteen controls a chapter is normal, and roughly one a chapter finds a hole in the
   tests rather than in the code - the last two found an undriven file-store path and an unasserted
   adoption rule.
3. **Documentation is part of the change**: the package `README.md`, its `API-REFERENCE.md`, the
   sample, and the `.csproj` description.
4. **Run the smoke test** after anything that changes what gets packed, including a README.

5. **Add the chapter to `CHAPTERS.md`**, put the previous chapter's hash on its entry, and check
   the README's roadmap has a group for it.

Running the smoke test needs `pwsh`. Where it is not installed, `dotnet tool install --global
PowerShell --version 7.4.6` worked on Linux; the latest version of that tool failed to install
against the .NET 10 SDK.

Two traps that have each cost more than one chapter, both recorded in `CLAUDE.md` at length:

- **Line endings.** Some files are CRLF and some LF; a multi-line patch matches zero times until
  converted, and `grep -c $'\r'` lies about it. Use perl and convert in the script.
- **Fake clocks.** Every test project that awaits a reply carries `[Fact(Timeout = n)]`, because a
  missing reply on a `FakeTimeProvider` hangs silently instead of failing red, and a control runner
  that counts "Failed: 0" must also notice a run with no summary line.
