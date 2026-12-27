# Barbatos.SecsGem.Subsystems

Subsystem control and data - SECS-II **stream 18**, all sixteen messages of it - for **.NET 8, 9 and
10**: reading and writing carrier identifiers and tag data, the attributes of a reader, its
commands, and the condition of a wafer's 2D code.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern,
> allocation-conscious SECS-II / HSMS-SS / GEM stack for .NET 8, 9 and 10.

> **Check this against your reader or your host before you use it.** The messages are those of the
> [catalogue](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Catalog/README.md), which is not SEMI E5 or E99. Two or more
> public sources print every body. What the fields hold comes from the manual of one maker's reader,
> and [the last section](#what-the-messages-do-not-say) says what is in no source.

## Install

```
dotnet add package Barbatos.SecsGem.Subsystems
```

Depends on `Barbatos.SecsGem.Hsms` and **not on GEM**: a carrier ID reader does not implement SEMI
E30. No other package here answers stream 18, so this one goes beside any of them.

## Eight questions, all from one side

A **subsystem** is a device a machine has inside it or beside it. In practice it is a carrier ID
reader - SEMI E99 describes one - or a wafer ID reader. The end that asks is called the host, and is
often the machine that the reader is on.

| Out | In | What | Method of `SubsystemHost` |
| --- | --- | --- | --- |
| S18F1 | S18F2 | read attributes | `ReadAttributesAsync` |
| S18F3 | S18F4 | write attributes | `WriteAttributesAsync` |
| S18F5 | S18F6 | read data from a tag | `ReadDataAsync` |
| S18F7 | S18F8 | write data to a tag | `WriteDataAsync` |
| S18F9 | S18F10 | read an identifier | `ReadIdAsync` |
| S18F11 | S18F12 | write an identifier | `WriteIdAsync` |
| S18F13 | S18F14 | carry out a command | `CommandAsync` |
| S18F15 | S18F16 | read a 2D code and its condition | `ReadCodeConditionAsync` |

**A subsystem never speaks first.** There is no event, no alarm and no "a carrier has arrived" in
this stream, so a host asks when something else tells it that a carrier is there. Nothing here lists
the targets of a subsystem either: they are known beforehand.

## Asking

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddSubsystemHost()
    .RunAsHostedService();
```

```csharp
var reader = provider.GetRequiredService<SubsystemHost>();

var carrier = await reader.ReadIdAsync("01");

switch (carrier.Result)
{
    case SubsystemResult.Normal:
        Console.WriteLine($"{carrier.Id}, and the head is {carrier.Status.Head}");
        break;

    case SubsystemResult.TagError:
        // Nothing there, or nothing that could be read.
        break;
}
```

Every message names a **target**. On the reader whose manual was read, `00` is the reader itself and
`01` and up are its heads.

**A refusal is a result, not an exception.** `SubsystemResult` is `SSACK`, two letters on the wire:

| Code | Member | |
| --- | --- | --- |
| `NO` | `Normal` | It was done. |
| `EE` | `ExecutionError` | It was understood and could not be carried out. |
| `CE` | `CommunicationError` | It is not a request this subsystem takes: a target, attribute, segment or command it does not have. |
| `HE` | `HardwareError` | The hardware failed. |
| `TE` | `TagError` | The tag could not be read or written, or there is none. |

What throws `SecsException` is a reply that cannot be read, a code that is none of these, and a
normal answer from another target than the one that was asked.

### Attributes

```csharp
await reader.ReadAttributesAsync("01", ["HeadID", "HeadCondition"], values =>
{
    // One for each name, in that order, and only while the reply is alive.
    Console.WriteLine($"{values[0].GetString()} is {values[1].GetString()}");
});

await reader.WriteAttributesAsync("01", [SubsystemAttribute.Of("HeadDateInstalled", "20261226")]);
```

**Ask by name.** A value comes back with no name beside it. When the number of values is not the
number of names, nothing says which is whose, and the call throws. An empty list of names asks for
every attribute, and a reader leaves out of the answer what it does not support, so that answer can
only be read by somebody who knows the reader.

### Data

```csharp
var all = await reader.ReadDataAsync(new() { TargetId = "01" });                    // every segment
var one = await reader.ReadDataAsync(new() { TargetId = "01", Segment = "LOT" });   // a whole one
var part = await reader.ReadDataAsync(new() { TargetId = "01", Segment = "LOT", Length = 8 });

await reader.WriteDataAsync(new() { TargetId = "01", Segment = "LOT", Data = bytes });
```

`DATA` is a text item, and what is on a tag is not always text. It is given and taken as bytes here,
and each byte is one character on the wire, whichever it is.

### Commands

```csharp
var status = await reader.CommandAsync(SubsystemCommand.GetStatus("01"));

await reader.CommandAsync(SubsystemCommand.ChangeState("00", SubsystemCommand.Maintenance));
await reader.WriteIdAsync("01", "FOUP-0042       ");     // some readers write only in maintenance
await reader.CommandAsync(SubsystemCommand.ChangeState("00", SubsystemCommand.Operating));
```

`ChangeState`, `GetStatus`, `PerformDiagnostics` and `Reset` are the four a carrier ID reader takes.
`SSCMD` is any text, so another subsystem may have others: build a `SubsystemCommand` for those.

## Being the subsystem

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddSubsystemEquipment<MyReader>()       // : ISubsystemService
    .RunAsHostedService();
```

`ISubsystemService` has a method for each of the eight messages, and every answer can refuse. A
carrier ID reader has no 2D codes and answers that one with `CommunicationError`.

A request that cannot be read never reaches the service. It is answered `CE`, with the target it
named if that much could be read, and logged. An attribute name may arrive as a number, which the
service is given as its digits.

`SubsystemInMemoryService` is a reader made of memory, for a simulator or a test:

```csharp
var reader = new SubsystemInMemoryService().AddTarget("00").AddTarget("01");

reader.SetId("01", "FOUP-0042");
reader.SetData("01", "LOT", "LOT-7   "u8.ToArray());
reader.SetAttribute("01", "HeadCondition", "NO");

reader.AnswerCommand = command =>
{
    if (command.Name != SubsystemCommand.ChangeStateName)
    {
        return null;                          // refused with CE
    }

    reader.SetStatus("00", new SubsystemStatus("NE", "0", "MANT", ""));
    return SubsystemReply.Done();
};
```

It answers `GetStatus` itself. `SetId("01", null)` takes the tag away, and a read of it is then a
`TagError`.

## What the messages do not say

- **Which `STATUS` is which.** It is a list of texts with no names. The four properties of
  `SubsystemStatus` - `Maintenance`, `Alarm`, `Operational` and `Head` - are the order in the manual
  of one maker's reader. `Values` is always what was sent. A property is `null` when its place was
  not sent.
- **What a `CONDITION` means.** S18F16 is a list of texts and no source here explains one, so
  `SubsystemCodeCondition.Conditions` is the texts.
- **Whether S18F2 ends with a status.** Two sources print it, one of them a manual, and one does
  not. This package sends it and reads a reply with or without it.
- **Which names the attributes and segments have.** They are the reader's own; read its manual.

## Documentation

- Concepts and worked examples: this file.
- Member-by-member reference: [`API-REFERENCE.md`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Subsystems/API-REFERENCE.md).
- Repository overview: [Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

## Status

The public API may still change while the version is 0.x. What each version brings is in the
[changelog](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/CHANGELOG.md).
