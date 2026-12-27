// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Microsoft.Extensions.Options;

namespace Barbatos.SecsGem.Gem;

/// <summary>
/// How the host side behaves. Bound from <c>Barbatos:GemHost</c> and validated on start.
/// </summary>
/// <remarks>
/// Short, because a host has far fewer decisions to make than a machine. It has no control state
/// to defend, no spool, and no reports of its own to define - it answers for its identity, and it
/// decides whether to agree to talk.
/// </remarks>
public sealed class GemHostOptions
{
    /// <summary>The configuration section these are bound from.</summary>
    public const string SectionName = "Barbatos:GemHost";

    /// <summary>Gets or sets the host's own MDLN, for S1F2 and S1F14.</summary>
    /// <remarks>
    /// The <em>host's</em>, not the machine's. A host that reports the equipment's model name back
    /// at it has told the machine nothing, and the pair is harder to read in a log than it needs
    /// to be.
    /// </remarks>
    public string ModelName { get; set; } = "BRBTOS-HOST";

    /// <summary>Gets or sets the host's own SOFTREV.</summary>
    public string SoftwareRevision { get; set; } = "0.1.0";

    /// <summary>Gets or sets a value indicating whether an equipment-initiated S1F13 is accepted.</summary>
    /// <remarks>
    /// <para>
    /// On by default. Off answers COMMACK 1, which is a real thing for a host to say: it is how a
    /// host under maintenance tells a machine to keep retrying rather than leaving it to time out
    /// against silence.
    /// </para>
    /// <para>
    /// It does not stop <see cref="GemHost.EstablishCommunicationsAsync"/>. Refusing the machine's
    /// request and then making one of your own is contradictory, but it is the host's contradiction
    /// to make, and a flag that quietly disabled an explicit call would be worse.
    /// </para>
    /// </remarks>
    public bool AcceptCommunications { get; set; } = true;
}

/// <summary>Validates <see cref="GemHostOptions"/> on start.</summary>
public sealed class GemHostOptionsValidator : IValidateOptions<GemHostOptions>
{
    /// <inheritdoc/>
    public ValidateOptionsResult Validate(string? name, GemHostOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];

        if (string.IsNullOrWhiteSpace(options.ModelName))
        {
            failures.Add($"{nameof(GemHostOptions.ModelName)} (MDLN) must not be empty.");
        }
        else if (options.ModelName.Length > GemOptions.MaxIdentityLength)
        {
            failures.Add(
                $"{nameof(GemHostOptions.ModelName)} is {options.ModelName.Length} characters; "
                + $"E30 allows {GemOptions.MaxIdentityLength}.");
        }

        if (options.SoftwareRevision.Length > GemOptions.MaxIdentityLength)
        {
            failures.Add(
                $"{nameof(GemHostOptions.SoftwareRevision)} is {options.SoftwareRevision.Length} characters; "
                + $"E30 allows {GemOptions.MaxIdentityLength}.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}

/// <summary>MDLN and SOFTREV, as the other end reports them.</summary>
public sealed class GemEquipmentIdentity
{
    /// <summary>Initialises an identity.</summary>
    /// <param name="modelName">MDLN.</param>
    /// <param name="softwareRevision">SOFTREV.</param>
    public GemEquipmentIdentity(string modelName, string softwareRevision)
    {
        ArgumentNullException.ThrowIfNull(modelName);
        ArgumentNullException.ThrowIfNull(softwareRevision);

        ModelName = modelName;
        SoftwareRevision = softwareRevision;
    }

    /// <summary>Gets the model name.</summary>
    public string ModelName { get; }

    /// <summary>Gets the software revision.</summary>
    public string SoftwareRevision { get; }

    /// <summary>Returns the model and revision.</summary>
    /// <returns>For example <c>BRBTOS-1 0.1.0</c>.</returns>
    public override string ToString() => $"{ModelName} {SoftwareRevision}";
}

/// <summary>
/// What a machine calls one collection event, and which variables it says the event is about -
/// S1F24.
/// </summary>
/// <remarks>
/// <para>
/// <strong>This is the machine's own account of an event, not the host's.</strong> The variables
/// here are what the equipment says the event concerns; the variables a host will actually
/// <em>receive</em> with it are the reports linked through S2F33 and S2F35, which can be
/// reconfigured at any time. The two are easy to confuse and a host that treated this as its
/// report definition would be surprised the first time somebody relinked.
/// </para>
/// <para>
/// An event the machine does not have comes back with a zero-length name, the same way an unknown
/// variable does in <see cref="GemVariableDescription"/> - so <see cref="Exists"/> is how you tell
/// rather than a missing entry.
/// </para>
/// </remarks>
public sealed class GemEventDescription
{
    /// <summary>Initialises a description.</summary>
    /// <param name="id">CEID.</param>
    /// <param name="name">CENAME.</param>
    /// <param name="variableIds">The VIDs the machine says the event is about, in the order it gave them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> or <paramref name="variableIds"/> is <see langword="null"/>.</exception>
    public GemEventDescription(ulong id, string name, IReadOnlyList<ulong> variableIds)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(variableIds);

        Id = id;
        Name = name;
        VariableIds = variableIds;
    }

    /// <summary>Gets the CEID.</summary>
    public ulong Id { get; }

    /// <summary>Gets the name, or an empty string when the machine has no such event.</summary>
    public string Name { get; }

    /// <summary>Gets the variables the machine says the event is about, in the order it gave them.</summary>
    public IReadOnlyList<ulong> VariableIds { get; }

    /// <summary>Gets a value indicating whether the machine has this event.</summary>
    /// <remarks>
    /// E5 answers an unknown identifier with a zero-length name rather than by leaving it out,
    /// which keeps the reply aligned with the request. So an empty name is the equipment saying
    /// "not mine", and it is worth a property rather than a comparison at every call site.
    /// </remarks>
    public bool Exists => Name.Length > 0;

    /// <summary>Returns the name, the identifier and how many variables it carries.</summary>
    /// <returns>For example <c>PPChanged (CEID 3), 2 variable(s)</c>.</returns>
    public override string ToString()
        => Name.Length == 0
            ? $"CEID {Id} is not one this machine has"
            : $"{Name} (CEID {Id}), {VariableIds.Count} variable(s)";
}

/// <summary>What one report carries - S2F54.</summary>
/// <remarks>
/// The far end's <see cref="GemReport"/>. The values of an event report come in this order and
/// without their identifiers, so this is what they are read by.
/// </remarks>
public sealed class GemReportDefinition
{
    /// <summary>Initialises a definition.</summary>
    /// <param name="id">RPTID.</param>
    /// <param name="variableIds">The VIDs, in report order.</param>
    /// <exception cref="ArgumentNullException"><paramref name="variableIds"/> is <see langword="null"/>.</exception>
    public GemReportDefinition(ulong id, IReadOnlyList<ulong> variableIds)
    {
        ArgumentNullException.ThrowIfNull(variableIds);

        Id = id;
        VariableIds = variableIds;
    }

    /// <summary>Gets the RPTID.</summary>
    public ulong Id { get; }

    /// <summary>Gets the variables, in report order.</summary>
    public IReadOnlyList<ulong> VariableIds { get; }

    /// <summary>Gets a value indicating whether the machine has this report.</summary>
    /// <remarks>Defining a report with no variables is how S2F33 deletes one, so none has none.</remarks>
    public bool Exists => VariableIds.Count > 0;

    /// <summary>Returns the identifier and the variables.</summary>
    /// <returns>For example <c>RPTID 5000: 2, 10</c>.</returns>
    public override string ToString() => Exists
        ? $"RPTID {Id}: {string.Join(", ", VariableIds)}"
        : $"RPTID {Id} is not defined";
}

/// <summary>Which reports go with one event - S2F56.</summary>
/// <remarks>
/// What a host linked with S2F35. <see cref="GemEventDescription"/> is the other list an event has,
/// the variables the machine says it is about.
/// </remarks>
public sealed class GemEventLinks
{
    /// <summary>Initialises an entry.</summary>
    /// <param name="id">CEID.</param>
    /// <param name="name">CENAME.</param>
    /// <param name="reportIds">The RPTIDs, in the order they are sent.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> or <paramref name="reportIds"/> is <see langword="null"/>.</exception>
    public GemEventLinks(ulong id, string name, IReadOnlyList<ulong> reportIds)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(reportIds);

        Id = id;
        Name = name;
        ReportIds = reportIds;
    }

    /// <summary>Gets the CEID.</summary>
    public ulong Id { get; }

    /// <summary>Gets the name, or an empty string when the machine has no such event.</summary>
    public string Name { get; }

    /// <summary>Gets the linked reports, in the order they are sent.</summary>
    public IReadOnlyList<ulong> ReportIds { get; }

    /// <summary>Gets a value indicating whether the machine has this event.</summary>
    /// <remarks>
    /// By the name or by a link: a machine that does not name its events still has the ones it
    /// reports.
    /// </remarks>
    public bool Exists => Name.Length > 0 || ReportIds.Count > 0;

    /// <summary>Returns the name, the identifier and the reports.</summary>
    /// <returns>For example <c>ProcessStart (CEID 1000): 5000</c>.</returns>
    public override string ToString() => Exists
        ? $"{Name} (CEID {Id}): {(ReportIds.Count == 0 ? "no reports" : string.Join(", ", ReportIds))}"
        : $"CEID {Id} is not one this machine has";
}

/// <summary>One entry of a status variable namelist - S1F12.</summary>
public sealed class GemVariableDescription
{
    /// <summary>Initialises a description.</summary>
    /// <param name="id">SVID.</param>
    /// <param name="name">SVNAME.</param>
    /// <param name="units">UNITS.</param>
    public GemVariableDescription(ulong id, string name, string units)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(units);

        Id = id;
        Name = name;
        Units = units;
    }

    /// <summary>Gets the identifier.</summary>
    public ulong Id { get; }

    /// <summary>Gets the name, or an empty string when the equipment does not have this one.</summary>
    public string Name { get; }

    /// <summary>Gets the units, which are an empty string for a variable that has none.</summary>
    public string Units { get; }

    /// <summary>Gets a value indicating whether the equipment knows this identifier.</summary>
    /// <remarks>
    /// E5 answers an unknown SVID with its name and units both zero-length rather than by leaving
    /// it out, which keeps the reply aligned with the request. So an empty name is the equipment
    /// saying "not mine", and it is worth a property rather than a comparison at every call site.
    /// </remarks>
    public bool Exists => Name.Length > 0;

    /// <summary>Returns the identifier, name and units.</summary>
    /// <returns>For example <c>2 Pressure (mbar)</c>.</returns>
    public override string ToString() => Units.Length == 0
        ? $"{Id} {Name}"
        : $"{Id} {Name} ({Units})";
}

/// <summary>One entry of an equipment constant namelist - S2F30.</summary>
/// <remarks>
/// The bounds are <strong>encoded items</strong> rather than values, for the same reason
/// <see cref="GemSpooledMessage.Body"/> is: an ECMIN may be any format E5 allows, the reply it
/// arrived in is disposed as soon as the call returns, and bytes can be kept where a live item
/// tree cannot. Decode one with <c>SecsItem.Decode</c> when you need it.
/// </remarks>
public sealed class GemConstantDescription
{
    /// <summary>Initialises a description.</summary>
    /// <param name="id">ECID.</param>
    /// <param name="name">ECNAME.</param>
    /// <param name="units">UNITS.</param>
    /// <param name="minimum">ECMIN, encoded, or empty when the equipment documents none.</param>
    /// <param name="maximum">ECMAX, encoded, or empty.</param>
    /// <param name="default">ECDEF, encoded, or empty.</param>
    public GemConstantDescription(
        ulong id,
        string name,
        string units,
        ReadOnlyMemory<byte> minimum,
        ReadOnlyMemory<byte> maximum,
        ReadOnlyMemory<byte> @default)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(units);

        Id = id;
        Name = name;
        Units = units;
        Minimum = minimum;
        Maximum = maximum;
        Default = @default;
    }

    /// <summary>Gets the identifier.</summary>
    public ulong Id { get; }

    /// <summary>Gets the name, or an empty string when the equipment does not have this one.</summary>
    public string Name { get; }

    /// <summary>Gets the units, which are an empty string for a constant that has none.</summary>
    public string Units { get; }

    /// <summary>Gets ECMIN as an encoded item, or empty when the equipment documents no minimum.</summary>
    public ReadOnlyMemory<byte> Minimum { get; }

    /// <summary>Gets ECMAX as an encoded item, or empty when the equipment documents no maximum.</summary>
    public ReadOnlyMemory<byte> Maximum { get; }

    /// <summary>Gets ECDEF as an encoded item, or empty when the equipment documents no default.</summary>
    public ReadOnlyMemory<byte> Default { get; }

    /// <summary>Gets a value indicating whether the equipment knows this identifier.</summary>
    public bool Exists => Name.Length > 0;

    /// <summary>Returns the identifier, name and units.</summary>
    /// <returns>For example <c>100 ReadOnlyLimit</c>.</returns>
    public override string ToString() => Units.Length == 0
        ? $"{Id} {Name}"
        : $"{Id} {Name} ({Units})";
}

/// <summary>One alarm, as S5F1, S5F6 or S5F8 reports it.</summary>
public sealed class GemAlarmReport
{
    /// <summary>Initialises a report.</summary>
    /// <param name="code">ALCD.</param>
    /// <param name="id">ALID.</param>
    /// <param name="text">ALTX.</param>
    public GemAlarmReport(byte code, ulong id, string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        Code = code;
        Id = id;
        Text = text;
    }

    /// <summary>Gets ALCD, whose top bit is the alarm's state and whose low bits are its category.</summary>
    public byte Code { get; }

    /// <summary>Gets the identifier.</summary>
    public ulong Id { get; }

    /// <summary>Gets the text.</summary>
    public string Text { get; }

    /// <summary>Gets a value indicating whether the alarm is in alarm, rather than cleared.</summary>
    /// <remarks>ALCD bit 7. The same message carries both the set and the clear, which is why this is a bit and not a function.</remarks>
    public bool IsSet => (Code & 0x80) != 0;

    /// <summary>Returns the state, the identifier and the text.</summary>
    /// <returns>For example <c>SET 9000 Chamber pressure out of range</c>.</returns>
    public override string ToString() => $"{(IsSet ? "SET" : "CLEARED")} {Id} {Text}";
}

/// <summary>One report inside an event report the equipment sent.</summary>
/// <remarks>
/// <strong><see cref="Values"/> is alive only while the handler runs</strong>, or for as long as the
/// reply given to <see cref="GemHost.ReadEventReport"/> is held. They are views into the message that
/// arrived, and that message is disposed as soon as the event returns. Read what you need, or copy it:
/// a reference kept past that is a reference into a pooled buffer that belongs to another message.
/// </remarks>
public sealed class GemReceivedReport
{
    internal GemReceivedReport(ulong id, IReadOnlyList<SecsItem> values, IReadOnlyList<ulong>? variableIds)
    {
        Id = id;
        Values = values;
        VariableIds = variableIds;
    }

    /// <summary>Gets RPTID.</summary>
    public ulong Id { get; }

    /// <summary>Gets the values, in the order the report defines them. Valid only inside the handler.</summary>
    public IReadOnlyList<SecsItem> Values { get; }

    /// <summary>
    /// Gets which variable each value is of, or <see langword="null"/> when the message did not say:
    /// S6F13 and S6F18 do, and S6F11 and S6F16 do not.
    /// </summary>
    public IReadOnlyList<ulong>? VariableIds { get; }

    /// <summary>Returns the identifier and how many values it carries.</summary>
    /// <returns>For example <c>6000 (2 values)</c>.</returns>
    public override string ToString() => $"{Id} ({Values.Count} values)";
}

/// <summary>What a host asked an event for - S6F16 or S6F18.</summary>
/// <remarks>
/// The values are views into the reply, which the caller owns. <see cref="GemHost.ReadEventReport"/>
/// reads it.
/// </remarks>
public sealed class GemReceivedEventReport
{
    internal GemReceivedEventReport(uint dataId, ulong eventId, IReadOnlyList<GemReceivedReport> reports)
    {
        DataId = dataId;
        EventId = eventId;
        Reports = reports;
    }

    /// <summary>Gets DATAID.</summary>
    public uint DataId { get; }

    /// <summary>Gets CEID.</summary>
    public ulong EventId { get; }

    /// <summary>Gets the reports linked to the event, in the order they are sent.</summary>
    public IReadOnlyList<GemReceivedReport> Reports { get; }

    /// <summary>Returns the event and how many reports there are.</summary>
    /// <returns>For example <c>CEID 1000: 2 report(s)</c>.</returns>
    public override string ToString() => $"CEID {EventId}: {Reports.Count} report(s)";
}

/// <summary>One value out of S6F22, with its VID.</summary>
/// <remarks>
/// <para>
/// S6F20 answers a report with its values and nothing else, so a host has to know how the report was
/// defined. S6F22 says which variable each value is of.
/// </para>
/// <para>
/// <strong><see cref="Value"/> is a view into the reply</strong>, and the caller owns that reply:
/// the item is valid for as long as the message is held and not one moment longer.
/// </para>
/// </remarks>
public sealed class GemAnnotatedValue
{
    internal GemAnnotatedValue(ulong variableId, SecsItem value)
    {
        VariableId = variableId;
        Value = value;
    }

    /// <summary>Gets VID.</summary>
    public ulong VariableId { get; }

    /// <summary>Gets V, as it arrived.</summary>
    public SecsItem Value { get; }

    /// <summary>Returns the identifier and the value.</summary>
    /// <returns>For example <c>2 = 1013.25</c>.</returns>
    public override string ToString() => $"{VariableId} = {Value}";
}

/// <summary>An event report the equipment sent - S6F11 or S6F13.</summary>
public sealed class GemEventReportEventArgs : EventArgs
{
    internal GemEventReportEventArgs(
        uint dataId,
        ulong eventId,
        IReadOnlyList<GemReceivedReport> reports,
        byte function)
    {
        DataId = dataId;
        EventId = eventId;
        Reports = reports;
        Function = function;
    }

    /// <summary>Gets DATAID.</summary>
    public uint DataId { get; }

    /// <summary>Gets CEID.</summary>
    public ulong EventId { get; }

    /// <summary>Gets which primary carried this - 11 or 13.</summary>
    /// <remarks>
    /// 13 says which variable each value is of, in <see cref="GemReceivedReport.VariableIds"/>. An
    /// event reported with S6F3 is <see cref="GemHost.DiscreteDataReceived"/>.
    /// </remarks>
    public byte Function { get; }

    /// <summary>Gets the reports the event carries. Valid only inside the handler.</summary>
    public IReadOnlyList<GemReceivedReport> Reports { get; }

    /// <summary>Gets or sets the ACKC6 to answer with.</summary>
    /// <remarks>
    /// Accepted unless a handler says otherwise. E30 lets a host refuse a report, and a host that
    /// could not store what it was sent should say so rather than acknowledge it - which is the one
    /// decision about an inbound report that cannot be made for you.
    /// </remarks>
    public GemReportAcknowledgement Acknowledgement { get; set; } = GemReportAcknowledgement.Accepted;
}

/// <summary>An alarm the equipment sent - S5F1.</summary>
public sealed class GemHostAlarmEventArgs : EventArgs
{
    internal GemHostAlarmEventArgs(GemAlarmReport alarm) => Alarm = alarm;

    /// <summary>Gets the alarm.</summary>
    public GemAlarmReport Alarm { get; }

    /// <summary>Gets or sets the ACKC5 to answer with, when the equipment asked for a reply.</summary>
    public GemAlarmAcknowledgement Acknowledgement { get; set; } = GemAlarmAcknowledgement.Accepted;
}

/// <summary>What was wrong with one parameter of a host command - S2F42's <c>CPNAME</c> and <c>CPACK</c>.</summary>
/// <param name="Name">
/// Which parameter. Text as it arrived, trimmed; a number's digits, because the equipment echoes a
/// <c>CPNAME</c> that was not text as the item it arrived as; empty when the entry named nothing
/// this end could read.
/// </param>
/// <param name="Acknowledgement">What was wrong with it.</param>
public readonly record struct GemCommandParameterFault(string Name, GemCommandParameterAcknowledgement Acknowledgement);

/// <summary>What a machine answers a host command with - S2F42, whole.</summary>
/// <remarks>
/// <para>
/// <strong>S2F42 is a code and a list, and <see cref="GemHost.SendCommandAsync"/> returns the code
/// alone.</strong> The list names each parameter the equipment refused, with its <c>CPACK</c>, and
/// since the chapter that stopped <see cref="GemEquipment"/> running a command with fewer parameters
/// than the host sent, it is filled whenever a list could not be read. A host told
/// <see cref="GemHostCommandAcknowledgement.InvalidParameter"/> learns which parameter here and
/// nowhere else.
/// </para>
/// <para>
/// <strong>Every entry the machine sent is here, in its order.</strong> An entry whose
/// <c>CPACK</c> is outside the table, or missing, reads as
/// <see cref="GemCommandParameterAcknowledgement.Other"/> rather than being dropped - a list of
/// faults one short is a parameter the host goes on believing was fine.
/// </para>
/// </remarks>
public sealed class GemHostCommandResult
{
    /// <summary>Gets <c>HCACK</c>.</summary>
    public required GemHostCommandAcknowledgement Acknowledgement { get; init; }

    /// <summary>Gets the parameters the machine refused, if any.</summary>
    /// <remarks>
    /// E5 does not require the list even for
    /// <see cref="GemHostCommandAcknowledgement.InvalidParameter"/>, so an empty one says the
    /// machine named none, not that every parameter was fine.
    /// </remarks>
    public IReadOnlyList<GemCommandParameterFault> Faults { get; init; } = [];

    /// <summary>Gets whether the command was taken.</summary>
    /// <remarks>
    /// <strong>Two codes are successes.</strong> <see cref="GemHostCommandAcknowledgement.Accepted"/>
    /// means done and <see cref="GemHostCommandAcknowledgement.CompletionLater"/> means accepted and
    /// not yet finished.
    /// </remarks>
    public bool IsAccepted => Acknowledgement is GemHostCommandAcknowledgement.Accepted
        or GemHostCommandAcknowledgement.CompletionLater;

    /// <summary>Returns the code, and how many parameters were refused.</summary>
    /// <returns>For example <c>InvalidParameter, 2 bad parameter(s)</c>.</returns>
    public override string ToString()
        => Faults.Count == 0 ? $"{Acknowledgement}" : $"{Acknowledgement}, {Faults.Count} bad parameter(s)";
}

/// <summary>A terminal that cannot show a message of several blocks - S10F7.</summary>
/// <remarks>No acknowledgement to set, because the row has no reply.</remarks>
public sealed class GemMultiBlockNotAllowedEventArgs : EventArgs
{
    internal GemMultiBlockNotAllowedEventArgs(byte terminalId) => TerminalId = terminalId;

    /// <summary>Gets TID - which terminal.</summary>
    public byte TerminalId { get; }

    /// <summary>Returns which terminal.</summary>
    /// <returns>For example <c>terminal 2 cannot show several blocks</c>.</returns>
    public override string ToString() => $"terminal {TerminalId} cannot show several blocks";
}

/// <summary>The equipment asking permission to send something too large for one block - S6F5.</summary>
/// <remarks>
/// <para>
/// <strong>The only multi-block inquire in the reference's documented half.</strong> Stream 2 and
/// stream 4 each have one too, S2F39 and S4F25, and both are rows the reference illustrates rather
/// than defines - and both answer with <c>GRANT</c> where this one answers with <c>GRANT6</c>. So
/// this pair is where <c>DATALENGTH</c> gets read for the first time in this repository, with the
/// other two rows unimplemented and nothing to check the reading against.
/// </para>
/// <para>
/// <strong><see cref="Length"/> has no units.</strong> The reference types <c>DATALENGTH</c> as a
/// <c>U4</c> and records nothing about what it counts, so this layer passes the number through and
/// does not name it bytes. A host using it to decide whether it has room is relying on an agreement
/// with that machine, not on the standard.
/// </para>
/// </remarks>
public sealed class GemMultiBlockInquiryEventArgs : EventArgs
{
    internal GemMultiBlockInquiryEventArgs(uint dataId, uint length)
    {
        DataId = dataId;
        Length = length;
    }

    /// <summary>Gets DATAID.</summary>
    public uint DataId { get; }

    /// <summary>Gets DATALENGTH, in whatever the host and the machine have agreed it counts.</summary>
    public uint Length { get; }

    /// <summary>Gets or sets the GRANT6 to answer with.</summary>
    /// <remarks>
    /// Granted unless a handler says otherwise, because a handshake that exists so a host can
    /// refuse should not refuse by default. Setting <see cref="GemMultiBlockGrant.Other"/> puts a
    /// code on the wire that E5 reserves - legal, as equipment-specific, and not stopped here,
    /// since a host and a machine that have agreed what it means know more about their pair than
    /// this layer does.
    /// </remarks>
    public GemMultiBlockGrant Grant { get; set; } = GemMultiBlockGrant.Ok;
}

/// <summary>A machine that asks to be on-line - S1F1.</summary>
/// <remarks>
/// S1F1 is only "are you there". From a machine that is off-line it says that the operator has actuated
/// the on-line switch, and the host's answer decides. A machine that is on-line may send it to find out
/// whether the link works, and a host that allows what it already has changes nothing.
/// </remarks>
public sealed class GemOnlineRequestEventArgs : EventArgs
{
    internal GemOnlineRequestEventArgs()
    {
    }

    /// <summary>Gets or sets a value indicating whether the machine may go on-line.</summary>
    /// <remarks>
    /// <see langword="true"/> unless a handler says otherwise, which answers S1F2.
    /// <see langword="false"/> answers S1F0. The machine is then off-line until its operator asks again
    /// or this host sends <see cref="GemHost.RequestOnlineAsync"/>, and which of the two is the
    /// machine's configuration.
    /// </remarks>
    public bool IsAllowed { get; set; } = true;
}

/// <summary>A group of trace samples the equipment sent - S6F1.</summary>
/// <remarks>
/// <para>
/// <strong><see cref="Samples"/> is alive only while the handler runs</strong>, like an event
/// report's values: each entry is a view into the message that arrived, and that message is
/// disposed as soon as the event returns. So is <see cref="Values"/>.
/// </para>
/// <para>
/// <strong>S6F1 does not say where one sample ends.</strong> It carries one list of values, every
/// variable of the first sample and then every variable of the next, so dividing it takes the
/// number of variables S2F23 named. A <see cref="GemHost"/> knows that for a trace it started
/// itself. For any other - one an earlier run of the host started, whose groups were spooled -
/// <see cref="Samples"/> is <see langword="null"/> and <see cref="Values"/> has all of it.
/// </para>
/// <para>
/// <see cref="SampleNumber"/> and <see cref="SampledAt"/> describe the <em>last</em> sample in the
/// group, which is what lets a host put a group that arrived late back in order.
/// </para>
/// </remarks>
public sealed class GemTraceDataEventArgs : EventArgs
{
    internal GemTraceDataEventArgs(
        uint traceId,
        uint sampleNumber,
        DateTimeOffset? sampledAt,
        SecsItem[] values,
        int? variables)
    {
        TraceId = traceId;
        SampleNumber = sampleNumber;
        SampledAt = sampledAt;
        Values = values;

        if (variables is { } width)
        {
            var samples = new IReadOnlyList<SecsItem>[values.Length / width];

            for (var i = 0; i < samples.Length; i++)
            {
                samples[i] = new ArraySegment<SecsItem>(values, i * width, width);
            }

            Samples = samples;
        }
    }

    /// <summary>Gets TRID, the trace this group belongs to.</summary>
    public uint TraceId { get; }

    /// <summary>Gets SMPLN, the number of the last sample in this group.</summary>
    public uint SampleNumber { get; }

    /// <summary>Gets STIME, when the last sample was taken, or <see langword="null"/> when it was not a time.</summary>
    public DateTimeOffset? SampledAt { get; }

    /// <summary>Gets every value in the group as it arrived, sample after sample. Valid only inside the handler.</summary>
    public IReadOnlyList<SecsItem> Values { get; }

    /// <summary>
    /// Gets the samples, each the values in the order the trace asked for them, or
    /// <see langword="null"/> when this host does not know how many variables the trace has. Valid
    /// only inside the handler.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<SecsItem>>? Samples { get; }

    /// <summary>Gets or sets the ACKC6 to answer with.</summary>
    public GemReportAcknowledgement Acknowledgement { get; set; } = GemReportAcknowledgement.Accepted;

    /// <summary>Returns the trace, the sample number and how many samples, or values, arrived.</summary>
    /// <returns>For example <c>trace 1 up to sample 20: 10 sample(s)</c>.</returns>
    public override string ToString()
        => Samples is { } samples
            ? $"trace {TraceId} up to sample {SampleNumber}: {samples.Count} sample(s)"
            : $"trace {TraceId} up to sample {SampleNumber}: {Values.Count} value(s)";
}

/// <summary>Something an operator at the machine sent the host - S10F1.</summary>
/// <remarks>
/// The one inbound message with a person waiting on the other end of it. A handler that cannot
/// deal with the text now should say so through <see cref="Acknowledgement"/>: accepting it and
/// dropping it leaves somebody at a machine believing a host read what they typed.
/// </remarks>
public sealed class GemTerminalRequestEventArgs : EventArgs
{
    internal GemTerminalRequestEventArgs(byte terminalId, string text)
    {
        TerminalId = terminalId;
        Text = text;
    }

    /// <summary>Gets the terminal it came from.</summary>
    public byte TerminalId { get; }

    /// <summary>Gets the text, as the operator wrote it.</summary>
    /// <remarks>
    /// Not trimmed: TEXT is a variable-length field, so its spaces are somebody's and not padding.
    /// S10F1 carries one block; a machine that sent a list of them has them here in order, one to a
    /// line.
    /// </remarks>
    public string Text { get; }

    /// <summary>Gets or sets the ACKC10 to answer with.</summary>
    public GemTerminalAcknowledgement Acknowledgement { get; set; } = GemTerminalAcknowledgement.Accepted;

    /// <summary>Returns where it came from and what it said.</summary>
    /// <returns>For example <c>terminal 0: cassette jammed in load port 2</c>.</returns>
    public override string ToString() => $"terminal {TerminalId}: {Text}";
}

/// <summary>An error report the equipment sent - stream 9.</summary>
/// <remarks>
/// A stream 9 message is the other end saying it could not make sense of something, and it never
/// expects a reply. Hearing them is most of the value: an S9F5 means a host asked for a function
/// the machine does not implement, and an S9F9 means a reply this host sent arrived too late.
/// </remarks>
public sealed class GemHostErrorEventArgs : EventArgs
{
    internal GemHostErrorEventArgs(byte function, ReadOnlyMemory<byte> offendingHeader, string description)
    {
        Function = function;
        OffendingHeader = offendingHeader;
        Description = description;
    }

    /// <summary>Gets the stream 9 function: 1, 3, 5, 7, 9, 11 or 13.</summary>
    public byte Function { get; }

    /// <summary>Gets the ten-byte header of the message being complained about, or empty for S9F13.</summary>
    /// <remarks>Copied out of the report, so it outlives the handler.</remarks>
    public ReadOnlyMemory<byte> OffendingHeader { get; }

    /// <summary>Gets S9F13's MEXP and EDID as text, or an empty string for every other function.</summary>
    public string Description { get; }

    /// <summary>Returns the designator and whatever detail the report carried.</summary>
    /// <returns>For example <c>S9F5 (header 00 07 81 03 00 00 40 01 00 00)</c>.</returns>
    public override string ToString() => Description.Length > 0
        ? $"S9F{Function} ({Description})"
        : $"S9F{Function} (header {Convert.ToHexString(OffendingHeader.Span)})";
}

/// <summary>What a machine's input port is doing, <c>TSIP</c> in S1F10.</summary>
/// <remarks>
/// One source of the four in <c>Barbatos.SecsGem.Catalog</c> prints these values, so check them with
/// the standard. A byte that is no member is handed over as it arrived.
/// </remarks>
public enum GemInputPortStatus : byte
{
    /// <summary>Nothing is happening at the port.</summary>
    Idle = 1,

    /// <summary>The port is getting ready for material.</summary>
    Preparing = 2,

    /// <summary>The track is on.</summary>
    TrackOn = 3,

    /// <summary>Material is stuck in the receiver.</summary>
    StuckInReceiver = 4,
}

/// <summary>What a machine's output port is doing, <c>TSOP</c> in S1F10.</summary>
/// <remarks>
/// Not <see cref="GemInputPortStatus"/>: 4 is the other end of the transfer, and only an output port
/// has 5. One source of the four prints these values, so check them with the standard. A byte that is no
/// member is handed over as it arrived.
/// </remarks>
public enum GemOutputPortStatus : byte
{
    /// <summary>Nothing is happening at the port.</summary>
    Idle = 1,

    /// <summary>The port is getting material ready.</summary>
    Preparing = 2,

    /// <summary>The track is on.</summary>
    TrackOn = 3,

    /// <summary>Material is stuck in the sender.</summary>
    StuckInSender = 4,

    /// <summary>The transfer is complete.</summary>
    Complete = 5,
}

/// <summary>
/// What S1F10 reports: the transfer status of the machine's input port and of its output port.
/// </summary>
/// <remarks>
/// One byte each. A machine without a port has no status for it, which is <see langword="null"/> and
/// not <c>Idle</c>: nothing can be sent to a port that is not there.
/// </remarks>
/// <param name="InputPort"><c>TSIP</c>, or <see langword="null"/> when the machine gives none.</param>
/// <param name="OutputPort"><c>TSOP</c>, or <see langword="null"/> when the machine gives none.</param>
public readonly record struct GemMaterialTransferStatus(GemInputPortStatus? InputPort, GemOutputPortStatus? OutputPort)
{
    /// <summary>Gets whether the machine has no material port at all.</summary>
    /// <remarks>What the default answers, as an empty list.</remarks>
    public bool IsEmpty => InputPort is null && OutputPort is null;

    /// <summary>Gets a short description, for logs.</summary>
    /// <returns>The two items with their names, and <c>-</c> for one that was not given.</returns>
    public override string ToString() => $"TSIP={InputPort?.ToString() ?? "-"} TSOP={OutputPort?.ToString() ?? "-"}";
}

/// <summary>The host's communication state changed.</summary>
public sealed class GemHostCommunicationStateChangedEventArgs : EventArgs
{
    internal GemHostCommunicationStateChangedEventArgs(bool isCommunicating, string? reason)
    {
        IsCommunicating = isCommunicating;
        Reason = reason;
    }

    /// <summary>Gets a value indicating whether application messages may flow.</summary>
    public bool IsCommunicating { get; }

    /// <summary>Gets what changed it, for a log.</summary>
    public string? Reason { get; }

    /// <summary>Returns the state and the reason.</summary>
    /// <returns>For example <c>Communicating (S1F13 from the equipment)</c>.</returns>
    public override string ToString()
        => $"{(IsCommunicating ? "Communicating" : "NotCommunicating")} ({Reason})";
}
