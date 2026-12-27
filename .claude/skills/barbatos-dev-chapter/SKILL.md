---
name: barbatos-dev-chapter
description: Carry one piece of work in the Barbatos.SecsGem repository from measuring to the record - read the catalogue rows, write the codec, manager and both ends, hold the messages against the catalogue, break each rule in a control, update the package documents, and write the chapter in CHAPTERS.md. Use this whenever adding or changing a SECS message, stream, SEMI standard or state machine under src/, fixing a defect in how a message is read or written, or continuing the numbered chapters.
---

# A chapter of work

A chapter is one commit with one idea, written so that the next reader can check the reason.
`HANDOVER.md` says what is open; `CHAPTERS.md` has what was done and why.

## 1. Measure first

- Read the rows: `SecsCatalog.TryGetMessage(s, f, out var row)`, then `row.Body`, `row.IsConfirmed`,
  `row.Direction`, and the items' code tables with `AreCodesConfirmed`.
- Look for a second opinion on what the message **means**. The catalogue has only its shape.
  `HANDOVER.md` names equipment makers' manuals that print the rules, and which chapter used which
  page.
- If no public source says what a field means, do not guess it into a type. Leave it to the
  application, or do not serve the message, and say so in the README.
- Facts only. No sentence of a manual or a standard is copied here.

## 2. Write it

- Which package: `.claude/rules/layering.md`. How to read what arrives:
  `.claude/rules/reading-the-far-end.md`. State that lasts: `.claude/rules/durable-state.md`.
- Both ends: what the machine answers, the host can ask, and the other way round.
- One codec per stream in `Internal/`, used by both ends.
- A primary that has a reply always gets one, with the code that says what was wrong.

## 3. Prove it

- Drive everything the package sends through the catalogue witness (`tests/Shared/CatalogueWitness.cs`), with
  every field filled at least once.
- A round trip between the two ends of this library is not evidence for a shape. The catalogue is.
- Then the controls and the runs: skill `barbatos-dev-verify`.

## 4. Say it

- The package's `README.md` and `API-REFERENCE.md`, the `.csproj` description, the sample, the smoke test's
  consumer.
- `CHANGELOG.md`, for what a user would notice, and the consumer skill that shows it.
- `ThirdPartyNotices.txt` when a new source was used.

## 5. Record it

- `CHAPTERS.md`: the number, the subject of the commit as heading, its message as body, a line in the contents
  list, and the hash of the previous chapter on its entry.
- `ROADMAP.md`: a row, or the group it belongs to.
- `HANDOVER.md`: the chapter it is up to date with, and what is open now.
- The commit message says what was wrong or missing, what a source prints, what was decided and what
  was left open, wrapped at 100 characters.

A chapter that finds an earlier reason wrong says so, and leaves the earlier entry as it stands.
