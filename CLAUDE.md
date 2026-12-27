# Barbatos.SecsGem - working agreement

A family of NuGet packages implementing SECS-II (SEMI E5), HSMS-SS (E37) and GEM (E30) for
.NET 8/9/10. Everything here is a **library**: the public API is the product, and a careless
signature is a breaking change in somebody's fab.

## Repository map

```
src/          twenty-eight shipping packages, one folder each (+ README.md, API-REFERENCE.md)
src/Shared/   compile-linked source, not a package: the serialization hub registration, the
              durable record directory seven stores in four packages keep their files with, the
              chunked bytes three packages keep large contents in, the ACKA, ERRCODE and ERRTEXT
              of a service's reply, and how two items compare in a filter
samples/      equipment (passive), host (active), transcode CLI
tests/        one xUnit project per package + IntegrationTests
benchmarks/   BenchmarkDotNet
build/        package icons, strong-name key (git-ignored), the package smoke test
assets/       SML/JSON conformance fixtures
```

## Layering - do not break this

```
Core  <-  Hsms  <-  Gem                                     E30
            ^----  Subsystems, ControlPrograms,
                   ItemTransfer, ProcessDefinitions         E5 streams 18, 8, 21, 19
            ^----  WaferMap, Objects                        E5 stream 12, and E39
                                 ^-- Material               E5 streams 3 and 4; ServiceError only
                                 ^-- DataSets               E5 stream 13; what a table carries only
                                 ^-- Recipes                E5 stream 15; ServiceError and specifiers only
                                 ^-- Carriers, Substrates, ControlJobs, ProcessJobs
                                     (E87, E90, E94, E40)  ^-- MaterialFlow   (joins them)
                                 ^-- PerformanceTracking   (E116)
            ^----  Productivity                             E10 and E79; no messages
                       ^-- PerformanceFlow                  (joins E116 and E10)
  ^-- Catalog                                               reference data, used by tests
  ^-- Serialization.{Sml,Json,Xml,Ini}
  ^-- Mapper  <-- SourceGenerators (analyzer only)
```

- `Core` must never reference a socket, a pipe transport or `Microsoft.Extensions.*`.
  Its only third-party dependency is `CommunityToolkit.HighPerformance`.
- A new format is a new assembly implementing `ISecsFormatReader`/`ISecsFormatWriter` plus an
  `AddSecsXxx()` method. **If adding a format edits `Core`, the design is wrong.**
- The packages beside `Gem` depend on `Hsms` and not on `Gem`: a machine serving wafer maps must not
  drag GEM in.
- **`Catalog` is a test's dependency, never a library's.** A test project references it to hold the
  package's enums and messages against it.
- **Two join packages**, `MaterialFlow` and `PerformanceFlow`, are the only ones that depend on
  several standards, and none of the standards a join connects may depend on another. A new join
  between standards one of them already joins goes into that package.
- A join owns the lock order between the managers it connects. Every manager raises its events
  inside its own lock, so a bridge listens to **one** of the two it joins, never both.

## Where a message's shape comes from

**The catalogue, and the catalogue says how firm each row is.** `Barbatos.SecsGem.Catalog` has every
message with its nesting, compiled from four public sources; `IsConfirmed` is true where a second
one prints the same layers, which is all but thirteen. It is not SEMI E5.

- **Before writing a message, read its row**: `SecsCatalog.TryGetMessage(s, f, out var row)`, then
  `row.Body` and `row.IsConfirmed`. If nobody confirms it, the package's README says so.
- **Two ends of one library agree with each other whatever they write.** A round trip through this
  repository's own host and equipment proves nothing about the nesting. Hold every message a package
  sends against its row, in a test: `row.FindMismatch(message)`. **An empty item fits every row**, so
  fill every field at least once: the witness's `NeverFilled` and `EmptyInAnotherFormat` are empty in
  a test that did.
- **One source agreeing with itself is not evidence.** For 116 chapters this repository measured one
  web page against itself, and that page was wrong about 289 of its 383 illustrated rows. When a row
  is served or refused, ask what a second source prints.
- **A package not yet rewritten says so at the top of its README**, and some prose in it still
  argues from the old catalogue. Do not extend it; rewrite it against the new rows. HANDOVER has the
  list.
- Compare enums with the item's own code table, member by member, in every package that reads the
  item. `AreCodesConfirmed` says whether the table itself had a second witness. An item with a
  reserved range needs a member at the first reserved code, and the reader folds the range onto it
  rather than casting.

## State that outlives the process

Every state machine here has `Capture()` and `Restore()`. A new one keeps these rules:

- **The snapshot is faithful; the judgement is in `Restore`.** Filtering in `Capture` would hide the
  rules in the file instead of in testable code.
- **What a host told the machine comes back; what the machine observed does not.** The one exception
  is E90's wafer positions, because nothing can re-sense them.
- A snapshot does not invent hardware; anything in progress ends the way an interruption ends; and
  `Restore` raises nothing. What was not restored as recorded is in the report's `Adjusted`.

**A store is durable through an implementation and gets no snapshot pair.** The seven keyed stores
share `src/Shared/DurableRecordDirectory.cs`; `GemFileSpool` shares its disk half and keeps its own
record format. The rules they share:

- Write under a temporary name and commit with a rename. The file name is a sequence number and
  nothing else: identity goes **inside** the record, so no name a host chose is part of a path and a
  rename is one atomic rewrite.
- A transaction in flight - a grant, an open - is never written. Neither is what the machine
  produced by running something: a restarted machine has run nothing.
- A step that the disk refuses leaves memory, index and disk as they were.
- **A store keeps bytes, never a `SecsItem` it was handed.** An item given to a `SecsMessage` is
  disposed with it, and an item that arrived belongs to its transaction. A test of this needs an
  array format over 1024 bytes that the codec decoded - text owns nothing and hides the defect. A
  released one throws when it is read. `PooledPayloadThreshold = 1` pools every array.

## Non-negotiables

- **.NET 8, 9, 10 only.** Never add `netstandard` or a `net6`/`net7` shim. TFMs come from
  `$(BarbatosTargetFrameworks)` in `Directory.Build.props` - never hard-coded in a `.csproj`.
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

## Rules for reading what the far end sent

Each of these was a defect in several packages at once.

- **A list of n is n.** An element that cannot be read keeps its place or refuses the row; it is
  never skipped, because a shorter list means something else - often *every*, or *less than asked*.
  Drive a bare value as well as a list.
- **Absent and unreadable are different answers.** A default belongs to a field nobody sent. A field
  that arrived and could not be read refuses the row with the code it already has, and a remark
  calling a default "safe" was judged for the machine while the host was told it had been obeyed.
- **A clamp keeps order and loses identity.** Clamp only a number that is compared; one that is
  matched - an identifier, a correlation, a block number - is read as itself or refused. A cast
  narrows too: grep for `(uint)` as well as `Math.Min`.
- **An empty name is a real name in most fields**, and nought is a real value in most codes. Neither
  may stand for "could not be read". A reported number nobody gave is `null`.
- **`null` for "no such thing" is the machine's to say**: only the zero-length body produces it, and
  anything else unreadable throws.
- **A listing throws when an entry's identity cannot be read**, and leaves out only an entry the
  machine itself answered with nothing. A fault list keeps the entry's place.
- **Where the place is the only name, the count is the echo**: a reply matched by position with
  another length throws. A bare value returned for an echo naming something else throws.
- **Raise an event only when its arguments can say what was not read.** Otherwise refuse, log, and
  raise nothing. A primary that has a reply always gets one.
- **No work in the arguments of `?.Invoke`**: they are not evaluated while nobody listens, and a test
  that listens cannot see it.
- **An interface's default members need an override in every composite**, and a type an interface
  returns needs a public constructor. Neither omission fails to compile.
- **A sentence that says *every* or *everywhere* is checked with a grep** before it is written, and
  again before it is believed. Sweep for what the code does, not for the shape of the first
  instance.

## Build and test

```
dotnet build Barbatos.SecsGem.slnx
dotnet test tests/Barbatos.SecsGem.Core.UnitTests -f net10.0
```

Run one target framework at a time, and run on Linux as well as Windows: CI has a leg on each. A
test that needs a refusal from the platform asks for it in the platform's own terms, probes that it
got one, and skips rather than passes where it cannot.

- **Every new test carries `[Fact(Timeout = 15_000)]`.** The suites run on a `FakeTimeProvider`, so
  a reply that never comes hangs instead of failing. A runner has to notice a run with no summary
  line.
- **Wait for what the assertion reads**, not for the harness's record of the message that caused it.
- **An assertion that prints control characters can fail in silence**: the runner loses the message,
  leaves the test out of its count and says "Passed!". Compare bytes, or `Assert.True` with a plain
  text.
- **Match a log line on the store's own words**, not on a short identifier the temporary directory's
  name could contain.
- **Negative controls are part of the change.** Break each new rule singly in a copy, check that the
  patch matched exactly once and which test failed, and rebuild afterwards: a control run leaves its
  last output behind, and the catalogue's data is embedded.
- Some files are CRLF. A multi-line patch matches nothing until the patch text is converted.

After touching a `.csproj`, `Directory.Build.*`, `Directory.Packages.props` or anything else that
changes what gets packed:

```
pwsh build/package-smoke/verify-packages.ps1
```

It packs, then builds a consumer against the `.nupkg` files. A `ProjectReference` build resolves
assemblies from `bin/` and cannot see a packaging mistake - both found so far were invisible to the
whole test suite.

## Documentation is part of the change

A public API change is not done until the package's `README.md` (the nuget.org landing page)
and `API-REFERENCE.md` are both updated, plus the sample that demonstrates it.

**A chapter is not done until `CHAPTERS.md` has it.** The next number, the commit's subject as the
heading and its message as the body - the message is already written as the chapter's own account,
so nothing is re-derived - and a line in that file's contents list. Its hash cannot be in its own
commit, so the next chapter adds it. Then
check that the README's roadmap has a group the chapter belongs to. The roadmap used to have a row
per chapter and stopped at 47 while thirty-six more landed, because a row was a summary somebody
had to write; a log that is the commit message costs nothing to keep.