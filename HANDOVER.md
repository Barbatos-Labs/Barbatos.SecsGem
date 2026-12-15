# Handover

Where this repository stands, and what is unfinished. Written at commit `2e9c1af`, the blocked
transfer chapter. **Read [`CLAUDE.md`](CLAUDE.md) first** - it is the working agreement and it holds
the reasoning this file only points at.

## The state, measured

| | |
| --- | --- |
| Packages | 27 shipping, one folder each under `src/` |
| Test projects | 24 under `tests/`, **3324 tests, 0 failures** on net10.0 |
| Target frameworks | net8.0, net9.0, net10.0 - the touched projects are run on all three each chapter |
| Package smoke test | green on all three (`build/package-smoke/verify-packages.ps1`) |
| Samples | both modes run and print `OK` |
| Working tree | clean; `main` is pushed |

**The reference's 274 primaries: 225 declared, 49 refused.** Every refused row appears exactly once
in `SecsCatalogRefusalPartitionTests`, under the one measure that decides it:

| measure | rows |
| --- | --- |
| the field the row turns on | 10 |
| producer and reader | 9 |
| a name with no second instance | 2 |
| a firmer row does the job | 20 |
| the addition is unobservable | 3 |
| the standard is contradicted | 4 |
| the addressing is missing | 1 |

Eleven streams hold those 49; the other nine are served whole.

## What is unfinished

### 1. The roadmap in `README.md` stops at chapter 47

This is the one real gap in the documentation, and it is the largest. The table at
*Roadmap* has a row per chapter up to **47** (`0af5ecd`, "one item cannot mean two things").
**Thirty-five chapters have landed since and none has a row.** They are, oldest first:

```
0d8718d  the last seven primaries the reference documents
e815875  nine of stream 7's fifteen illustrated rows
3148ed3  stream 4's handoff protocol
76d661d  the gapless streams finished
a7ec5a4  stream 14's last two pairs
ed34e84  stream 6 finished
6e2172d  stream 2 finished
37d10e4  streams 19 and 20 re-read
ea28053  stream 17 re-read
218c5e4  stream 4's job half
91292f2  stream 7's command cancel
7c13e85  stream 15's rename, copy and lock
c7b75e1  stream 1's last row
6968987  stream 6's notification report
15be471  stream 7's formatted directory
a223e64  stream 7's matrix family
4f45511  S7F21 re-read and confirmed
622818b  stream 15's current recipe
7c50156  stream 20 re-read a second time
35a7ec5  the refusals as one partition
144cbb5  a recipe store that outlives the process
390e4fb  the other three transfer stores
dc2f0b3  stream 7's three stores on a disk
2c90fb2  service programs that outlive the process
d663c01  the spool takes the shared write
0fffac8  all 524 rows audited against the reference
ca91e0d  the routing-table measure retired
7c00ccd  the addressing measure down to one row
f2e0ebe  S6F29
004a9f0  the recipe attribute pair
3088c38  the recipe directory
6762ae3  the owner and the namespace attribute
fc69ddd  the recipe version
5e34ca8  the two recipe flags
2e9c1af  the blocked transfer
```

Each commit message is written as that chapter's own account, so the rows can be built from
`git log` without re-deriving anything. **Decide first whether the table should still be per
chapter**: rows 0 to 41 are milestones and 42 onwards are chapter narratives, so it had already
drifted before it stopped. A per-chapter log may belong somewhere other than a roadmap.

### 2. Documentation figures and claims go stale silently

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

So the thing that drifts is not only a number. **A capability claim can contradict the code**, and
nothing catches it: `SecsCatalogRefusalPartitionTests` pins the partition in code, and the prose
repeats it by hand in `CLAUDE.md`, the root `README.md`, `src/Barbatos.SecsGem.Catalog/README.md`
and each served package's own two documents. A chapter that moves a row has to sweep all of them
for: the two totals, the seven measure counts, the per-stream served and refused counts, each
package's "N of the stream's M pairs", its declared primary count, and any sentence naming a row
the chapter just served.

**And a single-line grep is not a sweep.** `CLAUDE.md`'s repository map is hard-wrapped inside a
code fence, so a phrase splits across lines: `grep "block-item measurement"` reported the file
clean while the words sat on consecutive lines. Sweep that file with a whitespace-tolerant pattern:

```
perl -0777 -ne 'print "HIT\n" if /block-item\s+measurement/' CLAUDE.md
```

The roadmap's historical rows are the exception and were deliberately left alone: row 41 states the
block-item measurement as that chapter's conclusion, which it was. A log records what was decided,
so the supersession belongs in the blocked-transfer row that item 1 is missing, not in a rewrite of
row 41.

### 3. What the next chapter would be

The partition is the frontier, and the measure to re-read is **"a firmer row does the job" at 20
rows** - it is the largest, and it has been read once (so the easy half is gone). The questions
that have actually moved rows, in the order they have worked:

1. **Does the row turn on that field at all**, or is the field one column among several?
2. **What stands in the gap's slot** in the row next door?
3. **Does the reference write the vocabulary down somewhere else** - the stream's own family, a
   definition no row names? This is the newest and it moved the oldest refusal in the repository.
4. **Would this citation refuse rows we serve** if it were applied everywhere?

Three rows worth naming, because each is a refusal that has survived a re-read and would be the
first thing a sceptical reader asks about:

- **S21F13** - the transfer status. Its `XFRSTAT` is a *status*, and a status is the one kind of
  undefined code with no family: a flag is a `BOOLEAN` fifteen times out of fifteen, an untabled
  `*ACK` reads zero off forty-one siblings, a count is a U-type seventy-nine times over. Nothing
  covers a state. A blocked transfer therefore reports its progress to nobody.
- **S8F7** - the blocked control-program send. No `BLKEND`, and stream 8's inquire is anonymous
  (`S8F1` is a bare `LENGTH`), so a receiver can never learn the last block arrived. This one needs
  no family argument and is the firmest refusal of the six block rows.
- **S15F43 and S15F45** - the validate and the revision compare. Their verdicts read zero off the
  `*ACK` family, so the verdict was never the reason; what refuses both is the **list of attribute
  names** beside it, where nothing in the reference declares what a recipe's attributes are.

### 4. Smaller, genuinely open

- **A recipe's revision history** (S15F47) and **a per-recipe `TIME`**: stream 19's directory carries
  a timestamp per recipe that stream 15's cannot. Nothing in stream 15 creates a revision, so the
  history has nothing to report; the timestamp is simply a column stream 15 lacks.
- **`ItemTransfer`'s blocked half carries byte strings only**, because `ITEMPART` is defined as a
  `B`. A sender with a list to move sends it whole. That is the dictionary's constraint, not a
  shortcut, and it is documented - but it is a real asymmetry with S21F7.
- **No stream 19 or stream 20 route is declared anywhere**, deliberately, and tests assert it. Three
  streams are called Recipe Management; the package README's first section exists to stop a reader
  wiring up the wrong one.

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

Two traps that have each cost more than one chapter, both recorded in `CLAUDE.md` at length:

- **Line endings.** Some files are CRLF and some LF; a multi-line patch matches zero times until
  converted, and `grep -c $'\r'` lies about it. Use perl and convert in the script.
- **Fake clocks.** Every test project that awaits a reply carries `[Fact(Timeout = n)]`, because a
  missing reply on a `FakeTimeProvider` hangs silently instead of failing red, and a control runner
  that counts "Failed: 0" must also notice a run with no summary line.
