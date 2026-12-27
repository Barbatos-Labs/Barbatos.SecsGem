# Barbatos.SecsGem.Gem - API reference

Namespace `Barbatos.SecsGem.Gem`, except where noted. Concepts and worked examples live in
[`README.md`](README.md); this page is member-by-member.

- [The equipment](#the-equipment)
  - [`GemEquipment`](#gemequipment)
- [State models](#state-models)
  - [`GemCommunicationState`](#gemcommunicationstate)
  - [`GemControlState`](#gemcontrolstate)
  - [`GemControlStateEvents`](#gemcontrolstateevents)
  - [`GemSpoolEvents`](#gemspoolevents)
  - [`GemCommunicationStateChangedEventArgs`](#gemcommunicationstatechangedeventargs)
  - [`GemControlStateChangedEventArgs`](#gemcontrolstatechangedeventargs)
- [The object model](#the-object-model)
  - [`GemEquipmentModel`](#gemequipmentmodel)
  - [`GemEquipmentModelBuilder`](#gemequipmentmodelbuilder)
  - [`GemStandardVariable`](#gemstandardvariable)
  - [`GemStandardConstant`](#gemstandardconstant)
  - [`GemProcessProgramChange`](#gemprocessprogramchange)
  - [`GemVariable`](#gemvariable)
  - [`GemVariableKind`](#gemvariablekind)
  - [`GemEquipmentConstant`](#gemequipmentconstant)
  - [`GemCollectionEvent`](#gemcollectionevent)
  - [`GemReport`](#gemreport)
  - [`GemAlarm`](#gemalarm)
- [Remote commands](#remote-commands)
  - [`GemRemoteCommandHandler`](#gemremotecommandhandler)
  - [`GemRemoteCommandContext`](#gemremotecommandcontext)
  - [`GemRemoteCommand`](#gemremotecommand)
- [Resets](#resets)
  - [`GemResetHandler`](#gemresethandler)
  - [`GemReset`](#gemreset)
- [Spooling](#spooling)
  - [On `GemEquipment`](#on-gemequipment)
  - [`GemSpoolState`](#gemspoolstate)
  - [`GemSpoolOverflowPolicy`](#gemspooloverflowpolicy)
  - [`GemSpooledDataRequest` / `GemSpooledDataAcknowledgement`](#gemspooleddatarequest--gemspooleddataacknowledgement)
  - [`GemSpooledMessage`](#gemspooledmessage)
  - [`IGemSpool`](#igemspool)
  - [`GemInMemorySpool`](#geminmemoryspool)
  - [`GemFileSpool`](#gemfilespool)
  - [`AddGemFileSpooling`](#addgemfilespooling)
  - [What the equipment does with a durable spool](#what-the-equipment-does-with-a-durable-spool)
  - [`AddGemSpooling`](#addgemspooling)
- [Limits monitoring](#limits-monitoring)
  - [`GemVariableLimit`](#gemvariablelimit)
  - [`GemVariableLimitDefinition`](#gemvariablelimitdefinition)
  - [`GemVariableLimitReply`](#gemvariablelimitreply)
  - [`GemVariableLimitAttributes`](#gemvariablelimitattributes)
  - [`GemLimitsCrossedEventArgs`](#gemlimitscrossedeventargs)
  - [`AddGemLimits`](#addgemlimits)
- [Trace data collection](#trace-data-collection)
  - [`GemTraceRequest`](#gemtracerequest)
  - [`GemTraceAcknowledgement`](#gemtraceacknowledgement)
  - [`AddGemTraces`](#addgemtraces)
- [Data reports and traces of them](#data-reports-and-traces-of-them)
  - [`GemReportTrace`](#gemreporttrace)
  - [`GemReportResult` and `GemReportListResult`](#gemreportresult-and-gemreportlistresult)
  - [`GemReceivedTraceReport`](#gemreceivedtracereport)
  - [`GemReportErrors`](#gemreporterrors)
  - [`AddGemDataReports`](#addgemdatareports)
- [Terminal services](#terminal-services)
  - [`IGemTerminal`](#igemterminal)
  - [`GemTerminalMessage`](#gemterminalmessage)
  - [`GemTerminalAcknowledgement`](#gemterminalacknowledgement)
  - [`GemInMemoryTerminal`](#geminmemoryterminal)
  - [`AddGemTerminal`](#addgemterminal)
- [Process programs](#process-programs)
  - [`GemHostProcessPrograms`](#gemhostprocessprograms)
  - [`IGemProcessProgramStore`](#igemprocessprogramstore)
  - [`GemInMemoryProcessProgramStore`](#geminmemoryprocessprogramstore)
  - [`GemFileServiceProgramStore`](#gemfileserviceprogramstore)
  - [`GemFileProcessProgramStore`](#gemfileprocessprogramstore)
  - [`GemFileFormattedProcessProgramStore`](#gemfileformattedprocessprogramstore)
  - [`IGemFormattedProcessProgramStore`](#igemformattedprocessprogramstore)
  - [`GemInMemoryFormattedProcessProgramStore`](#geminmemoryformattedprocessprogramstore)
  - [`GemFormattedProcessProgram`](#gemformattedprocessprogram)
  - [`GemProcessProgramCommand`](#gemprocessprogramcommand)
  - [`GemProcessParameter`](#gemprocessparameter)
  - [`GemProcessCapabilities`](#gemprocesscapabilities)
  - [`GemProcessCommandSpecification`](#gemprocesscommandspecification)
  - [`GemProcessParameterSpecification`](#gemprocessparameterspecification)
  - [`IGemProcessProgramVerifier`](#igemprocessprogramverifier)
  - [`GemCapabilityVerifier`](#gemcapabilityverifier)
  - [`GemProcessProgramVerification`](#gemprocessprogramverification)
  - [`GemProcessProgramErrorCode`](#gemprocessprogramerrorcode)
  - [`GemProcessProgramAvailability`](#gemprocessprogramavailability)
  - [`IGemProcessMatrix`](#igemprocessmatrix)
  - [`GemInMemoryProcessMatrix`](#geminmemoryprocessmatrix)
  - [`GemFileProcessMatrix`](#gemfileprocessmatrix)
  - [`GemProcessMatrixEntry`](#gemprocessmatrixentry)
  - [`GemMaterialProcessProgram`](#gemmaterialprocessprogram)
  - [`GemProcessProgramGrant`](#gemprocessprogramgrant)
  - [`GemProcessProgramAcknowledgement`](#gemprocessprogramacknowledgement)
- [The host side](#the-host-side)
  - [`GemHost`](#gemhost)
  - [`GemHostOptions`](#gemhostoptions)
  - [`GemEquipmentIdentity`](#gemequipmentidentity)
  - [`GemVariableDescription`](#gemvariabledescription)
  - [`GemConstantDescription`](#gemconstantdescription)
  - [`GemAlarmReport`](#gemalarmreport)
  - [`GemReceivedReport`](#gemreceivedreport)
  - [Event arguments](#event-arguments)
- [Acknowledgement codes](#acknowledgement-codes)
- [Options](#options)
  - [`GemOptions`](#gemoptions)
  - [`GemOptionsValidator`](#gemoptionsvalidator)
- [Hosting](#hosting)
  - [`AddGemEquipment`](#addgemequipment)
  - [`AddGemProcessPrograms`](#addgemprocessprograms)
  - [`AddGemFileProcessPrograms`](#addgemfileprocessprograms)
  - [`AddGemFileFormattedProcessPrograms`](#addgemfileformattedprocessprograms)
  - [`AddGemProcessMatrix`](#addgemprocessmatrix)
  - [`AddGemServicePrograms`](#addgemserviceprograms)
  - [`AddGemFileServicePrograms`](#addgemfileserviceprograms)
  - [`AddGemFormattedProcessPrograms`](#addgemformattedprocessprograms)
  - [`AddGemProcessCapabilities`](#addgemprocesscapabilities)
  - [`AddGemProcessProgramVerifier`](#addgemprocessprogramverifier)
  - [`AddGemHost`](#addgemhost)
  - [`AddGemHostProcessPrograms`](#addgemhostprocessprograms)

---

## The equipment

### `GemEquipment`

`public sealed class GemEquipment : IAsyncDisposable`

Both state models, the standard message set, and the reporting that hangs off them. One instance
sits on one `HsmsConnection`; it does not run the connection, it uses it.

| Member | Signature | Notes |
| --- | --- | --- |
| ctor | `GemEquipment(GemOptions options, GemEquipmentModel model, HsmsConnection connection, TimeProvider? timeProvider = null, ILogger<GemEquipment>? logger = null, IGemProcessProgramStore? processPrograms = null, IGemSpool? spool = null, IGemFormattedProcessProgramStore? formattedProcessPrograms = null, IGemTerminal? terminal = null, IGemServiceProgramStore? servicePrograms = null, IGemProcessMatrix? processMatrix = null, IGemProcessProgramVerifier? processProgramVerifier = null, GemProcessCapabilities? processCapabilities = null)` | `null` provider means `TimeProvider.System`; `null` logger discards diagnostics. The rest are the opt-in capabilities, and `null` in each leaves its messages undeclared rather than declared and refused. |
| `HandledMessages` | `static IReadOnlyList<(byte Stream, byte Function)> { get; }` | The **thirty-nine** core pairs, a figure `GemHostTests` asserts. Registering them is how the equipment declares its capability - see below. |
| `ProcessProgramMessages` | `static IReadOnlyList<(byte Stream, byte Function)> { get; }` | S7F1, S7F3 and S7F5, the messages of an unformatted program, registered only when a store for them is configured. Kept separate so that equipment with no recipes answers S9F3 for stream 7 rather than refusing each message in turn. |
| `SharedProcessProgramMessages` | `static IReadOnlyList<(byte Stream, byte Function)> { get; }` | S7F17, S7F19 and S7F33, about a program of either kind. Registered with either store, and the handlers look in both. |
| `FormattedProcessProgramMessages` | `static IReadOnlyList<(byte Stream, byte Function)> { get; }` | S7F23 and S7F25, registered only when a formatted store is configured. |
| `ProcessProgramVerificationMessages` | `static IReadOnlyList<(byte Stream, byte Function)> { get; }` | S7F31, registered only with an `IGemProcessProgramVerifier`. Needs no store: the program is checked and not kept. |
| `ProcessCapabilitiesMessages` | `static IReadOnlyList<(byte Stream, byte Function)> { get; }` | S7F21, registered only with a `GemProcessCapabilities`. |
| `ProcessMatrixMessages` | `static IReadOnlyList<(byte Stream, byte Function)> { get; }` | S7F7, S7F9, S7F11, S7F13, S7F15 and S7F35, registered only when there is an `IGemProcessMatrix`. |
| `SpoolMessages` | `static IReadOnlyList<(byte Stream, byte Function)> { get; }` | S6F23, S2F43 and S2F59, registered only when a spool is configured. Equipment that does not spool answers S9F5 rather than RSDA 1 - "I do not do that" and "no, not now" are different answers to a host deciding whether to wait. |
| `SpoolableMessages` | `static IReadOnlyList<(byte Stream, byte Function)> { get; }` | The ten messages that *get* spooled, where `SpoolMessages` is the three a host sends about spooling. The list exists because S2F43 lets a host name a whole stream, and that has to mean something concrete. Everything on it is news rather than a question, which is the rule for membership: a grant nobody is there to give is not permission and is never held. |
| `ServiceProgramMessages` | `static IReadOnlyList<(byte Stream, byte Function)> { get; }` | S2F1 to S2F11, registered only when a service program store is configured. **S9F5 and not S9F3**, which is how this differs from stream 7: stream 2 is understood by every piece of GEM equipment, so the refusal names the function rather than the stream. |
| `UnrecognizedMessages` | `IReadOnlyList<GemTerminalMessage> { get; }` | The host's messages a terminal accepted and no operator has recognised, oldest first. One for each terminal at most, and one broadcast. Not kept past a restart. |
| `RecognizeMessageAsync` | `ValueTask<bool> RecognizeMessageAsync(byte terminalId = 0, CancellationToken cancellationToken = default)` | An operator has seen what is on that terminal, a broadcast included. Reports `MessageRecognitionEvent`. `false` when there was nothing, or no report went out. |
| `ReportConstantChangeAsync` | `ValueTask<bool> ReportConstantChangeAsync(uint constantId, CancellationToken cancellationToken = default)` | An operator has changed an equipment constant. Reports `ConstantChangeEvent`. Throws `ArgumentException` for one the model has not got. |
| `ReportProcessProgramChangeAsync` | `ValueTask<bool> ReportProcessProgramChangeAsync(string id, GemProcessProgramChange change, CancellationToken cancellationToken = default)` | An operator has created, edited or deleted a process program. Reports `ProcessProgramChangeEvent`. |
| `TerminalMessages` | `static IReadOnlyList<(byte Stream, byte Function)> { get; }` | S10F3, S10F5 and S10F9, registered only when a terminal is configured. Not S10F1, which the equipment sends; not S10F7, which the catalogue flags as representative and which ACKC10 2 already says. |
| `CheckLimitsAsync` | `ValueTask<bool> CheckLimitsAsync(uint variableId, CancellationToken cancellationToken = default)` | E30 limits monitoring: checks a variable against the limits a host set, and reports a crossing. Called by the application when a value changes - see [Limits monitoring](#limits-monitoring). |
| `SendTerminalRequestAsync` | `ValueTask<GemTerminalAcknowledgement?> SendTerminalRequestAsync(string text, byte terminalId = 0, CancellationToken cancellationToken = default)` | S10F1: something an operator typed. `null` when there was nobody to tell - **not spooled**, because a prompt for a person at the host is worthless an hour later. Needs no `IGemTerminal`. |
| `RunAsync` | `Task RunAsync(CancellationToken cancellationToken = default)` | Drives the state models. Run it **alongside** `HsmsConnection.RunAsync`, not instead of it. Throws `InvalidOperationException` on a second call. |
| `HandleAsync` | `ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)` | Handles one inbound primary. Wired to every pair in `HandledMessages`. |
| `Model` | `GemEquipmentModel { get; }` | |
| `CommunicationState` | `GemCommunicationState { get; }` | |
| `ControlState` | `GemControlState { get; }` | Starts as `DefaultControlState`. A link that goes and comes back does not move it. |
| `PreviousControlState` | `GemControlState? { get; }` | The one before, `AttemptOnline` included. `null` when it has not changed yet. |
| `IsOnline` | `bool { get; }` | `OnlineLocal` or `OnlineRemote`. Off-line, the connection aborts all but S1F13 and S1F17, and nothing is reported or spooled. |
| `IsCommunicating` | `bool { get; }` | Whether application messages may flow. **Not** the same as `HsmsConnection.IsSelected`. |
| `IsOnlineRemote` | `bool { get; }` | Whether the host may send remote commands. |
| `HostProcessPrograms` | `GemHostProcessPrograms { get; }` | The process programs the host keeps, as this machine asks for them. Needs no store here - see [`GemHostProcessPrograms`](#gemhostprocessprograms). |
| `IsAlarmSet` | `bool IsAlarmSet(ulong alarmId)` | Whether an alarm is in alarm **right now**. Not the same question as `GemEquipmentModel.IsAlarmEnabled`, which is whether the host wants to hear about it. S5F6 reports this one in ALCD's top bit, and it is tracked even while nothing can be reported - the machine is in alarm whether or not there is a host to tell. |
| `Now` | `DateTime { get; }` | The time this equipment reports, including the offset a host's time gave it, by S2F31 or `SynchronizeClockAsync`. Never the operating system clock. |
| `TriggerEventAsync` | `ValueTask<bool> TriggerEventAsync(uint eventId, CancellationToken cancellationToken = default)` | Reports a collection event. `false` when the event is unknown, disabled, or there is nobody to tell. |
| `SetAlarmAsync` | `ValueTask<bool> SetAlarmAsync(ulong alarmId, CancellationToken cancellationToken = default)` | S5F1 with ALCD bit 7 set, then the linked set event. |
| `ClearAlarmAsync` | `ValueTask<bool> ClearAlarmAsync(ulong alarmId, CancellationToken cancellationToken = default)` | The same with the bit clear, then the linked clear event. |
| `PostExceptionAsync` | `ValueTask<bool> PostExceptionAsync(string exceptionId, string type, string message, IReadOnlyList<string> recoveries, CancellationToken cancellationToken = default)` | S5F9: `EXID`, `EXTYPE`, `EXMESSAGE` and each `EXRECVRA` the host may ask for, timestamped from `Now`. Text rather than an identifier into a table, because stream 5 has no exception namelist. Spooled like a report - nothing will repeat it. `false` means nothing reached the host, kept or not; `SpoolCountActual` separates the two. An overload without `recoveries` offers none. |
| `ClearExceptionAsync` | `ValueTask<bool> ClearExceptionAsync(string exceptionId, string type, string message, CancellationToken cancellationToken = default)` | S5F11: the condition has gone. Spooled. |
| `NotifyExceptionRecoveryCompleteAsync` | `ValueTask<bool> NotifyExceptionRecoveryCompleteAsync(string exceptionId, GemExceptionRecoveryResult result, CancellationToken cancellationToken = default)` | S5F15: a recovery is over, and how it went. Over is not gone: a recovery that failed leaves the exception standing. Spooled. |
| `AnswerExceptionRecovery` | `Func<string, string, GemExceptionRecoveryResult> { get; set; }` | What S5F14 says to a host asking for a recovery, given the `EXID` and the `EXRECVRA`. Start it and answer; S5F15 says how it ended. **Refuses by default** with `ERRCODE` 38. Not asked about a request that names nothing (13), and a handler that throws is a refusal (32770). |
| `AnswerExceptionAbort` | `Func<string, GemExceptionRecoveryResult> { get; set; }` | What S5F18 says. **Refuses by default** with `ERRCODE` 40: this one stops something the machine is in the middle of, so a machine nobody told how to abort a recovery cannot abort one. |
| `AnswerInitiateProcessing` | `Func<GemProcessingRequest, GemRemoteCommandAcknowledgement> { get; set; }` | What S2F28 says, given the place, the program and the material. Never called for a request with a field this end cannot read. **Refuses by default**, with `CannotPerformNow`, for `AnswerExceptionAbort`'s reason: starting processing is the machine doing something, and answering nought would tell a host material was being processed when nothing was. |
| `AnswerMultiBlockInquiry` | `Func<uint, uint, GemGrant> { get; set; }` | What S2F40 says, given `DATAID` and `DATALENGTH`. **Grants by default**, the opposite way round and deliberately: a handshake whose only purpose is to let this end refuse should not refuse by silence. **Not asked** about a `DATAID` no `U4` holds (`DuplicateOrInvalid`) or a `DATALENGTH` no `U4` holds (`NoSpace`): neither is clamped onto 4294967295 any more. |
| `AnswerMaterialTransferStatus` | `Func<GemMaterialTransferStatus> { get; set; }` | What S1F10 reports. **A machine without material ports by default**, which goes out as an empty list; the row has no acknowledgement code. A delegate rather than a model entry because `TSIP` and `TSOP` are not variables: no `SVID` names them, S1F11 does not list them and S2F33 cannot report them. |
| `ProcessCapabilities` | `GemProcessCapabilities? { get; }` | What S7F22 answers with, or `null` when this machine does not say. Given to the constructor. |
| `SpooledMessages` | `IReadOnlyCollection<(byte Stream, byte Function)> { get; }` | What is held for a host that is away: every spoolable message until a host sends S2F43 or the machine chooses. A message that is not in it is dropped, and the drop is logged. |
| `SelectSpooledMessages` | `void SelectSpooledMessages(IEnumerable<(byte Stream, byte Function)> messages)` | The machine's own selection, for a starting point or for putting back what a host chose before a restart. Replaces the whole of it. Throws `ArgumentException` for one that is not in `SpoolableMessages`. |
| `LimitsCrossed` | `event EventHandler<GemLimitsCrossedEventArgs>` | Raised before the crossing is reported, whether or not a host is there. For setting the data values a report on the event carries. |
| `ReportMultiBlockNotAllowedAsync` | `ValueTask<bool> ReportMultiBlockNotAllowedAsync(byte terminalId = 0, CancellationToken cancellationToken = default)` | S10F7: this terminal cannot show the several blocks of an S10F5. No reply, no `IGemTerminal` needed, and **not spooled**. |
| `TriggerEventAsync` | `ValueTask<bool> TriggerEventAsync(uint eventId, IReadOnlyDictionary<uint, Func<SecsItem>> values, CancellationToken cancellationToken = default)` | The same, with values that belong to this occurrence, by `VID`, in place of what those variables read. Read before the call returns, and only for a variable that is in the report. `ArgumentException` for a `VID` the model does not have. |
| `SendDiscreteVariableDataAsync` | `ValueTask<bool> SendDiscreteVariableDataAsync(uint eventId, CancellationToken cancellationToken = default)` | S6F3 with the event's linked reports: each `RPTID` is a `DSID`, and each value stands beside its variable's name. Under the conditions `TriggerEventAsync` has. |
| `SendDiscreteVariableDataAsync` | `ValueTask<bool> SendDiscreteVariableDataAsync(GemDiscreteData data, CancellationToken cancellationToken = default)` | S6F3 with groups the machine makes up. **Consumes the values**, sent or not. |
| `SendFormattedVariableDataAsync` | `ValueTask<bool> SendFormattedVariableDataAsync(byte formCode, GemDiscreteData data, CancellationToken cancellationToken = default)` | S6F9: the same without the names, and `PFCD` in front to say which value is which. **Consumes the values**. |
| `AnswerDataTransfer` | `Func<uint, GemDiscreteData?> { get; set; }` | What S6F8 answers for a `DATAID`. `null`, the default, is a list of nothing. Return fresh items: the reply consumes them. |
| `InquireMultiBlockAsync` | `ValueTask<GemMultiBlockGrant> InquireMultiBlockAsync(uint length, CancellationToken cancellationToken = default)` | S6F5, answered by S6F6's `GRANT6`. **Never spooled**: a question, not news. With no link it answers `NoSpace`, the table having no code for "nobody was listening" and `Busy` inviting a pointless retry. Sends nothing afterwards and measures nothing - how much fits in a block is the link's business and whether a report is worth the round trip is the application's. `DATALENGTH` is passed through as given; the reference records no units for it. |
| `ReportProcessProgramVerificationAsync` | `ValueTask<bool> ReportProcessProgramVerificationAsync(GemProcessProgramVerification verification, CancellationToken cancellationToken = default)` | S7F27, for something found at another time than after an S7F23 or an S7F31, which are reported by themselves. `true` when the host confirmed it. **Not spooled**: a held result is about a program that may have been replaced since. |
| `InquireProcessProgramVerificationAsync` | `ValueTask<GemProcessProgramGrant> InquireProcessProgramVerificationAsync(uint length, CancellationToken cancellationToken = default)` | S7F29, whether a long S7F27 may be sent. `Busy` when the link is down, `WillNotAccept` for an answer without a code. HSMS has no blocks, so the report above does not ask first. |
| `SynchronizeClockAsync` | `ValueTask<bool> SynchronizeClockAsync(CancellationToken cancellationToken = default)` | S2F17 to the host, and the `TIME` of its S2F18 becomes `Now`. `false`, with the clock as it was, when there is nobody to ask or the answer carries no time this end can read. **Not spooled**, and not subject to `AcceptHostClockSet`. |
| `GoOnlineAsync` | `ValueTask<bool> GoOnlineAsync(bool remote = true, CancellationToken cancellationToken = default)` | The operator's switch. From `EquipmentOffline` it goes to `AttemptOnline` and sends S1F1: S1F2 is on-line, anything else is `FailedOnlineControlState` and `false`. From `HostOffline` it asks nothing and returns `false`. On-line it moves between local and remote, with or without a host. Cancelling ends an attempt as a refusal does, and throws. |
| `GoOffline` | `bool GoOffline()` | The operator's switch. From `HostOffline` it takes away the host's way back. `false` when already there, and while an S1F1 waits for its answer. |
| `CommunicationStateChanged` | `event EventHandler<GemCommunicationStateChangedEventArgs>?` | Raised on the thread that made the transition. Keep handlers short. |
| `EventOccurred` | `event EventHandler<GemEventOccurredEventArgs>?` | A collection event has happened, with `EventId`. Raised for one the host has disabled, off-line and with nobody there too, and not for a CEID the machine does not have. Before the report goes out, so a slow handler holds it up. A handler that throws is logged, and the host is told all the same. The spool's own events are raised while the spool is held: do not wait for a report in that handler. |
| `ConstantsChanged` | `event EventHandler<GemConstantsChangedEventArgs>?` | A host has set equipment constants. Once for each S2F15 that was accepted and named any, before the S2F16, with `ConstantIds`: each ECID once, in the host's order. For saving them. A handler that throws is logged, and the host is told that they are set. |
| `ControlStateChanged` | `event EventHandler<GemControlStateChangedEventArgs>?` | As above. For a host's S1F15 or S1F17, after the answer; always before the report of `AddControlStateEvents` is built. |
| `DisposeAsync` | `ValueTask DisposeAsync()` | Stops the retry timer. **Does not** dispose the connection, which it does not own. |

**What `HandledMessages` contains.** All of it is for a machine that is on-line. Off-line, S1F13 and
S1F17 are answered and everything else gets function 0 of its stream.

| S/F | Message | Answered with |
| --- | --- | --- |
| S1F1 | Are You There | S1F2 - identity |
| S1F3 | Selected Equipment Status Request | S1F4 |
| S1F5 | Formatted Status Request | S1F6 - the form's `SV` values, or a zero-length list for no such form |
| S1F7 | Fixed Form Request | S1F8 - an `SVNAME` beside every `SV`, nested per entry |
| S1F9 | Material Transfer Status Request | S1F10 - `TSIP` and `TSOP`, a byte each, or an empty list for a machine without material ports |
| S1F11 | Status Variable Namelist Request | S1F12 - SVID, SVNAME, UNITS |
| S1F13 | Establish Communications Request | S1F14 (COMMACK) |
| S1F15 | Request Off-Line | S1F16 (OFLACK), then the event of `AddControlStateEvents` |
| S1F17 | Request On-Line | S1F18 (ONLACK): 0 from `HostOffline`, 1 from the other off-line states, 2 on-line. Then the event |
| S1F21 | Data Variable Namelist Request | S1F22 - VID, DVVALNAME, UNITS. Data variables only: a status variable asked for here comes back named nothing, like any identifier the machine has not got |
| S1F23 | Collection Event Namelist Request | S1F24 - CEID, CENAME and the variables the event is about. The machine's own description, not the host's current report links |
| S2F13 | Equipment Constant Request | S2F14 |
| S2F15 | New Equipment Constant Send | S2F16 (EAC) |
| S2F17 | Date and Time Request | S2F18 |
| S2F19 | Reset/Initialize Send | S2F20 (`RAC`). Denied unless the code was declared with `AddReset`, and an accepted reset is performed only once the reply has gone out |
| S2F29 | Equipment Constant Namelist Request | S2F30 - ECID, ECNAME, ECMIN, ECMAX, ECDEF, UNITS |
| S2F31 | Date and Time Set Request | S2F32 (TIACK) |
| S2F33 | Define Report | S2F34 (DRACK) |
| S2F35 | Link Event Report | S2F36 (LRACK) |
| S2F37 | Enable/Disable Event Report | S2F38 (ERACK) |
| S2F51 | Request Report Identifiers | S2F52 - every `RPTID`, ascending |
| S2F53 | Request Report Definitions | S2F54 - `RPTID` and its `VID`s. An unknown report has none |
| S2F55 | Request Event Report Links | S2F56 - `CEID`, `CENAME` and its `RPTID`s in the order they are sent. An unknown event has an empty name and none |
| S2F57 | Request Enabled Events | S2F58 - every enabled `CEID`, ascending |
| S2F21 | Remote Command - the one with no parameters | S2F22 (CMDA). Same command table and same control-state rule as S2F41; seven codes narrowed onto three |
| S2F27 | Initiate Processing Request | S2F28 (`CMDA`) - through `AnswerInitiateProcessing`, which refuses by default |
| S2F39 | Multi-block Inquire | S2F40 (`GRANT`) - through `AnswerMultiBlockInquiry`, which grants by default; a number no `U4` holds is refused without asking it |
| S2F25 | Loopback Diagnostic Request | S2F26 - the body echoed |
| S2F41 | Host Command Send | S2F42 (HCACK, and the parameters refused). A pair that cannot be read - no value, more than one, a name that is not text, a name given twice - refuses the command with HCACK 3 and a `CPNAME`/`CPACK` entry for it (3, 3, 1 with the name echoed, 2); the handler is never run with fewer parameters than the host sent |
| S5F3 | Enable/Disable Alarm Send | S5F4 (ACKC5) |
| S5F5 | List Alarms Request | S5F6 - ALCD, ALID, ALTX. The ALIDs are **one item**, a vector, and a zero-length one asks for all; a list of them is read too |
| S5F7 | List Enabled Alarm Request | S5F8 - the enabled subset, same shape as S5F6 |
| S5F13 | Exception Recover Request | S5F14 - `EXID` and `{ACKA,{ERRCODE,ERRTEXT}}`, answered through `AnswerExceptionRecovery`, which **refuses by default** |
| S5F17 | Exception Recovery Abort Request | S5F18, the same body, answered through `AnswerExceptionAbort`, which **refuses by default** |
| S6F15 | Event Report Request | S6F16 - the event's reports, **even when the event is disabled** |
| S6F19 | Individual Report Request | S6F20 - one report's values |
| S6F7 | Data Transfer Request | S6F8 - `DATAID`, `CEID` and named groups of values, from `AnswerDataTransfer` |
| S6F17 | Annotated Event Report Request | S6F18 - what S6F16 carries, each value beside its `VID` |
| S6F21 | Annotated Individual Report Request | S6F22 - one report's values, each beside its `VID` |

`GemHostTests` asserts the count and nothing asserts this table: read it against `HandledMessages`
itself.

Four details in the discovery messages are decisions rather than transcription:

- **An unknown identifier still gets an entry.** S1F12 and S2F30 answer with the identifier the
  host asked about and empty names, rather than dropping it, so the reply stays aligned with the
  request. So do S1F22 and S1F24, and all four echo it **as itself**, a `U8` where no `U4` holds
  it - it used to be clamped onto 4294967295, an identifier the host may have asked about too.
- **An element that is not an identifier keeps its place too**, as a zero-length item - a
  zero-length `U4`, text that is not digits, a number no `U4` holds. It used to be dropped, and a
  list of one such element was then the empty list, which asks for everything. Every request row
  that reads a list keeps its length now: S1F3, S1F11, S1F21, S1F23, S2F13, S2F29, S2F47 and S5F5
  answer it in place, and S2F33, S2F35, S2F37, S2F43 and S7F17 refuse it, because each of those
  reads the empty list as "delete" or "all of them". The single-identifier rows - S6F7, S6F15,
  S6F17, S6F19, S6F21 - answer an unreadable one as an identifier the machine does not have, and
  never as zero. `GemListPositionTests` sends each shape.
- **An undocumented bound is empty text, not a zero.** `ECMIN`, `ECMAX` and `ECDEF` come
  from optional delegates on `GemEquipmentConstant`; where there is none, S2F30 says so. "No
  documented bound" and "the bound is zero" are different answers, and a host acting on the second
  would refuse values the machine accepts.
- **S6F15 answers a disabled event.** S2F37 governs what the equipment sends on its own; a host
  asking directly has already said it wants this one now.

S5F8 uses the same three-element shape as S5F6 - the enabled subset of the same listing - so a host
that can parse one needs no second parser. The reference table lists only ALID there, which would
have made the two replies gratuitously different.

Registering the list is not a convenience. The routing table is also the declaration of what an
entity understands, which is what lets the connection answer S9F5 for an unknown function in a
known stream and S9F3 for a stream that is not there at all.

**What it sends**

| S/F | When | Waits for |
| --- | --- | --- |
| S1F13 | The link reaches Selected, and on each retry, off-line as well | S1F14, under T3 |
| S6F11, S6F13 or S6F3 | The control state changed, or a first host is there, and `AddControlStateEvents` was called | As below |
| S6F11, S6F13 or S6F3 | The spool became active, was emptied, or could not be sent, and `AddSpoolEvents` was called | As below |
| S6F11, S6F13 or S6F3 | `RecognizeMessageAsync`, `ReportConstantChangeAsync` or `ReportProcessProgramChangeAsync`, when the model has the event for it | As below |
| S6F11, S6F13 or S6F3 | `TriggerEventAsync`, when the event is enabled: `EventReportForm` says which | S6F12, S6F14 or S6F4, when `EventReportsExpectReply` |
| S6F3 | `SendDiscreteVariableDataAsync`, under the same two gates | S6F4, when `EventReportsExpectReply` |
| S6F9 | `SendFormattedVariableDataAsync`, under the same two gates | S6F10, when `EventReportsExpectReply` |
| S6F5 | `InquireMultiBlockAsync` | S6F6, always - the answer is the point |
| S5F1 | `SetAlarmAsync` / `ClearAlarmAsync`, when the alarm is enabled | S5F2, when `AlarmReportsExpectReply` |
| S5F9 | `PostExceptionAsync` | S5F10, a header, when `ExceptionPostsExpectReply` |
| S5F11 | `ClearExceptionAsync` | S5F12, a header, under the same option |
| S5F15 | `NotifyExceptionRecoveryCompleteAsync` | S5F16, a header, under the same option |
| S7F27 | After each S7F23 stored and each S7F31 accepted, when there is a verifier; or `ReportProcessProgramVerificationAsync` | S7F28, always - a header |
| S7F29 | `InquireProcessProgramVerificationAsync` | S7F30, always |

---

## State models

### `GemCommunicationState`

`public enum GemCommunicationState`

| Member | Meaning |
| --- | --- |
| `Disabled` | Switched off. No S1F13 goes out; one that arrives is denied. |
| `WaitingForAcknowledge` | S1F13 is out and unanswered. E30's WAIT CRA. |
| `WaitingToRetry` | Enabled and not communicating: waiting out the retry interval, or waiting for a link. |
| `Communicating` | Both sides have agreed. Application messages may flow. |

E30 nests these - DISABLED, or ENABLED with NOT COMMUNICATING and COMMUNICATING under it. This
enum flattens the leaves, because a flat state is one a caller can switch on and a nested one is
three questions.

### `GemControlState`

`public enum GemControlState`

| Member | Meaning |
| --- | --- |
| `EquipmentOffline` = 1 | Off-line by the equipment's own decision. S1F17 is refused. |
| `AttemptOnline` = 2 | Off-line, and asking the host with S1F1. A machine that starts here waits for its first host. |
| `HostOffline` = 3 | Off-line because the host asked with S1F15, or did not agree to on-line. S1F17 is accepted. |
| `OnlineLocal` = 4 | On-line, control at the machine. The host may read, not command. |
| `OnlineRemote` = 5 | On-line, control at the host. Remote commands are accepted. |

`EquipmentOffline` and `HostOffline` both take no part and are **not** the same state. An
implementation that collapses them cannot tell an operator why the machine will not take orders.
The numbers are those of the `CONTROLSTATE` variable.

### `GemControlStateEvents`

`public sealed record GemControlStateEvents(uint Offline, uint Local, uint Remote)`

The CEIDs given to `GemEquipmentModelBuilder.AddControlStateEvents`. Both off-line states report the
one event.

### `GemSpoolEvents`

`public sealed record GemSpoolEvents(uint Activated, uint Deactivated, uint TransmitFailure)`

The CEIDs given to `GemEquipmentModelBuilder.AddSpoolEvents`. See [Spooling](#spooling) for when each
is reported.

### `GemCommunicationStateChangedEventArgs`

`public sealed class GemCommunicationStateChangedEventArgs : EventArgs`

| Member | Signature |
| --- | --- |
| ctor | `GemCommunicationStateChangedEventArgs(GemCommunicationState previous, GemCommunicationState current, string? reason = null)` |
| `Previous` / `Current` | `GemCommunicationState { get; }` |
| `Reason` | `string? { get; }` |
| `ToString()` | `override string` - for example `WaitingForAcknowledge -> Communicating (S1F14 COMMACK=0)` |

### `GemControlStateChangedEventArgs`

`public sealed class GemControlStateChangedEventArgs : EventArgs`

The same shape over `GemControlState`.

---

## The object model

### `GemEquipmentModel`

`public sealed class GemEquipmentModel`

What the equipment publishes, plus the link state the host configures at run time. Built through
`GemEquipmentModelBuilder`; the constructor is internal.

| Member | Signature | Notes |
| --- | --- | --- |
| `Variables` | `IReadOnlyDictionary<uint, GemVariable> { get; }` | |
| `Constants` | `IReadOnlyDictionary<uint, GemEquipmentConstant> { get; }` | |
| `Events` | `IReadOnlyDictionary<uint, GemCollectionEvent> { get; }` | |
| `Alarms` | `IReadOnlyDictionary<ulong, GemAlarm> { get; }` | |
| `RemoteCommands` | `IReadOnlyDictionary<string, GemRemoteCommand> { get; }` | Ordinal comparison. |
| `Resets` | `IReadOnlyDictionary<byte, GemReset> { get; }` | What each code S2F19 can carry selects. The machine's own, like a status form: a re-establish does not clear it. |
| `DefinedReports` | `IReadOnlyCollection<uint> { get; }` | |
| `VariablesForReport` | `IReadOnlyList<uint> VariablesForReport(uint reportId)` | Empty when not defined. |
| `ReportsForEvent` | `IReadOnlyList<uint> ReportsForEvent(uint eventId)` | Empty when nothing is linked. |
| `ControlStateEvents` | `GemControlStateEvents? { get; }` | The events the machine reports its control state with, or `null` when it reports none. They are in `Events` as well. |
| `MessageRecognitionEvent`, `ConstantChangeEvent`, `ProcessProgramChangeEvent` | `uint? { get; }` | The CEIDs for what an operator does, each `null` when there is none. They are in `Events` as well. |
| `SpoolEvents` | `GemSpoolEvents? { get; }` | The events the machine reports its spooling with, or `null` when it reports none. They are in `Events` as well. |
| `IsEventEnabled` | `bool IsEventEnabled(uint eventId)` | |
| `IsAlarmEnabled` | `bool IsAlarmEnabled(ulong alarmId)` | |
| `Reset` | `void Reset()` | Back to what the model was built with. Called when communication is re-established. |
| `DefineReports` | `GemDefineReportAcknowledgement DefineReports(IReadOnlyList<(uint ReportId, IReadOnlyList<uint> VariableIds)> definitions)` | S2F33. Empty list deletes every report **and** every link; an entry with no variables deletes that one - so the wire refuses an S2F33 whose `VID` list holds an element it cannot read (DRACK 2) or a number no `U4` holds (DRACK 4) before it gets here, rather than handing this an empty list. |
| `LinkEventReports` | `GemLinkReportAcknowledgement LinkEventReports(IReadOnlyList<(uint EventId, IReadOnlyList<uint> ReportIds)> links)` | S2F35. Empty list deletes every link; an entry with no reports deletes that event's. The same guard on the wire: LRACK 2 or 5. |
| `DeleteReport` | `bool DeleteReport(uint reportId)` | S17F3, one at a time. Deletes its links too. False when it is not defined. |
| `LinkReports` | `uint LinkReports(uint eventId, IReadOnlyList<uint> reportIds)` | S17F9. Adds to the reports the event has, all or none, and answers with one of `GemReportErrors`. |
| `UnlinkReport` | `uint UnlinkReport(uint eventId, uint reportId)` | S17F11. |
| `SetEventsEnabled` | `GemEnableEventAcknowledgement SetEventsEnabled(IReadOnlyList<uint> eventIds, bool enabled)` | S2F37. Empty list means every event - and only the host's own empty list reaches it that way: an unreadable `CEID` is ERACK 1 on the wire. |
| `SetAlarmEnabled` | `GemAlarmAcknowledgement SetAlarmEnabled(ulong alarmId, bool enabled)` | S5F3. Zero means every alarm. |

Reads are lock-free: the mutable state is one immutable value, replaced rather than edited, so an
event firing while the host redefines reports sees the old set or the new one and never half of
each.

Writes validate the whole batch before publishing any of it. **A rejected batch changes nothing**,
because a host told DRACK 4 is entitled to assume its definition was rejected in full.

### `GemEquipmentModelBuilder`

`public sealed class GemEquipmentModelBuilder`

| Member | Signature | Notes |
| --- | --- | --- |
| `AddStatusVariable` | `GemEquipmentModelBuilder AddStatusVariable(uint id, string name, Func<SecsItem> read, string units = "", uint? limitEventId = null, double? limitMinimum = null, double? limitMaximum = null)` | Readable with S1F3. With a `limitEventId` a host can set limits on it, inside `limitMinimum` and `limitMaximum` when they are given. |
| `AddDataVariable` | `GemEquipmentModelBuilder AddDataVariable(uint id, string name, Func<SecsItem> read, string units = "")` | Meaningful only inside its event's report. |
| `AddDataVariable` | `GemEquipmentModelBuilder AddDataVariable(uint id, string name, string units = "")` | Has a value only where `TriggerEventAsync` was given one, and is an empty list anywhere else. |
| `AddStandardVariable` | `GemEquipmentModelBuilder AddStandardVariable(uint id, GemStandardVariable variable, string? name = null)` | A status variable the equipment reads from itself. Without a name it has the one GEM gives it. It cannot be read before a `GemEquipment` has the model. |
| `AddVariable` | `GemEquipmentModelBuilder AddVariable(GemVariable variable)` | |
| `AddConstant` | `GemEquipmentModelBuilder AddConstant(GemEquipmentConstant constant)` | |
| `AddStandardConstant` | `GemEquipmentModelBuilder AddStandardConstant(uint id, GemStandardConstant constant, string? name = null, Func<SecsItem>? defaultValue = null)` | A constant the equipment reads and sets itself. Without a name it has the one GEM gives it, and without a default S2F30 has empty text for it. `GemEquipment` throws `ArgumentException` for one of the three about the spool when it has no spool. |
| `AddEvent` | `GemEquipmentModelBuilder AddEvent(uint id, string name, bool enabledByDefault = true)` | |
| `AddControlStateEvents` | `GemEquipmentModelBuilder AddControlStateEvents(uint offline, uint local, uint remote, bool enabledByDefault = true)` | Adds three events and has the equipment trigger them. The off-line one follows the S1F16 and is never spooled. Throws `InvalidOperationException` the second time. |
| `AddMessageRecognitionEvent` | `GemEquipmentModelBuilder AddMessageRecognitionEvent(uint eventId, bool enabledByDefault = true)` | `MessageRecognition`: an operator has seen the host's message. This one and the next two throw `InvalidOperationException` when called twice. |
| `AddConstantChangeEvent` | `GemEquipmentModelBuilder AddConstantChangeEvent(uint eventId, uint variableId, bool enabledByDefault = true)` | `OperatorECChange`, and the data variable `ECIDChange`, `U4`. |
| `AddProcessProgramChangeEvent` | `GemEquipmentModelBuilder AddProcessProgramChangeEvent(uint eventId, uint nameVariableId, uint statusVariableId, bool enabledByDefault = true)` | `PPChange`, and the data variables `PPChangeName`, `A`, and `PPChangeStatus`, `U1`. |
| `AddSpoolEvents` | `GemEquipmentModelBuilder AddSpoolEvents(uint activated, uint deactivated, uint transmitFailure, bool enabledByDefault = true)` | Adds three events and has the equipment trigger them. Throws `ArgumentException` for an identifier already used, and `InvalidOperationException` the second time. |
| `AddEvent` | `GemEquipmentModelBuilder AddEvent(uint id, string name, IReadOnlyList<uint> variableIds, bool enabledByDefault = true)` | The same, declaring what the event is *about* - answered by S1F24. Not the same thing as the reports a host links to it with S2F35: this is the machine's description and does not change when the host changes its subscription. The two-argument form is this one with an empty list, which S1F24 reports as an event about nothing in particular rather than as a refusal. |
| `AddStatusForm` | `GemEquipmentModelBuilder AddStatusForm(byte code, params uint[] variableIds)` | What an `SFCD` selects in S1F5 and S1F7. **Not a report**: a form is the machine's own, a host cannot define one with S2F33, and a re-establish does not clear it. `Build()` refuses a form naming a variable that does not exist or one that is a *data* variable, since those rows ask for status. A code of zero is allowed, unlike the identifiers elsewhere here - `SFCD` has no table, so nothing in the reference reserves it. |
| `AddReport` | `GemEquipmentModelBuilder AddReport(uint id, params uint[] variableIds)` | A default a host may replace with S2F33. |
| `AddAlarm` | `GemEquipmentModelBuilder AddAlarm(GemAlarm alarm)` | Refuses identifier zero, which S5F3 reserves for "every alarm". |
| `AddRemoteCommand` | `GemEquipmentModelBuilder AddRemoteCommand(string name, GemRemoteCommandHandler handler, bool requiresRemoteControl = true)` | |
| `AddReset` | `GemEquipmentModelBuilder AddReset(GemReset reset)` | What a reset code selects in S2F19. Throws `ArgumentNullException` for a null reset, and `ArgumentException` for one with no handler or a code already declared. Zero is allowed, although `RIC` calls it "not used". |
| `Build` | `GemEquipmentModel Build()` | Throws `InvalidOperationException` when a default report names a variable that does not exist. |

Every `Add` throws `ArgumentException` on a duplicate identifier rather than overwriting. Two
variables sharing an SVID would surface as a host reading the wrong sensor, which is not a thing to
discover in a fab.

### `GemStandardVariable`

`public enum GemStandardVariable`

| Member | Name in S1F12 | Value |
| --- | --- | --- |
| `Clock` | `Clock` | `A`, `YYYYMMDDhhmmsscc`. `GemEquipment.Now`. |
| `ControlState` | `ControlState` | `U1`, 1 to 5. |
| `PreviousControlState` | `PreviousControlState` | `U1`, 1 to 5, or 0 when it has not changed yet. |
| `AlarmsEnabled` | `AlarmsEnabled` | `L` of ALID, ascending. |
| `AlarmsSet` | `AlarmsSet` | `L` of ALID, ascending. Enabled or not. |
| `EventsEnabled` | `EventsEnabled` | `L` of CEID, ascending. |
| `SpoolCountActual` | `SpoolCountActual` | `U4`. |
| `SpoolCountTotal` | `SpoolCountTotal` | `U4`. |
| `SpoolStartTime` | `SpoolStartTime` | As `Clock`, and empty for never. Kept when the spool ends, unlike the property. |
| `SpoolFullTime` | `SpoolFullTime` | The same. |
| `ModelName` | `MDLN` | `A`. |
| `SoftwareRevision` | `SOFTREV` | `A`. |

### `GemStandardConstant`

`public enum GemStandardConstant`

| Member | Read as | Set with | Is |
| --- | --- | --- | --- |
| `EstablishCommunicationsTimeout` | `U2`, seconds, rounded up | a whole number from 1 to 65535 | `GemOptions.EstablishCommunicationsRetryInterval` |
| `MaxSpoolTransmit` | `U4` | a whole number from 0 to 2147483647 | `GemOptions.MaxSpoolTransmit` |
| `OverWriteSpool` | `BOOLEAN` | a `BOOLEAN`, 0 or 1 | `IGemSpool.Overflow`, and `GemOptions.SpoolOverflow` |
| `SpoolEnabled` | `BOOLEAN` | the same | `GemOptions.SpoolingEnabled` |
| `WBitS5` | `BOOLEAN` | the same | `GemOptions.AlarmReportsExpectReply` |
| `WBitS6` | `BOOLEAN` | the same | `GemOptions.EventReportsExpectReply` |
| `TimeFormat` | `U1` | 0, 1 or 2 | `GemOptions.TimeFormat` |

Anything else is answered EAC 3. The name in S2F30 is the member's.

### `GemProcessProgramChange`

`public enum GemProcessProgramChange : byte` - `Created` 1, `Edited` 2, `Deleted` 3. The numbers are
those of `PPChangeStatus`.

### `GemVariable`

`public sealed class GemVariable`

| Member | Signature | Notes |
| --- | --- | --- |
| `Id` | `required uint { get; init; }` | SVID or DVID. |
| `Name` | `required string { get; init; }` | |
| `Units` | `string { get; init; }` | E5 unit notation; empty when dimensionless. |
| `Kind` | `GemVariableKind { get; init; }` | Defaults to `Status`. |
| `Read` | `required Func<SecsItem> { get; init; }` | A new item each call. **The caller disposes it.** |

`Read` is a delegate rather than a field because a status variable is a question about the machine
right now. A cached one reports the chamber pressure from whenever the cache was filled, which
reads as a sensor fault rather than as a bug.

### `GemVariableKind`

`public enum GemVariableKind` - `Status` or `Data`. S1F3 answers status variables and returns a
zero-length item for a data variable; a report may name either.

### `GemEquipmentConstant`

`public sealed class GemEquipmentConstant`

| Member | Signature | Notes |
| --- | --- | --- |
| `Id` | `required uint { get; init; }` | ECID. |
| `Name` | `required string { get; init; }` | |
| `Units` | `string { get; init; }` | |
| `Read` | `required Func<SecsItem> { get; init; }` | The caller disposes what it returns. |
| `Check` | `Func<SecsItem, bool>? { get; init; }` | Whether `Write` would take the value, asked for every constant of an S2F15 before the first is written. It changes nothing. `null` when only trying tells. |
| `Write` | `Func<SecsItem, bool>? { get; init; }` | `null` is read-only, and setting it is answered EAC 1. Return `false` to reject as out of range. Called again with the value from before when a later constant of the same S2F15 is refused, since that S2F15 then changes nothing. The item passed in belongs to the incoming message: read it, do not keep it, do not dispose it. |
| `Minimum` | `Func<SecsItem>? { get; init; }` | For S2F30 only. `null` reports empty text. |
| `Maximum` | `Func<SecsItem>? { get; init; }` | As above. |
| `Default` | `Func<SecsItem>? { get; init; }` | The factory default, for S2F30. |
| `IsWritable` | `bool { get; }` | |

Range *checking* belongs inside `Write`, and the three bounds exist for the namelist reply and
nothing else. They are not an alternative authority: a setpoint may be limited by what the chamber
is doing right now, which no static minimum can express, so `Write` always has the last word on
whether a value is accepted.

### `GemStatusForm`

`public sealed class GemStatusForm`

`Code` (`required byte`, the `SFCD` that selects it) and `VariableIds`
(`required IReadOnlyList<uint>`, in form order).

**Not a report.** A `GemReport` is the host's: defined with S2F33, replaced at will, reset on a
re-establish. A form is the machine's own and never changes, which is why forms live beside the
variables rather than in the state a host can edit - and why a host cannot define one. `SFCD` has
no table in the reference, so which form a code selects is the machine's to document and this
library carries the byte.

---

### `GemMaterialTransferStatus`

`public readonly record struct GemMaterialTransferStatus(GemInputPortStatus? InputPort, GemOutputPortStatus? OutputPort)`

What S1F10 reports: `TSIP` and `TSOP`. `null` is a port the machine does not have, and goes out as an
empty item; `IsEmpty` is true when it has neither, and that goes out as an empty list.

| `GemInputPortStatus` | | `GemOutputPortStatus` | |
| --- | --- | --- | --- |
| `Idle` | 1 | `Idle` | 1 |
| `Preparing` | 2 | `Preparing` | 2 |
| `TrackOn` | 3 | `TrackOn` | 3 |
| `StuckInReceiver` | 4 | `StuckInSender` | 4 |
| | | `Complete` | 5 |

One source of the catalogue's four prints these values. A byte that is no member is handed over as it
arrived.

---

### `GemGrant`

`enum : byte` - `GRANT`, at S2F2 and S2F40. `Accepted = 0`, `Busy = 1`, `NoSpace = 2`,
`DuplicateOrInvalid = 3`, `Other = 4`.

**Not `GemMultiBlockGrant`**, which is `GRANT6`: two items, two tables, two types - `GRANT` names
four codes and reserves 4 to 63 where `GRANT6` names three and reserves 3 to 63, so a catch-all copied across would read a machine's reserved 3 as a refusal it never made.
The extra code is `DuplicateOrInvalid`, which a stream 6 inquire has no room for because nothing
there is being named - and it is what this package answers an S2F39 whose body it could not read.

---

### `GemServiceProgramAcknowledgement`

`enum : byte` - `SPAACK`, at S2F4. `Accepted = 0`, `Error = 1`, which is also the whole range from 1
to 63.

---

### `GemServiceProgramRunAcknowledgement`

`enum : byte` - `CSAACK`, at S2F8. `Accepted = 0`, `Busy = 1`, `NoSuchProgram = 2`,
`InvalidData = 3`, `Other = 4`.

---

### `GemServiceProgramRun`

`public sealed class` - what running a program came to.

| Member | Signature | Notes |
| --- | --- | --- |
| `Completed` | `static GemServiceProgramRun Completed(SecsItem? results = null)` | It ran. `SPR` is one item in any format but a list, and a list throws `ArgumentException`. The item is copied and stays the caller's. |
| `Refuse` | `static GemServiceProgramRun Refuse(GemServiceProgramRunAcknowledgement)` | It did not. Throws `ArgumentOutOfRangeException` for `Accepted`. |
| `Acknowledgement`, `IsAccepted` | | |
| `ReadResults` | `SecsItem? ReadResults()` | A new item each time, the caller's to dispose. `null` for nothing. |

---

### `GemProcessingRequest`

`public sealed record GemProcessingRequest(byte? Location, string ProgramId, IReadOnlyList<string>
Materials)`

What S2F27 asks for: `LOC`, `PPID` and each `MID`. A `null` location is an empty `LOC`, which leaves
the place to the machine.

---

### `IGemServiceProgramStore`

`public interface` - `InquireAsync(string, int)`, `SaveAsync(string, ReadOnlyMemory<byte>)`,
`LoadAsync(string)`, `RunAsync(string)`, `ResultsAsync(string)`, `ListAsync()`.

**A service program is not a recipe, because it runs**: S2F7 and S2F9 have no stream 7 equivalent,
which is why this is a capability of its own rather than a second flavour of
`IGemProcessProgramStore`.

The bytes given to `SaveAsync` are valid only until it returns. The item `ResultsAsync` returns goes
into the reply, which disposes it, so return a fresh one each time.

`SaveAsync` takes the `SPID` from the S2F1 that preceded the send, because S2F3 carries none.
**An S2F1 that is refused, or that this end cannot read, leaves nothing granted** - including a
program an earlier inquire was granted - because the send after it answers that inquire. A `SPID`
that is not text is refused at S2F1 (`DuplicateOrInvalid`) and at S2F7 (`InvalidData`), and answered
as a program this machine does not have at S2F5 and S2F9. An `SPD` that is empty or not binary never
reaches the store. A `LENGTH` no `int` holds is `NoSpace` without asking it, as at S7F1.

---

### `GemInMemoryServiceProgramStore`

`public sealed class ... : IGemServiceProgramStore` - `Capacity` (64), `MaxLength` (64 KiB) and
`Run` (`Func<string, ReadOnlyMemory<byte>, GemServiceProgramRun>`).

**It cannot run anything**, so `Run` refuses with `InvalidData` by default: a store nobody told how
to run a program would be claiming one had started, and a host told `Busy` would keep asking. A
program it does not hold is `NoSuchProgram`. `MaxLength` lets `InquireAsync` answer `NoSpace` before
the program arrives, which is the point of the inquire. Saving a program discards the results of the
one it replaced.

---

### `GemFileServiceProgramStore`

`public sealed class GemFileServiceProgramStore : IGemServiceProgramStore`

One file per program, written through and renamed into place, adopting whatever is in the directory
when it is constructed. The mechanism is `DurableRecordDirectory`, shared with four packages. **One
store per directory**, and records carry `.spd`. The `.serviceprogram` files of earlier versions
named programs by number, and are left alone.

| Member | Signature | Notes |
| --- | --- | --- |
| ctor | `GemFileServiceProgramStore(string directory, ILogger<GemFileServiceProgramStore>? logger = null)` | Creates and scans the directory **here** rather than on first use. Neither limit is enforced on what is adopted. |
| `Directory` | `string { get; }` | Where the records live, as a full path. |
| `Capacity`, `MaxLength` | `int { get; set; }` | `64` and 64 KiB, as the in-memory store's, and **not durable**: configuration, not anything a host said. |
| `Run` | `Func<string, ReadOnlyMemory<byte>, GemServiceProgramRun> { get; set; }` | As the in-memory store's, and **not durable either** - not state but the machine's own wiring, supplied on every start like the directory. Defaults to refusing. |
| `Count` | `int { get; }` | |
| `ResultCount` | `int { get; }` | How many programs have results from a run **in this process**. Zero on every open. |
| `Has`, `HasResults` | `bool Has(string id)`, `bool HasResults(string id)` | The cheap questions, where `LoadAsync` reads a file. |

**The results of a run are not written down.** Everything else here is what a host told the machine
and comes back; a result is what the machine produced, and a restarted machine has produced nothing,
so answering S2F9 out of a file would be claiming a run that never happened. `RunAsync` reads the
program off the disk, so a restarted machine runs the program it actually holds. Replacing a program
still discards its results, which is the in-memory store's rule and the smaller version of the same
argument.

---

### `GemSpoolSelection`

`public readonly record struct GemSpoolSelection(byte Stream, IReadOnlyList<byte> Functions)` - one
stream of S2F43, and `IsWholeStream` (`bool`).

**An empty `Functions` means every spoolable function of the stream**, and a request with no stream
in it means nothing is spooled.

---

### `GemSpoolSelectionReply`

`public readonly record struct` - `Acknowledgement` (`GemSpoolSelectionAcknowledgement`, `RSPACK`),
`Errors` (`IReadOnlyList<GemSpoolStreamError>`) and `IsAccepted` (`bool`).

The machine takes the whole message or none of it, and `Errors` lists only what was wrong. An
accepted selection has no errors to list.

`GemSpoolSelectionAcknowledgement` is `Accepted` 0, `Rejected` 1 and `Other` 2, for 2 to 63.

---

### `GemSpoolStreamError`

`public readonly record struct` - `Stream` (`byte?`, `STRID`), `Acknowledgement`
(`GemSpoolStreamAcknowledgement`, `STRACK`) and `Functions` (`IReadOnlyList<byte?>`, the ones in
error).

Every entry S2F44 carried is here, in order. A `STRID` or an `FCNID` this end could not read is
`null` in its place.

| `GemSpoolStreamAcknowledgement` | Value |
| --- | --- |
| `NotAllowed` | 1 |
| `UnknownStream` | 2 |
| `UnknownFunction` | 3 |
| `SecondaryFunction` | 4 |
| `Other` | 5 |

The table starts at 1: a stream with nothing wrong is not in the list. `Other` is also what a 0 or
an entry with no code reads as.

---

### `GemExceptionRecoveryResult`

`public sealed class GemExceptionRecoveryResult`

What S5F14, S5F15 and S5F18 carry beside the `EXID`: `Accepted` (`bool`, from `ACKA`), `ErrorCode`
(`uint?`) and `ErrorText` (`string`), built with `Accept()` or `Refuse(errorCode, errorText)`.
`ErrorCode` is `null` when no code was given or none could be read, and `Refuse(null, ...)` sends a
zero-length item; an acceptance has nought, and sends no reason at all. `ERRCODE` has a table in
`Barbatos.SecsGem.Catalog`: 38 to 42 are about recoveries, and 64 to 32767 are the machine's own.

---

### `GemHostCommandResult`

`public sealed class GemHostCommandResult`

| Member | Signature | Notes |
| --- | --- | --- |
| `Acknowledgement` | `required GemHostCommandAcknowledgement { get; init; }` | `HCACK`, with 7 to 63 folded onto `Other` |
| `Faults` | `IReadOnlyList<GemCommandParameterFault> { get; init; }` | Every entry of S2F42's list, in order. Empty when the machine named none - which E5 allows even for `InvalidParameter`, so empty is not "every parameter was fine" |
| `IsAccepted` | `bool { get; }` | `Accepted` or `CompletionLater` |
| `ToString` | `string ToString()` | `InvalidParameter, 2 bad parameter(s)` |

What `SendHostCommandAsync` returns: S2F42 whole, where `SendCommandAsync` returns its code.

### `GemCommandParameterFault`

`public readonly record struct GemCommandParameterFault(string Name, GemCommandParameterAcknowledgement Acknowledgement)`

One entry of S2F42's list. `Name` is the `CPNAME` as text, trimmed; a number's digits where the
machine echoed one (this package's equipment echoes a name that arrived as a number as the item it
arrived as); empty where the entry named nothing this end could read. `Acknowledgement` is `Other`
for a `CPACK` outside the table - zero included - or missing.

---

### `GemCollectionEvent`

`public sealed class GemCollectionEvent`

| Member | Signature |
| --- | --- |
| `Id` | `required uint { get; init; }` |
| `Name` | `required string { get; init; }` |
| `VariableIds` | `IReadOnlyList<uint> { get; init; }` - defaults to empty |
| `EnabledByDefault` | `bool { get; init; }` - defaults to `true` |

`VariableIds` is what the event is *about*, reported by S1F24, and is not the set of reports a host
has linked to it with S2F35. One is the machine's description of its own event and the other is the
host's current subscription; they move independently, and an empty list is an event about nothing
in particular rather than a refusal to say.

### `GemReport`

`public sealed class GemReport`

| Member | Signature |
| --- | --- |
| `Id` | `required uint { get; init; }` |
| `VariableIds` | `required IReadOnlyList<uint> { get; init; }` - in report order |

### `GemAlarm`

`public sealed class GemAlarm`

| Member | Signature | Notes |
| --- | --- | --- |
| `Id` | `required ulong { get; init; }` | ALID. Zero is refused. |
| `Text` | `required string { get; init; }` | ALTX. Truncated to 120 characters on the wire. |
| `SetEventId` | `uint { get; init; }` | The event raised when set, or zero for none. |
| `ClearEventId` | `uint { get; init; }` | The event raised when cleared, or zero for none. |
| `EnabledByDefault` | `bool { get; init; }` | Defaults to `true`. |

The alarm report and its collection event are two separate subscriptions. A host that disabled S5F1
with S5F3 may still be watching the event, so the event is raised either way.

---

## Remote commands

### `GemRemoteCommandHandler`

`public delegate ValueTask<GemHostCommandAcknowledgement> GemRemoteCommandHandler(GemRemoteCommandContext context, CancellationToken cancellationToken)`

Return `CompletionLater` for anything not finished when the handler returns, and raise a collection
event when it is. A handler that blocks until a wafer is processed is holding up the dispatch loop,
and therefore every other message on the link. A handler that throws is logged and answered
`CannotPerformNow`; the link carries on.

### `GemRemoteCommandContext`

`public sealed class GemRemoteCommandContext`

| Member | Signature | Notes |
| --- | --- | --- |
| ctor | `GemRemoteCommandContext(string command, IReadOnlyDictionary<string, SecsItem> parameters)` | |
| `Command` | `string { get; }` | RCMD. |
| `Parameters` | `IReadOnlyDictionary<string, SecsItem> { get; }` | Keyed by CPNAME, ordinal. Every pair the host sent, one value per name: a command whose list has a pair the equipment cannot read, or a name given twice, is refused before any handler runs, with HCACK 3. A blank name is a key like any other. |
| `GetText` | `string? GetText(string name)` | The value when present and a text item. |
| `GetValue<T>` | `T? GetValue<T>(string name) where T : unmanaged, IEquatable<T>` | The first element when present and the width matches. |

The parameter items belong to the incoming S2F41 and are disposed with it. Read them inside the
handler; do not keep one past the call, and do not dispose one.

**One command table serves S2F21 and S2F41**, because a machine that can be told to START has one
START whichever of them the host sends.

### `GemRemoteCommand`

`public sealed class GemRemoteCommand`

| Member | Signature | Notes |
| --- | --- | --- |
| `Name` | `required string { get; init; }` | |
| `Handler` | `required GemRemoteCommandHandler { get; init; }` | |
| `RequiresRemoteControl` | `bool { get; init; }` | Defaults to `true`. `false` for a command that only reads, which E30 does not forbid in on-line local. |

---

## Resets

S2F19 carries `RIC` and S2F20 answers with `RAC`. `RIC` names 1 as a power up reset, calls 0 "not
used" and reserves the rest; of the two sources that print the item one has only the 1, so the codes
are the machine's to declare, the way S1F5's `SFCD` is.

### `GemResetHandler`

`public delegate ValueTask<GemResetAcknowledgement> GemResetHandler(byte code, CancellationToken cancellationToken)`

Decides whether the reset is accepted, and does not perform it: S2F20 goes back when this returns,
and a reset that drops the link before then loses the answer. A handler that throws is answered
Denied and logged.

### `GemReset`

`public sealed class GemReset`

| Member | Signature | Notes |
| --- | --- | --- |
| `Code` | `required byte { get; init; }` | Which reset. Zero is allowed. |
| `Handler` | `required GemResetHandler { get; init; }` | |
| `AfterReply` | `Func<byte, CancellationToken, ValueTask>? { get; init; }` | Performs the reset. Run only when `Handler` answered `Ok`, and only once S2F20 has been flushed - S6F23's order. Also run when the host sent S2F19 with the wait bit clear and so gets no answer. A delegate that throws is logged: the host has already been told yes. |
| `RequiresRemoteControl` | `bool { get; init; }` | Defaults to `true`, as for a remote command. Off-line or local, a reset needing it is answered Denied. |

---

## Spooling

Opt-in. Without `AddGemSpooling` or `AddGemFileSpooling`, S6F23 is not in the routing table and the connection answers S9F5
for it.

A report the host refuses, with S6F0 or a stream 9 message, is dropped and logged and not held. So is
one the host does not answer within T3 while the link is there.

**While `SpoolState` is not `Inactive`, this machine starts no message but those of stream 1.** What
is held goes behind what is held already, the rest is dropped, and a method that asks the host
something behaves as it does with nobody there. The connection refuses other packages' primaries with
a `SecsException`. It ends when the last message has been delivered or purged after an S6F23, or when
communications are established with nothing held.

| Event of `AddSpoolEvents` | When |
| --- | --- |
| `Activated` | The host was lost, or a message had nowhere to go. It is itself the first message held, when S6F11 (or the form of `EventReportForm`) is held at all. |
| `Deactivated` | The spool ended. After the last held message, or after the S6F24 of a purge. |
| `TransmitFailure` | A held message could not be sent, because of T3 or of the link. It goes behind what is still held. Not for `MaxSpoolTransmit`, nor for a disk. |

### On `GemEquipment`

| Member | Signature | Notes |
| --- | --- | --- |
| `SpoolMessages` | `static IReadOnlyList<(byte Stream, byte Function)> { get; }` | S6F23, S2F43 and S2F59. Separate from `HandledMessages` so equipment that does not spool answers S9F5 rather than RSDA 1. |
| `IsSpooling` | `bool { get; }` | Whether losing the host starts a spool: one is configured **and** `GemOptions.SpoolingEnabled` is set. One that has started goes on when this turns `false`. |
| `SpoolState` | `GemSpoolState { get; }` | |
| `SpoolCountActual` | `int { get; }` | Held and not yet transmitted. E30's SpoolCountActual. |
| `SpoolCountTotal` | `int { get; }` | Put to the spool since it last became active, including what it had no room for. E30's SpoolCountTotal. |
| `SpoolCountDiscarded` | `int { get; }` | Lost because the spool was full. E30 leaves this to be inferred; counting it saves a host doing arithmetic to find out whether it missed anything. |
| `SpoolStartTime` | `DateTimeOffset? { get; }` | When spooling became active, or `null`. |
| `SpoolFullTime` | `DateTimeOffset? { get; }` | When the spool last filled up, or `null`. |

A count above zero always comes with a state that is not `Inactive`. The other way round is possible:
a spool is active from the moment the host is lost, and holds nothing until there is something to
hold.

### `GemSpoolState`

`public enum GemSpoolState` - `Inactive`, `Active`, `Full`.

`Full` means the last attempt to hold a message was refused, or something had to be dropped to make
room, and it lasts until the spool is `Inactive`. Defined that way rather than as "the count reached
the capacity", because capacity belongs to the `IGemSpool` and a custom one need not have a number
to compare against.

### `GemSpoolOverflowPolicy`

`public enum GemSpoolOverflowPolicy`

| Member | Behaviour |
| --- | --- |
| `DiscardNewest` | Refuse the new message, keep what is held. The default. After the first refusal nothing more is held until the spool has been emptied, or the policy changes. |
| `DiscardOldest` | Drop the oldest to make room. |

### `GemSpooledDataRequest` / `GemSpooledDataAcknowledgement`

S6F23 RSDC: `Transmit` 0, `Purge` 1. S6F24 RSDA: `Accepted` 0, `Busy` 1, `NothingSpooled` 2 and
`Other` 3, for 3 to 63. This equipment answers `NothingSpooled` for either request with an empty
spool, and `Busy` for an RSDC that is not one: the table has no code for "that made no sense", and
nothing was done either way.

**Order on the wire: the S6F24 first, then the spooled messages.** A `Transmit` is acknowledged and
then transmitted, and the transmit is queued to the equipment's own loop only after the S6F24 has
been flushed - never before it, because the loop runs on another thread and the two would race for
the connection's write lock. A request with W clear gets no S6F24 and is transmitted all the same.
When the S6F24 cannot be sent (the link went away under it) nothing is queued and everything stays
held for the host's next S6F23.

RSDC is written as `U1` and read in any numeric format. RSDA is written as `B`, like every other
acknowledgement code in this layer.

### `GemSpooledMessage`

`public sealed class GemSpooledMessage`

| Member | Signature | Notes |
| --- | --- | --- |
| ctor | `GemSpooledMessage(byte stream, byte function, bool replyExpected, ReadOnlyMemory<byte> body, DateTimeOffset spooledAt, string? name = null)` | |
| `Stream` / `Function` / `ReplyExpected` / `Name` | | |
| `Body` | `ReadOnlyMemory<byte> { get; }` | The **encoded** item tree. Empty for a message with no body. |
| `SpooledAt` | `DateTimeOffset { get; }` | |
| `From` | `static GemSpooledMessage From(SecsMessage message, DateTimeOffset spooledAt)` | Encodes. Does not consume the message. |
| `ToMessage` | `SecsMessage ToMessage()` | Decodes. **The caller owns the result.** |

The body is bytes rather than a live item tree for two reasons: a message above the pooled
threshold holds rented memory, and a thousand of them waiting for a host that returns in an hour
would pin a thousand buffers out of `ArrayPool` for that hour - and bytes are what a durable spool
needs anyway.

### `IGemSpool`

| Member | Signature |
| --- | --- |
| `CountAsync` | `ValueTask<int> CountAsync(CancellationToken cancellationToken)` |
| `TryAppendAsync` | `ValueTask<bool> TryAppendAsync(GemSpooledMessage message, CancellationToken cancellationToken)` |
| `TryPeekAsync` | `ValueTask<GemSpooledMessage?> TryPeekAsync(CancellationToken cancellationToken)` |
| `RemoveHeadAsync` | `ValueTask<bool> RemoveHeadAsync(CancellationToken cancellationToken)` |
| `PurgeAsync` | `ValueTask PurgeAsync(CancellationToken cancellationToken)` |
| `Overflow` | `GemSpoolOverflowPolicy { get; set; }` |

`Overflow` can be set while the machine runs, from any thread, by a host with `OverWriteSpool`. A spool
around another hands it on.

Taking is two steps - peek, then remove - rather than one dequeue. A transmit that fails half way
must leave the rest spooled **in order**, and a dequeue that has to put something back puts it at
the wrong end.

### `GemInMemorySpool`

`public sealed class GemInMemorySpool : IGemSpool`

| Member | Signature | Notes |
| --- | --- | --- |
| ctor | `GemInMemorySpool(int capacity = 1000, GemSpoolOverflowPolicy overflow = DiscardNewest)` | Throws `ArgumentOutOfRangeException` for a capacity below 1: a spool that holds nothing is a slower way of dropping the message. |
| `Capacity` / `Overflow` | | `Overflow` can be set. |
| `Discarded` | `int { get; }` | |

Bounded, and never grows past its capacity - the only honest way to hold data for a host that may
never come back. Not durable.

### `GemFileSpool`

`public sealed class GemFileSpool : IGemSpool`

A spool that survives the equipment's own restart, by keeping each held message in its own file.

| Member | Signature | Notes |
| --- | --- | --- |
| ctor | `GemFileSpool(string directory, int capacity = 1000, GemSpoolOverflowPolicy overflow = DiscardNewest, ILogger<GemFileSpool>? logger = null)` | Creates the directory and adopts the records already in it. Throws `ArgumentOutOfRangeException` below capacity 1, and `IOException` for a directory it cannot create or read. |
| `Directory` | `string { get; }` | A full path, resolved in the constructor - a relative path that worked at start-up and not after a working-directory change is a fab-only failure. |
| `Capacity` / `Overflow` | | As `GemInMemorySpool`. |
| `Discarded` | `int { get; }` | Dropped because the spool was full. |
| `Unreadable` | `int { get; }` | Dropped because the record could not be read back. |
| `RecordExtension` | `const string` | `.spool` |
| `PartialExtension` | `const string` | `.spooling` - appended to a record's name while it is being written, so a partial reads `<sequence>.spool.spooling`. A directory written before the atomic write became shared source holds `<sequence>.spooling` instead, and the sweep - a pattern on the extension - clears either. |

**One file per message, not one append-only log.** Removing the head of a log needs a read cursor
as durable as the log itself, the log needs compacting, and a record half written when the power
went needs a checksum to find. A file per message replaces all three with a rename: the record is
written as `.spooling` and `File.Move`d into place, and a move within one directory is atomic, so a
message is either entirely a record or not a record at all.

The order is held in memory and the files are the durable copy, so counting, appending and removing
cost no directory scan. Only `TryPeekAsync` reads a file - once per message transmitted - and the
scan happens once, in the constructor.

Records are named with a zero-padded sequence rather than a timestamp, because reports raised in
the same millisecond still have an order. A reopened spool continues from the highest number it
finds. A leftover `.spooling` file is deleted on open: its write never finished, so `TryAppendAsync`
never returned and nothing was told the message was held. A file whose name is not a sequence number
is left alone.

Writes go through `FileOptions.WriteThrough` - a disk round trip per held message, which is the
point: a buffered write the operating system has not flushed is what a power cut takes.

`TryPeekAsync` drops a record it cannot read and counts it in `Unreadable`, which makes it the one
method here that both reads a file and changes what is held. Retrying it instead would mean every
S6F23 stopping on the same file and never delivering the messages behind it. A disk or permission
error, by contrast, propagates: deleting data on the strength of a transient failure is not a
repair, and the equipment handles those - see below.

One spool per directory.

### `AddGemFileSpooling`

```csharp
public static ISecsGemBuilder AddGemFileSpooling(this ISecsGemBuilder builder, string? directory = null)
```

Registers a `GemFileSpool` over `directory`, or over `GemOptions.SpoolDirectory` when that is
`null`, and declares `GemEquipment.SpoolMessages` with it. Uses `GemOptions.SpoolCapacity` and
`GemOptions.SpoolOverflow`, the same as the in-memory spool.

Throws `InvalidOperationException` at the first resolve when neither source gives a directory, not
at the first held message: a spool that cannot be built is a configuration fault.

### What the equipment does with a durable spool

Two behaviours exist for this spool and are harmless with the in-memory one.

`RunAsync` **adopts whatever the spool is already holding**, before anything else. S6F23 Transmit is
gated on `SpoolCountActual`, so equipment that started at zero over a spool holding a hundred
messages would answer RSDA 1 - "there is nothing spooled" - while a hundred reports sat on the disk.
`SpoolCountActual` and `SpoolCountTotal` are seeded from the count, the state becomes `Active`, and
`SpoolStartTime` comes from **the oldest held message** rather than from the restart. Spooling
switched off adopts nothing, and leaves the records where they are.

`IOException` and `UnauthorizedAccessException` from a spool are handled rather than thrown:

| Where | What happens |
| --- | --- |
| Holding a message | Logged, counted in `SpoolCountDiscarded`, state `Full`, and `TriggerEventAsync` returns `false`. From the host's side "out of room" and "out of disk" are the same thing. |
| Reading the spool to transmit | Logged, transmitting stops, everything stays held for the next S6F23. |
| Removing a message already sent | Logged, transmitting stops. |

A held message whose body is not a decodable item tree is dropped by the transmit loop, separately
from the `SecsException` that means the link failed - that one leaves the message at the head on
purpose, and this one can never be sent at all.

### `AddGemSpooling`

```csharp
public static ISecsGemBuilder AddGemSpooling(this ISecsGemBuilder builder)
public static ISecsGemBuilder AddGemSpooling<TSpool>(this ISecsGemBuilder builder)
    where TSpool : class, IGemSpool
public static ISecsGemBuilder AddGemSpooling(this ISecsGemBuilder builder, IGemSpool spool)
```

The parameterless overload builds a `GemInMemorySpool` from `GemOptions.SpoolCapacity` and
`GemOptions.SpoolOverflow`. Registering a spool is the switch; `SpoolingEnabled` is the
configuration override, and defaults to `true` because having registered one the sensible thing is
to use it.

---

## Limits monitoring

E30's other way of not polling: the host sets the limits, the equipment reports a collection event
when a variable crosses one. Opt-in through `AddGemLimits`.

### `GemVariableLimit`

`public sealed class GemVariableLimit`

| Member | Signature | Notes |
| --- | --- | --- |
| ctor | `GemVariableLimit(byte id, double lower, double upper)` | Throws `ArgumentOutOfRangeException` for an upper below its lower, or a bound that is NaN. |
| `Id` | `byte { get; }` | LIMITID, one `B`. |
| `Lower` / `Upper` | `double { get; }` | LOWERDB and UPPERDB. |
| `SideOf` | `bool? SideOf(double value, bool? wasAbove)` | `true` above the limit, `false` below it, and `wasAbove` handed back for a value strictly between the two numbers. |

**One limit is one threshold, and the two numbers are its deadband.** A value is above once it
reaches `Upper` and below once it reaches `Lower`. Between the two it is where it was, so a value
that wobbles on the threshold is reported once. To hear a pressure leave a window, set two limits.

### `GemVariableLimitDefinition`

`public sealed class GemVariableLimitDefinition`

| Member | Signature | Notes |
| --- | --- | --- |
| ctor | `GemVariableLimitDefinition(uint variableId, IReadOnlyList<GemVariableLimit> limits, IReadOnlyList<byte>? removed = null)` | Both lists are copied. |
| `Limits` | `IReadOnlyList<GemVariableLimit> { get; }` | Set, or moved when the variable already has a limit of that id. **The others stay.** |
| `Removed` | `IReadOnlyList<byte> { get; }` | Limits to undefine. |
| `RemovesAll` | `bool { get; }` | Both lists are empty, which undefines every limit of the variable. |

### `GemVariableLimitReply`

`public sealed class GemVariableLimitReply` - `Acknowledgement`
(`GemLimitDefinitionAcknowledgement`, `VLAACK`), `Errors` (`IReadOnlyList<GemVariableLimitError>`)
and `IsAccepted`.

`GemVariableLimitError` is `VariableId` (`ulong?`), `Acknowledgement`
(`GemLimitVariableAcknowledgement`, `LVACK`), `LimitId` (`byte?`) and `LimitAcknowledgement`
(`GemVariableLimitAcknowledgement?`, `LIMITACK`; `null` when the entry named no limit).

**One fault refuses the whole message**, and `Errors` lists only the faults. A variable with two bad
limits is two entries, because the row has room for one limit in each. `VariableId` or `LimitId` is
`null` when this end could not read it; the entry keeps its place.

| `VLAACK` | `LVACK` | `LIMITACK` |
| --- | --- | --- |
| 0 `Accepted` | 0 `Accepted` | 0 `Accepted` |
| 1 `DefinitionError` | 1 `NoSuchVariable` | 1 `NoSuchLimit` |
| 2 `CannotPerformNow` | 2 `NoLimitsCapability` | 2 `UpperAboveMaximum` |
| 3 `Other` | 3 `RepeatedVariable` | 3 `LowerBelowMinimum` |
| | 4 `LimitValueError` | 4 `UpperBelowLower` |
| | 5 `Other` | 5 `IllegalFormat` |
| | | 6 `UntranslatableText` |
| | | 7 `DuplicateLimit` |
| | | 8 `Other` |

### `GemVariableLimitAttributes`

`public sealed class GemVariableLimitAttributes` - one S2F48 entry: `VariableId` (`ulong`),
`SupportsLimits`, `Units`, `Minimum` and `Maximum` as `double?`, and `Limits`.

`SupportsLimits` is `false` when the entry had no facts in it, which is how the row says the
variable cannot be watched. `Minimum` and `Maximum` are the **variable's** documented range, which a
limit has to stay inside, and are `null` when the equipment documents none. This library's
equipment takes them from `AddStatusVariable`.

### On `GemEquipment`

| Member | Signature | Notes |
| --- | --- | --- |
| `LimitMessages` | `static IReadOnlyList<(byte Stream, byte Function)> { get; }` | S2F45 and S2F47. |
| `CheckLimitsAsync` | `ValueTask<bool> CheckLimitsAsync(uint variableId, CancellationToken cancellationToken = default)` | Called **by the application** when a value changes; nothing here knows when one does. `true` only when a crossing was found and a report went out - the crossing is recorded either way, so the next one is measured from here. |

The first look at a limit records the side and reports nothing. Moving a limit forgets its side and
no other limit's: that is the host's own edit, and it is not a crossing.

### `GemLimitsCrossedEventArgs`

`public sealed class GemLimitsCrossedEventArgs : EventArgs` - `Variable`, `Value`, `Transition`
(`GemLimitTransition`: `LowerToUpper` 0, `UpperToLower` 1) and `LimitIds`, every limit the value
crossed in one look, in ascending order.

These are what E30 calls EventLimit and TransitionType. A machine that wants them in its reports
declares two data values and sets them from here.

### `AddGemLimits`

```csharp
public static ISecsGemBuilder AddGemLimits(this ISecsGemBuilder builder)
```

Declares `GemEquipment.LimitMessages`. Needs nothing registered with it; what it does need is a
`GemVariable.LimitEventId` on the variables worth watching, since S2F45 carries no CEID and E30
leaves the event to the equipment.

---

## Trace data collection

E30's trace capability: the host names variables, a period and a count, and the equipment samples
on its own clock and reports the samples in groups. Opt-in through `AddGemTraces`, and the one
capability here that needs nothing registered with it - a trace samples status variables the model
already has.

### `GemTraceRequest`

`public sealed class GemTraceRequest`

| Member | Signature | Notes |
| --- | --- | --- |
| ctor | `GemTraceRequest(uint id, TimeSpan period, int totalSamples, int groupSize, IReadOnlyList<uint> variableIds)` | Copies the identifiers. |
| `Id` | `uint { get; }` | TRID. |
| `Period` | `TimeSpan { get; }` | DSPER. Travels as `hhmmss` or `hhmmsscc`, so finer than a hundredth of a second rounds away and a hundred hours does not fit. |
| `TotalSamples` | `int { get; }` | TOTSMP. **Zero cancels the trace with this identifier.** |
| `GroupSize` | `int { get; }` | REPGSZ: how many samples travel in one S6F1, end to end in one list. |
| `VariableIds` | `IReadOnlyList<uint> { get; }` | The SVIDs, in the order they are reported. |

A request for zero samples is a request to stop, because E5 defines S2F23 as *initialising* a
trace. The standard leaves room for reading zero as "run for ever"; this is the safer reading - a
host that meant "stop" and was understood as "for ever" floods, and the other way round it simply
asks again.

### `GemTraceAcknowledgement`

`public enum GemTraceAcknowledgement : byte` - TIAACK.

| Member | Value | Means |
| --- | --- | --- |
| `Accepted` | 0 | The trace is running. |
| `TooManyVariables` | 1 | More than `GemOptions.MaxTraceVariables`. |
| `NoMoreTracesAllowed` | 2 | As many running as `GemOptions.MaxTraces`. |
| `InvalidPeriod` | 3 | DSPER was not a period, or was shorter than `GemOptions.MinTracePeriod`. |
| `UnknownVariable` | 4 | Not a variable it has - or a *data* variable, which only has a value inside the event it belongs to. |
| `InvalidGroupSize` | 5 | REPGSZ does not fit the samples asked for, or is more than `GemOptions.MaxTraceGroupSize`. |
| `Other` | 6 | A code from the reserved range. |

A body that is not the five items E5 defines has no field to blame, and TIAACK has no code for
"that made no sense", so the code for one is a best effort - what a host must read from it is that
it is not zero.

### On `GemEquipment`

| Member | Notes |
| --- | --- |
| `TraceMessages` | S2F23, S2F61 and S2F63. S6F1 is the equipment's to send, through the same path as an event report - so a group that cannot be delivered is spooled. |

Sampling happens on the equipment's own loop; the timer only says which trace is due. Each sample
is the value at its own moment, the last group goes even when it is short of REPGSZ, and SMPLN and
STIME describe the last sample in the group. A re-initialised TRID needs no new slot, and every
trace is cancelled where the host's report definitions are reset.

### `AddGemTraces`

```csharp
public static ISecsGemBuilder AddGemTraces(this ISecsGemBuilder builder)
```

Declares `GemEquipment.TraceMessages` and nothing else. Equipment that leaves it out answers S9F5
for S2F23, which is better than accepting a trace it will not run.

---

## Data reports and traces of them

Stream 17, with S6F27 to F30. Opt-in through `AddGemDataReports`, and needs nothing registered with
it. The reports and event links are the model's own, the same ones S2F33 and S2F35 define; the
traces are not the ones of S2F23. The package's README has the rules, and which of them are this
library's own.

### `GemReportTrace`

`public sealed class GemReportTrace`

| Member | Signature | Notes |
| --- | --- | --- |
| `Id` | `required uint { get; init; }` | TRID. |
| `ReportIds` | `required IReadOnlyList<uint> { get; init; }` | The reports a sample has, in this order. |
| `Period` | `required TimeSpan { get; init; }` | TRSPER, in seconds on the wire. |
| `TotalSamples` | `uint? { get; init; }` | TOTSMP. Null, the default, is any number, and a zero-length item on the wire. Nought is refused. |
| `GroupSize` | `uint { get; init; }` | REPGSZ: samples to a message. 1. |
| `StartEventId` | `uint? { get; init; }` | The event it starts at. Null starts it at once. |
| `StopEventId` | `uint? { get; init; }` | The event it ends at. |
| `StartEventSource`, `StopEventSource` | `string { get; init; }` | EVNTSRC. Empty is the machine itself, the only one this library's equipment has. |
| `DeletesItself` | `bool { get; init; }` | TRAUTOD: deleted when it is over. |
| `SendsOnlyChanges` | `bool { get; init; }` | RPTOC: leaves out a report whose values are what was last sent. |
| `IsEnabled` | `bool { get; init; }` | CEED. True. |

### `GemReportResult` and `GemReportListResult`

`GemReportResult` answers S17F1, F5, F9 and F11: `IsSuccessful`, and `ErrorCode`, a `uint`.

`GemReportListResult` answers S17F3, F7 and F13: `IsAccepted` (ACKA) and `Faults`, an
`IReadOnlyList<GemReportFault>`. A `GemReportFault` has `Id`, a `uint?`; `ErrorCode`, a `uint?`; and
`ErrorText`. Either number is null when the reply had nothing readable there; the fault keeps its
place.

### `GemReceivedTraceReport`

What `GemHost.ReadTraceReport` reads out of an S6F30: `Reports`, an
`IReadOnlyList<GemReceivedReport>`, and `ErrorCode`, which is `GemReportErrors.None` for the
zero-length item. The values are views into the reply, which the caller owns.

### `GemReportErrors`

`public static class GemReportErrors` - the `ERRCODE`s this package answers with, as `uint` constants.
`ERRCODE` has numbers of a machine's own from 64 up, so it is not an enum.

| Member | Value | Answers |
| --- | --- | --- |
| `None` | 0 | |
| `UnknownSource` | 1 | A `DATASRC` or `EVNTSRC` with a name. |
| `UnknownVariable` | 4 | |
| `SyntaxError` | 8 | A field that could not be read. |
| `InsufficientParameters` | 13 | A report with no variable, or no report where one is needed. |
| `Busy` | 15 | As many traces as `GemOptions.MaxTraces`. |
| `UnknownEvent` | 29 | |
| `DuplicateReport` | 30 | It exists, is linked already, or is named twice. |
| `UnknownReport` | 31 | |
| `ReportNotLinked` | 32 | |
| `UnknownTrace` | 33 | |
| `DuplicateTrace` | 34 | |
| `TooManyReports` | 35 | More variables than `GemOptions.MaxTraceVariables`. |
| `PeriodOutOfRange` | 36 | Shorter than `GemOptions.MinTracePeriod`, or longer than a timer runs, 49 days. |
| `GroupTooLarge` | 37 | Larger than `GemOptions.MaxTraceGroupSize` or than `TotalSamples`. |
| `InvalidParameter` | 47 | A `TOTSMP` or `REPGSZ` of nought. |

### `AddGemDataReports`

```csharp
public static ISecsGemBuilder AddGemDataReports(this ISecsGemBuilder builder)
```

Declares `GemEquipment.DataReportMessages`: S6F29 and S17F1, F3, F5, F7, F9, F11 and F13. S6F27 is
the equipment's to send, and is spooled like an event report.

---

## Terminal services

E30's stream 10 capability: text in front of whoever is standing at the machine, and text back
from them. Opt-in - without `AddGemTerminal` the stream is not in the routing table and the
connection answers S9F3 for it, which is the honest answer for equipment with no screen rather
than ACKC10 2 for every message.

### `IGemTerminal`

`public interface IGemTerminal`

| Member | Signature | Answers |
| --- | --- | --- |
| `DisplayAsync` | `ValueTask<GemTerminalAcknowledgement> DisplayAsync(GemTerminalMessage message, CancellationToken cancellationToken)` | S10F4, S10F6 or S10F10. Called only with a message every block of which was text; any other answers `WillNotDisplay` |

One method, because the whole content of this capability is outside the library: a terminal is a
screen, a line on an HMI, a row in an operator's work queue, or a chime.

It may be called from the connection's dispatch loop, so a slow one holds up every other message
on the link. **An implementation that waits for a human has already got the wrong answer** - accept
the message, return, and show it in your own time.

The other direction is `GemEquipment.SendTerminalRequestAsync`, not a method here: the application
initiates it, and nothing calls into an operator.

### `GemTerminalMessage`

`public sealed class GemTerminalMessage`

| Member | Signature | Notes |
| --- | --- | --- |
| ctor | `GemTerminalMessage(byte terminalId, IReadOnlyList<string> lines, bool isBroadcast = false)` | Copies `lines`. Throws `ArgumentNullException` for a null list or a null block. |
| `TerminalId` | `byte { get; }` | TID. Meaningless for a broadcast. |
| `Lines` | `IReadOnlyList<string> { get; }` | The blocks, in order. One entry for a single-block message - a deliberate shape, since a terminal that lays out one line and one that lays out two are the same code. |
| `IsBroadcast` | `bool { get; }` | S10F9: for every terminal. Equipment with one cannot tell the difference any other way. |

Blocks are neither trimmed nor dropped when empty. TEXT is a variable-length field, so its spaces
are somebody's rather than padding, and a blank line between two paragraphs is the layout.

### `GemTerminalAcknowledgement`

`public enum GemTerminalAcknowledgement : byte` - ACKC10.

| Member | Value | Means |
| --- | --- | --- |
| `Accepted` | 0 | Taken for display. Not "somebody read it". |
| `WillNotDisplay` | 1 | It arrived and will not be shown. A decision. |
| `TerminalNotAvailable` | 2 | There is no such terminal, or it cannot be reached. A fault, and the only one of the three worth retrying. |
| `Other` | 3 | Anything in 3-63, which `ACKC10` reserves and does not name. The arriving code goes to the log. |

### `GemInMemoryTerminal`

`public sealed class GemInMemoryTerminal : IGemTerminal`

| Member | Signature | Default |
| --- | --- | --- |
| `Capacity` | `int { get; set; }` | `64` messages; older ones are dropped |
| `Acknowledgement` | `GemTerminalAcknowledgement { get; set; }` | `Accepted` - settable so a test can be a terminal that is switched off |
| `Displayed` | `IReadOnlyCollection<GemTerminalMessage> { get; }` | Oldest first |

Keeps what it was asked to display and shows it to nobody. Enough for a simulator, a test, or
equipment whose operator interface is somewhere else and only needs the messages to arrive.

### `AddGemTerminal`

```csharp
public static ISecsGemBuilder AddGemTerminal(this ISecsGemBuilder builder)
public static ISecsGemBuilder AddGemTerminal<TTerminal>(this ISecsGemBuilder builder)
    where TTerminal : class, IGemTerminal
public static ISecsGemBuilder AddGemTerminal(this ISecsGemBuilder builder, IGemTerminal terminal)
```

Registers the terminal and, with it, `GemEquipment.TerminalMessages`. The parameterless overload
uses `GemInMemoryTerminal`. Calling it twice is harmless: the pairs go in through
the builder's `DeclareOnce`.

---

## Process programs

Everything here is opt-in, and in five capabilities: the unformatted programs, the formatted ones,
the check of a formatted program, what the machine takes in one, and the matrix. The messages of a
capability nobody registered are not in the routing table, and without any of them stream 7 is
unknown and the connection answers S9F3 for all of it.

### `GemHostProcessPrograms`

`public sealed class GemHostProcessPrograms`

The programs the host keeps, as a machine asks for them. The instance is
`GemEquipment.HostProcessPrograms`.

| Member | Signature | Notes |
| --- | --- | --- |
| `FindForMaterialAsync` | `ValueTask<string?> FindForMaterialAsync(string material, CancellationToken cancellationToken = default)` | S7F7. `null` when the host has none for it. |
| `RequestForMaterialAsync` | `ValueTask<GemMaterialProcessProgram?> RequestForMaterialAsync(string material, CancellationToken cancellationToken = default)` | S7F35, the program with its body. `null` when the host has none to send, though it may know one. |
| `RequestAsync` | `ValueTask<ReadOnlyMemory<byte>?> RequestAsync(string id, CancellationToken cancellationToken = default)` | S7F5. `null` when the host has no such program. |
| `RequestFormattedAsync` | `ValueTask<GemFormattedProcessProgram?> RequestFormattedAsync(string id, CancellationToken cancellationToken = default)` | S7F25, the same way. |
| `InquireAsync` | `ValueTask<GemProcessProgramGrant> InquireAsync(string id, int length, CancellationToken cancellationToken = default)` | S7F1. `AlreadyHave` says that a send would replace the host's own. |
| `SendAsync` | `ValueTask<GemProcessProgramAcknowledgement> SendAsync(string id, ReadOnlyMemory<byte> body, CancellationToken cancellationToken = default)` | S7F3. Does not ask first. |
| `SendFormattedAsync` | `ValueTask<GemProcessProgramAcknowledgement> SendFormattedAsync(GemFormattedProcessProgram program, CancellationToken cancellationToken = default)` | S7F23. |
| `ReadAvailabilityAsync` | `ValueTask<GemProcessProgramAvailability> ReadAvailabilityAsync(string id, CancellationToken cancellationToken = default)` | S7F33. |
| `ReadMatrixAsync` | `ValueTask<IReadOnlyList<GemProcessMatrixEntry>> ReadMatrixAsync(CancellationToken cancellationToken = default)` | S7F9. |

**Throws `SecsException`** while the machine is not communicating or is off-line, for a reply it
cannot read, and for one about another program or other material. Throws `SecsRefusedException`,
which is one, when a host that keeps no programs reports S9F3 or S9F5. None of these is spooled.

### `IGemProcessProgramStore`

`public interface IGemProcessProgramStore`

| Member | Signature | Answers |
| --- | --- | --- |
| `InquireAsync` | `ValueTask<GemProcessProgramGrant> InquireAsync(string id, int length, CancellationToken cancellationToken)` | S7F2 (PPGNT) |
| `SaveAsync` | `ValueTask<GemProcessProgramAcknowledgement> SaveAsync(string id, ReadOnlyMemory<byte> body, CancellationToken cancellationToken)` | S7F4 (ACKC7) |
| `LoadAsync` | `ValueTask<ReadOnlyMemory<byte>?> LoadAsync(string id, CancellationToken cancellationToken)` | S7F6, and the length in S7F34; `null` means no such program |
| `DeleteAsync` | `ValueTask<GemProcessProgramAcknowledgement> DeleteAsync(string id, CancellationToken cancellationToken)` | S7F18 |
| `DeleteAllAsync` | `ValueTask<GemProcessProgramAcknowledgement> DeleteAllAsync(CancellationToken cancellationToken)` | S7F18, for an S7F17 carrying an empty list - the host's own zero-length list and nothing else: a list holding an empty `PPID` names a program nobody has, and one holding something that is not text, or no body at all, is `LengthError` before a store is asked |
| `ListAsync` | `ValueTask<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken)` | S7F20 |

**The body passed to `SaveAsync` is only valid for the length of the call.** It is a window onto the
message that arrived, and that message is disposed as soon as the handler returns. Copy what you
keep.

Every method may be called from the connection's dispatch loop, so a slow one holds up every other
message on the link. Write a large program in the background and answer
`GemProcessProgramAcknowledgement.PerformedLater`.

### `GemInMemoryProcessProgramStore`

`public sealed class GemInMemoryProcessProgramStore : IGemProcessProgramStore`

| Member | Signature | Default |
| --- | --- | --- |
| `MaxIdLength` | `const int` | `120` - E5's cap on a PPID |
| `Capacity` | `int { get; set; }` | `64` programs |
| `MaxBodyLength` | `int { get; set; }` | 1 MiB |
| `Count` | `int { get; }` | |

Copies what it is given. Replacing an existing program is not a new slot, so it still fits at
capacity. An empty or over-long identifier is `InvalidId`.

### `GemFileProcessProgramStore`

`public sealed class GemFileProcessProgramStore : IGemProcessProgramStore`

One file per program, written through and renamed into place, adopting whatever is in the directory
when it is constructed. The mechanism is `DurableRecordDirectory`, shared as source with the four
transfer packages. **One store per directory.**

| Member | Signature | Notes |
| --- | --- | --- |
| ctor | `GemFileProcessProgramStore(string directory, ILogger<GemFileProcessProgramStore>? logger = null)` | Creates and scans the directory **here** rather than on first use, so a wrong path fails at start-up. `Capacity` is not enforced on what is adopted. |
| `Directory` | `string { get; }` | Where the records live, as a full path. |
| `Capacity`, `MaxBodyLength` | `int { get; set; }` | As the in-memory store's, and **not durable**: this machine's configuration, not anything a host said. |
| `Count` | `int { get; }` | |
| `Has` | `bool Has(string id)` | The cheap question, where `LoadAsync` reads a file. |
| `RecordExtension`, `PartialExtension` | `const string` | `.processprogram` and `.writing`. |

**The grant is computed, not remembered**, so this is the one durable store here with nothing in
flight for a restart to end: a machine that comes back answers `AlreadyHave` for a program it still
holds. A record the disk refuses to delete keeps its place in the index and the host is told
`PermissionNotGranted`, `ACKC7` having no code that means "I could not".

### `GemFileFormattedProcessProgramStore`

`public sealed class GemFileFormattedProcessProgramStore : IGemFormattedProcessProgramStore`

| Member | Signature | Notes |
| --- | --- | --- |
| ctor | `GemFileFormattedProcessProgramStore(string directory, ILogger<GemFileFormattedProcessProgramStore>? logger = null)` | As above. A record whose item is not a formatted program counts as unreadable and is left where it is. |
| `Directory` | `string { get; }` | |
| `Capacity` | `int { get; set; }` | `64`, not durable. |
| `Count` | `int { get; }` | |
| `Has` | `bool Has(string id)` | |
| `RecordExtension`, `PartialExtension` | `const string` | `.formattedprogram` and `.writing`. |

**A program is written down as the body S7F23 carries**, through the codec that writes it for the
wire - so there is no second format to keep in step by hand, and a record this version cannot read
is refused rather than mangled.

### `IGemFormattedProcessProgramStore`

`public interface IGemFormattedProcessProgramStore`

The structured half of stream 7, opt-in separately from the unformatted one.

| Member | Signature | Answers |
| --- | --- | --- |
| `SaveAsync` | `ValueTask<GemProcessProgramAcknowledgement> SaveAsync(GemFormattedProcessProgram program, CancellationToken cancellationToken)` | S7F24 (ACKC7) |
| `LoadAsync` | `ValueTask<GemFormattedProcessProgram?> LoadAsync(string id, CancellationToken cancellationToken)` | S7F26; `null` means no such program, and is answered with a zero-length list |
| `DeleteAsync` | `ValueTask<GemProcessProgramAcknowledgement> DeleteAsync(string id, CancellationToken cancellationToken)` | S7F18 |
| `DeleteAllAsync` | `ValueTask<GemProcessProgramAcknowledgement> DeleteAllAsync(CancellationToken cancellationToken)` | S7F18, for an S7F17 carrying an empty list - the host's own zero-length list and nothing else: a list holding an empty `PPID` names a program nobody has, and one holding something that is not text, or no body at all, is `LengthError` before a store is asked |
| `ListAsync` | `ValueTask<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken)` | S7F20 |

There is no `InquireAsync`: E5 has no load inquire of its own for a formatted program.

`DeleteAsync`, `DeleteAllAsync` and `ListAsync` are here because S7F17 and S7F19 are not
per-format. With both stores registered the equipment merges them: one directory with no identifier
listed twice, and a delete that any store accepted is ACKC7 0. A store that answers anything other
than `Accepted` or `NotFound` - `Busy`, `PerformedLater` - wins the merge, because telling a host
`Accepted` while one store is still working would have it believe the identifier is free.

Unlike the unformatted `SaveAsync`, nothing borrows the inbound message: the program was read out
of it before the call, so there is no copy to remember to make.

### `GemInMemoryFormattedProcessProgramStore`

`public sealed class GemInMemoryFormattedProcessProgramStore : IGemFormattedProcessProgramStore`

| Member | Signature | Default |
| --- | --- | --- |
| `Capacity` | `int { get; set; }` | `64` programs |
| `Count` | `int { get; }` | |

Replacing an existing program is not a new slot, so it still fits at capacity. An empty or
over-long identifier - over `GemInMemoryProcessProgramStore.MaxIdLength` - is `NotFound`.

### `GemFormattedProcessProgram`

`public sealed class GemFormattedProcessProgram`

S7F23's body as data: the four items E5 defines, in order.

| Member | Signature | Notes |
| --- | --- | --- |
| ctor | `GemFormattedProcessProgram(string id, string modelName, string softwareRevision, IReadOnlyList<GemProcessProgramCommand> commands)` | Copies `commands`. Throws `ArgumentNullException` for a null argument or a null command. |
| `Id` | `string { get; }` | PPID, trimmed. |
| `ModelName` | `string { get; }` | MDLN **as the host sent it**, trimmed. Not compared against `GemOptions.ModelName` - whether a machine accepts a recipe written for another model is the store's decision. |
| `SoftwareRevision` | `string { get; }` | SOFTREV as the host sent it, trimmed. |
| `Commands` | `IReadOnlyList<GemProcessProgramCommand> { get; }` | May be empty: a program with no commands is a program, which is a different answer from no such program. |
| `ToString` | `override string ToString()` | For example `RECIPE-7 (BRBTOS 1.0.0, 3 commands)`. |

### `GemProcessProgramCommand`

`public sealed class GemProcessProgramCommand`

| Member | Signature | Notes |
| --- | --- | --- |
| ctor | `GemProcessProgramCommand(ushort code, IReadOnlyList<GemProcessParameter> parameters)` | Copies `parameters`. Throws `ArgumentNullException` for a null list or a null parameter. |
| `Code` | `ushort { get; }` | CCODE, written as a `U2`. Any integer that fits is read; one that does not is ACKC7 5. |
| `Parameters` | `IReadOnlyList<GemProcessParameter> { get; }` | PPARM, each in the format it came in and text **not trimmed**: S7F26 has to give back what S7F23 sent. |
| `ToString` | `override string ToString()` | For example `CCODE 12 (3 parameters)`. |

### `GemProcessParameter`

`public sealed class GemProcessParameter : IEquatable<GemProcessParameter>`

One PPARM: text, a flag or a number, or several of one of them. It keeps its own copy of the item,
so it outlives the message. The format is part of the value, so 350 as text, as an `I4` and as an
`F8` are three different parameters.

| Member | Signature | Notes |
| --- | --- | --- |
| implicit | from `string`, `bool`, `int`, `double` | `A`, `Boolean`, `I4`, `F8`. |
| `From` | `static GemProcessParameter From(SecsItem value)` | Any other format, or several values. Throws `ArgumentException` for a list or for binary, which no PPARM is. The item stays the caller's. |
| `ToItem` | `SecsItem ToItem()` | A new item each time, the caller's to dispose. |
| `Format` | `SecsFormat { get; }` | |
| `Count` | `int { get; }` | How many values, or characters of text. |
| `Text` | `string? { get; }` | `null` for a parameter that is not text. |
| `Flag` | `bool? { get; }` | The first value; `null` for one that is not a flag, or has none. |
| `Number` | `double? { get; }` | The first value; `null` for one that is not a number, or has none. An integer past 2^53 is rounded here and not in `ToItem`. |

### `GemProcessCapabilities`

`public sealed class GemProcessCapabilities` - S7F22's body: what a machine takes in a formatted
program.

| Member | Signature | Notes |
| --- | --- | --- |
| ctor | `GemProcessCapabilities(string modelName, string softwareRevision, IReadOnlyList<GemProcessCommandSpecification> commands)` | Throws `ArgumentException` for one CCODE twice. |
| `ModelName`, `SoftwareRevision` | `string { get; }` | MDLN and SOFTREV, which a program is written for. |
| `MaximumCommands` | `uint { get; init; }` | CMDMAX. Nought sets no limit. |
| `MaximumBytes` | `uint { get; init; }` | BYTMAX. Nought sets no limit. |
| `Commands` | `IReadOnlyList<GemProcessCommandSpecification> { get; }` | |
| `Find` | `GemProcessCommandSpecification? Find(ushort code)` | |

### `GemProcessCommandSpecification`

`public sealed class GemProcessCommandSpecification` - one command code.

| Member | Signature | Notes |
| --- | --- | --- |
| ctor | `GemProcessCommandSpecification(ushort code, string name, IReadOnlyList<GemProcessParameterSpecification> parameters)` | CCODE, CNAME, and the parameters in their order. |
| `IsRequired` | `bool { get; init; }` | RQCMD: a program without the command is not accepted. |
| `BlockDefinition` | `sbyte { get; init; }` | BLKDEF: whether the command starts or ends a block. Carried, and not checked. |
| `Before`, `ImmediatelyBefore`, `NotBefore`, `After`, `ImmediatelyAfter`, `NotAfter` | `IReadOnlyList<ushort> { get; init; }` | BCDS, IBCDS, NBCDS, ACDS, IACDS and NACDS: which commands may stand around this one. Carried, and not checked. |

### `GemProcessParameterSpecification`

`public sealed class GemProcessParameterSpecification` - one parameter of a command.

| Member | Signature | Notes |
| --- | --- | --- |
| ctor | `GemProcessParameterSpecification(string name, GemProcessParameterKind kind)` | PNAME, and `Numeric`, `Text` or `Boolean`. The kind decides which items follow in S7F22. |
| `IsRequired` | `bool { get; init; }` | RQPAR. |
| `Default` | `GemProcessParameter? { get; init; }` | PDFLT. |
| `MaximumCount` | `uint { get; init; }` | PMAX: how many values, or characters of text. Nought sets no limit. |
| `LowerLimit`, `UpperLimit` | `GemProcessParameter? { get; init; }` | LLIM and ULIM, for a number. Both ends are allowed. |
| `Units`, `ResolutionCode`, `Resolution` | `string`, `sbyte`, `GemProcessParameter?` `{ get; init; }` | UNITS, RESC and RESV, for a number. Carried, and not checked. |
| `Templates` | `IReadOnlyList<string> { get; init; }` | STEMP, for text. A text is right when it begins with one of them. None allows any text. |

### `IGemProcessProgramVerifier`

`public interface IGemProcessProgramVerifier`

| Member | Signature | Notes |
| --- | --- | --- |
| `VerifyAsync` | `ValueTask<GemProcessProgramVerification> VerifyAsync(GemFormattedProcessProgram program, CancellationToken cancellationToken)` | Called from `GemEquipment.RunAsync`'s loop, after the acknowledgement went out, for each S7F31 accepted and each S7F23 stored. One that throws is reported as `Described`. |

### `GemCapabilityVerifier`

`public sealed class GemCapabilityVerifier : IGemProcessProgramVerifier`

Holds a program against a `GemProcessCapabilities`, on either end: `Verify(program)` is the same
check without waiting. It does not check the order of the commands or their blocks.

### `GemProcessProgramVerification`

`public sealed class GemProcessProgramVerification` - S7F27's body.

| Member | Signature | Notes |
| --- | --- | --- |
| ctor | `GemProcessProgramVerification(string programId, IReadOnlyList<GemProcessProgramError> errors)` | |
| `ProgramId` | `string { get; }` | PPID. |
| `Errors` | `IReadOnlyList<GemProcessProgramError> { get; }` | None for a good program. |
| `IsAccepted` | `bool { get; }` | Whether there is no error in the list. An entry with the code `Accepted` is not one. |

`GemProcessProgramError` is one entry: `Code`, a `GemProcessProgramErrorCode`; `CommandNumber`,
SEQNUM, the first command being 1 and nought being the program as a whole; and `Text`, ERRW7.

### `GemProcessProgramErrorCode`

`public enum GemProcessProgramErrorCode : byte` - ACKC7A: `Accepted` 0, `ModelInconsistent` 1,
`SoftwareRevisionInconsistent` 2, `InvalidCommandCode` 3, `InvalidParameter` 4, `Described` 5 (the
text says what) and `Other`, 6 to 63, which the table reserves.

### `GemProcessProgramAvailability`

`public sealed class GemProcessProgramAvailability` - S7F34's body: `ProgramId`,
`UnformattedLength` and `FormattedLength`, each nought when the machine does not have that form, and
`IsAvailable`.

### `IGemProcessMatrix`

`public interface IGemProcessMatrix`

Which program a machine runs on which material. A material has one program; a program may be for any
number of materials.

| Member | Signature | Answers |
| --- | --- | --- |
| `FindProgramAsync` | `ValueTask<string?> FindProgramAsync(string material, CancellationToken cancellationToken)` | S7F7 and S7F35. `null` for material with no program, which is answered with a zero-length list |
| `ListAsync` | `ValueTask<IReadOnlyList<GemProcessMatrixEntry>> ListAsync(CancellationToken cancellationToken)` | S7F9 |
| `UpdateAsync` | `ValueTask<GemProcessProgramAcknowledgement> UpdateAsync(IReadOnlyList<GemProcessMatrixEntry> entries, CancellationToken cancellationToken)` | S7F11. Anything but an acceptance has to mean that nothing changed |
| `DeleteAsync` | `ValueTask<GemProcessProgramAcknowledgement> DeleteAsync(IReadOnlyList<GemProcessMatrixEntry> entries, CancellationToken cancellationToken)` | S7F13, likewise |
| `SelectModeAsync` | `ValueTask<GemProcessProgramAcknowledgement> SelectModeAsync(byte mode, CancellationToken cancellationToken)` | S7F15. What `MMODE` means is the machine's own |

An S7F11 or S7F13 that cannot be read whole is `LengthError` and reaches no method. So is one with a
binary `MID`. An S7F7 or S7F35 that cannot be read is answered with a zero-length list and logged,
and an S7F15 with `ModeUnsupported`.

### `GemInMemoryProcessMatrix`

`public sealed class GemInMemoryProcessMatrix : IGemProcessMatrix`

| Member | Signature | Default |
| --- | --- | --- |
| `Capacity` | `int { get; set; }` | `4096` materials. A matrix already over it can still move and remove what it has |
| `Modes` | `IReadOnlyCollection<byte> { get; set; }` | None, so every S7F15 is `ModeUnsupported` |
| `Mode` | `byte? { get; }` | `null` until a host selects one |
| `Count` | `int { get; }` | |

| The message | ACKC7 |
| --- | --- |
| is empty, or has a program with no material, or an empty name | `LengthError` |
| gives one material to two programs | `PermissionNotGranted` |
| would go over `Capacity` | `MatrixOverflow` |
| deletes a material the program does not have | `NotFound` |

### `GemFileProcessMatrix`

`public sealed class GemFileProcessMatrix : IGemProcessMatrix`

The same rules, over a directory.

| Member | Signature | Notes |
| --- | --- | --- |
| ctor | `GemFileProcessMatrix(string directory, ILogger<GemFileProcessMatrix>? logger = null)` | Creates and reads the directory here. A record it cannot read is logged and left alone, and the next one is written beside it. |
| `Directory` | `string { get; }` | |
| `Capacity`, `Modes`, `Mode`, `Count` | | As above. `Mode` is kept through a restart; `Capacity` and `Modes` are the machine's and are not. |
| `RecordExtension`, `PartialExtension` | `const string` | `.processmatrix` and `.writing`. |

The matrix and the mode are one record, replaced with a rename at each change. A write the disk
refuses throws `IOException` and changes nothing.

### `GemProcessMatrixEntry`

`public sealed class GemProcessMatrixEntry`

| Member | Signature | Notes |
| --- | --- | --- |
| ctor | `GemProcessMatrixEntry(string programId, IReadOnlyList<string> materials)` | The materials are copied. |
| `ProgramId` | `string { get; }` | `PPID` |
| `Materials` | `IReadOnlyList<string> { get; }` | Each `MID` |

### `GemMaterialProcessProgram`

`public sealed class GemMaterialProcessProgram` - what S7F36 carries.

| Member | Signature | Notes |
| --- | --- | --- |
| `Material` | `string { get; }` | `MID` |
| `ProgramId` | `string { get; }` | `PPID` |
| `Body` | `ReadOnlyMemory<byte> { get; }` | `PPBODY`, the caller's own copy |

### `GemProcessProgramGrant`

`public enum GemProcessProgramGrant : byte` - S7F2 PPGNT.

| Member | Value |
| --- | --- |
| `Ok` | 0 |
| `AlreadyHave` | 1 |
| `NoSpace` | 2 |
| `InvalidId` | 3 |
| `Busy` | 4 |
| `WillNotAccept` | 5 |
| `Other` | 6 |

### `GemProcessProgramAcknowledgement`

`public enum GemProcessProgramAcknowledgement : byte` - ACKC7.

| Member | Value |
| --- | --- |
| `Accepted` | 0 |
| `PermissionNotGranted` | 1 |
| `LengthError` | 2 |
| `MatrixOverflow` | 3 |
| `NotFound` | 4 |
| `ModeUnsupported` | 5 |
| `PerformedLater` | 6 |
| `Other` | 7 |

ACKC7 has no code for "that body made no sense", so a PPBODY that did not arrive as a binary item
is answered `LengthError` rather than stored as an empty program.

---

## Every acknowledgement's reserved range

**The acknowledgement items this package reads give E5 a reserved range**, and each of
those enums now has a member at the first reserved code - named `Other` except where a single
non-zero member already covered the whole range:

| item | named codes | reserved | member at the boundary |
| --- | --- | --- | --- |
| `OFLACK` | 0 | 1-63 | `GemOfflineAcknowledgement.Other` |
| `ONLACK` | 0-2 | 3-63 | `GemOnlineAcknowledgement.Other` |
| `EAC` | 0-3 | 4-63 | `GemEquipmentConstantAcknowledgement.Other` |
| `TIACK` | 0-1 | 2-63 | `GemTimeAcknowledgement.Other` |
| `DRACK` | 0-4 | 5-63 | `GemDefineReportAcknowledgement.Other` |
| `LRACK` | 0-5 | 6-63 | `GemLinkReportAcknowledgement.Other` |
| `ERACK` | 0-1 | 2-63 | `GemEnableEventAcknowledgement.Other` |
| `ACKC5` | 0 | 1-63 | `GemAlarmAcknowledgement.Error` |
| `ACKC6` | 0 | 1-63 | `GemReportAcknowledgement.Error` |
| `RSDA` | 0-2 | 3-63 | `GemSpooledDataAcknowledgement.Other` |
| `ACKC10` | 0-2 | 3-63 | `GemTerminalAcknowledgement.Other` |
| `PPGNT` | 0-5 | 6-63 | `GemProcessProgramGrant.Other` |
| `ACKC7A` | 0-5 | 6-63 | `GemProcessProgramErrorCode.Other` |
| `ACKC7` | 0-6 | 7-63 | `GemProcessProgramAcknowledgement.Other` |
| `HCACK` | 0-6 | 7-63 | `GemHostCommandAcknowledgement.Other` |
| `CPACK` | 1-3 | 4-63, and 0 | `GemCommandParameterAcknowledgement.Other` |
| `CMDA` | 0-2 | 3-63 | `GemRemoteCommandAcknowledgement.Other` |
| `GRANT6` | 0-2 | 3-63 | `GemMultiBlockGrant.Other` |
| `GRANT` | 0-3 | 4-63 | `GemGrant.Other` |
| `SPAACK` | 0 | 1-63 | `GemServiceProgramAcknowledgement.Error` |
| `CSAACK` | 0-3 | 4-63 | `GemServiceProgramRunAcknowledgement.Other` |
| `RAC` | 0-1 | 2-63 | `GemResetAcknowledgement.Other` |
| `COMMACK` | 0-1 | 2-63 | `GemCommunicationAcknowledgement.Other` |
| `TIAACK` | 0-5 | 6-63 | `GemTraceAcknowledgement.Other` |
| `RSPACK` | 0-1 | 2-63 | `GemSpoolSelectionAcknowledgement.Other` |
| `STRACK` | 1-4 | 5-63, and 0 | `GemSpoolStreamAcknowledgement.Other` |
| `VLAACK` | 0-2 | 3-63 | `GemLimitDefinitionAcknowledgement.Other` |
| `LVACK` | 0-4 | 5-63 | `GemLimitVariableAcknowledgement.Other` |
| `LIMITACK` | 0-7 | 8-63 | `GemVariableLimitAcknowledgement.Other` |
| `ACKC6` | 0 | 1-63 | `GemReportAcknowledgement.Error` |

`ACKC7` is read at **six** sites now, `PPGNT` at **one**, `CMDA` at **five**, `GRANT` at
**two** and `CPACK` at **one** - inside S2F42's list, so it is driven in
`GemHostCommandResultTests` rather than beside the others, and the counts matter more than the table above: the stream 7 sweep
added two `CMDA` readers, a control moved the boundary at one of them, and the whole suite stayed
green. The same hole `ACKC7` had when one of its three sites was driven.

**The matrix chapter counted them again and found four readers that had never been driven at
all** - the plain verify, the formatted verify, the availability question and the formatted load
inquire, all written chapters earlier, all passing every comparison because a comparison looks at
the enum and not at the call. None of them was wrong; what was missing was the proof. Every site is
driven now, which is the only check that catches this - a boundary that is right in the enum and
right in the table and unused in *one* reader passes everything else.

`GemHost` folds the whole reserved range onto that member and logs the arriving code, which is the
only place it survives. **Twelve of the first thirteen used to cast the code straight to its
enum**, so an equipment answering S1F18 with 40 produced an `ONLACK` value with no name and a
caller switching on it fell through every case. `HCACK` was fixed on its own two chapters earlier;
the rest were found at once by the catalogue's fourth provenance measure and are guarded now.

**The fourteenth was missed anyway**, which is the part worth recording. `CMDA` arrived with S2F21
in the coverage sweep, written with the item's three named codes and no member at 3 - the same hole,
in the chapter after the one that closed the twelve. Comparing the enum with the table did not catch
it, because the table was never consulted for a brand-new enum; what caught it was the repository's
rule that an item served from two packages must mean one thing. The lesson is that an enum and its
reader written in the same sitting get no second pair of eyes, and the item's table is the only
second pair there is.

`GRANT6`, which only S6F6 has, is not `GRANT`, which names four codes and reserves from 4. One
code's difference, so a catch-all copied
across would read a machine's reserved 3 as a refusal it never made.

**Every one is read with that fold now.** `COMMACK`, `TIAACK` and `RAC` were cast as they arrived,
because the catalogue this package was written from had no reserved range for them.

Both halves are tested: one file compares each enum's boundary with its item's table, and another
makes a machine answer 40 and drives every reader that can meet one. The comparison alone would
pass a boundary that is right in the enum and unused in the reader.

---

## The host side

### `GemHost`

`public sealed class GemHost : IAsyncDisposable`

The other end of `GemEquipment`. One instance sits on one `HsmsConnection`; it does not run the
connection, and unlike the equipment it has no loop of its own - a host is an application with its
own control flow, and E30 gives the *equipment* the duty of retrying until communications are
established.

| Member | Signature | Notes |
| --- | --- | --- |
| ctor | `GemHost(GemHostOptions options, HsmsConnection connection, TimeProvider? timeProvider = null, ILogger<GemHost>? logger = null, IGemProcessProgramStore? processPrograms = null, IGemFormattedProcessProgramStore? formattedProcessPrograms = null, IGemProcessMatrix? processMatrix = null)` | The last three are what this host keeps for its machines, and `null` means none. |
| `HandledMessages` | `static IReadOnlyList<(byte Stream, byte Function)> { get; }` | S1F1, S1F13, S2F17, S2F25, S5F1, S5F9, S5F11, S5F15, S6F1, S6F3, S6F5, S6F9, S6F11, S6F13, S7F27, S7F29, S10F1, S10F7 and stream 9 functions 1 through 13 - everything a machine may send a host unprompted, plus the time and the loopback, which either end may ask for. |
| `ProcessProgramMessages` | `static IReadOnlyList<(byte Stream, byte Function)> { get; }` | S7F1, S7F3 and S7F5 from a machine, declared only by a host that keeps programs. |
| `FormattedProcessProgramMessages` | `static IReadOnlyList<(byte Stream, byte Function)> { get; }` | S7F23 and S7F25, the same way. |
| `SharedProcessProgramMessages` | `static IReadOnlyList<(byte Stream, byte Function)> { get; }` | S7F33, declared with either. |
| `ProcessMatrixMessages` | `static IReadOnlyList<(byte Stream, byte Function)> { get; }` | S7F7, S7F9 and S7F35, declared only by a host that knows which program is for which material. |
| `IsCommunicating` | `bool { get; }` | Set by an accepted S1F13 in either direction, cleared when the link leaves Selected. **Not** the same question as `HsmsConnection.IsSelected`: that is a socket, this is an agreement. |
| `HandleAsync` | `ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)` | Handles one inbound primary. Wired to every pair in `HandledMessages`. |
| `EventReportReceived` | `event EventHandler<GemEventReportEventArgs>?` | S6F11 and S6F13, before the acknowledgement. `GemEventReportEventArgs.Function` says which. **Not raised** for a body this end cannot read whole - a `DATAID` no `U4` holds, a `CEID` that is not a number, one report without a readable `RPTID`, one value of an S6F13 without its `VID`: answered `ACKC6` 1 and logged, because the arguments hold numbers and nought is a real one. |
| `AlarmReceived` | `event EventHandler<GemHostAlarmEventArgs>?` | S5F1, before the acknowledgement. **Not raised** for a body that is not an `ALCD` fitting a byte, an `ALID` that is a number and an `ALTX` - answered `ACKC5` 1 and logged. |
| `ExceptionReceived` | `event EventHandler<GemHostExceptionEventArgs>?` | S5F9, S5F11 and S5F15, with `GemExceptionStage` saying which. Separate from `AlarmReceived`: an alarm has a number and a state a host can read back, and an exception is named by text and can offer recoveries. **Not raised** for a body this end cannot read, which is confirmed - the confirmation is a header and cannot refuse - and logged. A `TIMESTAMP` that will not parse is the exception to that: `PostedAt` is null. |
| `MultiBlockNotAllowed` | `event EventHandler<GemMultiBlockNotAllowedEventArgs>?` | S10F7: a terminal cannot show several blocks, so send the text again with S10F3. The row has no reply. **Not raised** for a `TID` that does not fit a byte, which is only logged. |
| `MultiBlockInquired` | `event EventHandler<GemMultiBlockInquiryEventArgs>?` | S6F5, before the grant. **Grants by default**, so a host with no handler says yes - a handshake whose only purpose is to let a host refuse should not refuse by silence. **Not raised** for an inquire this end cannot read - a body of the wrong shape, a `DATAID` no `U4` holds, a `DATALENGTH` that is not a number or that no `U4` holds - which is answered `NoSpace` and logged; it used to be raised with nought for the length. |
| `ProcessProgramVerified` | `event EventHandler<GemProcessProgramVerificationEventArgs>?` | S7F27, what a check of a program found. **Not raised** for a body this end cannot read whole, which is confirmed - S7F28 is a header and cannot refuse - and logged: a result with an entry missing could pass for a good program. |
| `ProcessProgramVerificationInquired` | `event EventHandler<GemProcessProgramVerificationInquiryEventArgs>?` | S7F29. **Grants by default**, like S6F5. **Not raised** for a `LENGTH` this end cannot read, answered `WillNotAccept`, or one no `U4` holds, answered `NoSpace`. |
| `TraceDataReceived` | `event EventHandler<GemTraceDataEventArgs>?` | S6F1. The samples are a view into the arriving message and die with the handler. **Not raised** when `TRID` or `SMPLN` is not a number a `U4` holds, the samples are not a list, or that list is not whole samples of the variables this host's `StartTraceAsync` named - `ACKC6` 1 and a log line - but raised with `SampledAt` null for a time that will not parse. |
| `TraceReportReceived` | `event EventHandler<GemTraceReportEventArgs>?` | S6F27. The values are views into the arriving message and die with the handler. **Not raised** when a field cannot be read: that is logged, and answered with S6F28 like every other, since S6F28 has no code. |
| `DiscreteDataReceived` | `event EventHandler<GemDiscreteDataEventArgs>?` | S6F3 and S6F9. A machine may report every event with S6F3, so a host that has to work with any machine listens to this and to `EventReportReceived`. A handler that sets nothing accepts. **Not raised** for a body this end cannot read whole: answered `ACKC6` 1 and logged. |
| `TerminalRequestReceived` | `event EventHandler<GemTerminalRequestEventArgs>?` | S10F1 - something an operator typed. There is a person waiting, so a handler that cannot deal with it now should say so in the acknowledgement rather than accept and drop it. A list of blocks where S10F1 carries one is raised with every line, joined by a newline. **Not raised** for a body that is not a `TID` fitting a byte and a text - answered `ACKC10` 1, will not display, and logged. |
| `OnlineRequested` | `event EventHandler<GemOnlineRequestEventArgs>?` | S1F1, before the answer. S1F2 lets the machine on-line, and S1F0 does not. **Allows by default**. |
| `ErrorReported` | `event EventHandler<GemHostErrorEventArgs>?` | Stream 9. No reply exists to send. A request the report is about ends with `SecsRefusedException` as well. |
| `CommunicationStateChanged` | `event EventHandler<GemHostCommunicationStateChangedEventArgs>?` | |

**Requests.** Every primary `GemEquipment` answers has one, which a test asserts rather than this
table claiming it.

| Method | Sends | Returns |
| --- | --- | --- |
| `AreYouThereAsync` | S1F1 | `GemEquipmentIdentity?` - `null` for the S1F0 off-line equipment answers with, and for a zero-length list. **Throws `SecsException`** for anything else that is not two items |
| `EstablishCommunicationsAsync` | S1F13 | `GemCommunicationAcknowledgement`; sets `IsCommunicating` when accepted |
| `ReadStatusAsync(svids)` | S1F3 | `SecsMessage` - **the caller disposes it**. Empty list asks for every status variable. Throws `SecsException` when another number of values came back than was asked for, except none at all: they carry no identifiers, so none could be told apart |
| `ReadFormattedStatusAsync(formCode)` | S1F5 | `SecsMessage` - **the caller disposes it**. A zero-length body means no such form. Which form a code selects is the machine's to document; `SFCD` has no table |
| `ReadFixedFormAsync(formCode)` | S1F7 | `SecsMessage` - **the caller disposes it**. S1F5's twin with an `SVNAME` beside every value, for a host meeting a machine for the first time |
| `RequestMaterialTransferStatusAsync()` | S1F9 | `GemMaterialTransferStatus` - what its input port and its output port are doing. A reply with nothing in it is a machine without material ports. **Throws `SecsException`** for one that carries something else, a status that is not one byte included |
| `ReadStatusNamelistAsync(svids)` | S1F11 | `IReadOnlyList<GemVariableDescription>`. Read whole or not at all - see below the table |
| `ReadDataVariableNamelistAsync(vids)` | S1F21 | `IReadOnlyList<GemVariableDescription>` - data variables only. A status variable asked for here comes back with `Exists` false, like an identifier the machine has not got, which is what lets a host read the two lists side by side. Read whole or not at all |
| `ReadCollectionEventNamelistAsync(ceids)` | S1F23 | `IReadOnlyList<GemEventDescription>` - the name and the variables each event is about. The machine's own account, not the reports the host has linked. Read whole or not at all, each event's variables included |
| `RequestOfflineAsync` | S1F15 | `GemOfflineAcknowledgement` |
| `RequestOnlineAsync` | S1F17 | `GemOnlineAcknowledgement` |
| `ReadConstantsAsync(ecids)` | S2F13 | `SecsMessage` - **the caller disposes it**. Throws as `ReadStatusAsync` does |
| `WriteConstantsAsync(values)` | S2F15 | `GemEquipmentConstantAcknowledgement`. The value items are placed in the request and disposed with it |
| `ReadClockAsync` | S2F17 | `DateTimeOffset?` in UTC; `null` when TIME was none of E5's three forms |
| `ResetAsync(code)` | S2F19 | `GemResetAcknowledgement`. **Accepted, not done**: the machine answers before it resets, so `Ok` can be followed by the link going away. Sends `RIC` as a `U1` and reads a `U1` or a `B` alike |
| `SetClockAsync(when)` | S2F31 | `GemTimeAcknowledgement`. `null` sends this host's current time |
| `ReadConstantNamelistAsync(ecids)` | S2F29 | `IReadOnlyList<GemConstantDescription>`. Read whole or not at all |
| `DefineReportsAsync(reports)` | S2F33 | `GemDefineReportAcknowledgement` |
| `DeleteAllReportsAsync` | S2F33, empty | `GemDefineReportAcknowledgement`. Worth doing before defining a set, so a host inherits nothing from whoever had the link last |
| `LinkEventsAsync(links)` | S2F35 | `GemLinkReportAcknowledgement` |
| `EnableEventsAsync(enable, ceids)` | S2F37 | `GemEnableEventAcknowledgement`. Empty list means every event |
| `SendCommandAsync(command, parameters)` | S2F41 | `GemHostCommandAcknowledgement`. **`CompletionLater` (4) is a success**. Drops the parameters S2F42 names; see the next row |
| `SendHostCommandAsync(command, parameters)` | S2F41 | `GemHostCommandResult` - `HCACK` and every `CPNAME`/`CPACK` entry of S2F42's list, in order. A `CPACK` outside the table (zero included) or missing reads as `Other`, never dropped; a reserved one is logged. A name echoed as a number reads as its digits. Throws `SecsException` when S2F42 carried no `HCACK` |
| `SendRemoteCommandAsync(command)` | S2F21 | `GemRemoteCommandAcknowledgement`. The same command table, the same control-state rule, and three codes instead of seven - so "will complete later" arrives as `CannotPerformNow`. A host that needs the distinction sends S2F41 with an empty parameter list |
| `InquireServiceProgramAsync(id, length)` | S2F1 | `GemGrant`. **Not optional before a send**: S2F3 carries no `SPID`, so this is where the identifier comes from. The grant is consumed by one send |
| `SendServiceProgramAsync(program)` | S2F3 | `GemServiceProgramAcknowledgement`. Bytes, exactly as given |
| `RequestServiceProgramAsync(id)` | S2F5 | `ReadOnlyMemory<byte>?`. A zero-length `SPD` reads as null; the row carries no acknowledgement to put a refusal in. **Throws `SecsException`** for a body that is there and is not binary |
| `RunServiceProgramAsync(id)` | S2F7 | `GemServiceProgramRunAcknowledgement`. Accepted means it started, not that it finished |
| `ReadServiceProgramResultsAsync(id)` | S2F9 | `SecsItem?` - `SPR`, **the caller's to dispose**, or null for a program that has not run or produced nothing. **Throws `SecsException`** for a list |
| `ListServiceProgramsAsync` | S2F11 | `IReadOnlyList<string>`. **Throws `SecsException`** for an entry that is not text |
| `InitiateProcessingAsync(programId, location, materials)` | S2F27 | `GemRemoteCommandAcknowledgement`. **Refused by default** at the other end - starting processing is the machine doing something |
| `InquireMultiBlockAsync(dataId, length)` | S2F39 | `GemGrant`. **S6F5 the other way round**: a host asking the machine, where S6F5 is the machine asking a host. **Granted by default** |
| `SelectSpoolingAsync(streams)` | S2F43 | `GemSpoolSelectionReply`. **Says what is spooled, not what is not**: the message is the whole selection, a stream with no functions means all of it, and an empty request turns spooling off. One stream in error and nothing changes. Throws `SecsException` when S2F44 was not an acknowledgement and a list |
| `ReadReportIdsAsync` | S2F51 | `IReadOnlyList<ulong>` - every report that is defined |
| `ReadReportDefinitionsAsync(reportIds)` | S2F53 | `IReadOnlyList<GemReportDefinition>`. An empty list asks for all. Read whole or not at all, like every listing here: one entry that cannot be read throws `SecsException` |
| `ReadEventLinksAsync(ceids)` | S2F55 | `IReadOnlyList<GemEventLinks>`. An empty list asks for all |
| `ReadEnabledEventsAsync` | S2F57 | `IReadOnlyList<ulong>` |
| `ReadSpoolingAsync` | S2F59 | `IReadOnlyList<GemSpoolSelection>`, each function named, which `SelectSpoolingAsync` takes back as it is |
| `ReadTraceIdsAsync` | S2F61 | `IReadOnlyList<ulong>` |
| `ReadTracesAsync(traceIds)` | S2F63 | `IReadOnlyList<GemTraceRequest>`. An empty list asks for all; a trace that is not running has a `TotalSamples` of nought. The host divides the S6F1 groups of the traces it reads from then on |
| `LoopbackAsync(body)` | S2F25 | `bool` - whether the machine echoed exactly what it was sent. A loopback whose answer you have to compare yourself is a loopback half done |
| `LoopbackDataAsync(body)` | S2F25 | `ReadOnlyMemory<byte>` - the echoed bytes, for a caller that wants to look at them |
| `EnableAlarmAsync(enable, alarmId)` | S5F3 | `GemAlarmAcknowledgement`. Zero as the identifier means all of them. ALED is sent as E5 defines it: a `B[1]` whose top bit is the choice |
| `ListAlarmsAsync(alarmIds)` | S5F5 | `IReadOnlyList<GemAlarmReport>` - which alarms are *in alarm*. Read whole or not at all, `ALCD` included: its top bit is whether the alarm is set, so one read as nought had cleared |
| `ListEnabledAlarmsAsync` | S5F7 | `IReadOnlyList<GemAlarmReport>` - which the host has asked to hear about. A different question, read the same way |
| `RecoverExceptionAsync(exceptionId, action)` | S5F13 | `GemExceptionRecoveryResult`. Accepted is not recovered: S5F15 says how it ended. Throws `SecsException` when the reply carried no `ACKA` or named another exception |
| `AbortExceptionRecoveryAsync(exceptionId)` | S5F17 | `GemExceptionRecoveryResult`, and throws for the same two |
| `RequestEventReportAsync(ceid)` | S6F15 | `SecsMessage` - **the caller disposes it**. A zero-length body means no such event. `ReadEventReport` reads it |
| `RequestAnnotatedEventReportAsync(ceid)` | S6F17 | `SecsMessage` - **the caller disposes it**. The same with each value's `VID` |
| `ReadEventReport(reply)` | - | `GemReceivedEventReport?`, out of an S6F16 or S6F18: `null` for an event the machine does not have. **Static.** The values are views into `reply`. **Throws `SecsException`** for a body it cannot read whole, and `ArgumentException` for another message |
| `RequestReportAsync(rptid)` | S6F19 | `SecsMessage` - **the caller disposes it** |
| `RequestAnnotatedReportAsync(rptid)` | S6F21 | `SecsMessage` - **the caller disposes it**. S6F19 with each value's `VID`. A zero-length body means no such report |
| `ReadAnnotatedReport(reply)` | - | `IReadOnlyList<GemAnnotatedValue>` - `VariableId` and `Value`, out of an S6F22. **Static.** Each `Value` is a view into `reply`. **Throws `SecsException`** for an entry that is not a `VID` and a value |
| `RequestDataTransferAsync(dataid)` | S6F7 | `SecsMessage` - **the caller disposes it**. A zero-length body means the machine has nothing under that number |
| `ReadDiscreteData(reply)` | - | `GemDiscreteData?`, out of an S6F8: `null` for nothing. **Static.** The values are views into `reply`. **Throws `SecsException`** for a body it cannot read whole |
| `RequestSpooledDataAsync(request)` | S6F23 | `GemSpooledDataAcknowledgement`. Accepted means the equipment agreed, not that the messages have arrived |
| `InquireProcessProgramAsync(id, length)` | S7F1 | `GemProcessProgramGrant` |
| `SendProcessProgramAsync(id, body)` | S7F3 | `GemProcessProgramAcknowledgement` |
| `RequestProcessProgramAsync(id)` | S7F5 | `ReadOnlyMemory<byte>?` - `null` is the zero-length refusal S7F6 uses, because it has no code for one. **Throws `SecsException`** for a `PPBODY` that is there and is not a `B`: the machine has the program. **And for one under another `PPID`**, because the bytes come back alone; an empty `PPID` is a machine that did not say |
| `ReadProcessProgramAvailabilityAsync(id)` | S7F33 | `GemProcessProgramAvailability`, a length for each form. **Throws `SecsException`** for a reply this end cannot read, or one naming another program |
| `DeleteProcessProgramsAsync(ids)` | S7F17 | `GemProcessProgramAcknowledgement`. Empty list means every program |
| `ListProcessProgramsAsync` | S7F19 | `IReadOnlyList<string>`. **Throws `SecsException`** for a `PPID` that is not text or is blank |
| `SendFormattedProcessProgramAsync(program)` | S7F23 | `GemProcessProgramAcknowledgement` |
| `RequestFormattedProcessProgramAsync(id)` | S7F25 | `GemFormattedProcessProgram?` - `null` is the zero-length refusal. **Throws `SecsException`** for a program this end cannot read, one in a flavour it does not represent included |
| `UpdateProcessMatrixAsync(entries)` | S7F11 | `GemProcessProgramAcknowledgement` |
| `DeleteProcessMatrixEntriesAsync(entries)` | S7F13 | `GemProcessProgramAcknowledgement`. Name every material: what a program with none means is in no source |
| `ReadProcessMatrixAsync()` | S7F9 | `IReadOnlyList<GemProcessMatrixEntry>`. Read whole or not at all |
| `ReadProgramForMaterialAsync(material)` | S7F7 | `string?` - `null` for material with no program. **Throws `SecsException`** for a reply about other material |
| `RequestProgramForMaterialAsync(material)` | S7F35 | `GemMaterialProcessProgram?` - `null` when the machine has none to send. **Throws `SecsException`** for a reply about other material, or a `PPBODY` that is not a `B` |
| `SelectProcessMatrixModeAsync(mode)` | S7F15 | `GemProcessProgramAcknowledgement` |
| `ReadProcessCapabilitiesAsync()` | S7F21 | `GemProcessCapabilities`. Read whole or not at all: **throws `SecsException`** rather than leaving a command out |
| `VerifyProcessProgramAsync(program)` | S7F31 | `GemProcessProgramAcknowledgement`, which says whether the machine took the program to check. What it found comes in `ProcessProgramVerified` |
| `DefineVariableLimitsAsync(definitions)` | S2F45 | `GemVariableLimitReply`: VLAACK, and what was wrong. All or nothing. An empty list deletes every limit on the machine. Throws `SecsException` when S2F46 was not an acknowledgement and a list |
| `DeleteAllVariableLimitsAsync` | S2F45, empty | `GemVariableLimitReply` |
| `ReadVariableLimitsAsync(variableIds)` | S2F47 | `IReadOnlyList<GemVariableLimitAttributes>`. Empty list asks about every variable that can have limits, whether or not it has any. Read whole or not at all: a limit left out is one the host thinks is not being watched |
| `StartTraceAsync(trace)` | S2F23 | `GemTraceAcknowledgement`. Throws `ArgumentOutOfRangeException` for a period the `hhmmsscc` field cannot carry, rather than spending a round trip on arithmetic the host could have done |
| `StopTraceAsync(traceId)` | S2F23 asking for no samples | `GemTraceAcknowledgement`. Accepted for a trace that was not running |
| `CreateReportAsync(reportId, variableIds, dataSource)` | S17F1 | `GemReportResult`. Throws `SecsException` for a reply about another report, as every method of stream 17 does |
| `DeleteReportsAsync(reportIds)` | S17F3 | `GemReportListResult`. An empty list deletes every report |
| `CreateTraceAsync(trace)` | S17F5 | `GemReportResult` |
| `DeleteTracesAsync(traceIds)` | S17F7 | `GemReportListResult`. An empty list deletes every trace of stream 17 |
| `LinkReportsAsync(eventId, reportIds, eventSource)` | S17F9 | `GemReportResult` |
| `UnlinkReportAsync(eventId, reportId, eventSource)` | S17F11 | `GemReportResult` |
| `ResetTracesAsync(traceIds)` | S17F13 | `GemReportListResult`. An empty list resets every trace of stream 17 |
| `RequestTraceReportAsync(traceId)` | S6F29 | The `SecsMessage`, which **the caller disposes**; `GemHost.ReadTraceReport` reads it |
| `DisplayTerminalMessageAsync(text, terminalId)` | S10F3 | `GemTerminalAcknowledgement` |
| `DisplayTerminalMessageAsync(lines, terminalId)` | S10F5 | `GemTerminalAcknowledgement`. A one-entry list still sends the multi-block form |
| `BroadcastAsync(text)` | S10F9 | `GemTerminalAcknowledgement`. No TID: a broadcast is for every terminal |

**Read whole or not at all.** A host compares a listing with its own copy, so an entry left out says
the machine does not have that thing. These methods throw `SecsException` for an entry whose
identifier they cannot read, and for a body that is not a list. A zero-length entry is different where
the host asked by name: it is how a machine says it has no such thing - this library's own S5F6 does -
and it is left out, which says the same. A machine listing what it has names each, so there a
zero-length entry throws. No body, or a zero-length one, is a machine with nothing to list.

A reply that does not carry the acknowledgement code E5 defines for it throws `SecsException`
rather than coming back as a refusal. Every one of these enums has zero meaning accepted, so a
missing body read as zero would turn a broken machine into a silent success.

`GemHost` covers the equipment side of this library and no more. A host that needs stream 3, 10 or
14 uses the connection directly - the helper is a layer over the link, not a wall in front of it.

### `GemHostOptions`

`public sealed class GemHostOptions` - bound from `Barbatos:GemHost`. A host has no model name and no
software revision to set: E5 has it send a list of nothing where a machine gives its own.

| Member | Type | Default | Notes |
| --- | --- | --- | --- |
| `SectionName` | `const string` | `Barbatos:GemHost` | |
| `AcceptCommunications` | `bool` | `true` | Off answers an equipment-initiated S1F13 with COMMACK 1, which is how a host under maintenance tells a machine to keep retrying rather than time out against silence. It does not disable `EstablishCommunicationsAsync` - contradictory, and the host's contradiction to make. |

### `GemEquipmentIdentity`

`public sealed class GemEquipmentIdentity` - `ModelName`, `SoftwareRevision`, and a `ToString` of
both.

### `GemEventDescription`

`public sealed class GemEventDescription`

One collection event, as S1F24 describes it: `Id` (CEID), `Name` (CENAME), `VariableIds` (the VIDs
the event is about) and `Exists`, which is false for an identifier the machine does not have.

An event that exists with an empty `VariableIds` is **not** a refusal - S1F24 has no way to say
"I decline to tell you", and a machine may have an event that is simply an occurrence.

---

### `GemReportDefinition`

`public sealed class GemReportDefinition`

One report, as S2F54 describes it: `Id` (RPTID), `VariableIds` in the order its values are sent, and
`Exists`, which is false when there are none - a report cannot be defined empty.

### `GemEventLinks`

`public sealed class GemEventLinks`

One collection event, as S2F56 describes it: `Id` (CEID), `Name` (CENAME), `ReportIds` in the order
they are sent, and `Exists`, which is false for an event with neither a name nor a report.

### `GemVariableDescription`

`public sealed class GemVariableDescription` - one S1F12 entry: `Id`, `Name`, `Units`, and
`Exists`, which is `Name.Length > 0`. E5 answers an unknown SVID with its name and units both
zero-length rather than by leaving it out, so an empty name is the equipment saying "not mine".

### `GemConstantDescription`

`public sealed class GemConstantDescription` - one S2F30 entry: `Id`, `Name`, `Units`, `Exists`,
and `Minimum` / `Maximum` / `Default` as `ReadOnlyMemory<byte>`.

The bounds are **encoded items** rather than values, for the same reason `GemSpooledMessage.Body`
is: an ECMIN may be any format E5 allows, and the reply it arrived in is disposed as soon as the
call returns. Decode one with `SecsItem.Decode` when you need it. Empty means the equipment
documented no bound - E5 says that with a zero-length item, and this says it without making a
caller decode two bytes to find out.

### `GemAlarmReport`

`public sealed class GemAlarmReport` - `Code` (ALCD), `Id`, `Text`, and `IsSet`, which is ALCD bit
7. The same message carries both the set and the clear, which is why that is a bit and not a
function.

### `GemReceivedReport`

`public sealed class GemReceivedReport` - `Id` (RPTID), `Values`, an `IReadOnlyList<SecsItem>`, and
`VariableIds`, which has the `VID` of each value for S6F13 and S6F18 and is null for S6F11 and
S6F16, which do not say.

**`Values` is alive only while the handler runs.** It is a view into the message that arrived, and
that message is disposed as soon as the event returns. Read what you need, or copy it.

`GemReceivedEventReport` is what `ReadEventReport` returns: `DataId`, `EventId` and `Reports`. Its
values live as long as the reply it was read from.

### `GemDiscreteData`

What S6F3, S6F8 and S6F9 carry. All three types are sealed, and a machine builds what a host reads.

| Type | Members |
| --- | --- |
| `GemDiscreteData` | `new(ulong eventId, IReadOnlyList<GemDiscreteDataSet> dataSets)`. `DataId` (null until it has been sent), `EventId`, `DataSets` |
| `GemDiscreteDataSet` | `new(string id, values)` or `new(uint id, values)`: a `DSID` is text or a number, and is written as the one it was given. `Id` is text, a number as its digits. `Values` |
| `GemDiscreteValue` | `new(string name, SecsItem value)`. `Name` (DVNAME), null in what an S6F9 brought; `Value` (DVVAL) |

### Event arguments

| Type | Carries | Settable |
| --- | --- | --- |
| `GemEventReportEventArgs` | `DataId`, `EventId`, `Reports`, `Function` - 11 or 13 | `Acknowledgement` (ACKC6) |
| `GemDiscreteDataEventArgs` | `Data`, a `GemDiscreteData` valid only inside the handler, `FormCode` (PFCD, null for S6F3) and `Function` - 3 or 9 | `Acknowledgement` (ACKC6) |
| `GemHostAlarmEventArgs` | `Alarm` | `Acknowledgement` (ACKC5) |
| `GemMultiBlockInquiryEventArgs` | `DataId`, `Length` - DATALENGTH as the machine sent it, in whatever it and the host have agreed it counts; the reference records no units | `Grant` (GRANT6), **defaulting to `Ok`** |
| `GemOnlineRequestEventArgs` | nothing: S1F1 is a header | `IsAllowed`, **defaulting to `true`**. `false` answers S1F0 |
| `GemProcessProgramVerificationEventArgs` | `Verification` | - S7F28 is a header |
| `GemProcessProgramVerificationInquiryEventArgs` | `Length` | `Grant` (PPGNT), **defaulting to `Ok`** |
| `GemHostExceptionEventArgs` | `Exception` - a `GemExceptionPost` of `PostedAt` (null when TIMESTAMP would not parse), `Id`, `Type`, `Message` and `Recoveries` -, `Stage` (`GemExceptionStage`: `Posted` 9, `Cleared` 11, `RecoveryComplete` 15) and `Recovery`, a `GemExceptionRecoveryResult?` that is null unless the stage is the last. A completed recovery carries no type and no message | - the confirmations are headers |
| `GemMultiBlockNotAllowedEventArgs` | `TerminalId` | - the row has no reply |
| `GemTraceDataEventArgs` | `TraceId`, `SampleNumber` and `SampledAt` (both describing the **last** sample in the group), `Values` - every value of the group in one list, as S6F1 carries it - and `Samples`, the same values divided by the number of variables, an `IReadOnlyList<IReadOnlyList<SecsItem>>?` that is **null** for a trace this host did not start. Both are live views, valid only inside the handler | `Acknowledgement` (ACKC6) |
| `GemTraceReportEventArgs` | `DataId`, `TraceId`, and `Samples`, an `IReadOnlyList<IReadOnlyList<GemReceivedReport>>`: for each sample the reports in it, none when nothing had changed. Live views, valid only inside the handler | nothing: S6F28 is the `TRID` |
| `GemTerminalRequestEventArgs` | `TerminalId`, `Text` (not trimmed - TEXT is variable-length, so its spaces are somebody's) | `Acknowledgement` (ACKC10) |
| `GemHostErrorEventArgs` | `Function`, `OffendingHeader` (ten bytes, copied; empty for S9F13), `Description` (S9F13's MEXP and EDID, else empty) | - |
| `GemHostCommunicationStateChangedEventArgs` | `IsCommunicating`, `Reason` | - |

The acknowledgement is settable because whether a host could store what it was sent is the one
decision about an inbound report that cannot be made for it. The default is accepted - and for
`GemMultiBlockInquiryEventArgs.Grant` that default lives on the property rather than being written
by the handler, so the documented default is the one that runs.

---

## Acknowledgement codes

Every one of these is `: byte`, and in every one **zero means accepted**. A handler that tests for
truthiness rather than for zero has it exactly backwards.

| Enum | Message | Members |
| --- | --- | --- |
| `GemCommunicationAcknowledgement` | S1F14 COMMACK | `Accepted` 0, `Denied` 1, `Other` 2 |
| `GemOfflineAcknowledgement` | S1F16 OFLACK | `Acknowledged` 0 |
| `GemOnlineAcknowledgement` | S1F18 ONLACK | `Accepted` 0, `Refused` 1, `AlreadyOnline` 2 |
| `GemEquipmentConstantAcknowledgement` | S2F16 EAC | `Accepted` 0, `UnknownConstant` 1, `Busy` 2, `OutOfRange` 3 |
| `GemTimeAcknowledgement` | S2F32 TIACK | `Accepted` 0, `Error` 1 |
| `GemDefineReportAcknowledgement` | S2F34 DRACK | `Accepted` 0, `InsufficientSpace` 1, `InvalidFormat` 2, `ReportAlreadyDefined` 3, `UnknownVariable` 4 |
| `GemLinkReportAcknowledgement` | S2F36 LRACK | `Accepted` 0, `InsufficientSpace` 1, `InvalidFormat` 2, `LinkAlreadyDefined` 3, `UnknownEvent` 4, `UnknownReport` 5 |
| `GemEnableEventAcknowledgement` | S2F38 ERACK | `Accepted` 0, `UnknownEvent` 1 |
| `GemHostCommandAcknowledgement` | S2F42 HCACK | `Accepted` 0, `InvalidCommand` 1, `CannotPerformNow` 2, `InvalidParameter` 3, `CompletionLater` 4, `AlreadyInDesiredCondition` 5, `NoSuchObject` 6, `Other` 7 - E5's reserved range 7 to 63 |
| `GemCommandParameterAcknowledgement` | S2F42 CPACK | `UnknownName` 1, `IllegalValue` 2, `IllegalFormat` 3, `Other` 4 - **no member at zero**, because the table has none: the list carries the parameters that were wrong. The equipment writes 1 for a name that is not text, 2 for a name given twice, 3 for a pair with no value or more than one |
| `GemRemoteCommandAcknowledgement` | S2F22 and S2F28 CMDA | `Performed` 0, `DoesNotExist` 1, `CannotPerformNow` 2, `Other` 3 - and the three are what a handler's seven `HCACK` codes narrow onto |
| `GemMultiBlockGrant` | S6F6 GRANT6 | `Ok` 0, `Busy` 1, `NoSpace` 2, `Other` 3. Not `GRANT`, which has five |
| `GemAlarmAcknowledgement` | ACKC5 | `Accepted` 0, `Error` 1 |
| `GemReportAcknowledgement` | ACKC6 | `Accepted` 0, `Error` 1 |
| `GemResetAcknowledgement` | S2F20 `RAC` | `Ok` 0, `Denied` 1, `Other` 2. Every refusal is the one code, so the equipment's log is where a refusal says why |

---

## Options

### `GemOptions`

`public sealed class GemOptions`

| Member | Signature | Default | Notes |
| --- | --- | --- | --- |
| `SectionName` | `const string` | `"Barbatos:Gem"` | |
| `MaxIdentityLength` | `const int` | `20` | E30's cap on MDLN and SOFTREV. |
| `MaxAlarmTextLength` | `const int` | `120` | E30's cap on ALTX. |
| `ModelName` | `string { get; set; }` | `"BRBTOS"` | MDLN. |
| `SoftwareRevision` | `string { get; set; }` | `"0.1.0"` | SOFTREV. |
| `CommunicationEnabled` | `bool { get; set; }` | `true` | `false` is E30's DISABLED state. |
| `EstablishCommunicationsRetryInterval` | `TimeSpan { get; set; }` | 30 s | E30's WAIT DELAY. Runs on `TimeProvider`. |
| `DefaultControlState` | `GemControlState { get; set; }` | `OnlineRemote` | Where the machine starts, and only that. Any of the five. `AttemptOnline` asks the first host there is. |
| `FailedOnlineControlState` | `GemControlState { get; set; }` | `HostOffline` | Where an attempt to go on-line ends when the host does not agree: `HostOffline` or `EquipmentOffline`. |
| `EventReportForm` | `GemEventReportForm { get; set; }` | `EventReport` | Which message an event is reported with: `EventReport` S6F11, `AnnotatedEventReport` S6F13, `DiscreteVariables` S6F3. Anything else is refused at start. |
| `EventReportsExpectReply` | `bool { get; set; }` | `true` | Clearing it makes every form of event report fire-and-forget. |
| `TimeFormat` | `SecsTimeFormat { get; set; }` | `Characters16` | Of every time the equipment sends. What it reads may have any of the three. |
| `AlarmReportsExpectReply` | `bool { get; set; }` | `true` | |
| `ExceptionPostsExpectReply` | `bool { get; set; }` | `true` | The W bit of S5F9, S5F11 and S5F15, separate from the alarm one. A host can ask about an alarm again with S5F5; nothing in stream 5 will repeat an exception, so a machine may reasonably insist on hearing that one arrived and not the other. |
| `AcceptHostClockSet` | `bool { get; set; }` | `true` | Moves an internal offset, never the operating system clock. |
| `ResetLinkStateOnDisconnect` | `bool { get; set; }` | `true` | Report definitions do not survive a reconnection. |
| `SpoolingEnabled` | `bool { get; set; }` | `true` | The configuration override, not the switch - registering an `IGemSpool` is what turns spooling on. |
| `SpoolCapacity` | `int { get; set; }` | `1000` | Sizes either spool that ships here. Must be at least 1 when spooling is enabled. |
| `SpoolOverflow` | `GemSpoolOverflowPolicy { get; set; }` | `DiscardNewest` | |
| `MaxTraces` | `int { get; set; }` | `4` | How many traces may run at once, of S2F23 and of S17F5 each; what TIAACK 2 and `GemReportErrors.Busy` report. Must be at least 1. |
| `MaxTraceVariables` | `int { get; set; }` | `64` | How many variables one trace may sample; what TIAACK 1 reports. Must be at least 1. |
| `MaxTraceGroupSize` | `int { get; set; }` | `10000` | How many samples may travel in one message; what TIAACK 5 and `GemReportErrors.GroupTooLarge` report. Must be at least 1. |
| `MinTracePeriod` | `TimeSpan { get; set; }` | `00:00:00.01` | The shortest period a trace may have; what TIAACK 3 and `GemReportErrors.PeriodOutOfRange` report. Must be at least a millisecond. |
| `SpoolDirectory` | `string? { get; set; }` | `null` | Where `AddGemFileSpooling` keeps its records when the call gives no directory of its own, so the path can come from configuration. Set but blank fails validation: that is a typo, where unset is a deployment with no durable spool. Ignored by the in-memory spool. |
| `MaxSpoolTransmit` | `int { get; set; }` | `0`, meaning all of them | E30's MaxSpoolTransmit: how many messages one S6F23 transmit sends. |

### `GemOptionsValidator`

`public sealed class GemOptionsValidator : IValidateOptions<GemOptions>`

Registered by `AddGemEquipment` with `ValidateOnStart`. Refuses an empty or over-long `ModelName`,
an over-long `SoftwareRevision`, a non-positive retry interval, a `DefaultControlState` that is no
control state, and a `FailedOnlineControlState` that is not one of the two an attempt can end in.

---

## Hosting

Namespace `Microsoft.Extensions.DependencyInjection`.

### `AddGemEquipment`

```csharp
public static ISecsGemBuilder AddGemEquipment(
    this ISecsGemBuilder builder,
    Action<GemEquipmentModelBuilder> configureModel,
    IConfiguration? configuration = null,
    Action<GemOptions>? configure = null,
    bool runAsHostedService = true)

public static ISecsGemBuilder AddGemEquipment(
    this ISecsGemBuilder builder,
    Action<GemEquipmentModelBuilder, IServiceProvider> configureModel,
    IConfiguration? configuration = null,
    Action<GemOptions>? configure = null,
    bool runAsHostedService = true)
```

The second overload is the one real equipment wants: a status variable reads the machine, and the
machine is a service.

| Service | Lifetime | Notes |
| --- | --- | --- |
| `GemOptions` | Options | Bound from `Barbatos:Gem`, validated on start. |
| `GemEquipmentModel` | Singleton | Built from `configureModel`. |
| `GemEquipment` | Singleton | |
| Hosted service | Singleton | Runs `GemEquipment.RunAsync`, unless `runAsHostedService` is `false`. |

It also registers a handler for every pair in `GemEquipment.HandledMessages`, through the builder's
`DeclareOnce` - so calling it twice registers them once, where it used to fail at start-up.

### `AddGemProcessPrograms`

```csharp
public static ISecsGemBuilder AddGemProcessPrograms(this ISecsGemBuilder builder)
public static ISecsGemBuilder AddGemProcessPrograms<TStore>(this ISecsGemBuilder builder)
    where TStore : class, IGemProcessProgramStore
public static ISecsGemBuilder AddGemProcessPrograms(this ISecsGemBuilder builder, IGemProcessProgramStore store)
```

Registers the store and, with it, S7F1, S7F3 and S7F5, and the S7F17, S7F19 and S7F33 that both
kinds of program share. The parameterless overload uses `GemInMemoryProcessProgramStore`.

Omit it and the connection reports S9F3 for anything in stream 7, unless another method here
declared some of it.
Calling it twice is harmless: the pairs go in through the builder's `DeclareOnce`, which declares a
set once however many times it is asked for.

Order does not matter relative to `AddGemEquipment`. The equipment resolves its store with
`GetService`, so it is `null` when nothing registered one.

### `AddGemProcessMatrix`

```csharp
public static ISecsGemBuilder AddGemProcessMatrix(this ISecsGemBuilder builder)
public static ISecsGemBuilder AddGemProcessMatrix<TMatrix>(this ISecsGemBuilder builder)
    where TMatrix : class, IGemProcessMatrix
public static ISecsGemBuilder AddGemProcessMatrix(this ISecsGemBuilder builder, IGemProcessMatrix matrix)
public static ISecsGemBuilder AddGemFileProcessMatrix(this ISecsGemBuilder builder, string directory)
```

Declares `GemEquipment.ProcessMatrixMessages` and registers the matrix, in memory unless told
otherwise. S7F35 sends a program, so it also wants a plain program store. Give the file one a
directory of its own.

### `AddGemFileServicePrograms`

```csharp
public static ISecsGemBuilder AddGemFileServicePrograms(this ISecsGemBuilder builder, string directory)
```

The same registration over `GemFileServiceProgramStore`, which outlives the process. It leaves `Run`
at its default, so a machine wired this way holds programs, hands them back and lists them, and
answers S2F7 with `CSAACK` 3 - one that really runs service programs builds the store with its own
delegate and uses the instance overload above.

---

### `AddGemServicePrograms`

```csharp
public static ISecsGemBuilder AddGemServicePrograms(this ISecsGemBuilder builder)
public static ISecsGemBuilder AddGemServicePrograms<TStore>(this ISecsGemBuilder builder)
    where TStore : class, IGemServiceProgramStore
public static ISecsGemBuilder AddGemServicePrograms(this ISecsGemBuilder builder, IGemServiceProgramStore store)
```

Declares `GemEquipment.ServiceProgramMessages` - S2F1 to S2F11 - and registers the store. The
parameterless overload uses `GemInMemoryServiceProgramStore`. E5's own stream 2 capability and
nothing to do with E30.

Equipment that does not call it answers none of those functions and the connection reports
**S9F5** - *that function* is not understood - where stream 7 gets an S9F3 for the whole stream.
Stream 2 is understood by every piece of GEM equipment because S2F13 and the rest live there, so
the refusal has to be narrower. Calling it twice is harmless.

---

### `AddGemFileProcessPrograms`

```csharp
public static ISecsGemBuilder AddGemFileProcessPrograms(this ISecsGemBuilder builder, string directory)
```

The same registration over `GemFileProcessProgramStore`, which outlives the process. The directory
is required where `AddGemFileSpooling`'s is optional: spooling is a capability a machine configures,
so its path is in `GemOptions`, and three more near-identical paths there would be a configuration
surface nobody asked for. Give each stream 7 store its own directory.

### `AddGemFileFormattedProcessPrograms`

```csharp
public static ISecsGemBuilder AddGemFileFormattedProcessPrograms(this ISecsGemBuilder builder, string directory)
```

As above, over `GemFileFormattedProcessProgramStore`.

### `AddGemFormattedProcessPrograms`

```csharp
public static ISecsGemBuilder AddGemFormattedProcessPrograms(this ISecsGemBuilder builder)
public static ISecsGemBuilder AddGemFormattedProcessPrograms<TStore>(this ISecsGemBuilder builder)
    where TStore : class, IGemFormattedProcessProgramStore
public static ISecsGemBuilder AddGemFormattedProcessPrograms(this ISecsGemBuilder builder, IGemFormattedProcessProgramStore store)
```

Registers the formatted store and, with it, S7F23 and S7F25, and the S7F17, S7F19 and S7F33 that
both kinds of program share. The parameterless overload uses
`GemInMemoryFormattedProcessProgramStore`.

Independent of `AddGemProcessPrograms` - equipment may call either, both, or neither. With both, the
shared messages are declared once and their handlers cover both stores.

### `AddGemProcessCapabilities`

```csharp
public static ISecsGemBuilder AddGemProcessCapabilities(
    this ISecsGemBuilder builder, GemProcessCapabilities capabilities, bool verify = true)
```

Declares S7F21 and answers it with `capabilities`. With `verify` it also registers a
`GemCapabilityVerifier` over them and declares S7F31, unless a verifier is there already.

### `AddGemProcessProgramVerifier`

```csharp
public static ISecsGemBuilder AddGemProcessProgramVerifier<TVerifier>(this ISecsGemBuilder builder)
    where TVerifier : class, IGemProcessProgramVerifier
public static ISecsGemBuilder AddGemProcessProgramVerifier(
    this ISecsGemBuilder builder, IGemProcessProgramVerifier verifier)
```

A check of the machine's own. Declares S7F31, and has every program S7F23 stores checked too.

**Two loops, two hosted services.** The connection still needs its own `RunAsHostedService()`. The
GEM loop is registered here by default because it is what establishes communications: equipment
whose loop never ran would sit in `WaitingToRetry` for ever while looking perfectly configured.

**On the cycle.** The handlers depend on the equipment, the equipment depends on the connection,
and the connection depends on the router the handlers are registered into. The registration breaks
it by resolving the equipment **inside the handler** rather than inside the factory - see
[`SecsMessageRouterBuilder.OnPrimary`](../Barbatos.SecsGem.Hsms/API-REFERENCE.md#secsmessagerouterbuilder),
which is the overload that makes it possible and the place the trap is documented.

### `AddGemHost`

```csharp
public static ISecsGemBuilder AddGemHost(
    this ISecsGemBuilder builder,
    IConfiguration? configuration = null,
    Action<GemHostOptions>? configure = null)
```

Registers `GemHost`, binds `Barbatos:GemHost` when given a configuration, and declares every pair in
`GemHost.HandledMessages`. Everything else a host does, it initiates - so there is nothing more to
declare and no hosted service to run.

A host connection is normally the active end, `link.Mode = HsmsConnectionMode.Active`, which is the
opposite of the equipment's. Nothing here enforces it: E37 allows either end to be either, and a
fab occasionally needs the unusual one.

**Do not call this and `AddGemEquipment` on the same builder.** Both declare S1F1 and S1F13, which
the routing table refuses - and one process answering as both ends of the same link is not a thing
E30 describes. Two connections in one process, as the host sample does, means two builders.

### `AddGemHostProcessPrograms`

```csharp
public static ISecsGemBuilder AddGemHostProcessPrograms(
    this ISecsGemBuilder builder, IGemProcessProgramStore? store = null)
public static ISecsGemBuilder AddGemHostFormattedProcessPrograms(
    this ISecsGemBuilder builder, IGemFormattedProcessProgramStore? store = null)
public static ISecsGemBuilder AddGemHostProcessMatrix(
    this ISecsGemBuilder builder, IGemProcessMatrix? matrix = null)
```

What a host answers a machine with. Each registers its store and declares the messages that go with
it: `ProcessProgramMessages`, `FormattedProcessProgramMessages` or `ProcessMatrixMessages` of
`GemHost`, and S7F33 with either of the first two. Without an argument they use the store in the
container, and a new one in memory when there is none. A store that is already registered wins over
the argument, as everywhere in this library.

They go beside `AddGemHost`, before it or after it. `AddGemProcessPrograms`,
`AddGemFormattedProcessPrograms` and `AddGemProcessMatrix` are the machine's: they hand the
messages to a `GemEquipment`, which a host does not have.
