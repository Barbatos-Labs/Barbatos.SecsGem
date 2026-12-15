# Handover

Where this repository stands, and what is unfinished. Written at commit `2e9c1af`, the blocked
transfer chapter, and brought up to date by chapter 87. **Read [`CLAUDE.md`](CLAUDE.md) first** - it
is the working agreement and it holds the reasoning this file only points at. Every chapter's own
account is in [`CHAPTERS.md`](CHAPTERS.md).

## The state, measured

| | |
| --- | --- |
| Packages | 27 shipping, one folder each under `src/` |
| Test projects | 24 under `tests/`, **3375 tests, 0 failures** on net10.0, one skipped when run as root |
| Target frameworks | net8.0, net9.0, net10.0 - the touched projects are run on all three each chapter |
| Platforms | green on Linux as well as Windows since chapter 84; CI runs both |
| Package smoke test | green on all three (`build/package-smoke/verify-packages.ps1`) |
| Samples | both modes run and print `OK` |
| Working tree | clean at each chapter's commit |

**The reference's 274 primaries: 228 declared, 46 refused.** Every refused row appears exactly once
in `SecsCatalogRefusalPartitionTests`, under the one measure that decides it:

| measure | rows |
| --- | --- |
| the field the row turns on | 9 |
| producer and reader | 9 |
| a name with no second instance | 2 |
| a firmer row does the job | 19 |
| the addition is unobservable | 2 |
| the standard is contradicted | 4 |
| the addressing is missing | 1 |

Ten streams hold those 46; the other ten are served whole - stream 2 joined them in chapter 87. Two
streams are refused whole, 17 and 19 - stream 20 stopped being the third when its versioned
download was served.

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

### 4. What the next chapter would be

The partition is the frontier, and the largest measure is still **"a firmer row does the job", at
19** - but it has now been read twice, and what is left in it is four rows citing a documented row
and fifteen citing a served row no better documented than their own, every one of whose additions
chapter 81 read on its own and found unreadable or already answered. The next largest is **"the field the row turns on", at 9**,
and chapter 87 has already asked it question 3 below once: S2F19 - the row the measure called its
clearest, a body that is nothing but the undefined `RSTC`, answered by an undefined `RIACK` - turned
out to have both halves defined under names no row uses, `RIC` (an untabled `B[1]`) and `RAC` (0 OK,
1 Denied). A code with no table is the machine's own vocabulary, as S1F5's `SFCD` is, so the row is
served and stream 2 with it. **Question 3 has not been asked of the other nine** - `CELLNAME`,
`RCPSTATE` four times, `RCPLOCK`, `RCPATTRNAME` twice and `XFRSTAT` - and the cheap way to ask it is
the one that found `RIC`: list the dictionary's definitions that no row names and read them against
each gap's meaning, not its spelling, because neither of chapter 87's pairs is an anagram or a
prefix and the rival measure saw nothing. One candidate already ruled out: the `*RSPSTAT` family is
a verdict status, not a transfer state, so it does not rescue `XFRSTAT`.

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
  (`S8F1` is a bare `LENGTH`), so a receiver can never learn the last block arrived. This one needs
  no family argument and is the firmest refusal of the six block rows.
- **S15F43 and S15F45** - the validate and the revision compare. Their verdicts read zero off the
  `*ACK` family, so the verdict was never the reason; what refuses both is the **list of attribute
  names** beside it, where nothing in the reference declares what a recipe's attributes are.

### 5. Smaller, genuinely open

- **A recipe's revision history** (S15F47) and **a per-recipe `TIME`**: stream 19's directory carries
  a timestamp per recipe that stream 15's cannot. Nothing in stream 15 creates a revision, so the
  history has nothing to report; the timestamp is simply a column stream 15 lacks.
- **`ItemTransfer`'s blocked half carries byte strings only**, because `ITEMPART` is defined as a
  `B`. A sender with a list to move sends it whole. That is the dictionary's constraint, not a
  shortcut, and it is documented - but it is a real asymmetry with S21F7.
- **No stream 19 route is declared anywhere**, deliberately, and tests assert it; stream 20 has two,
  S20F9 and S20F11, and a test asserts those are all. Three streams are about recipe management and
  two are called that; the package README's first section exists to stop a reader wiring up the
  wrong one, and the equipment dispatches on the stream before the function because S20F11 sends
  where S15F11 verifies and S19F11 deletes.
- **S20F13**, the versioned upload request, stays out as an addition nobody can see: S20F14 does not
  echo the version, so a host told `Accepted` cannot learn which version it is getting. If a reply
  ever has to carry it, that is the row to reopen.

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
