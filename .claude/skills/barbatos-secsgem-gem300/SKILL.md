---
name: barbatos-secsgem-gem300
description: Add the 300 mm standards to equipment or host software with Barbatos.SecsGem - E87 carriers and load ports, E90 wafer tracking, E40 process jobs, E94 control jobs, the bridges between them, E116 performance tracking and E10/E79 productivity. Use this whenever a .NET SECS/GEM project deals with carriers, FOUPs, load ports, slot maps, substrates, process jobs, control jobs, EPT or OEE, or references Barbatos.SecsGem.Carriers, Substrates, ProcessJobs, ControlJobs, MaterialFlow, PerformanceTracking, Productivity or PerformanceFlow.
---

# GEM 300

Each standard is a manager that holds its objects and refuses what its state machine does not allow. The
application tells the manager what the hardware did, the host sends its messages, and the manager keeps both
to the rules. Read `barbatos-secsgem-equipment` first.

| Standard | Package | Manager | Host side |
|---|---|---|---|
| E87 carriers, load ports | `Carriers` | `CarrierManager` | `CarrierHost` |
| E90 wafers, locations | `Substrates` | `SubstrateTracker` | stream 14 |
| E40 process jobs | `ProcessJobs` | `ProcessJobManager` | `ProcessJobHost` |
| E94 control jobs | `ControlJobs` | `ControlJobManager` | `ControlJobHost` |
| the joins between those four | `MaterialFlow` | the bridges | - |
| E116 module performance | `PerformanceTracking` | `PerformanceTracker` | stream 14 |
| E10, E79 | `Productivity`; joined to E116 by `PerformanceFlow` | | - |

None of the first four depends on another. A machine without carriers can use process jobs alone.

## Wiring a machine that has all of the material standards

```csharp
builder.Services
    .AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddGemEquipment(model => model
        .AddDataVariable(30_014, "CarrierID")
        .AddEvent(3_001, "CarrierArrived", [30_014]))
    .AddCarrierEquipment(manager => { manager.AddPort(1); manager.AddPort(2); })
    .AddSubstrateTracking(tracker => tracker.AddLocation("CHUCK"))
    .AddProcessJobEquipment()
    .AddControlJobs()
    .AddCarrierSubstrateBridge()       // an agreed slot map becomes wafers
    .AddProcessJobSubstrateBridge()    // a job's ending reaches its wafers
    .AddControlJobCarrierBridge()      // a control job waits for its carriers
    .AddControlJobProcessBridge()      // a control job runs its process jobs
    .AddControlJobSubstrateBridge()    // wafers go where the host's job sends them
    .RunAsHostedService();
```

**A bridge works from the moment it is resolved.** Ask the container for each when the machine starts:

```csharp
_ = provider.GetRequiredService<CarrierSubstrateBridge>();
_ = provider.GetRequiredService<ProcessJobSubstrateBridge>();
_ = provider.GetRequiredService<ControlJobCarrierBridge>();
_ = provider.GetRequiredService<ControlJobProcessBridge>();
_ = provider.GetRequiredService<ControlJobSubstrateBridge>();
```

## A carrier arrives

**A port begins out of service**, and nothing can be bound to it or placed on it. The machine says when it is
in service, and that it is ready, which only the hardware knows. `Restore` does not bring the second back
either:

```csharp
carriers.SetServiceStatus(1, inService: true);
carriers.SetTransferState(1, PortTransferState.ReadyToLoad);
```

```csharp
carriers.PlaceCarrier(1);                         // the load port has it
carriers.ReadCarrierId(1, "CAR-001");             // null when the reader failed
var read = carriers.ReadSlotMap("CAR-001", slotMap);

if (!read.IsAccepted)
{
    logger.LogWarning("Slot map: {Reason}", read);
}
```

Whether the host has to agree depends on what it said before with a bind. Look at the carrier's two
verification states and act on them, never on the order of your own calls:

```csharp
var carrier = carriers.FindCarrier("CAR-001")!;

if (carrier.SlotMapStatus is CarrierSlotMapStatus.SlotMapVerificationOk)
{
    // The wafers may be taken. With the bridge they are in the tracker by now.
}
```

**Every method returns a result; look at it.** A refusal says which state refused. It means that the program
and the hardware disagree about where the machine is, so do not force the state.

## Running a job

```csharp
var next = lotJobs.BeginNext("CJ-1");             // the process job is SettingUp now, or Refused says why

foreach (var job in next.ProcessJobs)
{
    // Load the recipe and the wafers, then:
    processJobs.SetupComplete(job);
    // ... and when the last wafer is done:
    processJobs.MaterialProcessed(job);
}
```

A stop, a pause or an abort from the host puts a job in `Stopping`, `Pausing` or `Aborting`. **The machine
says when it is there**, with `StopComplete`, `PauseComplete` or `AbortComplete`; without that call the job
stays in the state between, and so does the control job.

## Telling the host

The managers raise .NET events and send no collection events: which `CEID` stands for what is the
machine's. Join them where the events are raised, off the manager's lock:

```csharp
var arrivals = Channel.CreateUnbounded<string>();

carriers.CarrierCreated += (_, e) => arrivals.Writer.TryWrite(e.Carrier.CarrierId);

await foreach (var carrierId in arrivals.Reader.ReadAllAsync(cancellationToken))
{
    await equipment.TriggerEventAsync(
        3_001,
        new Dictionary<uint, Func<SecsItem>> { [30_014] = () => SecsItem.A(carrierId) },
        cancellationToken);
}
```

- **Do not call another manager, wait or do I/O inside a manager's event.** It is raised inside the
  manager's lock. Queue what it is about, as above.
- Give the event its values. Read later, they can be the next carrier's.
- `CarrierVariables` and `ControlJobVariables` make the status variables E87 and E94 name.

## Over a restart

`Capture()` gives a plain object to store and `Restore()` takes it back when the machine starts, before the
link runs. Restore returns a report: what is in `Adjusted` did not come back as it was, because the machine
has to look at its hardware again. Show that to the operator.

## Before a delivery

State numbers, attribute names and error codes come from equipment makers' manuals. What is this library's
own reading - the numbers of E116's transitions, those of E90's 15 to 20 - is named in the packages' READMEs.
Check those against the standards.
