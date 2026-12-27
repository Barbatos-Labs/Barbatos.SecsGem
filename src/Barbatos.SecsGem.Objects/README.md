# Barbatos.SecsGem.Objects

Object services - **SEMI E39** - for **.NET 8, 9 and 10**: what objects a machine has, what they
are, and what can be done with them.

- **All of stream 14**, S14F1 to S14F28: read and set attributes, list the types and what they have,
  create, delete, attach, act, and ask for a service that has no message of its own.
- **S1F19**, stream 1's one row of E39, which reads attributes as a table with no names in it.
- **S2F49**, a remote command with an `OBJSPEC` in front, because a cluster tool has four chambers
  and S2F41 has nowhere to say which one.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern, allocation-conscious SECS-II / HSMS-SS / GEM stack
> for .NET 8, 9 and 10.

## Install

```
dotnet add package Barbatos.SecsGem.Objects
```

Depends on `Barbatos.SecsGem.Hsms` and not on `Barbatos.SecsGem.Gem`.

## The objects are yours

Stream 14 is a protocol over objects that it does not define. Those belong to other standards - E87
has a carrier, E90 a substrate, E94 a control job - and to the machine. So this package carries the
messages, and the objects come in through one interface, `IObjectProvider`.

The packages for the material standards each bring a provider:
[`Carriers`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Carriers/README.md),
[`Substrates`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Substrates/README.md),
[`ControlJobs`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.ControlJobs/README.md),
[`ProcessJobs`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.ProcessJobs/README.md) and
[`PerformanceTracking`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.PerformanceTracking/README.md). Objects of your own are
just as good: a chamber with a pressure and a setpoint is what the stream is for.

## One class, because the stream has no sides

Every message of stream 14 travels both ways. A host reads a carrier from a machine, and a machine
may read an object from a host. So there is `ObjectServices`, which asks and answers, and an end
that only asks is one without a provider.

```csharp
// An end that has objects.
services.AddSecsGem(builder.Configuration).UseTcp().AddObjectProvider<MyObjects>();

// An end that only asks. It declares S14F21 and nothing else, so it answers the rest with S9F5.
services.AddSecsGem(builder.Configuration).UseTcp().AddObjectServices();
```

## Every reply says how it ended

Each reply of stream 14 has an `OBJACK` and a list of errors, and the methods return both as an
`ObjectStatus`. **Read it.** A request for three objects of which one does not exist brings the
other two and an error, which is neither a success nor nothing:

```csharp
var status = await objects.GetAttributesAsync(...);

if (!status.IsSuccessful)
{
    Console.WriteLine(status);     // Error: 3 there is no Carrier called FOUP9
}
```

`ServiceErrorCodes` names the codes. A reply that cannot be read throws `SecsException`, and is
never taken for a success.

## Asking

```csharp
var objects = provider.GetRequiredService<ObjectServices>();

var types = await objects.GetObjectTypesAsync();                       // S14F5
var names = await objects.GetAttributeNamesAsync();                    // S14F7, for every type at once

foreach (var type in types.Names)
{
    var ids = await objects.GetObjectIdsAsync(type);                   // S14F1

    Console.WriteLine($"{type}: {string.Join(", ", ids.Names)}");
    Console.WriteLine($"  each has {string.Join(", ", names[type])}");
}
```

There is no message for "which objects are there". A get that names no object asks about all of
them, so `GetObjectIdsAsync` is one that asks for nothing but `ObjID`.

**An empty list is every one**, in each list of a request: no object named is every object, no
attribute named is every attribute. That is so when setting too, so be careful with a list that a
program filled.

```csharp
string? where = null;

var status = await objects.GetAttributesAsync(                         // S14F1
    "Carrier",
    "CAR-001",
    ["LocationID", "Capacity"],
    values =>
    {
        // Copy here. A value is a view into the reply, and the reply is gone when this returns.
        where = values.Find("LocationID")?.GetString();
    });
```

### Only the objects that meet a condition

```csharp
var roomy = await objects.GetObjectIdsAsync(                           // S14F1
    "Carrier",
    [
        new ObjectQualifier
        {
            Name = "Capacity",
            Value = SecsItem.U1(13),
            Relation = ObjectAttributeRelation.ValueIsLess,
        },
    ]);
```

**The relation is said of the value you send, not of the attribute.** The code for "less" means that
the value is less than the attribute, so this asks for carriers whose capacity is *more* than 13.
The names here say it that way round so that a line of code can be read aloud.

Numbers are compared as numbers whatever their formats, text by its characters, and anything else is
equal or is not. Two values that cannot be compared that way - a capacity and a word - are an error,
because "no object matched" would read as an answer. Several conditions must all be met.

## Setting

```csharp
var status = await objects.SetAttributesAsync(                         // S14F3
    new ObjectAttributeWrite
    {
        ObjectType = "Chamber",
        ObjectIds = ["CH-1", "CH-2"],
        Attributes = [new ObjectAttribute { Name = "Setpoint", Value = SecsItem.F8(450d) }],
    },
    now => Console.WriteLine($"{now.Count} objects, as they are now"));
```

The reply says what the attributes are *now*, set or not, so there is nothing to read again. One
object is set completely or not at all; of several, some may be set and others not, and the errors
say which.

## Creating and deleting

```csharp
var created = await objects.CreateAsync(                               // S14F9
    "ControlJob",
    [
        new ObjectAttribute { Name = "ObjID", Value = SecsItem.A("CJ-1") },
        new ObjectAttribute { Name = "CarrierInputSpec", Value = SecsItem.L(SecsItem.A("CAR-001")) },
    ]);

if (created.Status.IsSuccessful)
{
    await objects.DeleteAsync(created.ObjectSpecification);            // S14F11
}
```

The other end says what the object is called. An `ObjID` among the attributes asks for a name, and
without one the machine makes one up. An object nobody may make by asking - a load port is hardware
- is refused with a code that says so.

A delete may say what the object is, and then it goes only if that is so:

```csharp
await objects.DeleteAsync(
    ObjectName.Format(new ObjectName("ControlJob", "CJ-1")),
    [new ObjectAttribute { Name = "State", Value = SecsItem.U1(0) }]);   // while it is still queued
```

An attribute that its type does not have is `UnknownAttributeName`, and a value that is not the
object's `ParametersImproperlySpecified`; either way nothing was deleted. A number is compared as a
number, whatever its format. This end does so before it asks its provider. Another machine may not: one
of two manuals prints the attributes as a condition, and the other says that its machine ignores them,
though it refuses a name it does not know.

## Naming an object

A get names a type and an identifier in two fields. The messages about one object have an `OBJSPEC`
instead, which is a path: `ControlJob:CJ-1>`, or `Equipment:ETCH01>ControlJob:CJ-1>` for an object
inside another one. `ObjectName` writes and reads it:

```csharp
var specification = ObjectName.Format(new ObjectName("ControlJob", "CJ-1"));
```

An answering end also takes `CJ-1` alone, where only one type has an object of that name. Where two
have one, it says that it cannot tell them apart.

## Attaching and acting

For a supervisor that has to hold an object while it works on it: attach and receive a token
(S14F13), act with the token (S14F15), or have an object act on another (S14F17).

```csharp
var attached = await objects.AttachAsync("Module:PM1>");

await objects.ActOnAttachedAsync("Module:PM1>", ObjectCommand.SetAttributes, attached.Token!.Value,
    [new ObjectAttribute { Name = "Setpoint", Value = SecsItem.F8(450d) }]);
```

There are four commands and no way to say "start": **stream 14 does not drive a control job**. That
is S16F27, in [`ControlJobs`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.ControlJobs/README.md), and S16F5 for a process
job. Only one source gives the four codes, and the catalogue marks the table as not confirmed.

## A service with no message of its own

```csharp
objects.ServiceCompleted += (_, done) => Console.WriteLine($"{done.Completion.OperationId} has ended");

var reply = await objects.RequestServiceAsync(new ObjectServiceRequest  // S14F19
{
    ObjectSpecification = "Module:PM1>",
    Service = "Clean",
    Parameters = [ObjectParameter.Of("Cycles", 3)],
    OperationId = 17,
});
```

A service that takes long answers `CompletionLater` and a `LinkId`. When it is over, the end that
did it calls `CompleteServiceAsync` (S14F21), and the end that asked gets `ServiceCompleted` with
the same numbers. The completion may arrive before the answer has been handled, so go by the
`OperationId` you chose. S14F25 and S14F27 list the services of a type and what each one takes.

S14F23 asks whether there is room for a long message. HSMS has no blocks and needs no such question;
the message is here for a machine that insists, and is granted unless you set
`AnswerMultiBlockInquiry`.

## Stream 1's one row

S1F19 reads attributes as well, and its reply has values and no names: a row for each object and in
it a value for each attribute, in the order they were asked for.

```csharp
var errors = await objects.GetAttributeDataAsync(
    "Carrier",
    ["CAR-001", "CAR-002"],
    ["Capacity", "Usage"],
    rows => Console.WriteLine(rows[1][0].FirstValueOrDefault<byte>()));   // CAR-002, Capacity
```

Place is all that says what a value is, so nothing is ever left out: an object that does not exist
has an empty row. A reply with another number of rows or values than were asked for throws. S14F1
says its names, and is the better choice where the machine has both.

## Answering

Four members have to be written, and each is a small question:

```csharp
public sealed class MyObjects : IObjectProvider
{
    public ValueTask<IReadOnlyList<string>> GetObjectTypesAsync(CancellationToken token)
        => ValueTask.FromResult<IReadOnlyList<string>>(["Chamber"]);

    public ValueTask<IReadOnlyList<string>> GetAttributeNamesAsync(string objectType, CancellationToken token)
        => ValueTask.FromResult<IReadOnlyList<string>>(["Pressure", "Setpoint"]);

    public ValueTask<IReadOnlyList<string>> GetInstancesAsync(string objectType, CancellationToken token)
        => ValueTask.FromResult<IReadOnlyList<string>>([.. _chambers.Keys]);

    public ValueTask<IReadOnlyList<ObjectAttribute>?> ReadAsync(
        ObjectName name, IReadOnlyList<string> attributes, CancellationToken token)
    {
        if (!_chambers.TryGetValue(name.ObjectId, out var chamber))
        {
            return ValueTask.FromResult<IReadOnlyList<ObjectAttribute>?>(null);   // no such object
        }

        List<ObjectAttribute> read = [];

        foreach (var attribute in attributes)
        {
            // A new item each time: the reply owns it and disposes it.
            read.Add(new ObjectAttribute { Name = attribute, Value = SecsItem.F8(chamber.Read(attribute)) });
        }

        return ValueTask.FromResult<IReadOnlyList<ObjectAttribute>?>(read);
    }
}
```

**`ObjectServices` does the rest**, the same for every provider: what an empty list means, which
objects meet a condition, what an `OBJSPEC` points to, an error for each name that means nothing,
and the two attributes every object has, `ObjType` and `ObjID`. A provider neither lists those two
nor reads them, and a host cannot set them.

The other members refuse until you override them. `WriteAsync` refuses each attribute as read-only,
`CreateAsync` and `DeleteAsync` say that such an object is not made or removed by asking, and so on
for attaching, acting and services. `FindOwnerAsync` is for a machine whose modules have objects of
their own. A service that makes the object it is about says so in `CreatesWithServiceAsync`, and is then
asked for one that is not there.

**Whether a host may do something now is yours to check.** This package does not depend on GEM and
cannot see whether the equipment is on-line remote.

`AddObjectProvider()` with no type uses `ObjectInMemoryProvider`, which is enough for a simulator. A
host can set only an attribute the object already has, unless `AllowNewAttributes` is on, and create
an object only of a type that is declared.

**Providers compose.** A machine that does E87, E90 and E94 makes three registrations, each of which
brings a provider, and `ObjectServices` gets them all behind a `CompositeObjectProvider`. Ask
`ObjectServices.Provider` for it: a container asked for an `IObjectProvider` gives the last one
only.

## Who owns a value

An attribute is whatever its object says it is, structures included, so a value is a whole
`SecsItem`:

- **One you give this library is disposed with the message it travels in.** That goes for a value a
  provider returns and for one passed to a method here, so make a new item each time.
- **One this library gives you is a view** into the message it arrived in, and is gone when the call
  returns. Copy what you keep.

## S2F49: telling one chamber

S2F49 is S2F41 with an `OBJSPEC` in front, from a host to an equipment, so it has two ends.

```csharp
// A host.
services.AddSecsGem(builder.Configuration).UseTcp().AddEnhancedServices();

var result = await enhanced.CommandAsync("PM1", "PP-SELECT", [ObjectParameter.Of("PPID", "RECIPE-7")]);

// HCACK 4 is a success: read IsAccepted rather than comparing with nought.
Console.WriteLine(result.IsAccepted ? "on its way" : $"refused: {result.Acknowledgement}");
```

```csharp
// An equipment.
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddEnhancedServiceProvider<MyChambers>()
    .RunAsHostedService();
```

`IEnhancedServiceProvider` has one method, which refuses every command until you override it. The
control state is yours to check there as well.

**A parameter's value is any item.** `CEPVAL` may be a list of values, or a list of names with
values of their own. `ObjectParameter.Text` reads one value as text, and is `null` for a list. The
answer has the same shape: an `EnhancedParameterResult` has `Parts` where the value was a list.

**A request is performed as it was sent or not at all.** A body that cannot be read is refused with
`HCACK` 3, and the host keeps every entry of the list that comes back. A reserved code reads as
`Other` or `Error`, never as a yes.

**`CEPACK` is not `CPACK`.** S2F42 answers with a binary of three codes and no zero. S2F50 answers
with a number of five, where 0 is a parameter with nothing wrong.

## Where the shapes come from

All of it is held against [`Barbatos.SecsGem.Catalog`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Catalog/README.md): a
test sends every message in both directions, with every field filled, and compares what was written
with the catalogue's rows. Every row of stream 14, S1F19 and S2F49 is confirmed by a second source.

The catalogue is not SEMI's text. Check against E39 before a delivery that has to conform to it.

## What is not here

- A provider that outlives the process. `ObjectInMemoryProvider` and `EnhancedInMemoryProvider` are
  in memory, as they say.

## Documentation

- Concepts and worked examples: this file.
- Member-by-member reference: [`API-REFERENCE.md`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Objects/API-REFERENCE.md).
- Repository overview: [Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

## Status

The public API may still change while the version is 0.x. What each version brings is in the
[changelog](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/CHANGELOG.md).
