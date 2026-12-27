---
paths:
  - "src/**/*.csproj"
  - "src/**/*ServiceCollectionExtensions.cs"
  - "src/**/*Bridge*.cs"
  - "src/Shared/**"
  - "Directory.Packages.props"
---

# Layering: which package may see which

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
