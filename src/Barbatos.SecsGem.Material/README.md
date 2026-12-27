# Barbatos.SecsGem.Material

What a machine and a host say about material - SECS-II **stream 3** up to S3F16, and **stream 4** -
for **.NET 8, 9 and 10**, at both ends.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern,
> allocation-conscious SECS-II / HSMS-SS / GEM stack for .NET 8, 9 and 10.

> **Check this against your host or machine before you use it.** The messages are those of the
> [catalogue](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Catalog/README.md), which is not SEMI E5: two public sources print
> every body this package sends, except S4F27 and S4F33, which have one. **One entry of S4F27 has a
> place and no name in either**; see [below](#between-two-machines). Five of the code tables have one
> source as well: `MIDAC`, `RSACK`, `RRACK`, `HOCANCELACK` and `HOHALTACK`.

## Install

```
dotnet add package Barbatos.SecsGem.Material
```

Depends on `Barbatos.SecsGem.Hsms`, and on `Barbatos.SecsGem.Objects` for `ServiceError`, the code and
text that stream 4 says a refusal with. **Not on GEM**. Carriers - S3F17 and up - are SEMI E87, and in
[`Barbatos.SecsGem.Carriers`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Carriers/README.md).

Four things are in here, and a machine may have any of them without the others:

| | Messages | Registered with |
| --- | --- | --- |
| material status | S3F1 - S3F16 | `AddMaterialEquipment`, `AddMaterialHost` |
| a handshake at a port | S4F1 - S4F18 | `AddMaterialHandoff`, at both ends |
| transfer jobs from a host | S4F19 - S4F26 | `AddMaterialTransferJobs`, `AddMaterialTransferJobHost` |
| two machines, during a transfer | S4F27 - S4F41 | `AddMaterialTransferPartner`, at both ends |

## Material status

Both ends ask here, and both answer.

| Out | In | Sent by | What | Method |
| --- | --- | --- | --- | --- |
| S3F1 | S3F2 | host | what is held, and where | `MaterialHost.RequestStatusAsync` |
| S3F3 | S3F4 | host | how long it still needs | `MaterialHost.RequestTimeToCompletionAsync` |
| S3F5 | S3F6 | machine | material turned up | `MaterialEquipment.ReportFoundAsync` |
| S3F7 | S3F8 | machine | material went missing | `MaterialEquipment.ReportLostAsync` |
| S3F9 | S3F10 | machine | two names are one piece of material | `MaterialEquipment.EquateAsync` |
| S3F11 | S3F12 | machine | what is the material at this port called? | `MaterialEquipment.RequestMaterialIdAsync` |
| S3F13 | S3F14 | host | it is called this | `MaterialHost.SendMaterialIdAsync` |
| S3F15 | S3F16 | host | may a long message be sent? | `MaterialHost.InquireMultiBlockAsync` |

### At the machine

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddMaterialEquipment()                                      // or AddMaterialEquipment<MySource>()
    .RunAsHostedService();
```

What a host asks comes out of an `IMaterialSource`. `MaterialInMemorySource` is one, for a machine
whose places are few and are sensed again when it starts:

```csharp
var source = (MaterialInMemorySource)provider.GetRequiredService<IMaterialSource>();

source.AddPort(portId: 1, location: 4);                          // the port a host calls 1 is place 4
source.Load(location: 4, materialId: "", quantity: 25);          // something came, and nobody said what

var answer = await equipment.RequestMaterialIdAsync(portId: 1);  // S3F11
```

A host answers with the name, with a no, or with `WillBeSent`: it has to look it up, and sends S3F13
when it knows. That goes to `IMaterialSource.AcceptMaterialIdAsync`, which here names what is at the
port. An **empty name is an answer**, and says that the material has none.

### At the host

```csharp
var status = await host.RequestStatusAsync();                    // S3F1

foreach (var piece in status.Material)
{
    Console.WriteLine($"{piece.Location}: {piece.Quantity} {status.Format} {piece.MaterialId}");
}

host.MaterialLost += (_, e) => mes.Investigate(e.Material);      // answered with a yes unless you say otherwise

host.AnswerMaterialIdRequest = port => new MaterialIdAnswer      // refused until this is set
{
    Acknowledgement = MaterialIdRequestAcknowledgement.WillBeSent,
};
```

### What the numbers are

- **A quantity counts whatever `MF` says**: wafers, cassettes, lots, or one of eleven others, for the
  whole message at once. `MF` may also be text, for units the table does not have, and that is
  `Units`.
- **A quantity and a place are one byte.** 255 is the most a machine can say of either.
- **`TTC` has no unit.** One source guesses at seconds and says that it is a guess, so
  `TimeToCompletion` is a number.

## The handshake at a port

A sender offers material and a receiver takes it, or a receiver asks for it. Either of them may be the
host, or neither. So `MaterialHandoff` is one type and goes at both ends.

| | What | |
| --- | --- | --- |
| S4F1 | here is material | `OfferAsync`, answered |
| S4F3 | it is on its way | `ReportAsync` |
| S4F5 | the handshake is over | `ReportAsync` |
| S4F7 | the offer is taken back | `ReportAsync` |
| S4F9 | it is stuck at the sending end | `ReportAsync` |
| S4F11 | it is stuck at the receiving end | `ReportAsync` |
| S4F13 | it did not arrive in time | `ReportAsync` |
| S4F15 | it is here | `ReportAsync` |
| S4F17 | send me material | `RequestMaterialAsync`, answered |

```csharp
handoff.AnswerOffer = (port, material) => arm.IsClear(port)
    ? MaterialSendAcknowledgement.Accepted
    : MaterialSendAcknowledgement.PortOccupied;

handoff.HandoffReported += (_, e) => log.Record(e.Step, e.PortId, e.MaterialId);
```

- **Both answers are a no until you set them.** An end that agrees to material nobody has made room for
  is an end that has it dropped on it.
- **Seven steps have no reply.** What says that one was heard is the step that follows it.
- **The order is yours to watch.** The messages are E5's and no state machine comes with them, so a step
  that comes too early is raised like any other.

## Transfer jobs

A host gives each machine its side of a movement, commands it, and hears when it starts and when it is
over.

```csharp
var created = await jobs.CreateAsync(new MaterialTransferJobRequest          // S4F19
{
    JobName = "JOB-7",
    Transfers =
    [
        new MaterialTransfer
        {
            Link = 41,                                           // the same number in the vehicle's job
            Port = 1,
            ObjectName = "CAR-001",
            Role = MaterialTransferRole.Primary,
            PartnerName = "AGV-3",
            PartnerPort = 2,
            Direction = MaterialTransferDirection.Send,
            Type = MaterialTransferType.Passive,
        },
    ],
});

await jobs.SendCommandAsync(created.JobId!.Value, MaterialTransferCommands.StartHandoff);   // S4F21
```

The machine names the job in its answer, with **one byte**, and every later message has that and not the
name the host gave. It names each movement too. An answer that accepts a job and leaves either out
throws at the host: there is a job, and the host could not speak of it.

At the machine, `AnswerCreate` and `AnswerCommand` decide. **Both refuse until they are set**, because
what a transfer job does is the machine's: there is no scheduler here. `AlertAsync` tells the host that a
job has started or is complete, and whether it went well.

`TRACK`, the acknowledgement here, is a **BOOLEAN**: true is yes. So is `HOACK`, further down. In the
other acknowledgements of these two streams nought is a yes, so a number in the place of either is not
read.

## Between two machines

The host has given both machines a job with the same `TRLINK`. What they then say to each other is
`MaterialTransferPartner`, one type for either of them:

| | What | |
| --- | --- | --- |
| S4F27 | I am ready for this | `ReportReadyAsync`, `PartnerReady` |
| S4F29 | do this | `SendCommandAsync` |
| S4F31 | done, or not | `ReportCommandCompleteAsync` |
| S4F33 | this is how it ended | `ReportVerifiedAsync` |
| S4F35, S4F37 | I am not ready after all, and the answer | `RequestCancelAsync`, `AnswerCancelAsync` |
| S4F39, S4F41 | stop everything, and the answer | `RequestHaltAsync`, `AnswerHaltAsync` |

None of them has a reply, so all are posted, and all but the first arrive as `NoticeReceived` with a
`Notice` that says which. An answer is a message of its own, and it is yours to send:

```csharp
partner.NoticeReceived += async (_, e) =>
{
    if (e.Notice is MaterialTransferNotice.CancelRequest)
    {
        await partner.AnswerCancelAsync(e.Link, arm.IsMoving
            ? MaterialTransferCancelAcknowledgement.AlreadyStarted
            : MaterialTransferCancelAcknowledgement.Accepted);
    }
};
```

**The eleventh entry of S4F27.** The list that describes the movement has eleven entries, and both public
sources name ten of them. This package sends an empty text in the eleventh, and `ReportReadyAsync` takes
an item to put there instead: if the other machine wants something, its manual says what. When a message
arrives the eleventh is not looked at, and one with ten is read as well.

**S4F39 is a message and not a safety device.** What must stop a machine that would hurt somebody is
wired.

## What cannot be read

- A **listing** - S3F2, S3F4 - in which a place or a name cannot be read throws. One entry fewer would be
  a machine that holds less than it does. A quantity or a time that cannot be read is `null`.
- A **report** that cannot be read is refused with `ACKC3`, logged, and raises nothing. Where there is
  no reply, or none that can refuse, it is logged.
- A **transfer** is read whole or not at all, and one whose role or direction is a number that has no
  meaning is not read. A job with such an entry is refused with a syntax error.
- A **code** past the end of its table is that enum's `Other`. A reply without a code throws, and is
  never a yes.

The members are in [`API-REFERENCE.md`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Material/API-REFERENCE.md).

## Status

The public API may still change while the version is 0.x. What each version brings is in the
[changelog](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/CHANGELOG.md).
