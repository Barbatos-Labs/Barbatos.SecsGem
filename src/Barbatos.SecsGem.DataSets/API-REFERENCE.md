# Barbatos.SecsGem.DataSets - API reference

Namespace `Barbatos.SecsGem.DataSets`, except where noted. Concepts and worked examples live in
[`README.md`](README.md); this page is member-by-member.

- [`DataSetPeer`](#datasetpeer)
- [`DataSetReader`](#datasetreader)
- [`DataSetOptions`](#datasetoptions)
- [`DataSet`, `DataSetDescription` and
  `DataSetContent`](#dataset-datasetdescription-and-datasetcontent)
- [Codes](#codes)
- [Results and events](#results-and-events)
- [`IDataSetStore`](#idatasetstore)
- [`DataSetInMemoryStore`](#datasetinmemorystore)
- [`DataSetFileStore`](#datasetfilestore)
- [`DataTablePeer`](#datatablepeer)
- [Tables](#tables)
- [`IDataTableService`](#idatatableservice)
- [Registration](#registration)

## `DataSetPeer`

`sealed class DataSetPeer` - either end.

| Member | |
| --- | --- |
| `DataSetPeer(HsmsConnection connection, IDataSetStore store, DataSetOptions? options = null, TimeProvider? timeProvider = null, ILogger<DataSetPeer>? logger = null)` | |
| `static IReadOnlyList<(byte Stream, byte Function)> HandledMessages` | S7F37, F39, F41 and F43; S13F1, F3, F5, F7 and F9. |
| `ValueTask<DataSetResult> ReceiveAsync(string name, DataSetKind kind = Data, CancellationToken cancellationToken = default)` | S13F3, S13F5 until the end, and S13F7. `kind` is only what the result is to say. Asks again after `TryLater`. Gives the data set to the caller, not to the store. |
| `ValueTask<DataSetOpening> OpenAsync(string name, uint checkpoint = 0, CancellationToken cancellationToken = default)` | S13F3. |
| `ValueTask<DataSetAcknowledgement> OfferAsync(string name, CancellationToken cancellationToken = default)` | S13F1. The other end then reads it with messages of its own. |
| `ValueTask<LargeProcessProgramAcknowledgement> OfferProgramAsync(string name, DataSetKind kind = ProcessProgram, CancellationToken cancellationToken = default)` | S7F37, or S7F39 for a formatted one. Throws `ArgumentOutOfRangeException` for `Data`. |
| `ValueTask<LargeProcessProgramAcknowledgement> RequestProgramAsync(string name, DataSetKind kind = ProcessProgram, CancellationToken cancellationToken = default)` | S7F41, or S7F43. After a yes, `ReceiveAsync` reads it. |
| `ValueTask ResetAsync(CancellationToken cancellationToken = default)` | S13F9. Both ends close what the other has open and give up what they are fetching. |
| `event EventHandler<DataSetClosedEventArgs>? Closed` | Something the other end had open here is closed. |
| `event EventHandler<DataSetReceivedEventArgs>? Received` | A data set the other end offered has been fetched, or not. |
| `ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)` | Answers one of `HandledMessages`. A body that cannot be read is logged and refused with the code of the field. S13F3 and S13F5 that expect no reply are ignored. |

All that ask throw `SecsException` for a reply that cannot be read, or that names another handle or
data set. A refusal may leave them out. A handler of an event that throws is logged, and stops
nothing.

## `DataSetReader`

`sealed class DataSetReader : IAsyncDisposable` - a data set of the other end, open. One read at a
time.

| Member | |
| --- | --- |
| `uint Handle` | `HANDLE`, which this end chose. |
| `string Name`, `DataSetRecordType RecordType` | |
| `uint RecordLength` | `RECLEN`: for records, how long the longest is. What it means for a stream is not printed. |
| `ValueTask<DataSetBlock> ReadAsync(CancellationToken cancellationToken = default)` | S13F5. Throws `ObjectDisposedException` once it is closed. |
| `ValueTask<DataSetAcknowledgement> CloseAsync(CancellationToken cancellationToken = default)` | S13F7, once. |
| `ValueTask DisposeAsync()` | The same, and it does not throw: a close that failed is logged. |

## `DataSetOptions`

`sealed class DataSetOptions`. Every setter throws `ArgumentOutOfRangeException` for a value that
makes no sense.

| Member | |
| --- | --- |
| `int ReadLength` | 16 384. |
| `int MaximumReadLength` | 65 536, from 1 to that. |
| `long MaximumLength` | 134 217 728. |
| `int MaximumOpen` | 16. |
| `int MaximumOpenPerDataSet` | 4. |
| `TimeSpan OpenTimeout` | One minute. Looked at when the next message about a data set arrives. |
| `int MaximumRetries` | 10. |
| `TimeSpan RetryDelay` | One second. |

## `DataSet`, `DataSetDescription` and `DataSetContent`

| Member | |
| --- | --- |
| `sealed class DataSet`: `required string Name`, `DataSetKind Kind`, `required DataSetContent Content` | |
| `DataSet.Description` | The same without the content. |
| `sealed record DataSetDescription`: `required string Name`, `DataSetKind Kind`, `DataSetRecordType RecordType`, `long Length` | |

`sealed class DataSetContent` - bytes that do not change, in chunks of 65 536.

| Member | |
| --- | --- |
| `static DataSetContent Empty` | |
| `static DataSetContent From(ReadOnlySpan<byte> bytes)` | A stream. Copies them. |
| `static DataSetContent FromText(string text)` | A stream, in UTF-8. |
| `static DataSetContent FromRecords(IEnumerable<ReadOnlyMemory<byte>> records)`, `FromRecords(IEnumerable<string> records)` | Records; text in UTF-8. |
| `static ValueTask<DataSetContent> ReadFromAsync(Stream source, CancellationToken cancellationToken = default)` | To the end of the stream, which is left open. |
| `DataSetRecordType RecordType` | |
| `long Length` | |
| `int RecordCount` | Nought for a stream. |
| `int RecordLength` | How long the longest record is. |
| `IReadOnlyList<ReadOnlyMemory<byte>> Chunks` | The bytes in order. |
| `int GetRecordLength(int index)`, `void CopyRecordTo(int index, Span<byte> destination)`, `string GetRecordText(int index)` | One record. |
| `ValueTask WriteToAsync(Stream destination, CancellationToken cancellationToken = default)`, `void CopyTo(Span<byte> destination)`, `string GetText()` | All of it, without the boundaries. |

## Codes

| Enum | Item | |
| --- | --- | --- |
| `DataSetKind : byte` | none | `Data` 0, `ProcessProgram` 1, `FormattedProcessProgram` 2 |
| `DataSetRecordType : byte` | `RTYPE` | `Stream` 0, `Discrete` 1 |
| `DataSetAcknowledgement : byte` | `ACKC13` | `Accepted` 0, `TryLater` 1, `UnknownDataSet` 2, `IllegalCheckpoint` 3, `TooManyOpen` 4, `OpenTooManyTimes` 5, `NotOpen` 6, `CannotContinue` 7, `EndOfData` 8, `HandleInUse` 9, `PendingTransaction` 10, `Other` 11 |
| `LargeProcessProgramAcknowledgement : byte` | `ACKC7` | `Accepted` 0, `PermissionNotGranted` 1, `LengthError` 2, `MatrixOverflow` 3, `ProgramNotFound` 4, `ModeUnsupported` 5, `WillBePerformedLater` 6, `Other` 7 |
| `DataTableCommand : byte` | `TBLCMD` | `CompleteTable` 0, `AddRows` 1, `AppendColumns` 2, `ReplaceRows` 3, `ReplaceColumns` 4 |

A reserved code that arrives is read as `Other`.

## Results and events

| Type | Members |
| --- | --- |
| `DataSetResult` | `DataSetAcknowledgement Acknowledgement`, `bool IsAccepted`, `DataSet? DataSet`; `static Found(DataSet dataSet)`, `static Refused(DataSetAcknowledgement acknowledgement)` |
| `DataSetOpening` | `Acknowledgement`, `bool IsAccepted`, `DataSetReader? Reader` |
| `DataSetBlock` | `Acknowledgement`; `bool IsAccepted`, also at the end; `bool IsEnd`; `uint? Checkpoint`, `null` when it could not be read; `DataSetContent Content` |
| `DataSetClosedEventArgs` | `string Name`; `bool IsComplete`, whether the reader was told that there is no more before it closed it |
| `DataSetReceivedEventArgs` | `string Name`, `DataSetKind Kind`, `bool IsSaved`, `DataSetAcknowledgement Acknowledgement`, `Exception? Error` |

## `IDataSetStore`

What an end has. A method that throws is answered `CannotContinue`, or `PermissionNotGranted` in
stream 7, and logged.

| Member | |
| --- | --- |
| `ValueTask<DataSetResult> GetAsync(string name, CancellationToken cancellationToken)` | S13F3. |
| `ValueTask<DataSetAcknowledgement> InquireAsync(string name, CancellationToken cancellationToken)` | S13F1. After `Accepted`, and nothing else, this end fetches it. |
| `ValueTask<LargeProcessProgramAcknowledgement> InquireProgramAsync(string name, DataSetKind kind, CancellationToken cancellationToken)` | S7F37 and S7F39. The same. |
| `ValueTask<LargeProcessProgramAcknowledgement> PrepareProgramAsync(string name, DataSetKind kind, CancellationToken cancellationToken)` | S7F41 and S7F43. After a yes `GetAsync` has to give it. |
| `ValueTask SaveAsync(DataSet dataSet, CancellationToken cancellationToken)` | It has arrived. What is thrown goes to `Received`. |

## `DataSetInMemoryStore`

`sealed class DataSetInMemoryStore : IDataSetStore`

| Member | |
| --- | --- |
| `int MaximumDataSets { get; init; }` | 1000. |
| `bool AcceptsOffers { get; init; }` | `true`. |
| `IReadOnlyList<DataSetDescription> List()` | |
| `void Put(DataSet dataSet)` | Replaces one of the same name. Throws `InvalidOperationException` when there is no room. |
| `bool Delete(string name)` | |

## `DataSetFileStore`

`sealed class DataSetFileStore : IDataSetStore, IDisposable`

| Member | |
| --- | --- |
| `const string RecordExtension` | `.dataset` |
| `DataSetFileStore(string directory, ILogger<DataSetFileStore>? logger = null)` | Makes the directory, and reads what is there. A file it cannot read is left where it is. |
| `string Directory` | |
| `int MaximumDataSets { get; init; }`, `bool AcceptsOffers { get; init; }` | 1000 and `true`. |
| `ValueTask<IReadOnlyList<DataSetDescription>> ListAsync(CancellationToken cancellationToken = default)` | |
| `ValueTask PutAsync(DataSet dataSet, CancellationToken cancellationToken = default)` | Replaces one of the same name. Throws `InvalidOperationException` when there is no room, and `IOException` when the disk refuses. |
| `ValueTask<bool> DeleteAsync(string name, CancellationToken cancellationToken = default)` | Throws `IOException` when the file cannot be deleted; the data set is then still there. |

## `DataTablePeer`

`sealed class DataTablePeer` - either end.

| Member | |
| --- | --- |
| `DataTablePeer(HsmsConnection connection, IDataTableService? tables = null, ILogger<DataTablePeer>? logger = null)` | Without tables it only asks. |
| `static IReadOnlyList<(byte Stream, byte Function)> HandledMessages` | S13F11, F13 and F15. |
| `ValueTask<DataTableReply> SendAsync(DataTableTransfer transfer, CancellationToken cancellationToken = default)` | S13F13. The items are disposed with the message. |
| `ValueTask<DataTableReply> RequestAsync(DataTableRequest request, Action<DataTable> read, CancellationToken cancellationToken = default)` | S13F15. `read` is called for a table that was given, and its items are gone when it returns. |
| `ValueTask<ObjectServiceGrant> InquireAsync(uint dataId, uint length, string objectSpecification = "", CancellationToken cancellationToken = default)` | S13F11. HSMS does not need it. |
| `ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)` | Answers one of `HandledMessages`. Throws `InvalidOperationException` without tables. S13F15 that expects no reply is ignored. |

All that ask throw `SecsException` for a reply that cannot be read, or a table other than the one
asked for.

## Tables

| Type | Members |
| --- | --- |
| `DataTable` | `required string Type` (`TBLTYP`), `required string Id` (`TBLID`), `IReadOnlyList<ObjectAttribute> Attributes`, `IReadOnlyList<string> Columns` (`COLHDR`), `IReadOnlyList<IReadOnlyList<SecsItem>> Rows` (`TBLELT`) |
| `DataTableTransfer` | `required DataTable Table`, `DataTableCommand Command`, `string ObjectSpecification` (`OBJSPEC`), `uint? DataId`: received, `null` when it was no number that fits |
| `DataTableRequest` | `required string Type`, `required string Id`, `DataTableCommand Command`, `IReadOnlyList<string> Columns` and `IReadOnlyList<SecsItem> Keys`, none of which is all of them, `string ObjectSpecification`, `uint? DataId` |
| `DataTableReply` | `required bool IsAccepted` (`TBLACK`), `IReadOnlyList<ServiceError> Errors`; `static Accepted`, `static Refused(params ServiceError[] errors)` |
| `DataTableResult` | `DataTable? Table`, `DataTableReply Reply`; `static Found(DataTable table)`, `static Refused(params ServiceError[] errors)` |

## `IDataTableService`

The tables an end has. A method that throws is answered as a failure, and logged. The items a method
is given are gone when it has completed.

| Member | |
| --- | --- |
| `ValueTask<ObjectServiceGrant> InquireAsync(uint dataId, string objectSpecification, uint length, CancellationToken cancellationToken)` | S13F11. |
| `ValueTask<DataTableReply> ReceiveAsync(DataTableTransfer transfer, CancellationToken cancellationToken)` | S13F13. |
| `ValueTask<DataTableResult> GetAsync(DataTableRequest request, CancellationToken cancellationToken)` | S13F15. |

## Registration

`static class DataSetServiceCollectionExtensions`, namespace
`Microsoft.Extensions.DependencyInjection`. A host and a machine add the same thing.

| Member | |
| --- | --- |
| `AddDataSets(IDataSetStore store, Action<DataSetOptions>? configure = null)` | Registers a `DataSetPeer`, and declares its messages. Whoever made the store disposes it. |
| `AddDataSets(Func<IServiceProvider, IDataSetStore> store, Action<DataSetOptions>? configure = null)` | The same over a store the container makes and disposes. |
| `AddDataTables()` | Registers a `DataTablePeer` that only asks, and declares nothing. |
| `AddDataTables(IDataTableService tables)`, `AddDataTables(Func<IServiceProvider, IDataTableService> tables)` | One that answers as well. |
