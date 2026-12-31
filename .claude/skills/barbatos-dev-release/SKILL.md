---
name: barbatos-dev-release
description: Change the public API of the Barbatos.SecsGem NuGet packages safely and prepare a release - what counts as breaking, obsoleting, the version in Directory.Build.props, CHANGELOG, package validation against the last release, strong names, and what the publishing workflow does and needs. Use this whenever a public type or member under src/ is added, renamed, removed or changes its behaviour, whenever asked to bump the version, write release notes, prepare a release or publish to NuGet, and before editing anything in .github/workflows.
---

# Public API and releases

A version on nuget.org can be hidden and never replaced, and somebody's machine keeps calling what
it was built against. A release cannot be undone.

## Changing public API

1. Prefer an addition: a new member or an overload. An optional parameter on an existing method
   breaks callers that are already compiled.
2. A rename keeps the old member as `[Obsolete("Use X instead.")]`. It is removed in a major
   version, with the owner's agreement.
3. What goes over the wire, which code answers what, what is thrown and when an event is raised are
   API too. The compiler says nothing about them, so `CHANGELOG.md` has to.
4. XML documentation, the package's `README.md` and `API-REFERENCE.md`, the consumer skills and the
   sample change with it. Look for the old name: `grep -rn "Name" README.md API-REFERENCE.md
   src/*/README.md .claude/skills .claude/evals samples`.

While the version is 0.x a minor version may break; it is still said in `CHANGELOG.md` under **Changed** or
**Removed**.

## Preparing a version

1. `<Version>` and `<AssemblyVersion>` in `Directory.Build.props`. Breaking is major (minor while 0.x), an
   addition is minor, a fix is a patch.
2. `CHANGELOG.md`: the heading `## [x.y.z] - Unreleased` becomes `## [x.y.z] - YYYY-MM-DD`. The
   workflow refuses a release without the date.
3. From the second version on, set `PackageValidationBaselineVersion` in `Directory.Build.targets`
   to the last published version. `dotnet pack` then fails on what breaks a caller of it. The first
   release has nothing to compare with.
4. Everything in `barbatos-dev-verify`: all projects, all three frameworks, the smoke test, the snippets.
5. Commit it by itself, and see CI green on both legs.

## What the publishing workflow does

`.github/workflows/barbatos-secsgem-cd-nuget.yml`, on Windows:

- **Started by hand it is a rehearsal**: it checks the version and the changelog, takes the applications out
  of the solution, writes the key, restores, builds, runs every test of the packages, packs, runs the smoke
  test with `-RequireSigned`, and leaves the packages as an artifact. It never pushes.
- **Publishing a GitHub Release does the same and then pushes** all packages and symbols to
  nuget.org. The tag is `v` and the version. A release with another tag, such as `app-v0.1.0` of SecsGemStudio,
  is an application's, has a workflow of its own (`secsgemstudio-release.yml`) and pushes nothing.
- `--skip-duplicate` lets a push that stopped halfway be run again. It also means that a version
  that is already there is not replaced, and nothing says so.

It needs, set up once by the owner:

| What | Where |
| --- | --- |
| The environment `production`, best with the owner as required reviewer | the repository's settings |
| The secret `STRONG_NAME_KEY`: the `.snk` file in Base64 | that environment |
| A Trusted Publishing policy for this repository, this workflow file and that environment | nuget.org |

**The first published version has to be signed already.** A strong name is part of an assembly's
identity: adding it later breaks everybody who referenced the unsigned one, and so does another key.

## What an agent does not do

It does not create a GitHub Release, push a tag, push a package or start the publishing workflow.
Those are the owner's. Prepare it, say exactly what was run, and name what is left. Ask before
changing a workflow that holds the credentials.
