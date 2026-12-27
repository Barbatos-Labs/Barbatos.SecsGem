// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Frozen;

namespace Barbatos.SecsGem.Gem;

/// <summary>
/// Everything the equipment publishes, and the link state the host configures at run time.
/// </summary>
/// <remarks>
/// <para>
/// The definitions - variables, constants, events, alarms, commands - are fixed when the model is
/// built. What the host changes with S2F33, S2F35, S2F37 and S5F3 is held separately and swapped
/// atomically, so a collection event firing while the host is redefining reports sees either the
/// old set or the new one and never half of each.
/// </para>
/// <para>
/// The E30 semantics live here rather than in the message handlers, and every mutating method
/// returns the acknowledgement code E30 says it should. That is deliberate: it means
/// "S2F33 with an unknown VID is DRACK 4" is a fact about the model, testable without a socket, a
/// host or a state machine - and the handler above it is reduced to decoding a body and encoding a
/// byte.
/// </para>
/// <para>
/// Reads are lock-free. Writes take a gate, validate the whole batch, and only then publish; a
/// batch that fails validation changes nothing at all, because a host that was told DRACK 4 is
/// entitled to assume its definition was rejected in full.
/// </para>
/// </remarks>
public sealed class GemEquipmentModel
{
    private readonly object _gate = new();
    private readonly LinkState _initial;
    private LinkState _state;

    internal GemEquipmentModel(
        FrozenDictionary<uint, GemVariable> variables,
        FrozenDictionary<uint, GemEquipmentConstant> constants,
        FrozenDictionary<uint, GemCollectionEvent> events,
        FrozenDictionary<ulong, GemAlarm> alarms,
        FrozenDictionary<string, GemRemoteCommand> remoteCommands,
        IReadOnlyList<GemReport> reports,
        FrozenDictionary<byte, uint[]> statusForms,
        FrozenDictionary<byte, GemReset> resets,
        GemControlStateEvents? controlStateEvents,
        GemSpoolEvents? spoolEvents,
        uint? messageRecognitionEvent,
        uint? constantChangeEvent,
        uint? processProgramChangeEvent,
        GemOperatorChanges operatorChanges,
        GemStandardVariables standardVariables,
        GemStandardConstants standardConstants)
    {
        Variables = variables;
        Constants = constants;
        Events = events;
        Alarms = alarms;
        RemoteCommands = remoteCommands;
        StatusForms = statusForms;
        Resets = resets;
        ControlStateEvents = controlStateEvents;
        SpoolEvents = spoolEvents;
        MessageRecognitionEvent = messageRecognitionEvent;
        ConstantChangeEvent = constantChangeEvent;
        ProcessProgramChangeEvent = processProgramChangeEvent;
        OperatorChanges = operatorChanges;
        StandardVariables = standardVariables;
        StandardConstants = standardConstants;

        _initial = new LinkState(
            reports.ToFrozenDictionary(report => report.Id, report => report.VariableIds.ToArray()),
            FrozenDictionary<uint, uint[]>.Empty,
            events.Values.Where(e => e.EnabledByDefault).Select(e => e.Id).ToFrozenSet(),
            alarms.Values.Where(a => a.EnabledByDefault).Select(a => a.Id).ToFrozenSet(),

            // No limits until a host asks for some. They live here rather than on the variable
            // because they are the host's, like a report definition - and so Reset clears them on
            // a re-establish without this type having to remember to.
            FrozenDictionary<uint, GemVariableLimit[]>.Empty);

        _state = _initial;
    }

    /// <summary>Gets every variable, by identifier.</summary>
    public IReadOnlyDictionary<uint, GemVariable> Variables { get; }

    /// <summary>Gets every equipment constant, by identifier.</summary>
    public IReadOnlyDictionary<uint, GemEquipmentConstant> Constants { get; }

    /// <summary>Gets every collection event, by identifier.</summary>
    public IReadOnlyDictionary<uint, GemCollectionEvent> Events { get; }

    /// <summary>Gets the events this machine reports its control state with, or <see langword="null"/> when it reports none.</summary>
    /// <remarks>They are in <see cref="Events"/> as well, and a host links and enables them like any other.</remarks>
    public GemControlStateEvents? ControlStateEvents { get; }

    /// <summary>Gets the events this machine reports its spooling with, or <see langword="null"/> when it reports none.</summary>
    /// <remarks>They are in <see cref="Events"/> as well, and a host links and enables them like any other.</remarks>
    public GemSpoolEvents? SpoolEvents { get; }

    /// <summary>Gets the CEID for an operator who has seen the host's message, or <see langword="null"/> when there is none.</summary>
    /// <remarks>See <see cref="GemEquipment.RecognizeMessageAsync"/>. It is in <see cref="Events"/> as well.</remarks>
    public uint? MessageRecognitionEvent { get; }

    /// <summary>Gets the CEID for an equipment constant an operator has changed, or <see langword="null"/> when there is none.</summary>
    /// <remarks>See <see cref="GemEquipment.ReportConstantChangeAsync"/>. It is in <see cref="Events"/> as well.</remarks>
    public uint? ConstantChangeEvent { get; }

    /// <summary>Gets the CEID for a process program an operator has created, edited or deleted, or <see langword="null"/> when there is none.</summary>
    /// <remarks>See <see cref="GemEquipment.ReportProcessProgramChangeAsync"/>. It is in <see cref="Events"/> as well.</remarks>
    public uint? ProcessProgramChangeEvent { get; }

    internal GemOperatorChanges OperatorChanges { get; }

    internal GemStandardVariables StandardVariables { get; }

    internal GemStandardConstants StandardConstants { get; }

    /// <summary>Gets every alarm, by identifier.</summary>
    public IReadOnlyDictionary<ulong, GemAlarm> Alarms { get; }

    /// <summary>Gets every remote command, by name. Ordinal comparison.</summary>
    public IReadOnlyDictionary<string, GemRemoteCommand> RemoteCommands { get; }

    /// <summary>Gets the report identifiers currently defined.</summary>
    public IReadOnlyCollection<uint> DefinedReports => Current.Reports.Keys;

    /// <summary>Gets the variables a defined report carries, in report order.</summary>
    /// <param name="reportId">The RPTID.</param>
    /// <returns>The variable identifiers, or an empty list when the report is not defined.</returns>
    public IReadOnlyList<uint> VariablesForReport(uint reportId)
        => Current.Reports.TryGetValue(reportId, out var variables) ? variables : [];

    /// <summary>Gets the reports linked to an event.</summary>
    /// <param name="eventId">The CEID.</param>
    /// <returns>The report identifiers, or an empty list when nothing is linked.</returns>
    public IReadOnlyList<uint> ReportsForEvent(uint eventId)
        => Current.EventLinks.TryGetValue(eventId, out var reports) ? reports : [];

    /// <summary>Gets a value indicating whether an event currently reports.</summary>
    /// <param name="eventId">The CEID.</param>
    /// <returns><see langword="true"/> when enabled.</returns>
    public bool IsEventEnabled(uint eventId) => Current.EnabledEvents.Contains(eventId);

    /// <summary>Gets a value indicating whether an alarm currently reports.</summary>
    /// <param name="alarmId">The ALID.</param>
    /// <returns><see langword="true"/> when enabled.</returns>
    public bool IsAlarmEnabled(ulong alarmId) => Current.EnabledAlarms.Contains(alarmId);

    /// <summary>Returns the link state to what the model was built with.</summary>
    /// <remarks>
    /// Called when communication is re-established. A host that reconnects has no reason to
    /// believe its previous report definitions survived, and E30 does not require them to - so
    /// keeping them would be inventing a guarantee.
    /// </remarks>
    public void Reset()
    {
        lock (_gate)
        {
            Volatile.Write(ref _state, _initial);
        }
    }

    /// <summary>Applies an S2F33 report definition.</summary>
    /// <param name="definitions">
    /// The reports to define. An empty list deletes every definition and every link. A definition
    /// with no variables deletes that one report.
    /// </param>
    /// <returns>The DRACK to answer with.</returns>
    /// <remarks>
    /// Deleting every report also drops every event link, because a link to a report that no
    /// longer exists is not a link - and leaving them would let a later S2F33 re-define an RPTID
    /// into an event the host had forgotten it was attached to.
    /// </remarks>
    public GemDefineReportAcknowledgement DefineReports(
        IReadOnlyList<(uint ReportId, IReadOnlyList<uint> VariableIds)> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);

        lock (_gate)
        {
            var state = Current;

            if (definitions.Count == 0)
            {
                Publish(state with
                {
                    Reports = FrozenDictionary<uint, uint[]>.Empty,
                    EventLinks = FrozenDictionary<uint, uint[]>.Empty,
                });

                return GemDefineReportAcknowledgement.Accepted;
            }

            var reports = state.Reports.ToDictionary(pair => pair.Key, pair => pair.Value);

            foreach (var (reportId, variableIds) in definitions)
            {
                if (variableIds.Count == 0)
                {
                    reports.Remove(reportId);
                    continue;
                }

                if (reports.ContainsKey(reportId))
                {
                    return GemDefineReportAcknowledgement.ReportAlreadyDefined;
                }

                foreach (var variableId in variableIds)
                {
                    if (!Variables.ContainsKey(variableId))
                    {
                        return GemDefineReportAcknowledgement.UnknownVariable;
                    }
                }

                reports[reportId] = [.. variableIds];
            }

            // A report that was deleted must not stay linked to an event.
            var links = state.EventLinks
                .Select(pair => (pair.Key, Reports: pair.Value.Where(reports.ContainsKey).ToArray()))
                .Where(pair => pair.Reports.Length > 0)
                .ToFrozenDictionary(pair => pair.Key, pair => pair.Reports);

            Publish(state with { Reports = reports.ToFrozenDictionary(), EventLinks = links });
            return GemDefineReportAcknowledgement.Accepted;
        }
    }

    /// <summary>Applies an S2F35 event-to-report link.</summary>
    /// <param name="links">
    /// The links to make. An empty list deletes every link. A link with no reports deletes the
    /// links for that event.
    /// </param>
    /// <returns>The LRACK to answer with.</returns>
    public GemLinkReportAcknowledgement LinkEventReports(
        IReadOnlyList<(uint EventId, IReadOnlyList<uint> ReportIds)> links)
    {
        ArgumentNullException.ThrowIfNull(links);

        lock (_gate)
        {
            var state = Current;

            if (links.Count == 0)
            {
                Publish(state with { EventLinks = FrozenDictionary<uint, uint[]>.Empty });
                return GemLinkReportAcknowledgement.Accepted;
            }

            var current = state.EventLinks.ToDictionary(pair => pair.Key, pair => pair.Value);

            foreach (var (eventId, reportIds) in links)
            {
                if (!Events.ContainsKey(eventId))
                {
                    return GemLinkReportAcknowledgement.UnknownEvent;
                }

                if (reportIds.Count == 0)
                {
                    current.Remove(eventId);
                    continue;
                }

                if (current.ContainsKey(eventId))
                {
                    return GemLinkReportAcknowledgement.LinkAlreadyDefined;
                }

                foreach (var reportId in reportIds)
                {
                    if (!state.Reports.ContainsKey(reportId))
                    {
                        return GemLinkReportAcknowledgement.UnknownReport;
                    }
                }

                current[eventId] = [.. reportIds];
            }

            Publish(state with { EventLinks = current.ToFrozenDictionary() });
            return GemLinkReportAcknowledgement.Accepted;
        }
    }

    /// <summary>Deletes one report, and every link to it - an entry of S17F3.</summary>
    /// <param name="reportId">The RPTID.</param>
    /// <returns><see langword="false"/> when there is no such report.</returns>
    public bool DeleteReport(uint reportId)
    {
        lock (_gate)
        {
            // The same as S2F33 naming no variables for it, which does not say whether it was there.
            return Current.Reports.ContainsKey(reportId)
                && DefineReports([(reportId, [])]) is GemDefineReportAcknowledgement.Accepted;
        }
    }

    /// <summary>Links reports to an event beside those that are linked to it already - S17F9.</summary>
    /// <param name="eventId">The CEID.</param>
    /// <param name="reportIds">The RPTIDs, in the order the event is to send them after the ones it has.</param>
    /// <returns>
    /// <see cref="GemReportErrors.None"/>, <see cref="GemReportErrors.UnknownEvent"/>,
    /// <see cref="GemReportErrors.UnknownReport"/>, or <see cref="GemReportErrors.DuplicateReport"/> for
    /// one that is linked already or is named twice. Nothing is linked unless all of them are.
    /// </returns>
    /// <remarks>
    /// <see cref="LinkEventReports"/> refuses an event that has reports, because S2F35 says what all of
    /// them are. S17F11 takes one away by itself, so S17F9 adds.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="reportIds"/> is <see langword="null"/>.</exception>
    public uint LinkReports(uint eventId, IReadOnlyList<uint> reportIds)
    {
        ArgumentNullException.ThrowIfNull(reportIds);

        lock (_gate)
        {
            var state = Current;

            if (!Events.ContainsKey(eventId))
            {
                return GemReportErrors.UnknownEvent;
            }

            List<uint> linked = [.. ReportsForEvent(eventId)];

            foreach (var reportId in reportIds)
            {
                if (!state.Reports.ContainsKey(reportId))
                {
                    return GemReportErrors.UnknownReport;
                }

                if (linked.Contains(reportId))
                {
                    return GemReportErrors.DuplicateReport;
                }

                linked.Add(reportId);
            }

            PublishLinks(state, eventId, linked);
            return GemReportErrors.None;
        }
    }

    /// <summary>Takes one report away from an event - S17F11.</summary>
    /// <param name="eventId">The CEID.</param>
    /// <param name="reportId">The RPTID.</param>
    /// <returns>
    /// <see cref="GemReportErrors.None"/>, <see cref="GemReportErrors.UnknownEvent"/>,
    /// <see cref="GemReportErrors.UnknownReport"/> or <see cref="GemReportErrors.ReportNotLinked"/>.
    /// </returns>
    public uint UnlinkReport(uint eventId, uint reportId)
    {
        lock (_gate)
        {
            var state = Current;

            if (!Events.ContainsKey(eventId))
            {
                return GemReportErrors.UnknownEvent;
            }

            if (!state.Reports.ContainsKey(reportId))
            {
                return GemReportErrors.UnknownReport;
            }

            List<uint> linked = [.. ReportsForEvent(eventId)];

            if (!linked.Remove(reportId))
            {
                return GemReportErrors.ReportNotLinked;
            }

            PublishLinks(state, eventId, linked);
            return GemReportErrors.None;
        }
    }

    private void PublishLinks(LinkState state, uint eventId, List<uint> reportIds)
    {
        var links = state.EventLinks.ToDictionary(static pair => pair.Key, static pair => pair.Value);

        links.Remove(eventId);

        if (reportIds.Count > 0)
        {
            links[eventId] = [.. reportIds];
        }

        Publish(state with { EventLinks = links.ToFrozenDictionary() });
    }

    /// <summary>Applies an S2F37 enable or disable.</summary>
    /// <param name="eventIds">The events to change. An empty list means every event.</param>
    /// <param name="enabled">Whether they should report.</param>
    /// <returns>The ERACK to answer with.</returns>
    public GemEnableEventAcknowledgement SetEventsEnabled(IReadOnlyList<uint> eventIds, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(eventIds);

        lock (_gate)
        {
            var state = Current;

            if (eventIds.Count == 0)
            {
                Publish(state with
                {
                    EnabledEvents = enabled ? Events.Keys.ToFrozenSet() : FrozenSet<uint>.Empty,
                });

                return GemEnableEventAcknowledgement.Accepted;
            }

            foreach (var eventId in eventIds)
            {
                if (!Events.ContainsKey(eventId))
                {
                    return GemEnableEventAcknowledgement.UnknownEvent;
                }
            }

            var set = new HashSet<uint>(state.EnabledEvents);

            foreach (var eventId in eventIds)
            {
                if (enabled)
                {
                    set.Add(eventId);
                }
                else
                {
                    set.Remove(eventId);
                }
            }

            Publish(state with { EnabledEvents = set.ToFrozenSet() });
            return GemEnableEventAcknowledgement.Accepted;
        }
    }

    /// <summary>Applies an S5F3 alarm enable or disable.</summary>
    /// <param name="alarmId">The ALID, or zero for every alarm.</param>
    /// <param name="enabled">Whether it should report.</param>
    /// <returns>The ACKC5 to answer with.</returns>
    public GemAlarmAcknowledgement SetAlarmEnabled(ulong alarmId, bool enabled)
    {
        lock (_gate)
        {
            var state = Current;

            if (alarmId == 0)
            {
                Publish(state with
                {
                    EnabledAlarms = enabled ? Alarms.Keys.ToFrozenSet() : FrozenSet<ulong>.Empty,
                });

                return GemAlarmAcknowledgement.Accepted;
            }

            if (!Alarms.ContainsKey(alarmId))
            {
                return GemAlarmAcknowledgement.Error;
            }

            var set = new HashSet<ulong>(state.EnabledAlarms);

            if (enabled)
            {
                set.Add(alarmId);
            }
            else
            {
                set.Remove(alarmId);
            }

            Publish(state with { EnabledAlarms = set.ToFrozenSet() });
            return GemAlarmAcknowledgement.Accepted;
        }
    }

    /// <summary>Applies an S2F45 limit definition.</summary>
    /// <param name="definitions">
    /// What to change. A definition changes the limits it names and leaves the variable's others
    /// alone; one that names none removes every limit on its variable, and an empty list removes
    /// every limit on every variable.
    /// </param>
    /// <returns>VLAACK, and everything that was wrong.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="definitions"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <strong>All or nothing.</strong> One thing wrong anywhere and no limit moves, the way one
    /// unknown VID refuses a whole S2F33 - and every fault is reported, not only the first, so a
    /// host that sent twenty limits can put them all right at once.
    /// </remarks>
    public GemVariableLimitReply DefineVariableLimits(IReadOnlyList<GemVariableLimitDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);

        return DefineVariableLimits([.. definitions.Select(static definition => new GemLimitCodec.Request(
            definition.VariableId,
            [
                .. definition.Limits.Select(static limit =>
                    new GemLimitCodec.Change(limit.Id, GemVariableLimitAcknowledgement.Accepted, limit)),
                .. definition.Removed.Select(static id =>
                    new GemLimitCodec.Change(id, GemVariableLimitAcknowledgement.Accepted, null)),
            ]))]);
    }

    /// <summary>Applies an S2F45 as it arrived, faults and all.</summary>
    internal GemVariableLimitReply DefineVariableLimits(IReadOnlyList<GemLimitCodec.Request> requests)
    {
        lock (_gate)
        {
            var state = Current;

            if (requests.Count == 0)
            {
                Publish(state with { Limits = FrozenDictionary<uint, GemVariableLimit[]>.Empty });
                return new GemVariableLimitReply(GemLimitDefinitionAcknowledgement.Accepted, []);
            }

            var limits = state.Limits.ToDictionary(pair => pair.Key, pair => pair.Value);
            List<GemVariableLimitError> errors = [];
            HashSet<uint> named = [];

            foreach (var (variableId, changes) in requests)
            {
                if (variableId is not { } wide || wide > uint.MaxValue
                    || !Variables.TryGetValue((uint)wide, out var variable))
                {
                    errors.Add(new GemVariableLimitError(variableId, GemLimitVariableAcknowledgement.NoSuchVariable));
                    continue;
                }

                if (!variable.SupportsLimits)
                {
                    errors.Add(new GemVariableLimitError(variableId, GemLimitVariableAcknowledgement.NoLimitsCapability));
                    continue;
                }

                if (!named.Add(variable.Id))
                {
                    errors.Add(new GemVariableLimitError(variableId, GemLimitVariableAcknowledgement.RepeatedVariable));
                    continue;
                }

                if (changes is null)
                {
                    errors.Add(new GemVariableLimitError(variableId, GemLimitVariableAcknowledgement.LimitValueError));
                    continue;
                }

                // Naming no limit removes them all; naming some leaves the rest where they were.
                var after = changes.Count == 0
                    ? []
                    : LimitsFor(variable.Id).ToDictionary(limit => limit.Id);

                HashSet<byte> seen = [];

                foreach (var change in changes)
                {
                    var fault = change.LimitId is { } id && !seen.Add(id)
                        ? GemVariableLimitAcknowledgement.DuplicateLimit
                        : change.Fault != GemVariableLimitAcknowledgement.Accepted
                            ? change.Fault
                            : change.Limit?.Upper > variable.LimitMaximum
                                ? GemVariableLimitAcknowledgement.UpperAboveMaximum
                                : change.Limit?.Lower < variable.LimitMinimum
                                    ? GemVariableLimitAcknowledgement.LowerBelowMinimum
                                    : GemVariableLimitAcknowledgement.Accepted;

                    if (fault != GemVariableLimitAcknowledgement.Accepted)
                    {
                        errors.Add(new GemVariableLimitError(
                            variableId,
                            GemLimitVariableAcknowledgement.LimitValueError,
                            change.LimitId,
                            fault));
                    }
                    else if (change.Limit is { } limit)
                    {
                        after[limit.Id] = limit;
                    }
                    else
                    {
                        // Removing a limit that is not defined is not a fault: every one of the 256
                        // is there to be defined, and afterwards it is undefined either way.
                        after.Remove(change.LimitId!.Value);
                    }
                }

                if (after.Count == 0)
                {
                    limits.Remove(variable.Id);
                }
                else
                {
                    limits[variable.Id] = [.. after.Values.OrderBy(limit => limit.Id)];
                }
            }

            if (errors.Count > 0)
            {
                return new GemVariableLimitReply(GemLimitDefinitionAcknowledgement.DefinitionError, errors);
            }

            Publish(state with { Limits = limits.ToFrozenDictionary() });

            return new GemVariableLimitReply(GemLimitDefinitionAcknowledgement.Accepted, []);
        }
    }

    /// <summary>Gets the variables that have limits in force.</summary>
    public IReadOnlyCollection<uint> DefinedLimits => Current.Limits.Keys;

    /// <summary>Gets the limits in force on a variable.</summary>
    /// <param name="variableId">The VID.</param>
    /// <returns>The limits in order of their identifiers, or an empty list when the host has defined none.</returns>
    public IReadOnlyList<GemVariableLimit> LimitsFor(uint variableId)
        => Current.Limits.TryGetValue(variableId, out var limits) ? limits : [];

    /// <summary>Gets the predefined status forms, keyed by <c>SFCD</c>.</summary>
    /// <remarks>
    /// The machine's own, so they are here rather than in the state a host can edit: a form is not
    /// a report, and S2F33 cannot define one. Empty when the equipment declares none, which is how
    /// S1F6 and S1F8 come to answer with the zero-length list that means "no such form".
    /// </remarks>
    public FrozenDictionary<byte, uint[]> StatusForms { get; }

    /// <summary>Gets the resets S2F19 can ask for, keyed by their code.</summary>
    /// <remarks>
    /// The machine's own, like <see cref="StatusForms"/>, and for the same reason: the code has no
    /// table, so what each one does is the equipment's to say. Empty when the equipment declares
    /// none, which is how every S2F19 comes to be answered Denied.
    /// </remarks>
    public IReadOnlyDictionary<byte, GemReset> Resets { get; }

    private LinkState Current => Volatile.Read(ref _state);

    private void Publish(LinkState state) => Volatile.Write(ref _state, state);

    /// <summary>Everything the host can change, as one value that is replaced rather than edited.</summary>
    private sealed record LinkState(
        FrozenDictionary<uint, uint[]> Reports,
        FrozenDictionary<uint, uint[]> EventLinks,
        FrozenSet<uint> EnabledEvents,
        FrozenSet<ulong> EnabledAlarms,
        FrozenDictionary<uint, GemVariableLimit[]> Limits);
}

/// <summary>Builds a <see cref="GemEquipmentModel"/>.</summary>
/// <remarks>
/// Every <c>Add</c> refuses a duplicate identifier rather than overwriting. Two variables sharing
/// an SVID is a configuration mistake that would otherwise surface as a host reading the wrong
/// sensor.
/// </remarks>
public sealed class GemEquipmentModelBuilder
{
    private readonly Dictionary<uint, GemVariable> _variables = [];
    private readonly Dictionary<uint, GemEquipmentConstant> _constants = [];
    private readonly Dictionary<uint, GemCollectionEvent> _events = [];
    private GemControlStateEvents? _controlStateEvents;
    private GemSpoolEvents? _spoolEvents;
    private uint? _messageRecognitionEvent;
    private uint? _constantChangeEvent;
    private uint? _processProgramChangeEvent;
    private readonly GemOperatorChanges _operatorChanges = new();
    private readonly GemStandardVariables _standardVariables = new();
    private readonly GemStandardConstants _standardConstants = new();
    private readonly Dictionary<ulong, GemAlarm> _alarms = [];
    private readonly Dictionary<string, GemRemoteCommand> _commands = new(StringComparer.Ordinal);
    private readonly List<GemReport> _reports = [];
    private readonly Dictionary<byte, uint[]> _statusForms = [];
    private readonly Dictionary<byte, GemReset> _resets = [];

    /// <summary>Adds a status variable the host can read with S1F3.</summary>
    /// <param name="id">The SVID.</param>
    /// <param name="name">The name.</param>
    /// <param name="read">Reads the current value. The caller disposes what it returns.</param>
    /// <param name="units">The units, in E5 notation.</param>
    /// <param name="limitEventId">
    /// The collection event raised when this variable crosses one of the limits a host set with
    /// S2F45. <see langword="null"/> means the variable has no limits capability - see
    /// <see cref="GemVariable.LimitEventId"/> for why the event is the machine's to name and the
    /// limit is the host's.
    /// </param>
    /// <param name="limitMinimum">LIMITMIN, the least a limit's boundary may be. <see langword="null"/> documents none.</param>
    /// <param name="limitMaximum">LIMITMAX, the most a limit's boundary may be. <see langword="null"/> documents none.</param>
    /// <returns>This builder, for chaining.</returns>
    public GemEquipmentModelBuilder AddStatusVariable(
        uint id,
        string name,
        Func<SecsItem> read,
        string units = "",
        uint? limitEventId = null,
        double? limitMinimum = null,
        double? limitMaximum = null)
        => AddVariable(new GemVariable
        {
            Id = id,
            Name = name,
            Read = read,
            Units = units,
            Kind = GemVariableKind.Status,
            LimitEventId = limitEventId,
            LimitMinimum = limitMinimum,
            LimitMaximum = limitMaximum,
        });

    /// <summary>Adds a status variable GEM has a name for, which the equipment reads from itself.</summary>
    /// <param name="id">The SVID.</param>
    /// <param name="variable">Which of them.</param>
    /// <param name="name">What the namelist calls it. <see langword="null"/> gives the name GEM has for it.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <exception cref="ArgumentException">The identifier is already used.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="variable"/> is none of them.</exception>
    /// <remarks>
    /// An ordinary status variable otherwise: a host reads, reports and traces it like the rest. The
    /// value is the one at the moment the report is built. A model with one of these belongs to the last
    /// <see cref="GemEquipment"/> it was given to, and cannot be read before there is one.
    /// </remarks>
    public GemEquipmentModelBuilder AddStandardVariable(uint id, GemStandardVariable variable, string? name = null)
    {
        if (!Enum.IsDefined(variable))
        {
            throw new ArgumentOutOfRangeException(nameof(variable), variable, "This is not one of the variables GEM names.");
        }

        var source = _standardVariables;

        return AddStatusVariable(
            id,
            name ?? variable switch
            {
                GemStandardVariable.ModelName => "MDLN",
                GemStandardVariable.SoftwareRevision => "SOFTREV",
                _ => variable.ToString(),
            },
            () => source.Read(variable));
    }

    /// <summary>Adds a data variable, which is meaningful only inside the report of its event.</summary>
    /// <param name="id">The DVID.</param>
    /// <param name="name">The name.</param>
    /// <param name="read">Reads the current value. The caller disposes what it returns.</param>
    /// <param name="units">The units, in E5 notation.</param>
    /// <returns>This builder, for chaining.</returns>
    public GemEquipmentModelBuilder AddDataVariable(uint id, string name, Func<SecsItem> read, string units = "")
        => AddVariable(new GemVariable
        {
            Id = id,
            Name = name,
            Read = read,
            Units = units,
            Kind = GemVariableKind.Data,
        });

    /// <summary>Adds a data variable that has a value only while its event is reported.</summary>
    /// <param name="id">The DVID.</param>
    /// <param name="name">The name.</param>
    /// <param name="units">The units, in E5 notation.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <remarks>
    /// The value comes with the event, through
    /// <see cref="GemEquipment.TriggerEventAsync(uint, IReadOnlyDictionary{uint, Func{SecsItem}}, CancellationToken)"/>.
    /// Anywhere else it is a list of nothing, as a variable the machine does not have is: a report that a host asks
    /// for with S6F15 or S6F19, and an event that was reported without it.
    /// </remarks>
    public GemEquipmentModelBuilder AddDataVariable(uint id, string name, string units = "")
        => AddDataVariable(id, name, static () => SecsItem.L(), units);

    /// <summary>Adds a variable.</summary>
    /// <param name="variable">The variable.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <exception cref="ArgumentException">The identifier is already used.</exception>
    public GemEquipmentModelBuilder AddVariable(GemVariable variable)
    {
        ArgumentNullException.ThrowIfNull(variable);

        if (!_variables.TryAdd(variable.Id, variable))
        {
            throw new ArgumentException($"Variable {variable.Id} is already defined.", nameof(variable));
        }

        return this;
    }

    /// <summary>Adds an equipment constant.</summary>
    /// <param name="constant">The constant.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <exception cref="ArgumentException">The identifier is already used.</exception>
    public GemEquipmentModelBuilder AddConstant(GemEquipmentConstant constant)
    {
        ArgumentNullException.ThrowIfNull(constant);

        if (!_constants.TryAdd(constant.Id, constant))
        {
            throw new ArgumentException($"Equipment constant {constant.Id} is already defined.", nameof(constant));
        }

        return this;
    }

    /// <summary>Adds an equipment constant GEM has a name for, which the equipment reads and sets itself.</summary>
    /// <param name="id">The ECID.</param>
    /// <param name="constant">Which of them.</param>
    /// <param name="name">What the namelist calls it. <see langword="null"/> gives the name GEM has for it.</param>
    /// <param name="defaultValue">The machine's own default, for S2F30. <see langword="null"/> documents none.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <exception cref="ArgumentException">The identifier is already used.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="constant"/> is none of them.</exception>
    /// <remarks>
    /// <para>
    /// A host sets it with S2F15 like any other, and it takes effect without the application. A restart
    /// starts from <see cref="GemOptions"/> again: a machine that is to keep what a host set saves the
    /// options when <see cref="GemEquipment.ConstantsChanged"/> is raised.
    /// </para>
    /// <para>
    /// A model with one of these belongs to the last <see cref="GemEquipment"/> it was given to, and
    /// cannot be read before there is one. The three about the spool need a machine that has a spool.
    /// </para>
    /// </remarks>
    public GemEquipmentModelBuilder AddStandardConstant(
        uint id,
        GemStandardConstant constant,
        string? name = null,
        Func<SecsItem>? defaultValue = null)
    {
        if (!Enum.IsDefined(constant))
        {
            throw new ArgumentOutOfRangeException(nameof(constant), constant, "This is not one of the constants GEM names.");
        }

        var source = _standardConstants;

        var (units, minimum, maximum) = constant switch
        {
            GemStandardConstant.EstablishCommunicationsTimeout
                => ("s", static () => SecsItem.U2(1), static () => SecsItem.U2(ushort.MaxValue)),
            GemStandardConstant.MaxSpoolTransmit
                => (string.Empty, static () => SecsItem.U4(0), static () => SecsItem.U4(int.MaxValue)),
            GemStandardConstant.TimeFormat
                => (string.Empty, static () => SecsItem.U1((byte)SecsTimeFormat.Characters12), static () => SecsItem.U1((byte)SecsTimeFormat.Extended)),
            _ => (string.Empty, (Func<SecsItem>)(static () => SecsItem.Boolean(false)), (Func<SecsItem>)(static () => SecsItem.Boolean(true))),
        };

        AddConstant(new GemEquipmentConstant
        {
            Id = id,
            Name = name ?? constant.ToString(),
            Units = units,
            Read = () => source.Read(constant),
            Check = value => source.Set(constant, value, isTrial: true),
            Write = value => source.Set(constant, value, isTrial: false),
            Minimum = minimum,
            Maximum = maximum,
            Default = defaultValue,
        });

        source.Declare(constant);

        return this;
    }

    /// <summary>Adds a collection event.</summary>
    /// <param name="id">The CEID.</param>
    /// <param name="name">The name.</param>
    /// <param name="enabledByDefault">Whether it reports before the host says otherwise.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <exception cref="ArgumentException">The identifier is already used.</exception>
    public GemEquipmentModelBuilder AddEvent(uint id, string name, bool enabledByDefault = true)
        => AddEvent(id, name, [], enabledByDefault);

    /// <summary>Adds a collection event and says which variables it is about.</summary>
    /// <param name="id">The CEID.</param>
    /// <param name="name">The name.</param>
    /// <param name="variableIds">The VIDs the event concerns, in the order S1F24 should give them.</param>
    /// <param name="enabledByDefault">Whether it reports before the host says otherwise.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="variableIds"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The identifier is already used.</exception>
    /// <remarks>
    /// <para>
    /// <strong>This is not a report.</strong> A report is what a host asked to be sent with the
    /// event, through S2F33 and S2F35, and it can be replaced at any time. This is what the
    /// machine says the event is <em>about</em>, which is what S1F24 answers - a namelist describes
    /// the equipment, not the conversation. Leaving it out is honest for a machine that has not
    /// made the association.
    /// </para>
    /// <para>
    /// The identifiers are not checked against the variables added to this builder, deliberately:
    /// the order of the calls would otherwise matter, and a model that had to be built
    /// variables-first would be a worse model for one check a host cannot act on anyway.
    /// </para>
    /// </remarks>
    public GemEquipmentModelBuilder AddEvent(
        uint id,
        string name,
        IReadOnlyList<uint> variableIds,
        bool enabledByDefault = true)
    {
        ArgumentNullException.ThrowIfNull(variableIds);

        var added = new GemCollectionEvent
        {
            Id = id,
            Name = name,
            EnabledByDefault = enabledByDefault,
            VariableIds = variableIds,
        };

        if (!_events.TryAdd(id, added))
        {
            throw new ArgumentException($"Collection event {id} is already defined.", nameof(id));
        }

        return this;
    }

    /// <summary>Adds the three events a machine reports its control state with, and has it report them.</summary>
    /// <param name="offline">The CEID for going off-line.</param>
    /// <param name="local">The CEID for being on-line with control at the machine.</param>
    /// <param name="remote">The CEID for being on-line with control at the host.</param>
    /// <param name="enabledByDefault">Whether they report before the host says otherwise.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <exception cref="ArgumentException">An identifier is already used, or used twice here.</exception>
    /// <exception cref="InvalidOperationException">They were added before.</exception>
    /// <remarks>
    /// <para>
    /// The equipment triggers these itself, and it has to: going off-line is an event, and an
    /// off-line machine sends none. This one is let out, once, behind the reply to the S1F15 that
    /// asked for it. An application that triggered an event of its own from
    /// <see cref="GemEquipment.ControlStateChanged"/> would find it too late.
    /// </para>
    /// <para>
    /// Report <see cref="GemStandardVariable.ControlState"/> with them, in the report linked to each.
    /// </para>
    /// </remarks>
    public GemEquipmentModelBuilder AddControlStateEvents(uint offline, uint local, uint remote, bool enabledByDefault = true)
    {
        if (_controlStateEvents is not null)
        {
            throw new InvalidOperationException("The control state events are already defined.");
        }

        AddEvent(offline, "EquipmentOffline", enabledByDefault);
        AddEvent(local, "ControlStateLocal", enabledByDefault);
        AddEvent(remote, "ControlStateRemote", enabledByDefault);
        _controlStateEvents = new GemControlStateEvents(offline, local, remote);

        return this;
    }

    /// <summary>Adds the three events a machine reports its spooling with, and has it report them.</summary>
    /// <param name="activated">The CEID for a spool that has started to hold messages.</param>
    /// <param name="deactivated">The CEID for a spool that is empty again, sent or purged.</param>
    /// <param name="transmitFailure">The CEID for held messages that could not be sent when the host asked.</param>
    /// <param name="enabledByDefault">Whether they report before the host says otherwise.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <exception cref="ArgumentException">An identifier is already used, or used twice here.</exception>
    /// <exception cref="InvalidOperationException">They were added before.</exception>
    /// <remarks>
    /// <para>
    /// The equipment triggers these itself. The first is the oldest message in the spool, in front of
    /// whatever the host missed, and an application could not put it there. The second is the first
    /// report to go out as it happens again.
    /// </para>
    /// <para>
    /// <strong>With them, every loss of the host leaves something to fetch</strong>, so a host that
    /// comes back always has to send S6F23. Without them, one that missed nothing need not. Neither
    /// comes from equipment that has no spool.
    /// </para>
    /// </remarks>
    public GemEquipmentModelBuilder AddSpoolEvents(
        uint activated,
        uint deactivated,
        uint transmitFailure,
        bool enabledByDefault = true)
    {
        if (_spoolEvents is not null)
        {
            throw new InvalidOperationException("The spool's events are already defined.");
        }

        AddEvent(activated, "SpoolingActivated", enabledByDefault);
        AddEvent(deactivated, "SpoolingDeactivated", enabledByDefault);
        AddEvent(transmitFailure, "SpoolTransmitFailure", enabledByDefault);
        _spoolEvents = new GemSpoolEvents(activated, deactivated, transmitFailure);

        return this;
    }

    /// <summary>Adds the event for an operator who has seen a message from the host.</summary>
    /// <param name="eventId">The CEID.</param>
    /// <param name="enabledByDefault">Whether it reports before the host says otherwise.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <exception cref="ArgumentException">The identifier is already used.</exception>
    /// <exception cref="InvalidOperationException">It was added before.</exception>
    /// <remarks>
    /// GEM asks it of a machine with a terminal. The application says when, with
    /// <see cref="GemEquipment.RecognizeMessageAsync"/>.
    /// </remarks>
    public GemEquipmentModelBuilder AddMessageRecognitionEvent(uint eventId, bool enabledByDefault = true)
    {
        ThrowIfDefined(_messageRecognitionEvent);
        AddEvent(eventId, "MessageRecognition", enabledByDefault);
        _messageRecognitionEvent = eventId;

        return this;
    }

    /// <summary>Adds the event for an equipment constant an operator has changed, and the variable that says which.</summary>
    /// <param name="eventId">The CEID.</param>
    /// <param name="variableId">The DVID of <c>ECIDChange</c>, a <c>U4</c> with the ECID.</param>
    /// <param name="enabledByDefault">Whether it reports before the host says otherwise.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <exception cref="ArgumentException">An identifier is already used.</exception>
    /// <exception cref="InvalidOperationException">It was added before.</exception>
    /// <remarks>
    /// The application says when, with <see cref="GemEquipment.ReportConstantChangeAsync"/>. The host
    /// links a report with the variable to the event: until then it learns that a constant has changed,
    /// and not which. Until an operator has changed one the variable is a <c>U4</c> of no values.
    /// </remarks>
    public GemEquipmentModelBuilder AddConstantChangeEvent(uint eventId, uint variableId, bool enabledByDefault = true)
    {
        ThrowIfDefined(_constantChangeEvent);
        AddDataVariable(variableId, "ECIDChange", _operatorChanges.ConstantId);
        AddEvent(eventId, "OperatorECChange", [variableId], enabledByDefault);
        _constantChangeEvent = eventId;

        return this;
    }

    /// <summary>Adds the event for a process program an operator has created, edited or deleted, and the two variables that say which and how.</summary>
    /// <param name="eventId">The CEID.</param>
    /// <param name="nameVariableId">The DVID of <c>PPChangeName</c>, text with the PPID.</param>
    /// <param name="statusVariableId">The DVID of <c>PPChangeStatus</c>, a <c>U1</c> numbered as <see cref="GemProcessProgramChange"/> is.</param>
    /// <param name="enabledByDefault">Whether it reports before the host says otherwise.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <exception cref="ArgumentException">An identifier is already used.</exception>
    /// <exception cref="InvalidOperationException">It was added before.</exception>
    /// <remarks>
    /// The application says when, with <see cref="GemEquipment.ReportProcessProgramChangeAsync"/>. The
    /// host links a report with both variables to it, as for <see cref="AddConstantChangeEvent"/>.
    /// Until an operator has done anything the name is empty, and the status is a <c>U1</c> of no values.
    /// </remarks>
    public GemEquipmentModelBuilder AddProcessProgramChangeEvent(
        uint eventId,
        uint nameVariableId,
        uint statusVariableId,
        bool enabledByDefault = true)
    {
        ThrowIfDefined(_processProgramChangeEvent);
        AddDataVariable(nameVariableId, "PPChangeName", _operatorChanges.ProgramName);
        AddDataVariable(statusVariableId, "PPChangeStatus", _operatorChanges.ProgramStatus);
        AddEvent(eventId, "PPChange", [nameVariableId, statusVariableId], enabledByDefault);
        _processProgramChangeEvent = eventId;

        return this;
    }

    private static void ThrowIfDefined(uint? eventId)
    {
        if (eventId is { } defined)
        {
            throw new InvalidOperationException($"This event is already defined, as {defined}.");
        }
    }

    /// <summary>Adds a default report definition.</summary>
    /// <param name="id">The RPTID.</param>
    /// <param name="variableIds">The variables it carries, in report order.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <remarks>A host may replace the whole set with S2F33, so this is a starting point.</remarks>
    public GemEquipmentModelBuilder AddReport(uint id, params uint[] variableIds)
    {
        ArgumentNullException.ThrowIfNull(variableIds);

        if (_reports.Exists(report => report.Id == id))
        {
            throw new ArgumentException($"Report {id} is already defined.", nameof(id));
        }

        _reports.Add(new GemReport { Id = id, VariableIds = variableIds });
        return this;
    }

    /// <summary>Adds a predefined status form - what an <c>SFCD</c> selects in S1F5 and S1F7.</summary>
    /// <param name="code">The SFCD.</param>
    /// <param name="variableIds">The status variables it reports, in form order.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="variableIds"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The code is already used.</exception>
    /// <remarks>
    /// <para>
    /// Not a report, and not replaceable by a host: see <see cref="GemStatusForm"/>. Equipment that
    /// declares no forms answers both messages with the zero-length list that means "no such
    /// form", which is the refusal those rows have - neither carries an acknowledgement code.
    /// </para>
    /// <para>
    /// A code of zero is allowed, unlike the identifiers elsewhere in this builder. <c>SFCD</c> has
    /// no table, so nothing in the reference reserves zero for anything - and refusing it would be
    /// this library inventing a rule about a byte it does not interpret.
    /// </para>
    /// </remarks>
    public GemEquipmentModelBuilder AddStatusForm(byte code, params uint[] variableIds)
    {
        ArgumentNullException.ThrowIfNull(variableIds);

        if (_statusForms.ContainsKey(code))
        {
            throw new ArgumentException($"Status form {code} is already defined.", nameof(code));
        }

        _statusForms[code] = variableIds;
        return this;
    }

    /// <summary>Adds an alarm.</summary>
    /// <param name="alarm">The alarm.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <exception cref="ArgumentException">The identifier is already used, or is zero.</exception>
    public GemEquipmentModelBuilder AddAlarm(GemAlarm alarm)
    {
        ArgumentNullException.ThrowIfNull(alarm);

        if (alarm.Id == 0)
        {
            // S5F3 reserves zero for "every alarm", so an alarm numbered zero could never be
            // enabled or disabled on its own.
            throw new ArgumentException("Alarm identifier zero is reserved for 'all alarms'.", nameof(alarm));
        }

        if (!_alarms.TryAdd(alarm.Id, alarm))
        {
            throw new ArgumentException($"Alarm {alarm.Id} is already defined.", nameof(alarm));
        }

        return this;
    }

    /// <summary>Adds a remote command.</summary>
    /// <param name="name">The RCMD.</param>
    /// <param name="handler">The handler.</param>
    /// <param name="requiresRemoteControl">Whether it needs the on-line remote control state.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <exception cref="ArgumentException">The name is already used.</exception>
    public GemEquipmentModelBuilder AddRemoteCommand(
        string name,
        GemRemoteCommandHandler handler,
        bool requiresRemoteControl = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(handler);

        var command = new GemRemoteCommand
        {
            Name = name,
            Handler = handler,
            RequiresRemoteControl = requiresRemoteControl,
        };

        if (!_commands.TryAdd(name, command))
        {
            throw new ArgumentException($"Remote command '{name}' is already defined.", nameof(name));
        }

        return this;
    }

    /// <summary>Adds a reset - what a code in S2F19 selects.</summary>
    /// <param name="reset">The reset.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="reset"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The reset has no handler, or its code is already used.</exception>
    /// <remarks>
    /// <para>
    /// The pattern <see cref="AddStatusForm"/> and <see cref="AddRemoteCommand"/> share: a code the
    /// equipment declares, and a refusal for every code it does not. A code of zero is allowed for
    /// the reason it is allowed there - the reset code has no table, so nothing reserves it.
    /// </para>
    /// <para>
    /// Equipment that declares none still answers S2F19, with Denied: the message is GEM's own
    /// stream 2 and is in <see cref="GemEquipment.HandledMessages"/>, the way S2F21 is answered
    /// "does not exist" by a machine with no commands.
    /// </para>
    /// </remarks>
    public GemEquipmentModelBuilder AddReset(GemReset reset)
    {
        ArgumentNullException.ThrowIfNull(reset);

        if (reset.Handler is null)
        {
            throw new ArgumentException($"Reset {reset.Code} has no handler.", nameof(reset));
        }

        if (!_resets.TryAdd(reset.Code, reset))
        {
            throw new ArgumentException($"Reset {reset.Code} is already defined.", nameof(reset));
        }

        return this;
    }

    /// <summary>Freezes what has been added into a model.</summary>
    /// <returns>The model.</returns>
    /// <exception cref="InvalidOperationException">A default report names a variable that does not exist.</exception>
    public GemEquipmentModel Build()
    {
        foreach (var report in _reports)
        {
            foreach (var variableId in report.VariableIds)
            {
                if (!_variables.ContainsKey(variableId))
                {
                    // Caught here rather than at run time: a default report with a typo would
                    // otherwise produce an event report that is silently short a value.
                    throw new InvalidOperationException(
                        $"Report {report.Id} names variable {variableId}, which is not defined.");
                }
            }
        }

        // The same check the reports get, for the same reason: a form naming a variable that does
        // not exist would answer S1F6 silently short a value, and a typo in a form is as easy to
        // make as a typo in a report. Status variables only, because S1F5 and S1F7 ask for status -
        // a data variable there would be the mistake S1F21 exists to keep apart from S1F11.
        foreach (var (code, variableIds) in _statusForms)
        {
            foreach (var variableId in variableIds)
            {
                if (!_variables.TryGetValue(variableId, out var variable))
                {
                    throw new InvalidOperationException(
                        $"Status form {code} names variable {variableId}, which is not defined.");
                }

                if (variable.Kind != GemVariableKind.Status)
                {
                    throw new InvalidOperationException(
                        $"Status form {code} names variable {variableId}, which is a data variable rather than a status variable.");
                }
            }
        }

        return new GemEquipmentModel(
            _variables.ToFrozenDictionary(),
            _constants.ToFrozenDictionary(),
            _events.ToFrozenDictionary(),
            _alarms.ToFrozenDictionary(),
            _commands.ToFrozenDictionary(StringComparer.Ordinal),
            _reports,
            _statusForms.ToFrozenDictionary(),
            _resets.ToFrozenDictionary(),
            _controlStateEvents,
            _spoolEvents,
            _messageRecognitionEvent,
            _constantChangeEvent,
            _processProgramChangeEvent,
            _operatorChanges,
            _standardVariables,
            _standardConstants);
    }
}
