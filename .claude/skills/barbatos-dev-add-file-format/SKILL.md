---
name: barbatos-dev-add-file-format
description: Add a new text or file format for SECS messages to the Barbatos.SecsGem repository as its own Barbatos.SecsGem.Serialization.<Format> package - the reader and writer, the AddSecsXxx method, the capability descriptor, conformance fixtures, tests, solution, smoke test and documents. Use this whenever asked to add, support, read or write another format (YAML, CSV, a vendor's log format) in this repository, or to change how the SML, JSON, XML or INI reader or writer behaves.
---

# A new format package

A format is an assembly with an `ISecsFormatReader`, an `ISecsFormatWriter` and an `AddSecsXxx()`.
**If a line of `Core` has to change for it, the design is wrong.**
`src/Barbatos.SecsGem.Serialization.Ini` is the smallest example; copy its shape.

## Decide first

- A parser from NuGet is a cost for every user. Ask the owner before adding one. The runtime's own
  readers, or a small one by hand, are preferred.
- What can the format hold? Several messages, message names, item labels, types of numbers. That
  becomes the `SecsFormatDescriptor`, from which the transcoder tells what a conversion loses. A
  format that says it can and does not loses data in silence.

## The package

1. `src/Barbatos.SecsGem.Serialization.<Format>/`, with the project copied from the INI one: `PackageId`,
   `Description`, `PackageTags`, `$(BarbatosTargetFrameworks)`, and the linked
   `src/Shared/SecsSerializationRegistration.cs`.
2. `<Format>Format.cs`: the identifier, extensions and descriptor. `<Format>FormatReader.cs` and
   `...Writer.cs`: `sealed`, asynchronous, over streams and pipes, with nothing of the whole file in
   one array.
3. `<Format>ServiceCollectionExtensions.cs`, in the namespace `Microsoft.Extensions.DependencyInjection`:
   `SecsSerializationRegistration.AddHub(services)` and two `TryAddEnumerable`.
4. A file that cannot be read throws the format exception with the line, never what a parser threw.
5. Every format, every number at its limits, `NaN` and the infinities, empty items, empty lists,
   text with quotes, control characters and bytes over 127. The writer uses
   `SecsWriteOptions.NewLine`, not the platform's.

## Tests and wiring

- Fixtures `assets/conformance/<name>.<ext>` for each of the existing names; the conformance tests in
  `tests/Barbatos.SecsGem.Serialization.UnitTests` compare them with the binary.
- `Barbatos.SecsGem.slnx`, the reference in that test project, `build/package-smoke/Consumer`, the
  benchmark and the transcode sample.
- The package's `README.md` and `API-REFERENCE.md`, the lists in the root `README.md` and `API-REFERENCE.md`,
  `CHANGELOG.md`, and the package table in the skill `barbatos-secsgem-setup`.

Then `barbatos-dev-verify`, the smoke test included.
