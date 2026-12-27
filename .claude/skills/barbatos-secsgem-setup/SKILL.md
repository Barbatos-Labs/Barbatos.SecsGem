---
name: barbatos-secsgem-setup
description: Start a SECS/GEM application in .NET with the Barbatos.SecsGem packages - decide between equipment and host, pick the packages, configure the HSMS link (active or passive, address, device id, T3 to T8), register it with dependency injection, and dispose messages correctly. Use this whenever a project references any Barbatos.SecsGem package, or when someone wants a .NET program to talk SECS-II, HSMS or GEM with a tool, a fab host or a MES. Start here before the other barbatos-secsgem skills; it routes to them.
---

# Barbatos.SecsGem: setup

SECS-II is the message (`SecsMessage`, `SecsItem`), HSMS is the TCP link that carries it
(`HsmsConnection`), and GEM is the behaviour on top (`GemEquipment` or `GemHost`). One connection
links one host to one piece of equipment.

| Task | Skill |
|---|---|
| The program is the machine: variables, events, alarms, remote commands, spooling | `barbatos-secsgem-equipment` |
| The program is the host or MES: collect data, define reports, send commands | `barbatos-secsgem-host` |
| Build, read, log, convert or check messages; map C# objects | `barbatos-secsgem-messages` |
| Carriers, wafers, process jobs, control jobs (E87, E90, E40, E94), E116, E10 | `barbatos-secsgem-gem300` |
| It does not connect, times out, is refused, or a report never comes | `barbatos-secsgem-troubleshooting` |

## Which end is this program?

Ask first; everything else follows from it.

| | Equipment | Host |
|---|---|---|
| Registered with | `AddGemEquipment` | `AddGemHost` |
| Usual `Mode` | `Passive`: listens | `Active`: connects |
| `IpAddress` means | the local address to listen on | the machine's address |

`Mode` and GEM role are independent settings, and equipment that connects to its host exists. Follow
the interface document of the tool.

## Packages

| Package | Add it when |
|---|---|
| `Barbatos.SecsGem.Gem` | Either end speaks GEM. Brings `Hsms` and `Core` with it |
| `Barbatos.SecsGem` | A plain HSMS link without GEM: Core, Hsms and SML |
| `Barbatos.SecsGem.Serialization.Sml` | You want `message.ToSml()` in the log. Nearly always |
| `Barbatos.SecsGem.Serialization.Json` / `.Xml` / `.Ini` | Something other than a SECS tool reads the messages |
| `Barbatos.SecsGem.Mapper`, `.SourceGenerators` | C# objects instead of item trees |
| `Barbatos.SecsGem.Catalog` | Message names, body structures and code meanings; a check of a message against them |
| `Barbatos.SecsGem.WaferMap`, `.Recipes`, `.DataSets`, ... | One stream each. The repository README lists them |

They run on .NET 8, 9 and 10, on Windows and Linux.

## Registering

```csharp
// Program.cs - a machine
using Barbatos.SecsGem;
using Barbatos.SecsGem.Gem;

var builder = Host.CreateApplicationBuilder(args);

builder.Services
    .AddSecsGem(builder.Configuration)      // binds Barbatos:SecsGem and validates it at the start
    .UseTcp()
    .AddGemEquipment(model => model.AddStatusVariable(2, "Pressure", () => SecsItem.F8(1.5), "mbar"))
    .RunAsHostedService();                  // the host starts and stops the link

await builder.Build().RunAsync();
```

For a host replace the `AddGemEquipment` line with `.AddGemHost(builder.Configuration)`.
`RunAsHostedService()` goes last. Without it nothing connects until you call
`HsmsConnection.RunAsync` yourself.

## Configuring the link

```json
{
  "Barbatos": {
    "SecsGem": {
      "Mode": "Passive",
      "IpAddress": "0.0.0.0",
      "Port": 5000,
      "DeviceId": 0,
      "T3": "00:00:45",
      "T5": "00:00:10",
      "T6": "00:00:05",
      "T7": "00:00:10",
      "T8": "00:00:05",
      "LinkTestInterval": "00:01:00"
    },
    "Gem": {
      "ModelName": "ETCH-1",
      "SoftwareRevision": "1.0.0"
    }
  }
}
```

- **`IpAddress` defaults to `127.0.0.1`.** A machine left at that accepts nobody from another computer.
- **`DeviceId` has to be the same at both ends.** A message with another one is answered S9F1.
- Timers are `TimeSpan` text, not numbers of seconds. Take the values from the tool's interface document.
- `Barbatos:Gem` is the machine's: its `ModelName` and `SoftwareRevision` are at most 20 characters.
- The options are checked when the application starts. An `OptionsValidationException` there names the
  setting: change the setting and leave the validation on.

## Two rules that prevent most bugs

**Dispose what you are given.** A message returned by `SendAsync`, or by a `GemHost` method that
returns a `SecsMessage`, is yours: `using var reply = ...`. Large arrays live in pooled memory.

**Copy a value out before its message is gone.** An item in an event's arguments or in a handler belongs
to the message that arrived, and is released when the handler returns. Take the `double`, the `string`
or `GetSpan<T>().ToArray()`; never keep the `SecsItem`. A large item that was kept throws
`ObjectDisposedException`, and a small one appears to work, so tests with small values do not show the
mistake. `PooledPayloadThreshold = 1` in the options of a test run does.

## What this library does not promise

It is built on public sources and not on the text of the SEMI standards. The README's section
"Coverage, and what is not here" says what is firm. Compare with the standard and the tool's interface
document before a certification or a delivery, and say so to the user when that is what they are doing.
