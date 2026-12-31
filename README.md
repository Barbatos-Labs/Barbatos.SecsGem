# Barbatos.SecsGem

<img src="https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/build/nuget.png?raw=true" alt="Barbatos.SecsGem logo" width="160">

**SECS-II, HSMS and GEM for .NET 8, 9 and 10, for both ends of the link: the equipment and the host.**

[![ci](https://github.com/Barbatos-Labs/Barbatos.SecsGem/actions/workflows/ci.yml/badge.svg)](https://github.com/Barbatos-Labs/Barbatos.SecsGem/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/Barbatos.SecsGem.svg)](https://www.nuget.org/packages/Barbatos.SecsGem)
[![License](https://img.shields.io/github/license/Barbatos-Labs/Barbatos.SecsGem)](LICENSE.md)

- **The whole link.** Every HSMS timer from T3 to T8, Select, Deselect, Linktest, Separate and the
  stream 9 reports. The connection is one loop that owns its state, so no transition re-enters another.
- **Both ends of GEM.** `GemEquipment` is the machine: states, reports, alarms, commands, recipes, traces
  and spooling. `GemHost` is the other end, with the acknowledgement codes as enums.
- **The standards beside GEM, one package each.** Carriers, wafers, process and control jobs (GEM 300),
  wafer maps, recipes, equipment performance. A machine takes the ones it needs.
- **Messages you can read.** SECS-II binary, SML, JSON, XML, INI and C# objects, each convertible to the
  others, with a report of what the target format could not hold.
- **Made for .NET.** Pipelines and pooled memory, `TimeProvider` for every timer, `Microsoft.Extensions`
  hosting, options and logging.

## Contents

- [Install](#install)
- [A machine](#a-machine)
- [A host](#a-host)
- [Messages, files and objects](#messages-files-and-objects)
- [Packages](#packages)
- [Coverage, and what is not here](#coverage-and-what-is-not-here)
- [Documentation](#documentation)
- [Build](#build)

## Install

```
dotnet add package Barbatos.SecsGem.Gem
```

That is GEM with the link and the messages under it. For a plain HSMS link take `Barbatos.SecsGem`
instead: the messages, the link and SML.

## A machine

```csharp
// Program.cs
using Barbatos.SecsGem;
using Barbatos.SecsGem.Gem;

var builder = Host.CreateApplicationBuilder(args);
var pressure = 1.5;

builder.Services
    .AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddGemEquipment(model => model
        .AddStatusVariable(2, "Pressure", () => SecsItem.F8(pressure), "mbar")
        .AddDataVariable(10, "LotId")
        .AddEvent(1_001, "ProcessEnd")
        .AddAlarm(new GemAlarm { Id = 9_000, Text = "Chamber pressure outside its window" })
        .AddRemoteCommand("START", (context, _) => ValueTask.FromResult(
            context.GetText("LOTID") is { Length: > 0 }
                ? GemHostCommandAcknowledgement.CompletionLater
                : GemHostCommandAcknowledgement.InvalidParameter)))
    .AddGemSpooling()
    .RunAsHostedService();

await builder.Build().RunAsync();
```

```json
{
  "Barbatos": {
    "SecsGem": { "Mode": "Passive", "IpAddress": "0.0.0.0", "Port": 5000, "DeviceId": 0 },
    "Gem": { "ModelName": "ETCH-1", "SoftwareRevision": "1.0.0" }
  }
}
```

The library answers the host's GEM messages. The machine says what happened, with the values it is about:

```csharp
await equipment.TriggerEventAsync(
    1_001,
    new Dictionary<uint, Func<SecsItem>> { [10] = () => SecsItem.A("LOT-1") });

await equipment.SetAlarmAsync(9_000);
```

## A host

```csharp
builder.Services
    .AddSecsGem(builder.Configuration)          // Mode: Active, IpAddress: the machine's
    .UseTcp()
    .AddGemHost(builder.Configuration)
    .RunAsHostedService();
```

```csharp
host.EventReportReceived += (_, e) =>
    Console.WriteLine($"Event {e.EventId}: lot {e.Reports[0].Values[0].GetString()}");

await host.EstablishCommunicationsAsync();
await host.DefineReportsAsync([(6_000, [10, 2])]);
await host.LinkEventsAsync([(1_001, [6_000])]);
await host.EnableEventsAsync(enable: true, [1_001]);

var started = await host.SendHostCommandAsync("START", [("LOTID", "LOT-1")]);
Console.WriteLine(started.IsAccepted);
```

Each call returns the machine's acknowledgement, and a real host looks at it. A complete one, with the
order that works after a restart, is in the
[host skill](.claude/skills/barbatos-secsgem-host/SKILL.md).

## Messages, files and objects

```csharp
using var parsed = SmlConvert.ParseSml("S1F3 W <L [1] <U4 [1] 2>> .");
Console.WriteLine(parsed.ToSml());
```

```csharp
services.AddSecsSml().AddSecsJson();

var transcoder = provider.GetRequiredService<SecsTranscoder>();
var report = await transcoder.TranscodeFileAsync("recipe.sml", "recipe.json");
Console.WriteLine(report);   // sml -> json: 1 message(s), 2 warning(s)
```

```csharp
using var item = SecsSerializer.Serialize(new { Lot = "LOT-1", Slots = 25 });   // L, A 'LOT-1', I4 25
```

## Packages

All of them are `Barbatos.SecsGem.` and the name, and target .NET 8, 9 and 10. Each one's README is its
guide.

**The link and the messages**

| Package | What it is |
| --- | --- |
| [`Core`](src/Barbatos.SecsGem.Core/README.md) | `SecsItem`, `SecsMessage` and the binary codec. No sockets, no container |
| [`Hsms`](src/Barbatos.SecsGem.Hsms/README.md) | The HSMS-SS connection (SEMI E37), hosting and dependency injection |
| [`Barbatos.SecsGem`](src/Barbatos.SecsGem/README.md) | `Core`, `Hsms` and `Serialization.Sml` in one reference |
| [`Serialization.Sml`](src/Barbatos.SecsGem.Serialization.Sml/README.md), [`.Json`](src/Barbatos.SecsGem.Serialization.Json/README.md), [`.Xml`](src/Barbatos.SecsGem.Serialization.Xml/README.md), [`.Ini`](src/Barbatos.SecsGem.Serialization.Ini/README.md) | Text formats, one package each |
| [`Mapper`](src/Barbatos.SecsGem.Mapper/README.md) | C# objects to items and back |
| [`SourceGenerators`](src/Barbatos.SecsGem.SourceGenerators/README.md) | The mapper without reflection, for trimming and Native AOT |
| [`Catalog`](src/Barbatos.SecsGem.Catalog/README.md) | 514 messages and 388 data items as data, and a check of a message against them |

**GEM and GEM 300**

| Package | What it is |
| --- | --- |
| [`Gem`](src/Barbatos.SecsGem.Gem/README.md) | GEM (SEMI E30), the equipment and the host |
| [`Carriers`](src/Barbatos.SecsGem.Carriers/README.md) | Carriers and load ports (E87), stream 3 from S3F17 |
| [`Substrates`](src/Barbatos.SecsGem.Substrates/README.md) | Wafer tracking (E90) |
| [`ProcessJobs`](src/Barbatos.SecsGem.ProcessJobs/README.md) | Process jobs (E40), stream 16 |
| [`ControlJobs`](src/Barbatos.SecsGem.ControlJobs/README.md) | Control jobs (E94) |
| [`MaterialFlow`](src/Barbatos.SecsGem.MaterialFlow/README.md) | The joins between those four |
| [`Objects`](src/Barbatos.SecsGem.Objects/README.md) | Object services (E39), stream 14 |
| [`PerformanceTracking`](src/Barbatos.SecsGem.PerformanceTracking/README.md) | Equipment performance tracking (E116) |
| [`Productivity`](src/Barbatos.SecsGem.Productivity/README.md) | Equipment states, availability and OEE (E10, E79) |
| [`PerformanceFlow`](src/Barbatos.SecsGem.PerformanceFlow/README.md) | The join between E116 and E10 |

**One stream each**

| Package | What it is |
| --- | --- |
| [`WaferMap`](src/Barbatos.SecsGem.WaferMap/README.md) | Wafer maps, stream 12 |
| [`Material`](src/Barbatos.SecsGem.Material/README.md) | Material status and handoff, stream 3 to S3F16 and stream 4 |
| [`Recipes`](src/Barbatos.SecsGem.Recipes/README.md) | Recipe management, stream 15 |
| [`ProcessDefinitions`](src/Barbatos.SecsGem.ProcessDefinitions/README.md) | Recipe and parameter management (E139), stream 19 |
| [`DataSets`](src/Barbatos.SecsGem.DataSets/README.md) | What is too large for one message, and tables, stream 13 |
| [`ItemTransfer`](src/Barbatos.SecsGem.ItemTransfer/README.md) | Files between host and machine, stream 21 |
| [`Subsystems`](src/Barbatos.SecsGem.Subsystems/README.md) | Carrier and wafer ID readers (E99), stream 18 |
| [`ControlPrograms`](src/Barbatos.SecsGem.ControlPrograms/README.md) | Boot and executive programs, stream 8 |

## Coverage, and what is not here

The message set is checked against
[`Barbatos.SecsGem.Catalog`](src/Barbatos.SecsGem.Catalog/README.md), which is compiled from four
public sources. Two of them print 501 of the 514 bodies the same way. **It is not SEMI E5, and nobody
has read this library against the text of the standards.** Have a copy of them before certifying
anything or delivering to a fab.

What each package keeps to, and what it leaves open:

| Packages | Against the catalogue |
| --- | --- |
| `Core`, `Hsms`, `Serialization.*`, `Mapper` | Not affected: they carry any message. |
| `Gem` | The messages GEM requires are right. Exceptions (stream 5) are corrected. Reading back what a host configured (S2F51 to F64) is served. So are the event reports (stream 6), data reports one at a time and traces of them (stream 17), formatted process programs with their check (S7F17 to F34), and which program is for which material (S7F7 to F16, S7F35), with a machine able to ask its host the same. Large programs as data sets (S7F37 to F44) are in `DataSets`. |
| `WaferMap` | Every message of stream 12 fits its row, and every code table is the item's own. |
| `Material` | Every message of stream 3 to F16 and of stream 4 fits its row, and every code table is the item's own. One entry of S4F27 has no name in any source. |
| `Substrates`, `MaterialFlow` | E90 has no messages. Its attributes, their formats and their codes are what two manuals print. |
| `PerformanceTracking`, `Productivity`, `PerformanceFlow` | The state machines do not depend on message numbers; what they put on stream 14 fits its rows. E116's names and codes are the ones two equipment vendors print, and the numbers of its transitions are this library's within what those say. |
| `ProcessJobs`, `ControlJobs` | Every message of stream 16 they send fits its row. S16F13 and F14, duplicating a job, are not served: no source says what is in them. A job's attributes on stream 14, the transitions of a process job and of a control job and the one parameter of S16F27 are what two manuals print. |
| `Carriers` | Every message of stream 3 it sends fits its row. Port groups (S3F21 to F24) are not served: no source says what their actions do. A carrier's attributes on stream 14 are what two manuals print. |
| `Objects` | Every message of stream 14, S1F19 and S2F49 fits its row, and every code table is the item's own. `OBJCMD` has only one source. |
| `ControlPrograms` | All four messages of stream 8 fit their rows. What an end with no program answers is in no source; an empty item is this library's reading. |
| `Subsystems` | All sixteen messages of stream 18 fit their rows. What the fields hold is from one maker's reader manual: `STATUS` is a list with no names, and nothing says what a `CONDITION` means. |
| `ItemTransfer` | All twenty messages of stream 21 fit their rows. S21F19 and F20 are in one source, and so are the two numbers that end an item sent in parts. |
| `DataSets` | All sixteen messages of stream 13, and S7F37 to F44, fit their rows. What a checkpoint counts and what a formatted process program looks like as a data set are in no source. |
| `Recipes` | S15F1 to F36, S15F49 to F54 and S6F25 fit their rows. S15F18 is in one source. S15F37 to F48, a namespace kept in several places, are not served, and nothing public says how a recipe identifier is formed. |
| `ProcessDefinitions` | All twenty messages of stream 19 fit their rows. S19F13 is printed in two forms: one is sent and both are read. What is inside a container, and what `SENDRESULT` means, are in no source. |

No package has stream 20, SEMI E170's. Its messages and codes are printed in two places, and what an
operation, an operator session or a recipe space is, in none: a package would have to invent what it
does. Its messages are in the catalogue, and any message can be sent and answered through
`HsmsConnection`.

## Documentation

| Where | What |
| --- | --- |
| Each package's `README.md` | How the package works and why, with examples |
| [`API-REFERENCE.md`](API-REFERENCE.md) | Every public member, by package |
| [`samples/`](samples) | A machine, a host that drives it, and a converter of files |
| [`.claude/skills/`](.claude/skills/README.md) | How to use the packages, written for AI coding agents and short enough for people. Copy the `barbatos-secsgem-*` folders into your repository |
| [`CHANGELOG.md`](CHANGELOG.md) | What each version brings |
| [`CONTRIBUTING.md`](CONTRIBUTING.md) | Working on this repository |

Three programs to run. The first has a host and a machine in one process, with no port:

```
dotnet run --project samples/Barbatos.SecsGem.Samples.Host
```

```
dotnet run --project samples/Barbatos.SecsGem.Samples.Equipment
dotnet run --project samples/Barbatos.SecsGem.Samples.Host -- --tcp
```

```
dotnet run --project samples/Barbatos.SecsGem.Samples.Transcode
```

## Build

```
dotnet build Barbatos.SecsGem.slnx
dotnet test  Barbatos.SecsGem.slnx
```

That needs the .NET 10 SDK, and the .NET 8 and 9 runtimes for the tests. The applications under `apps/`
are built with the packages. Do not pass `-f` to the solution:
it forces that framework onto the `netstandard2.0` analyzer too, and fails with `NETSDK1005`. Pass it to one
project:

```
dotnet test tests/Barbatos.SecsGem.Core.UnitTests -f net10.0
```

The benchmarks are described in [`benchmarks/README.md`](benchmarks/README.md).

## Support and licence

Questions and defects: [GitHub issues](https://github.com/Barbatos-Labs/Barbatos.SecsGem/issues). Do not put a
fab's messages, addresses or recipes in a public issue.

[MIT](LICENSE.md). The sources of the catalogue are in [`ThirdPartyNotices.txt`](ThirdPartyNotices.txt). SEMI
standards are published by SEMI and are not part of this repository.
