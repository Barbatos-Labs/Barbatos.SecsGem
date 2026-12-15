# Handover

Where this repository stands, and what is unfinished. Written at commit `2e9c1af`, the blocked
transfer chapter, and brought up to date by chapter 85. **Read [`CLAUDE.md`](CLAUDE.md) first** - it
is the working agreement and it holds the reasoning this file only points at. Every chapter's own
account is in [`CHAPTERS.md`](CHAPTERS.md).

## The state, measured

| | |
| --- | --- |
| Packages | 27 shipping, one folder each under `src/` |
| Test projects | 24 under `tests/`, **3350 tests, 0 failures** on net10.0, one skipped when run as root |
| Target frameworks | net8.0, net9.0, net10.0 - the touched projects are run on all three each chapter |
| Platforms | green on Linux as well as Windows since chapter 84; CI runs both |
| Package smoke test | green on all three (`build/package-smoke/verify-packages.ps1`) |
| Samples | both modes run and print `OK` |
| Working tree | clean at each chapter's commit |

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

### 2. What the next chapter would be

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

### 3. Smaller, genuinely open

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
