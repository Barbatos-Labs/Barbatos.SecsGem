---
name: barbatos-secsgem-equipment
description: Write the equipment side of a GEM interface with Barbatos.SecsGem.Gem - status variables, data variables, equipment constants, collection events and the values they carry, alarms, remote commands, on-line and off-line, spooling, process programs, traces and terminal messages. Use this whenever a .NET program is the machine (tool, controller, simulator) in a SECS/GEM link and has to report to a host or take its commands, or when AddGemEquipment, GemEquipment or GemEquipmentModelBuilder appears in the code.
---

# The machine's side of GEM

`GemEquipment` answers the GEM messages. The application describes the machine once, in a model, and
then says what happens. Read `barbatos-secsgem-setup` first for the link.

## Describe the machine

```csharp
// Program.cs
using Barbatos.SecsGem;
using Barbatos.SecsGem.Gem;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddSingleton<Chamber>();
builder.Services
    .AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddGemEquipment((model, provider) =>
    {
        var chamber = provider.GetRequiredService<Chamber>();

        model
            .AddStatusVariable(2, "Pressure", () => SecsItem.F8(chamber.Pressure), "mbar")
            .AddStandardVariable(3, GemStandardVariable.ControlState)
            .AddDataVariable(10, "LotId")                      // its value comes with the event
            .AddConstant(new GemEquipmentConstant
            {
                Id = 100,
                Name = "PressureSetpoint",
                Units = "mbar",
                Read = () => SecsItem.F8(chamber.Setpoint),
                Write = chamber.TrySetSetpoint,                // false refuses the host's value
            })
            .AddEvent(1_001, "ProcessEnd")
            .AddAlarm(new GemAlarm { Id = 9_000, Text = "Chamber pressure outside its window" })
            .AddRemoteCommand("START", (context, _) => ValueTask.FromResult(chamber.Start(context.GetText("LOTID"))));
    })
    .AddGemSpooling()
    .RunAsHostedService();

await builder.Build().RunAsync();

public sealed class Chamber
{
    public double Pressure { get; private set; } = 1.5;

    public double Setpoint { get; private set; } = 1.5;

    public bool TrySetSetpoint(SecsItem value)
    {
        // The format first: a number of another format would be read as nonsense, not refused.
        if (value is not { Format: SecsFormat.F8, Count: 1 } || value.FirstValue<double>() is not (> 0 and < 10))
        {
            return false;
        }

        Setpoint = value.FirstValue<double>();
        return true;
    }

    public GemHostCommandAcknowledgement Start(string? lotId)
    {
        if (string.IsNullOrEmpty(lotId))
        {
            return GemHostCommandAcknowledgement.InvalidParameter;
        }

        // Begin the work here and return. The end of it is an event.
        return GemHostCommandAcknowledgement.CompletionLater;
    }
}
```

- A reader such as `() => SecsItem.F8(...)` runs for every report, so it makes a **new** item each time
  and returns quickly. The library disposes the item with its message; a cached one breaks the next report.
- Identifiers are the machine's interface. Keep them in one place and never reuse one.
- An alarm cannot have identifier 0: S5F3 means every alarm by it.
- `AddStandardVariable` and `AddStandardConstant` publish what GEM names itself (clock, control state,
  spool counts, the spool and retry settings). Do not write readers for those.
- A handler of a command answers at once: `Accepted` when it is done, `CompletionLater` when it has
  begun. Do not wait for the process in it, because handlers run one at a time.

## Say what happens

```csharp
await equipment.TriggerEventAsync(
    1_001,
    new Dictionary<uint, Func<SecsItem>> { [10] = () => SecsItem.A(lotId) },
    cancellationToken);

await equipment.SetAlarmAsync(9_000, cancellationToken);
await equipment.ClearAlarmAsync(9_000, cancellationToken);
```

**Give an event the values it is about.** Which lot, which carrier: a variable read from the machine a
moment later can already be the next one's. Status variables are read when the report is made, which is
right for them.

`TriggerEventAsync` answers `false` when nobody is to be told: the host disabled the event, the machine is
off-line, or there is no host and no spool. That is ordinary; do not retry or throw. Which variables go
out with an event is the host's decision (S2F33, S2F35, S2F37). `AddReport` only gives defaults.

## On-line, off-line and communicating

```csharp
if (equipment.IsOnlineRemote)
{
    // The host may command the machine.
}

await equipment.GoOnlineAsync(remote: false, cancellationToken);   // the operator's switch; asks the host with S1F1
equipment.GoOffline();
```

`HsmsConnection.IsSelected` means that bytes can flow, `equipment.IsCommunicating` that both ends
agreed to talk, and `equipment.ControlState` who may command. An off-line machine answers nearly
everything with function 0 and reports nothing: that is GEM, not a fault. The start state is
`Barbatos:Gem:DefaultControlState`.

## When the host is away

`AddGemSpooling()` keeps reports in memory and `AddGemFileSpooling()` in a directory
(`Barbatos:Gem:SpoolDirectory`), so that they outlive a restart. **The host has to ask for them with S6F23
after it is back, and hears nothing new until it has.** That is the usual cause of "the machine stopped
reporting after the network failed".

## More, one call each

| Call after `AddGemEquipment` | What the machine then does |
|---|---|
| `AddGemProcessPrograms()` / `AddGemFileProcessPrograms(directory)` | keeps recipes (S7F1 to F6, F17 to F20) |
| `AddGemFormattedProcessPrograms()` and its file form | formatted recipes (S7F23 to F26) |
| `AddGemTraces()` | samples variables on a period the host sets (S2F23, S6F1) |
| `AddGemLimits()` | watches a variable against the host's limits (S2F45, S2F47) |
| `AddGemTerminal()` | shows the host's messages to the operator (stream 10) |

A machine that has not registered one of these says so to the host with S9F3 or S9F5. Do not register
what it does not do.

## Keep state over a restart

The file-backed stores keep recipes and spooled reports. **Reports and links a host defined are not kept**
over a restart, nor over a lost link while `ResetLinkStateOnDisconnect` is `true`, its default: the host
defines them again when it connects. A constant that a host set is the application's to save, and
`equipment.ConstantsChanged` says when. The managers of carriers, wafers and jobs have `Capture()` and
`Restore()`: see `barbatos-secsgem-gem300`.

## Try it without a tool

Run a `GemHost` in the same solution against it: `barbatos-secsgem-host` has one. In a test,
`InMemorySecsTransport.CreatePair()` joins the two ends without a port and a `FakeTimeProvider` moves the
timers.
