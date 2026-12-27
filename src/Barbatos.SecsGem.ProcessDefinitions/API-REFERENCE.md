# Barbatos.SecsGem.ProcessDefinitions - API reference

Namespace `Barbatos.SecsGem.ProcessDefinitions`, except where noted. Concepts and worked examples
live in [`README.md`](README.md); this page is member-by-member.

- [`PdePeer`](#pdepeer)
- [Directories](#directories)
- [Results](#results)
- [Codes](#codes)
- [`IPdeLibrary` and `IPdeExecutor`](#ipdelibrary-and-ipdeexecutor)
- [Registration](#registration)

## `PdePeer`

`sealed class PdePeer` - either end.

| Member | |
| --- | --- |
| `PdePeer(HsmsConnection connection, IPdeLibrary? library = null, IPdeExecutor? executor = null, ILogger<PdePeer>? logger = null)` | What it is given decides what it answers. |
| `static IReadOnlyList<(byte Stream, byte Function)> HandledMessages` | S19F13 and F19, which every end answers. |
| `static IReadOnlyList<(byte Stream, byte Function)> LibraryMessages` | S19F1, F5, F7, F9 and F11. |
| `static IReadOnlyList<(byte Stream, byte Function)> ExecutorMessages` | S19F3, F15 and F17. |
| `event EventHandler<PdeContainerReportedEventArgs>? Reported` | S19F13. An exception in a handler is logged. |
| `ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)` | Answers one of the messages above. Throws `InvalidOperationException` for one that needs what this end was made without. The token has to be the one the connection gave the handler. |

What it asks. Every method has a `CancellationToken cancellationToken = default` at the end, and
throws `SecsException` for a reply that cannot be read or is about something else.

| Member | |
| --- | --- |
| `ValueTask<PdeListing> ListAsync(PdeQuery query)` | S19F1. |
| `ValueTask<PdeContainer> GetHeadersAsync(IReadOnlyList<string> uids)` | S19F5. |
| `ValueTask<PdeContainer> GetAsync(IReadOnlyList<string> uids)` | S19F7. |
| `ValueTask<PdePermission> RequestToSendAsync(string containerId, ulong size)` | S19F9. |
| `ValueTask SendAsync(string containerId)` | S19F11. |
| `ValueTask ReportAsync(PdeContainerReport report)` | S19F13. Sent by itself for a container that came by S19F11. |
| `ValueTask<IReadOnlyList<PdeOutcome<PdeDeleteStatus>>> DeleteAsync(IReadOnlyList<string> uids)` | S19F3. For a host. |
| `ValueTask<PdeResolution> ResolveAsync(string target, IReadOnlyList<PdeReference>? inputMap = null)` | S19F15. For a host. |
| `ValueTask<PdeVerificationResult> VerifyAsync(PdeVerifyRequest request)` | S19F17. For a host. |
| `ValueTask<PdeGrant> InquireAsync(uint length)` | S19F19. Not needed on HSMS. |

A list of identifiers that is empty, or has an empty one in it, is an `ArgumentException`.

## Directories

| Type | |
| --- | --- |
| `sealed class PdeQuery` | `Conditions`, all of which have to be met, and `Attributes`, what to say about each. `PdeListing Answer(IEnumerable<PdeDescription> elements)` applies it to a list. |
| `sealed class PdeCondition` | `PdeCondition(PdeAttribute attribute, PdeComparison comparison, PdeValue value)`, or with a `string text`. Throws `ArgumentOutOfRangeException` for `MaxAntecedents` and `Checksum`, which cannot be in one. |
| `sealed record PdeAttributeValue(PdeAttribute Attribute, PdeValue Value)` | One attribute and what it says. There is a constructor with a `string text`. |
| `sealed class PdeValue` | A value in any format, copied. `PdeValue(SecsItem value)`, `From(string)`, `From(bool)`; `string? Text`, and `SecsItem CreateItem()`, which the caller disposes. |
| `sealed record PdeDescription(string Uid, IReadOnlyList<PdeAttributeValue> Attributes)` | One element of a directory. `PdeValue? Find(PdeAttribute attribute)`. |
| `sealed class PdeListing` | `Status`, `Text`, `Elements`, `IsSuccessful`; `static Refused(PdeListStatus status, string text = "")`. |

## Results

| Type | |
| --- | --- |
| `sealed record PdeOutcome<TStatus>(string Uid, TStatus Status, string Text = "")` | What became of one element. `IsSuccessful` is that the code is nought. |
| `sealed class PdeContainer` | `string? ContainerId`, `null` when nothing is in one; `Outcomes`; `IsComplete`. |
| `sealed record PdePermission(PdePermissionStatus Status, string Text = "")` | `IsGranted`; `static Granted`. |
| `sealed class PdeContainerReport` | `string? ContainerId`, `byte? Result`, `Elements`; `IsSuccessful` is that there is one and all were taken. |
| `sealed record PdeReceived(string Uid, PdeSendStatus Status = Taken, PdeVerifyStatus Verification = NotVerified, string Text = "")` | One element of a report. |
| `sealed record PdeReference(string Reference, string Resolution)` | What a reference stands for. |
| `sealed class PdeResolution` | `Map`, `Outcomes`; `IsSuccessful` is that none of them went wrong. |
| `sealed class PdeVerifyRequest` | `Target`, `InputMap`, `Verification` (`Complete`), `Depth` (`WithReferences`). |
| `sealed class PdeVerificationResult` | `IsSuccessful`, which is `VERIFYSUCCESS` as it came; `Outcomes`. |
| `sealed class PdeContainerReportedEventArgs : EventArgs` | `Report`. |

## Codes

All are `byte` enums. A code in an answer that has no name is as it came, but for `PdeGrant`, whose
codes from 4 up are reserved and read as `Other`.

| Enum | Item | Members |
| --- | --- | --- |
| `PdeAttribute` | `PDEATTRIBUTE`, `PDEATTRIBUTENAME` | `Name` 1, `GroupId`, `GroupName`, `Description`, `Type`, `Executable`, `MaxAntecedents`, `CreateDate`, `CreateNode`, `Author`, `UserInfo`, `SupplierInfo`, `Checksum` 13 |
| `PdeComparison` | `COMPARISONOPERATOR` | `EqualTo` 0, `NotEqualTo`, `LessThan`, `LessThanOrEqualTo`, `GreaterThan`, `GreaterThanOrEqualTo`, `Contains`, `DoesNotContain` 7 |
| `PdeListStatus` | `DIRRSPSTAT` | `Listed` 0, `BadFilter`, `BadAttribute`, `OtherError` 255 |
| `PdeDeleteStatus` | `DELRSPSTAT` | `Deleted` 0, `NotFound`, `Locked`, `OtherError` 255 |
| `PdeGetStatus` | `GETRSPSTAT` | `Given` 0, `NotFound`, `Locked`, `NotAllowed`, `OtherError` 255 |
| `PdePermissionStatus` | `RTSRSPSTAT` | `Granted` 0, `InsufficientResources`, `ContainerTooLarge`, `InsufficientStorage`, `OtherDenial` 255 |
| `PdeSendStatus` | `SENDRSPSTAT` | `Taken` 0, `InsufficientResources`, `NoMatchingExecutionTarget`, `CannotOverwrite`, `FailedVerification`, `NotAllowed`, `OtherError` 255 |
| `PdeResolveStatus` | `RESPDESTAT` | `Resolved` 0, `InvalidInputMap`, `MapNotFound`, `ResolutionDenied`, `ReferenceNotFound`, `NotFound`, `OtherError` 255 |
| `PdeVerifyStatus` | `VERIFYRSPSTAT` | `Verified` 0, `InvalidInputMap`, `MapNotFound`, `ResolutionDenied`, `ReferenceNotFound`, `NotFound`, `ChecksumError`, `SyntaxError`, `ContentError`, `ExecutionTargetNotMatched`, `OutputParameterError`, `NotVerified` 11, `OtherError` 255 |
| `PdeVerification` | `VERIFYTYPE` | `Checksum` 0, `Complete` 1 |
| `PdeVerificationDepth` | `VERIFYDEPTH` | `TargetOnly` 0, `WithReferences` 1 |
| `PdeGrant` | `GRANT` | `Granted` 0, `Busy`, `NoSpace`, `DuplicateDataId`, `Other` 4 |

## `IPdeLibrary` and `IPdeExecutor`

`interface IPdeLibrary` - the elements an end has.

| Member | |
| --- | --- |
| `ValueTask<PdeListing> ListAsync(PdeQuery query, CancellationToken cancellationToken)` | S19F1. |
| `ValueTask<PdeContainer> GetAsync(IReadOnlyList<string> uids, CancellationToken cancellationToken)` | S19F7. The container has to be where stream 13 finds it when this returns. |
| `ValueTask<PdeContainer> GetHeadersAsync(IReadOnlyList<string> uids, CancellationToken cancellationToken)` | S19F5. |
| `ValueTask<PdePermission> AllowAsync(string containerId, ulong size, CancellationToken cancellationToken)` | S19F9. |
| `ValueTask<PdeContainerReport> TakeAsync(string containerId, CancellationToken cancellationToken)` | S19F11, after it was answered. What it returns is sent as S19F13. |

`interface IPdeExecutor` - what a host can have a machine do.

| Member | |
| --- | --- |
| `ValueTask<IReadOnlyList<PdeOutcome<PdeDeleteStatus>>> DeleteAsync(IReadOnlyList<string> uids, CancellationToken cancellationToken)` | S19F3. |
| `ValueTask<PdeResolution> ResolveAsync(string target, IReadOnlyList<PdeReference> inputMap, CancellationToken cancellationToken)` | S19F15. |
| `ValueTask<PdeVerificationResult> VerifyAsync(PdeVerifyRequest request, CancellationToken cancellationToken)` | S19F17. |

A call that throws is answered as a failure and logged.

## Registration

In `Microsoft.Extensions.DependencyInjection`, `static class ProcessDefinitionServiceCollectionExtensions`:

| Method | Declares |
| --- | --- |
| `AddProcessDefinitions()` | `HandledMessages`, for an end that only asks |
| `AddPdeLibrary(Func<IServiceProvider, IPdeLibrary> library)` | those and `LibraryMessages` |
| `AddPdeExecutor(Func<IServiceProvider, IPdeExecutor> executor)` | those and `ExecutorMessages` |

All three share the one `PdePeer` of the connection. The container disposes what a factory made, and
does not call it when there is one already.
