# Barbatos.SecsGem.Material - API reference

Namespace `Barbatos.SecsGem.Material`, except where noted. Concepts and the provenance note live in
[`README.md`](README.md); this page is member-by-member.

- [`MaterialEquipment`](#materialequipment)
- [`IMaterialSource`](#imaterialsource)
- [`MaterialInMemorySource`](#materialinmemorysource)
- [`MaterialHost`](#materialhost)
- [What stream 3 says](#what-stream-3-says)
- [`MaterialHandoff`](#materialhandoff)
- [`MaterialTransferJobs`](#materialtransferjobs)
- [What a transfer job says](#what-a-transfer-job-says)
- [`MaterialTransferPartner`](#materialtransferpartner)
- [The codes](#the-codes)
- [Registration](#registration)

Every method that waits for a reply throws `SecsException` when the reply cannot be read, and takes a
`CancellationToken` last. The tables leave both out.

## `MaterialEquipment`

`sealed class`. The machine's end of S3F1 to S3F16.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `MaterialEquipment(IMaterialSource source, HsmsConnection connection, ILogger<MaterialEquipment>? logger = null)` | Uses the connection and does not run it. |
| `HandledMessages` | `static IReadOnlyList<(byte Stream, byte Function)>` | S3F1, S3F3, S3F13, S3F15. |
| `HandleAsync` | `ValueTask HandleAsync(SecsTransaction transaction)` | For a router of your own. |
| `ReportFoundAsync` | `ValueTask<MaterialAcknowledgement> ReportFoundAsync(MaterialCount material)` | S3F5. `ArgumentException` for one with a name: the message has no place for it. |
| `ReportLostAsync` | `ValueTask<MaterialAcknowledgement> ReportLostAsync(MaterialCount material)` | S3F7. |
| `EquateAsync` | `ValueTask<MaterialAcknowledgement> EquateAsync(string materialId, string equivalentMaterialId)` | S3F9. |
| `RequestMaterialIdAsync` | `ValueTask<MaterialIdAnswer> RequestMaterialIdAsync(byte portId)` | S3F11. An answer about another port throws. |

## `IMaterialSource`

`interface`. What the machine knows. A host is waiting while one of these runs.

| Member | Signature | Notes |
| --- | --- | --- |
| `GetStatusAsync` | `ValueTask<MaterialStatus> GetStatusAsync(CancellationToken)` | S3F1. |
| `GetTimeToCompletionAsync` | `ValueTask<MaterialCompletion> GetTimeToCompletionAsync(CancellationToken)` | S3F3. |
| `AcceptMaterialIdAsync` | `ValueTask<MaterialIdAcknowledgement> AcceptMaterialIdAsync(byte portId, string materialId, CancellationToken)` | S3F13. An empty name says that there is none. Not called for a message that could not be read. |
| `InquireMultiBlockAsync` | `ValueTask<MaterialGrant> InquireMultiBlockAsync(uint dataId, uint length, CancellationToken)` | S3F15. Not called for a length past four bytes, which is answered with `NoSpace`. |

## `MaterialInMemorySource`

`sealed class : IMaterialSource`. A place holds one entry. Safe to use from any thread.

| Member | Signature | Notes |
| --- | --- | --- |
| `Format` | `MaterialFormat { get; set; }` | `Wafers` by default. |
| `Units` | `string { get; set; }` | Said in place of `Format` when it is not empty. |
| `Grant` | `MaterialGrant { get; set; }` | The answer to S3F15. `Granted` by default. |
| `Count` | `int { get; }` | How many places hold something. |
| `AddPort` | `void AddPort(byte portId, byte location)` | Which place a host's port is. |
| `Load` | `bool Load(byte location, string materialId, byte quantity = 1, uint? timeToCompletion = null)` | `false` when something is there. Without a time it is not in S3F4. |
| `Unload` | `bool Unload(byte location)` | `false` when nothing was there. |
| `Find` | `MaterialAtLocation? Find(byte location)` | |
| `Clear` | `void Clear()` | The ports stay. |

## `MaterialHost`

`sealed class`. The host's end of S3F1 to S3F16.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `MaterialHost(HsmsConnection connection, ILogger<MaterialHost>? logger = null)` | |
| `HandledMessages` | `static IReadOnlyList<(byte Stream, byte Function)>` | S3F5, S3F7, S3F9, S3F11. |
| `HandleAsync` | `ValueTask HandleAsync(SecsTransaction transaction)` | |
| `MaterialFound`, `MaterialLost` | `event EventHandler<MaterialCountEventArgs>?` | S3F5, S3F7. |
| `MaterialEquated` | `event EventHandler<MaterialEquatedEventArgs>?` | S3F9. |
| `AnswerMaterialIdRequest` | `Func<byte, MaterialIdAnswer> { get; set; }` | S3F11. The argument is the port. Refuses by default. |
| `RequestStatusAsync` | `ValueTask<MaterialStatus> RequestStatusAsync()` | S3F1. |
| `RequestTimeToCompletionAsync` | `ValueTask<MaterialCompletion> RequestTimeToCompletionAsync()` | S3F3. |
| `SendMaterialIdAsync` | `ValueTask<MaterialIdAcknowledgement> SendMaterialIdAsync(byte portId, string materialId)` | S3F13. |
| `InquireMultiBlockAsync` | `ValueTask<MaterialGrant> InquireMultiBlockAsync(uint dataId, uint length)` | S3F15. For SECS-I; nothing here asks by itself. |

## What stream 3 says

All `sealed class` with `init` members.

| Type | Members |
| --- | --- |
| `MaterialStatus` | `MaterialFormat? Format`, `string Units`, `IReadOnlyList<MaterialAtLocation> Material` |
| `MaterialAtLocation` | `byte Location`, `byte? Quantity`, `string MaterialId` |
| `MaterialCompletion` | `MaterialFormat? Format`, `string Units`, `IReadOnlyList<MaterialRemaining> Material` |
| `MaterialRemaining` | `uint? TimeToCompletion`, `byte? Quantity`, `string MaterialId` |
| `MaterialCount` | `MaterialFormat? Format`, `string Units`, `byte? Quantity`, `string MaterialId` |
| `MaterialIdAnswer` | `MaterialIdRequestAcknowledgement Acknowledgement`, `string MaterialId` |
| `MaterialCountEventArgs` | `MaterialCount Material`, and a settable `MaterialAcknowledgement Acknowledgement` |
| `MaterialEquatedEventArgs` | `string MaterialId`, `string EquivalentMaterialId`, and a settable `Acknowledgement` |

A quantity or a time that is `null` was not given or could not be read. `Format` is `null` when `Units`
says it, or when nothing does. The name in a `MaterialIdAnswer` is sent and read only with `Accepted`.

## `MaterialHandoff`

`sealed class`. Either end of S4F1 to S4F18.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `MaterialHandoff(HsmsConnection connection, ILogger<MaterialHandoff>? logger = null)` | |
| `HandledMessages` | `static IReadOnlyList<(byte Stream, byte Function)>` | The nine odd functions, S4F1 to S4F17. |
| `HandleAsync` | `ValueTask HandleAsync(SecsTransaction transaction)` | |
| `HandoffReported` | `event EventHandler<MaterialHandoffEventArgs>?` | Every step, those with an answer as well. |
| `AnswerOffer` | `Func<byte, string, MaterialSendAcknowledgement> { get; set; }` | S4F1: the port and the material. `InvalidPort` by default. |
| `AnswerRequest` | `Func<byte, string, MaterialReceiveAcknowledgement> { get; set; }` | S4F17. `InvalidPort` by default. |
| `OfferAsync` | `ValueTask<MaterialSendAcknowledgement> OfferAsync(byte portId, string materialId)` | S4F1. |
| `RequestMaterialAsync` | `ValueTask<MaterialReceiveAcknowledgement> RequestMaterialAsync(byte portId, string materialId)` | S4F17. |
| `ReportAsync` | `ValueTask ReportAsync(MaterialHandoffStep step, byte portId, string materialId)` | The other seven. `ArgumentOutOfRangeException` for one that has an answer. |

`MaterialHandoffEventArgs` has `Step`, `PortId` and `MaterialId`. `MaterialHandoffStep` has the function
numbers as its values: `ReadyToSend` 1, `SendMaterial` 3, `HandshakeComplete` 5, `NotReadyToSend` 7,
`StuckInSender` 9, `StuckInReceiver` 11, `SendIncompleteTimeout` 13, `MaterialReceived` 15 and
`RequestToReceive` 17.

## `MaterialTransferJobs`

`sealed class`. Either end of S4F19 to S4F26. The two send different messages.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `MaterialTransferJobs(HsmsConnection connection, ILogger<MaterialTransferJobs>? logger = null)` | |
| `EquipmentMessages` | `static IReadOnlyList<(byte Stream, byte Function)>` | What a machine answers: S4F19, S4F21, S4F25. |
| `HostMessages` | `static IReadOnlyList<(byte Stream, byte Function)>` | What a host answers: S4F23. |
| `HandleAsync` | `ValueTask HandleAsync(SecsTransaction transaction)` | |

At a host:

| Member | Signature | Notes |
| --- | --- | --- |
| `CreateAsync` | `ValueTask<MaterialTransferJobCreated> CreateAsync(MaterialTransferJobRequest request)` | S4F19. Throws for a job that is accepted and has no id, or not one for each of its transfers. |
| `SendCommandAsync` | `ValueTask<MaterialTransferResult> SendCommandAsync(byte jobId, string command, IReadOnlyList<MaterialCommandParameter>? parameters = null)` | S4F21. |
| `InquireMultiBlockAsync` | `ValueTask<MaterialGrant> InquireMultiBlockAsync(uint dataId, uint length)` | S4F25. |
| `JobAlerted` | `event EventHandler<MaterialTransferJobAlertEventArgs>?` | S4F23. |

At a machine:

| Member | Signature | Notes |
| --- | --- | --- |
| `AnswerCreate` | `Func<MaterialTransferJobRequest, MaterialTransferJobCreated> { get; set; }` | S4F19. Refuses by default. |
| `AnswerCommand` | `Func<byte, string, IReadOnlyList<MaterialCommandParameter>, MaterialTransferResult> { get; set; }` | S4F21. Refuses by default. |
| `AnswerMultiBlockInquiry` | `Func<uint, uint, MaterialGrant> { get; set; }` | S4F25. Grants by default. |
| `AlertAsync` | `ValueTask AlertAsync(byte jobId, string jobName, MaterialTransferJobMilestone milestone, IReadOnlyList<ServiceError>? errors = null)` | S4F23. Any error makes `TRACK` false. |

## What a transfer job says

`MaterialTransfer`, one movement as one machine sees it:

| Member | Item | Notes |
| --- | --- | --- |
| `uint Link` | `TRLINK` | Required. The same in the jobs of both machines. |
| `uint Port` | `TRPORT` | Required. |
| `string ObjectName` | `TROBJNAME` | Required. |
| `uint ObjectType` | `TROBJTYPE` | The numbers are the factory's. |
| `MaterialTransferRole Role` | `TRROLE` | Required. |
| `string Recipe` | `TRRCP` | Not in S4F27. |
| `string PartnerName` | `TRPTNR` | Required. |
| `uint PartnerPort` | `TRPTPORT` | Required. |
| `MaterialTransferDirection Direction` | `TRDIR` | Required. |
| `MaterialTransferType Type` | `TRTYPE` | Required. |
| `uint Location` | `TRLOCATION` | |
| `bool StartsAutomatically` | `TRAUTOSTART` | Not in S4F27. Otherwise the job waits for `STARTHANDOFF`. |

| Type | Members |
| --- | --- |
| `MaterialTransferJobRequest` | `uint? DataId` (nought unless there was an inquiry; `null` when it could not be read), `string JobName`, `IReadOnlyList<MaterialTransfer> Transfers` |
| `MaterialTransferJobCreated` | `bool IsAccepted`, `byte? JobId`, `IReadOnlyList<uint> TransferIds`, `IReadOnlyList<ServiceError> Errors` |
| `MaterialTransferResult` | `bool IsAccepted`, `IReadOnlyList<ServiceError> Errors` |
| `MaterialTransferJobAlertEventArgs` | `byte JobId`, `string JobName`, `MaterialTransferJobMilestone? Milestone`, `byte MilestoneCode`, `bool IsSuccessful`, `IReadOnlyList<ServiceError> Errors` |

`MaterialCommandParameter` is a name and a value: `MaterialCommandParameter(string name, SecsItem value)`,
which copies the value and refuses a list, or `(string name, string value)`. `CreateValue()` makes a new
item, which you dispose. A name that arrived as a number is its digits.

`MaterialTransferCommands` has `Cancel`, `Pause`, `Resume`, `Abort`, `Stop` and `StartHandoff`, as strings.
`ServiceError` and `ServiceErrorCodes` are in `Barbatos.SecsGem.Objects`.

## `MaterialTransferPartner`

`sealed class`. Either of two machines, S4F27 to S4F41. Every method posts and waits for nothing.

| Member | Signature | Notes |
| --- | --- | --- |
| constructor | `MaterialTransferPartner(HsmsConnection connection, ILogger<MaterialTransferPartner>? logger = null)` | |
| `HandledMessages` | `static IReadOnlyList<(byte Stream, byte Function)>` | The eight odd functions, S4F27 to S4F41. |
| `HandleAsync` | `ValueTask HandleAsync(SecsTransaction transaction)` | |
| `PartnerReady` | `event EventHandler<MaterialTransferReadyEventArgs>?` | S4F27: `EquipmentName`, and the `Transfer` as that machine sees it. |
| `NoticeReceived` | `event EventHandler<MaterialTransferNoticeEventArgs>?` | The other seven. |
| `ReportReadyAsync` | `ValueTask ReportReadyAsync(string equipmentName, MaterialTransfer transfer, SecsItem? eleventh = null)` | S4F27. `eleventh` is the entry nobody names; it is taken, so build a new one for each call. |
| `SendCommandAsync` | `ValueTask SendCommandAsync(uint link, uint index, string command, IReadOnlyList<MaterialCommandParameter>? parameters = null)` | S4F29. |
| `ReportCommandCompleteAsync` | `ValueTask ReportCommandCompleteAsync(uint link, uint index, IReadOnlyList<ServiceError>? errors = null)` | S4F31. Any error makes `HOACK` false. |
| `ReportVerifiedAsync` | `ValueTask ReportVerifiedAsync(uint link, IReadOnlyList<ServiceError>? errors = null)` | S4F33. The same. |
| `RequestCancelAsync`, `RequestHaltAsync` | `ValueTask …(uint link)` | S4F35, S4F39. |
| `AnswerCancelAsync` | `ValueTask AnswerCancelAsync(uint link, MaterialTransferCancelAcknowledgement acknowledgement)` | S4F37. |
| `AnswerHaltAsync` | `ValueTask AnswerHaltAsync(uint link, MaterialTransferHaltAcknowledgement acknowledgement)` | S4F41. |

`MaterialTransferNoticeEventArgs` has the `Notice` and the `Link`, and what that message has:

| `Notice` | Function | Beside it |
| --- | --- | --- |
| `Command` | 29 | `uint? Index`, `string Command`, `IReadOnlyList<MaterialCommandParameter> Parameters` |
| `CommandComplete` | 31 | `Index`, `bool? IsSuccessful`, `IReadOnlyList<ServiceError> Errors` |
| `Verified` | 33 | `IsSuccessful`, `Errors` |
| `CancelRequest` | 35 | |
| `CancelAnswer` | 37 | `MaterialTransferCancelAcknowledgement? CancelAcknowledgement` |
| `HaltRequest` | 39 | |
| `HaltAnswer` | 41 | `MaterialTransferHaltAcknowledgement? HaltAcknowledgement` |

## The codes

`Other` is read, for a code the table does not have or reserves, and is not one to send.

| Enum | Item | Members |
| --- | --- | --- |
| `MaterialFormat` | `MF` | `Wafers` 1, `Cassettes` 2, `Die` 3, `Boats` 4, `Ingots` 5, `Leadframes` 6, `Lots` 7, `Magazines` 8, `Packages` 9, `Plates` 10, `Tubes` 11, `Waterframes` 12, `Carriers` 13, `Substrates` 14, `Other` 15 |
| `MaterialAcknowledgement` | `ACKC3` | `Accepted` 0, `Denied` 1 and up |
| `MaterialGrant` | `GRANT` | `Granted` 0, `Busy` 1, `NoSpace` 2, `DuplicateDataId` 3, `Other` 4 |
| `MaterialIdRequestAcknowledgement` | `MIDRA` | `Accepted` 0, `Rejected` 1, `WillBeSent` 2, `Other` 3 |
| `MaterialIdAcknowledgement` | `MIDAC` | `Accepted` 0, `InvalidPort` 1, `MaterialNotPresent` 2, `Other` 3 |
| `MaterialSendAcknowledgement` | `RSACK` | `Accepted` 0, `InvalidPort` 1, `PortOccupied` 2, `Busy` 3, `Other` 4 |
| `MaterialReceiveAcknowledgement` | `RRACK` | `Accepted` 0, `InvalidPort` 1, `PortNotOccupied` 2, `Busy` 3, `Other` 4 |
| `MaterialTransferRole` | `TRROLE` | `Primary` 1, `Secondary` 2 |
| `MaterialTransferDirection` | `TRDIR` | `Send` 1, `Receive` 2 |
| `MaterialTransferType` | `TRTYPE` | `Active` 1, `Passive` 2 |
| `MaterialTransferJobMilestone` | `TRJOBMS` | `Started` 1, `Completed` 2 |
| `MaterialTransferCancelAcknowledgement` | `HOCANCELACK` | `Accepted` 0, `UnknownLink` 1, `AlreadyStarted` 2, `Other` 3 |
| `MaterialTransferHaltAcknowledgement` | `HOHALTACK` | `Accepted` 0, `UnknownLink` 1, `Other` 2 |

## Registration

Namespace `Microsoft.Extensions.DependencyInjection`. Each registers a singleton and a handler for every
primary that end answers, and calling one twice is the same as calling it once.

| Method | Adds |
| --- | --- |
| `AddMaterialEquipment()` | `MaterialEquipment` over a `MaterialInMemorySource`, unless there is an `IMaterialSource` |
| `AddMaterialEquipment<TSource>()` | the same, over yours |
| `AddMaterialHost()` | `MaterialHost` |
| `AddMaterialHandoff()` | `MaterialHandoff`, at either end |
| `AddMaterialTransferJobs()` | `MaterialTransferJobs`, for a machine |
| `AddMaterialTransferJobHost()` | `MaterialTransferJobs`, for a host |
| `AddMaterialTransferPartner()` | `MaterialTransferPartner`, on the link to the other machine |
