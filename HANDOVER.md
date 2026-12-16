# Handover

Where this repository stands, and what is unfinished. Written at commit `2e9c1af`, the blocked
transfer chapter, and brought up to date by chapter 94. **Read [`CLAUDE.md`](CLAUDE.md) first** - it
is the working agreement and it holds the reasoning this file only points at. Every chapter's own
account is in [`CHAPTERS.md`](CHAPTERS.md).

## The state, measured

| | |
| --- | --- |
| Packages | 27 shipping, one folder each under `src/` |
| Test projects | 24 under `tests/`, **3510 tests, 0 failures** on net10.0, one skipped when run as root |
| Target frameworks | net8.0, net9.0, net10.0 - the touched projects are run on all three each chapter |
| Platforms | green on Linux as well as Windows since chapter 84; CI runs both |
| Package smoke test | green on all three (`build/package-smoke/verify-packages.ps1`) |
| Samples | both modes run and print `OK` |
| Working tree | clean at each chapter's commit |

**The reference's 274 primaries: 237 declared, 37 refused.** Every refused row appears exactly once
in `SecsCatalogRefusalPartitionTests`, under the one measure that decides it:

| measure | rows |
| --- | --- |
| the field the row turns on | 6 |
| producer and reader | 7 |
| a name with no second instance | 2 |
| a firmer row does the job | 16 |
| the addition is unobservable | 1 |
| the standard is contradicted | 4 |
| the addressing is missing | 1 |

Ten streams hold those 37; the other ten are served whole - stream 2 joined them in chapter 87. One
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

### 10. What the next chapter would be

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

**The lead for the next chapter is S8F7, by question 4 and the binding question from chapter 90.**
It is refused because nothing tells a receiver the last block has arrived - no `BLKEND`, and the
inquire is anonymous. But S8F3 is anonymous too and is served, and what makes it checkable is that
**the store binds the grant**: S8F1 declares a `LENGTH`, and the store compares it with the bytes
that arrive. The inquire's own row name is "Boot/*Control* Program Load Inquire", so the reference
did not mean it for the boot program alone. If the one outstanding grant binds to the next transfer
- an S8F3, or a run of S8F7s naming one `CPID` - then the end is the block that brings the total to
the granted length, and a block past it is refused with `ACKC8`'s one refusal. The arguments
against, to be weighed rather than assumed: the grant would then name nothing while the blocks name
a program, so two blocked sends interleaved, or an S8F3 after a granted S8F7 run, have to mean
something; and S8F7 would be the only row here that creates a named control program over the wire,
which changes the "write-only boot program" and "`AddAsync` is the only door" statements in two
READMEs. S13F9 is not in the same position: it has an end already, and its gap is the payload.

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
- **S8F7** - the blocked control-program send. No `BLKEND`, and stream 8's inquire is anonymous
  (`S8F1` is a bare `LENGTH`), so a receiver can never learn the last block arrived. It needed no
  family argument and outlived the one that did, which took S8F9 with it in chapter 94 - and it is
  the next chapter's lead above, because a bound grant might be the end it lacks.
- **S15F45** - the revision compare. Every field reads since the validate went in - `CMPRESULT`
  stands where `VALACK` stands - and what it adds is a **second revision** of one recipe: no served
  row creates one, S15F4 lists one version per recipe, and S20F11 replaces the version it carries.
  If a store ever keeps several versions, this row and S15F47 are the two to reopen together -
  S20F13 is served already and answers for whichever version a store holds.

### 11. Smaller, genuinely open

- **A recipe's revision history** (S15F47). Nothing served creates a revision, so the history has
  nothing to report. The per-recipe `TIME` that used to sit beside it in this bullet is served since
  chapter 92, through S19F3 - and S15F48 carries a `TIME` per revision too, so a store that ever
  keeps history has the time half of that row already.
- **`ItemTransfer`'s blocked half carries byte strings only**, because `ITEMPART` is defined as a
  `B`. A sender with a list to move sends it whole. That is the dictionary's constraint, not a
  shortcut, and it is documented - but it is a real asymmetry with S21F7.
- **One stream 19 route is declared**, S19F3, and tests assert it is the only one; stream 20 has seven,
  S20F3, S20F9, S20F11, S20F13, S20F15, S20F21 and S20F25, and a test asserts those are all. Three streams are about recipe management and
  two are called that; the package README's first section exists to stop a reader wiring up the
  wrong one, and the equipment dispatches on the stream before the function because S20F11 sends
  where S15F11 verifies and S19F11 deletes.
- **A versioned upload against a store keeping history.** Both shipped stores hold one version per
  recipe, so S20F13 fetches the current one by another key. An application store that keeps older
  revisions may answer it for them, and nothing served tells a host which labels exist - that is
  S15F47's job, still refused.

- **A padded identifier elsewhere.** Stream 8's defect was a text identifier read trimmed, with the
  empty one meaning a slot. No other package gives the empty identifier a slot, as far as a search
  for one finds; where an empty text field means "every" or "none", a field of spaces now reads the
  same after trimming, which is probably what a host padding fixed-width fields means - but nobody
  has checked package by package, and a sweep that asks each codec what its empty identifier means
  would settle it.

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
