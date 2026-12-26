# Barbatos.SecsGem.Subsystems - API reference

Namespace `Barbatos.SecsGem.Subsystems`, except where noted. Concepts and worked examples live in
[`README.md`](README.md); this page is member-by-member.

- [`SubsystemHost`](#subsystemhost)
- [`SubsystemEquipment`](#subsystemequipment)
- [`ISubsystemService`](#isubsystemservice)
- [`SubsystemInMemoryService`](#subsysteminmemoryservice)
- [`SubsystemResult`](#subsystemresult)
- [`SubsystemStatus`](#subsystemstatus)
- [`SubsystemCommand`](#subsystemcommand)
- [Requests and answers](#requests-and-answers)
- [Registration](#registration)

## `SubsystemHost`

`sealed class SubsystemHost` - the end that asks. It answers nothing.

| Member | |
| --- | --- |
| `SubsystemHost(HsmsConnection connection)` | |
| `ValueTask<SubsystemReply> ReadAttributesAsync(string targetId, IReadOnlyList<string> attributeIds, Action<IReadOnlyList<SecsItem>> read, CancellationToken cancellationToken = default)` | S18F1. Calls `read` once with the values while the reply is alive, and only when the result is `Normal`. No names is every attribute. Throws when there are names and another number of values. |
| `ValueTask<SubsystemReply> WriteAttributesAsync(string targetId, IReadOnlyList<SubsystemAttribute> attributes, CancellationToken cancellationToken = default)` | S18F3. |
| `ValueTask<SubsystemData> ReadDataAsync(SubsystemDataRequest request, CancellationToken cancellationToken = default)` | S18F5. |
| `ValueTask<SubsystemReply> WriteDataAsync(SubsystemDataWrite write, CancellationToken cancellationToken = default)` | S18F7. |
| `ValueTask<SubsystemIdentifier> ReadIdAsync(string targetId, CancellationToken cancellationToken = default)` | S18F9. |
| `ValueTask<SubsystemReply> WriteIdAsync(string targetId, string id, CancellationToken cancellationToken = default)` | S18F11. |
| `ValueTask<SubsystemReply> CommandAsync(SubsystemCommand command, CancellationToken cancellationToken = default)` | S18F13. |
| `ValueTask<SubsystemCodeCondition> ReadCodeConditionAsync(string targetId, CancellationToken cancellationToken = default)` | S18F15. |

All of them throw `SecsException` for a reply that cannot be read, for an `SSACK` that is none of
the five, and for a `Normal` answer that names another target. A refusal may name any target. What a
refusal carries in place of data or an identifier is not looked at.

## `SubsystemEquipment`

`sealed class SubsystemEquipment` - the subsystem's end. It sends no primary.

| Member | |
| --- | --- |
| `SubsystemEquipment(ISubsystemService service, ILogger<SubsystemEquipment>? logger = null)` | |
| `static IReadOnlyList<(byte Stream, byte Function)> HandledMessages` | Eight: S18F1, F3, F5, F7, F9, F11, F13 and F15. |
| `ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)` | Answers one of `HandledMessages`. A body that cannot be read is logged and answered `CE`, and the service is not called. A request with W=0 is carried out and not answered. Any other message is logged and not answered. |

## `ISubsystemService`

What answers. Each method is called once for each request, while the host waits.

| Member | |
| --- | --- |
| `ValueTask<SubsystemAttributeValues> ReadAttributesAsync(string targetId, IReadOnlyList<string> attributeIds, CancellationToken cancellationToken)` | S18F1. No names is every attribute. |
| `ValueTask<SubsystemReply> WriteAttributesAsync(string targetId, IReadOnlyList<SubsystemAttribute> attributes, CancellationToken cancellationToken)` | S18F3. One result for all of them. |
| `ValueTask<SubsystemData> ReadDataAsync(SubsystemDataRequest request, CancellationToken cancellationToken)` | S18F5. |
| `ValueTask<SubsystemReply> WriteDataAsync(SubsystemDataWrite write, CancellationToken cancellationToken)` | S18F7. |
| `ValueTask<SubsystemIdentifier> ReadIdAsync(string targetId, CancellationToken cancellationToken)` | S18F9. |
| `ValueTask<SubsystemReply> WriteIdAsync(string targetId, string id, CancellationToken cancellationToken)` | S18F11. |
| `ValueTask<SubsystemReply> CommandAsync(SubsystemCommand command, CancellationToken cancellationToken)` | S18F13. |
| `ValueTask<SubsystemCodeCondition> ReadCodeConditionAsync(string targetId, CancellationToken cancellationToken)` | S18F15. |

## `SubsystemInMemoryService`

`sealed class SubsystemInMemoryService : ISubsystemService` - a reader made of memory. Safe to use
from several threads.

| Member | |
| --- | --- |
| `Func<SubsystemCommand, SubsystemReply?>? AnswerCommand { get; set; }` | Every command but `GetStatus`, for a target there is. Called outside the lock. `null`, either way, is `CE`. A `Normal` answer with no status is sent with the target's. |
| `SubsystemInMemoryService AddTarget(string targetId, SubsystemStatus? status = null)` | Returns itself. The status is `NE`, `0`, `IDLE`, `IDLE` unless given. Throws `ArgumentException` for a second of one name. |
| `void SetStatus(string targetId, SubsystemStatus status)` | |
| `void SetAttribute(string targetId, string name, string value, bool isReadOnly = true)` | |
| `string? Attribute(string targetId, string name)` | `null` when there is none. |
| `void SetId(string targetId, string? id)` | `null` is that there is no tag. |
| `string? Id(string targetId)` | |
| `void SetData(string targetId, string segment, ReadOnlyMemory<byte> data)` | The length of the data is the segment's. Throws `ArgumentException` for an empty name. |
| `byte[]? Data(string targetId, string segment)` | A copy. |
| `void SetCodeCondition(string targetId, IReadOnlyList<string>? conditions)` | `null`, as it starts, is that the target reads no 2D codes. |

The setters throw `KeyNotFoundException` when there is no such target. To a host, a target,
attribute or segment there is none of is `CE`, as are a write of a read-only attribute, a length
beyond the segment and data of another length than was said. A head with no tag is `TE`. Attributes
are written all or none. A length of nought is the whole segment, as no length is.

## `SubsystemResult`

`SSACK`: `Normal` (`NO`), `ExecutionError` (`EE`), `CommunicationError` (`CE`), `HardwareError`
(`HE`), `TagError` (`TE`).

## `SubsystemStatus`

`sealed class SubsystemStatus` - the list of `STATUS`.

| Member | |
| --- | --- |
| `SubsystemStatus(params string[] values)`, `SubsystemStatus(IReadOnlyList<string> values)` | Copies them. |
| `static SubsystemStatus None` | An empty list. |
| `IReadOnlyList<string> Values` | As sent. |
| `string? Maintenance`, `Alarm`, `Operational`, `Head` | The first four entries, or `null` for one that was not sent. |

## `SubsystemCommand`

`sealed class SubsystemCommand`

| Member | |
| --- | --- |
| `required string TargetId` | `TARGETID`. |
| `required string Name` | `SSCMD`. |
| `IReadOnlyList<SecsItem> Parameters` | `CPVAL`, by place. Disposed with the message. A parameter that is a list is refused with `CE`. |
| `static SubsystemCommand ChangeState(string targetId, string state)` | |
| `static SubsystemCommand GetStatus(string targetId)`, `PerformDiagnostics(string targetId)`, `Reset(string targetId)` | |
| `const string ChangeStateName`, `GetStatusName`, `PerformDiagnosticsName`, `ResetName` | `ChangeState`, `GetStatus`, `PerformDiagnostics`, `Reset`. |
| `const string Operating`, `Maintenance` | `OP`, `MT`. |

## Requests and answers

| Type | Members |
| --- | --- |
| `SubsystemReply` | `required SubsystemResult Result`, `SubsystemStatus Status`, `bool IsNormal`; `static Done(SubsystemStatus? status = null)`, `static Refused(SubsystemResult result)` |
| `SubsystemAttribute` | `required string Name`, `required SecsItem Value`; `static Of(string name, string value)` |
| `SubsystemAttributeValues` | `required SubsystemResult Result`, `IReadOnlyList<SecsItem> Values`, `SubsystemStatus Status`. The values are disposed with the reply. |
| `SubsystemDataRequest` | `required string TargetId`, `string Segment`, `uint? Length`. An empty segment is all of them; a `null` length is all of the segment. |
| `SubsystemDataWrite` | The same, and `required ReadOnlyMemory<byte> Data`. |
| `SubsystemData` | `required SubsystemResult Result`, `ReadOnlyMemory<byte> Data`, `SubsystemStatus Status` |
| `SubsystemIdentifier` | `required SubsystemResult Result`, `string Id`, `SubsystemStatus Status` |
| `SubsystemCodeCondition` | The same, and `IReadOnlyList<string> Conditions`. |

`Id` is as it was sent, spaces at its end included.

## Registration

Namespace `Microsoft.Extensions.DependencyInjection`, class `SubsystemServiceCollectionExtensions`.

| Method | Registers |
| --- | --- |
| `AddSubsystemHost(this ISecsGemBuilder builder)` | `SubsystemHost`. It declares no message. |
| `AddSubsystemEquipment(this ISecsGemBuilder builder, ISubsystemService service)` | `SubsystemEquipment` over a service you built. |
| `AddSubsystemEquipment<TService>(this ISecsGemBuilder builder)` | `SubsystemEquipment` over a service the container builds. |

The last two declare the eight primaries, once however often they are called. The service is added
with `TryAdd`, so an `ISubsystemService` already in the container is the one used.
