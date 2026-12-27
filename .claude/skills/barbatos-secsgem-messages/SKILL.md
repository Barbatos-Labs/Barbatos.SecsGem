---
name: barbatos-secsgem-messages
description: Build, read, log, convert and check SECS-II messages in .NET with Barbatos.SecsGem - SecsItem and SecsMessage trees, item formats, who disposes what, SML/JSON/XML/INI conversion, mapping C# records with SecsSerializer, handling a custom stream and function with OnPrimary and SendAsync, and looking a message up in the catalogue. Use this whenever code touches SecsItem, SecsMessage, HsmsConnection, SmlConvert, SecsSerializer or SecsCatalog, or when someone needs a message (SxFy) that no GEM method covers.
---

# Messages and items

## Building and reading

```csharp
using var message = new SecsMessage(6, 11, replyExpected: true)
{
    Item = SecsItem.L(
        SecsItem.U4(1u),
        SecsItem.U4(1_001u),
        SecsItem.L(
            SecsItem.L(
                SecsItem.U4(6_000u),
                SecsItem.L(SecsItem.A("LOT-1"), SecsItem.F8(1.5))))),
};

var eventId = message.Item[1].FirstValue<uint>();
var values = message.Item[2][0][1];
var lot = values[0].GetString();
var pressure = values[1].FirstValue<double>();
```

| Read | With |
|---|---|
| one number, and the format is known | `item.FirstValue<uint>()`; throws when the item is empty |
| one number, or a default for an empty item | `item.FirstValueOrDefault<uint>()` |
| an array | `item.GetSpan<float>()`, and `.ToArray()` to keep it |
| a format the far end chooses | switch on `item.Format` first |
| text | `item.GetString()` |
| the children of a list | `item[0]`, `item.Count`, `item.Items` |

- **The type in `FirstValue<T>` and `GetSpan<T>` is a view of the bytes, not a conversion, and nothing
  checks it against the format.** An `F8` read as `uint` answers a wrong number in silence, and a `U1` read
  as `uint` throws `IndexOutOfRangeException`. `TryGetSpan` answers `true` for any array, whatever its
  format. When a machine may send `U1`, `U2` or `U4`, look at `Format`:

```csharp
var item = message.Item![0];
uint? number = item switch
{
    { Format: SecsFormat.U1, Count: 1 } => item.FirstValue<byte>(),
    { Format: SecsFormat.U2, Count: 1 } => item.FirstValue<ushort>(),
    { Format: SecsFormat.U4, Count: 1 } => item.FirstValue<uint>(),
    _ => null,                                            // refuse it; do not guess
};
```

- `Count` of a text item is bytes. `Count` of a list is its entries.
- An item goes into **one** message. The message disposes it, so make a new one for the next message.
- From a far end, check `Format` and `Count` before indexing. A list of another length is another message.

## Ownership

| You have | You |
|---|---|
| a message from `SendAsync`, `Decode`, `ParseSml` or a reader | dispose it: `using var` |
| a message you built and sent | dispose it after the send: `using var` |
| the message in a handler, or the items in event arguments | copy the values out, and do not dispose |

Reading a large item after its message was disposed throws `ObjectDisposedException`. A small item still
reads, so that a test with small data hides the mistake: set `PooledPayloadThreshold = 1` in tests.

## A message no GEM method covers

```csharp
// This end answers S64F1.
services.AddSecsGem(configuration)
    .UseTcp()
    .OnPrimary(64, 1, async (transaction, token) =>
    {
        var name = transaction.Message.Item?.GetString();

        using var reply = new SecsMessage(64, 2, replyExpected: false)
        {
            Item = SecsItem.B(name is { Length: > 0 } ? (byte)0 : (byte)1),
        };

        await transaction.ReplyAsync(reply, token);     // the system bytes are taken care of
    })
    .RunAsHostedService();
```

```csharp
// The other end asks.
using var request = new SecsMessage(64, 1, replyExpected: true) { Item = SecsItem.A("LOT-1") };
using var reply = await connection.SendAsync(request, cancellationToken);
```

`SendAsync` is for a primary that wants a reply and `PostAsync` for one that does not. Every primary with a
handler and the W bit has to be answered, also when the handler could not do what was asked: otherwise the
far end waits out T3. `AddGemEquipment` and `AddGemHost` take the messages of GEM; register only others.
Before inventing a stream, ask the catalogue whether one of the packages has it.

## Seeing it

```csharp
logger.LogDebug("{Message}", message.ToSml());             // Barbatos.SecsGem.Serialization.Sml
using var parsed = SmlConvert.ParseSml("S1F3 W <L [1] <U4 [1] 2>> .");
```

Files convert with `SecsTranscoder`, and the report says what the target format could not hold:

```csharp
services.AddSecsSml().AddSecsJson();

var transcoder = provider.GetRequiredService<SecsTranscoder>();
var report = await transcoder.TranscodeFileAsync("trace.sml", "trace.json");

if (!report.IsLossless)
{
    Console.WriteLine(report);
}
```

## C# objects instead of trees

```csharp
[SecsMessage(64, 3, Name = "LotStart")]
public sealed record LotStart(string LotId, ushort Slots, double[] Setpoints);
```

```csharp
using var message = SecsSerializer.ToMessage(new LotStart("LOT-1", 25, [1.5, 2.5]));
var back = SecsSerializer.FromMessage<LotStart>(message);
```

The order of the members is the order on the wire. Positional records are safest. `byte[]` is `B`, a number
array is one item, and an array of strings is a list. `[SecsItem(SecsFormat.U4)]` sets a format that is not
the usual one of the C# type. `Barbatos.SecsGem.SourceGenerators` replaces the reflection for trimming and
Native AOT, with no change to the code.

## Is it built right?

```csharp
SecsCatalog.TryGetMessage(6, 11, out var row);
Console.WriteLine($"{row!.Name}: {row.Body}");             // Event Report Send: {DATAID,CEID,{*{RPTID,{*V}}}}

var mismatch = row.FindMismatch(message);                  // null when the body fits
```

A field in the wrong place is not seen on the wire: the far end reads it as something else. Put
`FindMismatch` in the tests of whatever builds messages by hand. The catalogue is compiled from public
sources; `row.IsConfirmed` says whether a second one prints the same body.
