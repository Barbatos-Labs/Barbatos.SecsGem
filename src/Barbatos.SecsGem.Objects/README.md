# Barbatos.SecsGem.Objects

Object services - **SEMI E39**, across both the streams it uses - for **.NET 8, 9 and 10**.

**Stream 14:** `GetAttr` and `SetAttr` for one object or many, the three namelists that say which
object types exist, which instances of a type exist and which attributes an object has, and the
actionable half - create an object, delete one, tell one to do something.

**S2F49 of stream 2:** a remote command with an `OBJSPEC` in front, because a cluster tool has four
chambers and S2F41 has nowhere to say which one.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern, allocation-conscious SECS-II / HSMS-SS / GEM stack
> for .NET 8, 9 and 10.

> **Check stream 14 against your host or machine before you use it.** Another implementation of
> SECS-II writes stream 14's first four messages with the object identifiers in a list of their own
> and a list of errors beside `OBJACK`, and a second uses S14F9 to create an object where here it
> tells one to act. Two ends built on this package understand each other; a host or a machine from
> somebody else may not. See [what two other implementations
> say](../Barbatos.SecsGem.Catalog/README.md#what-it-replaced). S2F49 and S2F50 are right.

## Install

```
dotnet add package Barbatos.SecsGem.Objects
```

Depends on `Barbatos.SecsGem.Hsms` and not on `Barbatos.SecsGem.Gem`.

## This package does not define any objects, and that is the point

Stream 14 is a protocol over an object model it does not own. The objects belong to other
standards - E87 names a carrier, E90 a substrate, E94 a control job - and to the application that
implements them. So the library carries the messages and **your application supplies the objects**,
through one interface: five methods to implement and three with defaults.

A library that shipped its own carrier type would be shipping a guess at somebody else's standard,
and the day you implement E87 properly you would have to delete it.

It also means you can answer stream 14 for objects of your own invention, and that is not a misuse:
E5 does not restrict the object types. A machine that exposes its chambers and its load ports as
objects with attributes is using the stream for exactly what it is.

## Stream 14: one class, because that stream has no sides

E5 marks the attribute messages as travelling either way. A host reads a carrier's attributes from
a machine; a machine reads a control job's attributes from the host. Neither end is the passive
one, so there is no `ObjectEquipment` and no `ObjectHost` - there is `ObjectServices`, which asks
and answers, and an end that only asks is one built without a provider.

S2F49 is the opposite: the catalogue has it going from host to equipment, so there *is* a passive
end and an active one, and they get `EnhancedServicesHost` and `EnhancedServicesEquipment`.

```csharp
// An end that asks and answers: it has objects.
services.AddSecsGem(builder.Configuration).UseTcp().AddObjectProvider<MyObjects>();

// An end that only asks: no provider, and nothing declared in the routing table. An entity with
// no objects should answer S9F5 rather than answer every GetAttr with an empty list.
services.AddSecsGem(builder.Configuration).UseTcp().AddObjectServices();
```

The three namelists are the exception: E5 has those travel host to equipment, so an end answering
S14F13 is playing the equipment. Nothing here enforces it - the stream is generic and so is this -
but it is worth knowing which way round the standard expects them.

## Asking

```csharp
var objects = provider.GetRequiredService<ObjectServices>();

foreach (var type in await objects.GetObjectTypesAsync())              // S14F13
{
    foreach (var instance in await objects.GetInstancesAsync(type))     // S14F15
    {
        foreach (var name in await objects.GetAttributeNamesAsync(instance, type))   // S14F17
        {
            Console.WriteLine($"{type} {instance} has {name}");
        }
    }
}
```

Reading attributes takes a callback, and that is deliberate:

```csharp
string? lot = null;

var found = await objects.GetAttributesAsync(                           // S14F1
    "CAR-001",
    "Carrier",
    ["LotId", "SlotCount"],
    values =>
    {
        // Copy here. An attribute value is a view into the reply, and the reply is disposed when
        // this method returns - so handing the items back would be handing back memory that has
        // gone.
        lot = values.Attributes.First(a => a.Name == "LotId").Value.GetString();
    });

if (!found)
{
    // Not a failure. S14F2 carries attributes and no acknowledgement code - the item list has
    // none - so an object the other end does not have is simply an empty list.
}
```

An empty attribute list asks for all of them. That is this library reading a standard that gives no
explicit marker for "everything": a zero-length `ATTRID` list is the only thing such a request can
look like, and a provider is free to treat it as an error instead. A list holding anything that is
not text is not read as a list of names at all - S14F2 and S14F20 answer with no objects and S1F20
with `ERRCODE` 1 - because skipping the bad element left an empty list, and that is the request for
everything. A blank name is a name: it matches no attribute.

**The same goes for the two single fields.** An `OBJTYPE` left empty means whichever provider has
the object, so one that is there and is not text is refused rather than read as that: a delete of a
type nobody could read used to be carried out on whatever had the name. An `OBJSPEC` that is not
text is refused with it. S14F4 and S14F10 say `Error`, S14F8 `InvalidObjectInstance`, S1F20
`ERRCODE` 1 with a sentence, and S14F2, S14F12 and S14F18 have no code and answer with nothing,
logged.

Several objects at once:

```csharp
var count = await objects.GetAttributesAsync(                           // S14F19
    ["CAR-001", "CAR-002", "CAR-003"],
    ["SlotCount"],
    values => slots[values.ObjectSpecification] = values.Attributes[0].Value.FirstValueOrDefault<byte>());

// An object left out of the answer is one the other end does not have. Compare count against what
// you asked for.
```

## Writing

```csharp
var acknowledgement = await objects.SetAttributesAsync(                 // S14F3
    "CAR-001",
    "Carrier",
    [new ObjectAttribute { Name = "LotId", Value = SecsItem.A("LOT-2026-1115") }]);
```

`OBJACK` is unusual among E5 acknowledgements: three of its five codes name which part of the
request was wrong - `InvalidObjectType`, `InvalidObjectInstance`, `InvalidAttribute` - so a caller
can tell a typo in an attribute name from an object that is not there.

The same values onto several objects in one transaction:

```csharp
foreach (var result in await objects.SetAttributesAsync(                // S14F21
    ["CAR-001", "CAR-002"],
    [new ObjectAttribute { Name = "LotId", Value = SecsItem.A("LOT-SHARED") }]))
{
    Console.WriteLine($"{result.ObjectSpecification}: {result.Acknowledgement}");
}
```

## Acting, creating, deleting

The half that makes stream 14 more than a property bag. An object with a state machine - a control
job, a carrier - is driven by *actions* rather than by having its state assigned:

```csharp
var acknowledgement = await objects.ActAsync(                           // S14F9
    "CJ-1",
    "ControlJob",
    "Start");

// Several objects, one command. S14F27 carries no object type at all.
foreach (var result in await objects.ActAsync(["CJ-1", "CJ-2"], "Stop"))  // S14F27
{
    Console.WriteLine($"{result.ObjectSpecification}: {result.Acknowledgement}");
}
```

`RCMD` is an `A` item, so a command is a string and the vocabulary belongs to whatever standard
defines the object. A provider refuses what it does not know; nothing here keeps a fab from asking.

An object can also be brought into being and taken out of it:

```csharp
var created = await objects.CreateAsync("ControlJob",                   // S14F5
[
    new ObjectAttribute { Name = "ObjID", Value = SecsItem.A("CJ-1") },
    new ObjectAttribute { Name = "CarrierInputSpec", Value = SecsItem.L(SecsItem.A("CAR-001")) },
]);

Console.WriteLine(created.ObjectId);                                    // the machine names it

await objects.DeleteAsync("CJ-1", "ControlJob");                        // S14F7
```

**The equipment names the object**, not the asker: S14F6 carries an `OBJID` back. A host that wants
a particular name sets it as an attribute and leaves the machine to agree or refuse - which is also
how it learns the name of a job it did not name. An `OBJID` that is there and is not text, beside a
code that says the object was made, throws `SecsException`: there is an object now and this end
cannot address it, where the create used to come back `Successful` with an empty name.

These three are **default interface methods** on `IObjectProvider`: acting answers an empty list,
and creating and deleting refuse with `InvalidObjectType`. That is the honest answer from a provider
whose objects are the machine's own hardware - a host cannot create a load port by asking - and it
means a provider written before this half existed still compiles.

## Who owns an attribute value

`ATTRDATA` is the one item in E5 with no format of its own - an attribute is whatever the object
model says it is, including a nested structure - so a value is a whole `SecsItem`. Two rules cover
every direction:

- **A value you hand this library becomes the library's**, and is disposed with the message it
  travels in. That covers a value returned from a provider and one passed to a set method, so build
  a fresh item for each.
- **A value this library hands you is a live view** into the message it arrived in, and is gone
  when the call returns. Copy anything you keep.

Both rules are already used elsewhere in this stack: the first is what a GEM status variable's read
delegate does, and the second is what every event argument here carries.

## Answering

```csharp
public sealed class MyObjects : IObjectProvider
{
    public ValueTask<IReadOnlyList<ObjectAttributeValues>> GetAttributesAsync(
        ObjectAttributeRequest request,
        CancellationToken cancellationToken)
    {
        List<ObjectAttributeValues> values = [];

        foreach (var specification in request.Objects)
        {
            if (_carriers.TryGetValue(specification, out var carrier))
            {
                values.Add(new ObjectAttributeValues
                {
                    ObjectSpecification = specification,

                    // Fresh items: the reply owns them and disposes them.
                    Attributes = [new ObjectAttribute { Name = "LotId", Value = SecsItem.A(carrier.LotId) }],
                });
            }

            // An object left out is an object this end does not have. There is no code in S14F2
            // to say anything else.
        }

        return ValueTask.FromResult<IReadOnlyList<ObjectAttributeValues>>(values);
    }

    // ... four more: the three namelists and the set. Acting, creating and deleting have
    // defaults, so a provider with no behaviour to drive writes nothing for them.
}
```

One interface serves both the single-object and the multi-object message - the single one arrives
as a request naming one object - so a provider implements each read once.

`AddObjectProvider()` with no type argument uses `ObjectInMemoryProvider`, which holds attribute
values as encoded bytes (an item belongs to its message, and a store outlives every message it
sees). It is strict by default: a set cannot invent an attribute an object does not already have,
which `AllowNewAttributes` turns off.

**Providers compose.** A machine implementing E87, E90 and E94 calls three registrations, one per
package, and each of them adds a provider; `CompositeObjectProvider` makes them one. Reads and sets
concatenate, so every provider answers for its own objects, and a relation query (S14F11) runs each
provider's own comparison; an object's error (S14F25) is asked only of the providers that hold it. A
create or a delete goes to the first one that does not say "not mine". The eleven primaries are
declared once however many providers there are, and an object nobody owns comes back as
`InvalidObjectInstance` rather than as silence.

This was the one real fault these chapters turned up: the registration used to keep the first
provider and drop the rest, so a machine doing E87 and E90 answered carrier attributes and no
substrate attributes at all, with nothing anywhere saying so.

## S2F49: telling one chamber

S2F41 commands the machine, and a machine with four chambers has nowhere to say which. S2F49 is the
same command with an `OBJSPEC` in front, and its `HCACK` has a code for an object that is not there.

```csharp
// A host, which declares nothing: the row goes from host to equipment.
services.AddSecsGem(builder.Configuration).UseTcp().AddEnhancedServices();

// ...
var result = await enhanced.CommandAsync("PM1", "PP-SELECT",
    [new ObjectParameter { Name = "PPID", Value = "RECIPE-7" }]);

// HCACK 4 is a success. Read IsAccepted rather than comparing to nought.
Console.WriteLine(result.IsAccepted ? "on its way" : $"refused: {result.Acknowledgement}");
```

**A command runs with what the host sent or not at all, and S2F50 says which parameter.** An entry
of more than two items, a `CEPVAL` that is a list or more than one value, or a name with no value
refuses the command with `HCACK` 3 and names the parameter with `CEPACK` 3; a name that is a number
rather than text is named by its digits with `CEPACK` 1; a pair with no name at all refuses it with
nothing to name. E5 lets a `CEPVAL` be a list and this package does not: `ObjectParameter` holds one
text. A flat run of pairs is read as well as nested ones, and a name given twice is kept twice,
because the handler gets a list. A `DATAID` that is not a `U4` refuses the command too. S14F9 and
S14F27 read their parameters with the same reader and, having no list to name one in, refuse the
whole message.

**And the host keeps every entry of S2F50's list**, in order. A name that is a number reads as its
digits, and a code that is missing, unreadable or reserved reads as
`EnhancedParameterAcknowledgement.Error`. An `HCACK` that cannot be read is no answer and throws,
and a reserved one is `EnhancedCommandAcknowledgement.Other`.

**`CEPACK` is not `CPACK`.** S2F42 answers with `CPACK`, a binary of three codes and no zero. S2F50
answers with `CEPACK`, a number of five, where 0 is a parameter with nothing wrong and 4 is a name
that is known and does not belong here.

**This package used to send S2F51 to S2F64 as well**, as per-object reads of constants, variables
and alarms. Those functions are something else: a host reading back the reports, links, spooling and
traces it configured, which [`Barbatos.SecsGem.Gem`](../Barbatos.SecsGem.Gem/README.md) serves now.
The per-object reads are gone with no replacement on this stream. An object's values are its
attributes, and stream 14 reads those.

### Answering it

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddEnhancedServiceProvider<MyChambers>()
    .RunAsHostedService();
```

`IEnhancedServiceProvider` has one method, `CommandAsync`, which refuses every command until you
override it. `EnhancedInMemoryProvider` is enough for a simulator, as `ObjectInMemoryProvider` is
for stream 14.

Two differences from stream 14 are deliberate and worth stating, because both would otherwise look
like oversights:

- **One provider, not several.** Object providers compose because stream 14's object types belong
  to several standards at once - E87 brings carriers, E90 substrates, from packages that know
  nothing about each other. A command goes to one application, and two providers would each have to
  say whether it was theirs.
- **The control state is yours to check.** This package does not depend on GEM and cannot see
  whether the equipment is on-line remote, so an implementation of `CommandAsync` that performs
  work must gate it the way `GemRemoteCommand.RequiresRemoteControl` does. Otherwise a host can
  drive a machine an operator has taken offline. The E87 package says the same about its carrier
  actions, for the same reason.

S2F49 is none of GEM's own primaries, so an equipment calling `AddGemEquipment` and
`AddEnhancedServiceProvider` has one routing table with nothing lost in it, and a test asserts that.

## What came from the standard and what did not

Of stream 14's twenty-eight catalogue rows, exactly **one** - S14F1 - is marked as a definition
rather than part of a representative subset. So the bodies here are read off the item lists and the
formats of the items, and they are a careful reading rather than a quotation; the whole table is in
`Internal/ObjectCodec.cs`, which is the only file to change if a machine disagrees.

One thing that subset got right: it touches **no undefined item**. `ENABLE`, the one name in stream
14 with no dictionary entry, appears only in S14F23, which is not implemented here. That holds for
the actionable half as well: `OBJSPEC`, `OBJTYPE`, `RCMD`, `CPNAME`, `CPVAL`, `OBJID`, `OBJACK`,
`ATTRID` and `ATTRDATA` are all defined, which is why the E94 package on top of this one can say
its *wire* is checked even though its state machine is not.

Reading is looser than writing. An attribute list is accepted whether its entries are two-element
lists or a flat run of name-and-value pairs; a namelist is accepted whether it is a list or one bare
item; an acknowledgement is accepted in any numeric format, and in a reply that carries only the
code. What is refused is a body that cannot be read without guessing - an odd number of flat
attribute fields, for one, where pairing them would attach a name to the wrong value.

S2F49 and S2F50 are confirmed by a second source, and a test holds what both ends write against the
catalogue's rows.

## Stream 1's one E39 row

S1F19 and S1F20 are in stream 1 and are not GEM's: every item they name - `OBJTYPE`, `OBJID`,
`ATTRID`, `ATTRDATA` - is shared with stream 14, so the vocabulary is E39's and the row belongs
here. `Barbatos.SecsGem.Gem` must not depend on this package, and this one already reaches into
stream 2 for the enhanced services on the same reasoning.

```csharp
var error = await objects.GetAttributeAsync(
    "Carrier",
    "CAR-001",
    ["LotId"],
    values => Console.WriteLine(values.Attributes[0].Value.GetString()));

if (error is not null)
{
    Console.WriteLine(error);      // 1 no such object
}
```

**It is not a second way to say S14F1, and the difference is the one that matters: S1F20 can say
why.** S14F2 has no acknowledgement item at all, so an object the other end does not have comes
back as an empty list - and a caller cannot tell that from an object with no attributes or from a
provider that declined. This reply carries an `ERRCODE` and an `ERRTEXT` beside the data, which
makes it the only attribute get in the reference with a reason in it. Equipment written to this
library answers 1 with "no such object"; the code is this library's choice, since the item is
untabled, and 0 is what an answer that worked carries.

One provider method serves all three gets, because what they ask for is the same thing. What
differs is how the row names its object - an `OBJID` here, an `OBJSPEC` on stream 14 - and this
package does not reconcile them: a provider sees whichever string arrived.

## Asking which objects, rather than which attributes

S14F15 asks which objects of a type exist. **S14F11 asks which of them stand in a relation** - and
for a machine holding several hundred carriers that is one transaction where the alternative is a
listing and a get per object:

```csharp
using var twenty = SecsItem.U1(20);

var roomy = await objects.FindObjectsAsync(
    "Carrier",
    "SlotCount",
    ObjectAttributeRelation.GreaterThan,
    twenty);

// And the two relations that compare against nothing:
var unmapped = await objects.FindObjectsAsync("Carrier", "SlotMap", ObjectAttributeRelation.Absent);
```

**What let this row in is that `ATTRRELN` arrives with its table**: eight relations, quoted -
equal, not equal, the four orderings, and present and absent. The operator is the verb of the
query, so a table for it is the difference between a message that can be served and one that
cannot.

**How two values stand in a relation is this library's decision**, because `ATTRDATA` has no format
of its own, and it is worth knowing before you rely on it:

| Both values are | Compared |
| --- | --- |
| numbers, any widths | as numbers - a `U1` of 25 is greater than a `U4` of 13 |
| text | ordinally, which is this repository's comparison for everything off a wire |
| binaries | for equality of their bytes, and no ordering |
| anything else | nothing matches - including equality |

An attribute the object has not got matches no value relation at all, **"not equal to" included**:
an object with no slot count is not an object whose slot count differs. A provider with an index
over its attributes overrides `IObjectProvider.FindAsync` and decides all of this for itself; the
default answers the query out of `GetInstancesAsync` and `GetAttributesAsync`, so every provider
already written gets it for nothing.

**S14F12 has no acknowledgement**, which is worth saying twice: a query this end could not read
comes back as the same zero-length list as a query that matched nothing. The machine logs which it
was, and that log is the only place the difference exists.

## What is wrong with an object

```csharp
var error = await objects.GetObjectErrorAsync("CAR-001");   // null means nothing wrong
```

S14F25 and S14F26 carry the same `ERRCODE` and `ERRTEXT` pair S1F20 does, so **the same type comes
back from both**: one item means one thing, and a second type for the same two fields would be two
ways to read one reading. Neither is tabled, so what a code means is between the two ends.

**Nought with no text is no error, and only nought is.** A code that is there and cannot be read - a
word, a list, a negative number, one past any `U4` - is an error whose `Code` is `null`, on both
rows. It used to read as nought, so a machine that reported a fault in a `U8` was reported as having
none. A code this end can read in any number format is itself, and text beside a nought is an error
too, because somebody wrote a reason.

A provider of your own answers with `new ObjectAttributeError(42, "door open")`, or `null` for the
code when it has a reason and no number for it:

```csharp
public ValueTask<ObjectAttributeError?> GetErrorAsync(string objectSpecification, CancellationToken token)
    => ValueTask.FromResult(_doorOpen ? new ObjectAttributeError(42, "door open") : null);
```

That constructor was internal until chapter 106, so no provider outside this library could report
an error at all - and `CompositeObjectProvider` did not pass one on, which on a machine with two of
these standards registered would have lost it anyway.

An object this end holds and has nothing to say about reports nothing, which is also the provider
default. **An object it does not have at all is an error**, because a host needs to tell that from
silence - and `ObjectServices` answers it, so a provider never has to check.

## What is not here yet

- **S14F23 and S14F24**, the attribute enable. `ENABLE` is stream 14's **one** undefined name - the
  smallest gap of any stream with work left in it - and it is the field this message turns on.
  An own gap is normally carried untouched, which is the rule three packages here keep; it does not
  apply when the undefined field is the one the message is *for*, because carrying it opaquely
  would leave this library unable to tell an enable from a disable. The same reason stream 21's
  S21F19 stays out on `CHKSUM`, and worse than that one: `ENABLE` has no dictionary entry at all,
  so implementing the row would mean inventing its format as well as its meaning. Every other item
  in that row is defined and already served here, which is what makes this about one name rather
  than about the row.
  [`SecsCatalogStream14Tests`](../../tests/Barbatos.SecsGem.Catalog.UnitTests/SecsCatalogStream14Tests.cs)
  pins it.
- **An `OBJSPEC` parser.** E39 gives the object specifier a syntax - a type and an identifier, and
  a path when objects nest - and everything here treats it as an opaque string, which is what the
  catalogue's `OBJSPEC|A|` licenses and no more. A fab whose hierarchy needs parsing does it in its
  own provider, and when one convention is clearly the usual one it belongs here.
- A provider that outlives the process. `ObjectInMemoryProvider` and `EnhancedInMemoryProvider` are
  in memory, as they say.

The object models themselves live in their own packages, which is the right order to have built
them in: [`Barbatos.SecsGem.Carriers`](../Barbatos.SecsGem.Carriers/README.md) for E87,
[`Barbatos.SecsGem.Substrates`](../Barbatos.SecsGem.Substrates/README.md) for E90 and
[`Barbatos.SecsGem.ControlJobs`](../Barbatos.SecsGem.ControlJobs/README.md) for E94. The first two
only read; E94 is the one that needed create, delete and act, and it is worth knowing that the
actionable half of this package exists because a standard asked for it rather than for completeness.

## Documentation

- Concepts and worked examples: this file.
- Member-by-member reference: [`API-REFERENCE.md`](API-REFERENCE.md).
- Repository overview: [Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

## Status

Version 0.1.0 - the public surface is still settling. See the roadmap in the
[repository README](https://github.com/Barbatos-Labs/Barbatos.SecsGem#roadmap).
