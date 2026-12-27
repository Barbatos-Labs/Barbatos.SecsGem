---
name: barbatos-dev-verify
description: Choose and run the checks for a change in the Barbatos.SecsGem repository - which test projects and target frameworks, a runner that notices a run that ended without a summary, negative controls that prove a test can fail, the package smoke test, the compiled documentation snippets, the samples, and reading CI. Use this whenever code, project files, workflows, README files or skills in this repository were changed and have to be shown to work, before every commit, and whenever a test fails only sometimes or only in CI.
---

# Verifying a change

## What a change needs

| Changed | Run |
|---|---|
| Code in one package | its tests on all three frameworks, then every project on `net10.0` |
| `Core`, `Hsms`, `src/Shared` | every project on all three frameworks |
| A message that is sent or read | also the package's `...AgainstTheCatalogueTests`; `NeverFilled` and `EmptyInAnotherFormat` are empty |
| `.csproj`, `Directory.*`, `build/`, a package's README | `pwsh build/package-smoke/verify-packages.ps1` |
| `README.md`, a consumer skill, a public name they use | `scripts/check-snippets.ps1` |
| The catalogue's data | `Catalog.UnitTests`, which reads figures out of the prose as well |
| Behaviour a sample shows | run both modes of the host sample; each ends with `OK` |

## Running the tests

```
pwsh .claude/skills/barbatos-dev-verify/scripts/run-tests.ps1
pwsh .claude/skills/barbatos-dev-verify/scripts/run-tests.ps1 -Filter "Gem.*,Hsms.*" -Frameworks net8.0,net9.0,net10.0
```

It builds the chosen projects once, runs a few at a time, and fails when a project printed no summary. A
test host that dies does not fail `dotnet test` by itself in every case, so count the runs and do not look for
the word "Failed". Report the counts as the log prints them.

The suites use a `FakeTimeProvider`: a reply that never comes hangs and does not fail. That is what the
`Timeout = 15_000` on every test is for.

## Negative controls

A test that passes says nothing until it was seen to fail. For each new rule:

1. Copy the working tree without `bin`, `obj` and `.git` to a temporary directory.
2. Break one rule in the copy with a patch, and assert that the patch matched **exactly once**. Some files are
   CRLF: a patch of several lines matches nothing until it is converted.
3. Build, and run the project that should notice. Write down which test failed. If none did, the
   rule has no test: write it.
4. Undo the patch and go on with the next. Rebuild at the end, because the last broken output stays in `bin`.

Never do this in the working tree. A control that does not compile proves nothing either.

## Packages

`pwsh build/package-smoke/verify-packages.ps1` packs everything, reads each package, and builds and
runs a consumer from the `.nupkg` files on all three frameworks. `-SkipPack` uses the packages
already in `artifacts/smoke-feed`, and `-RequireSigned` is for a build that had the key. See
`build/package-smoke/README.md`.

## CI

It runs on Linux and Windows after a push. Look at it; it was red for forty-eight chapters while
everything passed locally:

```
gh api "repos/Barbatos-Labs/Barbatos.SecsGem/actions/runs?branch=main&per_page=3" --jq '.workflow_runs[] | "\(.head_sha[0:7]) \(.name) \(.status) \(.conclusion)"'
```

A test that fails there now and then is read like one that always fails. Most of those had found a
defect. Never skip one or run it again until it passes.
