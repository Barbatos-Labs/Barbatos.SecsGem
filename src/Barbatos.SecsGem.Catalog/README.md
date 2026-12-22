# Barbatos.SecsGem.Catalog

The SECS-II message set as reference data for **.NET 8, 9 and 10**: 512 messages across 20 streams
with the nesting of every body, and 373 data items with the formats they may be carried in and
their standard code values.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern, allocation-conscious SECS-II / HSMS-SS / GEM stack
> for .NET 8, 9 and 10.

## Install

```
dotnet add package Barbatos.SecsGem.Catalog
```

## What it is for

A capture that reads `S6F11` makes you look it up. One that reads `S6F11 W Event Report Send` does
not.

```csharp
using var message = new SecsMessage(6, 11, replyExpected: true);

message.ToString();    // S6F11 W
message.Describe();    // S6F11 W Event Report Send
```

It is a lookup table and not a protocol: nothing here sends or receives anything.

```csharp
SecsCatalog.NameOf(2, 41);        // Host Command Send
SecsCatalog.Describe(5, 1);       // S5F1 Alarm Report Send

SecsCatalog.TryGetMessage(6, 11, out var info);
info.Direction;                   // EquipmentToHost
info.ReplyFunction;               // 12
info.DataItems;                   // DATAID, CEID, RPTID, V
info.Body.ToString();             // {DATAID,CEID,{*{RPTID,{*V}}}}

SecsCatalog.TryGetDataItem("HCACK", out var hcack);
hcack.Formats;                    // SecsFormat.Binary
hcack.MeaningOf("4");             // Will be performed, completion signalled later
```

It also fills in the one field the binary wire format cannot carry:

```csharp
using var message = new SecsMessage(6, 11) { Name = SecsCatalog.NameOf(6, 11) };
```

## Is this message built the way the standard builds it?

Item names never travel. A SECS-II body is positions, so a layer too many or a field out of place is
read into the wrong variable and nothing on the wire says so. Two ends of one library cannot find
that out from each other either, because they agree whatever they write.

```csharp
using var report = new SecsMessage(6, 11, replyExpected: true)
{
    // One flat list of values where E5 has a list of reports.
    Item = SecsItem.L(SecsItem.U4(1), SecsItem.U4(100), SecsItem.L(SecsItem.U4(7))),
};

report.Catalogued()!.FindMismatch(report);
// item 3.1 is a U4 where the list {RPTID,{*V}} belongs
```

`null` means the body fits. Put it in the tests of whatever builds your messages, or run a capture
from somebody else's equipment through it.

The notation: `{A,B}` is a list of two, `{*A}` a list of any number of A, `A/B` one or the other,
`[A]` a trailing entry that may be left out, and `?` a layout the standard leaves to the two ends.

A zero-length item or list is accepted in every position, because that is how E5 says "nothing
here". JIS-8 is accepted wherever ASCII is. One thing is stricter than a reader should be: E5 keeps
an older form of a few requests, one `U4` of four values where a list of four belongs, and that is
reported. Accept it when it arrives; do not write it.

## Where the data came from

**It was not built from SEMI E5.** E5 is the standard, and you need a copy to certify anything or to
deliver to a fab. This is compiled from public material, and it says how firm each row is.

| Source | What it was used for |
| --- | --- |
| [SECSGEM.NET's SECS/GEM reference](https://secsgem.net/secs_gem_specification.php) | every message, its direction and nesting, and the formats of the items |
| [`secsgem`](https://github.com/bparzella/secsgem) for Python, 0.3.0 | a second opinion on bodies, and most of the code tables |
| [Ignition's SECS/GEM module](https://www.docs.inductiveautomation.com), its default SDL file | a second opinion on bodies and code tables |

**150 of the messages are confirmed**: a second source prints the same items for the same
number. `SecsMessageInfo.IsConfirmed` says which, and `SecsStreamInfo.ConfirmedCount` adds them up.

| Stream | Messages | Confirmed |
| --- | --- | --- |
| S1 Equipment Status | 24 | 16 |
| S2 Equipment Control and Diagnostics | 64 | 34 |
| S3 Material Status | 36 | 8 |
| S4 Material Control | 27 | 0 |
| S5 Exception Handling | 18 | 18 |
| S6 Data Collection | 30 | 16 |
| S7 Process Program Management | 44 | 14 |
| S8 Control Program Transfer | 4 | 0 |
| S9 System Errors | 7 | 7 |
| S10 Terminal Services | 9 | 4 |
| S12 Wafer Mapping | 19 | 19 |
| S13 Data Set Transfers | 16 | 0 |
| S14 Object Services | 28 | 6 |
| S15 Recipe Management | 54 | 0 |
| S16 Processing Management | 30 | 8 |
| S17 Equipment Control and Diagnostics | 14 | 0 |
| S18 Subsystem Control and Data | 16 | 0 |
| S19 Recipe and Parameter Management | 20 | 0 |
| S20 Secured Foundation of Recipe Management System | 34 | 0 |
| S21 Item Transfer | 18 | 0 |

Nought means one source is all there is, not that the rows are wrong. Everything GEM requires is in
the streams with numbers beside them.

**102 of the items have a table of values, and 49 of those tables are confirmed**
(`SecsDataItemInfo.AreCodesConfirmed`). The other tables are this library's reading: usable, and to
be checked with the standard first.

Twelve names appear in bodies and are defined nowhere in the source - `RECID`, `VERID` and `EQID`
among them. Their position is checked and their format is not.

### What it replaced

For its first 116 chapters this catalogue was compiled from another public site, and that site was
wrong.
Compared by name and direction, 109 of the 115 rows it called definitions were the same transaction
as here - and only 94 of the 383 it called representative were. `S16F17` was "change a job's
parameters" and is *take jobs off the queue*; `S3F27` was "ask for a slot map" and is *change the
access mode*. The code tables of `EAC`, `OBJACK`, `STRACK`, `LVACK`, `LIMITACK` and `GRNT1` were
wrong as well.

Every measure this repository made of that data asked how the site agreed with itself, and it did.
One source agreeing with itself is not evidence, which is why the sources are now three and the
count is part of the API.

**Some packages here still send messages built from the old data.** Their READMEs say so at the top
and name the rows; each is being rewritten against this catalogue.

## Documentation

- Concepts and worked examples: this file.
- Member-by-member reference: [`API-REFERENCE.md`](API-REFERENCE.md).
- Repository overview: [Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

The host sample uses it to make an error report legible. It asks the equipment for a stream that is
not there, and prints what comes back:

```
dotnet run --project samples/Barbatos.SecsGem.Samples.Host
```

```
S9F3 Unrecognized Stream Type came back: S7F1 Process Program Load Inquire is not implemented
```

Without the catalogue that line reads `S9F3 came back: S7F1 [0x7B2D347A] is not implemented` -
correct, and it makes you go and look both of them up.

## Status

Version 0.1.0 - the public surface is still settling. See the roadmap in the
[repository README](https://github.com/Barbatos-Labs/Barbatos.SecsGem#roadmap).
