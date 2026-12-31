# Barbatos.SecsGem - working agreement

A family of NuGet packages implementing SECS-II (SEMI E5), HSMS-SS (E37) and GEM (E30) for
.NET 8/9/10. Everything here but `apps/` is a **library**: the public API is the product, and a careless
signature is a breaking change in somebody's fab.

## Repository map

```
src/          twenty-eight shipping packages, one folder each (+ README.md, API-REFERENCE.md)
src/Shared/   compile-linked source, not a package: the serialization hub registration, the
              durable record directory seven stores in four packages keep their files with, the
              chunked bytes three packages keep large contents in, the ACKA, ERRCODE and ERRTEXT
              of a service's reply, and how two items compare in a filter
samples/      equipment (passive), host (active), transcode CLI
apps/         applications on the libraries' projects, never packed, in the solution with them and with a
              workflow of their own: SecsGemStudio (apps/SecsGemStudio/README.md)
tests/        one xUnit project per package + IntegrationTests
benchmarks/   BenchmarkDotNet
build/        package icons, strong-name key (git-ignored), the package smoke test
assets/       SML/JSON conformance fixtures
.claude/      rules, skills and evals (skills/README.md)
```

## Rules by area, and skills

A rule loads by itself when a file it is about is opened. Read it before planning a change there, too.

| Rule | What it says |
| --- | --- |
| [`layering`](.claude/rules/layering.md) | Which package may depend on which, the two joins, the lock order |
| [`messages`](.claude/rules/messages.md) | The catalogue is where a message's shape comes from, and how firm a row is |
| [`reading-the-far-end`](.claude/rules/reading-the-far-end.md) | Lists, defaults, clamps, `null` and empty names in what arrives. Each was a defect in several packages |
| [`durable-state`](.claude/rules/durable-state.md) | `Capture()` and `Restore()`, the seven file stores, and why a store keeps bytes |
| [`tests`](.claude/rules/tests.md) | Timeouts, fake time, negative controls |
| [`packaging`](.claude/rules/packaging.md) | What is packed, signed and published |
| [`documentation`](.claude/rules/documentation.md) | Which file is for which reader, and what each must not contain |

| Skill | When |
| --- | --- |
| [`barbatos-dev-verify`](.claude/skills/barbatos-dev-verify/SKILL.md) | Choosing and running the checks for a change |
| [`barbatos-dev-chapter`](.claude/skills/barbatos-dev-chapter/SKILL.md) | A piece of work from the first measurement to the record |
| [`barbatos-dev-add-file-format`](.claude/skills/barbatos-dev-add-file-format/SKILL.md) | A new `Serialization.<Format>` package |
| [`barbatos-dev-release`](.claude/skills/barbatos-dev-release/SKILL.md) | Public API changes, versions, and what the publishing workflow does |

The `barbatos-secsgem-*` skills are for applications that use the packages. They are part of the product, and
the reference here for how something should look to a user. `secsgem-studio` is for an agent that works in
SecsGemStudio, and is shipped with it.

The three layering rules that no change may break:

- `Core` never references a socket, a pipe transport or `Microsoft.Extensions.*`.
- No standard's package depends on another's; `MaterialFlow` and `PerformanceFlow` join them.
- `Catalog` is a test's dependency, never a library's.

An application under `apps/` may use all of them, `Catalog` too, and nothing under `src/` may know of it.

## Non-negotiables

- **.NET 8, 9, 10 only.** Never add `netstandard` or a `net6`/`net7` shim. TFMs come from
  `$(BarbatosTargetFrameworks)` in `Directory.Build.props` - never hard-coded in a `.csproj`. An
  application is on .NET 10 alone, by `apps/Directory.Build.props`.
  `net11.0` lands there once the SDK is installed.
- **No obsolete I/O.** No `BinaryFormatter`, no blocking `NetworkStream`, no `byte[]`
  allocation that can land on the Large Object Heap. Socket async, `System.IO.Pipelines`,
  `System.Threading.Channels`, `Span<T>`, `ReadOnlySequence<byte>`, `ArrayPool`.
- **Timers go through `TimeProvider`.** A test that waits on a wall clock is a flaky test.
- **C# 14, three runtimes.** Compiler-only features are fine everywhere; a type that ships with
  the runtime (`System.Threading.Lock`) needs `#if NET9_0_OR_GREATER`.
- **No `InternalsVisibleTo`.** If a test needs internal behaviour, that behaviour becomes
  documented public API, or the test goes through the public surface.
- **Public API discipline.** XML docs on every public member, `<remarks>` for the *why*; new
  types are `sealed`; a rename keeps the old member as `[Obsolete]`.
- **Central Package Management.** Every version lives in `Directory.Packages.props`.
- `.editorconfig` is the style authority, including the MIT header on every new `.cs` file.

## Build and test

```
dotnet build Barbatos.SecsGem.slnx
dotnet test tests/Barbatos.SecsGem.Core.UnitTests -f net10.0
```

After anything that changes what gets packed: `pwsh build/package-smoke/verify-packages.ps1`. After
a change to `README.md`, a consumer skill or a public name one of them uses: `pwsh
.claude/skills/barbatos-dev-verify/scripts/check-snippets.ps1`.

## Documentation is part of the change

A public API change is not done until the package's `README.md` (the nuget.org landing page)
and `API-REFERENCE.md` are both updated, plus the sample that demonstrates it.
What a user of the package would notice also goes into `CHANGELOG.md`, under the version not released yet, and
into the consumer skill that shows it.

**A chapter is not done until `CHAPTERS.md` has it.** The next number, the commit's subject as the
heading and its message as the body - the message is already written as the chapter's own account,
so nothing is re-derived - and a line in that file's contents list. Its hash cannot be in its own
commit, so the next chapter adds it. Then
check that `ROADMAP.md` has a group the chapter belongs to. The roadmap used to have a row
per chapter and stopped at 47 while thirty-six more landed, because a row was a summary somebody
had to write; a log that is the commit message costs nothing to keep.