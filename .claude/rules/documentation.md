---
paths:
  - "**/*.md"
  - "samples/**"
---

# Documentation

Five kinds of reader, and a file is for one of them.

| Reader | Files |
| --- | --- |
| Somebody who uses a package | `README.md`, `src/*/README.md`, `API-REFERENCE.md` and `src/*/API-REFERENCE.md`, `CHANGELOG.md`, `.claude/skills/barbatos-secsgem-*` |
| Somebody who changes this repository | `CONTRIBUTING.md`, `CLAUDE.md`, `.claude/rules`, `.claude/skills/barbatos-dev-*` |
| Somebody who uses an application | `apps/*/docs`, and `.claude/skills/secsgem-studio` for an agent of theirs |
| Somebody who changes an application | `apps/*/README.md`, and its design in `apps/*/DESIGN.md` |
| Somebody who asks why it is as it is | `CHAPTERS.md`, `ROADMAP.md`, `HANDOVER.md` |

- **`src/*/README.md` is shown on nuget.org**, which renders no relative link: links there are absolute, to
  `https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/...`. The packaging check refuses others.
- **What a user reads has no history in it.** Not what a method used to do, nor in which chapter it changed.
  That is for `CHAPTERS.md`, and what a version changed is for `CHANGELOG.md`.
- **A claim about another project is checked or is not made.** Do not name one to say that it is worse.
- **Every C# block in `README.md` and in the consumer skills compiles**:
  `pwsh .claude/skills/barbatos-dev-verify/scripts/check-snippets.ps1`. Compiling is not enough for a sentence
  about behaviour: run it once before it is written.
- A figure that a test holds (the number of messages, of data items) is copied from the test, not
  counted anew.
- Lines are wrapped at 110 characters or fewer; `CHAPTERS.md` and commit messages at 100.
