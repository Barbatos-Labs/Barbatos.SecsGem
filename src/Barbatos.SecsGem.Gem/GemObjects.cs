// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Gem;

/// <summary>
/// One variable the equipment publishes: a status variable or an event-associated data value.
/// </summary>
/// <remarks>
/// <para>
/// The value is a delegate rather than a field, because a status variable is a question about the
/// machine right now. Caching it in the model would mean reporting the chamber pressure from
/// whenever the model was last updated, which is the kind of bug that reads as a sensor fault.
/// </para>
/// <para>
/// <see cref="Read"/> returns a freshly built item and the <em>caller</em> owns it. The equipment
/// puts it into a reply and disposes the reply, so a <see cref="Read"/> that hands back a
/// long-lived item it also keeps will have that item disposed underneath it.
/// </para>
/// </remarks>
public sealed class GemVariable
{
    /// <summary>Gets the SVID or DVID.</summary>
    public required uint Id { get; init; }

    /// <summary>Gets the name, as a host-facing namelist would report it.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the units, in E5 unit notation. Empty when the value is dimensionless.</summary>
    public string Units { get; init; } = string.Empty;

    /// <summary>Gets whether this is a status variable or a data value.</summary>
    public GemVariableKind Kind { get; init; } = GemVariableKind.Status;

    /// <summary>Gets the delegate that reads the current value.</summary>
    /// <remarks>Must return a new item each call. The caller disposes it.</remarks>
    public required Func<SecsItem> Read { get; init; }

    /// <summary>Gets the collection event raised when this variable goes through one of its limits.</summary>
    /// <remarks>
    /// <para>
    /// E30 makes the limits host-configurable through S2F45 and leaves the collection event to the
    /// equipment, because S2F45 carries no CEID: the host says where the threshold is, and the
    /// machine documents what it calls the crossing. So the limit comes from the host and this comes
    /// from the model.
    /// </para>
    /// <para>
    /// <see langword="null"/> means the variable has no limits capability, and S2F45 is answered
    /// <see cref="GemLimitVariableAcknowledgement.NoLimitsCapability"/> for it. Taking the limit and
    /// never reporting a crossing would leave a host believing something is being watched.
    /// </para>
    /// </remarks>
    public uint? LimitEventId { get; init; }

    /// <summary>Gets LIMITMIN, the least a limit's boundary may be, or <see langword="null"/> to document none.</summary>
    /// <remarks>Usually the least the variable itself can be. S2F48 reports it and S2F45 is held to it.</remarks>
    public double? LimitMinimum { get; init; }

    /// <summary>Gets LIMITMAX, the most a limit's boundary may be, or <see langword="null"/> to document none.</summary>
    public double? LimitMaximum { get; init; }

    /// <summary>Gets whether a host can put limits on this variable: a status variable with an event to report them by.</summary>
    public bool SupportsLimits => Kind == GemVariableKind.Status && LimitEventId is not null;
}

/// <summary>
/// One equipment constant: a setting the host may read, and sometimes write.
/// </summary>
/// <remarks>
/// A constant with no <see cref="Write"/> is read-only, and an attempt to set it is answered with
/// <see cref="GemEquipmentConstantAcknowledgement.OutOfRange"/> rather than being accepted and
/// quietly dropped. Range checking belongs inside <see cref="Write"/>: only the equipment knows
/// whether a value is reachable, and a model that held a minimum and a maximum would be describing
/// a machine it cannot see.
/// </remarks>
public sealed class GemEquipmentConstant
{
    /// <summary>Gets the ECID.</summary>
    public required uint Id { get; init; }

    /// <summary>Gets the name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the units, in E5 unit notation. Empty when the value is dimensionless.</summary>
    public string Units { get; init; } = string.Empty;

    /// <summary>Gets the delegate that reads the current value.</summary>
    /// <remarks>Must return a new item each call. The caller disposes it.</remarks>
    public required Func<SecsItem> Read { get; init; }

    /// <summary>Gets the delegate that applies a new value, or <see langword="null"/> when read-only.</summary>
    /// <remarks>
    /// Returns <see langword="false"/> to reject the value as out of range. The item passed in
    /// belongs to the incoming message: read it, do not keep it, and do not dispose it.
    /// </remarks>
    public Func<SecsItem, bool>? Write { get; init; }

    /// <summary>Gets the smallest value the host may set, for S2F30. Optional.</summary>
    /// <remarks>
    /// <para>
    /// These three exist for the namelist reply and nothing else. <see cref="Write"/> remains the
    /// authority on whether a value is acceptable, because a range is not always a pair of bounds -
    /// a setpoint may be limited by what the chamber is doing right now, which no static minimum
    /// can express.
    /// </para>
    /// <para>
    /// Left <see langword="null"/>, S2F30 reports a zero-length item in its place, which E5 allows
    /// and which says "no documented bound" rather than inventing one.
    /// </para>
    /// </remarks>
    public Func<SecsItem>? Minimum { get; init; }

    /// <summary>Gets the largest value the host may set, for S2F30. Optional.</summary>
    public Func<SecsItem>? Maximum { get; init; }

    /// <summary>Gets the factory default, for S2F30. Optional.</summary>
    public Func<SecsItem>? Default { get; init; }

    /// <summary>Gets a value indicating whether the host may set this constant.</summary>
    public bool IsWritable => Write is not null;
}

/// <summary>One collection event the equipment can report.</summary>
/// <remarks>
/// A definition, not a state. Whether an event is enabled and which reports it is linked to are
/// both set by the host at run time, through S2F37 and S2F35, and live in
/// <see cref="GemEquipmentModel"/> rather than here.
/// </remarks>
public sealed class GemCollectionEvent
{
    /// <summary>Gets the CEID.</summary>
    public required uint Id { get; init; }

    /// <summary>Gets the name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets a value indicating whether the event is enabled before the host says otherwise.</summary>
    /// <remarks>
    /// E30 leaves the initial state to the implementation. Enabled is the friendlier default for
    /// equipment that may be watched before it is configured.
    /// </remarks>
    public bool EnabledByDefault { get; init; } = true;

    /// <summary>Gets the variables this event is about, in order - the <c>VID</c> list of S1F24.</summary>
    /// <remarks>
    /// <para>
    /// <strong>Not the same thing as a report.</strong> A report is what a <em>host</em> asked to be
    /// sent with an event, through S2F33 and S2F35, and it can be redefined at any time. This is
    /// what the <em>equipment</em> says the event is about, and it does not change: S1F24 is a
    /// namelist, in the same family as S1F12 and S2F30, and a namelist describes the machine rather
    /// than the conversation.
    /// </para>
    /// <para>
    /// Empty by default, which answers S1F24 with the event's name and no variables - the honest
    /// answer for equipment that has not said which variables an event is about, and not a refusal:
    /// an event with no associated variables is a legitimate thing for a machine to have.
    /// </para>
    /// </remarks>
    public IReadOnlyList<uint> VariableIds { get; init; } = [];
}

/// <summary>One report: an identifier and the variables it carries, in order.</summary>
/// <remarks>
/// A report defined here is a <em>default</em>. S2F33 lets the host replace the whole set, which is
/// the normal way a host configures equipment it did not write - so anything defined here should be
/// treated as a starting point rather than a guarantee.
/// </remarks>
public sealed class GemReport
{
    /// <summary>Gets the RPTID.</summary>
    public required uint Id { get; init; }

    /// <summary>Gets the variable identifiers this report carries, in report order.</summary>
    public required IReadOnlyList<uint> VariableIds { get; init; }
}

/// <summary>One predefined status form the equipment offers - what an <c>SFCD</c> selects.</summary>
/// <remarks>
/// <para>
/// S1F5 and S1F7 ask for status "in form <em>n</em>", and <c>SFCD</c> is that <em>n</em>: a
/// <c>B[1]</c> with <strong>no table of values</strong> in the reference, which is the whole of
/// why this is a model concept rather than a code this library interprets. Which form a code
/// selects is the machine's to document, exactly as <c>HOCMDNAME</c>'s commands are in
/// <c>Barbatos.SecsGem.Material</c> - so the equipment declares its forms and the library carries
/// the byte.
/// </para>
/// <para>
/// <strong>Not a report.</strong> A <see cref="GemReport"/> is the host's: it is defined with
/// S2F33, replaced at will, and reset on a re-establish. A form is the machine's own and never
/// changes, which is why these live beside the variables rather than in the state a host can
/// edit - and why a host cannot define one.
/// </para>
/// </remarks>
public sealed class GemStatusForm
{
    /// <summary>Gets the SFCD that selects this form.</summary>
    public required byte Code { get; init; }

    /// <summary>Gets the status variables it reports, in form order.</summary>
    public required IReadOnlyList<uint> VariableIds { get; init; }
}

/// <summary>One alarm the equipment can raise.</summary>
public sealed class GemAlarm
{
    /// <summary>Gets the ALID.</summary>
    public required ulong Id { get; init; }

    /// <summary>Gets the alarm text, as S5F1 ALTX carries it.</summary>
    /// <remarks>E30 caps ALTX at 120 characters; longer text is truncated on the wire.</remarks>
    public required string Text { get; init; }

    /// <summary>Gets the collection event raised when the alarm is set, or zero for none.</summary>
    public uint SetEventId { get; init; }

    /// <summary>Gets the collection event raised when the alarm is cleared, or zero for none.</summary>
    public uint ClearEventId { get; init; }

    /// <summary>Gets a value indicating whether the alarm reports before the host says otherwise.</summary>
    public bool EnabledByDefault { get; init; } = true;
}

/// <summary>What a remote command handler is given.</summary>
/// <remarks>
/// The parameter items belong to the incoming S2F41 and are disposed with it. Read them inside the
/// handler; do not keep one past the call, and do not dispose one.
/// </remarks>
public sealed class GemRemoteCommandContext
{
    /// <summary>Initialises the context.</summary>
    /// <param name="command">The RCMD.</param>
    /// <param name="parameters">The CPNAME and CPVAL pairs, keyed by name.</param>
    public GemRemoteCommandContext(string command, IReadOnlyDictionary<string, SecsItem> parameters)
    {
        Command = command ?? throw new ArgumentNullException(nameof(command));
        Parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
    }

    /// <summary>Gets the command name, as S2F41 RCMD carries it.</summary>
    public string Command { get; }

    /// <summary>Gets the parameters, keyed by CPNAME. Ordinal comparison, as the wire is bytes.</summary>
    /// <remarks>
    /// Every pair the host sent, one value per name. A command whose list holds a pair the equipment
    /// cannot read - no value, more than one, a name that is not text - or names one parameter twice
    /// is refused before any handler runs: HCACK 3 at S2F41, naming each refused <c>CPNAME</c> with
    /// its <c>CPACK</c>, and <c>CannotPerformNow</c> at S7F41, whose <c>CMDA</c> has no parameter
    /// code. Keeping either of two values for one name would be choosing for the host. A blank name
    /// is a key like any other.
    /// </remarks>
    public IReadOnlyDictionary<string, SecsItem> Parameters { get; }

    /// <summary>Gets the PPID the command is about, or an empty string when it is about none.</summary>
    /// <remarks>
    /// <para>
    /// Empty for S2F21 and S2F41, which name no program, and set for S7F37 and S7F41, which are
    /// the same two messages with a <c>PPID</c> in front. One command table serves all four,
    /// because a machine that can be told to START has one START whether or not the host mentioned
    /// a recipe - two tables would have made the same command name mean two things depending on
    /// which stream carried it.
    /// </para>
    /// <para>
    /// A handler that does not care may ignore it. A handler that does care should treat an empty
    /// value as "the host did not say", not as a program named by the empty string: the equipment
    /// refuses a stream 7 command naming a program it has not got before any handler runs.
    /// </para>
    /// </remarks>
    public string ProcessProgramId { get; init; } = string.Empty;

    /// <summary>Reads a parameter as text, when it is present and is a text item.</summary>
    /// <param name="name">The CPNAME.</param>
    /// <returns>The value, or <see langword="null"/> when absent.</returns>
    public string? GetText(string name)
        => Parameters.TryGetValue(name, out var item) && item.Format.IsText() ? item.GetString() : null;

    /// <summary>Reads a parameter as a number, when it is present and the width matches.</summary>
    /// <typeparam name="T">The element type, which must match the item's format width.</typeparam>
    /// <param name="name">The CPNAME.</param>
    /// <returns>The first element, or <see langword="null"/> when absent or not readable as <typeparamref name="T"/>.</returns>
    public T? GetValue<T>(string name)
        where T : unmanaged, IEquatable<T>
        => Parameters.TryGetValue(name, out var item) && item.TryGetSpan<T>(out var values) && values.Length > 0
            ? values[0]
            : null;
}

/// <summary>Performs a remote command.</summary>
/// <param name="context">The command and its parameters.</param>
/// <param name="cancellationToken">Cancels the work.</param>
/// <returns>The HCACK to answer with.</returns>
/// <remarks>
/// Return <see cref="GemHostCommandAcknowledgement.CompletionLater"/> for anything that will not be
/// finished by the time the handler returns, and raise a collection event when it is. A handler
/// that blocks until a wafer is processed is holding up the dispatch loop, and therefore every
/// other message on the link.
/// </remarks>
public delegate ValueTask<GemHostCommandAcknowledgement> GemRemoteCommandHandler(
    GemRemoteCommandContext context,
    CancellationToken cancellationToken);

/// <summary>One remote command the equipment accepts.</summary>
public sealed class GemRemoteCommand
{
    /// <summary>Gets the RCMD this command answers to.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the handler.</summary>
    public required GemRemoteCommandHandler Handler { get; init; }

    /// <summary>Gets a value indicating whether the command needs the on-line remote control state.</summary>
    /// <remarks>
    /// True for anything that changes what the machine is doing, which is almost everything. A
    /// command that only reads can be left available in on-line local, and E30 does not forbid it.
    /// </remarks>
    public bool RequiresRemoteControl { get; init; } = true;
}

/// <summary>Decides whether the machine accepts one of its resets.</summary>
/// <param name="code">The reset code the host sent in S2F19.</param>
/// <param name="cancellationToken">Cancels the work.</param>
/// <returns>The <c>RAC</c> to answer with.</returns>
/// <remarks>
/// <strong>Decide here; do not reset here.</strong> S2F20 goes back when this returns, and a reset
/// that restarts the controller or drops the link before then loses the answer the host is waiting
/// for. The reset itself belongs in <see cref="GemReset.AfterReply"/>, which runs once the reply
/// has been flushed.
/// </remarks>
public delegate ValueTask<GemResetAcknowledgement> GemResetHandler(byte code, CancellationToken cancellationToken);

/// <summary>One reset the equipment accepts - what the code in S2F19 selects.</summary>
/// <remarks>
/// <para>
/// <strong>The code is mostly the machine's own vocabulary</strong>, the way a status form's
/// <c>SFCD</c> is. The item is <c>RIC</c>, and its table has 0 as "not used", 1 as a power up reset
/// and 2 to 63 reserved. One source prints that table and nobody confirms it, so the builder takes
/// any code and a host learns from the machine's documentation what each one does.
/// </para>
/// </remarks>
public sealed class GemReset
{
    /// <summary>Gets the code that selects this reset.</summary>
    /// <remarks><c>RIC</c> calls 1 a power up reset, and 0 "not used" - which is allowed, and best left alone.</remarks>
    public required byte Code { get; init; }

    /// <summary>Gets what decides whether the reset is accepted.</summary>
    public required GemResetHandler Handler { get; init; }

    /// <summary>Gets what performs the reset, once S2F20 has gone out.</summary>
    /// <remarks>
    /// <para>
    /// Run only when <see cref="Handler"/> answered <see cref="GemResetAcknowledgement.Ok"/>, and only
    /// after the acknowledgement has been flushed to the connection - the order S6F23 keeps between
    /// its reply and the spool it then transmits, for the same reason: what follows the answer must
    /// not overtake it. A host that sent S2F19 with the wait bit clear gets no answer, and the reset
    /// is still performed.
    /// </para>
    /// <para>
    /// It runs on the dispatch path, so a reset that takes long should start its work and return. A
    /// delegate that throws is logged; the host has already been told yes, and nothing on the wire
    /// can take that back.
    /// </para>
    /// <para>
    /// Null when the handler does everything itself, which is right only for a reset that cannot
    /// disturb the link.
    /// </para>
    /// </remarks>
    public Func<byte, CancellationToken, ValueTask>? AfterReply { get; init; }

    /// <summary>Gets a value indicating whether the reset needs the on-line remote control state.</summary>
    /// <remarks>
    /// True by default. A reset changes what the machine is doing more than any command does, and
    /// S2F19 being one byte long does not make it safer - the position S2F21 is in beside S2F41.
    /// </remarks>
    public bool RequiresRemoteControl { get; init; } = true;
}

/// <summary>What S2F27 asks for: a program to run, where, and on what.</summary>
/// <param name="Location">
/// <c>LOC</c>, or <see langword="null"/> when the host sent an empty one and left the place to the
/// machine.
/// </param>
/// <param name="ProgramId"><c>PPID</c>, without the padding a fixed-width field carries. It may be empty.</param>
/// <param name="Materials"><c>MID</c>, each piece of material the host named. It may be empty.</param>
public sealed record GemProcessingRequest(byte? Location, string ProgramId, IReadOnlyList<string> Materials);
