# Barbatos.SecsGem.WaferMap

Wafer mapping - SECS-II stream 12 - for **.NET 8, 9 and 10**: map setup data, the three map data
formats, the transmit handshake, maps in either direction, and every code table as an enum rather
than a byte.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern, allocation-conscious SECS-II / HSMS-SS / GEM stack
> for .NET 8, 9 and 10.

## Install

```
dotnet add package Barbatos.SecsGem.WaferMap
```

It depends on `Barbatos.SecsGem.Hsms` and **not** on `Barbatos.SecsGem.Gem`. Stream 12 is E5, not
E30: it has no state model, defends no control state and needs nothing that GEM owns. A prober that
maps wafers without implementing E30 can use this on its own, and a machine that does both adds it
beside `AddGemEquipment` on the same connection.

## The directions are inverted

This is the first thing to know and it catches everybody once. In GEM the host asks and the
equipment answers. In stream 12 the **equipment** sends every odd function and the host answers
every even one:

| | |
| --- | --- |
| S12F1 / F2 | equipment sends map setup data, host acknowledges |
| S12F3 / F4 | equipment asks for map setup data, host sends it |
| S12F5 / F6 | equipment asks whether it may send a map, host grants or refuses |
| S12F7 / F8 | equipment sends map data type 1 (rows), host acknowledges |
| S12F9 / F10 | equipment sends map data type 2 (one run of bins), host acknowledges |
| S12F11 / F12 | equipment sends map data type 3 (coordinates), host acknowledges |
| S12F13 / F14 | equipment asks for map data type 1, host sends it |
| S12F15 / F16 | equipment asks for map data type 2, host sends it |
| S12F17 / F18 | equipment asks for map data type 3, host sends it |
| S12F19 | either end reports on a map; no reply |

A prober knows which die it probed, and a host knows which wafer it wants mapped. So the equipment
is the active party throughout, and `WaferMapEquipment` is the end with the methods on it.

## The equipment: sending a map

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddWaferMapEquipment()
    .RunAsHostedService();
```

```csharp
var mapping = provider.GetRequiredService<WaferMapEquipment>();

// Tell the host how to read the map that follows. Fifteen fields, and the acknowledgement comes
// back as something that cannot be read backwards.
var setup = await mapping.SendSetupAsync(new WaferMapSetup
{
    MaterialId = "W01",
    IdType = WaferMapIdType.WaferId,
    FlatNotchLocation = 180,               // degrees clockwise from the bottom
    Origin = WaferMapOrigin.UpperLeft,     // the die that is nought, nought
    ReferencePoints = [new WaferMapPosition(-15_000, 0), new WaferMapPosition(15_000, 60_000)],
    DieUnits = "um",
    DieSizeX = 5_400,
    DieSizeY = 7_200,
    RowCount = 41,
    ColumnCount = 37,
    NullBinCode = 0,                       // the bin that means no die
    ProcessDieCount = 1_290,
    ProcessAxis = WaferMapProcessAxis.RowsFromTopIncreasing,
});

if (setup is WaferMapSetupAcknowledgement.Rejected)
{
    return;   // the exact code is in the log: none of the refusals has a meaning of its own
}

// Ask before a large one. The inquire carries the length of what is coming, so a host with no room
// says so for the price of two small messages instead of a quarter of a million bins.
var grant = await mapping.InquireTransmitAsync(new WaferMapTransmitInquiry
{
    MaterialId = "W01",
    MapFormat = WaferMapFormat.Rows,
    MessageLength = 1_900,
});

if (grant is not WaferMapTransmitGrant.Granted)
{
    return;   // Busy, NoSpace, MapTooLarge, DuplicateId, MaterialNotFound, UnknownFormat or Other
}

// Then the map. Row data is the compact one: each row says where its first bin is and which way it
// runs, and the bins need no coordinates of their own.
var sent = await mapping.SendRowDataAsync(new WaferMapRowData
{
    MaterialId = "W01",
    Rows =
    [
        new WaferMapRow { Start = new(3, 0), Bins = new byte[] { 1, 1, 2 } },
        new WaferMapRow { Start = new(9, 1), IsDecreasing = true, Bins = new byte[] { 2, 0, 1 } },
    ],
});
```

`MaterialId` is the only field that has to be given, and `Start` the only one of a row. Everything
else is `null` until you set it and goes out as a zero-length item, so a machine that does not know
its notch says that instead of saying nought, which is a notch at the bottom.

**Bins are numbers or characters.** `BINLT`, `BCEQU` and `NULBC` may travel as `U1` or as text, and
`BinFormat` says which. A bin is a `byte` here either way: `"1121"u8.ToArray()` with
`WaferMapBinFormat.Text` sends the text `1121`. Text is not trimmed when it arrives, because a space
is a bin and is often the one that means no die. A bin over 127 has no character, and sending one as
text throws.

## Three formats, and when each is the right one

| Format | Message | Shape | Use it when |
| --- | --- | --- | --- |
| Type 1 - rows | S12F7 | one entry per row or column: where it starts, which way it runs, its bins | the normal case; probing is row by row |
| Type 2 - array | S12F9 | one starting coordinate, then every bin in order | the whole map, smallest on the wire, and both ends agree on the counts and on `ProcessAxis` |
| Type 3 - coordinates | S12F11 | a coordinate and a run of bins, repeated | the map has holes, or only some of the die are worth sending |

In types 1 and 3 a run of bins lies along the process axis. Type 1 says for each run whether the
coordinate increases or decreases. Type 2 is the least forgiving: nothing in the body anchors a bin
to a position beyond the starting point, so a bin count that does not match the setup is the usual
reason for a `WaferMapError.InvalidData` coming back on an S12F19.

A request for type 3 can ask for `WaferMapBinSelection.WithoutBins`: which die there are, and not
what was found on them. The store that comes with this package then answers with one entry for each
position, because a run of three bins without its bins would look like one die.

## The equipment: asking for a map

A prober that is told which wafer it has, and asks the host what to do with it:

```csharp
var map = await mapping.RequestRowDataAsync(new WaferMapDataRequest { MaterialId = "W01" });

if (map is null)
{
    // Not a failure. S12F14 has no code in it to refuse with, and this library's host answers a
    // material it has no map for with a zero-length list.
    return;
}

foreach (var row in map.Rows)
{
    var x = row.Start.X;

    foreach (var bin in row.Bins.Span)
    {
        Probe(x, row.Start.Y, bin);
        x += row.IsDecreasing ? -1 : 1;
    }
}
```

That loop reads a map that runs in rows. One whose `ProcessAxis` runs in columns steps `Y` instead.

## The host: answering

The host side is nine methods behind one interface, and between them they are the whole of what a
host does in stream 12:

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddWaferMapHost<MyMapStore>()
    .RunAsHostedService();
```

```csharp
public sealed class MyMapStore : IWaferMapStore
{
    public async ValueTask<WaferMapDataAcknowledgement> SaveRowDataAsync(
        WaferMapRowData data,
        CancellationToken cancellationToken)
    {
        // The map is here, in full, and the equipment is holding its T3 open waiting for this
        // method to come back. Queue the work; do not write a quarter of a million bins to a
        // database before acknowledging.
        _incoming.Writer.TryWrite(data);

        return WaferMapDataAcknowledgement.Accepted;
    }

    public ValueTask<WaferMapRowData?> LoadRowDataAsync(
        WaferMapDataRequest request,
        CancellationToken cancellationToken)
        => ValueTask.FromResult(_maps.GetValueOrDefault(request.MaterialId));

    // ... seven more: the other two formats in each direction, setup data both ways, and the grant
}
```

There is no "a map arrived" event beside these methods, deliberately. An application that cares
about a map needs the map, and a store method already has it, can refuse it, and is awaited before
the acknowledgement goes back - none of which an event raised beside the transaction could do.

`AddWaferMapHost()` with no type argument uses `WaferMapInMemoryStore`, which is enough for a
simulator or a host that passes maps straight on. It does not convert between the three formats: a
map saved as rows is handed back as rows and `LoadArrayDataAsync` answers `null`, because
converting would mean inventing the row and column counts for positions nobody sent. A map past its
`Capacity` is answered `Discarded`.

## A body that cannot be read is refused, not dropped

A field that is there and cannot be read as itself refuses the whole body, inside the transaction
the other end is already waiting on. A map with a row missing is a wrong map and not a shorter one,
and a number is never replaced by the nearest one that fits.

| Arriving | Answer |
| --- | --- |
| S12F1 | `Rejected`, and nothing is saved |
| S12F7, S12F9, S12F11 | `FormatError`, and nothing is saved |
| S12F5 | `MaterialNotFound` for `MID` or `IDTYP`, `UnknownFormat` for `MAPFT`, `NoSpace` for `MLCL` |
| S12F3, S12F13, S12F15, S12F17 | a zero-length list, and the store is not asked |
| S12F19 | logged and not raised: the function has no reply |
| the replies | a `SecsException` at the equipment |

The four requests are answered as if there were no map because their replies carry data and no code.
`ReportErrorAsync` is there for an application that wants to say why, and it is not sent
automatically: an unasked-for primary is a decision and not a detail.

A field with nothing in it is a different thing: the sender gave none, and it reads as `null`. One
number is still clamped, S12F5's `MLCL`, because it is only compared with the room a host has.

A reply with no acknowledgement code in it is a `SecsException` and never an acceptance. A reserved
code is not one either: it reads as `Other`, and the log has the number.

## S12F19 is always an error

```csharp
mapping.ErrorReported += (_, args) => Log(args.Error, args.Location);
```

Either end may send it, so both `WaferMapEquipment` and `WaferMapHost` have the event and the
`ReportErrorAsync` method. Code nought is `IdNotFound`. There is no code for a map that arrived
correctly; that is what the acknowledgement says.

## Where the bodies come from

Every body and every code table is the one in
[`Barbatos.SecsGem.Catalog`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Catalog/README.md),
where two public sources agree about all nineteen messages. Neither is SEMI E5. The tests hold
everything both ends send against those rows.

Writing uses the formats the items list. Reading takes a number in any numeric format, and bins as
`B` beside `U1` and `A`. The nesting is not tolerant: a list of rows is a list of pairs. Three
things are this library's own choice, because the sources do not say: a zero-length list for "no
map", one entry for each position in a map without bins, and which code answers which unreadable
field.

## What is not here yet

- **Every message of stream 12 is here**, at the end that sends it.
- Carrier and substrate mapping as E87 models it, which is a different standard with a different
  object model.
- A store that outlives the process. `WaferMapInMemoryStore` is in memory, as it says; the
  interface is nine methods, and a database behind it is an afternoon.

## Documentation

- Concepts and worked examples: this file.
- Member-by-member reference: [`API-REFERENCE.md`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.WaferMap/API-REFERENCE.md).
- Repository overview: [Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

## Status

The public API may still change while the version is 0.x. What each version brings is in the
[changelog](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/CHANGELOG.md).
