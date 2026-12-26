# Barbatos.SecsGem.ControlPrograms - API reference

Namespace `Barbatos.SecsGem.ControlPrograms`, except where noted. Concepts and worked examples live
in [`README.md`](README.md); this page is member-by-member.

- [`ControlProgramPeer`](#controlprogrampeer)
- [`IControlProgramSource`](#icontrolprogramsource)
- [`ControlProgramSource`](#controlprogramsource)
- [Registration](#registration)

## `ControlProgramPeer`

`sealed class ControlProgramPeer` - one end of stream 8. Both ends are this type.

| Member | |
| --- | --- |
| `ControlProgramPeer(HsmsConnection connection, IControlProgramSource source, ILogger<ControlProgramPeer>? logger = null)` | Throws `ArgumentNullException` for either of the first two. |
| `const int MaximumLength` | 16 777 215: the most bytes one item holds. The link's `MaxMessageLength` can be less. |
| `static IReadOnlyList<(byte Stream, byte Function)> HandledMessages` | S8F1 and S8F3. |
| `ValueTask<bool> RequestBootProgramAsync(Func<ReadOnlyMemory<byte>, CancellationToken, ValueTask> read, CancellationToken cancellationToken = default)` | S8F1. Awaits `read` once with the program and returns `true`; returns `false`, and does not call `read`, when the reply is empty or has no body. Throws `SecsException` for a reply that is not binary. |
| `ValueTask<bool> RequestExecutiveProgramAsync(Func<ReadOnlyMemory<byte>, CancellationToken, ValueTask> read, CancellationToken cancellationToken = default)` | S8F3, on the same terms. |
| `ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)` | Answers one of `HandledMessages`. A program that is `null`, or too long for the item or the link, is answered with an empty item; too long is logged as an error. A body on the request is not looked at. A request with W=0 asks the source nothing. Any other message is logged and not answered. |

**The memory `read` is given belongs to the reply.** It is valid until the task `read` returned
completes.

## `IControlProgramSource`

| Member | |
| --- | --- |
| `ValueTask<ReadOnlyMemory<byte>?> GetBootProgramAsync(CancellationToken cancellationToken)` | `BPD`. `null` is none. |
| `ValueTask<ReadOnlyMemory<byte>?> GetExecutiveProgramAsync(CancellationToken cancellationToken)` | `EPD`. `null` is none. |

Each is called once per request. The memory is read until the reply is on the wire and never written
to.

## `ControlProgramSource`

`sealed class ControlProgramSource : IControlProgramSource` - gives what it holds.

| Member | |
| --- | --- |
| `ReadOnlyMemory<byte>? BootProgram { get; set; }` | `null` to start with. |
| `ReadOnlyMemory<byte>? ExecutiveProgram { get; set; }` | `null` to start with. |

## Registration

Namespace `Microsoft.Extensions.DependencyInjection`, class
`ControlProgramServiceCollectionExtensions`.

| Method | Registers |
| --- | --- |
| `AddControlPrograms(this ISecsGemBuilder builder)` | An end over a `ControlProgramSource` that holds nothing yet. |
| `AddControlPrograms(this ISecsGemBuilder builder, IControlProgramSource source)` | An end over a source you built. |
| `AddControlPrograms<TSource>(this ISecsGemBuilder builder)` | An end over a source the container builds. |

All three register the `ControlProgramPeer` and declare S8F1 and S8F3, once however often they are
called. The source is added with `TryAdd`, so an `IControlProgramSource` already in the container is
the one used.
