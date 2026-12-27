# Barbatos.SecsGem.ControlPrograms

Control program transfer - SECS-II **stream 8**, all four messages of it - for **.NET 8, 9 and 10**:
one end asks the other for its boot program or its executive program, and gets it.

> Part of **[Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem)** - a modern,
> allocation-conscious SECS-II / HSMS-SS / GEM stack for .NET 8, 9 and 10.

> **Check this against your host or machine before you use it.** The messages are those of the
> [catalogue](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Catalog/README.md), which is not SEMI E5; two public sources print
> all four bodies. What an end answers when it has no program is in neither, and is
> [this library's reading](#an-end-with-no-program).

## Install

```
dotnet add package Barbatos.SecsGem.ControlPrograms
```

Depends on `Barbatos.SecsGem.Hsms` and **not on GEM**: stream 8 is no part of SEMI E30. No other
package here answers stream 8, so this one goes beside any of them.

## Two questions

| Out | In | What | Method |
| --- | --- | --- | --- |
| S8F1 | S8F2 `BPD` | what is your boot program? | `RequestBootProgramAsync` |
| S8F3 | S8F4 `EPD` | what is your executive program? | `RequestExecutiveProgramAsync` |

The boot program is what a controller starts from; the executive program is what it runs afterwards.
Either end may ask, so there is one type for both, `ControlProgramPeer`, which sends the two
primaries it also answers.

A question has no body. There is no program with a name, no list of programs, no version, and no
message that sends a program to somebody who did not ask. **A host that has new firmware for a
machine makes it available and has the machine fetch it** - with a remote command, or by restarting
it. A machine that wants to keep recipes, which do have names, wants stream 7: that is
[`Barbatos.SecsGem.Gem`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.Gem/README.md).

## Having a program to give

```csharp
services.AddSecsGem(builder.Configuration)
    .UseTcp()
    .AddControlPrograms<FirmwareOnDisk>()
    .RunAsHostedService();

public sealed class FirmwareOnDisk : IControlProgramSource
{
    public async ValueTask<ReadOnlyMemory<byte>?> GetBootProgramAsync(CancellationToken token)
        => File.Exists("boot.bin") ? await File.ReadAllBytesAsync("boot.bin", token) : null;

    public ValueTask<ReadOnlyMemory<byte>?> GetExecutiveProgramAsync(CancellationToken token)
        => ValueTask.FromResult<ReadOnlyMemory<byte>?>(null);
}
```

The source is asked when a request arrives and not before. What it returns is sent without being
copied into the item, and is read until the reply is on the wire.

For a program that is already in memory there is `ControlProgramSource`, which gives what its two
properties hold:

```csharp
.AddControlPrograms(new ControlProgramSource { BootProgram = firmware })
```

## Fetching one

```csharp
.AddControlPrograms()                    // nothing to give; this end is still asked, and says so
```

```csharp
var peer = provider.GetRequiredService<ControlProgramPeer>();

await using var file = File.Create("boot.bin");

if (!await peer.RequestBootProgramAsync((program, token) => file.WriteAsync(program, token)))
{
    // The other end has no boot program.
}
```

**The program goes to a callback, not into a return value.** It can be sixteen megabytes, and it is
in memory once already, in the reply. The callback is given those bytes while the reply is alive;
the memory is not yours once the callback has returned. A callback that wants to keep them copies
them. What it throws comes out of the call that asked.

## An end with no program

Neither reply has a code to refuse with, and no source says what a machine without a program
answers. This package answers with an **empty** item, and reads an empty item - or a reply with no
body at all - as "none": the request returns `false` and the callback is not called. A program of no
bytes cannot be started, so nothing real is lost by it.

A reply that has something in it that is not binary is not a program and not an absence of one. It
throws `SecsException`.

## How large a program may be

A program travels in one item, and SECS-II gives an item three bytes for its length. That is
`ControlProgramPeer.MaximumLength`, 16 777 215 bytes. Stream 8 has no blocks, so there is no way to
send more.

**The link has a limit too**, and it is the lower one until you raise it.
`SecsGemOptions.MaxMessageLength` starts at 16 MiB for a whole message, which leaves 16 777 202
bytes for the program. The last thirteen need it raised at both ends.

A program that does not fit is logged as an error and answered as none. The far end is waiting:
refusing to answer would leave it there until T3, and half a program is worse than no program.

## Documentation

- Concepts and worked examples: this file.
- Member-by-member reference: [`API-REFERENCE.md`](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/src/Barbatos.SecsGem.ControlPrograms/API-REFERENCE.md).
- Repository overview: [Barbatos.SecsGem](https://github.com/Barbatos-Labs/Barbatos.SecsGem).

## Status

The public API may still change while the version is 0.x. What each version brings is in the
[changelog](https://github.com/Barbatos-Labs/Barbatos.SecsGem/blob/main/CHANGELOG.md).
