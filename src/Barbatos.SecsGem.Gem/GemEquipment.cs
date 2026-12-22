// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Globalization;
using System.Threading.Channels;
using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.Gem;

/// <summary>
/// The GEM (SEMI E30) equipment side: two state models, the standard message set, and the reporting
/// that hangs off them.
/// </summary>
/// <remarks>
/// <para>
/// This sits on an <see cref="HsmsConnection"/> and adds what E30 adds: the difference between a
/// link that carries bytes and two entities that have agreed to talk, and the difference between a
/// host that may watch and a host that may command.
/// </para>
/// <para>
/// Like the connection underneath it, this is an actor. Link transitions arrive on a channel and
/// are processed by one loop, because <see cref="HsmsConnection.StateChanged"/> is raised <em>on
/// the connection's own actor loop</em> - so establishing communications from inside that handler
/// would stall the link it is trying to establish communications over. Everything slow happens on
/// this object's loop instead.
/// </para>
/// <para>
/// Inbound messages are handled through <see cref="HandleAsync"/>, which the DI registration wires
/// to every stream and function in <see cref="HandledMessages"/>. They arrive on the connection's
/// dispatch loop, which is single-reader, so handlers never run concurrently with each other -
/// only with this object's own loop, which is why the mutable model is swapped rather than edited.
/// </para>
/// <para>
/// That one overlap is also the one place to be careful. A handler that <em>answers</em> from the
/// current state is fine, because only transitions write it. A handler that <em>transitions</em>
/// is not: an S1F13 from the host arriving while the equipment's own S1F13 is still in flight
/// would have two writers racing for the communication state, and the loser silently undoes the
/// winner. So the establish transition is posted to this object's loop and applied there, in
/// order, after whatever the loop was already doing. The control state is cheaper - a host asking
/// for off-line has to be answered with the state its request produced - so those transitions
/// happen in the handler, under a gate that keeps the field and the event consistent.
/// </para>
/// </remarks>
public sealed class GemEquipment : IAsyncDisposable
{
    // The ERRCODEs this end answers with on its own account; a handler's are its own business.
    private const uint InsufficientParameters = 13;
    private const uint NoSuchRecovery = 38;
    private const uint NoActiveRecovery = 40;
    private const uint ActionFailed = 32770;

    private readonly GemOptions _options;
    private readonly HsmsConnection _connection;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger _logger;
    private readonly IGemProcessProgramStore? _programs;
    private readonly IGemFormattedProcessProgramStore? _formatted;
    private readonly IGemProcessProgramMatrixStore? _matrices;
    private readonly IGemSpool? _spool;
    private readonly IGemTerminal? _terminal;
    private readonly IGemServiceProgramStore? _servicePrograms;

    // The SPID of the last accepted S2F1, because S2F3 carries no identifier of its own. Null means
    // nothing is granted; an empty name is a name.
    private string? _grantedServiceProgram;

    // Which messages are held for a host that is away. S2F43 replaces the whole set, so it is
    // swapped rather than edited: a report being held while a host changes its mind sees one
    // selection or the other.
    private volatile FrozenSet<(byte Stream, byte Function)> _spooled = SpoolableMessages.ToFrozenSet();

    private readonly Channel<LinkEvent> _events =
        Channel.CreateUnbounded<LinkEvent>(new UnboundedChannelOptions { SingleReader = true });

    private readonly object _gate = new();

    // A trace is a timer and a part-filled group of samples. The timer only nudges the loop - the
    // sampling itself happens there, so reading a variable is serialised with every other thing
    // this object does rather than racing it from a timer thread.
    private readonly ConcurrentDictionary<uint, TraceRun> _traces = new();
    private readonly ConcurrentQueue<uint> _traceDue = new();

    // Which side of each limit each variable was on, last time anybody looked. A crossing is a
    // change in this, and inside a deadband it is the only thing that knows the side. The limit it
    // was measured against is kept with it: a host that moves a limit has not made the variable
    // cross one, so a side measured against another limit is no side at all.
    private readonly ConcurrentDictionary<(uint Variable, byte Limit), (GemVariableLimit Limit, bool Above)> _sides = new();

    // Which alarms are in alarm right now, as opposed to which are allowed to report. S5F6 has to
    // answer the first question and S5F3 configures the second, so they cannot be the same set.
    private readonly ConcurrentDictionary<ulong, byte> _active = new();

    private GemSpoolState _spoolState;
    private int _spoolActual;
    private int _spoolTotal;
    private int _spoolDiscarded;
    private DateTimeOffset? _spoolStart;
    private DateTimeOffset? _spoolFull;

    private GemCommunicationState _communication;
    private GemControlState _control;
    private ITimer? _retry;
    private TimeSpan _clockOffset;
    private int _dataId;
    private int _running;
    private bool _disposed;

    /// <summary>Initialises the equipment over a connection.</summary>
    /// <param name="options">The GEM options.</param>
    /// <param name="model">What this equipment publishes.</param>
    /// <param name="connection">The link. This object does not run it; it only uses it.</param>
    /// <param name="timeProvider">The clock. <see langword="null"/> means <see cref="TimeProvider.System"/>.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <param name="processPrograms">
    /// Where process programs are kept. <see langword="null"/> means this equipment does not manage
    /// them, and stream 7 is not answered at all - see <see cref="ProcessProgramMessages"/>.
    /// </param>
    /// <param name="spool">
    /// Where reports wait for an absent host. <see langword="null"/>, or
    /// <see cref="GemOptions.SpoolingEnabled"/> left off, means a report that cannot be delivered is
    /// logged and dropped - see <see cref="SpoolMessages"/>.
    /// </param>
    /// <param name="formattedProcessPrograms">
    /// Where formatted process programs are kept. <see langword="null"/> means this equipment does
    /// not manage them, and S7F23 and S7F25 are not answered - see
    /// <see cref="FormattedProcessProgramMessages"/>. Independent of
    /// <paramref name="processPrograms"/>: equipment may offer either half of stream 7, both, or
    /// neither.
    /// </param>
    /// <param name="terminal">
    /// Where a message from the host reaches an operator. <see langword="null"/> means this
    /// equipment has no terminal, and stream 10 is not answered - see
    /// <see cref="TerminalMessages"/>.
    /// </param>
    /// <param name="servicePrograms">
    /// Where this equipment keeps its service programs. <see langword="null"/> means it has none,
    /// and S2F1 to S2F11 are not answered - see <see cref="ServiceProgramMessages"/>.
    /// </param>
    /// <param name="processProgramMatrices">
    /// Where this equipment keeps its process program matrices. <see langword="null"/> means it
    /// does not manage them, and S7F11, S7F13 and S7F15 are not answered - see
    /// <see cref="ProcessProgramMatrixMessages"/>. Independent of
    /// <paramref name="processPrograms"/> and <paramref name="formattedProcessPrograms"/>, and
    /// deliberately not covered by S7F17, S7F19 or S7F31: a matrix is not a process program, and
    /// the whole reason these rows were refused for a dozen chapters is that one sharing a store
    /// with the plain half would come back from S7F5 as a plain program.
    /// </param>
    /// <remarks>
    /// <para>
    /// Six optional capabilities now, each appended rather than grouped, because adding a parameter
    /// with a default is source-compatible and rearranging them is not.
    /// </para>
    /// <para>
    /// <strong>This paragraph used to call a capabilities record overdue, and the chapter that
    /// went to write one measured it instead and stopped.</strong> The hazard it was reaching for -
    /// six adjacent nullable parameters a caller could transpose - <em>is not there</em>: the six
    /// are six different interface types, so swapping any two is a compile error, and the one
    /// caller that passes them positionally (<c>AddGemEquipment</c>) is checked by the compiler
    /// like anybody else. What a record would really buy is that the <strong>next</strong>
    /// capability becomes a property instead of another parameter on a public constructor. That is
    /// worth something and not much: appending an optional parameter is source-compatible, and the
    /// cost is two constructors for ever, one of them <c>[Obsolete]</c>, plus an ambiguity to
    /// navigate - the new fourth parameter would be a <c>GemEquipmentCapabilities?</c> where the
    /// old one is a <c>TimeProvider?</c>, so a three-argument call or a literal <c>null</c> would
    /// not resolve, and the capabilities would have to be <em>required</em> with something like a
    /// <c>None</c> for a machine that has none.
    /// </para>
    /// <para>
    /// So: not refused, and no longer called overdue. It is a change worth making the day a seventh
    /// capability arrives, when the parameter it would have added pays for the obsolete overload -
    /// and the paragraph says what was measured so the next chapter does not re-derive the part
    /// that was wrong.
    /// </para>
    /// </remarks>
    public GemEquipment(
        GemOptions options,
        GemEquipmentModel model,
        HsmsConnection connection,
        TimeProvider? timeProvider = null,
        ILogger<GemEquipment>? logger = null,
        IGemProcessProgramStore? processPrograms = null,
        IGemSpool? spool = null,
        IGemFormattedProcessProgramStore? formattedProcessPrograms = null,
        IGemTerminal? terminal = null,
        IGemServiceProgramStore? servicePrograms = null,
        IGemProcessProgramMatrixStore? processProgramMatrices = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        Model = model ?? throw new ArgumentNullException(nameof(model));
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger ?? NullLogger<GemEquipment>.Instance;
        _programs = processPrograms;
        _formatted = formattedProcessPrograms;
        _spool = spool;
        _terminal = terminal;
        _servicePrograms = servicePrograms;
        _matrices = processProgramMatrices;

        _communication = options.CommunicationEnabled
            ? GemCommunicationState.WaitingToRetry
            : GemCommunicationState.Disabled;
        _control = GemControlState.EquipmentOffline;
    }

    /// <summary>Every stream and function this object answers.</summary>
    /// <remarks>
    /// The routing table is also the declaration of what an entity understands, which is what lets
    /// the connection answer S9F5 for anything else without being told to. Registering this list is
    /// therefore not a convenience - it is how the equipment states its own capability.
    /// </remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } =
    [
        (1, 1),    // Are You There
        (1, 3),    // Selected Equipment Status Request
        (1, 5),    // Formatted Status Request
        (1, 7),    // Fixed Form Request
        (1, 9),    // Material Transfer Status Request
        (1, 11),   // Status Variable Namelist Request
        (1, 21),   // Data Variable Namelist Request
        (1, 23),   // Collection Event Namelist Request
        (2, 21),   // Remote Command - the one with no parameters
        (2, 25),   // Loopback Diagnostic Request
        (1, 13),   // Establish Communications Request
        (1, 15),   // Request Off-Line
        (1, 17),   // Request On-Line
        (2, 13),   // Equipment Constant Request
        (2, 15),   // New Equipment Constant Send
        (2, 17),   // Date and Time Request
        (2, 19),   // Reset/Initialize Send - the code is the machine's own, like a status form's
        (2, 29),   // Equipment Constant Namelist Request
        (2, 31),   // Date and Time Set Request
        (2, 33),   // Define Report
        (2, 35),   // Link Event Report
        (2, 37),   // Enable/Disable Event Report
        (2, 41),   // Host Command Send
        (5, 3),    // Enable/Disable Alarm Send
        (5, 5),    // List Alarms Request
        (5, 7),    // List Enabled Alarm Request
        (5, 13),   // Exception Recover Request
        (5, 17),   // Exception Recovery Abort Request
        (6, 15),   // Event Report Request
        (6, 19),   // Individual Report Request
        (6, 7),    // Data Transfer Request
        (6, 17),   // Annotated Individual Report Request
        (6, 27),   // Notification Report Request
        (6, 29),   // Enable/Disable Notification Report Send
        (2, 27),   // Initiate Processing Request
        (2, 39),   // Multi-block Inquire - the host asking this end, where S6F5 is the reverse
        (2, 51),   // Request List of Report Identifiers
        (2, 53),   // Request List of Report Definitions
        (2, 55),   // Request Event Report Links
        (2, 57),   // Request List of Enabled Events
    ];

    /// <summary>The service program messages, answered only when a store is configured.</summary>
    /// <remarks>
    /// <para>
    /// Opt-in for the reason <see cref="ProcessProgramMessages"/> is: the routing table is the
    /// declaration of what an entity understands, so equipment with no service programs leaves
    /// these out and the connection answers S9F5 - "I do not do those functions of stream 2" -
    /// which is true and useful where an <c>SPAACK</c> meaning "no" would be neither.
    /// </para>
    /// <para>
    /// <strong>S9F5 and not S9F3</strong>, which is the one way this differs from stream 7: stream
    /// 2 is a stream this equipment understands whatever it does with service programs, because
    /// S2F13 and the rest of GEM live there. So the refusal names the function, not the stream.
    /// </para>
    /// <para>
    /// <c>AddGemServicePrograms</c> registers these alongside the store, so the two cannot get out
    /// of step.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> ServiceProgramMessages { get; } =
    [
        (2, 1),    // Service Program Load Inquire
        (2, 3),    // Service Program Send
        (2, 5),    // Service Program Request
        (2, 7),    // Service Program Run Send
        (2, 9),    // Service Program Results Request
        (2, 11),   // Service Program Directory Request
    ];

    /// <summary>The process program messages, answered only when a store is configured.</summary>
    /// <remarks>
    /// <para>
    /// Separate from <see cref="HandledMessages"/> on purpose. Equipment that does not manage
    /// process programs should not declare stream 7 at all: the routing table is the declaration of
    /// what an entity understands, so leaving these out means the connection answers S9F3 - "I do
    /// not do stream 7" - which is both true and useful. Declaring them and then refusing every one
    /// would be neither.
    /// </para>
    /// <para>
    /// <c>AddGemProcessPrograms</c> registers these alongside the store, so the two cannot get out
    /// of step.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> ProcessProgramMessages { get; } =
    [
        (7, 1),    // Process Program Load Inquire
        (7, 3),    // Process Program Send
        (7, 5),    // Process Program Request
        (7, 7),    // Process Program Directory Request
        (7, 9),    // Process Program Verify Send
        (7, 17),   // Delete Process Program Send
        (7, 19),   // Current EPPD Request
        (7, 31),   // Process Program Available Request
        (7, 37),   // Process Program Related Remote Command Send
        (7, 41),   // ... and the one with parameters
        (7, 43),   // ... and cancelling one that was sent earlier
    ];

    /// <summary>The formatted process program messages, answered only when a formatted store is configured.</summary>
    /// <remarks>
    /// <para>
    /// The other half of stream 7, and opt-in separately: a formatted process program is structure
    /// E5 defines - PPID, MDLN, SOFTREV and a list of CCODE commands - where an unformatted one is
    /// a block of bytes whose meaning is between the host and the machine. Equipment may offer
    /// either, both, or neither.
    /// </para>
    /// <para>
    /// S7F17 and S7F19 are not here, because they are not per-format and a pair may be declared
    /// only once: they belong to <see cref="ProcessProgramMessages"/>, and their handlers cover
    /// whichever stores are configured. Equipment that offers only formatted programs and wants the
    /// delete and directory messages registers both capabilities.
    /// </para>
    /// <para>
    /// <strong>S7F35 is here rather than there</strong>, which is the one place the two directories
    /// part company: S7F19 asks what a machine holds and gets one answer for both halves, and this
    /// row asks the formatted half on its own. That is the whole reason it is worth serving -
    /// nothing else here lets a host ask which of a machine's programs are structured, let alone
    /// fetch them in one message.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> FormattedProcessProgramMessages { get; } =
    [
        (7, 23),   // Formatted Process Program Send
        (7, 25),   // Formatted Process Program Request
        (7, 27),   // Formatted Process Program Verify Send
        (7, 33),   // Formatted Process Program Load Inquire
        (7, 35),   // Formatted Process Program Directory Request
    ];

    /// <summary>The process program matrix messages, answered only when a matrix store is configured.</summary>
    /// <remarks>
    /// <para>
    /// The third capability of stream 7, and the smallest: a load inquire, a send and a verify.
    /// E5 gives the matrix no request and no directory, so this list has three primaries where the
    /// other two have more, and <see cref="IGemProcessProgramMatrixStore"/> has three methods.
    /// </para>
    /// <para>
    /// <strong>S7F17, S7F19 and S7F31 are not here and do not cover this store</strong>, which is
    /// the opposite of how the formatted half works and is deliberate. Those three rows say
    /// <em>process program</em>, and the matrix rows are item for item the plain ones - so letting
    /// a matrix identifier into S7F20's directory, or letting S7F17 delete one or S7F31 report one,
    /// would hand a host back a matrix as though it were a program. That confusion is what these
    /// rows were refused over for a dozen chapters, and keeping the store out of those three
    /// answers is what makes it not happen.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> ProcessProgramMatrixMessages { get; } =
    [
        (7, 11),   // Process Program Matrix Send
        (7, 13),   // Process Program Matrix Load Inquire
        (7, 15),   // Process Program Matrix Verify Send
    ];

    /// <summary>The spooling messages, answered only when a spool is configured and enabled.</summary>
    /// <remarks>
    /// Separate from <see cref="HandledMessages"/> for the same reason stream 7 is: spooling is a
    /// capability E30 has equipment declare, and equipment that does not spool should answer S9F5
    /// for S6F23 rather than RSDA 1. "I do not do that" and "no, not now" are different answers to
    /// a host deciding whether to wait.
    /// </remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> SpoolMessages { get; } =
    [
        (6, 23),   // Request Spooled Data
        (2, 43),   // Reset Spooling Streams and Functions
        (2, 59),   // Request Selected Spooling Streams and Functions
    ];

    /// <summary>Every message this equipment can hold for a host that is not there.</summary>
    /// <remarks>
    /// <para>
    /// The other half of <see cref="SpoolMessages"/>: those are the messages a host sends
    /// <em>about</em> spooling, and these are the ones that get spooled. The list exists because
    /// S2F43 lets a host choose a whole stream, and "every function of stream 5" has to mean
    /// something concrete - it means these.
    /// </para>
    /// <para>
    /// Everything here is news rather than a question, which is the rule that decides membership:
    /// a report, an alarm or an exception notice is worth hearing late, where a grant nobody is
    /// there to give is not permission and is never held. That is why S6F5 is absent and S6F9 is
    /// present even though both carry data.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> SpoolableMessages { get; } =
    [
        (5, 1),    // Alarm Report Send
        (5, 9),    // Exception Post Notify
        (5, 11),   // Exception Clear Notify
        (5, 15),   // Exception Recovery Complete Notify
        (6, 1),    // Trace Data Send
        (6, 3),    // Discrete Variable Data Send
        (6, 9),    // Unformatted Data Send
        (6, 11),   // Event Report Send
        (6, 25),   // Notification Report Send
    ];

    /// <summary>Gets the messages held for a host that is away: every spoolable one, until something chooses.</summary>
    /// <remarks>
    /// <para>
    /// A host chooses with S2F43 and the machine with <see cref="SelectSpooledMessages"/>. Either
    /// replaces the whole selection. <strong>A message that is not in it is dropped when it cannot
    /// be delivered</strong>, and the drop is logged - because from the outside a report nobody held
    /// and a report nobody sent look identical.
    /// </para>
    /// <para>
    /// The selection survives a link that goes away and comes back, which is the one time it is
    /// needed. It does not survive the process: a machine that restarts reads this before it stops
    /// and passes it back afterwards.
    /// </para>
    /// </remarks>
    public IReadOnlyCollection<(byte Stream, byte Function)> SpooledMessages => _spooled;

    /// <summary>Chooses which messages are held for a host that is away.</summary>
    /// <param name="messages">The selection, which replaces the one before it. Empty holds nothing.</param>
    /// <exception cref="ArgumentNullException"><paramref name="messages"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">One of them is not in <see cref="SpoolableMessages"/>.</exception>
    /// <remarks>
    /// For the machine's own starting point, and for putting back what a host chose before a
    /// restart. A host's S2F43 replaces it.
    /// </remarks>
    public void SelectSpooledMessages(IEnumerable<(byte Stream, byte Function)> messages)
    {
        ArgumentNullException.ThrowIfNull(messages);

        var selected = messages.ToFrozenSet();

        foreach (var message in selected)
        {
            if (!SpoolableMessages.Contains(message))
            {
                throw new ArgumentException(
                    $"S{message.Stream}F{message.Function} is not a message this equipment can spool.",
                    nameof(messages));
            }
        }

        _spooled = selected;
    }

    /// <summary>The terminal services messages, answered only when a terminal is configured.</summary>
    /// <remarks>
    /// <para>
    /// E30's terminal services capability, opt-in for the same reason the others are: a machine
    /// with no operator terminal should answer S9F3 for stream 10 rather than refuse each message
    /// with ACKC10 2. "I have no terminal" and "the terminal is not available" are different
    /// things, and only one of them is worth a host retrying.
    /// </para>
    /// <para>
    /// S10F1 - the operator typing something for the host - is not here. It is a primary this
    /// equipment <em>sends</em>, through <see cref="SendTerminalRequestAsync"/>, and this list is
    /// what it answers.
    /// </para>
    /// <para>
    /// Nor is S10F7, "terminal not accessible". It is the one entry in stream 10 that
    /// <c>Barbatos.SecsGem.Catalog</c> flags as representative rather than defined, it has no
    /// reply function, and ACKC10 2 on a display already says the same thing to the same host - so
    /// there is nothing to gain by guessing at its shape.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> TerminalMessages { get; } =
    [
        (10, 3),   // Terminal Display (Single)
        (10, 5),   // Multi-block Terminal Display
        (10, 9),   // Broadcast Message
    ];

    /// <summary>The trace data collection messages, answered only when traces are enabled.</summary>
    /// <remarks>
    /// <para>
    /// E30's trace data collection: the host names some status variables, an interval and a count,
    /// and the equipment samples on its own clock and reports the samples in groups. It is the
    /// answer to a host that wants a value every second without asking for it every second.
    /// </para>
    /// <para>
    /// Opt-in like the other capabilities, and the only one that needs nothing from the
    /// application to work - a trace samples variables the model already has. So the switch is
    /// <c>AddGemTraces</c> and nothing else: a machine that does not want to offer traces leaves
    /// it out and answers S9F5 for S2F23, rather than accepting a trace it will not run.
    /// </para>
    /// <para>
    /// S6F1 is the equipment's to send, so it is not here. It goes out through the same path as an
    /// event report, which means a trace group that cannot be delivered is spooled like any other
    /// report rather than lost.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> TraceMessages { get; } =
    [
        (2, 23),   // Trace Initialize Send
        (2, 61),   // Request List of Trace Identifiers
        (2, 63),   // Request Trace Definitions
    ];

    /// <summary>The limits monitoring messages, answered only when limits are enabled.</summary>
    /// <remarks>
    /// <para>
    /// E30's other way of not polling: the host says where its thresholds are, and the equipment
    /// reports a collection event when a variable goes through one. Opt-in like the rest,
    /// and needing nothing from the application beyond the event the model names - see
    /// <see cref="GemVariable.LimitEventId"/>.
    /// </para>
    /// <para>
    /// The two bodies are printed by three public sources, which agree: the two behind this
    /// repository's catalogue, and an equipment maker's own GEM manual.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> LimitMessages { get; } =
    [
        (2, 45),   // Define Variable Limit Attributes
        (2, 47),   // Variable Limit Attribute Request
    ];

    /// <summary>Raised after the communication state changes.</summary>
    public event EventHandler<GemCommunicationStateChangedEventArgs>? CommunicationStateChanged;

    /// <summary>Raised when a variable has gone through one or more of its limits, before the host is told.</summary>
    /// <remarks>
    /// Before, so that the machine can set the data variables its limit event reports: which
    /// variable, which limits and which way, which E30 calls <c>LimitVariable</c>, <c>EventLimit</c>
    /// and <c>TransitionType</c>. Raised whether or not there is a host to tell.
    /// </remarks>
    public event EventHandler<GemLimitsCrossedEventArgs>? LimitsCrossed;

    /// <summary>Raised after the control state changes.</summary>
    public event EventHandler<GemControlStateChangedEventArgs>? ControlStateChanged;

    /// <summary>Gets what this equipment publishes.</summary>
    public GemEquipmentModel Model { get; }

    /// <summary>Gets the communication state.</summary>
    public GemCommunicationState CommunicationState => _communication;

    /// <summary>Gets the control state.</summary>
    public GemControlState ControlState => _control;

    /// <summary>Gets a value indicating whether application messages may flow.</summary>
    public bool IsCommunicating => _communication == GemCommunicationState.Communicating;

    /// <summary>Gets a value indicating whether the host may send remote commands.</summary>
    public bool IsOnlineRemote => _control == GemControlState.OnlineRemote;

    /// <summary>Gets a value indicating whether an alarm is in alarm right now.</summary>
    /// <param name="alarmId">The ALID.</param>
    /// <returns><see langword="true"/> when set and not yet cleared.</returns>
    /// <remarks>
    /// Not the same question as <see cref="GemEquipmentModel.IsAlarmEnabled"/>. Enabled is whether
    /// the host wants to hear about it; this is whether it is happening. S5F6 reports the second in
    /// ALCD's top bit, so an implementation that only tracked the first would list every alarm as
    /// quiet while the chamber was out of range.
    /// </remarks>
    public bool IsAlarmSet(ulong alarmId) => _active.ContainsKey(alarmId);

    /// <summary>Gets a value indicating whether this equipment holds reports for an absent host.</summary>
    public bool IsSpooling => _spool is not null && _options.SpoolingEnabled;

    /// <summary>Gets the spooling state.</summary>
    /// <remarks>
    /// <see cref="GemSpoolState.Full"/> means the last attempt to hold a message was refused, or
    /// something had to be dropped to make room. It is defined that way rather than as "the count
    /// reached the capacity" because capacity belongs to the <see cref="IGemSpool"/>, and a custom
    /// one need not have a number to compare against.
    /// </remarks>
    public GemSpoolState SpoolState => _spoolState;

    /// <summary>Gets how many messages are held and not yet transmitted.</summary>
    /// <remarks>E30's SpoolCountActual, as this object has counted it.</remarks>
    public int SpoolCountActual => Volatile.Read(ref _spoolActual);

    /// <summary>Gets how many messages have been held since spooling last became active.</summary>
    /// <remarks>E30's SpoolCountTotal. Successful holds only; refusals are <see cref="SpoolCountDiscarded"/>.</remarks>
    public int SpoolCountTotal => Volatile.Read(ref _spoolTotal);

    /// <summary>Gets how many messages were lost because the spool was full.</summary>
    /// <remarks>
    /// E30 leaves this to be inferred from the difference between total and actual. Counting it
    /// outright is cheaper than asking a host to do arithmetic to find out whether it missed
    /// anything.
    /// </remarks>
    public int SpoolCountDiscarded => Volatile.Read(ref _spoolDiscarded);

    /// <summary>Gets when spooling last became active, or <see langword="null"/> when it is not.</summary>
    public DateTimeOffset? SpoolStartTime => _spoolStart;

    /// <summary>Gets when the spool last filled up, or <see langword="null"/> when it has not.</summary>
    public DateTimeOffset? SpoolFullTime => _spoolFull;

    /// <summary>Gets the time this equipment reports, including any offset a host has set.</summary>
    /// <remarks>
    /// Never the operating system clock. S2F31 moves this and nothing else, so a host that sets the
    /// clock changes what S2F18 answers and what timestamps reports carry, and changes nothing
    /// about the machine.
    /// </remarks>
    public DateTime Now => _timeProvider.GetUtcNow().UtcDateTime + _clockOffset;

    /// <summary>Drives the state models for as long as the token allows.</summary>
    /// <param name="cancellationToken">Stops the loop.</param>
    /// <returns>A task that completes when cancelled.</returns>
    /// <exception cref="InvalidOperationException">Already running.</exception>
    /// <remarks>
    /// Run this alongside <see cref="HsmsConnection.RunAsync"/>, not instead of it. The connection
    /// keeps the link up; this keeps E30's books.
    /// </remarks>
    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (Interlocked.Exchange(ref _running, 1) == 1)
        {
            throw new InvalidOperationException($"{nameof(RunAsync)} has already been called on this instance.");
        }

        _connection.StateChanged += OnConnectionStateChanged;

        try
        {
            // Before anything else: a spool that outlived the last process may already be holding
            // messages, and this is the only place that looks.
            await AdoptSpooledMessagesAsync(cancellationToken).ConfigureAwait(false);

            // The link may already be up: this object can be started after the connection.
            if (_connection.IsSelected)
            {
                _events.Writer.TryWrite(LinkEvent.Selected);
            }

            await foreach (var current in _events.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                switch (current)
                {
                    case LinkEvent.Selected:
                    case LinkEvent.RetryDue:
                        await EstablishAsync(cancellationToken).ConfigureAwait(false);
                        break;

                    case LinkEvent.Deselected:
                        OnLinkLost();
                        break;

                    case LinkEvent.HostEstablished:
                        OnCommunicating("S1F13 from the host");
                        break;

                    case LinkEvent.TransmitSpool:
                        await TransmitSpoolAsync(cancellationToken).ConfigureAwait(false);
                        break;

                    case LinkEvent.TraceDue:
                        await SampleTracesAsync(cancellationToken).ConfigureAwait(false);
                        break;

                    default:
                        break;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Asked to stop.
        }
        finally
        {
            _connection.StateChanged -= OnConnectionStateChanged;
            StopRetry();
        }
    }

    /// <summary>Reports a collection event, when it is enabled and there is somebody to tell.</summary>
    /// <param name="eventId">The CEID.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns><see langword="true"/> when a report went out.</returns>
    /// <remarks>
    /// <para>
    /// Returns <see langword="false"/> rather than throwing when the event is disabled, unknown, or
    /// the link is not communicating. Every one of those is a normal condition - a host that has
    /// disabled an event has said it does not want it - and an exception would make ordinary
    /// operation look like a fault.
    /// </para>
    /// <para>
    /// <see langword="false"/> means nothing reached the host, and with spooling on it may still
    /// have been <em>kept</em>: a report held for an absent host has not gone out, so saying it had
    /// would be a lie. <see cref="SpoolCountActual"/> is what distinguishes kept from dropped. An
    /// event the host disabled is never spooled, because holding it would only deliver it later.
    /// </para>
    /// </remarks>
    public async ValueTask<bool> TriggerEventAsync(uint eventId, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!Model.Events.ContainsKey(eventId) || !Model.IsEventEnabled(eventId))
        {
            // Unknown, or the host has said it does not want it. Never spooled either way: holding
            // a report the host disabled would only deliver it later.
            return false;
        }

        if (!IsCommunicating && !IsSpooling)
        {
            return false;
        }

        // Built now whichever way this goes, because the values belong to the moment the event
        // happened. A spool that read them when a host finally came back would report the chamber
        // as it is now and date it an hour ago.
        using var message = BuildEventReport(eventId);

        if (!IsCommunicating)
        {
            await SpoolAsync(message, cancellationToken).ConfigureAwait(false);
            return false;
        }

        await SendReportAsync(message, cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>Raises an alarm, and the collection event linked to its setting.</summary>
    /// <param name="alarmId">The ALID.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns><see langword="true"/> when a report went out.</returns>
    public ValueTask<bool> SetAlarmAsync(ulong alarmId, CancellationToken cancellationToken = default)
        => AlarmAsync(alarmId, set: true, cancellationToken);

    /// <summary>Clears an alarm, and raises the collection event linked to its clearing.</summary>
    /// <param name="alarmId">The ALID.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns><see langword="true"/> when a report went out.</returns>
    public ValueTask<bool> ClearAlarmAsync(ulong alarmId, CancellationToken cancellationToken = default)
        => AlarmAsync(alarmId, set: false, cancellationToken);

    /// <summary>Posts an exception the host can do nothing about - S5F9, confirmed by S5F10.</summary>
    /// <param name="exceptionId">EXID, the name this machine gives the exception.</param>
    /// <param name="type">EXTYPE, how the machine classifies it.</param>
    /// <param name="message">EXMESSAGE, the text for a person to read.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns><see langword="true"/> when the post went out over a live link.</returns>
    /// <remarks>The other overload offers the host a choice of ways out.</remarks>
    public ValueTask<bool> PostExceptionAsync(
        string exceptionId,
        string type,
        string message,
        CancellationToken cancellationToken = default)
        => PostExceptionAsync(exceptionId, type, message, [], cancellationToken);

    /// <summary>Posts an exception with what can be done about it - S5F9, confirmed by S5F10.</summary>
    /// <param name="exceptionId">EXID, the name this machine gives the exception.</param>
    /// <param name="type">EXTYPE, how the machine classifies it.</param>
    /// <param name="message">EXMESSAGE, the text for a person to read.</param>
    /// <param name="recoveries">
    /// Each EXRECVRA, a way out the host may ask for with S5F13. <see cref="AnswerExceptionRecovery"/>
    /// is given the one it chose.
    /// </param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns><see langword="true"/> when the post went out over a live link.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// <strong>Not an alarm, and not modelled like one.</strong> An alarm has a numeric <c>ALID</c>
    /// declared in the model, a host can enable or disable it, and S5F5 lists them. An exception is
    /// named by text, nothing in stream 5 lists the ones outstanding, and it can be recovered from
    /// by asking. So this takes its fields as arguments: there is no table for an identifier to
    /// point into.
    /// </para>
    /// <para>
    /// <strong>Spooled like a report</strong>: an exception a machine could not deliver is exactly
    /// the kind of thing a host wants when it comes back, and nothing else will tell it.
    /// <see langword="false"/> therefore covers both kept and dropped, and
    /// <see cref="SpoolCountActual"/> is what separates them - the same contract
    /// <see cref="TriggerEventAsync"/> has.
    /// </para>
    /// <para>
    /// <c>TIMESTAMP</c> is this object's own clock, so a host that moved it with S2F31 moves this
    /// too: the timestamps a machine reports should agree with each other and with S2F18.
    /// </para>
    /// </remarks>
    public ValueTask<bool> PostExceptionAsync(
        string exceptionId,
        string type,
        string message,
        IReadOnlyList<string> recoveries,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(recoveries);

        return NotifyExceptionAsync(
            GemExceptionStage.Posted,
            exceptionId,
            () =>
            [
                SecsItem.A(type).Named("EXTYPE"),
                SecsItem.A(message).Named("EXMESSAGE"),
                SecsItem.L([.. recoveries.Select(static action => SecsItem.A(action).Named("EXRECVRA"))]),
            ],
            cancellationToken);
    }

    /// <summary>Reports that an event happened, with no values attached - S6F3, answered by S6F4.</summary>
    /// <param name="eventId">The CEID.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns><see langword="true"/> when a report went out.</returns>
    /// <remarks>
    /// <para>
    /// <strong>What the reference says this row carries is <c>DATAID</c> and <c>CEID</c>.</strong>
    /// Nothing else - no report list, no values. That is worth stating plainly, because E5 as it
    /// is usually quoted has S6F3 carrying data values under <c>DVNAME</c> and <c>DVVAL</c>, and
    /// building that body here would be writing a message this reference does not describe. The
    /// check is not an opinion: the source behind the catalogue defines both of those items and
    /// then names neither of them in any of its 524 rows, so there is no row anywhere in it to
    /// read their nesting off. A gap the whole reference shares is a vocabulary it never wrote
    /// down, and those rows are left alone. <c>SecsCatalogStream6Tests</c> pins the measurement.
    /// </para>
    /// <para>
    /// So this is the bare notification: the host learns that event <paramref name="eventId"/>
    /// occurred and asks for what it wants with S6F15 or S6F19. Useful for an event whose values
    /// are expensive to gather, or one a host has linked no report to - which is also the thing it
    /// is most easily confused with, since <see cref="TriggerEventAsync"/> on an event with no
    /// linked reports sends an S6F11 whose report list is empty. The difference is the message,
    /// and a host reads it from <c>GemEventReportEventArgs.Function</c>.
    /// </para>
    /// <para>
    /// Gated on the same two conditions as <see cref="TriggerEventAsync"/> - the event has to be
    /// one this machine declares, and the host must not have disabled it. S2F37 disables a
    /// <em>CEID</em>, and this message names one, so routing around it with the shorter message
    /// would make the host's own instruction depend on which primary the machine happened to pick.
    /// </para>
    /// </remarks>
    public async ValueTask<bool> SendDiscreteVariableDataAsync(
        uint eventId,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!Model.Events.ContainsKey(eventId) || !Model.IsEventEnabled(eventId))
        {
            return false;
        }

        if (!IsCommunicating && !IsSpooling)
        {
            return false;
        }

        var delivered = IsCommunicating;

        using var message = new SecsMessage(6, 3, replyExpected: _options.EventReportsExpectReply)
        {
            Name = "DiscreteVariableDataSend",
            Item = SecsItem.L(
                SecsItem.U4((uint)Interlocked.Increment(ref _dataId)).Named("DATAID"),
                SecsItem.U4(eventId).Named("CEID")),
        };

        if (delivered)
        {
            await SendReportAsync(message, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await SpoolAsync(message, cancellationToken).ConfigureAwait(false);
        }

        return delivered;
    }

    /// <summary>Reports that an event happened, as a notification report - S6F25, answered by S6F26.</summary>
    /// <param name="eventId">The CEID.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns><see langword="true"/> when a report went out, <see langword="false"/> when it was spooled or dropped.</returns>
    /// <remarks>
    /// <para>
    /// <strong>The same two items S6F3 carries</strong> - <c>DATAID</c> and <c>CEID</c>, and
    /// nothing else. That was the whole question about this row, and it is one of only two this
    /// repository ever refused over a <em>shape</em> rather than a field: the reference records it
    /// exactly as it records S6F16, and S6F16 is served here carrying a whole event report, so the
    /// two siblings that could settle whether a report list follows appeared to disagree.
    /// </para>
    /// <para>
    /// What breaks the tie is asking <em>why</em> S6F16's body exceeds its record. S6F15 is the
    /// Event Report <strong>Request</strong>, and a reply to a request for a report has to carry
    /// one; S6F16 is the only row of this stream served carrying an <c>RPTID</c> its own record
    /// does not name. Nothing asks an S6F25 for anything. And <c>RPTID</c> - the item that makes a
    /// report
    /// list a report list - is named by S6F11's row, by S6F13's, and by S6F28's in this very
    /// family, but not by this one. <c>SecsCatalogStream6Tests</c> pins both measurements.
    /// </para>
    /// <para>
    /// So the bytes are <see cref="SendDiscreteVariableDataAsync"/>'s and the row is still its own:
    /// E5 gives the notification report its own request - S6F27 - and its own enable, S6F29, and
    /// <strong>both are served here now</strong>. The enable was refused for several chapters
    /// because <c>NRED</c> is the flag the row exists to carry and nothing defines it, which is one
    /// true half and one that does not follow: <c>NRED</c> stands where S2F37's <c>CEED</c> stands,
    /// same two items, same order, same direction, and <c>CEED</c> is a defined <c>BOOLEAN</c>. So
    /// which form to announce with is no longer the application's to guess - a host disables the
    /// notification form for a CEID and this method answers <see langword="false"/> for it. A host
    /// still reads which form arrived from <c>GemEventReportEventArgs.Function</c>, the property
    /// S6F3 added for exactly this reason.
    /// </para>
    /// <para>
    /// Gated and spooled as <see cref="SendDiscreteVariableDataAsync"/> is, with one gate more: the
    /// event has to be one this machine declares, the host must not have disabled it with S2F37,
    /// and the notification form must not be disabled for it with S6F29. S2F43 chooses whether it
    /// is held, like any other report.
    /// </para>
    /// <para>
    /// <strong>Those three conditions are two tests here</strong>, which is worth a line because
    /// the sibling spells its two as two and the first of them is dead: an event the model does not
    /// hold can never be in the enabled set, since <c>GemEquipmentModel</c> answers S2F37 with
    /// <c>UnknownEvent</c> rather than enabling an identifier it does not know. A control removed
    /// the declared-event half and the whole suite stayed green, which is what a condition that
    /// cannot change the answer looks like from the outside - the same finding, in the same class,
    /// that <c>OnAnnotatedIndividualReportRequest</c> records about its own sibling. The notifying
    /// half is the same shape and is <em>not</em> dead: the initial set is every declared event, so
    /// it only ever differs from the enabled set once a host has sent S6F29.
    /// </para>
    /// </remarks>
    public async ValueTask<bool> SendNotificationReportAsync(
        uint eventId,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        // Two switches now, and they are different questions. S2F37 says whether the event reports
        // at all; S6F29 says whether this machine may announce it in the notification form rather
        // than with S6F3 or S6F11. The second one arrived when S6F29's refusal was re-read.
        if (!Model.IsEventEnabled(eventId) || !Model.IsEventNotifying(eventId))
        {
            return false;
        }

        if (!IsCommunicating && !IsSpooling)
        {
            return false;
        }

        var delivered = IsCommunicating;

        using var message = new SecsMessage(6, 25, replyExpected: _options.EventReportsExpectReply)
        {
            Name = "NotificationReportSend",
            Item = SecsItem.L(
                SecsItem.U4((uint)Interlocked.Increment(ref _dataId)).Named("DATAID"),
                SecsItem.U4(eventId).Named("CEID")),
        };

        if (delivered)
        {
            await SendReportAsync(message, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await SpoolAsync(message, cancellationToken).ConfigureAwait(false);
        }

        return delivered;
    }

    /// <summary>Sends a block of data the host did not ask for - S6F9, answered by S6F10.</summary>
    /// <param name="data">V, as this machine wants it carried. <strong>Consumed by this call.</strong></param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns><see langword="true"/> when it went out, <see langword="false"/> when it was spooled or dropped.</returns>
    /// <remarks>
    /// <para>
    /// <strong>Not an event report</strong>, and that is the whole reason the row exists: there is
    /// no <c>CEID</c> anywhere in it. S6F3 and S6F11 both say "event N happened"; this says "here
    /// is a block of data, filed under this number". Equipment with something to hand over that no
    /// collection event describes - a log an operator dumped, a trace the machine gathered on its
    /// own - has nowhere else in stream 6 to put it.
    /// </para>
    /// <para>
    /// <c>V</c> has no definition in the reference, so the item is carried exactly as it is given.
    /// That reading is not an invention here: S6F11 carries <c>V</c> as well and is one of the rows
    /// E5 illustrates in full, so the precedent is inside this very stream.
    /// </para>
    /// <para>
    /// <strong>Spooled like a report</strong>, because that is what it is to a host that was away:
    /// data it would have been given. The host answers with an <c>ACKC6</c> which goes to the log
    /// rather than to the caller, the same as every other report this machine sends - a spooled
    /// message has no answer yet, so a return value that sometimes carried one would be worse than
    /// none.
    /// </para>
    /// <para>
    /// The identifier is this machine's own counter, the one S6F3, S6F5 and S6F11 share. A host
    /// that wants the same block again asks for that number with S6F7.
    /// </para>
    /// </remarks>
    public async ValueTask<bool> SendUnformattedDataAsync(
        SecsItem data,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(data);

        if (!IsCommunicating && !IsSpooling)
        {
            // Consumed either way, because the caller was told it would be. Leaving it alive on
            // this one path would make the contract depend on the link state.
            data.Dispose();
            return false;
        }

        var delivered = IsCommunicating;

        using var message = new SecsMessage(6, 9, replyExpected: true)
        {
            Name = "UnformattedDataSend",
            Item = SecsItem.L(
                SecsItem.U4((uint)Interlocked.Increment(ref _dataId)).Named("DATAID"),
                data),
        };

        if (delivered)
        {
            await SendReportAsync(message, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await SpoolAsync(message, cancellationToken).ConfigureAwait(false);
        }

        return delivered;
    }

    /// <summary>
    /// Gets or sets what this machine does when a host asks it to recover from an exception - S5F13.
    /// Given the <c>EXID</c> and the <c>EXRECVRA</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <strong>Start the recovery and answer; do not wait for it.</strong> The answer is S5F14 and
    /// the host is waiting for it under T3. When the recovery is over, say how it went with
    /// <see cref="NotifyExceptionRecoveryCompleteAsync"/>, and
    /// <see cref="ClearExceptionAsync"/> when the condition has gone.
    /// </para>
    /// <para>
    /// <strong>Refuses by default</strong>: a machine nobody told how to recover cannot, and
    /// answering TRUE would leave a host waiting for an S5F15 that never comes.
    /// </para>
    /// </remarks>
    public Func<string, string, GemExceptionRecoveryResult> AnswerExceptionRecovery { get; set; }
        = static (_, _) => GemExceptionRecoveryResult.Refuse(
            NoSuchRecovery,
            "this equipment has no handler for recovering from an exception");

    /// <summary>Gets or sets what this machine answers a request to abort a recovery with - S5F18.</summary>
    /// <remarks>
    /// <strong>Refuses by default</strong>, which is the opposite way round from
    /// <c>Barbatos.SecsGem.Material</c>'s answer delegates and deliberate: this stops something the
    /// machine is in the middle of doing, and answering TRUE would tell a host the recovery had
    /// stopped when nothing stopped it. The refusal carries a reason saying so.
    /// </remarks>
    public Func<string, GemExceptionRecoveryResult> AnswerExceptionAbort { get; set; }
        = static _ => GemExceptionRecoveryResult.Refuse(
            NoActiveRecovery,
            "this equipment has no handler for aborting an exception recovery");

    /// <summary>Answers S6F7 - the data this machine has filed under one DATAID, or nothing.</summary>
    /// <remarks>
    /// <para>
    /// <strong>A delegate rather than a member on the model</strong>, for the reason
    /// <see cref="AnswerExceptionAbort"/> gives: a <c>DATAID</c> names a thing that existed for one
    /// transaction, so there is nothing in the model for it to point into. What the machine filed
    /// under 41 a minute ago is a fact about right now.
    /// </para>
    /// <para>
    /// <strong>Returns nothing by default</strong>, and a machine that answers nothing is answering
    /// honestly - S6F8 has no acknowledgement item, so an empty body is the only way the row can
    /// say "not here" and it is what a machine with no handler should say.
    /// </para>
    /// <para>
    /// <strong>The item returned is consumed</strong>: it goes into the reply, and the reply
    /// disposes it. Return a fresh item each time, the way <c>GemVariable.Read</c> does.
    /// </para>
    /// </remarks>
    public Func<uint, SecsItem?> AnswerDataTransfer { get; set; } = static _ => null;

    /// <summary>Answers S2F27 - whether this machine will start processing.</summary>
    /// <remarks>
    /// <para>
    /// A delegate rather than a member on the model, because whether this machine can start now is a
    /// fact about the machine at this moment and not a declaration it can publish in advance.
    /// </para>
    /// <para>
    /// <strong>Refuses by default</strong>, with
    /// <see cref="GemRemoteCommandAcknowledgement.CannotPerformNow"/>. A machine that has not been
    /// told how to start a job cannot start one, and an acceptance would tell a host that material
    /// was being processed when nothing was.
    /// </para>
    /// <para>
    /// Not wired to a process program store: the row is declared whether or not stream 7 is, and an
    /// empty <c>PPID</c> or an empty list of material is the machine's to interpret. A request with a
    /// field this end cannot read never gets here, and a <c>MID</c> or a <c>PPID</c> in binary is one:
    /// the row allows it, and this library's names are text.
    /// </para>
    /// </remarks>
    public Func<GemProcessingRequest, GemRemoteCommandAcknowledgement> AnswerInitiateProcessing { get; set; }
        = static _ => GemRemoteCommandAcknowledgement.CannotPerformNow;

    /// <summary>Answers S2F39 - whether a host may send a message too big for one block.</summary>
    /// <remarks>
    /// <para>
    /// <strong>Grants by default</strong>, because a handshake whose only purpose is to let this
    /// end refuse should not refuse by silence. The same way round as
    /// <c>GemMultiBlockInquiryEventArgs.Grant</c>, which is this handshake in the other direction -
    /// S6F5 is the machine asking the host, and S2F39 is the host asking the machine.
    /// </para>
    /// <para>
    /// The parameters are <c>DATAID</c> and <c>DATALENGTH</c>, in whatever units the two ends have
    /// agreed <c>DATALENGTH</c> counts; the reference names none.
    /// </para>
    /// </remarks>
    public Func<uint, uint, GemGrant> AnswerMultiBlockInquiry { get; set; }
        = static (_, _) => GemGrant.Accepted;

    /// <summary>Gets or sets what this machine reports as its material transfer status - S1F10.</summary>
    /// <remarks>
    /// <para>
    /// <strong>Both strings empty by default</strong>, which is a machine saying it has nothing to
    /// report rather than refusing: S1F10 carries no acknowledgement code, so there is nowhere to
    /// put a refusal and an empty pair is the only answer available. See
    /// <see cref="GemMaterialTransferStatus"/> for why the row is served at all, and why the
    /// vocabulary is this machine's.
    /// </para>
    /// <para>
    /// A delegate rather than a model entry, because <c>TSIP</c> and <c>TSOP</c> are not variables:
    /// no <c>SVID</c> names them, S1F11 does not list them and S2F33 cannot report them. They are
    /// two fields of one row, and nothing else in E5 asks for them.
    /// </para>
    /// </remarks>
    public Func<GemMaterialTransferStatus> AnswerMaterialTransferStatus { get; set; }
        = static () => default;

    /// <summary>Gets or sets what this machine answers a request to cancel a program command - S7F44.</summary>
    /// <remarks>
    /// <para>
    /// <strong>A delegate rather than a model member</strong>, and this one is the reason the row
    /// was refused for nine chapters: the refusal said cancelling needs "a register of commands in
    /// flight that neither this library nor the reference has". The second half is true and the
    /// first is a confusion - <em>this library</em> needs no register. S7F43 carries a <c>PPID</c>
    /// and an <c>RCMD</c>, which is item for item what S7F37 carries, and the question "can you
    /// stop that one" is the machine's to answer. An application that starts long-running commands
    /// already tracks them, exactly as it must for S7F37.
    /// </para>
    /// <para>
    /// <strong>Refuses with <see cref="GemRemoteCommandAcknowledgement.CannotPerformNow"/></strong>
    /// and not with <c>DoesNotExist</c>, which is the distinction worth having: a machine that
    /// tracks nothing in flight is not saying the command never existed, it is saying it cannot
    /// stop it. A host deciding whether to wait or to give up needs those apart.
    /// </para>
    /// </remarks>
    public Func<string, string, GemRemoteCommandAcknowledgement> AnswerProgramCommandCancel { get; set; }
        = static (_, _) => GemRemoteCommandAcknowledgement.CannotPerformNow;

    /// <summary>Says a posted exception has gone - S5F11, confirmed by S5F12.</summary>
    /// <param name="exceptionId">EXID, the identifier the post used.</param>
    /// <param name="type">EXTYPE, as the post gave it.</param>
    /// <param name="message">EXMESSAGE, for a person to read.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns><see langword="true"/> when it went out over a live link.</returns>
    /// <exception cref="ArgumentNullException">A text argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// Spooled like the post: a host that was away wants to know a condition cleared as much as it
    /// wants to know it arrived, and nothing in stream 5 will tell it a second time.
    /// </remarks>
    public ValueTask<bool> ClearExceptionAsync(
        string exceptionId,
        string type,
        string message,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(message);

        return NotifyExceptionAsync(
            GemExceptionStage.Cleared,
            exceptionId,
            () => [SecsItem.A(type).Named("EXTYPE"), SecsItem.A(message).Named("EXMESSAGE")],
            cancellationToken);
    }

    /// <summary>Says a recovery is over, and how it went - S5F15, confirmed by S5F16.</summary>
    /// <param name="exceptionId">EXID.</param>
    /// <param name="result">Whether it worked, and why not.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns><see langword="true"/> when it went out over a live link.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// Over is not the same as gone. A recovery that failed is over and the exception stands;
    /// <see cref="ClearExceptionAsync"/> is what says the condition is no more.
    /// </remarks>
    public ValueTask<bool> NotifyExceptionRecoveryCompleteAsync(
        string exceptionId,
        GemExceptionRecoveryResult result,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);

        return NotifyExceptionAsync(
            GemExceptionStage.RecoveryComplete,
            exceptionId,
            () => [result.ToItem()],
            cancellationToken);
    }

    private async ValueTask<bool> NotifyExceptionAsync(
        GemExceptionStage stage,
        string exceptionId,
        Func<SecsItem[]> rest,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(exceptionId);

        if (!IsCommunicating && !IsSpooling)
        {
            return false;
        }

        var delivered = IsCommunicating;

        using var notice = new SecsMessage(5, (byte)stage, replyExpected: _options.ExceptionPostsExpectReply)
        {
            Name = stage switch
            {
                GemExceptionStage.Posted => "ExceptionPostNotify",
                GemExceptionStage.Cleared => "ExceptionClearNotify",
                _ => "ExceptionRecoveryCompleteNotify",
            },
            Item = SecsItem.L(
            [
                SecsItem.A(Now.ToString("yyyyMMddHHmmssff", CultureInfo.InvariantCulture)).Named("TIMESTAMP"),
                SecsItem.A(exceptionId).Named("EXID"),
                .. rest(),
            ]),
        };

        if (delivered)
        {
            await SendReportAsync(notice, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await SpoolAsync(notice, cancellationToken).ConfigureAwait(false);
        }

        return delivered;
    }

    /// <summary>Says a terminal cannot be reached - S10F7, which has no reply.</summary>
    /// <param name="terminalId">TID.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns><see langword="true"/> when it went out.</returns>
    /// <remarks>
    /// <para>
    /// <strong>Not <c>ACKC10</c> 2 by another route</strong>, which is the reason this row used to
    /// be left out and does not survive reading it. <c>ACKC10</c> 2 answers a display request: a
    /// host asked, and the machine says that terminal is not available. S10F7 is a <em>primary</em>
    /// with no reply at all, travelling either way - somebody volunteering that a terminal has gone
    /// before anybody tries it. A host that stops sending to terminal 2 on the strength of this
    /// never has to make the failing request.
    /// </para>
    /// <para>
    /// <strong>Not spooled</strong>, for the reason <see cref="SendTerminalRequestAsync"/> is not:
    /// stream 10 is about a person standing at a machine, and which terminals were unreachable an
    /// hour ago is not news anybody can act on. Reports and alarms are spooled because a host reads
    /// those as history.
    /// </para>
    /// <para>
    /// Needs no <c>IGemTerminal</c>, as the terminal request does not: this is the machine saying
    /// something about its own hardware, not answering for a screen.
    /// </para>
    /// </remarks>
    public async ValueTask<bool> ReportTerminalNotAccessibleAsync(
        byte terminalId = 0,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!IsCommunicating)
        {
            return false;
        }

        using var message = new SecsMessage(10, 7, replyExpected: false)
        {
            Name = "TerminalNotAccessible",
            Item = SecsItem.B(terminalId).Named("TID"),
        };

        try
        {
            await _connection.PostAsync(message, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (SecsException ex)
        {
            _logger.LogWarning(ex, "S10F7 could not be delivered.");
            return false;
        }
    }

    /// <summary>Tells the host a process program here has changed - S7F29, answered by S7F30.</summary>
    /// <param name="programId">The PPID.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns>The ACKC7 the host answered with, or <see langword="null"/> when there was nobody to tell.
    /// An answer that carried no code is <see cref="GemProcessProgramAcknowledgement.Other"/>.</returns>
    /// <remarks>
    /// <para>
    /// <strong>The only thing in stream 7 the machine says first.</strong> Everything else here is
    /// the host asking, so without this a host that did not make a change has no way to learn of
    /// one - an operator editing a recipe at the machine is invisible until somebody asks S7F19.
    /// </para>
    /// <para>
    /// <strong>Not spooled</strong>, which separates it from a report or an alarm. A held
    /// "RECIPE-7 changed" would reach a host that can get something strictly better by asking:
    /// S7F7 or S7F19 answers with the directory as it is now, where the spooled notice says only
    /// that something was true an hour ago. Reports and alarms are spooled because a host reads
    /// those as history; this is a prompt to look, and a stale prompt is worse than none.
    /// </para>
    /// <para>
    /// The host's ACKC7 is handed back rather than swallowed, because a host answering anything
    /// other than <c>Accepted</c> is saying it did not take the notice - and the machine is the
    /// only place that can be logged.
    /// </para>
    /// </remarks>
    public ValueTask<GemProcessProgramAcknowledgement?> NotifyProgramChangedAsync(
        string programId,
        CancellationToken cancellationToken = default)
        => NotifyProgramAsync(programId, 29, cancellationToken);

    /// <summary>Tells the host which process program this machine has selected - S7F39, answered by S7F40.</summary>
    /// <param name="programId">The PPID.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns>The ACKC7 the host answered with, or <see langword="null"/> when there was nobody to tell.
    /// An answer that carried no code is <see cref="GemProcessProgramAcknowledgement.Other"/>.</returns>
    /// <remarks>
    /// S7F29's sibling and not its synonym: a program changing is about the store, and a program
    /// being selected is about what the machine is going to run next. The same body and the same
    /// acknowledgement, so they share an implementation, and the same refusal to spool for the same
    /// reason - what is selected now is a question a host can ask.
    /// </remarks>
    public ValueTask<GemProcessProgramAcknowledgement?> NotifyProgramSelectedAsync(
        string programId,
        CancellationToken cancellationToken = default)
        => NotifyProgramAsync(programId, 39, cancellationToken);

    private async ValueTask<GemProcessProgramAcknowledgement?> NotifyProgramAsync(
        string programId,
        byte function,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrEmpty(programId);

        if (!IsCommunicating)
        {
            return null;
        }

        using var notify = new SecsMessage(7, function, replyExpected: true)
        {
            Name = function == 29 ? "ProcessProgramChangeNotify" : "ProcessProgramSelectedNotify",
            Item = SecsItem.A(programId).Named("PPID"),
        };

        try
        {
            using var reply = await _connection.SendAsync(notify, cancellationToken).ConfigureAwait(false);

            if (!GemItems.TryReadCode(reply.Item, out var code))
            {
                // Not null, which says there was nobody to tell. Somebody answered, and it was not
                // an acceptance.
                _logger.LogWarning("S7F{Function} carried no ACKC7.", function + 1);
                return GemProcessProgramAcknowledgement.Other;
            }

            if (code < (byte)GemProcessProgramAcknowledgement.Other)
            {
                return (GemProcessProgramAcknowledgement)code;
            }

            _logger.LogInformation(
                "S7F{Function} answered ACKC7 {Code}, which the table reserves and does not name.",
                function + 1,
                code);

            return GemProcessProgramAcknowledgement.Other;
        }
        catch (SecsException ex)
        {
            // A notice nobody took is not a reason to tear anything down, and it is not spooled -
            // the host can ask for the directory whenever it likes.
            _logger.LogWarning(ex, "S7F{Function} could not be delivered.", function);
            return null;
        }
    }

    /// <summary>Asks the host to accept something too large for one block - S6F5, answered by S6F6.</summary>
    /// <param name="length">DATALENGTH, in whatever this machine and its host have agreed it counts.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The GRANT6 the host answered with.</returns>
    /// <remarks>
    /// <para>
    /// <strong>A question, so it is never spooled.</strong> Every other outbound message here can
    /// be held for an absent host, because it is news that keeps. This one is a request for
    /// permission, and permission nobody is there to give is not permission - a grant delivered an
    /// hour later would answer a send that has already been abandoned. With no link, this answers
    /// <see cref="GemMultiBlockGrant.NoSpace"/>: the table has no code for "nobody was listening",
    /// and of the two refusals it does have, <see cref="GemMultiBlockGrant.Busy"/> would invite an
    /// immediate retry against the same absent host.
    /// </para>
    /// <para>
    /// <strong>The decision is the caller's, not this layer's.</strong> Nothing here sends the
    /// large message afterwards, and nothing here measures one to decide whether it needs asking
    /// about. E5 leaves both to the machine: how many bytes fit in a block is a property of the
    /// link, and whether a given report is worth the extra round trip is a property of the
    /// application. An application that wires this into its own reporting checks the grant and
    /// then calls <see cref="TriggerEventAsync"/>.
    /// </para>
    /// <para>
    /// <c>DATALENGTH</c> is passed through as the number the caller gave. The reference types it
    /// as a <c>U4</c> and says nothing about its units, so this does not name them either - the
    /// same reading stream 21's <c>LENGTH</c> got.
    /// </para>
    /// </remarks>
    public async ValueTask<GemMultiBlockGrant> InquireMultiBlockAsync(
        uint length,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!IsCommunicating)
        {
            _logger.LogInformation(
                "S6F5 was not sent: the link is not communicating, so there is nobody to grant it.");

            return GemMultiBlockGrant.NoSpace;
        }

        using var inquire = new SecsMessage(6, 5, replyExpected: true)
        {
            Name = "MultiBlockDataSendInquire",
            Item = SecsItem.L(
                SecsItem.U4((uint)Interlocked.Increment(ref _dataId)).Named("DATAID"),
                SecsItem.U4(length).Named("DATALENGTH")),
        };

        using var reply = await _connection.SendAsync(inquire, cancellationToken).ConfigureAwait(false);

        if (!GemItems.TryReadCode(reply.Item, out var code))
        {
            _logger.LogWarning("S6F6 carried no GRANT6; the send does not go ahead.");
            return GemMultiBlockGrant.NoSpace;
        }

        if (code < (byte)GemMultiBlockGrant.Other)
        {
            return (GemMultiBlockGrant)code;
        }

        _logger.LogInformation(
            "S6F6 answered GRANT6 {Code}, which the table reserves and does not name.",
            code);

        return GemMultiBlockGrant.Other;
    }

    /// <summary>Looks at a variable and reports the limits it has gone through since the last look.</summary>
    /// <param name="variableId">The SVID.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns><see langword="true"/> when a crossing was reported to the host.</returns>
    /// <remarks>
    /// <para>
    /// <strong>Called by the application, after a value changes.</strong> Nothing in this layer
    /// knows when a chamber's pressure moves - a variable is a delegate it reads on demand - so
    /// the alternative was a timer on every monitored variable with a period nobody asked for.
    /// A machine that already raises events when it does things has the right moment to hand.
    /// </para>
    /// <para>
    /// A crossing is a <em>change</em> of side: up through <see cref="GemVariableLimit.Upper"/>, or
    /// down through <see cref="GemVariableLimit.Lower"/>. The first look at a limit records which
    /// side the value is on and reports nothing, because there is nothing to have crossed from, and
    /// inside the deadband the value keeps the side it had. One look is one event, however many
    /// limits the value went through; <see cref="LimitsCrossed"/> says which.
    /// </para>
    /// <para>
    /// <see langword="false"/> covers everything that is not a reported crossing: no limits
    /// defined, none crossed, a value that is not a number, or nobody to tell. The crossing is still
    /// recorded in the last case, so the next one is measured from here.
    /// </para>
    /// </remarks>
    public async ValueTask<bool> CheckLimitsAsync(uint variableId, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var limits = Model.LimitsFor(variableId);

        if (limits.Count == 0
            || !Model.Variables.TryGetValue(variableId, out var variable)
            || variable.LimitEventId is not { } eventId)
        {
            return false;
        }

        double value;

        using (var item = variable.Read())
        {
            value = GemLimitCodec.ReadNumber(item);
        }

        if (double.IsNaN(value))
        {
            // Text that is no number is on neither side of one. A host that put a limit there gets
            // no events rather than a wrong one.
            return false;
        }

        List<byte> crossed = [];
        var transition = GemLimitTransition.LowerToUpper;

        foreach (var limit in limits)
        {
            var key = (variableId, limit.Id);
            bool? was = _sides.TryGetValue(key, out var known) && ReferenceEquals(known.Limit, limit)
                ? known.Above
                : null;

            if (limit.SideOf(value, was) is not { } above)
            {
                // In the deadband, and nobody has seen it on either side.
                continue;
            }

            _sides[key] = (limit, above);

            if (was is { } before && before != above)
            {
                crossed.Add(limit.Id);
                transition = above ? GemLimitTransition.LowerToUpper : GemLimitTransition.UpperToLower;
            }
        }

        if (crossed.Count == 0)
        {
            return false;
        }

        LimitsCrossed?.Invoke(this, new GemLimitsCrossedEventArgs(variable, value, transition, crossed));

        return await TriggerEventAsync(eventId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Sends the host something an operator typed - S10F1.</summary>
    /// <param name="text">TEXT, as the operator wrote it.</param>
    /// <param name="terminalId">TID. Zero is the usual value for equipment with one terminal.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns>
    /// The host's ACKC10, or <see langword="null"/> when there was nobody to tell.
    /// </returns>
    /// <exception cref="SecsException">S10F2 came back without an acknowledgement code.</exception>
    /// <remarks>
    /// <para>
    /// The other direction of terminal services, and the application's to start: nothing calls
    /// into an operator, so this is a method rather than something on
    /// <see cref="IGemTerminal"/>. It needs no terminal configured - that interface is for the
    /// messages coming the other way.
    /// </para>
    /// <para>
    /// <strong>Not spooled.</strong> A message from an operator is a prompt for a person at the
    /// host, and handing it over an hour later when both of them have gone home is worse than
    /// saying it did not go: <see langword="null"/> lets the caller tell the operator the host is
    /// not listening, which is the thing they can act on. Reports and alarms are spooled because a
    /// host reads those as history.
    /// </para>
    /// </remarks>
    public async ValueTask<GemTerminalAcknowledgement?> SendTerminalRequestAsync(
        string text,
        byte terminalId = 0,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!IsCommunicating)
        {
            return null;
        }

        using var message = new SecsMessage(10, 1, replyExpected: true)
        {
            Name = "TerminalRequest",
            Item = SecsItem.L(
                SecsItem.B(terminalId).Named("TID"),
                SecsItem.A(text).Named("TEXT")),
        };

        using var reply = await _connection.SendAsync(message, cancellationToken).ConfigureAwait(false);

        if (!GemItems.TryReadCode(reply.Item, out var code))
        {
            throw new SecsException("S10F2 came back without the ACKC10 E5 defines for it.");
        }

        return (GemTerminalAcknowledgement)code;
    }

    /// <summary>Moves the equipment on-line by its own decision.</summary>
    /// <param name="remote">Whether control goes to the host rather than to the machine.</param>
    /// <returns><see langword="true"/> when the state changed.</returns>
    /// <remarks>
    /// Refused unless communication is established: E30's ATTEMPT ON-LINE exists because on-line
    /// without a host to be on-line to is not a state worth being in.
    /// </remarks>
    public bool GoOnline(bool remote = true)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!IsCommunicating)
        {
            return false;
        }

        SetControl(GemControlState.AttemptOnline, "the equipment asked to go on-line");
        SetControl(
            remote ? GemControlState.OnlineRemote : GemControlState.OnlineLocal,
            "the equipment went on-line");

        return true;
    }

    /// <summary>Moves the equipment off-line by its own decision.</summary>
    /// <returns><see langword="true"/> when the state changed.</returns>
    public bool GoOffline()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_control == GemControlState.EquipmentOffline)
        {
            return false;
        }

        SetControl(GemControlState.EquipmentOffline, "the equipment went off-line");
        return true;
    }

    /// <summary>Handles one inbound primary. Wired to every pair in <see cref="HandledMessages"/>.</summary>
    /// <param name="transaction">The primary and the means to answer it.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes when the reply has been sent.</returns>
    public async ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        ObjectDisposedException.ThrowIf(_disposed, this);

        // S6F23 starts work that puts frames on the link, and those frames must follow its answer,
        // so it is answered in a method of its own: the switches below build the reply and send it
        // as their last act, which leaves no place for something that has to come after it.
        if (transaction.S == 6 && transaction.F == 23)
        {
            await HandleSpooledDataRequestAsync(transaction, cancellationToken).ConfigureAwait(false);
            return;
        }

        // And S2F19 for the same reason: an accepted reset is performed after its answer, because a
        // reset that drops the link first would lose it.
        if (transaction.S == 2 && transaction.F == 19)
        {
            await HandleResetAsync(transaction, cancellationToken).ConfigureAwait(false);
            return;
        }

        var reply = (transaction.S, transaction.F) switch
        {
            (1, 1) => OnAreYouThere(),
            (1, 3) => OnStatusRequest(transaction.Message),
            (1, 5) => OnStatusForm(transaction.Message, 6),
            (1, 7) => OnStatusForm(transaction.Message, 8),
            (1, 9) => OnMaterialTransferStatus(),
            (1, 11) => OnStatusNamelist(transaction.Message),
            (1, 21) => OnDataVariableNamelist(transaction.Message),
            (1, 23) => OnCollectionEventNamelist(transaction.Message),
            (2, 25) => OnLoopback(transaction.Message),
            (1, 13) => OnEstablishCommunications(),
            (1, 15) => OnRequestOffline(),
            (1, 17) => OnRequestOnline(),
            (2, 13) => OnConstantRequest(transaction.Message),
            (2, 15) => OnNewConstants(transaction.Message),
            (2, 17) => OnTimeRequest(),
            (2, 29) => OnConstantNamelist(transaction.Message),
            (2, 23) => OnTraceInitialize(transaction.Message),
            (2, 45) => OnDefineLimits(transaction.Message),
            (2, 47) => OnLimitRequest(transaction.Message),
            (2, 31) => OnTimeSet(transaction.Message),
            (2, 33) => OnDefineReport(transaction.Message),
            (2, 35) => OnLinkEventReport(transaction.Message),
            (2, 37) => OnEnableEvent(transaction.Message),
            (5, 3) => OnEnableAlarm(transaction.Message),
            (5, 13) => OnExceptionRecover(transaction.Message),
            (5, 17) => OnExceptionAbort(transaction.Message),
            (5, 5) => OnListAlarms(transaction.Message),
            (5, 7) => OnListEnabledAlarms(),
            (6, 15) => OnEventReportRequest(transaction.Message),
            (6, 19) => OnIndividualReportRequest(transaction.Message),
            (6, 7) => OnDataTransferRequest(transaction.Message),
            (6, 17) => OnAnnotatedIndividualReportRequest(transaction.Message),
            (6, 27) => OnNotificationReportRequest(transaction.Message),
            (6, 29) => OnEnableNotificationReport(transaction.Message),
            (2, 27) => OnInitiateProcessing(transaction.Message),
            (2, 39) => OnMultiBlockInquireRequest(transaction.Message),
            (2, 43) => OnSpoolSelection(transaction.Message),
            (2, 51) => OnReportIdentifiers(),
            (2, 53) => OnReportDefinitions(transaction.Message),
            (2, 55) => OnEventLinks(transaction.Message),
            (2, 57) => OnEnabledEvents(),
            (2, 59) => OnSpooledSelection(),
            (2, 61) => OnTraceIdentifiers(),
            (2, 63) => OnTraceDefinitions(transaction.Message),
            _ => null,
        };

        // The handlers that have to await, because they run application code: a remote command, and
        // anything that touches the process program store.
        reply ??= (transaction.S, transaction.F) switch
        {
            (2, 21) => await OnRemoteCommandAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (2, 41) => await OnHostCommandAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (2, 1) => await OnServiceProgramInquireAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (2, 3) => await OnServiceProgramSendAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (2, 5) => await OnServiceProgramRequestAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (2, 7) => await OnServiceProgramRunAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (2, 9) => await OnServiceProgramResultsAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (2, 11) => await OnServiceProgramDirectoryAsync(cancellationToken).ConfigureAwait(false),
            (7, 1) => await OnProgramInquireAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (7, 3) => await OnProgramSendAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (7, 5) => await OnProgramRequestAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (7, 7) => await OnProgramListAsync(8, cancellationToken).ConfigureAwait(false),
            (7, 9) => await OnProgramVerifyAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (7, 11) => await OnMatrixSendAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (7, 13) => await OnMatrixInquireAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (7, 15) => await OnMatrixVerifyAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (7, 17) => await OnProgramDeleteAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (7, 19) => await OnProgramListAsync(20, cancellationToken).ConfigureAwait(false),
            (7, 23) => await OnFormattedProgramSendAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (7, 25) => await OnFormattedProgramRequestAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (7, 27) => await OnFormattedProgramVerifyAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (7, 31) => await OnProgramAvailableAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (7, 33) => await OnFormattedProgramInquireAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (7, 35) => await OnFormattedProgramDirectoryAsync(cancellationToken).ConfigureAwait(false),
            (7, 37) => await OnProgramCommandAsync(transaction.Message, 38, cancellationToken).ConfigureAwait(false),
            (7, 41) => await OnProgramCommandAsync(transaction.Message, 42, cancellationToken).ConfigureAwait(false),
            (7, 43) => await OnProgramCommandCancelAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (10, 3) => await OnTerminalDisplayAsync(transaction.Message, multiBlock: false, cancellationToken).ConfigureAwait(false),
            (10, 5) => await OnTerminalDisplayAsync(transaction.Message, multiBlock: true, cancellationToken).ConfigureAwait(false),
            (10, 9) => await OnBroadcastAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            _ => null,
        };

        if (reply is null)
        {
            _logger.LogWarning("S{S}F{F} reached the GEM handler with nothing to answer it.", transaction.S, transaction.F);
            return;
        }

        using (reply)
        {
            if (transaction.ReplyExpected)
            {
                await transaction.ReplyAsync(reply, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Stops the retry timer and releases what this object owns.</summary>
    /// <returns>A completed task.</returns>
    /// <remarks>The connection is not owned here, and is not disposed.</remarks>
    public ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return ValueTask.CompletedTask;
        }

        _disposed = true;
        _connection.StateChanged -= OnConnectionStateChanged;
        StopRetry();

        // Traces hold a timer each and a part-filled group of pooled items, so they are released
        // rather than left to a finalizer that items do not have.
        CancelAllTraces("the equipment was disposed");

        _events.Writer.TryComplete();

        return ValueTask.CompletedTask;
    }

    // ----------------------------------------------------------------- establishing

    private void OnConnectionStateChanged(object? sender, HsmsConnectionStateChangedEventArgs e)
    {
        // Raised on the connection's actor loop. Nothing slow may happen here, so the work is
        // posted to this object's own loop and the connection carries on.
        if (e.Current == HsmsConnectionState.Selected)
        {
            _events.Writer.TryWrite(LinkEvent.Selected);
        }
        else if (e.Previous == HsmsConnectionState.Selected)
        {
            _events.Writer.TryWrite(LinkEvent.Deselected);
        }
    }

    private async ValueTask EstablishAsync(CancellationToken cancellationToken)
    {
        StopRetry();

        if (!_options.CommunicationEnabled)
        {
            SetCommunication(GemCommunicationState.Disabled, "communication is disabled by configuration");
            return;
        }

        if (!_connection.IsSelected)
        {
            SetCommunication(GemCommunicationState.WaitingToRetry, "no link");
            return;
        }

        if (IsCommunicating)
        {
            return;
        }

        SetCommunication(GemCommunicationState.WaitingForAcknowledge, "S1F13 sent");

        try
        {
            using var request = new SecsMessage(1, 13, replyExpected: true)
            {
                Name = "EstablishCommunicationsRequest",
                Item = Identity(),
            };

            using var response = await _connection.SendAsync(request, cancellationToken).ConfigureAwait(false);
            var commack = FirstByte(response.Item);

            if (commack == (byte)GemCommunicationAcknowledgement.Accepted)
            {
                OnCommunicating("S1F14 COMMACK=0");
                return;
            }

            _logger.LogInformation("The host denied S1F13 with COMMACK={Commack}; retrying in {Interval}.", commack, _options.EstablishCommunicationsRetryInterval);
            ArmRetry("the host denied S1F13");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (SecsException ex)
        {
            _logger.LogInformation(ex, "S1F13 did not complete; retrying in {Interval}.", _options.EstablishCommunicationsRetryInterval);
            ArmRetry("S1F13 did not complete");
        }
    }

    private void OnCommunicating(string reason)
    {
        // A second S1F13 on an established conversation changes nothing. E30 lets either side ask
        // at any time, and a host that asks again has not said anything about its report
        // definitions - so re-running this would reset the model underneath a host that had
        // already configured it, and flap the control state on the way through.
        if (IsCommunicating)
        {
            return;
        }

        if (_options.ResetLinkStateOnDisconnect)
        {
            // A host that has just reconnected has not re-sent its report definitions, and E30
            // never promised they survived. Starting from the configured defaults is the only
            // state both sides can agree on without asking.
            Model.Reset();

            // A trace is host configuration too, and the same argument applies with more force: a
            // trace the host has forgotten about would keep sampling and keep reporting, and the
            // host would have no TRID to cancel it with.
            CancelAllTraces("the host re-established communications");

            // Model.Reset has already dropped the limits, and a side is only good for the limit it
            // was measured against. This is so that they do not pile up.
            _sides.Clear();
        }

        SetCommunication(GemCommunicationState.Communicating, reason);

        if (_options.DefaultControlState != GemControlState.EquipmentOffline)
        {
            GoOnline(_options.DefaultControlState == GemControlState.OnlineRemote);
        }
    }

    private void OnLinkLost()
    {
        StopRetry();
        SetCommunication(
            _options.CommunicationEnabled ? GemCommunicationState.WaitingToRetry : GemCommunicationState.Disabled,
            "the link is no longer selected");

        // Off-line, because there is nobody to be on-line to. Not HostOffline: the host did not
        // ask for this, and conflating the two loses the only information an operator has about why.
        SetControl(GemControlState.EquipmentOffline, "the link went down");
    }

    private void ArmRetry(string reason)
    {
        SetCommunication(GemCommunicationState.WaitingToRetry, reason);

        StopRetry();
        _retry = _timeProvider.CreateTimer(
            static state => ((GemEquipment)state!)._events.Writer.TryWrite(LinkEvent.RetryDue),
            this,
            _options.EstablishCommunicationsRetryInterval,
            Timeout.InfiniteTimeSpan);
    }

    private void StopRetry()
    {
        _retry?.Dispose();
        _retry = null;
    }

    private void SetCommunication(GemCommunicationState state, string? reason)
    {
        GemCommunicationState previous;

        lock (_gate)
        {
            previous = _communication;

            if (previous == state)
            {
                return;
            }

            _communication = state;
        }

        _logger.LogInformation("Communication state {Previous} -> {Current} ({Reason}).", previous, state, reason);
        CommunicationStateChanged?.Invoke(this, new GemCommunicationStateChangedEventArgs(previous, state, reason));
    }

    private void SetControl(GemControlState state, string? reason)
    {
        GemControlState previous;

        lock (_gate)
        {
            previous = _control;

            if (previous == state)
            {
                return;
            }

            _control = state;
        }

        _logger.LogInformation("Control state {Previous} -> {Current} ({Reason}).", previous, state, reason);
        ControlStateChanged?.Invoke(this, new GemControlStateChangedEventArgs(previous, state, reason));
    }

    // ----------------------------------------------------------------- inbound, stream 1

    private SecsMessage OnAreYouThere() => new(1, 2, replyExpected: false)
    {
        Name = "OnLineData",

        // E30 is specific about this: off-line equipment answers S1F1 with a zero-length list
        // rather than its identity. It is how a host learns the machine is alive but not available
        // without having to ask a second question.
        Item = _control == GemControlState.EquipmentOffline || _control == GemControlState.HostOffline
            ? SecsItem.L()
            : Identity(),
    };

    private SecsMessage OnMaterialTransferStatus()
    {
        var status = AnswerMaterialTransferStatus();

        // Exactly two items, always, and in the row's order. A null from a delegate somebody wrote
        // badly becomes an empty string rather than an exception: the reply has to go out, because
        // S1F9 expects one and there is no code in S1F10 to carry a complaint.
        return new SecsMessage(1, 10, replyExpected: false)
        {
            Name = "MaterialTransferStatusData",
            Item = SecsItem.L(
                SecsItem.A(status.InputPort ?? string.Empty).Named("TSIP"),
                SecsItem.A(status.OutputPort ?? string.Empty).Named("TSOP")),
        };
    }

    private SecsMessage OnEstablishCommunications()
    {
        // Whether to accept depends only on configuration, so the answer can be given here. The
        // transition is posted to this object's loop instead of applied here, because this handler
        // runs on the connection's dispatch loop while the equipment's own S1F13 may still be in
        // flight on the GEM loop - and two writers to the communication state is exactly how an
        // established conversation gets overwritten with WaitingToRetry a moment later.
        var accepted = _options.CommunicationEnabled;

        if (accepted)
        {
            _events.Writer.TryWrite(LinkEvent.HostEstablished);
        }

        return new SecsMessage(1, 14, replyExpected: false)
        {
            Name = "EstablishCommunicationsRequestAcknowledge",
            Item = SecsItem.L(
                SecsItem.B(accepted
                    ? (byte)GemCommunicationAcknowledgement.Accepted
                    : (byte)GemCommunicationAcknowledgement.Denied).Named("COMMACK"),
                accepted ? Identity() : SecsItem.L()),
        };
    }

    private SecsMessage OnRequestOffline()
    {
        SetControl(GemControlState.HostOffline, "S1F15 from the host");

        return new SecsMessage(1, 16, replyExpected: false)
        {
            Name = "OffLineAcknowledge",
            Item = SecsItem.B((byte)GemOfflineAcknowledgement.Acknowledged).Named("OFLACK"),
        };
    }

    private SecsMessage OnRequestOnline()
    {
        GemOnlineAcknowledgement onlack;

        if (_control is GemControlState.OnlineLocal or GemControlState.OnlineRemote)
        {
            onlack = GemOnlineAcknowledgement.AlreadyOnline;
        }
        else if (!IsCommunicating || _control == GemControlState.EquipmentOffline)
        {
            // The equipment's own off-line is not the host's to overrule. E30 gives it ONLACK 1
            // for exactly this, and answering 0 would promise a transition that is not going to
            // happen.
            onlack = GemOnlineAcknowledgement.Refused;
        }
        else
        {
            GoOnline(_options.DefaultControlState != GemControlState.OnlineLocal);
            onlack = GemOnlineAcknowledgement.Accepted;
        }

        return new SecsMessage(1, 18, replyExpected: false)
        {
            Name = "OnLineAcknowledge",
            Item = SecsItem.B((byte)onlack).Named("ONLACK"),
        };
    }

    private SecsMessage OnStatusRequest(SecsMessage request)
    {
        var requested = ReadIdList(request.Item);
        var values = new List<SecsItem>();

        if (requested.Count == 0)
        {
            foreach (var variable in Model.Variables.Values.Where(v => v.Kind == GemVariableKind.Status).OrderBy(v => v.Id))
            {
                values.Add(variable.Read().Named(variable.Name));
            }
        }
        else
        {
            foreach (var id in requested)
            {
                // E5 says an unknown identifier is answered with a zero-length item in its place,
                // which keeps the reply positionally aligned with the request. Dropping it instead
                // would silently shift every later value by one.
                values.Add(
                    id is { } known
                    && known <= uint.MaxValue
                    && Model.Variables.TryGetValue((uint)known, out var variable)
                    && variable.Kind == GemVariableKind.Status
                        ? variable.Read().Named(variable.Name)
                        : SecsItem.L());
            }
        }

        return new SecsMessage(1, 4, replyExpected: false)
        {
            Name = "SelectedEquipmentStatusData",
            Item = SecsItem.L(values),
        };
    }

    // ----------------------------------------------------------------- inbound, stream 2

    private SecsMessage OnConstantRequest(SecsMessage request)
    {
        var requested = ReadIdList(request.Item);
        var values = new List<SecsItem>();

        if (requested.Count == 0)
        {
            foreach (var constant in Model.Constants.Values.OrderBy(c => c.Id))
            {
                values.Add(constant.Read().Named(constant.Name));
            }
        }
        else
        {
            foreach (var id in requested)
            {
                values.Add(
                    id is { } known && known <= uint.MaxValue && Model.Constants.TryGetValue((uint)known, out var constant)
                        ? constant.Read().Named(constant.Name)
                        : SecsItem.L());
            }
        }

        return new SecsMessage(2, 14, replyExpected: false)
        {
            Name = "EquipmentConstantData",
            Item = SecsItem.L(values),
        };
    }

    private SecsMessage OnNewConstants(SecsMessage request)
    {
        var eac = GemEquipmentConstantAcknowledgement.Accepted;
        List<(GemEquipmentConstant Constant, SecsItem Value)> pending = [];

        if (request.Item is not { IsList: true } body)
        {
            eac = GemEquipmentConstantAcknowledgement.UnknownConstant;
        }
        else
        {
            foreach (var pair in body.Items)
            {
                if (!pair.IsList || pair.Count != 2 || !TryReadId(pair[0], out var id) || id > uint.MaxValue)
                {
                    eac = GemEquipmentConstantAcknowledgement.UnknownConstant;
                    break;
                }

                if (!Model.Constants.TryGetValue((uint)id, out var constant) || !constant.IsWritable)
                {
                    eac = GemEquipmentConstantAcknowledgement.UnknownConstant;
                    break;
                }

                pending.Add((constant, pair[1]));
            }
        }

        // Existence and writability are checked for the whole batch before anything is applied, so
        // EAC 1 means nothing changed. A value the equipment then refuses is EAC 3, and the writes
        // that already succeeded stand - E30 promises atomicity for neither, and pretending
        // otherwise would need a rollback only the application could implement.
        if (eac == GemEquipmentConstantAcknowledgement.Accepted)
        {
            foreach (var (constant, value) in pending)
            {
                if (!constant.Write!(value))
                {
                    eac = GemEquipmentConstantAcknowledgement.OutOfRange;
                    break;
                }
            }
        }

        return new SecsMessage(2, 16, replyExpected: false)
        {
            Name = "NewEquipmentConstantAcknowledge",
            Item = SecsItem.B((byte)eac).Named("EAC"),
        };
    }

    private SecsMessage OnTimeRequest() => new(2, 18, replyExpected: false)
    {
        Name = "DateAndTimeData",
        Item = SecsItem.A(Now.ToString("yyyyMMddHHmmssff", CultureInfo.InvariantCulture)).Named("TIME"),
    };

    private SecsMessage OnTimeSet(SecsMessage request)
    {
        var tiack = GemTimeAcknowledgement.Error;

        if (_options.AcceptHostClockSet
            && request.Item is { } item
            && item.Format.IsText()
            && TryParseTimestamp(item.GetString(), out var requested))
        {
            // An offset, not a clock change. See the remarks on GemOptions.AcceptHostClockSet.
            _clockOffset = requested - _timeProvider.GetUtcNow().UtcDateTime;
            tiack = GemTimeAcknowledgement.Accepted;
        }

        return new SecsMessage(2, 32, replyExpected: false)
        {
            Name = "DateAndTimeSetAcknowledge",
            Item = SecsItem.B((byte)tiack).Named("TIACK"),
        };
    }

    private SecsMessage OnDefineReport(SecsMessage request)
    {
        var drack = GemDefineReportAcknowledgement.InvalidFormat;

        if (TryReadDataIdList(request.Item, out var entries))
        {
            List<(uint, IReadOnlyList<uint>)> definitions = [];
            var wellFormed = true;

            foreach (var entry in entries)
            {
                if (!entry.IsList || entry.Count != 2 || !TryReadId(entry[0], out var reportId) || reportId > uint.MaxValue)
                {
                    wellFormed = false;
                    break;
                }

                // An element that is not a VID refuses the message rather than shortening the list:
                // a definition with no variables deletes the report, so a list of one unreadable
                // VID used to delete exactly the report the host was defining.
                if (!TryNarrowIds(ReadIdList(entry[1]), out var variables, out var unreadable))
                {
                    drack = unreadable
                        ? GemDefineReportAcknowledgement.InvalidFormat
                        : GemDefineReportAcknowledgement.UnknownVariable;
                    wellFormed = false;
                    break;
                }

                definitions.Add(((uint)reportId, variables));
            }

            if (wellFormed)
            {
                drack = Model.DefineReports(definitions);
            }
        }

        return new SecsMessage(2, 34, replyExpected: false)
        {
            Name = "DefineReportAcknowledge",
            Item = SecsItem.B((byte)drack).Named("DRACK"),
        };
    }

    private SecsMessage OnLinkEventReport(SecsMessage request)
    {
        var lrack = GemLinkReportAcknowledgement.InvalidFormat;

        if (TryReadDataIdList(request.Item, out var entries))
        {
            List<(uint, IReadOnlyList<uint>)> links = [];
            var wellFormed = true;

            foreach (var entry in entries)
            {
                if (!entry.IsList || entry.Count != 2 || !TryReadId(entry[0], out var eventId) || eventId > uint.MaxValue)
                {
                    wellFormed = false;
                    break;
                }

                // The same refusal S2F33 makes, for the same reason one step along: a link with no
                // reports unlinks every report from the event.
                if (!TryNarrowIds(ReadIdList(entry[1]), out var reports, out var unreadable))
                {
                    lrack = unreadable
                        ? GemLinkReportAcknowledgement.InvalidFormat
                        : GemLinkReportAcknowledgement.UnknownReport;
                    wellFormed = false;
                    break;
                }

                links.Add(((uint)eventId, reports));
            }

            if (wellFormed)
            {
                lrack = Model.LinkEventReports(links);
            }
        }

        return new SecsMessage(2, 36, replyExpected: false)
        {
            Name = "LinkEventReportAcknowledge",
            Item = SecsItem.B((byte)lrack).Named("LRACK"),
        };
    }

    /// <summary>Answers S6F29 by turning the notification form on or off for one event.</summary>
    /// <param name="request">S6F29: NRED and a CEID.</param>
    /// <returns>S6F30 carrying ACKC6.</returns>
    /// <remarks>
    /// <para>
    /// The row this library refused for several chapters, and the reason it gave was that
    /// <c>NRED</c> is undefined and is the flag the row exists to carry. The second half is true
    /// and the first does not follow: <c>NRED</c> stands where <c>CEED</c> stands at S6F29's
    /// sibling S2F37 - the same two items in the same order, travelling the same way, and S2F37 is
    /// served here - and <c>CEED</c> is a defined <c>BOOLEAN</c>. So the format comes off the row,
    /// which is what stream 8 did for <c>CPBODY</c>, and a boolean needs no code table to be told
    /// from its opposite.
    /// </para>
    /// <para>
    /// <strong>One event, and an undeclared one is refused.</strong> <c>ACKC6</c> has a single
    /// refusal code, so S6F30 cannot say which of the two things went wrong - a body that made no
    /// sense or a CEID this machine does not hold - and both arrive as
    /// <see cref="GemReportAcknowledgement.Error"/>. That is the item's limit and not a choice
    /// here: four rows of this stream answer with it and it has named nothing but accepted since
    /// the reference was written.
    /// </para>
    /// </remarks>
    private SecsMessage OnEnableNotificationReport(SecsMessage request)
    {
        var ackc6 = GemReportAcknowledgement.Error;

        if (request.Item is { IsList: true, Count: 2 } body)
        {
            var notifying = body[0].FirstValueOrDefault<bool>();

            if (TryReadSingleId(body[1], out var eventId))
            {
                ackc6 = Model.SetEventNotifying(eventId, notifying);
            }
        }

        return new SecsMessage(6, 30, replyExpected: false)
        {
            Name = "EnableDisableNotificationReportAcknowledge",
            Item = SecsItem.B((byte)ackc6).Named("ACKC6"),
        };
    }

    private SecsMessage OnEnableEvent(SecsMessage request)
    {
        var erack = GemEnableEventAcknowledgement.UnknownEvent;

        if (request.Item is { IsList: true, Count: 2 } body)
        {
            var enabled = body[0].FirstValueOrDefault<bool>();

            // ERACK's one refusal for an element that is not a CEID as well as for one no U4
            // holds. Dropping it instead is what made a list of one unreadable CEID switch every
            // event on the machine, since the empty list is E30's "all of them".
            erack = TryNarrowIds(ReadIdList(body[1]), out var ids, out _)
                ? Model.SetEventsEnabled(ids, enabled)
                : GemEnableEventAcknowledgement.UnknownEvent;
        }

        return new SecsMessage(2, 38, replyExpected: false)
        {
            Name = "EnableDisableEventReportAcknowledge",
            Item = SecsItem.B((byte)erack).Named("ERACK"),
        };
    }

    private async ValueTask<SecsMessage> OnHostCommandAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        var hcack = GemHostCommandAcknowledgement.InvalidCommand;
        List<SecsItem> faults = [];

        if (request.Item is { IsList: true, Count: 2 } body && body[0].Format.IsText())
        {
            var name = body[0].GetString().TrimEnd();

            if (!Model.RemoteCommands.TryGetValue(name, out var command))
            {
                hcack = GemHostCommandAcknowledgement.InvalidCommand;
            }
            else if (command.RequiresRemoteControl && _control != GemControlState.OnlineRemote)
            {
                // The control state is the whole point of E30's control model: a command that
                // changes what the machine does is refused unless the host is actually in charge.
                hcack = GemHostCommandAcknowledgement.CannotPerformNow;
            }
            else if (!TryReadCommandParameters(body[1], out var parameters, out var parameterFaults))
            {
                // A list of n parameters is n. A pair this end cannot read used to be skipped, so
                // the handler ran the command with fewer parameters than the host sent and the
                // reply could say it was performed. HCACK 3 is the row's own code for it, and the
                // list names each parameter that could be named - nothing has run.
                hcack = GemHostCommandAcknowledgement.InvalidParameter;
                faults = parameterFaults;
            }
            else
            {
                var context = new GemRemoteCommandContext(name, parameters);

                try
                {
                    hcack = await command.Handler(context, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // A handler that throws is a bug in the application, not a reason to drop the
                    // link. The host is told the command could not be performed and the link
                    // carries on serving everything else.
                    _logger.LogError(ex, "The handler for remote command '{Command}' threw.", name);
                    hcack = GemHostCommandAcknowledgement.CannotPerformNow;
                }
            }
        }

        return new SecsMessage(2, 42, replyExpected: false)
        {
            Name = "HostCommandAcknowledge",
            Item = SecsItem.L(
                SecsItem.B((byte)hcack).Named("HCACK"),
                SecsItem.L(faults)),
        };
    }

    // ----------------------------------------------------------------- inbound, stream 5

    private SecsMessage OnEnableAlarm(SecsMessage request)
    {
        var ackc5 = GemAlarmAcknowledgement.Error;

        if (request.Item is { IsList: true, Count: 2 } body)
        {
            // Both encodings, on purpose. E5 types ALED as B[1] with bit 8 meaning enable, while
            // this layer's own tests have always sent a BOOLEAN - and reading a binary item as
            // <bool> happens to work, because the typed accessor reinterprets the byte and 0x80 is
            // not zero. Happening to work is not the same as being read, and a host that sent the
            // conformant encoding deserves better than an accident.
            var enabled = body[0].Format == SecsFormat.Boolean
                ? body[0].FirstValueOrDefault<bool>()
                : (body[0].FirstValueOrDefault<byte>() & 0x80) != 0;

            // A zero-length ALID means "every alarm", and so does an explicit zero.
            var alarmId = body[1].Count == 0
                ? 0UL
                : TryReadId(body[1], out var id) ? id : ulong.MaxValue;

            if (alarmId != ulong.MaxValue)
            {
                ackc5 = Model.SetAlarmEnabled(alarmId, enabled);
            }
        }

        return new SecsMessage(5, 4, replyExpected: false)
        {
            Name = "EnableDisableAlarmAcknowledge",
            Item = SecsItem.B((byte)ackc5).Named("ACKC5"),
        };
    }

    // ----------------------------------------------------------------- inbound, stream 7

    // ----------------------------------------------------------------- stream 2, service programs

    private async ValueTask<SecsMessage?> OnServiceProgramInquireAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (_servicePrograms is null)
        {
            return null;
        }

        // DuplicateOrInvalid for a body this end could not read, which is the one code GRANT has
        // that GRANT6 has not - "Duplicate identifier / invalid" - and the only one of the four
        // that fits a malformed inquire.
        var grant = GemGrant.DuplicateOrInvalid;
        string? granted = null;

        if (request.Item is { IsList: true, Count: 2 } body
            && GemItems.TryReadText(body[0], out var spid)
            && TryReadId(body[1], out var length))
        {
            // A length no int holds is NoSpace without asking the store, whose limit is an int: a
            // smaller length would be a grant for a program no store behind this interface can
            // hold.
            grant = length > int.MaxValue
                ? GemGrant.NoSpace
                : await _servicePrograms
                    .InquireAsync(spid, (int)length, cancellationToken)
                    .ConfigureAwait(false);

            granted = grant == GemGrant.Accepted ? spid : null;
        }

        // The identifier the S2F3 after this one will be filed under, because that row carries
        // none of its own. A refused inquire leaves nothing granted, so the send that followed it
        // would have nowhere to go - which is the refusal doing its job. That holds for an inquire
        // this end could not read as well: the send after it answers THIS inquire, and filing it
        // under the one an earlier inquire was granted would store it as a program the host
        // did not name.
        Interlocked.Exchange(ref _grantedServiceProgram, granted);

        return new SecsMessage(2, 2, replyExpected: false)
        {
            Name = "ServiceProgramLoadGrant",
            Item = SecsItem.B((byte)grant).Named("GRANT"),
        };
    }

    private async ValueTask<SecsMessage?> OnServiceProgramSendAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (_servicePrograms is null)
        {
            return null;
        }

        var acknowledgement = GemServiceProgramAcknowledgement.Error;

        // Consumed, not peeked: one send per inquire, because the handshake is per transfer. A
        // second S2F3 with no second S2F1 is refused.
        var granted = Interlocked.Exchange(ref _grantedServiceProgram, null);

        if (granted is null)
        {
            _logger.LogWarning(
                "S2F3 arrived with no S2F1 granted before it, so there was no SPID to file the program under.");
        }
        else if (request.Item is { Format: SecsFormat.Binary, Count: > 0 } body)
        {
            // An empty program is refused: S2F6 has nothing but a zero-length SPD to say "no such
            // program" with, so one that was stored could never be told from one that was not.
            acknowledgement = await _servicePrograms
                .SaveAsync(granted, body.GetMemory<byte>(), cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            _logger.LogWarning("S2F3 did not carry a program: an SPD is one or more bytes of binary.");
        }

        return new SecsMessage(2, 4, replyExpected: false)
        {
            Name = "ServiceProgramSendAcknowledge",
            Item = SecsItem.B((byte)acknowledgement).Named("SPAACK"),
        };
    }

    private async ValueTask<SecsMessage?> OnServiceProgramRequestAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (_servicePrograms is null)
        {
            return null;
        }

        var program = request.Item is { } item && GemItems.TryReadText(item, out var id)
            ? await _servicePrograms
                .LoadAsync(id, cancellationToken)
                .ConfigureAwait(false)
            : null;

        return new SecsMessage(2, 6, replyExpected: false)
        {
            Name = "ServiceProgramData",

            // A zero-length SPD for "no such program", inside the format the row declares.
            Item = SecsItem.B(program is { } bytes ? bytes.ToArray() : []).Named("SPD"),
        };
    }

    private async ValueTask<SecsMessage?> OnServiceProgramRunAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (_servicePrograms is null)
        {
            return null;
        }

        var acknowledgement = GemServiceProgramRunAcknowledgement.InvalidData;

        if (request.Item is { } item && GemItems.TryReadText(item, out var id))
        {
            acknowledgement = await _servicePrograms
                .RunAsync(id, cancellationToken)
                .ConfigureAwait(false);
        }

        return new SecsMessage(2, 8, replyExpected: false)
        {
            Name = "ServiceProgramRunAcknowledge",
            Item = SecsItem.B((byte)acknowledgement).Named("CSAACK"),
        };
    }

    private async ValueTask<SecsMessage?> OnServiceProgramResultsAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (_servicePrograms is null)
        {
            return null;
        }

        var results = request.Item is { } item && GemItems.TryReadText(item, out var id)
            ? await _servicePrograms
                .ResultsAsync(id, cancellationToken)
                .ConfigureAwait(false)
            : null;

        return new SecsMessage(2, 10, replyExpected: false)
        {
            Name = "ServiceProgramResultsData",
            Item = (results ?? SecsItem.A(string.Empty)).Named("SPR"),
        };
    }

    private async ValueTask<SecsMessage?> OnServiceProgramDirectoryAsync(CancellationToken cancellationToken)
    {
        if (_servicePrograms is null)
        {
            return null;
        }

        var ids = await _servicePrograms.ListAsync(cancellationToken).ConfigureAwait(false);
        var entries = new SecsItem[ids.Count];

        for (var i = 0; i < ids.Count; i++)
        {
            entries[i] = SecsItem.A(ids[i]).Named("SPID");
        }

        return new SecsMessage(2, 12, replyExpected: false)
        {
            Name = "ServiceProgramDirectoryData",
            Item = SecsItem.L(entries),
        };
    }

    // ----------------------------------------------------------------- stream 2, the three singles

    private SecsMessage OnInitiateProcessing(SecsMessage request)
    {
        var acknowledgement = GemRemoteCommandAcknowledgement.CannotPerformNow;

        if (ReadProcessingRequest(request.Item) is { } asked)
        {
            acknowledgement = AnswerInitiateProcessing(asked);
        }
        else
        {
            _logger.LogWarning("S2F27 did not carry a LOC, a PPID and a list of MIDs this end can read, so nothing was started.");
        }

        return new SecsMessage(2, 28, replyExpected: false)
        {
            Name = "InitiateProcessingAcknowledge",
            Item = SecsItem.U1((byte)acknowledgement).Named("CMDA"),
        };
    }

    /// <summary>Reads S2F27, or answers null for one with a field that cannot be read.</summary>
    /// <remarks>
    /// All of it or nothing. A MID left out is a wafer the host thinks is being processed.
    /// </remarks>
    private static GemProcessingRequest? ReadProcessingRequest(SecsItem? body)
    {
        if (body is not { IsList: true, Count: 3 } || !body[2].IsList || !GemItems.TryReadText(body[1], out var program))
        {
            return null;
        }

        byte? location = null;

        if (body[0].Count > 0)
        {
            if (body[0].Count != 1 || !GemItems.TryReadCode(body[0], out var read))
            {
                return null;
            }

            location = read;
        }

        List<string> materials = [];

        foreach (var item in body[2].Items)
        {
            if (!GemItems.TryReadText(item, out var material))
            {
                return null;
            }

            materials.Add(material);
        }

        return new GemProcessingRequest(location, program, materials);
    }

    private SecsMessage OnMultiBlockInquireRequest(SecsMessage request)
    {
        var grant = GemGrant.DuplicateOrInvalid;

        if (request.Item is { IsList: true, Count: 2 } body
            && GemItems.TryReadU4(body[0], out var dataId)
            && TryReadId(body[1], out var length))
        {
            // DATAID is matched - it names the message the grant is for - so one no U4 holds is
            // refused as unreadable. DATALENGTH is only ordered against the room an application
            // has, and a length no U4 holds is more than the delegate can even be told: NoSpace,
            // where a clamp would ask a default that grants everything about a smaller message.
            grant = length > uint.MaxValue
                ? GemGrant.NoSpace
                : AnswerMultiBlockInquiry(dataId, (uint)length);
        }

        return new SecsMessage(2, 40, replyExpected: false)
        {
            Name = "MultiBlockGrant",
            Item = SecsItem.B((byte)grant).Named("GRANT"),
        };
    }

    /// <summary>Answers S2F43, which says what to spool, all of it at once.</summary>
    /// <remarks>
    /// <para>
    /// The message is the whole selection: a stream it does not name is not spooled, so an empty one
    /// turns spooling off. A stream named without functions is spooled whole. An equipment maker's
    /// GEM manual prints those rules, and the item's own table bears them out - the first thing
    /// <c>STRACK</c> can say is that spooling is not <em>allowed</em> for a stream.
    /// </para>
    /// <para>
    /// One stream in error refuses the message, and the selection before it stands. That is the
    /// reading of <c>RSPACK</c> 1, "rejected", and it leaves a host knowing what is in force.
    /// </para>
    /// </remarks>
    private SecsMessage? OnSpoolSelection(SecsMessage request)
    {
        if (_spool is null)
        {
            return null;
        }

        HashSet<(byte Stream, byte Function)> selected = [];
        List<SecsItem> errors = [];
        var readable = request.Item is { IsList: true };

        foreach (var entry in readable ? request.Item!.Items : [])
        {
            var named = entry.IsList ? entry.Count > 0 ? entry[0] : null : entry;

            if (!GemItems.TryReadCode(named, out var stream))
            {
                // There is no stream to say anything about, and S2F44 has no place for that. RSPACK
                // 1 is still the whole of the answer that matters: nothing was changed.
                readable = false;
                continue;
            }

            if (!SpoolableMessages.Any(message => message.Stream == stream))
            {
                // The streams this class speaks and never spools, apart from the ones it does not
                // speak. A stream another package answers on this link is of the second kind here.
                errors.Add(StreamError(
                    stream,
                    stream is 1 or 2 or 7 or 9 or 10
                        ? GemSpoolStreamAcknowledgement.NotAllowed
                        : GemSpoolStreamAcknowledgement.UnknownStream,
                    []));

                continue;
            }

            if (entry is not { IsList: true, Count: 2 } || !entry[1].IsList)
            {
                errors.Add(StreamError(stream, GemSpoolStreamAcknowledgement.UnknownFunction, []));
                continue;
            }

            if (entry[1].Count == 0)
            {
                selected.UnionWith(SpoolableMessages.Where(message => message.Stream == stream));
                continue;
            }

            List<byte?> wrong = [];
            var reason = GemSpoolStreamAcknowledgement.SecondaryFunction;

            foreach (var item in entry[1].Items)
            {
                if (GemItems.TryReadCode(item, out var function) && SpoolableMessages.Contains((stream, function)))
                {
                    selected.Add((stream, function));
                    continue;
                }

                // One STRACK for the stream and possibly two kinds of fault under it: a reply is
                // named as such only when every function in error is one.
                byte? read = GemItems.TryReadCode(item, out function) ? function : null;

                if (read is not { } code || code == 0 || code % 2 != 0)
                {
                    reason = GemSpoolStreamAcknowledgement.UnknownFunction;
                }

                wrong.Add(read);
            }

            if (wrong.Count > 0)
            {
                errors.Add(StreamError(stream, reason, wrong));
            }
        }

        var accepted = readable && errors.Count == 0;

        if (accepted)
        {
            _spooled = selected.ToFrozenSet();
            _logger.LogInformation("A host selected {Count} message(s) for spooling.", selected.Count);
        }
        else
        {
            _logger.LogWarning(
                "S2F43 was refused with {Count} stream(s) in error, and the messages selected for spooling are unchanged.",
                errors.Count);
        }

        return new SecsMessage(2, 44, replyExpected: false)
        {
            Name = "ResetSpoolingAcknowledge",
            Item = SecsItem.L(
                SecsItem.B((byte)(accepted
                    ? GemSpoolSelectionAcknowledgement.Accepted
                    : GemSpoolSelectionAcknowledgement.Rejected)).Named("RSPACK"),
                SecsItem.L(errors)),
        };

        static SecsItem StreamError(byte stream, GemSpoolStreamAcknowledgement reason, List<byte?> functions)
            => SecsItem.L(
                SecsItem.U1(stream).Named("STRID"),
                SecsItem.B((byte)reason).Named("STRACK"),
                SecsItem.L([.. functions.Select(static function =>
                    (function is { } code ? SecsItem.U1(code) : SecsItem.U1()).Named("FCNID"))]));
    }

    private async ValueTask<SecsMessage?> OnProgramInquireAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (_programs is null)
        {
            return null;
        }

        var grant = GemProcessProgramGrant.InvalidId;

        if (request.Item is { IsList: true, Count: 2 } body
            && body[0].Format.IsText()
            && TryReadId(body[1], out var length))
        {
            // A length no int holds is NoSpace without asking the store, whose limit is an int:
            // clamped, it was a smaller length, and a store whose limit is int.MaxValue granted it.
            grant = length > int.MaxValue
                ? GemProcessProgramGrant.NoSpace
                : await _programs
                    .InquireAsync(body[0].GetString().TrimEnd(), (int)length, cancellationToken)
                    .ConfigureAwait(false);
        }

        return new SecsMessage(7, 2, replyExpected: false)
        {
            Name = "ProcessProgramLoadGrant",
            Item = SecsItem.B((byte)grant).Named("PPGNT"),
        };
    }

    private async ValueTask<SecsMessage?> OnProgramSendAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (_programs is null)
        {
            return null;
        }

        // ACKC7 has no "the body made no sense" code, and LengthError is the closest honest answer
        // for one this stack could not read at all.
        var acknowledgement = GemProcessProgramAcknowledgement.LengthError;

        // The binary check is part of the guard, not a fallback to an empty body. Handing the store
        // `default` for a PPBODY that arrived as text would save a program of zero bytes and answer
        // ACKC7 0 - telling the host its recipe landed when what landed was nothing.
        if (request.Item is { IsList: true, Count: 2 } body
            && body[0].Format.IsText()
            && body[1].Format == SecsFormat.Binary)
        {
            // GetMemory rather than a copy: the store decides what to keep, and most of them will
            // write straight to disk. The memory is only valid for the length of this call, which
            // is why IGemProcessProgramStore says so.
            acknowledgement = await _programs
                .SaveAsync(body[0].GetString().TrimEnd(), body[1].GetMemory<byte>(), cancellationToken)
                .ConfigureAwait(false);
        }

        return new SecsMessage(7, 4, replyExpected: false)
        {
            Name = "ProcessProgramAcknowledge",
            Item = SecsItem.B((byte)acknowledgement).Named("ACKC7"),
        };
    }

    private async ValueTask<SecsMessage?> OnProgramRequestAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (_programs is null)
        {
            return null;
        }

        var id = request.Item is { } item && item.Format.IsText() ? item.GetString().TrimEnd() : string.Empty;
        var body = id.Length == 0
            ? null
            : await _programs.LoadAsync(id, cancellationToken).ConfigureAwait(false);

        return new SecsMessage(7, 6, replyExpected: false)
        {
            Name = "ProcessProgramData",

            // A zero-length list for "no such program". E5 has no acknowledgement code in S7F6 to
            // carry a refusal, so the empty body is the refusal.
            Item = body is null
                ? SecsItem.L()
                : SecsItem.L(
                    SecsItem.A(id).Named("PPID"),
                    SecsItem.B(body.Value.ToArray()).Named("PPBODY")),
        };
    }

    private async ValueTask<SecsMessage?> OnProgramDeleteAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        // Either store is enough. S7F17 is not per-format - a host deleting RECIPE-7 means the
        // program, not the flavour it was transferred in - so this answers as long as the equipment
        // keeps process programs at all.
        if (_programs is null && _formatted is null)
        {
            return null;
        }

        // A body that is not a list of text deletes nothing: LengthError, the code S7F3 answers
        // for a body this stack could not read, because ACKC7 has none closer.
        if (ReadTextList(request.Item) is not { } ids)
        {
            return new SecsMessage(7, 18, replyExpected: false)
            {
                Name = "DeleteProcessProgramAcknowledge",
                Item = SecsItem.B((byte)GemProcessProgramAcknowledgement.LengthError).Named("ACKC7"),
            };
        }

        // An empty list means every program. E5 is explicit about that, and it is the one place
        // where answering the literal request would do far less than the host asked for - so it
        // is the host's own zero-length list and nothing else. An empty PPID inside a list of one
        // names a program, one nobody has, and is answered NotFound by the stores that ship here.
        var acknowledgement = ids.Count == 0
            ? await DeleteEveryProgramAsync(cancellationToken).ConfigureAwait(false)
            : GemProcessProgramAcknowledgement.Accepted;

        foreach (var id in ids)
        {
            var result = await DeleteProgramAsync(id, cancellationToken).ConfigureAwait(false);

            if (result != GemProcessProgramAcknowledgement.Accepted)
            {
                acknowledgement = result;
            }
        }

        return new SecsMessage(7, 18, replyExpected: false)
        {
            Name = "DeleteProcessProgramAcknowledge",
            Item = SecsItem.B((byte)acknowledgement).Named("ACKC7"),
        };
    }

    /// <summary>Answers S7F19 and S7F7, which ask the same question by two function numbers.</summary>
    /// <param name="replyFunction">20 for the current EPPD, 8 for the directory.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The reply, or null when this equipment keeps no programs.</returns>
    /// <remarks>
    /// <para>
    /// <strong>One answer, because they are one question.</strong> The reference names S7F8
    /// "Process Program Directory Data" and S7F20 "Current EPPD Data" - EPPD being the equipment
    /// process program directory - and gives both bodies the same single item, a list of
    /// <c>PPID</c>. There is nothing in it to tell the two apart, so serving them differently
    /// would be inventing a distinction. The pair that was documented is S7F19/F20; S7F7/F8 is a
    /// row the reference illustrates, implemented because a host that asks the older function
    /// number deserves the same answer rather than an S9F5.
    /// </para>
    /// <para>
    /// The reply function is a parameter rather than two handlers because the only difference is
    /// that number: a copy of this method would be a copy of the merge rule below, and the two
    /// would drift.
    /// </para>
    /// </remarks>
    private async ValueTask<SecsMessage?> OnProgramListAsync(byte replyFunction, CancellationToken cancellationToken)
    {
        if (_programs is null && _formatted is null)
        {
            return null;
        }

        // One directory covering both halves, in the order the stores gave them and without
        // repeating an identifier that exists in both: a host asking what is stored is asking about
        // programs, and the same PPID in both stores is one program as far as S7F20 is concerned.
        List<string> ids = [];
        var seen = new HashSet<string>(StringComparer.Ordinal);

        if (_programs is not null)
        {
            foreach (var id in await _programs.ListAsync(cancellationToken).ConfigureAwait(false))
            {
                if (seen.Add(id))
                {
                    ids.Add(id);
                }
            }
        }

        if (_formatted is not null)
        {
            foreach (var id in await _formatted.ListAsync(cancellationToken).ConfigureAwait(false))
            {
                if (seen.Add(id))
                {
                    ids.Add(id);
                }
            }
        }

        var entries = new List<SecsItem>(ids.Count);

        foreach (var id in ids)
        {
            entries.Add(SecsItem.A(id).Named("PPID"));
        }

        return new SecsMessage(7, replyFunction, replyExpected: false)
        {
            Name = replyFunction == 20 ? "CurrentEppdData" : "ProcessProgramDirectoryData",
            Item = SecsItem.L(entries),
        };
    }

    /// <summary>Answers S7F9, which asks whether a body the host is holding is the one here.</summary>
    /// <remarks>
    /// <para>
    /// <strong><c>ACKC7</c> has no code for "those bytes are not these bytes"</strong>, which is
    /// the one thing a verify exists to discover. Its seven named codes are acceptance, permission
    /// not granted, a length error, matrix overflow, PPID not found, mode unsupported and performed
    /// later. So the mapping has to be stated rather than derived: a match is <c>Accepted</c>, an
    /// unknown identifier is <c>NotFound</c>, a body of a different length is <c>LengthError</c> -
    /// which is exactly what it says - and a body of the right length with the wrong contents is
    /// <c>PermissionNotGranted</c>, the table's nearest word for "I will not confirm that".
    /// </para>
    /// <para>
    /// That last one is a shortage in the item and not a measurement, so the comparison is logged:
    /// the code the host receives cannot distinguish a refusal from a mismatch, and the only place
    /// the difference survives is the machine's own diagnostics.
    /// </para>
    /// </remarks>
    private async ValueTask<SecsMessage?> OnProgramVerifyAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (_programs is null)
        {
            return null;
        }

        var acknowledgement = GemProcessProgramAcknowledgement.LengthError;

        if (request.Item is { IsList: true, Count: 2 } body
            && body[0].Format.IsText()
            && body[1].Format == SecsFormat.Binary)
        {
            var id = body[0].GetString().TrimEnd();
            var offered = body[1].GetMemory<byte>();

            var held = id.Length == 0
                ? null
                : await _programs.LoadAsync(id, cancellationToken).ConfigureAwait(false);

            if (held is null)
            {
                acknowledgement = GemProcessProgramAcknowledgement.NotFound;
            }
            else if (held.Value.Length != offered.Length)
            {
                acknowledgement = GemProcessProgramAcknowledgement.LengthError;
            }
            else if (held.Value.Span.SequenceEqual(offered.Span))
            {
                acknowledgement = GemProcessProgramAcknowledgement.Accepted;
            }
            else
            {
                _logger.LogInformation(
                    "S7F9 offered {Length} byte(s) for '{Id}' that are not the bytes held. ACKC7 has no code "
                        + "for a mismatch, so the answer is {Code} and this line is the only record of why.",
                    offered.Length,
                    id,
                    GemProcessProgramAcknowledgement.PermissionNotGranted);

                acknowledgement = GemProcessProgramAcknowledgement.PermissionNotGranted;
            }
        }

        return new SecsMessage(7, 10, replyExpected: false)
        {
            Name = "ProcessProgramVerifyAcknowledge",
            Item = SecsItem.B((byte)acknowledgement).Named("ACKC7"),
        };
    }

    /// <summary>Answers S7F31, which asks whether a program is here at all.</summary>
    /// <remarks>
    /// <para>
    /// <strong>Two of <c>PPGNT</c>'s six codes, and the other four would be answers to a different
    /// question.</strong> The item exists for S7F2, where the equipment is deciding whether to
    /// accept a transfer - so <c>Ok</c> means "go ahead and send", <c>NoSpace</c> and <c>Busy</c>
    /// and <c>WillNotAccept</c> are refusals of a transfer nobody has offered here. What is left is
    /// the pair that happens to answer availability exactly: <c>AlreadyHave</c> for a program this
    /// machine holds, and <c>InvalidId</c> for one it does not or for an identifier it cannot read.
    /// </para>
    /// <para>
    /// Both stores, for the reason S7F17 and S7F19 cover both: a host asking whether RECIPE-7 is
    /// here is asking about the program, not about the flavour it was transferred in.
    /// </para>
    /// </remarks>
    private async ValueTask<SecsMessage?> OnProgramAvailableAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (_programs is null && _formatted is null)
        {
            return null;
        }

        var grant = GemProcessProgramGrant.InvalidId;

        if (request.Item is { } item && item.Format.IsText() && item.Count > 0)
        {
            var id = item.GetString().TrimEnd();

            if (id.Length > 0 && await HasProgramAsync(id, cancellationToken).ConfigureAwait(false))
            {
                grant = GemProcessProgramGrant.AlreadyHave;
            }
        }

        return new SecsMessage(7, 32, replyExpected: false)
        {
            Name = "ProcessProgramAvailableData",
            Item = SecsItem.B((byte)grant).Named("PPGNT"),
        };
    }

    /// <summary>Answers S7F33, the formatted half's load inquire.</summary>
    /// <remarks>
    /// <para>
    /// S7F1's twin, item for item, and it cannot answer everything S7F1 can.
    /// <see cref="IGemProcessProgramStore"/> has an <c>InquireAsync</c> whose whole purpose is to
    /// let a store refuse on capacity; <see cref="IGemFormattedProcessProgramStore"/> has none, so
    /// <c>NoSpace</c>, <c>Busy</c> and <c>WillNotAccept</c> are unreachable here. Adding the method
    /// would break every store anybody has already written, and the refusal that matters is still
    /// available at S7F23, where the store has the program in its hands.
    /// </para>
    /// <para>
    /// So <c>LENGTH</c> is read and discarded - read, because a body that does not carry it is not
    /// this message and gets <c>InvalidId</c>; discarded, because there is nothing here that could
    /// act on it without inventing a capacity the store never declared.
    /// </para>
    /// </remarks>
    private async ValueTask<SecsMessage?> OnFormattedProgramInquireAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (_formatted is null)
        {
            return null;
        }

        var grant = GemProcessProgramGrant.InvalidId;

        if (request.Item is { IsList: true, Count: 2 } body
            && body[0].Format.IsText()
            && TryReadId(body[1], out _))
        {
            var id = body[0].GetString().TrimEnd();

            if (id.Length > 0)
            {
                grant = await _formatted.LoadAsync(id, cancellationToken).ConfigureAwait(false) is null
                    ? GemProcessProgramGrant.Ok
                    : GemProcessProgramGrant.AlreadyHave;
            }
        }

        return new SecsMessage(7, 34, replyExpected: false)
        {
            Name = "FormattedProcessProgramLoadGrant",
            Item = SecsItem.B((byte)grant).Named("PPGNT"),
        };
    }

    /// <summary>Answers S7F27, the formatted half's verify.</summary>
    /// <remarks>
    /// The same shortage in <c>ACKC7</c> that S7F9 documents, and one thing it does not share: the
    /// comparison here is over structure rather than bytes, so there is no length to report and
    /// <c>LengthError</c> is kept for a body this stack could not read at all. A formatted program
    /// that differs differs in its model, its revision or one of its commands, and the item has no
    /// word for any of those.
    /// </remarks>
    private async ValueTask<SecsMessage?> OnFormattedProgramVerifyAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (_formatted is null)
        {
            return null;
        }

        var acknowledgement = GemFormattedProcessProgramCodec.TryRead(request.Item, out var offered);

        if (offered is not null)
        {
            var held = await _formatted.LoadAsync(offered.Id, cancellationToken).ConfigureAwait(false);

            if (held is null)
            {
                acknowledgement = GemProcessProgramAcknowledgement.NotFound;
            }
            else if (Matches(held, offered))
            {
                acknowledgement = GemProcessProgramAcknowledgement.Accepted;
            }
            else
            {
                _logger.LogInformation(
                    "S7F27 offered a formatted program for '{Id}' that is not the one held. ACKC7 has no code "
                        + "for a mismatch, so the answer is {Code}.",
                    offered.Id,
                    GemProcessProgramAcknowledgement.PermissionNotGranted);

                acknowledgement = GemProcessProgramAcknowledgement.PermissionNotGranted;
            }
        }

        return new SecsMessage(7, 28, replyExpected: false)
        {
            Name = "FormattedProcessProgramVerifyAcknowledge",
            Item = SecsItem.B((byte)acknowledgement).Named("ACKC7"),
        };
    }

    /// <summary>Answers S7F43 - a request to cancel a command sent earlier.</summary>
    /// <remarks>
    /// <strong>Not <see cref="OnProgramCommandAsync"/> with a flag</strong>, deliberately. That
    /// handler runs the command, and this row's whole content is that it must not: the item list is
    /// identical, so the function number is the only thing that says cancel rather than start, and
    /// sharing a path would make one line of dispatch the difference between stopping a recipe and
    /// running it.
    /// </remarks>
    private async ValueTask<SecsMessage?> OnProgramCommandCancelAsync(
        SecsMessage request,
        CancellationToken cancellationToken)
    {
        if (_programs is null && _formatted is null)
        {
            return null;
        }

        var cmda = GemRemoteCommandAcknowledgement.DoesNotExist;

        if (request.Item is { IsList: true, Count: >= 2 } body && body[0].Format.IsText())
        {
            var programId = body[0].GetString().TrimEnd();
            var name = ReadCommandName(body[1]);

            if (programId.Length == 0 || !await HasProgramAsync(programId, cancellationToken).ConfigureAwait(false))
            {
                cmda = GemRemoteCommandAcknowledgement.CannotPerformNow;
            }
            else if (name.Length > 0)
            {
                // Not checked against Model.RemoteCommands, which is where this differs from
                // OnProgramCommandAsync: a command may have been withdrawn from the model since it
                // was started, and a host that cannot then cancel it would be stuck with something
                // running that nothing can stop.
                cmda = AnswerProgramCommandCancel(programId, name);
            }
        }

        return new SecsMessage(7, 44, replyExpected: false)
        {
            Name = "ProcessProgramRelatedRemoteCommandCancelAcknowledge",
            Item = SecsItem.B((byte)cmda).Named("CMDA"),
        };
    }

    /// <summary>Answers S7F37 and S7F41, the remote commands that name a process program.</summary>
    /// <param name="request">The primary.</param>
    /// <param name="replyFunction">38 or 42.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The reply, or null when this equipment keeps no programs.</returns>
    /// <remarks>
    /// <para>
    /// <strong>S2F21 and S2F41 with a <c>PPID</c> in front</strong>, and served from the same
    /// command table for that reason: the items are <c>PPID</c>, <c>RCMD</c> and - for S7F41 - the
    /// <c>CPNAME</c> and <c>CPVAL</c> pairs, every one of them a name S2F41 already uses. The
    /// program reaches a handler as <c>GemRemoteCommandContext.ProcessProgramId</c>.
    /// </para>
    /// <para>
    /// <strong>A command naming a program this machine has not got is refused before any handler
    /// runs</strong>, and refused as <c>CannotPerformNow</c> rather than <c>DoesNotExist</c>:
    /// <c>CMDA</c> 1 says the *command* does not exist, which would be a lie about a command the
    /// machine has. There is no code for "no such program", so the honest answer is the one that
    /// is true - it cannot be done now, with the recipe absent.
    /// </para>
    /// <para>
    /// Both rows are declared with the process program capability rather than with the core set,
    /// because stream 7 is declared by equipment that manages programs: a machine with no recipes
    /// should answer S9F3 for the whole stream rather than refuse one function of it.
    /// </para>
    /// </remarks>
    private async ValueTask<SecsMessage?> OnProgramCommandAsync(
        SecsMessage request,
        byte replyFunction,
        CancellationToken cancellationToken)
    {
        if (_programs is null && _formatted is null)
        {
            return null;
        }

        var cmda = GemRemoteCommandAcknowledgement.DoesNotExist;

        if (request.Item is { IsList: true, Count: >= 2 } body && body[0].Format.IsText())
        {
            var programId = body[0].GetString().TrimEnd();
            var name = ReadCommandName(body[1]);

            if (programId.Length == 0 || !await HasProgramAsync(programId, cancellationToken).ConfigureAwait(false))
            {
                cmda = GemRemoteCommandAcknowledgement.CannotPerformNow;
            }
            else if (name.Length > 0 && Model.RemoteCommands.TryGetValue(name, out var command))
            {
                cmda = await RunProgramCommandAsync(command, name, programId, body, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        return new SecsMessage(7, replyFunction, replyExpected: false)
        {
            Name = replyFunction == 38
                ? "ProcessProgramRelatedRemoteCommandAcknowledge"
                : "ProcessProgramRelatedRemoteCommandWithParametersAcknowledge",
            Item = SecsItem.B((byte)cmda).Named("CMDA"),
        };
    }

    private async ValueTask<GemRemoteCommandAcknowledgement> RunProgramCommandAsync(
        GemRemoteCommand command,
        string name,
        string programId,
        SecsItem body,
        CancellationToken cancellationToken)
    {
        if (command.RequiresRemoteControl && _control != GemControlState.OnlineRemote)
        {
            return GemRemoteCommandAcknowledgement.CannotPerformNow;
        }

        // The third item when there is one, read exactly as S2F41's parameter list is read. S7F37
        // carries two items and no list, which is the same thing as an empty one. A list holding a
        // pair this end cannot read runs nothing: CMDA has no code for a bad parameter, so the
        // answer is the one it has for a command that exists and is not being performed.
        if (!TryReadCommandParameters(body.Count > 2 ? body[2] : null, out var parameters, out _))
        {
            return GemRemoteCommandAcknowledgement.CannotPerformNow;
        }

        try
        {
            var hcack = await command
                .Handler(
                    new GemRemoteCommandContext(name, parameters) { ProcessProgramId = programId },
                    cancellationToken)
                .ConfigureAwait(false);

            return NarrowToCommandAcknowledgement(hcack);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "The handler for remote command '{Command}' threw.", name);
            return GemRemoteCommandAcknowledgement.CannotPerformNow;
        }
    }

    /// <summary>Whether either store holds a program.</summary>
    /// <remarks>
    /// <c>LoadAsync</c> rather than a scan of <c>ListAsync</c>: a store over a filesystem can
    /// answer the first for one identifier far more cheaply than it can enumerate everything, and
    /// the result of the second would be discarded but for one entry.
    /// </remarks>
    private async ValueTask<bool> HasProgramAsync(string id, CancellationToken cancellationToken)
    {
        if (_programs is not null
            && await _programs.LoadAsync(id, cancellationToken).ConfigureAwait(false) is not null)
        {
            return true;
        }

        return _formatted is not null
            && await _formatted.LoadAsync(id, cancellationToken).ConfigureAwait(false) is not null;
    }

    /// <summary>Whether two formatted programs are the same program.</summary>
    /// <remarks>
    /// Every field, including the model and revision the host sent, because a program written for
    /// another machine is not this one even where its commands match. Ordinal throughout: these are
    /// identifiers and values off a wire, where PUMP and pump are two things.
    /// </remarks>
    private static bool Matches(GemFormattedProcessProgram held, GemFormattedProcessProgram offered)
    {
        if (!string.Equals(held.ModelName, offered.ModelName, StringComparison.Ordinal)
            || !string.Equals(held.SoftwareRevision, offered.SoftwareRevision, StringComparison.Ordinal)
            || held.Commands.Count != offered.Commands.Count)
        {
            return false;
        }

        for (var i = 0; i < held.Commands.Count; i++)
        {
            var a = held.Commands[i];
            var b = offered.Commands[i];

            if (a.Code != b.Code || a.Parameters.Count != b.Parameters.Count)
            {
                return false;
            }

            for (var j = 0; j < a.Parameters.Count; j++)
            {
                if (!string.Equals(a.Parameters[j], b.Parameters[j], StringComparison.Ordinal))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private async ValueTask<SecsMessage?> OnFormattedProgramSendAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (_formatted is null)
        {
            return null;
        }

        var acknowledgement = GemFormattedProcessProgramCodec.TryRead(request.Item, out var program);

        if (program is not null)
        {
            acknowledgement = await _formatted.SaveAsync(program, cancellationToken).ConfigureAwait(false);
        }

        return new SecsMessage(7, 24, replyExpected: false)
        {
            Name = "FormattedProcessProgramAcknowledge",
            Item = SecsItem.B((byte)acknowledgement).Named("ACKC7"),
        };
    }

    private async ValueTask<SecsMessage?> OnFormattedProgramRequestAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (_formatted is null)
        {
            return null;
        }

        var id = request.Item is { } item && item.Format.IsText() ? item.GetString().TrimEnd() : string.Empty;
        var program = id.Length == 0
            ? null
            : await _formatted.LoadAsync(id, cancellationToken).ConfigureAwait(false);

        return new SecsMessage(7, 26, replyExpected: false)
        {
            Name = "FormattedProcessProgramData",

            // A zero-length list for "no such program", the refusal S7F6 uses for the same reason:
            // S7F26 has no acknowledgement code either, so the empty body is the refusal.
            Item = program is null ? SecsItem.L() : GemFormattedProcessProgramCodec.Write(program),
        };
    }

    /// <summary>Answers S7F35 with every formatted program this machine holds, each one whole.</summary>
    /// <remarks>
    /// <para>
    /// <strong>This row was refused for a shape, and the record is what overturned it.</strong> The
    /// reference's other two directory requests - S7F7 and S7F19, both carrying no items at all,
    /// exactly as this one does - are answered with a list of <c>PPID</c> and nothing else, so the
    /// obvious reading of a third directory is a third list of identifiers. But this row's record
    /// names <c>PPBODY</c> where neither of theirs does, and <c>PPBODY</c> is named by nine rows of
    /// this stream; six of those are served here and in every one of the six it carries the
    /// program. The item has never once been noise. <c>SecsCatalogStream7Tests</c> pins the count.
    /// </para>
    /// <para>
    /// The other reading would refuse the row rather than shape it: a formatted directory returning
    /// identifiers alone does the job S7F20 does, S7F20 is one of the reference's definitions where
    /// this row is one of its illustrations, and the firmer source wins. <strong>A reading that
    /// makes a row redundant is a reading to doubt</strong>, because the reference wrote the row
    /// anyway.
    /// </para>
    /// <para>
    /// So the nesting comes from a served sibling, which is how every body in this library is
    /// settled: each entry is what S7F26 carries one program in - <c>PPID</c>, <c>MDLN</c>,
    /// <c>SOFTREV</c> and the commands - and S7F26 is a definition rather than an illustration.
    /// Being flagged representative is no veto, and this stream is where that was settled: S7F33
    /// was left out for exactly that reason and then served.
    /// </para>
    /// <para>
    /// The formatted store only, and an identifier that <c>ListAsync</c> gave but <c>LoadAsync</c>
    /// no longer has is skipped rather than sent as an empty program: a directory is what is there
    /// now, and a program with no commands is a real answer that must not also mean "gone".
    /// </para>
    /// </remarks>
    private async ValueTask<SecsMessage?> OnFormattedProgramDirectoryAsync(CancellationToken cancellationToken)
    {
        if (_formatted is null)
        {
            return null;
        }

        var entries = new List<SecsItem>();

        foreach (var id in await _formatted.ListAsync(cancellationToken).ConfigureAwait(false))
        {
            var program = await _formatted.LoadAsync(id, cancellationToken).ConfigureAwait(false);

            if (program is not null)
            {
                entries.Add(GemFormattedProcessProgramCodec.Write(program));
            }
        }

        return new SecsMessage(7, 36, replyExpected: false)
        {
            Name = "FormattedProcessProgramDirectoryData",
            Item = SecsItem.L(entries),
        };
    }

    /// <summary>Answers S7F13: may the host send this matrix?</summary>
    /// <remarks>
    /// S7F1's two items and S7F1's answer, asked of the matrix store instead - which is the second
    /// reason these rows were refused: where two rows do one job the firmer source wins, and S7F1
    /// is one of the reference's definitions where this is one of its illustrations. They do not do
    /// one job once the matrix has a store of its own, and carrying the illustration flag is no
    /// veto: S7F33 and S7F35 both went in carrying it.
    /// </remarks>
    private async ValueTask<SecsMessage?> OnMatrixInquireAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (_matrices is null)
        {
            return null;
        }

        var grant = GemProcessProgramGrant.InvalidId;

        if (request.Item is { IsList: true, Count: 2 } body
            && body[0].Format.IsText()
            && TryReadId(body[1], out var length))
        {
            // A length no int holds is NoSpace without asking the store, whose limit is an int:
            // clamped, it was a smaller length, and a store whose limit is int.MaxValue granted it.
            grant = length > int.MaxValue
                ? GemProcessProgramGrant.NoSpace
                : await _matrices
                    .InquireAsync(body[0].GetString().TrimEnd(), (int)length, cancellationToken)
                    .ConfigureAwait(false);
        }

        return new SecsMessage(7, 14, replyExpected: false)
        {
            Name = "ProcessProgramMatrixLoadGrant",
            Item = SecsItem.B((byte)grant).Named("PPGNT"),
        };
    }

    /// <summary>Answers S7F11, which carries a matrix.</summary>
    /// <remarks>
    /// The same guard S7F3 has and for the same reason: handing the store <c>default</c> for a
    /// <c>PPBODY</c> that arrived as text would save a matrix of zero bytes and answer ACKC7 0,
    /// telling the host its matrix landed when what landed was nothing. The memory is the inbound
    /// message's and lives only for this call, which is what
    /// <see cref="IGemProcessProgramMatrixStore.SaveAsync"/> says.
    /// </remarks>
    private async ValueTask<SecsMessage?> OnMatrixSendAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (_matrices is null)
        {
            return null;
        }

        var acknowledgement = GemProcessProgramAcknowledgement.LengthError;

        if (request.Item is { IsList: true, Count: 2 } body
            && body[0].Format.IsText()
            && body[1].Format == SecsFormat.Binary)
        {
            acknowledgement = await _matrices
                .SaveAsync(body[0].GetString().TrimEnd(), body[1].GetMemory<byte>(), cancellationToken)
                .ConfigureAwait(false);
        }

        return new SecsMessage(7, 12, replyExpected: false)
        {
            Name = "ProcessProgramMatrixAcknowledge",
            Item = SecsItem.B((byte)acknowledgement).Named("ACKC7"),
        };
    }

    /// <summary>Answers S7F15: is this the matrix you hold?</summary>
    /// <remarks>
    /// <para>
    /// <strong>This row is the matrix family's read-back</strong>, and finding it is what overturned
    /// the refusal. That refusal searched the family for a name containing Request or Directory,
    /// found neither, and concluded a matrix can be written and never read - but the host already
    /// has the bytes, so what it needs is not a copy, it is an answer to "do you hold these". This
    /// library values exactly that at the formatted half, where S7F27 is served for it.
    /// </para>
    /// <para>
    /// S7F9's comparison, down to the two refusals that are not refusals of the comparison:
    /// <c>NotFound</c> for an identifier this machine has no matrix under, and <c>LengthError</c>
    /// for bodies of different lengths, which is cheaper than comparing and says more. A mismatch
    /// of equal length has no code at all in <c>ACKC7</c>, so it is answered
    /// <c>PermissionNotGranted</c> and the log line is the only record of what actually happened.
    /// </para>
    /// </remarks>
    private async ValueTask<SecsMessage?> OnMatrixVerifyAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (_matrices is null)
        {
            return null;
        }

        var acknowledgement = GemProcessProgramAcknowledgement.LengthError;

        if (request.Item is { IsList: true, Count: 2 } body
            && body[0].Format.IsText()
            && body[1].Format == SecsFormat.Binary)
        {
            var id = body[0].GetString().TrimEnd();
            var offered = body[1].GetMemory<byte>();

            var held = id.Length == 0
                ? null
                : await _matrices.LoadAsync(id, cancellationToken).ConfigureAwait(false);

            if (held is null)
            {
                acknowledgement = GemProcessProgramAcknowledgement.NotFound;
            }
            else if (held.Value.Length != offered.Length)
            {
                acknowledgement = GemProcessProgramAcknowledgement.LengthError;
            }
            else if (held.Value.Span.SequenceEqual(offered.Span))
            {
                acknowledgement = GemProcessProgramAcknowledgement.Accepted;
            }
            else
            {
                _logger.LogInformation(
                    "S7F15 offered {Length} byte(s) for matrix '{Id}' that are not the bytes held. ACKC7 has no "
                        + "code for a mismatch, so the answer is {Code} and this line is the only record of why.",
                    offered.Length,
                    id,
                    GemProcessProgramAcknowledgement.PermissionNotGranted);

                acknowledgement = GemProcessProgramAcknowledgement.PermissionNotGranted;
            }
        }

        return new SecsMessage(7, 16, replyExpected: false)
        {
            Name = "ProcessProgramMatrixVerifyAcknowledge",
            Item = SecsItem.B((byte)acknowledgement).Named("ACKC7"),
        };
    }

    /// <summary>Deletes one identifier from every store this equipment has.</summary>
    /// <remarks>
    /// <para>
    /// Two stores, one ACKC7, so the merge rule has to be written down. A store that answered
    /// anything other than "done" or "no such program" - busy, or performed later - wins, because
    /// that is the answer the host has to act on and it stays true whatever the other half did:
    /// telling a host Accepted while one store is still working would have it believe the
    /// identifier is free.
    /// </para>
    /// <para>
    /// Failing that, deleted by either store is deleted, and <c>NotFound</c> holds only when no
    /// store had it. Answering NotFound because the other half did not recognise the name would be
    /// refusing something that just happened.
    /// </para>
    /// </remarks>
    private async ValueTask<GemProcessProgramAcknowledgement> DeleteProgramAsync(
        string id,
        CancellationToken cancellationToken)
    {
        var unformatted = _programs is null
            ? GemProcessProgramAcknowledgement.NotFound
            : await _programs.DeleteAsync(id, cancellationToken).ConfigureAwait(false);

        var formatted = _formatted is null
            ? GemProcessProgramAcknowledgement.NotFound
            : await _formatted.DeleteAsync(id, cancellationToken).ConfigureAwait(false);

        if (unformatted is not (GemProcessProgramAcknowledgement.Accepted or GemProcessProgramAcknowledgement.NotFound))
        {
            return unformatted;
        }

        if (formatted is not (GemProcessProgramAcknowledgement.Accepted or GemProcessProgramAcknowledgement.NotFound))
        {
            return formatted;
        }

        return unformatted == GemProcessProgramAcknowledgement.Accepted
            || formatted == GemProcessProgramAcknowledgement.Accepted
            ? GemProcessProgramAcknowledgement.Accepted
            : GemProcessProgramAcknowledgement.NotFound;
    }

    private async ValueTask<GemProcessProgramAcknowledgement> DeleteEveryProgramAsync(CancellationToken cancellationToken)
    {
        var acknowledgement = GemProcessProgramAcknowledgement.Accepted;

        if (_programs is not null)
        {
            acknowledgement = await _programs.DeleteAllAsync(cancellationToken).ConfigureAwait(false);
        }

        if (_formatted is not null)
        {
            var formatted = await _formatted.DeleteAllAsync(cancellationToken).ConfigureAwait(false);

            if (formatted != GemProcessProgramAcknowledgement.Accepted)
            {
                acknowledgement = formatted;
            }
        }

        return acknowledgement;
    }

    // ----------------------------------------------------------------- inbound, limits

    private SecsMessage OnDefineLimits(SecsMessage request)
    {
        // A body that is not a DATAID and a list has no variable to report a fault against, so it is
        // refused with an empty list. Everything narrower than that is named in its place.
        var reply = GemLimitCodec.TryReadDefinitions(request.Item, out var requests)
            ? Model.DefineVariableLimits(requests)
            : new GemVariableLimitReply(GemLimitDefinitionAcknowledgement.DefinitionError, []);

        return new SecsMessage(2, 46, replyExpected: false)
        {
            Name = "VariableLimitAttributeAcknowledge",
            Item = GemLimitCodec.WriteReply(reply),
        };
    }

    private SecsMessage OnLimitRequest(SecsMessage request)
    {
        var requested = ReadIdList(request.Item);
        var entries = new List<SecsItem>();

        // An empty list asks about every variable that can have limits, whether or not it has any.
        // Otherwise one entry per element the host sent, in its order: one that is not a VID, or
        // names nothing here, or cannot be watched, is a VID and an empty list, which is the row's
        // own form for "limits are not supported for it".
        IEnumerable<ulong?> variables = requested.Count == 0
            ? Model.Variables.Values.Where(static variable => variable.SupportsLimits)
                .Select(static variable => (ulong?)variable.Id).Order()
            : requested;

        foreach (var variableId in variables)
        {
            var variable = variableId is { } id && id <= uint.MaxValue
                && Model.Variables.TryGetValue((uint)id, out var known) && known.SupportsLimits
                    ? known
                    : null;

            entries.Add(GemLimitCodec.WriteAttributes(
                variableId,
                variable,
                variable is null ? [] : Model.LimitsFor(variable.Id)));
        }

        return new SecsMessage(2, 48, replyExpected: false)
        {
            Name = "VariableLimitAttributesSend",
            Item = SecsItem.L(entries),
        };
    }

    // ----------------------------------------------------------------- inbound, what a host configured

    private SecsMessage OnReportIdentifiers() => new(2, 52, replyExpected: false)
    {
        Name = "ReportIdentifierList",
        Item = SecsItem.L([.. Model.DefinedReports.Order().Select(static id => SecsItem.U4(id).Named("RPTID"))]),
    };

    /// <summary>Answers S2F53 with the variables of each report.</summary>
    /// <remarks>
    /// S2F54 has no code. A report nobody defined is answered under its own identifier with no
    /// variables, and that cannot be mistaken for one that exists: S2F33 with no variables is how a
    /// report is deleted, so none has none.
    /// </remarks>
    private SecsMessage OnReportDefinitions(SecsMessage request) => new(2, 54, replyExpected: false)
    {
        Name = "ReportDefinitionList",
        Item = Described(
            request,
            Model.DefinedReports,
            id => SecsItem.L(
                GemItems.IdItem(id).Named("RPTID"),
                Identifiers(id <= uint.MaxValue ? Model.VariablesForReport((uint)id) : [], "VID"))),
    };

    /// <summary>Answers S2F55 with the reports linked to each event.</summary>
    /// <remarks>
    /// An event the machine does not have is answered as S1F24 answers it, under its own identifier
    /// with an empty name. One with nothing linked has its name and no reports.
    /// </remarks>
    private SecsMessage OnEventLinks(SecsMessage request) => new(2, 56, replyExpected: false)
    {
        Name = "EventReportLinkList",
        Item = Described(
            request,
            Model.Events.Keys,
            id => SecsItem.L(
                GemItems.IdItem(id).Named("CEID"),
                SecsItem.A(id <= uint.MaxValue && Model.Events.TryGetValue((uint)id, out var known) ? known.Name : string.Empty)
                    .Named("CENAME"),
                Identifiers(id <= uint.MaxValue ? Model.ReportsForEvent((uint)id) : [], "RPTID"))),
    };

    private SecsMessage OnEnabledEvents() => new(2, 58, replyExpected: false)
    {
        Name = "EnabledEventList",
        Item = Identifiers([.. Model.Events.Keys.Where(Model.IsEventEnabled).Order()], "CEID"),
    };

    /// <summary>Answers S2F59 with what is held for a host that is away.</summary>
    /// <remarks>
    /// Every function is named, also where S2F43 selected the whole stream: a list of none is how a
    /// host asks for all of them, and which those are is the machine's to say.
    /// </remarks>
    private SecsMessage? OnSpooledSelection() => _spool is null
        ? null
        : new SecsMessage(2, 60, replyExpected: false)
        {
            Name = "SelectedSpoolingList",
            Item = SecsItem.L([.. _spooled
                .GroupBy(static message => message.Stream, static message => message.Function)
                .OrderBy(static stream => stream.Key)
                .Select(static stream => SecsItem.L(
                    SecsItem.U1(stream.Key).Named("STRID"),
                    SecsItem.L([.. stream.Order().Select(static function => SecsItem.U1(function).Named("FCNID"))])))]),
        };

    private SecsMessage OnTraceIdentifiers() => new(2, 62, replyExpected: false)
    {
        Name = "TraceIdentifierList",
        Item = Identifiers([.. _traces.Keys.Order()], "TRID"),
    };

    /// <summary>Answers S2F63 with what each running trace was asked for.</summary>
    /// <remarks>
    /// The five items of S2F23, so a trace that is not running is the S2F23 that asks for none:
    /// no samples, which is what stops one.
    /// </remarks>
    private SecsMessage OnTraceDefinitions(SecsMessage request) => new(2, 64, replyExpected: false)
    {
        Name = "TraceDefinitionList",
        Item = Described(
            request,
            _traces.Keys,
            id =>
            {
                var trace = id <= uint.MaxValue && _traces.TryGetValue((uint)id, out var run) ? run.Request : null;

                return SecsItem.L(
                    GemItems.IdItem(id).Named("TRID"),
                    SecsItem.A(GemItems.WritePeriod(trace?.Period ?? TimeSpan.Zero)).Named("DSPER"),
                    SecsItem.U4((uint)(trace?.TotalSamples ?? 0)).Named("TOTSMP"),
                    SecsItem.U4((uint)(trace?.GroupSize ?? 0)).Named("REPGSZ"),
                    Identifiers(trace?.VariableIds ?? [], "SVID"));
            }),
    };

    /// <summary>One entry for each identifier asked about, or for everything known when none was.</summary>
    /// <remarks>
    /// An identifier this end could not read keeps its place with a zero-length item, because there
    /// is nothing to answer it under and a shorter list would answer another question.
    /// </remarks>
    private static SecsItem Described(SecsMessage request, IEnumerable<uint> known, Func<ulong, SecsItem> describe)
    {
        var requested = ReadIdList(request.Item);

        return requested.Count == 0
            ? SecsItem.L([.. known.Order().Select(id => describe(id))])
            : SecsItem.L([.. requested.Select(id => id is { } asked ? describe(asked) : SecsItem.L())]);
    }

    private static SecsItem Identifiers(IReadOnlyList<uint> ids, string name)
        => SecsItem.L([.. ids.Select(id => SecsItem.U4(id).Named(name))]);

    // ----------------------------------------------------------------- inbound, trace data

    private SecsMessage OnTraceInitialize(SecsMessage request)
    {
        var tiaack = ReadTrace(request.Item, out var trace);

        if (trace is not null)
        {
            tiaack = trace.TotalSamples == 0
                ? CancelTrace(trace.Id)
                : StartTrace(trace);
        }

        return new SecsMessage(2, 24, replyExpected: false)
        {
            Name = "TraceInitializeAcknowledge",
            Item = SecsItem.B((byte)tiaack).Named("TIAACK"),
        };
    }

    /// <summary>Reads S2F23's body: TRID, DSPER, TOTSMP, REPGSZ and the variables.</summary>
    /// <param name="body">The inbound body.</param>
    /// <param name="trace">What was asked for, or <see langword="null"/> when the body could not be read.</param>
    /// <returns>The TIAACK to answer with when <paramref name="trace"/> is <see langword="null"/>.</returns>
    /// <remarks>
    /// TIAACK has no code for "that body made no sense" - its five refusals each name a field - so
    /// the code for an unreadable body is a best effort. What a host must read from it is that it
    /// is not zero; <see cref="GemTraceAcknowledgement.InvalidPeriod"/> is the one chosen because
    /// DSPER is the field a host most often gets wrong, and a body this stack cannot read has no
    /// period in it either.
    /// </remarks>
    private static GemTraceAcknowledgement ReadTrace(SecsItem? body, out GemTraceRequest? trace)
    {
        trace = null;

        if (body is not { IsList: true, Count: 5 }
            || !body[4].IsList
            || !GemItems.TryReadId(body[0], out var id)
            || id > uint.MaxValue)
        {
            return GemTraceAcknowledgement.InvalidPeriod;
        }

        if (!GemItems.TryReadId(body[2], out var total)
            || !GemItems.TryReadId(body[3], out var group)
            || total > int.MaxValue
            || group > int.MaxValue)
        {
            return GemTraceAcknowledgement.InvalidGroupSize;
        }

        List<uint> variables = [];

        foreach (var entry in body[4].Items)
        {
            if (!GemItems.TryReadId(entry, out var variable) || variable > uint.MaxValue)
            {
                return GemTraceAcknowledgement.UnknownVariable;
            }

            variables.Add((uint)variable);
        }

        // The period last, because it is the one field whose format E5 fixes as text rather than a
        // number: hhmmss or hhmmsscc, so a tenth of a second is not expressible and neither is a
        // week.
        var period = TimeSpan.Zero;

        if (body[1].Format.IsText() && GemItems.TryReadPeriod(body[1].GetString(), out var parsed))
        {
            period = parsed;
        }

        trace = new GemTraceRequest((uint)id, period, (int)total, (int)group, variables);

        return GemTraceAcknowledgement.Accepted;
    }

    private GemTraceAcknowledgement StartTrace(GemTraceRequest trace)
    {
        if (trace.VariableIds.Count == 0 || trace.VariableIds.Count > _options.MaxTraceVariables)
        {
            return GemTraceAcknowledgement.TooManyVariables;
        }

        foreach (var variable in trace.VariableIds)
        {
            // Status variables only. E30 traces a value a host could have read with S1F3, and a
            // data variable only has a value inside the event it belongs to - so tracing one would
            // sample whatever it happened to hold.
            if (!Model.Variables.TryGetValue(variable, out var known) || known.Kind != GemVariableKind.Status)
            {
                return GemTraceAcknowledgement.UnknownVariable;
            }
        }

        if (trace.Period <= TimeSpan.Zero)
        {
            return GemTraceAcknowledgement.InvalidPeriod;
        }

        if (trace.GroupSize < 1 || trace.GroupSize > trace.TotalSamples)
        {
            return GemTraceAcknowledgement.InvalidGroupSize;
        }

        // A trace that replaces one already running under the same TRID does not need a slot: E5
        // defines S2F23 as initialising a trace, and initialising the one that exists is what a
        // host does to change its period.
        if (!_traces.ContainsKey(trace.Id) && _traces.Count >= _options.MaxTraces)
        {
            return GemTraceAcknowledgement.NoMoreTracesAllowed;
        }

        CancelTrace(trace.Id);

        var run = new TraceRun(this, trace);

        _traces[trace.Id] = run;

        // Periodic, and only a nudge: the callback runs on a timer thread and does nothing but
        // tell the loop which trace is due.
        run.Timer = _timeProvider.CreateTimer(
            static state =>
            {
                var due = (TraceRun)state!;

                due.Owner._traceDue.Enqueue(due.Request.Id);
                due.Owner._events.Writer.TryWrite(LinkEvent.TraceDue);
            },
            run,
            trace.Period,
            trace.Period);

        _logger.LogInformation("Trace {Trace} started: {Request}.", trace.Id, trace);

        return GemTraceAcknowledgement.Accepted;
    }

    private GemTraceAcknowledgement CancelTrace(uint id)
    {
        if (_traces.TryRemove(id, out var run))
        {
            run.Dispose();
            _logger.LogInformation("Trace {Trace} cancelled.", id);
        }

        // Accepted either way. Cancelling a trace that is not running is not a failure - the host
        // wanted it stopped, and it is stopped.
        return GemTraceAcknowledgement.Accepted;
    }

    private void CancelAllTraces(string reason)
    {
        foreach (var id in _traces.Keys)
        {
            if (_traces.TryRemove(id, out var run))
            {
                run.Dispose();
            }
        }

        _logger.LogInformation("Every trace was cancelled ({Reason}).", reason);
    }

    private async ValueTask SampleTracesAsync(CancellationToken cancellationToken)
    {
        while (_traceDue.TryDequeue(out var id))
        {
            if (!_traces.TryGetValue(id, out var run))
            {
                // Cancelled between the timer firing and the loop getting here, which is the one
                // race a nudge-and-look design has and the one it handles by looking.
                continue;
            }

            var values = new SecsItem[run.Request.VariableIds.Count];

            for (var i = 0; i < values.Length; i++)
            {
                values[i] = Model.Variables.TryGetValue(run.Request.VariableIds[i], out var variable)
                    ? variable.Read().Named(variable.Name)
                    : SecsItem.L();
            }

            run.Values.AddRange(values);
            run.Grouped++;
            run.Taken++;
            run.LastSampleAt = _timeProvider.GetUtcNow();

            if (run.Grouped >= run.Request.GroupSize)
            {
                await SendTraceGroupAsync(run, cancellationToken).ConfigureAwait(false);
            }

            if (run.Taken < run.Request.TotalSamples)
            {
                continue;
            }

            // The last group goes even when it is short of REPGSZ. The host asked for TOTSMP
            // samples and these are the end of them, so holding them back for a group that will
            // never fill would lose them.
            if (run.Grouped > 0)
            {
                await SendTraceGroupAsync(run, cancellationToken).ConfigureAwait(false);
            }

            CancelTrace(id);
        }
    }

    private async ValueTask SendTraceGroupAsync(TraceRun run, CancellationToken cancellationToken)
    {
        // One list of SV, the samples end to end: S6F1 names one item there, as S1F4 does, and a list
        // for each sample would reach any other host as variables that hold lists.
        //
        // The list takes the values, and the message takes the list: everything in the group is
        // disposed with the message, which is why the group is cleared rather than emptied.
        var samples = SecsItem.L(run.Values);

        run.Values.Clear();
        run.Grouped = 0;

        using var message = new SecsMessage(6, 1, replyExpected: _options.EventReportsExpectReply)
        {
            Name = "TraceDataSend",
            Item = SecsItem.L(
                SecsItem.U4(run.Request.Id).Named("TRID"),
                SecsItem.U4((uint)run.Taken).Named("SMPLN"),
                SecsItem.A(run.LastSampleAt.UtcDateTime.ToString("yyyyMMddHHmmssff", CultureInfo.InvariantCulture)).Named("STIME"),
                samples),
        };

        // The same path an event report takes, so a group that cannot be delivered is spooled
        // rather than dropped. SMPLN and STIME describe the last sample in the group, which is
        // what lets a host put a late group back in order.
        await SendReportAsync(message, cancellationToken).ConfigureAwait(false);
    }

    // ----------------------------------------------------------------- inbound, stream 10

    private async ValueTask<SecsMessage?> OnTerminalDisplayAsync(
        SecsMessage request,
        bool multiBlock,
        CancellationToken cancellationToken)
    {
        if (_terminal is null)
        {
            return null;
        }

        // Not "the terminal said no": nothing was shown to anybody, because there was nothing this
        // stack could read. ACKC10 has no code for a body it could not parse and 1 is the closest
        // honest one - the message arrived and will not be displayed.
        var acknowledgement = GemTerminalAcknowledgement.WillNotDisplay;

        if (request.Item is { IsList: true, Count: 2 } body
            && GemItems.TryReadCode(body[0], out var terminalId)
            && GemItems.ReadTextBlocks(body[1]) is { } blocks)
        {
            // One reader for both functions. S10F3 carries a single block and S10F5 a list of
            // them, and a host that used the wrong one of the two is understood either way: the
            // text is the same text, and refusing it over the shape of its container would help
            // nobody standing at the machine. A block that is not text is refused with the rest.
            acknowledgement = await _terminal
                .DisplayAsync(new GemTerminalMessage(terminalId, blocks), cancellationToken)
                .ConfigureAwait(false);
        }

        return new SecsMessage(10, multiBlock ? (byte)6 : (byte)4, replyExpected: false)
        {
            Name = multiBlock ? "MultiBlockTerminalDisplayAcknowledge" : "TerminalDisplayAcknowledge",
            Item = SecsItem.B((byte)acknowledgement).Named("ACKC10"),
        };
    }

    private async ValueTask<SecsMessage?> OnBroadcastAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (_terminal is null)
        {
            return null;
        }

        var acknowledgement = GemTerminalAcknowledgement.WillNotDisplay;

        if (GemItems.ReadTextBlocks(request.Item) is { Count: > 0 } blocks)
        {
            // No TID in an S10F9 body at all: a broadcast is for every terminal, so zero here is
            // the absence of a choice rather than terminal number zero. IsBroadcast is what an
            // implementation with several terminals reads.
            acknowledgement = await _terminal
                .DisplayAsync(new GemTerminalMessage(0, blocks, isBroadcast: true), cancellationToken)
                .ConfigureAwait(false);
        }

        return new SecsMessage(10, 10, replyExpected: false)
        {
            Name = "BroadcastMessageAcknowledge",
            Item = SecsItem.B((byte)acknowledgement).Named("ACKC10"),
        };
    }

    /// <summary>Reads a list of text identifiers, keeping every position the host sent.</summary>
    /// <returns>
    /// One entry per element, its trailing padding trimmed - a zero-length one and one of spaces
    /// both being the empty identifier - or <see langword="null"/> when the body is not a list of
    /// text: no body at all, a bare value that is not text, or an element that is not text. A bare
    /// text item where the list belongs is tolerated as a list of one.
    /// </returns>
    /// <remarks>
    /// The reader S7F17 takes its <c>PPID</c>s from, and the reason it returns null rather than a
    /// shorter list is that row's: <strong>its zero-length list deletes every program.</strong>
    /// This used to skip an element it could not read, and skip a zero-length one too, so a list
    /// of one empty <c>PPID</c>, a list of one number and a message with no body at all each came
    /// out as the list of none - and the machine deleted everything it held. Only the host's own
    /// zero-length list means every; an empty identifier is a program nobody has.
    /// </remarks>
    private static List<string>? ReadTextList(SecsItem? item)
    {
        if (item is null)
        {
            return null;
        }

        if (!item.IsList)
        {
            return item.Format.IsText() ? [item.GetString().TrimEnd()] : null;
        }

        List<string> values = new(item.Count);

        foreach (var element in item.Items)
        {
            if (!element.Format.IsText())
            {
                return null;
            }

            values.Add(element.GetString().TrimEnd());
        }

        return values;
    }

    // ----------------------------------------------------------------- namelists and listings

    private SecsMessage OnStatusNamelist(SecsMessage request)
    {
        var requested = ReadIdList(request.Item);
        var entries = new List<SecsItem>();

        if (requested.Count == 0)
        {
            foreach (var variable in Model.Variables.Values
                .Where(v => v.Kind == GemVariableKind.Status)
                .OrderBy(v => v.Id))
            {
                entries.Add(StatusNamelistEntry(variable.Id, variable));
            }
        }
        else
        {
            foreach (var candidate in requested)
            {
                // An element that is not an SVID has no identifier to echo, so its place holds a
                // zero-length item - the placeholder S1F4 and S5F6 put where a value would be.
                if (candidate is not { } id)
                {
                    entries.Add(SecsItem.L());
                    continue;
                }

                var known = id <= uint.MaxValue
                    && Model.Variables.TryGetValue((uint)id, out var variable)
                    && variable.Kind == GemVariableKind.Status;

                // Echoed as itself, a U8 where no U4 holds it: clamped, the entry named
                // 4294967295, an SVID the host never asked about.
                entries.Add(StatusNamelistEntry(id, known ? Model.Variables[(uint)id] : null));
            }
        }

        return new SecsMessage(1, 12, replyExpected: false)
        {
            Name = "StatusVariableNamelistReply",
            Item = SecsItem.L(entries),
        };
    }

    /// <summary>Answers S1F21 with the data variables' names and units.</summary>
    /// <remarks>
    /// S1F12's sibling, and deliberately built the same way: an empty request asks for every data
    /// variable and a named one is answered id for id, with an unknown identifier coming back with
    /// its name and units both zero-length rather than being left out. The reply stays aligned
    /// with the request, which is what lets a host read the two side by side.
    /// </remarks>
    private SecsMessage OnDataVariableNamelist(SecsMessage request)
    {
        var requested = ReadIdList(request.Item);
        var entries = new List<SecsItem>();

        if (requested.Count == 0)
        {
            foreach (var variable in Model.Variables.Values
                .Where(variable => variable.Kind == GemVariableKind.Data)
                .OrderBy(variable => variable.Id))
            {
                entries.Add(DataVariableNamelistEntry(variable.Id, variable));
            }
        }
        else
        {
            foreach (var candidate in requested)
            {
                if (candidate is not { } id)
                {
                    entries.Add(SecsItem.L());
                    continue;
                }

                var known = id <= uint.MaxValue
                    && Model.Variables.TryGetValue((uint)id, out var variable)
                    && variable.Kind == GemVariableKind.Data;

                entries.Add(DataVariableNamelistEntry(id, known ? Model.Variables[(uint)id] : null));
            }
        }

        return new SecsMessage(1, 22, replyExpected: false)
        {
            Name = "DataVariableNamelist",
            Item = SecsItem.L(entries),
        };
    }

    /// <summary>Answers S1F23 with the events' names and the variables each is about.</summary>
    /// <remarks>
    /// <para>
    /// The third namelist, and the only one that nests: each entry is the identifier, the name and
    /// a list of <c>VID</c>. That shape is read off S1F12's and S2F30's - identifier, name, then
    /// whatever else the row names - rather than invented, and the nesting is the one part a flat
    /// item list cannot pin down, so it is said here.
    /// </para>
    /// <para>
    /// The variables come from <see cref="GemCollectionEvent.VariableIds"/>, which is what the
    /// equipment says the event is about - not from the reports a host linked with S2F35. A
    /// namelist describes the machine; a report describes the conversation.
    /// </para>
    /// </remarks>
    private SecsMessage OnCollectionEventNamelist(SecsMessage request)
    {
        var requested = ReadIdList(request.Item);
        var entries = new List<SecsItem>();

        if (requested.Count == 0)
        {
            foreach (var collectionEvent in Model.Events.Values.OrderBy(known => known.Id))
            {
                entries.Add(CollectionEventNamelistEntry(collectionEvent.Id, collectionEvent));
            }
        }
        else
        {
            foreach (var candidate in requested)
            {
                if (candidate is not { } id)
                {
                    entries.Add(SecsItem.L());
                    continue;
                }

                var known = id <= uint.MaxValue && Model.Events.TryGetValue((uint)id, out _);

                entries.Add(CollectionEventNamelistEntry(id, known ? Model.Events[(uint)id] : null));
            }
        }

        return new SecsMessage(1, 24, replyExpected: false)
        {
            Name = "CollectionEventNamelist",
            Item = SecsItem.L(entries),
        };
    }

    /// <summary>Answers S2F25 by sending the same bytes back.</summary>
    /// <remarks>
    /// <para>
    /// <strong>The one message in this package that means nothing at all</strong>, and that is its
    /// use: <c>ABS</c> goes out and the same <c>ABS</c> comes back, so a host learns that the link
    /// carries a body in both directions without changing anything on the machine. No control
    /// state is consulted for the same reason - a diagnostic that an off-line machine refused
    /// would be a diagnostic you could not run when you most need it.
    /// </para>
    /// <para>
    /// Echoed as it arrived, whatever format that was. E5 defines <c>ABS</c> as a binary, and a
    /// machine sending text is being loose rather than meaning something else - but an echo that
    /// corrected the format would be answering a different question from the one asked.
    /// </para>
    /// </remarks>
    private static SecsMessage OnLoopback(SecsMessage request)
        => new(2, 26, replyExpected: false)
        {
            Name = "LoopbackDiagnosticData",
            Item = EchoBody(request.Item),
        };

    /// <summary>Answers S2F21, the remote command with no parameters.</summary>
    /// <remarks>
    /// <para>
    /// The same command table S2F41 uses and the same control-state rule, because a command that
    /// changes what the machine does is refused unless the host is in charge - the message being
    /// shorter does not make it safer.
    /// </para>
    /// <para>
    /// <strong>Seven codes narrowed onto three.</strong> A handler answers in
    /// <c>GemHostCommandAcknowledgement</c>, which is <c>HCACK</c>; S2F22 carries <c>CMDA</c>,
    /// which names only performed, does-not-exist and cannot-perform-now. So
    /// <c>InvalidCommand</c> becomes <c>DoesNotExist</c>, <c>Accepted</c> becomes
    /// <c>Performed</c>, and everything else - including "completion later" and "already in the
    /// desired condition" - becomes <c>CannotPerformNow</c>. That loses detail, and losing it is
    /// the message's doing rather than this library's: a host that wants the fuller answer sends
    /// S2F41 with an empty parameter list.
    /// </para>
    /// </remarks>
    private async ValueTask<SecsMessage> OnRemoteCommandAsync(
        SecsMessage request,
        CancellationToken cancellationToken)
    {
        var cmda = GemRemoteCommandAcknowledgement.DoesNotExist;
        var name = ReadCommandName(request.Item);

        if (name.Length > 0 && Model.RemoteCommands.TryGetValue(name, out var command))
        {
            if (command.RequiresRemoteControl && _control != GemControlState.OnlineRemote)
            {
                cmda = GemRemoteCommandAcknowledgement.CannotPerformNow;
            }
            else
            {
                try
                {
                    var hcack = await command
                        .Handler(new GemRemoteCommandContext(name, new Dictionary<string, SecsItem>(StringComparer.Ordinal)), cancellationToken)
                        .ConfigureAwait(false);

                    cmda = NarrowToCommandAcknowledgement(hcack);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "The handler for remote command '{Command}' threw.", name);
                    cmda = GemRemoteCommandAcknowledgement.CannotPerformNow;
                }
            }
        }

        return new SecsMessage(2, 22, replyExpected: false)
        {
            Name = "RemoteCommandAcknowledge",
            Item = SecsItem.U1((byte)cmda).Named("CMDA"),
        };
    }

    /// <summary>Answers S5F13, a host asking for one of the recoveries a post offered.</summary>
    /// <remarks>
    /// An exception or an action this end cannot read is refused rather than passed on: a handler
    /// asked to do nothing in particular to "" would have to guess, and S5F14 has room to say so.
    /// </remarks>
    private SecsMessage OnExceptionRecover(SecsMessage request)
    {
        var body = request.Item is { IsList: true, Count: 2 } pair ? pair : null;
        var id = body is not null ? GemItems.ReadText(body[0]) : string.Empty;
        var action = string.Empty;

        var result = id.Length == 0
            ? GemExceptionRecoveryResult.Refuse(InsufficientParameters, "S5F13 named no exception")
            : !GemItems.TryReadText(body![1], out action)
                ? GemExceptionRecoveryResult.Refuse(
                    InsufficientParameters,
                    "S5F13 named no recovery this equipment could read")
                : AnswerRecovery("recovering from", id, () => AnswerExceptionRecovery(id, action));

        return RecoveryAnswer(14, "ExceptionRecoverAcknowledge", id, result);
    }

    /// <summary>Answers S5F17, a host asking that a recovery stop.</summary>
    /// <remarks>
    /// The body is a bare <c>EXID</c>, so one wrapped in a list of one is read too: the two
    /// encodings are indistinguishable in intent. One that names nothing is refused here.
    /// </remarks>
    private SecsMessage OnExceptionAbort(SecsMessage request)
    {
        var item = request.Item is { IsList: true, Count: 1 } wrapped ? wrapped[0] : request.Item;
        var id = item is not null ? GemItems.ReadText(item) : string.Empty;

        var result = id.Length == 0
            ? GemExceptionRecoveryResult.Refuse(InsufficientParameters, "S5F17 named no exception")
            : AnswerRecovery("aborting the recovery of", id, () => AnswerExceptionAbort(id));

        return RecoveryAnswer(18, "ExceptionRecoveryAbortAcknowledge", id, result);
    }

    private GemExceptionRecoveryResult AnswerRecovery(
        string what,
        string exceptionId,
        Func<GemExceptionRecoveryResult> handler)
    {
        try
        {
            return handler();
        }
        catch (Exception ex)
        {
            // The same position every other application callback in this type is in: a handler that
            // throws has not decided anything, and refusing leaves the exception where it was.
            _logger.LogError(ex, "The handler for {What} exception '{Exception}' threw.", what, exceptionId);

            return GemExceptionRecoveryResult.Refuse(
                ActionFailed,
                $"the handler for {what} this exception threw");
        }
    }

    private static SecsMessage RecoveryAnswer(byte function, string name, string id, GemExceptionRecoveryResult result)
        => new(5, function, replyExpected: false)
        {
            Name = name,
            Item = SecsItem.L(SecsItem.A(id).Named("EXID"), result.ToItem()),
        };

    /// <summary>Answers S1F5 and S1F7 - status in one of this machine's predefined forms.</summary>
    /// <param name="request">The primary, carrying an <c>SFCD</c>.</param>
    /// <param name="replyFunction">6 for values alone, 8 for names with them.</param>
    /// <returns>The reply.</returns>
    /// <remarks>
    /// <para>
    /// <strong>The two rows differ by one item and that is the whole difference.</strong> S1F6
    /// carries <c>SV</c> and S1F8 carries <c>SVNAME</c> and <c>SV</c>, so the same form answers
    /// both - one with names and one without. A host that knows the form sends S1F5 and saves the
    /// names; one meeting a machine for the first time sends S1F7.
    /// </para>
    /// <para>
    /// <strong>A form this machine has not got is a zero-length list</strong>, which is the refusal
    /// these rows have: neither carries an acknowledgement code, exactly as S7F6 and S7F26 do not.
    /// So does a body that is not an <c>SFCD</c> at all - there is nothing else to answer with, and
    /// an empty list is at least true.
    /// </para>
    /// </remarks>
    private SecsMessage OnStatusForm(SecsMessage request, byte replyFunction)
    {
        var values = new List<SecsItem>();

        if (GemItems.TryReadCode(request.Item, out var code)
            && Model.StatusForms.TryGetValue(code, out var variableIds))
        {
            foreach (var variableId in variableIds)
            {
                // Build is what guarantees these exist and are status variables, so there is no
                // unknown-identifier case to answer here - unlike S1F3, which takes identifiers
                // from the host and has to cope with whatever arrives.
                var variable = Model.Variables[variableId];
                var value = variable.Read().Named(variable.Name);

                values.Add(replyFunction == 8
                    ? SecsItem.L(SecsItem.A(variable.Name).Named("SVNAME"), value)
                    : value);
            }
        }

        return new SecsMessage(1, replyFunction, replyExpected: false)
        {
            Name = replyFunction == 6 ? "FormattedStatusData" : "FixedFormData",
            Item = SecsItem.L(values),
        };
    }

    private SecsMessage OnConstantNamelist(SecsMessage request)
    {
        var requested = ReadIdList(request.Item);
        var entries = new List<SecsItem>();

        if (requested.Count == 0)
        {
            foreach (var constant in Model.Constants.Values.OrderBy(c => c.Id))
            {
                entries.Add(ConstantNamelistEntry(constant.Id, constant));
            }
        }
        else
        {
            foreach (var candidate in requested)
            {
                if (candidate is not { } id)
                {
                    entries.Add(SecsItem.L());
                    continue;
                }

                var known = id <= uint.MaxValue && Model.Constants.TryGetValue((uint)id, out _);
                entries.Add(ConstantNamelistEntry(id, known ? Model.Constants[(uint)id] : null));
            }
        }

        return new SecsMessage(2, 30, replyExpected: false)
        {
            Name = "EquipmentConstantNamelist",
            Item = SecsItem.L(entries),
        };
    }

    private SecsMessage OnListAlarms(SecsMessage request)
    {
        // The ALIDs are one item here and not a list, so a zero-length one is the host asking for
        // all of them, where in a row that takes a list it is one identifier nobody can read.
        var requested = request.Item is { Count: > 0 } ? ReadIdList(request.Item) : [];
        var entries = new List<SecsItem>();

        if (requested.Count == 0)
        {
            foreach (var alarm in Model.Alarms.Values.OrderBy(a => a.Id))
            {
                entries.Add(AlarmListEntry(alarm));
            }
        }
        else
        {
            foreach (var id in requested)
            {
                entries.Add(id is { } known && Model.Alarms.TryGetValue(known, out var alarm) ? AlarmListEntry(alarm) : SecsItem.L());
            }
        }

        return new SecsMessage(5, 6, replyExpected: false)
        {
            Name = "ListAlarmsData",
            Item = SecsItem.L(entries),
        };
    }

    private SecsMessage OnListEnabledAlarms()
    {
        var entries = new List<SecsItem>();

        foreach (var alarm in Model.Alarms.Values.Where(a => Model.IsAlarmEnabled(a.Id)).OrderBy(a => a.Id))
        {
            entries.Add(AlarmListEntry(alarm));
        }

        // The same three-element shape as S5F6. E5 defines S5F8 as the enabled subset of the same
        // listing, and a host that can parse one should not need a second parser for the other -
        // the reference table this catalogue was built from lists only ALID here, which would make
        // the two replies gratuitously different.
        return new SecsMessage(5, 8, replyExpected: false)
        {
            Name = "ListEnabledAlarmData",
            Item = SecsItem.L(entries),
        };
    }

    private SecsMessage OnEventReportRequest(SecsMessage request)
    {
        // An identifier that cannot be read is one this machine does not have - never event zero,
        // which is what it used to default to and which a machine may well declare.
        var known = TryReadSingleId(request.Item, out var eventId) && Model.Events.ContainsKey(eventId);

        // Answered even when the event is disabled. S2F37 governs what the equipment sends on its
        // own; a host asking directly has already said it wants this one now.
        return new SecsMessage(6, 16, replyExpected: false)
        {
            Name = "EventReportData",
            Item = known ? EventReportBody(eventId) : SecsItem.L(),
        };
    }

    private SecsMessage OnIndividualReportRequest(SecsMessage request)
    {
        var defined = TryReadSingleId(request.Item, out var reportId) && Model.VariablesForReport(reportId).Count > 0;

        return new SecsMessage(6, 20, replyExpected: false)
        {
            Name = "IndividualReportData",
            Item = defined ? SecsItem.L(ReportValues(reportId)) : SecsItem.L(),
        };
    }

    private SecsMessage OnAnnotatedIndividualReportRequest(SecsMessage request)
    {
        var readable = TryReadSingleId(request.Item, out var reportId);

        // No "is this report defined" branch, which is worth a line because the sibling handler
        // above has one and it is dead there too: a report the machine does not define has no
        // variables, so the body comes out as the same empty list either way. A control removed
        // the branch and the whole suite stayed green, which is what a conditional that cannot
        // change the answer looks like from the outside - and leaving it would imply a distinction
        // S6F18 has no way to make, since the row carries no acknowledgement. The readable branch
        // is not that one: an RPTID that cannot be read used to become report zero, which a
        // machine may define, and then the body was report zero's.
        return new SecsMessage(6, 18, replyExpected: false)
        {
            Name = "AnnotatedIndividualReportData",
            Item = readable ? SecsItem.L(AnnotatedReportValues(reportId)) : SecsItem.L(),
        };
    }

    private SecsMessage OnDataTransferRequest(SecsMessage request)
    {
        // An unreadable DATAID never reaches the application: it used to arrive there as zero.
        var data = TryReadSingleId(request.Item, out var dataId) ? AnswerDataTransfer(dataId) : null;

        return new SecsMessage(6, 8, replyExpected: false)
        {
            Name = "DataTransferData",
            // An empty list for an identifier this machine has nothing filed under, which is the
            // shape S6F16 and S6F20 already use for the same answer. The row carries no
            // acknowledgement to put a reason in.
            Item = data is null
                ? SecsItem.L()
                : SecsItem.L(SecsItem.U4(dataId).Named("DATAID"), data),
        };
    }

    private SecsMessage OnNotificationReportRequest(SecsMessage request)
    {
        if (!TryReadSingleId(request.Item, out var eventId) || !Model.Events.ContainsKey(eventId))
        {
            return new SecsMessage(6, 28, replyExpected: false)
            {
                Name = "NotificationReportData",
                Item = SecsItem.L(),
            };
        }

        var reports = new List<SecsItem>();

        foreach (var reportId in Model.ReportsForEvent(eventId))
        {
            reports.Add(SecsItem.U4(reportId).Named("RPTID"));
        }

        // Answered for an event with nothing linked to it, and the empty inner list is the answer:
        // "this event exists and no report is attached" is a different fact from "no such event",
        // and the two shapes keep them apart without an acknowledgement item.
        return new SecsMessage(6, 28, replyExpected: false)
        {
            Name = "NotificationReportData",
            Item = SecsItem.L(
                SecsItem.U4(eventId).Named("CEID"),
                SecsItem.L(reports)),
        };
    }

    private static SecsItem StatusNamelistEntry(ulong id, GemVariable? variable) => SecsItem.L(
        GemItems.IdItem(id).Named("SVID"),
        SecsItem.A(variable?.Name ?? string.Empty).Named("SVNAME"),
        SecsItem.A(variable?.Units ?? string.Empty).Named("UNITS"));

    private static SecsItem DataVariableNamelistEntry(ulong id, GemVariable? variable) => SecsItem.L(
        GemItems.IdItem(id).Named("VID"),
        SecsItem.A(variable?.Name ?? string.Empty).Named("DVVALNAME"),
        SecsItem.A(variable?.Units ?? string.Empty).Named("UNITS"));

    private static SecsItem CollectionEventNamelistEntry(ulong id, GemCollectionEvent? known) => SecsItem.L(
        GemItems.IdItem(id).Named("CEID"),
        SecsItem.A(known?.Name ?? string.Empty).Named("CENAME"),
        SecsItem.L([.. (known?.VariableIds ?? []).Select(vid => SecsItem.U4(vid).Named("VID"))]));

    /// <summary>Reads a command name from S2F21's body, which is the name and nothing else.</summary>
    /// <remarks>
    /// A list of one is tolerated, because S2F41 wraps its name in a list of two and a machine
    /// built from that habit may wrap this one as well.
    /// </remarks>
    /// <summary>Narrows a handler's <c>HCACK</c> onto the <c>CMDA</c> a reply can carry.</summary>
    /// <param name="hcack">What the handler answered.</param>
    /// <returns>The code for S2F22, S7F38 or S7F42.</returns>
    /// <remarks>
    /// <para>
    /// Seven codes onto three, in one place because three messages do it. A handler always answers
    /// in <see cref="GemHostCommandAcknowledgement"/>, because that is E30's command model and a
    /// command does not change meaning with the stream that asked for it - but S2F22, S7F38 and
    /// S7F42 all carry <c>CMDA</c>, which names performed, does-not-exist and cannot-perform-now
    /// and nothing else.
    /// </para>
    /// <para>
    /// So "will be performed with completion signalled later" and "already in the desired
    /// condition" both arrive as a refusal, which is not what the machine meant. The loss belongs
    /// to the message rather than to this library, and a host that needs the fuller answer sends
    /// S2F41. What matters here is that the three messages lose it the same way: this used to be
    /// written out inline, and a second copy was added before anybody noticed it was a copy.
    /// </para>
    /// </remarks>
    private static GemRemoteCommandAcknowledgement NarrowToCommandAcknowledgement(
        GemHostCommandAcknowledgement hcack) => hcack switch
    {
        GemHostCommandAcknowledgement.Accepted => GemRemoteCommandAcknowledgement.Performed,
        GemHostCommandAcknowledgement.InvalidCommand => GemRemoteCommandAcknowledgement.DoesNotExist,
        _ => GemRemoteCommandAcknowledgement.CannotPerformNow,
    };

    private static string ReadCommandName(SecsItem? item)
    {
        if (item is null)
        {
            return string.Empty;
        }

        if (item.IsList)
        {
            return item.Count == 1 ? ReadCommandName(item.Items[0]) : string.Empty;
        }

        return item.Format.IsText() && item.Count > 0 ? item.GetString().TrimEnd() : string.Empty;
    }

    /// <summary>Copies a loopback body so the reply owns its own bytes.</summary>
    /// <remarks>
    /// The arriving item borrows pooled memory and is released with its message, so echoing the
    /// item itself would answer with memory that had gone back to the pool. A zero-length body is
    /// echoed as a zero-length binary, which is what <c>ABS</c> is.
    /// </remarks>
    private static SecsItem EchoBody(SecsItem? item)
    {
        if (item is null || item.IsList || item.Count == 0)
        {
            return SecsItem.B().Named("ABS");
        }

        if (item.Format is SecsFormat.Binary && item.TryGetSpan<byte>(out var bytes))
        {
            return SecsItem.B(bytes.ToArray()).Named("ABS");
        }

        return item.Format.IsText()
            ? SecsItem.A(item.GetString()).Named("ABS")
            : SecsItem.B().Named("ABS");
    }

    private static SecsItem ConstantNamelistEntry(ulong id, GemEquipmentConstant? constant) => SecsItem.L(
        GemItems.IdItem(id).Named("ECID"),
        SecsItem.A(constant?.Name ?? string.Empty).Named("ECNAME"),
        Bound(constant?.Minimum).Named("ECMIN"),
        Bound(constant?.Maximum).Named("ECMAX"),
        Bound(constant?.Default).Named("ECDEF"),
        SecsItem.A(constant?.Units ?? string.Empty).Named("UNITS"));

    private SecsItem AlarmListEntry(GemAlarm alarm) => SecsItem.L(
        SecsItem.B((byte)(IsAlarmSet(alarm.Id) ? 0x80 : 0x00)).Named("ALCD"),
        AlarmIdItem(alarm.Id).Named("ALID"),
        SecsItem.A(AlarmText(alarm)).Named("ALTX"));

    /// <summary>A documented bound, or a zero-length item meaning there is not one.</summary>
    private static SecsItem Bound(Func<SecsItem>? read) => read is null ? SecsItem.L() : read();

    private static string AlarmText(GemAlarm alarm) => alarm.Text.Length > GemOptions.MaxAlarmTextLength
        ? alarm.Text[..GemOptions.MaxAlarmTextLength]
        : alarm.Text;

    // ----------------------------------------------------------------- spooling

    /// <summary>Answers S6F23, and begins the transmit it asked for only once the answer has gone out.</summary>
    /// <remarks>
    /// <para>
    /// <strong>The order is the contract.</strong> The transmit runs on this object's own loop,
    /// which is another thread from the one answering. Queued before the S6F24 is sent, it leaves
    /// the acknowledgement and the first spooled message racing for the connection's one write
    /// lock, and when the loop wins a host is handed an S6F11 ahead of the S6F24 that announced it.
    /// A host that matches a secondary to its primary by system bytes copes. One that takes the
    /// next frame to be its answer reads the data as the answer and reports a reply that never
    /// came, which is how a test host behaves.
    /// </para>
    /// <para>
    /// <see cref="SecsTransaction.ReplyAsync"/> completes once the reply has been flushed and the
    /// write lock released, so anything written to the connection after it returns is behind the
    /// S6F24 on the wire. The transmit is queued after it, and not at all when the reply could not
    /// be sent: a host that never saw RSDA 0 has no reason to expect data and will ask again, and
    /// everything is still held for it.
    /// </para>
    /// <para>
    /// Sending the messages from here would remove the question, and would hold the dispatch loop -
    /// and this very transaction - open well past T3 for a long spool. So the work stays on the
    /// loop and only its start is ordered.
    /// </para>
    /// </remarks>
    private async ValueTask HandleSpooledDataRequestAsync(SecsTransaction transaction, CancellationToken cancellationToken)
    {
        if (_spool is null)
        {
            _logger.LogWarning("S{S}F{F} reached the GEM handler with nothing to answer it.", transaction.S, transaction.F);
            return;
        }

        // For an RSDC that is not one. The table has no code for that: this is the refusal that says
        // nothing about what is in the spool, which stays held.
        var acknowledgement = GemSpooledDataAcknowledgement.Busy;
        var transmit = false;

        if (transaction.Message.Item is { } item && TryReadId(item, out var command))
        {
            switch (command)
            {
                case (ulong)GemSpooledDataRequest.Transmit or (ulong)GemSpooledDataRequest.Purge
                    when SpoolCountActual == 0:
                    acknowledgement = GemSpooledDataAcknowledgement.NothingSpooled;
                    break;

                case (ulong)GemSpooledDataRequest.Purge:
                    await _spool.PurgeAsync(cancellationToken).ConfigureAwait(false);
                    OnSpoolEmptied("the host purged the spool");
                    acknowledgement = GemSpooledDataAcknowledgement.Accepted;
                    break;

                case (ulong)GemSpooledDataRequest.Transmit:
                    // Acknowledged now, transmitted later, and "later" is after the reply below.
                    transmit = true;
                    acknowledgement = GemSpooledDataAcknowledgement.Accepted;
                    break;

                default:
                    _logger.LogWarning("S6F23 carried RSDC {Code}, which is neither transmit nor purge.", command);
                    break;
            }
        }

        // A host that left W clear is not waiting for an answer, and is still entitled to the data
        // it asked for.
        if (transaction.ReplyExpected)
        {
            using var reply = new SecsMessage(6, 24, replyExpected: false)
            {
                Name = "RequestSpooledDataAcknowledge",
                Item = SecsItem.B((byte)acknowledgement).Named("RSDA"),
            };

            await transaction.ReplyAsync(reply, cancellationToken).ConfigureAwait(false);
        }

        if (transmit)
        {
            _events.Writer.TryWrite(LinkEvent.TransmitSpool);
        }
    }

    /// <summary>Answers S2F19, and performs an accepted reset only once the answer has gone out.</summary>
    /// <remarks>
    /// <para>
    /// <strong>Every refusal is one code.</strong> <c>RAC</c> names OK and Denied and nothing else, so
    /// a code the machine does not declare, a reset that needs remote control when the host is not
    /// in charge, a body that is not a code, and a handler that threw all answer 1 - and the log is
    /// where they differ, which is the position S2F4's <c>SPAACK</c> is in.
    /// </para>
    /// <para>
    /// <strong>The code is read tolerantly</strong>: an integer as <c>RIC</c> defines it, or the
    /// single byte of binary that hosts written against an older reading send. The reply is written
    /// as <c>RAC</c>'s <c>U1</c>.
    /// </para>
    /// <para>
    /// <strong>The order is S6F23's.</strong> <see cref="SecsTransaction.ReplyAsync"/> completes once
    /// the reply has been flushed, so <see cref="GemReset.AfterReply"/> starts behind S2F20 on the
    /// wire - and not at all when the reply could not be sent, because a host that never saw yes has
    /// no reason to expect a reset and will ask again.
    /// </para>
    /// </remarks>
    private async ValueTask HandleResetAsync(SecsTransaction transaction, CancellationToken cancellationToken)
    {
        var acknowledgement = GemResetAcknowledgement.Denied;
        GemReset? accepted = null;

        if (!GemItems.TryReadCode(transaction.Message.Item, out var code))
        {
            _logger.LogWarning("S2F19 did not carry a reset code, so it is refused.");
        }
        else if (!Model.Resets.TryGetValue(code, out var reset))
        {
            _logger.LogInformation("S2F19 asked for reset {Code}, which this machine does not declare.", code);
        }
        else if (reset.RequiresRemoteControl && _control != GemControlState.OnlineRemote)
        {
            _logger.LogInformation(
                "S2F19 asked for reset {Code}, which needs remote control, in control state {State}.",
                code,
                _control);
        }
        else
        {
            try
            {
                acknowledgement = await reset.Handler(code, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "The handler for reset {Code} threw, so the reset is refused.", code);
                acknowledgement = GemResetAcknowledgement.Denied;
            }

            if (acknowledgement == GemResetAcknowledgement.Ok)
            {
                accepted = reset;
            }
        }

        if (transaction.ReplyExpected)
        {
            using var reply = new SecsMessage(2, 20, replyExpected: false)
            {
                Name = "ResetInitializeAcknowledge",
                Item = SecsItem.U1((byte)acknowledgement).Named("RAC"),
            };

            await transaction.ReplyAsync(reply, cancellationToken).ConfigureAwait(false);
        }

        if (accepted?.AfterReply is not { } perform)
        {
            return;
        }

        try
        {
            await perform(code, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // The host has been told yes and nothing on the wire can take it back, so all that is
            // left is to say so where an operator will look.
            _logger.LogError(ex, "Reset {Code} was accepted and then failed while being performed.", code);
        }
    }

    /// <summary>Holds a message that could not be delivered. Does nothing when spooling is off.</summary>
    private async ValueTask<bool> SpoolAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!IsSpooling)
        {
            return false;
        }

        if (!_spooled.Contains((message.S, message.F)))
        {
            // Not among the messages chosen to be held - S2F43. Logged because the alternative is
            // invisible: a report nobody held and a report nobody sent leave the same trace, which
            // is none.
            _logger.LogInformation(
                "S{S}F{F} was dropped and not spooled, because it is not one of the messages selected for spooling.",
                message.S,
                message.F);

            return false;
        }

        var now = _timeProvider.GetUtcNow();

        if (_spoolState == GemSpoolState.Inactive)
        {
            // A new spooling episode, so the counters start again. E30's SpoolStartTime is what a
            // host uses to work out how much history it is being offered.
            _spoolStart = now;
            Volatile.Write(ref _spoolTotal, 0);
            Volatile.Write(ref _spoolDiscarded, 0);
        }

        var before = SpoolCountActual;
        bool accepted;
        int after;

        try
        {
            accepted = await _spool!
                .TryAppendAsync(GemSpooledMessage.From(message, now), cancellationToken)
                .ConfigureAwait(false);

            // The spool's own count rather than an increment of ours. Under DiscardOldest an append
            // succeeds while something else is dropped, so counting our own calls would drift from
            // what is actually held - and SpoolCountActual is a number a host acts on.
            after = await _spool.CountAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A durable spool is a filesystem, and a filesystem fails in ways memory does not: a
            // full disk, a revoked permission, a volume that went away. None of them is a reason to
            // take down the equipment, and none is a reason to tell the caller the report was kept.
            // From the host's point of view the spool cannot take any more, which is what Full
            // means and what SpoolFullTime records.
            _logger.LogError(
                exception,
                "S{S}F{F} could not be spooled; the spool is not accepting messages.",
                message.S,
                message.F);

            Interlocked.Increment(ref _spoolDiscarded);
            SetSpoolState(GemSpoolState.Full, "the spool could not be written");

            return false;
        }

        if (accepted)
        {
            Interlocked.Increment(ref _spoolTotal);
        }

        if (!accepted || after <= before)
        {
            Interlocked.Increment(ref _spoolDiscarded);
            SetSpoolState(GemSpoolState.Full, "the spool is full");
        }
        else
        {
            SetSpoolState(GemSpoolState.Active, "a message was spooled");
        }

        // And the count last - see the note on OnSpoolEmptied.
        Volatile.Write(ref _spoolActual, after);

        return accepted;
    }

    private async ValueTask TransmitSpoolAsync(CancellationToken cancellationToken)
    {
        if (_spool is null)
        {
            return;
        }

        var budget = _options.MaxSpoolTransmit <= 0 ? int.MaxValue : _options.MaxSpoolTransmit;
        var sent = 0;

        while (sent < budget && IsCommunicating)
        {
            GemSpooledMessage? held;

            try
            {
                held = await _spool.TryPeekAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A durable spool reads from a disk, and a disk that cannot be read is no reason to
                // drop what is on it. Everything stays held and the next S6F23 tries again.
                _logger.LogError(
                    exception,
                    "The spool could not be read after {Sent} message(s); the rest are still held.",
                    sent);

                return;
            }

            if (held is null)
            {
                break;
            }

            SecsMessage message;

            try
            {
                message = held.ToMessage();
            }
            catch (SecsException exception)
            {
                // The body is not a decodable item tree. A spool cannot know that - it stores bytes
                // - so this is the equipment's to catch, and it is caught separately from the send
                // below on purpose: that one means the link failed and the message must stay, while
                // this one can never be sent at all. Leaving it at the head would stall every S6F23
                // from now on against the same record.
                _logger.LogError(exception, "A spooled {Held} could not be decoded and has been dropped.", held);

                if (!await TakeSpoolHeadAsync(cancellationToken).ConfigureAwait(false))
                {
                    return;
                }

                continue;
            }

            using (message)
            {
                try
                {
                    if (message.ReplyExpected)
                    {
                        using var acknowledgement = await _connection
                            .SendAsync(message, cancellationToken)
                            .ConfigureAwait(false);
                    }
                    else
                    {
                        await _connection.PostAsync(message, cancellationToken).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (SecsException ex)
                {
                    // Peeked, not taken, so it is still at the head and still first. This is the
                    // whole reason IGemSpool separates peeking from removing: a transmit that fails
                    // half way must leave the rest in order, and a dequeue that has to put
                    // something back puts it at the wrong end.
                    _logger.LogWarning(
                        ex,
                        "Spool transmit stopped after {Sent} message(s); {Held} still held.",
                        sent,
                        SpoolCountActual);

                    return;
                }
            }

            if (!await TakeSpoolHeadAsync(cancellationToken).ConfigureAwait(false))
            {
                return;
            }

            sent++;
        }

        if (SpoolCountActual > 0)
        {
            SetSpoolState(GemSpoolState.Active, "the spool was partly transmitted");
        }

        _logger.LogInformation(
            "Transmitted {Sent} spooled message(s); {Held} still held.",
            sent,
            SpoolCountActual);
    }

    /// <summary>Removes the head, having dealt with it, and brings the counters with it.</summary>
    /// <returns><see langword="false"/> when the spool could not be written and transmitting must stop.</returns>
    private async ValueTask<bool> TakeSpoolHeadAsync(CancellationToken cancellationToken)
    {
        int remaining;

        try
        {
            await _spool!.RemoveHeadAsync(cancellationToken).ConfigureAwait(false);
            remaining = await _spool.CountAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(exception, "The spool head could not be removed; transmitting has stopped.");
            return false;
        }

        // The state before the count, here as everywhere - see the note on OnSpoolEmptied. Writing
        // the count first lets anything watching both see a spool that is empty and active at the
        // same time, which is a state this equipment is never in.
        if (remaining == 0)
        {
            OnSpoolEmptied("the spool was transmitted");
        }
        else
        {
            Volatile.Write(ref _spoolActual, remaining);
        }

        return true;
    }

    /// <summary>Takes on whatever a durable spool was already holding when this object was built.</summary>
    /// <remarks>
    /// <para>
    /// Nothing else would find them. S6F23 Transmit is gated on <see cref="SpoolCountActual"/>, so
    /// an equipment that started at zero over a spool holding a hundred messages would answer
    /// RSDA 1 - "there is nothing spooled" - while a hundred reports sat on the disk. That is the
    /// difference between a spool that is durable and a spool that merely writes files.
    /// </para>
    /// <para>
    /// <see cref="SpoolStartTime"/> comes from the oldest held message rather than from now,
    /// because E30 has a host read it to work out how much history it is being offered, and the
    /// restart is not when the history began. The two are the same number only for equipment that
    /// has never been restarted.
    /// </para>
    /// <para>
    /// Spooling switched off adopts nothing, held messages or not: equipment that is not spooling
    /// should not report a spool, and the records stay on the disk for a deployment that turns it
    /// back on.
    /// </para>
    /// </remarks>
    private async ValueTask AdoptSpooledMessagesAsync(CancellationToken cancellationToken)
    {
        if (!IsSpooling)
        {
            return;
        }

        GemSpooledMessage? oldest;
        int held;

        try
        {
            // Peeked before counting, because a durable spool may drop a record it cannot read as
            // it reads, and a count taken first would then be one too many.
            oldest = await _spool!.TryPeekAsync(cancellationToken).ConfigureAwait(false);

            if (oldest is null)
            {
                return;
            }

            held = await _spool.CountAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(exception, "The spool could not be read at start-up; starting with nothing held.");
            return;
        }

        if (held == 0)
        {
            return;
        }

        // The state and the start time before the count - see the note on OnSpoolEmptied.
        _spoolStart = oldest.SpooledAt;
        SetSpoolState(GemSpoolState.Active, $"{held} message(s) were already held at start-up");

        Volatile.Write(ref _spoolTotal, held);
        Volatile.Write(ref _spoolActual, held);
    }

    /// <summary>Records that nothing is held any more.</summary>
    /// <param name="reason">Why, for the log.</param>
    /// <remarks>
    /// <para>
    /// <strong>The count is published last here, and in every other place that writes it.</strong>
    /// <see cref="SpoolCountActual"/> and <see cref="SpoolState"/> are two views of one fact and a
    /// reader can catch them mid-update. Every write of the count is a <c>Volatile.Write</c> and
    /// every read a <c>Volatile.Read</c>, so a reader that sees a new count also sees everything
    /// written before it - the state and the start time included. That makes "a non-zero count
    /// implies Active or Full" and "a zero count implies Inactive" hold at every instant, for
    /// free, as long as the count goes last.
    /// </para>
    /// <para>
    /// Write it first and the pair is briefly incoherent: a host polling status variables, or a
    /// test polling the count, can read a spool that holds two messages and calls itself Inactive.
    /// Three of the four writers had it the wrong way round, and the full suite found them one at
    /// a time by losing the race under load.
    /// </para>
    /// </remarks>
    private void OnSpoolEmptied(string reason)
    {
        _spoolStart = null;
        SetSpoolState(GemSpoolState.Inactive, reason);
        Volatile.Write(ref _spoolActual, 0);
    }

    private void SetSpoolState(GemSpoolState state, string? reason)
    {
        if (_spoolState == state)
        {
            return;
        }

        if (state == GemSpoolState.Full)
        {
            _spoolFull = _timeProvider.GetUtcNow();
        }

        _logger.LogInformation("Spool state {Previous} -> {Current} ({Reason}).", _spoolState, state, reason);
        _spoolState = state;
    }

    // ----------------------------------------------------------------- outbound

    private async ValueTask<bool> AlarmAsync(ulong alarmId, bool set, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!Model.Alarms.TryGetValue(alarmId, out var alarm))
        {
            return false;
        }

        // The machine is in alarm whether or not there is a host to tell, so the condition is
        // recorded before anything about reporting is decided. S5F6 asks what is wrong with the
        // machine, not what the machine managed to send.
        if (set)
        {
            _active[alarmId] = 0;
        }
        else
        {
            _active.TryRemove(alarmId, out _);
        }

        if (!IsCommunicating && !IsSpooling)
        {
            return false;
        }

        // Captured before anything is awaited, so the answer describes what this call did rather
        // than what the link happened to be doing by the time it finished.
        var delivered = IsCommunicating;

        if (Model.IsAlarmEnabled(alarmId))
        {
            // ALCD carries the alarm category in the low bits and "is set" in bit 7, which is why
            // a clear and a set are the same message with one bit between them.
            var alcd = (byte)(set ? 0x80 : 0x00);

            using var message = new SecsMessage(5, 1, replyExpected: _options.AlarmReportsExpectReply)
            {
                Name = "AlarmReportSend",
                Item = SecsItem.L(
                    SecsItem.B(alcd).Named("ALCD"),
                    AlarmIdItem(alarmId).Named("ALID"),
                    SecsItem.A(AlarmText(alarm)).Named("ALTX")),
            };

            if (delivered)
            {
                await SendReportAsync(message, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await SpoolAsync(message, cancellationToken).ConfigureAwait(false);
            }
        }

        // The linked collection event is reported whether or not the alarm itself is enabled: they
        // are two separate subscriptions, and a host that disabled S5F1 may still be watching the
        // event.
        var linked = set ? alarm.SetEventId : alarm.ClearEventId;

        if (linked != 0)
        {
            await TriggerEventAsync(linked, cancellationToken).ConfigureAwait(false);
        }

        return delivered;
    }

    private SecsMessage BuildEventReport(uint eventId)
        => new(6, 11, replyExpected: _options.EventReportsExpectReply)
        {
            Name = "EventReportSend",
            Item = EventReportBody(eventId),
        };

    /// <summary>The body S6F11 and S6F16 share: DATAID, CEID and the linked reports.</summary>
    private SecsItem EventReportBody(uint eventId)
    {
        var reports = new List<SecsItem>();

        foreach (var reportId in Model.ReportsForEvent(eventId))
        {
            reports.Add(SecsItem.L(
                SecsItem.U4(reportId).Named("RPTID"),
                SecsItem.L(ReportValues(reportId))));
        }

        return SecsItem.L(
            SecsItem.U4((uint)Interlocked.Increment(ref _dataId)).Named("DATAID"),
            SecsItem.U4(eventId).Named("CEID"),
            SecsItem.L(reports));
    }

    private List<SecsItem> ReportValues(uint reportId)
    {
        var values = new List<SecsItem>();

        foreach (var variableId in Model.VariablesForReport(reportId))
        {
            values.Add(Model.Variables.TryGetValue(variableId, out var variable)
                ? variable.Read().Named(variable.Name)
                : SecsItem.L());
        }

        return values;
    }

    /// <summary>The S6F18 body: every value of a report with its identifier and units attached.</summary>
    /// <remarks>
    /// <para>
    /// The same values <see cref="ReportValues"/> gathers, wrapped one level deeper.
    /// </para>
    /// <para>
    /// <strong>The empty-list fallback is unreachable through this library</strong> and is kept as
    /// defence rather than as behaviour, which is worth saying because the obvious reading is that
    /// it is a live path. <c>GemEquipmentModelBuilder.Build</c> refuses a report that names a
    /// variable the model does not hold, so there is no way to reach a machine where one is
    /// missing. <see cref="ReportValues"/> has carried the same unreachable fallback since it was
    /// written. <c>GemStream6Tests</c> asserts the refusal, so the claim is checked rather than
    /// assumed.
    /// </para>
    /// </remarks>
    private List<SecsItem> AnnotatedReportValues(uint reportId)
    {
        var values = new List<SecsItem>();

        foreach (var variableId in Model.VariablesForReport(reportId))
        {
            var value = SecsItem.L();
            var units = string.Empty;

            if (Model.Variables.TryGetValue(variableId, out var variable))
            {
                value = variable.Read().Named(variable.Name);
                units = variable.Units;
            }

            values.Add(SecsItem.L(
                SecsItem.U4(variableId).Named("VID"),
                value,
                SecsItem.A(units).Named("UNITS")));
        }

        return values;
    }

    private async ValueTask SendReportAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        try
        {
            if (message.ReplyExpected)
            {
                using var acknowledgement = await _connection.SendAsync(message, cancellationToken).ConfigureAwait(false);
                var code = FirstByte(acknowledgement.Item);

                // An exception notice is confirmed with a header and nothing else, so there is no
                // code in it to be other than nought.
                if (code != 0 && message is not { S: 5, F: > 1 })
                {
                    _logger.LogWarning("The host answered S{S}F{F} with {Code}.", message.S, message.F + 1, code);
                }
            }
            else
            {
                await _connection.PostAsync(message, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (SecsException ex)
        {
            // A report that could not be delivered is not a reason to tear anything down. The
            // connection has its own view of whether the link is alive, and it is better informed
            // than this object is. What this does decide is whether the report is kept.
            if (await SpoolAsync(message, cancellationToken).ConfigureAwait(false))
            {
                _logger.LogWarning(ex, "S{S}F{F} could not be delivered; it was spooled.", message.S, message.F);
            }
            else
            {
                _logger.LogWarning(ex, "S{S}F{F} could not be delivered.", message.S, message.F);
            }
        }
    }

    // ----------------------------------------------------------------- bodies

    private SecsItem Identity() => SecsItem.L(
        SecsItem.A(_options.ModelName).Named("MDLN"),
        SecsItem.A(_options.SoftwareRevision).Named("SOFTREV"));

    private static SecsItem AlarmIdItem(ulong alarmId) => GemItems.IdItem(alarmId);

    private static byte FirstByte(SecsItem? item)
    {
        if (item is null)
        {
            return 0xFF;
        }

        if (item.IsList)
        {
            return item.Count > 0 ? FirstByte(item[0]) : (byte)0xFF;
        }

        return item.TryGetSpan<byte>(out var bytes) && bytes.Length > 0 ? bytes[0] : (byte)0xFF;
    }

    /// <summary>Reads a command's <c>CPNAME</c>/<c>CPVAL</c> list - S2F41's, and S7F41's after it.</summary>
    /// <param name="list">The list, or <see langword="null"/> where the row carries none (S7F37).</param>
    /// <param name="parameters">The pairs, keyed by name.</param>
    /// <param name="faults">
    /// One <c>L,2 { CPNAME, CPACK }</c> per pair that could not be read and can still be named:
    /// <c>CPACK</c> 1 for a name that is not text, echoed as it arrived; 2 for a second value under
    /// a name already given; 3 for a name with no value, or with more than one item after it.
    /// </param>
    /// <returns>
    /// <see langword="true"/> when every pair was read - and only then may the command run.
    /// </returns>
    /// <remarks>
    /// <para>
    /// <strong>A list of n parameters is n.</strong> This used to skip a pair it could not read and
    /// keep the last of a repeated name, so a host that sent three parameters could have a command
    /// performed with two, or with a value it had sent and then overruled, and be told
    /// <c>HCACK</c> 0. The row has a code for exactly this - 3, "at least one parameter is
    /// invalid" - and a list in its reply to say which.
    /// </para>
    /// <para>
    /// A repeated name is refused rather than kept twice because
    /// <see cref="GemRemoteCommandContext.Parameters"/> holds one value per name: the second could
    /// not reach the handler, and a command run with one of them is a command the host did not
    /// send. A body that is not a list of pairs at all, or a pair with nothing in it to name, is
    /// refused the same way with nothing in the list.
    /// </para>
    /// </remarks>
    private static bool TryReadCommandParameters(
        SecsItem? list,
        out Dictionary<string, SecsItem> parameters,
        out List<SecsItem> faults)
    {
        parameters = new Dictionary<string, SecsItem>(StringComparer.Ordinal);
        faults = [];

        if (list is null)
        {
            return true;
        }

        if (!list.IsList)
        {
            return false;
        }

        var unnamed = false;

        foreach (var pair in list.Items)
        {
            if (pair is not { IsList: true, Count: 2 })
            {
                if (pair is { IsList: true, Count: > 0 } && pair[0].Format.IsText())
                {
                    faults.Add(ParameterFault(SecsItem.A(pair[0].GetString().TrimEnd()), IllegalFormat));
                }
                else
                {
                    unnamed = true;
                }

                continue;
            }

            if (!pair[0].Format.IsText())
            {
                faults.Add(ParameterFault(SecsItem.Decode(pair[0].ToByteArray()), UnknownName));
                continue;
            }

            var name = pair[0].GetString().TrimEnd();

            if (!parameters.TryAdd(name, pair[1]))
            {
                faults.Add(ParameterFault(SecsItem.A(name), IllegalValue));
            }
        }

        return faults.Count == 0 && !unnamed;
    }

    // CPACK's three named codes, the enum GemHost reads them back as - one item, one reading.
    private const GemCommandParameterAcknowledgement UnknownName = GemCommandParameterAcknowledgement.UnknownName;
    private const GemCommandParameterAcknowledgement IllegalValue = GemCommandParameterAcknowledgement.IllegalValue;
    private const GemCommandParameterAcknowledgement IllegalFormat = GemCommandParameterAcknowledgement.IllegalFormat;

    private static SecsItem ParameterFault(SecsItem name, GemCommandParameterAcknowledgement code)
        => SecsItem.L(name.Named("CPNAME"), SecsItem.B((byte)code).Named("CPACK"));

    /// <summary>Reads a list of identifiers, accepting whatever numeric format the host chose.</summary>
    /// <returns>
    /// One entry per element the host sent, in its order: the identifier, or <see langword="null"/>
    /// for an element that is not one.
    /// </returns>
    /// <remarks>
    /// <para>
    /// GEM says an identifier is "a number", not "a U4". Equipment that only accepts U4 works with
    /// the host it was tested against and fails with the next one, which is the single most common
    /// shape of SECS interop bug.
    /// </para>
    /// <para>
    /// <strong>A list of n is n, whatever this end could read.</strong> An element that is not an
    /// identifier - a zero-length <c>U4</c>, text that is not digits, a list - keeps its position
    /// as <see langword="null"/> rather than being dropped. It used to be dropped, and a list of
    /// one unreadable identifier then read as the list of none, which every row that takes one
    /// reads as <em>every</em>: S1F3 answered with every status variable, S2F37 switched every
    /// event, S2F33 deleted the report and S2F35 unlinked every report from the event. Only the
    /// host's own zero-length list means every, and a row that changes something refuses an
    /// element it cannot read where a row that answers puts a zero-length item in its place -
    /// E5's rule for an identifier the machine does not have, and an element nobody could read
    /// names none it has.
    /// </para>
    /// </remarks>
    private static List<ulong?> ReadIdList(SecsItem? item)
    {
        List<ulong?> ids = [];

        if (item is null)
        {
            return ids;
        }

        if (!item.IsList)
        {
            // A bare value where a list was expected is one identifier. Tolerated, because hosts
            // send it and refusing achieves nothing - and several in one item are that many. One
            // that cannot be read is still one position, not none.
            return GemItems.ReadIds(item);
        }

        foreach (var element in item.Items)
        {
            ids.Add(TryReadId(element, out var id) ? id : null);
        }

        return ids;
    }

    /// <summary>Narrows a positional identifier list to the <c>U4</c>s a model keys on.</summary>
    /// <returns>
    /// <see langword="false"/> when an element could not be read, or is a number no <c>U4</c>
    /// holds - which the old cast wrapped round onto a small identifier this machine may well have.
    /// </returns>
    private static bool TryNarrowIds(List<ulong?> ids, out uint[] narrowed, out bool unreadable)
    {
        narrowed = new uint[ids.Count];
        unreadable = false;

        for (var i = 0; i < ids.Count; i++)
        {
            if (ids[i] is not { } id)
            {
                unreadable = true;
                return false;
            }

            if (id > uint.MaxValue)
            {
                return false;
            }

            narrowed[i] = (uint)id;
        }

        return true;
    }

    /// <summary>Reads the one identifier a single-identifier row carries, bare or in a list of one.</summary>
    /// <returns>
    /// <see langword="false"/> when there is not exactly one, or it cannot be read, or no <c>U4</c>
    /// holds it. The caller answers that as an identifier it does not have - never as identifier
    /// zero, which is what an absent one used to become and which a machine may well declare.
    /// </returns>
    private static bool TryReadSingleId(SecsItem? item, out uint id)
    {
        id = 0;
        var ids = ReadIdList(item);

        if (ids is not [{ } only] || only > uint.MaxValue)
        {
            return false;
        }

        id = (uint)only;
        return true;
    }

    private static bool TryReadDataIdList(SecsItem? item, out ReadOnlySpan<SecsItem> entries)
    {
        entries = default;

        // <L[2] <DATAID> <L[n] ...>> - DATAID is echoed back by nothing here, so it is read and
        // ignored rather than validated.
        if (item is not { IsList: true, Count: 2 })
        {
            return false;
        }

        if (!item[1].IsList)
        {
            return false;
        }

        entries = item[1].Items;
        return true;
    }

    // Both of these moved to GemItems once there was a host in this assembly reading the same
    // fields from the other direction. Kept as forwarders so every call site here reads the same
    // as it did: the alternative was fifteen edits to prove nothing.
    private static bool TryReadId(SecsItem item, out ulong value) => GemItems.TryReadId(item, out value);

    private static bool TryParseTimestamp(string text, out DateTime value)
        => GemItems.TryParseTimestamp(text, out value);

    private enum LinkEvent
    {
        Selected,
        Deselected,
        RetryDue,
        HostEstablished,
        TransmitSpool,
        TraceDue,
    }

    /// <summary>One running trace: its definition, its timer, and the group it is filling.</summary>
    /// <remarks>
    /// The samples in <see cref="Values"/> are live items read from the model, so a trace holds
    /// pooled memory between reports - <see cref="GemTraceRequest.GroupSize"/> samples of it at
    /// most, which is why the group size is validated rather than trusted. Disposing the run
    /// returns them.
    /// </remarks>
    private sealed class TraceRun(GemEquipment owner, GemTraceRequest request) : IDisposable
    {
        internal GemEquipment Owner { get; } = owner;

        internal GemTraceRequest Request { get; } = request;

        internal List<SecsItem> Values { get; } = [];

        internal int Grouped { get; set; }

        internal ITimer? Timer { get; set; }

        internal int Taken { get; set; }

        internal DateTimeOffset LastSampleAt { get; set; }

        public void Dispose()
        {
            Timer?.Dispose();
            Timer = null;

            foreach (var value in Values)
            {
                value.Dispose();
            }

            Values.Clear();
            Grouped = 0;
        }
    }
}
