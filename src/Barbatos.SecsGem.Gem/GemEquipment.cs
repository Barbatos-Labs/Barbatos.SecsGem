// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Threading.Channels;
using Barbatos.SecsGem.Gem.Internal;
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
/// happen in the handler, under a lock, and what they set off comes behind the answer.
/// </para>
/// </remarks>
public sealed partial class GemEquipment : IAsyncDisposable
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
    private readonly IGemProcessMatrix? _matrix;
    private readonly GemProcessProgramAnswers _programAnswers;
    private readonly IGemProcessProgramVerifier? _verifier;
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

    // Programs acknowledged and still to be checked, each with a nudge of its own to the loop.
    private readonly ConcurrentQueue<GemFormattedProcessProgram> _toVerify = new();

    // Which side of each limit each variable was on, last time anybody looked. A crossing is a
    // change in this, and inside a deadband it is the only thing that knows the side. The limit it
    // was measured against is kept with it: a host that moves a limit has not made the variable
    // cross one, so a side measured against another limit is no side at all.
    private readonly ConcurrentDictionary<(uint Variable, byte Limit), (GemVariableLimit Limit, bool Above)> _sides = new();

    // Which alarms are in alarm right now, as opposed to which are allowed to report. S5F6 has to
    // answer the first question and S5F3 configures the second, so they cannot be the same set.
    private readonly ConcurrentDictionary<ulong, byte> _active = new();

    // One at a time: whether a report goes to the host or behind the ones it has not had yet, and what
    // the spool holds. Decided apart, a report sent by one thread overtakes one held by another. Never
    // kept while a message is on its way to the host.
    private readonly SemaphoreSlim _spoolLock = new(1, 1);

    // The head of the spool while it is being sent, which is the one held message the gate lets out.
    private SecsMessage? _spoolSending;
    private bool _spoolHeadOut;
    private bool _spoolHeadGone;
    private bool _spoolOutOfRoom;

    private GemSpoolState _spoolState;
    private volatile bool _spoolEndedOnline;
    private int _spoolActual;
    private int _spoolTotal;
    private int _spoolDiscarded;
    private DateTimeOffset? _spoolStart;
    private DateTimeOffset? _spoolFull;

    // The two above for a host, as ticks since a variable is read while the loop writes them. The first
    // stays when the spool ends, and nought is never.
    private long _spoolLastStart;
    private long _spoolLastFull;

    private GemCommunicationState _communication;
    private GemControlState _control;
    private GemControlState _previousControl;
    private readonly ControlGate _gateKeeper;
    private bool _remote;
    private bool _startReported;

    // It started in ATTEMPT ON-LINE and there has been no host to ask.
    private bool _awaitingHost;
    private SecsMessage? _farewell;
    private readonly ConcurrentQueue<GemControlState> _controlEvents = new();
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
    /// <param name="processMatrix">
    /// Which program this machine runs on which material. <see langword="null"/> means it keeps no
    /// such matrix, and S7F7 to S7F15 and S7F35 are not answered - see
    /// <see cref="ProcessMatrixMessages"/>.
    /// </param>
    /// <param name="processProgramVerifier">
    /// What checks a formatted program. <see langword="null"/> means nothing does: S7F31 is not
    /// answered and S7F23 is followed by no S7F27 - see
    /// <see cref="ProcessProgramVerificationMessages"/>.
    /// </param>
    /// <param name="processCapabilities">
    /// What this machine takes in a formatted program. <see langword="null"/> means it does not
    /// say, and S7F21 is not answered - see <see cref="ProcessCapabilitiesMessages"/>.
    /// </param>
    /// <remarks>
    /// The optional capabilities are parameters of their own types, so no two can be swapped by
    /// mistake, and a new one goes at the end.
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
        IGemProcessMatrix? processMatrix = null,
        IGemProcessProgramVerifier? processProgramVerifier = null,
        GemProcessCapabilities? processCapabilities = null)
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
        _matrix = processMatrix;
        _programAnswers = new GemProcessProgramAnswers(_programs, _formatted, _matrix, _logger);
        HostProcessPrograms = new GemHostProcessPrograms(new GemProcessProgramRequests(AskHostAsync, _logger));
        _verifier = processProgramVerifier;
        ProcessCapabilities = processCapabilities;

        _communication = options.CommunicationEnabled
            ? GemCommunicationState.WaitingToRetry
            : GemCommunicationState.Disabled;
        _control = options.DefaultControlState;
        _remote = options.DefaultControlState is not GemControlState.OnlineLocal;
        _awaitingHost = options.DefaultControlState is GemControlState.AttemptOnline;

        if (_spool is null && Model.StandardConstants.Declared.Where(IsAboutTheSpool).ToArray() is [var homeless, ..])
        {
            throw new ArgumentException(
                $"The model has {homeless}, and this machine has no spool to set it on. Give it one, or leave the constant out.",
                nameof(model));
        }

        Model.StandardVariables.ReadFrom(ReadStandardVariable);
        Model.StandardConstants.KeepIn(this);

        _gateKeeper = new ControlGate(this);
        _connection.PrimaryGate = _gateKeeper;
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
        (6, 17),   // Annotated Event Report Request
        (6, 21),   // Annotated Individual Report Request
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
    ];

    /// <summary>The process program messages that cover both kinds, answered when either store is configured.</summary>
    /// <remarks>
    /// Deleting a program, listing what is there and asking whether one is available are about the
    /// program and not about the form it came in. A machine that keeps only formatted programs
    /// answers these as one that keeps only unformatted ones does.
    /// </remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> SharedProcessProgramMessages { get; } =
    [
        (7, 17),   // Delete Process Program Send
        (7, 19),   // Current EPPD Request
        (7, 33),   // Process Program Available Request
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
    /// S7F17, S7F19 and S7F33 are not here, because they are about either kind of program:
    /// <see cref="SharedProcessProgramMessages"/> has them. Neither is S7F31, which has a program
    /// checked and not stored, and is in <see cref="ProcessProgramVerificationMessages"/>.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> FormattedProcessProgramMessages { get; } =
    [
        (7, 23),   // Formatted Process Program Send
        (7, 25),   // Formatted Process Program Request
    ];

    /// <summary>The verification request, answered only when a verifier is configured.</summary>
    /// <remarks>
    /// It needs no store: S7F31 brings a program to be checked and thrown away. The result follows
    /// its acknowledgement in S7F27, which this machine sends.
    /// </remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> ProcessProgramVerificationMessages { get; } =
    [
        (7, 31),   // Verification Request Send
    ];

    /// <summary>The capabilities request, answered only when the machine describes what it can do.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> ProcessCapabilitiesMessages { get; } =
    [
        (7, 21),   // Equipment Process Capabilities Request
    ];

    /// <summary>The messages of the material and process program matrix, answered only when there is one.</summary>
    /// <remarks>
    /// S7F35 also needs a program to send. A machine with no <see cref="IGemProcessProgramStore"/>
    /// answers it as it answers for material that has no program.
    /// </remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> ProcessMatrixMessages { get; } =
    [
        (7, 7),    // Process Program ID Request
        (7, 9),    // Material/Process Matrix Request
        (7, 11),   // Material/Process Matrix Update Send
        (7, 13),   // Delete Material/Process Matrix Entry Send
        (7, 15),   // Matrix Mode Select Send
        (7, 35),   // Process Program for MID Request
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
    /// there to give is not permission and is never held. That is why S6F5 is absent.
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
        (6, 9),    // Formatted Variable Send
        (6, 11),   // Event Report Send
        (6, 13),   // Annotated Event Report Send
        (6, 27),   // Trace Report Send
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

    /// <summary>Raised after the control state changes, and after the reply to a host that asked for it.</summary>
    /// <remarks>
    /// To have the host told, use <see cref="GemEquipmentModelBuilder.AddControlStateEvents"/>. An event
    /// triggered from here is too late for going off-line, because an off-line machine sends none.
    /// </remarks>
    public event EventHandler<GemControlStateChangedEventArgs>? ControlStateChanged;

    /// <summary>Raised when a host has set equipment constants, before it is told so.</summary>
    /// <remarks>
    /// Once for each S2F15 that was accepted and named at least one. This is where to save them: a
    /// restart begins with the <see cref="GemOptions"/> and the constants the application gives, and not
    /// with what a host set the time before. It is raised on the link's own loop, so a slow handler
    /// holds up every message behind it.
    /// </remarks>
    public event EventHandler<GemConstantsChangedEventArgs>? ConstantsChanged;

    /// <summary>Raised when a collection event happens, whether or not a host hears of it.</summary>
    /// <remarks>
    /// <para>
    /// An event the host has disabled is an event, and so is one that happens while the machine is off-line
    /// or the link is down. This is for what goes by the event itself: a job that a host has told to pause
    /// at one.
    /// </para>
    /// <para>
    /// It is raised before the report goes out, because a machine that is to stop cannot wait for a host to
    /// answer. A slow handler therefore holds the report up. An event of the spool is raised while the spool
    /// is held, so a handler that reports something itself must not wait for that.
    /// </para>
    /// </remarks>
    public event EventHandler<GemEventOccurredEventArgs>? EventOccurred;

    /// <summary>Gets what this equipment publishes.</summary>
    public GemEquipmentModel Model { get; }

    /// <summary>Gets the communication state.</summary>
    public GemCommunicationState CommunicationState => _communication;

    /// <summary>Gets the control state.</summary>
    public GemControlState ControlState => _control;

    /// <summary>Gets the control state before this one, or <see langword="null"/> when it has not changed yet.</summary>
    public GemControlState? PreviousControlState => _previousControl == 0 ? null : _previousControl;

    /// <summary>Gets a value indicating whether the control state is one of the two on-line ones.</summary>
    /// <remarks>
    /// Says nothing about the link: a machine can be on-line with no host there, and it is the one that
    /// keeps its reports. <see cref="IsCommunicating"/> is about the host.
    /// </remarks>
    public bool IsOnline => IsOnlineState(_control);

    /// <summary>Gets the process programs the host keeps, as this machine asks for them.</summary>
    /// <remarks>
    /// Needs no store at this end, and nothing registered: a machine that asks its host for a program
    /// may keep none itself.
    /// </remarks>
    public GemHostProcessPrograms HostProcessPrograms { get; }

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

    /// <summary>Gets a value indicating whether losing the host starts a spool.</summary>
    /// <remarks>
    /// A host can switch it with <see cref="GemStandardConstant.SpoolEnabled"/>. One that has started by
    /// then goes on until it has been emptied, which is what <see cref="SpoolState"/> tells.
    /// </remarks>
    public bool IsSpooling => _spool is not null && _options.SpoolingEnabled;

    /// <summary>Gets the spooling state.</summary>
    /// <remarks>
    /// <para>
    /// <see cref="GemSpoolState.Full"/> means the last attempt to hold a message was refused, or
    /// something had to be dropped to make room. It is defined that way rather than as "the count
    /// reached the capacity" because capacity belongs to the <see cref="IGemSpool"/>, and a custom
    /// one need not have a number to compare against. It ends when the spool does, and not when a
    /// transmit has made room: until then a spool that keeps the oldest takes nothing more, so what the
    /// host gets has no gap in the middle.
    /// </para>
    /// <para>
    /// <strong>Anything but <see cref="GemSpoolState.Inactive"/> stops this machine from starting a
    /// message</strong>, with a host there or not. Reports go behind the ones already held, and what is
    /// not held is dropped, until the host has sent S6F23 and had the last of them. Losing the host
    /// makes the spool active, and so does a report with nowhere to go. A host that comes back to an
    /// active spool with nothing in it finds it inactive: there is nothing it could ask for.
    /// </para>
    /// </remarks>
    public GemSpoolState SpoolState => _spoolState;

    /// <summary>Gets how many messages are held and not yet transmitted.</summary>
    /// <remarks>E30's SpoolCountActual, as this object has counted it.</remarks>
    public int SpoolCountActual => Volatile.Read(ref _spoolActual);

    /// <summary>Gets how many messages have been put to the spool since it last became active.</summary>
    /// <remarks>
    /// E30's SpoolCountTotal, which counts a message the spool had no room for as well. Those are in
    /// <see cref="SpoolCountDiscarded"/> too.
    /// </remarks>
    public int SpoolCountTotal => Volatile.Read(ref _spoolTotal);

    /// <summary>Gets how many messages were lost because the spool was full.</summary>
    /// <remarks>
    /// E30 leaves this to be inferred from the difference between total and actual. Counting it
    /// outright is cheaper than asking a host to do arithmetic to find out whether it missed
    /// anything.
    /// </remarks>
    public int SpoolCountDiscarded => Volatile.Read(ref _spoolDiscarded);

    /// <summary>Gets when the spool became active, or <see langword="null"/> when it is not.</summary>
    public DateTimeOffset? SpoolStartTime => _spoolStart;

    /// <summary>Gets when the spool last filled up, or <see langword="null"/> when it has not.</summary>
    public DateTimeOffset? SpoolFullTime => _spoolFull;

    /// <summary>Gets the time this equipment reports, including the offset its host's time gave it.</summary>
    /// <remarks>
    /// Never the operating system clock. S2F31 and <see cref="SynchronizeClockAsync"/> move this and
    /// nothing else, so a host's time changes what S2F18 answers and what timestamps reports carry,
    /// and changes nothing about the machine.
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
                        await OnLinkLostAsync(cancellationToken).ConfigureAwait(false);
                        break;

                    case LinkEvent.HostEstablished:
                        OnCommunicating("S1F13 from the host");
                        break;

                    case LinkEvent.OnlineRequestDue:
                        if (TryTakeAwaitedHost())
                        {
                            await RequestOnlineAsync(cancellationToken).ConfigureAwait(false);
                        }

                        break;

                    case LinkEvent.ControlEventDue:
                        await ReportControlEventAsync(cancellationToken).ConfigureAwait(false);
                        break;

                    case LinkEvent.TransmitSpool:
                        await TransmitSpoolAsync(cancellationToken).ConfigureAwait(false);
                        break;

                    case LinkEvent.HostFound:
                        await ReleaseEmptySpoolAsync(cancellationToken).ConfigureAwait(false);
                        break;

                    case LinkEvent.SpoolEmptied:
                        await ReportSpoolEndAsync(cancellationToken).ConfigureAwait(false);
                        break;

                    case LinkEvent.TraceDue:
                        await SampleTracesAsync(cancellationToken).ConfigureAwait(false);
                        await SampleReportTracesAsync(cancellationToken).ConfigureAwait(false);
                        break;

                    case LinkEvent.VerificationDue:
                        await VerifyNextProgramAsync(cancellationToken).ConfigureAwait(false);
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
    /// <para>
    /// The reports go out in S6F11, S6F13 or S6F3, as <see cref="GemOptions.EventReportForm"/> says.
    /// </para>
    /// </remarks>
    public ValueTask<bool> TriggerEventAsync(uint eventId, CancellationToken cancellationToken = default)
        => ReportEventAsync(eventId, _options.EventReportForm, values: null, cancellationToken);

    /// <summary>Reports a collection event with values that belong to this occurrence of it.</summary>
    /// <param name="eventId">The CEID.</param>
    /// <param name="values">
    /// What this report has for a variable, by its VID, in place of what the variable reads. Each is called once
    /// for every place the variable has in the report, and must return a new item. Not kept.
    /// </param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns><see langword="true"/> when a report went out.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="values"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">A value is for a variable that the model does not have.</exception>
    /// <remarks>
    /// <para>
    /// Which carrier has arrived is not a thing a machine can be asked: it belongs to the event. A data
    /// variable that reads it from a field has the field's last value, and an event that waited on a queue,
    /// or happened beside another, is then reported with the other's carrier.
    /// </para>
    /// <para>
    /// The host still decides what is in the report. A value for a variable that it did not link is never
    /// read, and one that it did link and is not here reads as it always does. Under the conditions
    /// <see cref="TriggerEventAsync(uint, CancellationToken)"/> has, and in the same form.
    /// </para>
    /// <para>
    /// The values are read before this returns, so a report that is spooled has them.
    /// </para>
    /// </remarks>
    public ValueTask<bool> TriggerEventAsync(
        uint eventId,
        IReadOnlyDictionary<uint, Func<SecsItem>> values,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);

        // Whether or not anybody is told of the event. A wrong VID that only shows once a host has linked
        // the report is a mistake that is found in the fab.
        foreach (var variableId in values.Keys)
        {
            if (!Model.Variables.ContainsKey(variableId))
            {
                throw new ArgumentException($"Variable {variableId} is not defined.", nameof(values));
            }
        }

        return ReportEventAsync(eventId, _options.EventReportForm, values, cancellationToken);
    }

    private async ValueTask<bool> ReportEventAsync(
        uint eventId,
        GemEventReportForm form,
        IReadOnlyDictionary<uint, Func<SecsItem>>? values,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        using var message = TryBuildEventReport(eventId, form, values);

        return message is not null && await SendOrSpoolAsync(message, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>An event has happened: its report, or <see langword="null"/> when nobody is to be told.</summary>
    private SecsMessage? TryBuildEventReport(
        uint eventId,
        GemEventReportForm form,
        IReadOnlyDictionary<uint, Func<SecsItem>>? values)
    {
        ApplyEventToTraces(eventId);

        try
        {
            // Built now whichever way this goes, because the values belong to the moment the event
            // happened. A spool that read them when a host finally came back would report the chamber
            // as it is now and date it an hour ago.
            //
            // Not when it is unknown, or the host has said it does not want it. Never spooled either way:
            // holding a report the host disabled would only deliver it later.
            return Model.IsEventEnabled(eventId) && MayReport ? BuildEventReport(eventId, form, values) : null;
        }
        finally
        {
            // After the values are read, so that what a handler does is not in them. A variable that could
            // not be read has the report fail, and the event has happened all the same.
            RaiseEventOccurred(eventId);
        }
    }

    /// <summary>What an event does that needs no report: the traces that wait for it, and the application.</summary>
    private void NoteEvent(uint eventId)
    {
        ApplyEventToTraces(eventId);
        RaiseEventOccurred(eventId);
    }

    private void RaiseEventOccurred(uint eventId)
    {
        // An event the machine does not have is a mistake of the application's, and none happened.
        if (!Model.Events.ContainsKey(eventId))
        {
            return;
        }

        try
        {
            EventOccurred?.Invoke(this, new GemEventOccurredEventArgs(eventId));
        }
        catch (Exception exception)
        {
            // The host is to hear of it whatever the application did.
            _logger.LogError(exception, "A handler of {Event} threw.", nameof(EventOccurred));
        }
    }

    /// <summary>Whether a report has anywhere to go: a host that is there, or a spool that waits for it.</summary>
    /// <remarks>Off-line it has neither. GEM keeps reports out of the spool there as well as off the link.</remarks>
    private bool MayReport => IsOnline && (IsCommunicating || IsSpooling || IsSpoolActive);

    private static bool IsOnlineState(GemControlState state)
        => state is GemControlState.OnlineLocal or GemControlState.OnlineRemote;

    /// <summary>Whether the host still has to fetch what it missed before it is told anything new.</summary>
    /// <remarks>Whatever the switch says now: it decides whether a spool starts, and not when one ends.</remarks>
    private bool IsSpoolActive => _spoolState != GemSpoolState.Inactive;

    /// <summary>Whether a message that is not kept can be sent.</summary>
    /// <remarks>Not in front of the spool: until that is empty, GEM drops a message that cannot go into it.</remarks>
    private bool MaySend => IsOnline && IsCommunicating && !IsSpoolActive;

    /// <summary>Sends a report, or holds it when the host is away or has not yet had the ones before it.</summary>
    /// <returns><see langword="true"/> when it was sent.</returns>
    private async ValueTask<bool> SendOrSpoolAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!IsCommunicating || IsSpoolActive)
        {
            await _spoolLock.WaitAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                // Looked at again, because the last held message may have gone out just now, and a report
                // put into an empty spool under a host that is there would wait for an S6F23 that host
                // has no reason to send.
                if (!IsCommunicating || (IsSpoolActive && !TryReleaseEmptySpool()))
                {
                    await SpoolAsync(message, cancellationToken).ConfigureAwait(false);
                    return false;
                }
            }
            finally
            {
                _spoolLock.Release();
            }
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
    /// <see cref="TriggerEventAsync(uint, CancellationToken)"/> has.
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

    /// <summary>Reports an event with every value named - S6F3, answered by S6F4.</summary>
    /// <param name="eventId">The CEID.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns><see langword="true"/> when a report went out.</returns>
    /// <remarks>
    /// <para>
    /// The reports a host linked, as <see cref="TriggerEventAsync(uint, CancellationToken)"/> sends them, with each one's
    /// <c>RPTID</c> as the <c>DSID</c> and each variable's name beside its value. A host can read it
    /// without knowing how the report was defined.
    /// </para>
    /// <para>
    /// Under the conditions <see cref="TriggerEventAsync(uint, CancellationToken)"/> has: an event the host disabled is not
    /// reported in any form. <see cref="GemOptions.EventReportForm"/> makes this the form of every
    /// event.
    /// </para>
    /// </remarks>
    public ValueTask<bool> SendDiscreteVariableDataAsync(
        uint eventId,
        CancellationToken cancellationToken = default)
        => ReportEventAsync(eventId, GemEventReportForm.DiscreteVariables, values: null, cancellationToken);

    /// <summary>Reports an event with groups of values the machine makes up - S6F3, answered by S6F4.</summary>
    /// <param name="data">The event and its values. <strong>Consumed by this call.</strong></param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns><see langword="true"/> when a report went out.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// For values that are no variable of this machine, so that no report could carry them. Under the
    /// conditions <see cref="TriggerEventAsync(uint, CancellationToken)"/> has, and held for a host that is away like it.
    /// </remarks>
    public ValueTask<bool> SendDiscreteVariableDataAsync(
        GemDiscreteData data,
        CancellationToken cancellationToken = default)
        => SendDiscreteAsync(data, null, cancellationToken);

    /// <summary>Reports an event with values a predefined form gives their names - S6F9, answered by S6F10.</summary>
    /// <param name="formCode">PFCD: the form, which the machine and the host agreed on beforehand.</param>
    /// <param name="data">
    /// The event and its values. <strong>Consumed by this call</strong>, and the names are not sent.
    /// </param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns><see langword="true"/> when a report went out.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <see cref="SendDiscreteVariableDataAsync(GemDiscreteData, CancellationToken)"/> without the
    /// names, for a machine that sends the same groups often.
    /// </remarks>
    public ValueTask<bool> SendFormattedVariableDataAsync(
        byte formCode,
        GemDiscreteData data,
        CancellationToken cancellationToken = default)
        => SendDiscreteAsync(data, formCode, cancellationToken);

    private async ValueTask<bool> SendDiscreteAsync(GemDiscreteData data, byte? formCode, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(data);

        // Built before anything is asked, so that the values are disposed whichever way this goes:
        // the caller was told they would be.
        using var message = new SecsMessage(6, formCode is null ? (byte)3 : (byte)9, replyExpected: _options.EventReportsExpectReply)
        {
            Name = formCode is null ? "DiscreteVariableDataSend" : "FormattedVariableSend",
            Item = data.ToItem((uint)Interlocked.Increment(ref _dataId), formCode),
        };

        if (data.EventId <= uint.MaxValue)
        {
            NoteEvent((uint)data.EventId);
        }

        if (data.EventId > uint.MaxValue || !Model.IsEventEnabled((uint)data.EventId) || !MayReport)
        {
            return false;
        }

        return await SendOrSpoolAsync(message, cancellationToken).ConfigureAwait(false);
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

    /// <summary>Answers S6F7 - the data this machine has under one DATAID, or nothing.</summary>
    /// <remarks>
    /// <para>
    /// <strong>Returns nothing by default</strong>, and S6F8 is then a list of nothing: the row has no
    /// code to say "not here" with.
    /// </para>
    /// <para>
    /// <strong>The values returned are consumed</strong> by the reply. Return fresh items each time,
    /// the way <c>GemVariable.Read</c> does.
    /// </para>
    /// </remarks>
    public Func<uint, GemDiscreteData?> AnswerDataTransfer { get; set; } = static _ => null;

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
    /// <strong>A machine without material ports by default</strong>, which S1F10 says with an empty
    /// list. The row has no acknowledgement code, so there is nowhere to put a refusal.
    /// </para>
    /// <para>
    /// A delegate rather than a model entry, because <c>TSIP</c> and <c>TSOP</c> are not variables:
    /// no <c>SVID</c> names them, S1F11 does not list them and S2F33 cannot report them.
    /// </para>
    /// </remarks>
    public Func<GemMaterialTransferStatus> AnswerMaterialTransferStatus { get; set; }
        = static () => default;

    /// <summary>Gets what this machine takes in a formatted process program, or <see langword="null"/> when it does not say.</summary>
    /// <remarks>S7F22 is written from it each time a host asks.</remarks>
    public GemProcessCapabilities? ProcessCapabilities { get; }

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

        if (!MayReport)
        {
            return false;
        }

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
                GemItems.Time(Now, _options.TimeFormat).Named("TIMESTAMP"),
                SecsItem.A(exceptionId).Named("EXID"),
                .. rest(),
            ]),
        };

        return await SendOrSpoolAsync(notice, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Says a terminal cannot show a message of several blocks - S10F7, which has no reply.</summary>
    /// <param name="terminalId">TID.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns><see langword="true"/> when it went out.</returns>
    /// <remarks>
    /// <para>
    /// The answer to an S10F5 beside its ACKC10, which has no code for it: a host that receives
    /// this sends the text again a block at a time, with S10F3. The machine decides when to send
    /// it, because only its <see cref="IGemTerminal"/> knows what the terminal can show.
    /// </para>
    /// <para>
    /// It is not spooled, for the reason <see cref="SendTerminalRequestAsync"/> is not: stream 10
    /// is about a person standing at a machine.
    /// </para>
    /// </remarks>
    public async ValueTask<bool> ReportMultiBlockNotAllowedAsync(
        byte terminalId = 0,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!MaySend)
        {
            return false;
        }

        using var message = new SecsMessage(10, 7, replyExpected: false)
        {
            Name = "MultiBlockNotAllowed",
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

    /// <summary>Tells the host what a check of a process program found - S7F27, confirmed by S7F28.</summary>
    /// <param name="verification">The program and what is wrong with it.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns><see langword="true"/> when the host confirmed it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="verification"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// A machine with an <see cref="IGemProcessProgramVerifier"/> sends these by itself, after each
    /// S7F31 it accepts and each S7F23 it stores. This is for one that finds something at another
    /// time, when an operator edits a program for instance.
    /// </para>
    /// <para>
    /// Not spooled: a host that comes back can ask for the check again, and a held result is about
    /// a program that may have been replaced since. S7F28 has no code, so a host has no way to
    /// refuse one.
    /// </para>
    /// </remarks>
    public async ValueTask<bool> ReportProcessProgramVerificationAsync(
        GemProcessProgramVerification verification,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(verification);

        if (!MaySend)
        {
            return false;
        }

        using var message = new SecsMessage(7, 27, replyExpected: true)
        {
            Name = "ProcessProgramVerificationSend",
            Item = GemProcessProgramVerificationCodec.Write(verification),
        };

        try
        {
            using var reply = await _connection.SendAsync(message, cancellationToken).ConfigureAwait(false);

            return true;
        }
        catch (SecsException ex)
        {
            _logger.LogWarning(ex, "S7F27 could not be delivered.");
            return false;
        }
    }

    /// <summary>Asks whether an S7F27 of many blocks may be sent - S7F29, answered by S7F30.</summary>
    /// <param name="length">LENGTH, how long the S7F27 will be.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// The PPGNT the host answered with. <see cref="GemProcessProgramGrant.Busy"/> when the link is
    /// down, and <see cref="GemProcessProgramGrant.WillNotAccept"/> for an answer without a code.
    /// </returns>
    /// <remarks>
    /// HSMS has no blocks, so <see cref="ReportProcessProgramVerificationAsync"/> does not ask
    /// first. This is for a host that expects to be asked.
    /// </remarks>
    public async ValueTask<GemProcessProgramGrant> InquireProcessProgramVerificationAsync(
        uint length,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!MaySend)
        {
            return GemProcessProgramGrant.Busy;
        }

        using var inquire = new SecsMessage(7, 29, replyExpected: true)
        {
            Name = "ProcessProgramVerificationInquire",
            Item = SecsItem.U4(length).Named("LENGTH"),
        };

        using var reply = await _connection.SendAsync(inquire, cancellationToken).ConfigureAwait(false);

        if (!GemItems.TryReadCode(reply.Item, out var code))
        {
            _logger.LogWarning("S7F30 carried no PPGNT, so the verification is not granted.");
            return GemProcessProgramGrant.WillNotAccept;
        }

        if (code < (byte)GemProcessProgramGrant.Other)
        {
            return (GemProcessProgramGrant)code;
        }

        _logger.LogInformation("S7F30 answered PPGNT {Code}, which the table reserves and does not name.", code);

        return GemProcessProgramGrant.Other;
    }

    /// <summary>Asks the host something that only an answer will do for.</summary>
    /// <remarks>
    /// An exception when there is nobody to ask, and not a refusal of the host's that it never made. An
    /// off-line machine asks nothing: E30 has it send no primary but the ones that get it on-line.
    /// </remarks>
    private async ValueTask<SecsMessage> AskHostAsync(SecsMessage primary, CancellationToken cancellationToken)
    {
        using (primary)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (!MaySend)
            {
                throw new SecsException(
                    $"S{primary.S}F{primary.F} was not sent: communication is {_communication}, control is {_control} and the spool is {_spoolState}, so there is no host to ask.");
            }

            return await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);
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
    /// then calls <see cref="TriggerEventAsync(uint, CancellationToken)"/>.
    /// </para>
    /// <para>
    /// <c>DATALENGTH</c> is passed through as the number the caller gave. The reference types it
    /// as a <c>U4</c> and says nothing about its units, so this does not name them either.
    /// </para>
    /// </remarks>
    public async ValueTask<GemMultiBlockGrant> InquireMultiBlockAsync(
        uint length,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!MaySend)
        {
            _logger.LogInformation(
                "S6F5 was not sent: communication is {Communication} and control is {Control}, so there is nobody to grant it.",
                _communication,
                _control);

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

        if (!MaySend)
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

    /// <summary>Asks the host what time it is, and takes that time as this equipment's - S2F17.</summary>
    /// <param name="cancellationToken">Cancels the question.</param>
    /// <returns>
    /// <see langword="true"/> when the clock was set. <see langword="false"/> when there was nobody to
    /// ask, or when S2F18 carried no time this end can read; the clock is then as it was.
    /// </returns>
    /// <remarks>
    /// <para>
    /// The other way round from S2F31, where the host decides when. A machine asks after a restart, or
    /// once a day: the offset is not kept when the process ends. When is the application's to say, so
    /// nothing here asks by itself.
    /// </para>
    /// <para>
    /// It moves <see cref="Now"/> and not the operating system clock, and
    /// <see cref="GemOptions.AcceptHostClockSet"/> has no say in it: that option is about a host that
    /// was not asked. The time is taken as the host wrote it, without a guess at how long the answer
    /// was on its way. <strong>Not spooled</strong>, since an old answer to this is a wrong one.
    /// </para>
    /// </remarks>
    public async ValueTask<bool> SynchronizeClockAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!MaySend)
        {
            return false;
        }

        using var request = new SecsMessage(2, 17, replyExpected: true) { Name = "DateAndTimeRequest" };
        using var reply = await _connection.SendAsync(request, cancellationToken).ConfigureAwait(false);

        if (!GemItems.TryReadTime(reply.Item, out var time))
        {
            _logger.LogWarning("S2F18 carried no TIME this end can read; the clock was not set.");

            return false;
        }

        MoveClockTo(time);

        return true;
    }

    /// <summary>Actuates the operator's on-line switch, which asks the host with S1F1.</summary>
    /// <param name="remote">Whether control goes to the host rather than to the machine.</param>
    /// <param name="cancellationToken">Gives the attempt up, which then ends as a refused one does.</param>
    /// <returns><see langword="true"/> when the equipment is on-line.</returns>
    /// <remarks>
    /// <para>
    /// <strong>From <see cref="GemControlState.EquipmentOffline"/> it is a question.</strong> The
    /// machine goes to <see cref="GemControlState.AttemptOnline"/> and sends S1F1. S1F2 puts it
    /// on-line. S1F0, no answer within T3, a link that is lost or a host that is not there puts it in
    /// <see cref="GemOptions.FailedOnlineControlState"/>, and none of them is an exception.
    /// </para>
    /// <para>
    /// <strong>From <see cref="GemControlState.HostOffline"/> it does nothing</strong> and returns
    /// <see langword="false"/>. The operator already wants the machine on-line there, and the host has
    /// not agreed yet. <see cref="GoOffline"/> first makes it a new attempt.
    /// </para>
    /// <para>
    /// <strong>On-line, this is the switch between local and remote</strong>, and it works whether a
    /// host is there or not. Only the operator has it: a machine that comes on-line, by either end's
    /// doing, gets whichever of the two was last chosen here, in any state.
    /// </para>
    /// </remarks>
    public async ValueTask<bool> GoOnlineAsync(bool remote = true, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        _remote = remote;

        // From one on-line state to the other there is nothing to attempt, and a machine that passed
        // through off-line on the way would abort whatever its host was asking.
        AnnounceControl(ChangeControl(OnlineState, "the operator chose between local and remote", IsOnlineState));

        var attempt = ChangeControl(
            GemControlState.AttemptOnline,
            "the operator asked to go on-line",
            static state => state == GemControlState.EquipmentOffline);

        if (attempt is null)
        {
            return IsOnline;
        }

        try
        {
            AnnounceControl(attempt);
        }
        catch
        {
            // An application that throws at the news must not leave the machine in a state that only the
            // end of an attempt leads out of.
            ChangeControl(_options.FailedOnlineControlState, "the attempt was not made", IsAttempt);
            throw;
        }

        return await RequestOnlineAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Actuates the operator's off-line switch.</summary>
    /// <returns><see langword="true"/> when the state changed.</returns>
    /// <remarks>
    /// It asks nobody. While an S1F1 of <see cref="GoOnlineAsync"/> waits for its answer the switch does
    /// nothing, as E30 has it: cancel that call instead. A machine that started in
    /// <see cref="GemControlState.AttemptOnline"/> and has had no host to ask yet does go off-line.
    /// </remarks>
    public bool GoOffline()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var change = ChangeControl(
            GemControlState.EquipmentOffline,
            "the operator went off-line",
            state => !IsAttempt(state) || _awaitingHost);

        AnnounceControl(change);

        return change is not null;
    }

    private GemControlState OnlineState => _remote ? GemControlState.OnlineRemote : GemControlState.OnlineLocal;

    private static bool IsAttempt(GemControlState state) => state == GemControlState.AttemptOnline;

    /// <summary>Says once that a machine which started in the attempt has a host to ask.</summary>
    private bool TryTakeAwaitedHost()
    {
        lock (_gate)
        {
            var awaited = _awaitingHost;
            _awaitingHost = false;

            return awaited;
        }
    }

    /// <summary>Sends the S1F1 of the attempt, and leaves the attempt whatever comes of it.</summary>
    private async ValueTask<bool> RequestOnlineAsync(CancellationToken cancellationToken)
    {
        var allowed = false;
        var reason = "there is no host to ask";

        try
        {
            if (IsCommunicating)
            {
                reason = "S1F1 was not answered";

                using var request = new SecsMessage(1, 1, replyExpected: true) { Name = "AreYouThere" };
                using var reply = await _connection.SendAsync(request, cancellationToken).ConfigureAwait(false);

                // The host has no model name to give, so what it sent with S1F2 is not looked at.
                allowed = reply is { S: 1, F: 2 };
                reason = $"S{reply.S}F{reply.F} from the host";
            }
        }
        catch (SecsException exception)
        {
            reason = exception is SecsRefusedException ? "the host refused S1F1" : reason;
            _logger.LogInformation(exception, "The host did not let the equipment go on-line.");
        }
        finally
        {
            AnnounceControl(ChangeControl(
                allowed ? OnlineState : _options.FailedOnlineControlState,
                reason,
                IsAttempt));
        }

        return allowed;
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

        // S7F23 and S7F31 may be followed by an S7F27 with what the check found, and that has to
        // come after the acknowledgement.
        if (transaction.S == 7 && transaction.F is 23 or 31)
        {
            await HandleFormattedProgramAsync(transaction, cancellationToken).ConfigureAwait(false);
            return;
        }

        // S1F15 and S1F17 change what this machine does with the next message, so the state changes
        // before their answer. Whoever is told about it is told after.
        if (transaction.S == 1 && transaction.F is 15 or 17)
        {
            await HandleControlRequestAsync(transaction, cancellationToken).ConfigureAwait(false);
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
            (2, 13) => OnConstantRequest(transaction.Message),
            (2, 15) => OnNewConstants(transaction.Message),
            (2, 17) => OnTimeRequest(),
            (2, 29) => OnConstantNamelist(transaction.Message),
            (2, 23) => OnTraceInitialize(transaction.Message),
            (6, 29) => OnTraceReportRequest(transaction.Message),
            (17, 1) => OnReportCreate(transaction.Message),
            (17, 3) => OnReportDelete(transaction.Message),
            (17, 5) => OnReportTraceCreate(transaction.Message),
            (17, 7) => OnReportTraceDelete(transaction.Message),
            (17, 9) => OnReportLink(transaction.Message),
            (17, 11) => OnReportUnlink(transaction.Message),
            (17, 13) => OnReportTraceReset(transaction.Message),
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
            (6, 15) => OnEventReportRequest(transaction.Message, annotated: false),
            (6, 19) => OnIndividualReportRequest(transaction.Message),
            (6, 7) => OnDataTransferRequest(transaction.Message),
            (6, 17) => OnEventReportRequest(transaction.Message, annotated: true),
            (6, 21) => OnAnnotatedIndividualReportRequest(transaction.Message),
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
            (7, 11) or (7, 13) => await OnMatrixChangeAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (7, 15) => await OnMatrixModeAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (7, 17) => await OnProgramDeleteAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            (7, 19) => await OnProgramListAsync(cancellationToken).ConfigureAwait(false),
            (7, 21) => OnProcessCapabilitiesRequest(),
            (7, _) => await _programAnswers.AnswerAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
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

        // After the reply, because the conversation opens with a report of the control state and a
        // host waits for its S1F14 first. Posted to this object's loop and not applied here, because
        // this handler runs on the connection's dispatch loop while the equipment's own S1F13 may
        // still be in flight on the GEM loop - and two writers to the communication state is exactly
        // how an established conversation gets overwritten with WaitingToRetry a moment later.
        if (transaction is { S: 1, F: 13 } && _options.CommunicationEnabled)
        {
            _events.Writer.TryWrite(LinkEvent.HostEstablished);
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

        if (ReferenceEquals(_connection.PrimaryGate, _gateKeeper))
        {
            _connection.PrimaryGate = null;
        }

        StopRetry();

        // Traces hold a timer each and a part-filled group of pooled items, so they are released
        // rather than left to a finalizer that items do not have.
        CancelAllTraces("the equipment was disposed");
        DeleteEveryReportTrace();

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
            await StopCommunicatingAsync(
                GemCommunicationState.Disabled,
                "communication is disabled by configuration",
                cancellationToken).ConfigureAwait(false);
            return;
        }

        if (!_connection.IsSelected)
        {
            await StopCommunicatingAsync(GemCommunicationState.WaitingToRetry, "no link", cancellationToken).ConfigureAwait(false);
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
            DeleteEveryReportTrace();

            // Model.Reset has already dropped the limits, and a side is only good for the limit it
            // was measured against. This is so that they do not pile up.
            _sides.Clear();
        }

        // Nothing about the control state. An operator who took the machine off-line has not changed
        // their mind because the link came back.
        SetCommunication(GemCommunicationState.Communicating, reason);

        // Starting on-line is entering it, and GEM has an event for that. The first host hears it.
        if (!_startReported && IsOnline)
        {
            QueueControlEvent(_control);
        }

        _startReported = true;

        // And starting in the attempt is asking the first host there is. On the loop, because this is
        // inside the exchange that found it.
        _events.Writer.TryWrite(LinkEvent.OnlineRequestDue);
        _events.Writer.TryWrite(LinkEvent.HostFound);
    }

    private ValueTask OnLinkLostAsync(CancellationToken cancellationToken)
    {
        StopRetry();

        return StopCommunicatingAsync(
            _options.CommunicationEnabled ? GemCommunicationState.WaitingToRetry : GemCommunicationState.Disabled,
            "the link is no longer selected",
            cancellationToken);
    }

    /// <summary>Leaves COMMUNICATING, if that is where this is, and starts spooling when it was.</summary>
    /// <remarks>
    /// Losing the host is what makes a spool active, and not the first report that finds it gone. A
    /// machine that starts without a host has lost none, so there it is the first report.
    /// </remarks>
    private async ValueTask StopCommunicatingAsync(
        GemCommunicationState state,
        string reason,
        CancellationToken cancellationToken)
    {
        var lost = IsCommunicating;

        SetCommunication(state, reason);

        if (!lost || !IsSpooling)
        {
            return;
        }

        await _spoolLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            await ActivateSpoolAsync("communication with the host was lost", cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _spoolLock.Release();
        }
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

    /// <summary>Changes the control state and tells nobody yet.</summary>
    /// <param name="state">The state to be in.</param>
    /// <param name="reason">Why.</param>
    /// <param name="from">Which states this may be left from, so that neither end undoes what the other does at the same moment.</param>
    /// <returns>What there is to tell, or <see langword="null"/> when nothing changed.</returns>
    private GemControlStateChangedEventArgs? ChangeControl(
        GemControlState state,
        string? reason,
        Func<GemControlState, bool> from)
    {
        GemControlState previous;

        lock (_gate)
        {
            previous = _control;

            if (previous == state || !from(previous))
            {
                return null;
            }

            _previousControl = previous;
            _control = state;
            _awaitingHost = false;
        }

        _logger.LogInformation("Control state {Previous} -> {Current} ({Reason}).", previous, state, reason);

        return new GemControlStateChangedEventArgs(previous, state, reason);
    }

    /// <summary>Tells the application, and has the loop tell the host.</summary>
    private void AnnounceControl(GemControlStateChangedEventArgs? change)
    {
        if (change is null)
        {
            return;
        }

        try
        {
            ControlStateChanged?.Invoke(this, change);
        }
        finally
        {
            // An attempt is no event, and nor is one that failed: the machine was off-line all along.
            // The host hears of the rest whatever the application did.
            if (!IsAttempt(change.Current) && (IsOnlineState(change.Current) || !IsAttempt(change.Previous)))
            {
                QueueControlEvent(change.Current);
            }
        }
    }

    private void QueueControlEvent(GemControlState state)
    {
        if (Model.ControlStateEvents is null)
        {
            return;
        }

        _controlEvents.Enqueue(state);
        _events.Writer.TryWrite(LinkEvent.ControlEventDue);
    }

    /// <summary>Reports the next control state event, on this object's own loop so that they go in order.</summary>
    private async ValueTask ReportControlEventAsync(CancellationToken cancellationToken)
    {
        if (!_controlEvents.TryDequeue(out var state) || Model.ControlStateEvents is not { } events)
        {
            return;
        }

        var eventId = state switch
        {
            GemControlState.OnlineLocal => events.Local,
            GemControlState.OnlineRemote => events.Remote,
            _ => events.Offline,
        };

        try
        {
            await ReportControlEventAsync(eventId, eventId == events.Offline, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A variable that could not be read, most likely, and this is the loop that keeps the
            // conversation with the host going.
            _logger.LogError(exception, "Collection event {EventId} for control state {State} was not reported.", eventId, state);
        }
    }

    private async ValueTask ReportControlEventAsync(uint eventId, bool offline, CancellationToken cancellationToken)
    {
        if (!offline || IsOnline)
        {
            await TriggerEventAsync(eventId, cancellationToken).ConfigureAwait(false);
            return;
        }

        // The one report an off-line machine sends. It is not kept when there is no host to have it:
        // nothing is, off-line.
        NoteEvent(eventId);

        // Nor does it go in front of what the host has not had yet. S1F16, or the abort of whatever the
        // host asks next, says the same.
        if (!IsCommunicating || IsSpoolActive || !Model.IsEventEnabled(eventId))
        {
            return;
        }

        using var farewell = BuildEventReport(eventId, _options.EventReportForm);

        Volatile.Write(ref _farewell, farewell);

        try
        {
            await SendReportAsync(farewell, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            Volatile.Write(ref _farewell, null);
        }
    }

    // ----------------------------------------------------------------- inbound, stream 1

    private SecsMessage OnAreYouThere() => new(1, 2, replyExpected: false)
    {
        Name = "OnLineData",

        Item = Identity(),
    };

    private SecsMessage OnMaterialTransferStatus()
    {
        var status = AnswerMaterialTransferStatus();

        // An empty list is a machine without material ports. One port alone is still two entries, and
        // the one that is not there is empty: a list of one could not say which it was about.
        return new SecsMessage(1, 10, replyExpected: false)
        {
            Name = "MaterialTransferStatusData",
            Item = status.IsEmpty
                ? SecsItem.L()
                : SecsItem.L(
                    Port((byte?)status.InputPort).Named("TSIP"),
                    Port((byte?)status.OutputPort).Named("TSOP")),
        };

        static SecsItem Port(byte? code) => code is { } known ? SecsItem.B(known) : SecsItem.B();
    }

    private SecsMessage OnEstablishCommunications()
    {
        // Whether to accept depends only on configuration, so the answer can be given here. What
        // follows from accepting is in HandleAsync, behind the reply.
        var accepted = _options.CommunicationEnabled;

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

    private async ValueTask HandleControlRequestAsync(SecsTransaction transaction, CancellationToken cancellationToken)
    {
        var (reply, change) = transaction.F == 15 ? OnRequestOffline() : OnRequestOnline();

        using (reply)
        {
            try
            {
                if (transaction.ReplyExpected)
                {
                    await transaction.ReplyAsync(reply, cancellationToken).ConfigureAwait(false);
                }
            }
            finally
            {
                // Also when the reply could not be sent: the state has changed all the same.
                AnnounceControl(change);
            }
        }
    }

    private (SecsMessage Reply, GemControlStateChangedEventArgs? Change) OnRequestOffline()
    {
        var change = ChangeControl(GemControlState.HostOffline, "S1F15 from the host", IsOnlineState);

        return (new SecsMessage(1, 16, replyExpected: false)
        {
            Name = "OffLineAcknowledge",
            Item = SecsItem.B((byte)GemOfflineAcknowledgement.Acknowledged).Named("OFLACK"),
        }, change);
    }

    private (SecsMessage Reply, GemControlStateChangedEventArgs? Change) OnRequestOnline()
    {
        // Local or remote is the operator's switch, and the host has no say in it. Nor has it in the
        // equipment's own off-line: E30 gives that ONLACK 1, and answering 0 would promise a
        // transition that is not going to happen.
        var change = ChangeControl(
            OnlineState,
            "S1F17 from the host",
            static state => state == GemControlState.HostOffline);

        var onlack = change is not null ? GemOnlineAcknowledgement.Accepted
            : IsOnline ? GemOnlineAcknowledgement.AlreadyOnline
            : GemOnlineAcknowledgement.Refused;

        return (new SecsMessage(1, 18, replyExpected: false)
        {
            Name = "OnLineAcknowledge",
            Item = SecsItem.B((byte)onlack).Named("ONLACK"),
        }, change);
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

        if (eac == GemEquipmentConstantAcknowledgement.Accepted && !TryWriteConstants(pending))
        {
            eac = GemEquipmentConstantAcknowledgement.OutOfRange;
        }

        if (eac == GemEquipmentConstantAcknowledgement.Accepted && pending.Count > 0)
        {
            RaiseConstantsChanged([.. pending.Select(static one => one.Constant.Id).Distinct()]);
        }

        return new SecsMessage(2, 16, replyExpected: false)
        {
            Name = "NewEquipmentConstantAcknowledge",
            Item = SecsItem.B((byte)eac).Named("EAC"),
        };
    }

    /// <summary>Writes every one of the constants, or leaves them all as they were.</summary>
    /// <remarks>
    /// An EAC that is not nought tells the host that nothing changed, whichever one it was about. The
    /// machine is asked about all of them first where it can say, and what was written before a refusal
    /// is written back where it could not.
    /// </remarks>
    private bool TryWriteConstants(List<(GemEquipmentConstant Constant, SecsItem Value)> values)
    {
        if (values.Exists(static one => one.Constant.Check is { } check && !check(one.Value)))
        {
            return false;
        }

        var before = new Stack<(GemEquipmentConstant Constant, SecsItem Value)>(values.Count);
        var isWritten = false;

        try
        {
            isWritten = values.TrueForAll(one =>
            {
                var value = one.Constant.Read();

                // Before it is tried and not after: a delegate that throws may have got half way.
                before.Push((one.Constant, value));

                if (one.Constant.Write!(one.Value))
                {
                    return true;
                }

                // It refused, so it has nothing to take back.
                before.Pop().Value.Dispose();
                return false;
            });

            return isWritten;
        }
        finally
        {
            // Backwards, for a constant that the host named twice.
            while (before.TryPop(out var one))
            {
                using (one.Value)
                {
                    if (!isWritten)
                    {
                        WriteBack(one.Constant, one.Value);
                    }
                }
            }
        }
    }

    private void RaiseConstantsChanged(uint[] constantIds)
    {
        try
        {
            ConstantsChanged?.Invoke(this, new GemConstantsChangedEventArgs(constantIds));
        }
        catch (Exception exception)
        {
            // They are in force, and that is what the host is to be told.
            _logger.LogError(exception, "A handler of {Event} threw.", nameof(ConstantsChanged));
        }
    }

    private void WriteBack(GemEquipmentConstant constant, SecsItem value)
    {
        try
        {
            if (constant.Write!(value))
            {
                return;
            }

            _logger.LogError("Equipment constant {Constant} did not take its own value back; the host was told that it did not change.", constant.Id);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Equipment constant {Constant} did not take its own value back; the host was told that it did not change.", constant.Id);
        }
    }

    private static bool IsAboutTheSpool(GemStandardConstant constant)
        => constant is GemStandardConstant.MaxSpoolTransmit
            or GemStandardConstant.OverWriteSpool
            or GemStandardConstant.SpoolEnabled;

    internal SecsItem ReadStandardConstant(GemStandardConstant constant) => constant switch
    {
        GemStandardConstant.EstablishCommunicationsTimeout => SecsItem.U2((ushort)Math.Clamp(
            Math.Ceiling(_options.EstablishCommunicationsRetryInterval.TotalSeconds),
            1d,
            ushort.MaxValue)),
        GemStandardConstant.MaxSpoolTransmit => SecsItem.U4((uint)Math.Max(0, _options.MaxSpoolTransmit)),
        GemStandardConstant.OverWriteSpool => SecsItem.Boolean(_spool!.Overflow is GemSpoolOverflowPolicy.DiscardOldest),
        GemStandardConstant.SpoolEnabled => SecsItem.Boolean(_options.SpoolingEnabled),
        GemStandardConstant.WBitS5 => SecsItem.Boolean(_options.AlarmReportsExpectReply),
        GemStandardConstant.WBitS6 => SecsItem.Boolean(_options.EventReportsExpectReply),
        GemStandardConstant.TimeFormat => SecsItem.U1((byte)_options.TimeFormat),
        _ => throw new ArgumentOutOfRangeException(nameof(constant), constant, "The builder let it through."),
    };

    /// <summary>Sets one of the constants GEM names, or says whether it would.</summary>
    /// <returns><see langword="false"/> for a value it cannot have, and then nothing has changed.</returns>
    internal bool SetStandardConstant(GemStandardConstant constant, SecsItem value, bool isTrial)
    {
        var isNumber = GemItems.TryReadU4(value, out var number);

        // A number other than 0 and 1 is no answer to a question of yes or no.
        var isOn = value is { Format: SecsFormat.Boolean, Count: 1 }
            ? value.FirstValue<bool>()
            : isNumber && number <= 1 ? number == 1 : (bool?)null;

        var isInRange = constant switch
        {
            GemStandardConstant.EstablishCommunicationsTimeout => isNumber && number is > 0 and <= ushort.MaxValue,
            GemStandardConstant.MaxSpoolTransmit => isNumber && number <= int.MaxValue,
            GemStandardConstant.TimeFormat => isNumber && number <= (uint)SecsTimeFormat.Extended,
            _ => isOn is not null,
        };

        if (!isInRange || isTrial)
        {
            return isInRange;
        }

        switch (constant)
        {
            case GemStandardConstant.EstablishCommunicationsTimeout:
                _options.EstablishCommunicationsRetryInterval = TimeSpan.FromSeconds(number);
                break;

            case GemStandardConstant.MaxSpoolTransmit:
                _options.MaxSpoolTransmit = (int)number;
                break;

            case GemStandardConstant.OverWriteSpool:
                // Both, so that saving the options saves this one as well.
                _spool!.Overflow = _options.SpoolOverflow = isOn is true
                    ? GemSpoolOverflowPolicy.DiscardOldest
                    : GemSpoolOverflowPolicy.DiscardNewest;
                break;

            case GemStandardConstant.SpoolEnabled:
                _options.SpoolingEnabled = isOn is true;
                break;

            case GemStandardConstant.WBitS5:
                _options.AlarmReportsExpectReply = isOn is true;
                break;

            case GemStandardConstant.WBitS6:
                _options.EventReportsExpectReply = isOn is true;
                break;

            case GemStandardConstant.TimeFormat:
                _options.TimeFormat = (SecsTimeFormat)number;
                break;
        }

        return true;
    }

    private SecsMessage OnTimeRequest() => new(2, 18, replyExpected: false)
    {
        Name = "DateAndTimeData",
        Item = GemItems.Time(Now, _options.TimeFormat),
    };

    // An offset, not a clock change. See the remarks on GemOptions.AcceptHostClockSet.
    private void MoveClockTo(DateTime time) => _clockOffset = time - _timeProvider.GetUtcNow().UtcDateTime;

    private SecsMessage OnTimeSet(SecsMessage request)
    {
        var tiack = GemTimeAcknowledgement.Error;

        if (_options.AcceptHostClockSet && GemItems.TryReadTime(request.Item, out var requested))
        {
            MoveClockTo(requested);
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

    private SecsMessage OnEnableEvent(SecsMessage request)
    {
        var erack = GemEnableEventAcknowledgement.UnknownEvent;

        if (request.Item is { IsList: true, Count: 2 } body)
        {
            // ERACK's one refusal for a CEED nobody could read, for an element that is not a CEID and
            // for one no U4 holds. Dropping it instead is what made a list of one unreadable CEID switch every
            // event on the machine, since the empty list is E30's "all of them".
            erack = GemItems.TryReadSwitch(body[0], 0xFF, out var enabled) && TryNarrowIds(ReadIdList(body[1]), out var ids, out _)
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
            // Both encodings, on purpose: E5 types ALED as B[1] with bit 8 meaning enable, and some
            // hosts send a BOOLEAN. Anything else says neither on nor off, and is refused.
            var isRead = GemItems.TryReadSwitch(body[0], 0x80, out var enabled);

            // A zero-length ALID means "every alarm", and so does an explicit zero.
            var alarmId = body[1].Count == 0
                ? 0UL
                : TryReadId(body[1], out var id) ? id : ulong.MaxValue;

            if (isRead && alarmId != ulong.MaxValue)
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

    private async ValueTask<SecsMessage?> OnProgramListAsync(CancellationToken cancellationToken)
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

        return new SecsMessage(7, 20, replyExpected: false)
        {
            Name = "CurrentEppdData",
            Item = SecsItem.L(entries),
        };
    }

    private SecsMessage? OnProcessCapabilitiesRequest() => ProcessCapabilities is not { } capabilities
        ? null
        : new SecsMessage(7, 22, replyExpected: false)
        {
            Name = "EquipmentProcessCapabilitiesData",
            Item = GemProcessCapabilitiesCodec.Write(capabilities),
        };

    /// <summary>Answers S7F23 and S7F31, and has the program checked once the answer is out.</summary>
    /// <remarks>
    /// S7F23 stores the program and S7F31 does not; everything after the acknowledgement is the
    /// same. The check runs in <see cref="RunAsync"/>'s loop and not here, so that a long one, or a
    /// host that asks something else before it answers S7F27, does not hold up the link.
    /// </remarks>
    private async ValueTask HandleFormattedProgramAsync(SecsTransaction transaction, CancellationToken cancellationToken)
    {
        var store = transaction.F == 23 ? _formatted : null;

        if (store is null && (transaction.F == 23 || _verifier is null))
        {
            _logger.LogWarning("S7F{F} reached a machine with nothing to answer it.", transaction.F);
            return;
        }

        var acknowledgement = GemFormattedProcessProgramCodec.TryRead(transaction.Message.Item, out var program);

        if (program is not null && store is not null)
        {
            acknowledgement = await store.SaveAsync(program, cancellationToken).ConfigureAwait(false);
        }

        if (transaction.ReplyExpected)
        {
            using var reply = new SecsMessage(7, (byte)(transaction.F + 1), replyExpected: false)
            {
                Name = transaction.F == 23 ? "FormattedProcessProgramAcknowledge" : "VerificationRequestAcknowledge",
                Item = SecsItem.B((byte)acknowledgement).Named("ACKC7"),
            };

            await transaction.ReplyAsync(reply, cancellationToken).ConfigureAwait(false);
        }

        if (_verifier is not null && program is not null && acknowledgement == GemProcessProgramAcknowledgement.Accepted)
        {
            _toVerify.Enqueue(program);
            _events.Writer.TryWrite(LinkEvent.VerificationDue);
        }
    }

    private async ValueTask VerifyNextProgramAsync(CancellationToken cancellationToken)
    {
        if (_verifier is null || !_toVerify.TryDequeue(out var program))
        {
            return;
        }

        GemProcessProgramVerification verification;

        try
        {
            verification = await _verifier.VerifyAsync(program, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "The verifier threw on process program '{Id}'.", program.Id);

            // The host was told a result would come, so it gets one.
            verification = new GemProcessProgramVerification(
                program.Id,
                [new GemProcessProgramError(GemProcessProgramErrorCode.Described, 0, "the program could not be checked")]);
        }

        if (!await ReportProcessProgramVerificationAsync(verification, cancellationToken).ConfigureAwait(false))
        {
            _logger.LogWarning("The verification of process program '{Id}' did not reach the host.", program.Id);
        }
    }

    /// <summary>Answers S7F11, which puts entries in the matrix, and S7F13, which takes them out.</summary>
    /// <remarks>
    /// <c>LengthError</c> for a body that cannot be read, which is what S7F3 answers for one,
    /// because ACKC7 has nothing closer.
    /// </remarks>
    private async ValueTask<SecsMessage?> OnMatrixChangeAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (_matrix is null)
        {
            return null;
        }

        var acknowledgement = GemProcessProgramAcknowledgement.LengthError;

        if (GemProcessMatrixCodec.Read(request.Item) is { } entries)
        {
            acknowledgement = request.F == 11
                ? await _matrix.UpdateAsync(entries, cancellationToken).ConfigureAwait(false)
                : await _matrix.DeleteAsync(entries, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            _logger.LogWarning("S7F{F} did not carry matrix entries this end can read, so nothing changed.", request.F);
        }

        return new SecsMessage(7, (byte)(request.F + 1), replyExpected: false)
        {
            Name = request.F == 11 ? "MatrixUpdateAcknowledge" : "DeleteMatrixEntryAcknowledge",
            Item = SecsItem.B((byte)acknowledgement).Named("ACKC7"),
        };
    }

    private async ValueTask<SecsMessage?> OnMatrixModeAsync(SecsMessage request, CancellationToken cancellationToken)
    {
        if (_matrix is null)
        {
            return null;
        }

        var acknowledgement = GemProcessProgramAcknowledgement.ModeUnsupported;

        if (request.Item is { Count: 1 } item && GemItems.TryReadCode(item, out var mode))
        {
            acknowledgement = await _matrix.SelectModeAsync(mode, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            _logger.LogWarning("S7F15 did not carry an MMODE this end can read, so no mode was selected.");
        }

        return new SecsMessage(7, 16, replyExpected: false)
        {
            Name = "MatrixModeSelectAcknowledge",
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

        if (trace.Period <= TimeSpan.Zero || trace.Period < _options.MinTracePeriod)
        {
            return GemTraceAcknowledgement.InvalidPeriod;
        }

        if (trace.GroupSize < 1 || trace.GroupSize > trace.TotalSamples || trace.GroupSize > _options.MaxTraceGroupSize)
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
                GemItems.Time(run.LastSampleAt.UtcDateTime, _options.TimeFormat).Named("STIME"),
                samples),
        };

        // The same path an event report takes, so a group that cannot be delivered is spooled
        // rather than dropped. SMPLN and STIME describe the last sample in the group, which is
        // what lets a host put a late group back in order.
        await SendOrSpoolAsync(message, cancellationToken).ConfigureAwait(false);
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
            acknowledgement = await DisplayAsync(_terminal, new GemTerminalMessage(terminalId, blocks), cancellationToken)
                .ConfigureAwait(false);
        }

        return new SecsMessage(10, multiBlock ? (byte)6 : (byte)4, replyExpected: false)
        {
            Name = multiBlock ? "MultiBlockTerminalDisplayAcknowledge" : "TerminalDisplayAcknowledge",
            Item = SecsItem.B((byte)acknowledgement).Named("ACKC10"),
        };
    }

    /// <summary>Shows a message, and has it wait for an operator when the terminal takes it.</summary>
    private async ValueTask<GemTerminalAcknowledgement> DisplayAsync(
        IGemTerminal terminal,
        GemTerminalMessage message,
        CancellationToken cancellationToken)
    {
        var withdraw = _unrecognized.Add(message);
        var acknowledgement = GemTerminalAcknowledgement.WillNotDisplay;

        try
        {
            return acknowledgement = await terminal.DisplayAsync(message, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (acknowledgement is not GemTerminalAcknowledgement.Accepted)
            {
                withdraw();
            }
        }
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
            acknowledgement = await DisplayAsync(_terminal, new GemTerminalMessage(0, blocks, isBroadcast: true), cancellationToken)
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
    /// carries a body in both directions without changing anything on the machine. Off-line it is
    /// aborted like the rest, and the host learns the same from that.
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

    private SecsMessage OnEventReportRequest(SecsMessage request, bool annotated)
    {
        // An identifier that cannot be read is one this machine does not have - never event zero,
        // which is what it used to default to and which a machine may well declare.
        var known = TryReadSingleId(request.Item, out var eventId) && Model.Events.ContainsKey(eventId);

        // Answered even when the event is disabled. S2F37 governs what the equipment sends on its
        // own; a host asking directly has already said it wants this one now.
        return new SecsMessage(6, annotated ? (byte)18 : (byte)16, replyExpected: false)
        {
            Name = annotated ? "AnnotatedEventReportData" : "EventReportData",
            Item = known ? EventReportBody(eventId, annotated) : SecsItem.L(),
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
        // An RPTID that cannot be read is no report, never report zero, and one that is not defined
        // has no variables. Both are an empty list, which is all S6F22 can say.
        var readable = TryReadSingleId(request.Item, out var reportId);

        return new SecsMessage(6, 22, replyExpected: false)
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
            // An empty list for an identifier this machine has nothing under, as S6F16 and S6F20
            // answer. The row carries no acknowledgement to put a reason in.
            Item = data is null ? SecsItem.L() : data.ToItem(dataId, null),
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

    /// <summary>Narrows a handler's <c>HCACK</c> onto the <c>CMDA</c> S2F22 carries.</summary>
    /// <param name="hcack">What the handler answered.</param>
    /// <returns>The code for S2F22.</returns>
    /// <remarks>
    /// Seven codes onto three. "Will be performed with completion signalled later" and "already in
    /// the desired condition" both arrive as a refusal, which is not what the machine meant. The
    /// loss belongs to the message, and a host that needs the fuller answer sends S2F41.
    /// </remarks>
    private static GemRemoteCommandAcknowledgement NarrowToCommandAcknowledgement(
        GemHostCommandAcknowledgement hcack) => hcack switch
    {
        GemHostCommandAcknowledgement.Accepted => GemRemoteCommandAcknowledgement.Performed,
        GemHostCommandAcknowledgement.InvalidCommand => GemRemoteCommandAcknowledgement.DoesNotExist,
        _ => GemRemoteCommandAcknowledgement.CannotPerformNow,
    };

    /// <summary>Reads a command name from S2F21's body, which is the name and nothing else.</summary>
    /// <remarks>
    /// A list of one is tolerated, because S2F41 wraps its name in a list of two and a machine
    /// built from that habit may wrap this one as well.
    /// </remarks>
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
    /// <remarks>Empty text and not an empty list: no list is a format of ECMIN, ECMAX or ECDEF.</remarks>
    private static SecsItem Bound(Func<SecsItem>? read) => read is null ? SecsItem.A(string.Empty) : read();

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
        var purged = false;

        if (transaction.Message.Item is { } item && TryReadId(item, out var command))
        {
            switch (command)
            {
                case (ulong)GemSpooledDataRequest.Transmit or (ulong)GemSpooledDataRequest.Purge
                    when SpoolCountActual == 0:
                    acknowledgement = GemSpooledDataAcknowledgement.NothingSpooled;
                    break;

                case (ulong)GemSpooledDataRequest.Purge:
                    purged = await PurgeSpoolAsync(cancellationToken).ConfigureAwait(false);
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

        if (purged)
        {
            _events.Writer.TryWrite(LinkEvent.SpoolEmptied);
        }
    }

    /// <summary>Throws away what is held, and says whether that ended the spooling.</summary>
    private async ValueTask<bool> PurgeSpoolAsync(CancellationToken cancellationToken)
    {
        await _spoolLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            await _spool!.PurgeAsync(cancellationToken).ConfigureAwait(false);

            // One of them may be on its way out, and what becomes the head next is not that one.
            _spoolHeadOut = false;
            _spoolHeadGone = true;

            return TryEndSpooling("the host purged the spool");
        }
        finally
        {
            _spoolLock.Release();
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

    /// <summary>Holds a message that could not be delivered, or drops it when it is not one of those held.</summary>
    /// <returns><see langword="true"/> when it is held.</returns>
    /// <remarks>Called with <see cref="_spoolLock"/> taken.</remarks>
    private async ValueTask<bool> SpoolAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!(IsSpooling || IsSpoolActive) || !IsOnline)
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

        await ActivateSpoolAsync("a message had nowhere to go", cancellationToken).ConfigureAwait(false);

        return await HoldAsync(message, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Starts spooling, if it has not started, and puts the event that says so in first.</summary>
    /// <remarks>Called with <see cref="_spoolLock"/> taken.</remarks>
    private async ValueTask ActivateSpoolAsync(string reason, CancellationToken cancellationToken)
    {
        if (_spoolState != GemSpoolState.Inactive)
        {
            return;
        }

        // A new spooling episode, so the counters start again. E30's SpoolStartTime is what a host uses
        // to work out how much history it is being offered.
        StartSpoolingAt(_timeProvider.GetUtcNow());
        _spoolOutOfRoom = false;
        Volatile.Write(ref _spoolTotal, 0);
        Volatile.Write(ref _spoolDiscarded, 0);
        SetSpoolState(GemSpoolState.Active, reason);

        if (Model.SpoolEvents is not { Activated: var eventId })
        {
            return;
        }

        NoteEvent(eventId);

        if (!IsOnline || !Model.IsEventEnabled(eventId) || !_spooled.Contains((6, (byte)_options.EventReportForm)))
        {
            return;
        }

        try
        {
            using var report = BuildEventReport(eventId, _options.EventReportForm);
            await HoldAsync(report, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A variable that could not be read. What there is to hold is held without it.
            _logger.LogError(exception, "Collection event {EventId}, that spooling began, was not held.", eventId);
        }
    }

    /// <summary>Puts one message behind the others, and keeps the books.</summary>
    /// <returns><see langword="true"/> when it is held.</returns>
    /// <remarks>Called with <see cref="_spoolLock"/> taken.</remarks>
    private async ValueTask<bool> HoldAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _spoolTotal);

        if (_spoolOutOfRoom && _spool!.Overflow is GemSpoolOverflowPolicy.DiscardNewest)
        {
            // It refused one before this one. Room that a transmit has made since is not used: a host
            // replaying a spool would find a gap in the middle of it, with nothing to say so. A host
            // that has set OverWriteSpool since then has said that it wants the newest all the same.
            Interlocked.Increment(ref _spoolDiscarded);

            return false;
        }

        var now = _timeProvider.GetUtcNow();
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

        _spoolOutOfRoom = !accepted;

        if (!accepted || after <= before)
        {
            // The oldest was dropped to make room, and it is on its way to the host: not lost, unless
            // that fails.
            if (accepted && _spoolHeadOut && !_spoolHeadGone)
            {
                _spoolHeadGone = true;
            }
            else
            {
                Interlocked.Increment(ref _spoolDiscarded);
            }

            SetSpoolState(GemSpoolState.Full, "the spool is full");
        }

        // And the count last - see the note on TryEndSpooling.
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

        while (sent < budget && IsOnline && IsCommunicating)
        {
            GemSpooledMessage? held;

            try
            {
                held = await TakeSpoolHeadOutAsync(cancellationToken).ConfigureAwait(false);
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
                return;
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

                if (!await RemoveSpoolHeadAsync(cancellationToken).ConfigureAwait(false))
                {
                    return;
                }

                continue;
            }

            using (message)
            {
                Volatile.Write(ref _spoolSending, message);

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
                catch (SecsRefusedException ex)
                {
                    // Sent, and answered with a no. Left at the head it would be sent again and
                    // refused again by every S6F23 from now on, with everything behind it waiting.
                    _logger.LogError(ex, "The host refused a spooled {Held}, which has been dropped.", held);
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

                    await PutSpoolHeadBackAsync(cancellationToken).ConfigureAwait(false);
                    await ReportSpoolEventAsync(static events => events.TransmitFailure, cancellationToken).ConfigureAwait(false);

                    return;
                }
                finally
                {
                    Volatile.Write(ref _spoolSending, null);
                }
            }

            if (!await RemoveSpoolHeadAsync(cancellationToken).ConfigureAwait(false))
            {
                return;
            }

            sent++;
        }

        _logger.LogInformation(
            "Transmitted {Sent} spooled message(s); {Held} still held.",
            sent,
            SpoolCountActual);
    }

    /// <summary>Reports that spooling has ended, unless the machine was off-line when it did.</summary>
    /// <remarks>
    /// The loop comes to this later than it happened, and an operator may have gone on-line in between. What
    /// happens off-line is not reported, then or afterwards.
    /// </remarks>
    private async ValueTask ReportSpoolEndAsync(CancellationToken cancellationToken)
    {
        if (_spoolEndedOnline)
        {
            await ReportSpoolEventAsync(static events => events.Deactivated, cancellationToken).ConfigureAwait(false);
        }
        else if (Model.SpoolEvents is { Deactivated: var eventId })
        {
            NoteEvent(eventId);
        }
    }

    /// <summary>Reports one of the spool's events, on this object's own loop.</summary>
    private async ValueTask ReportSpoolEventAsync(Func<GemSpoolEvents, uint> choose, CancellationToken cancellationToken)
    {
        if (Model.SpoolEvents is not { } events)
        {
            return;
        }

        var eventId = choose(events);

        try
        {
            await TriggerEventAsync(eventId, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // As for the control state's events: a variable that could not be read is no reason to stop
            // the loop that talks to the host.
            _logger.LogError(exception, "Collection event {EventId} of the spool was not reported.", eventId);
        }
    }

    /// <summary>Reads the head, which stays where it is until it has been dealt with.</summary>
    /// <returns><see langword="null"/> when nothing is held, and spooling is then over.</returns>
    private async ValueTask<GemSpooledMessage?> TakeSpoolHeadOutAsync(CancellationToken cancellationToken)
    {
        await _spoolLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            var head = await _spool!.TryPeekAsync(cancellationToken).ConfigureAwait(false);

            _spoolHeadOut = head is not null;
            _spoolHeadGone = false;

            // A durable spool drops a record it cannot read, and that may have been the last.
            if (head is null && TryEndSpooling("nothing is held any more"))
            {
                _events.Writer.TryWrite(LinkEvent.SpoolEmptied);
            }

            return head;
        }
        finally
        {
            _spoolLock.Release();
        }
    }

    /// <summary>Leaves the head held, because it could not be sent.</summary>
    private async ValueTask PutSpoolHeadBackAsync(CancellationToken cancellationToken)
    {
        await _spoolLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            // Dropped for a newer one while it was out, and now it has not arrived either.
            if (_spoolHeadOut && _spoolHeadGone)
            {
                Interlocked.Increment(ref _spoolDiscarded);
            }

            _spoolHeadOut = false;
        }
        finally
        {
            _spoolLock.Release();
        }
    }

    /// <summary>Ends a spooling that holds nothing, when there is a host that could not ask for anything.</summary>
    private async ValueTask ReleaseEmptySpoolAsync(CancellationToken cancellationToken)
    {
        await _spoolLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (IsCommunicating)
            {
                TryReleaseEmptySpool();
            }
        }
        finally
        {
            _spoolLock.Release();
        }
    }

    /// <summary>Ends a spooling that holds nothing.</summary>
    /// <remarks>Called with <see cref="_spoolLock"/> taken.</remarks>
    private bool TryReleaseEmptySpool()
    {
        if (SpoolCountActual != 0)
        {
            return false;
        }

        if (TryEndSpooling("the host is back and nothing is held for it"))
        {
            _events.Writer.TryWrite(LinkEvent.SpoolEmptied);
        }

        return true;
    }

    /// <summary>Removes the head, having dealt with it, and brings the counters with it.</summary>
    /// <returns><see langword="false"/> when the spool could not be written and transmitting must stop.</returns>
    private async ValueTask<bool> RemoveSpoolHeadAsync(CancellationToken cancellationToken)
    {
        await _spoolLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            _spoolHeadOut = false;

            // Unless it went while it was out, to make room or because the host purged the rest: what is
            // at the head then has not been sent.
            if (!_spoolHeadGone)
            {
                await _spool!.RemoveHeadAsync(cancellationToken).ConfigureAwait(false);
            }

            var remaining = await _spool!.CountAsync(cancellationToken).ConfigureAwait(false);

            // The state before the count, here as everywhere - see the note on TryEndSpooling.
            if (remaining == 0)
            {
                if (TryEndSpooling("the spool was transmitted"))
                {
                    _events.Writer.TryWrite(LinkEvent.SpoolEmptied);
                }
            }
            else
            {
                Volatile.Write(ref _spoolActual, remaining);
            }

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(exception, "The spool head could not be removed; transmitting has stopped.");
            return false;
        }
        finally
        {
            _spoolLock.Release();
        }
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

        // The state and the start time before the count - see the note on TryEndSpooling.
        StartSpoolingAt(oldest.SpooledAt);
        SetSpoolState(GemSpoolState.Active, $"{held} message(s) were already held at start-up");

        Volatile.Write(ref _spoolTotal, held);
        Volatile.Write(ref _spoolActual, held);
    }

    /// <summary>Records that nothing is held any more, which is the end of the spooling.</summary>
    /// <param name="reason">Why, for the log.</param>
    /// <returns><see langword="false"/> when it had ended before.</returns>
    /// <remarks>
    /// <para>
    /// <strong>The count is published last here, and in every other place that writes it.</strong>
    /// <see cref="SpoolCountActual"/> and <see cref="SpoolState"/> are two views of one fact and a
    /// reader can catch them mid-update. Every write of the count is a <c>Volatile.Write</c> and
    /// every read a <c>Volatile.Read</c>, so a reader that sees a new count also sees everything
    /// written before it - the state and the start time included. That makes "a non-zero count
    /// implies Active or Full" hold at every instant, for free, as long as the count goes last. The
    /// other way round is no rule: a spool is active from the moment the host is lost, and holds
    /// nothing until there is something to hold.
    /// </para>
    /// <para>
    /// Write it first and the pair is briefly incoherent: a host polling status variables, or a
    /// test polling the count, can read a spool that holds two messages and calls itself Inactive.
    /// Three of the four writers had it the wrong way round, and the full suite found them one at
    /// a time by losing the race under load.
    /// </para>
    /// <para>Called with <see cref="_spoolLock"/> taken.</para>
    /// </remarks>
    private bool TryEndSpooling(string reason)
    {
        if (_spoolState == GemSpoolState.Inactive)
        {
            return false;
        }

        _spoolStart = null;
        _spoolEndedOnline = IsOnline;
        SetSpoolState(GemSpoolState.Inactive, reason);
        Volatile.Write(ref _spoolActual, 0);

        return true;
    }

    private void StartSpoolingAt(DateTimeOffset instant)
    {
        _spoolStart = instant;
        Volatile.Write(ref _spoolLastStart, instant.UtcTicks);
    }

    private void SetSpoolState(GemSpoolState state, string? reason)
    {
        if (_spoolState == state)
        {
            return;
        }

        if (state == GemSpoolState.Full)
        {
            var now = _timeProvider.GetUtcNow();
            _spoolFull = now;
            Volatile.Write(ref _spoolLastFull, now.UtcTicks);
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

        var linked = set ? alarm.SetEventId : alarm.ClearEventId;

        if (!MayReport)
        {
            // Nobody to tell, and it has happened all the same.
            if (linked != 0)
            {
                NoteEvent(linked);
            }

            return false;
        }

        // What this call did, and not what the link happens to be doing by the time it finishes.
        var delivered = false;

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

            delivered = await SendOrSpoolAsync(message, cancellationToken).ConfigureAwait(false);
        }

        // The linked collection event is reported whether or not the alarm itself is enabled: they
        // are two separate subscriptions, and a host that disabled S5F1 may still be watching the
        // event.
        if (linked != 0)
        {
            delivered |= await TriggerEventAsync(linked, cancellationToken).ConfigureAwait(false);
        }

        return delivered;
    }

    private SecsMessage BuildEventReport(
        uint eventId,
        GemEventReportForm form,
        IReadOnlyDictionary<uint, Func<SecsItem>>? values = null)
        => new(6, (byte)form, replyExpected: _options.EventReportsExpectReply)
        {
            Name = form switch
            {
                GemEventReportForm.DiscreteVariables => "DiscreteVariableDataSend",
                GemEventReportForm.AnnotatedEventReport => "AnnotatedEventReportSend",
                _ => "EventReportSend",
            },
            Item = form is GemEventReportForm.DiscreteVariables
                ? LinkedData(eventId, values).ToItem((uint)Interlocked.Increment(ref _dataId), null)
                : EventReportBody(eventId, annotated: form is GemEventReportForm.AnnotatedEventReport, values),
        };

    /// <summary>The reports linked to an event as data sets, each value under its variable's name.</summary>
    private GemDiscreteData LinkedData(uint eventId, IReadOnlyDictionary<uint, Func<SecsItem>>? values) => new(
        eventId,
        [.. Model.ReportsForEvent(eventId).Select(reportId => new GemDiscreteDataSet(
            reportId,
            [.. Model.VariablesForReport(reportId).Select(variableId => Model.Variables.TryGetValue(variableId, out var variable)
                ? new GemDiscreteValue(variable.Name, ReadFor(variable, values))
                : new GemDiscreteValue(string.Empty, SecsItem.L()))]))]);

    /// <summary>The body S6F11 and S6F16 share, and with each value's VID the one S6F13 and S6F18 share.</summary>
    private SecsItem EventReportBody(
        uint eventId,
        bool annotated,
        IReadOnlyDictionary<uint, Func<SecsItem>>? values = null)
    {
        var reports = new List<SecsItem>();

        foreach (var reportId in Model.ReportsForEvent(eventId))
        {
            reports.Add(SecsItem.L(
                SecsItem.U4(reportId).Named("RPTID"),
                SecsItem.L(annotated ? AnnotatedReportValues(reportId, values) : ReportValues(reportId, values))));
        }

        return SecsItem.L(
            SecsItem.U4((uint)Interlocked.Increment(ref _dataId)).Named("DATAID"),
            SecsItem.U4(eventId).Named("CEID"),
            SecsItem.L(reports));
    }

    private List<SecsItem> ReportValues(uint reportId, IReadOnlyDictionary<uint, Func<SecsItem>>? values = null)
        => ReadVariables(Model.VariablesForReport(reportId), values);

    private List<SecsItem> ReadVariables(
        IReadOnlyList<uint> variableIds,
        IReadOnlyDictionary<uint, Func<SecsItem>>? values = null)
    {
        var read = new List<SecsItem>(variableIds.Count);

        foreach (var variableId in variableIds)
        {
            read.Add(Model.Variables.TryGetValue(variableId, out var variable)
                ? ReadFor(variable, values).Named(variable.Name)
                : SecsItem.L());
        }

        return read;
    }

    /// <summary>What a variable is in the report of one event: what came with the event, or what it reads.</summary>
    private static SecsItem ReadFor(GemVariable variable, IReadOnlyDictionary<uint, Func<SecsItem>>? values)
        => values is not null && values.TryGetValue(variable.Id, out var read) ? read() : variable.Read();

    /// <summary>The values <see cref="ReportValues"/> gathers, each after its VID.</summary>
    private List<SecsItem> AnnotatedReportValues(uint reportId, IReadOnlyDictionary<uint, Func<SecsItem>>? values = null) =>
    [
        .. Model.VariablesForReport(reportId).Zip(
            ReportValues(reportId, values),
            static (variableId, value) => SecsItem.L(SecsItem.U4(variableId).Named("VID"), value)),
    ];

    private async ValueTask SendReportAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        // A trace goes on sampling while the machine is off-line, and its groups go nowhere.
        if (!IsOnline && !ReferenceEquals(message, Volatile.Read(ref _farewell)))
        {
            return;
        }

        try
        {
            if (message.ReplyExpected)
            {
                using var acknowledgement = await _connection.SendAsync(message, cancellationToken).ConfigureAwait(false);

                // S6F28 has no code. It names the trace, and there is nothing in it to refuse with.
                if (message is { S: 6, F: 27 })
                {
                    return;
                }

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
        catch (SecsRefusedException ex)
        {
            // Not spooled. The spool is for a host that was not there, and this one was: it would
            // refuse the same message again when it asked for what was held.
            _logger.LogError(ex, "The host refused S{S}F{F}, which has been dropped.", message.S, message.F);
        }
        catch (SecsTimeoutException ex) when (IsCommunicating && _connection.IsSelected)
        {
            // Not spooled either. GEM tells a fault, a transaction that ran out, from a failure, a link
            // that is gone, and only the second starts a spool. The host was told by S9F9. Holding this
            // one would stop every report after it, for a host that has no reason to send S6F23.
            _logger.LogError(ex, "The host did not answer S{S}F{F} in time; the report is not sent again.", message.S, message.F);
        }
        catch (SecsException ex)
        {
            // A report that could not be delivered is not a reason to tear anything down. The
            // connection has its own view of whether the link is alive, and it is better informed
            // than this object is. What this does decide is whether the report is kept.
            if (await SpoolUndeliveredAsync(message, cancellationToken).ConfigureAwait(false))
            {
                _logger.LogWarning(ex, "S{S}F{F} could not be delivered; it was spooled.", message.S, message.F);
            }
            else
            {
                _logger.LogWarning(ex, "S{S}F{F} could not be delivered.", message.S, message.F);
            }
        }
    }

    /// <summary>Holds a report that was on its way when the link went.</summary>
    private async ValueTask<bool> SpoolUndeliveredAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        await _spoolLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            return await SpoolAsync(message, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _spoolLock.Release();
        }
    }

    // ----------------------------------------------------------------- the variables GEM names

    private SecsItem ReadStandardVariable(GemStandardVariable variable) => variable switch
    {
        GemStandardVariable.Clock => GemItems.Time(Now, _options.TimeFormat),
        GemStandardVariable.ControlState => SecsItem.U1((byte)_control),
        GemStandardVariable.PreviousControlState => SecsItem.U1((byte)_previousControl),
        GemStandardVariable.AlarmsEnabled => GemItems.IdList([.. Model.Alarms.Keys.Where(Model.IsAlarmEnabled).Order()]),
        GemStandardVariable.AlarmsSet => GemItems.IdList([.. _active.Keys.Order()]),
        GemStandardVariable.EventsEnabled => Identifiers([.. Model.Events.Keys.Where(Model.IsEventEnabled).Order()], "CEID"),
        GemStandardVariable.SpoolCountActual => SecsItem.U4((uint)SpoolCountActual),
        GemStandardVariable.SpoolCountTotal => SecsItem.U4((uint)SpoolCountTotal),
        GemStandardVariable.SpoolStartTime => ByTheClock(Volatile.Read(ref _spoolLastStart)),
        GemStandardVariable.SpoolFullTime => ByTheClock(Volatile.Read(ref _spoolLastFull)),
        GemStandardVariable.ModelName => SecsItem.A(_options.ModelName),
        GemStandardVariable.SoftwareRevision => SecsItem.A(_options.SoftwareRevision),
        _ => throw new ArgumentOutOfRangeException(nameof(variable), variable, "The builder let it through."),
    };

    /// <summary>An instant as the host reads Clock, which it may have moved since.</summary>
    /// <remarks>
    /// Moved with it, so that a host subtracting one from the other gets how long ago it was. A time by
    /// the clock as it was then would be off by however much the host has corrected it.
    /// </remarks>
    private SecsItem ByTheClock(long ticks)
        => ticks == 0
            ? SecsItem.A(string.Empty)
            : GemItems.Time(new DateTime(Math.Max(0, ticks + _clockOffset.Ticks), DateTimeKind.Utc), _options.TimeFormat);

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

    /// <summary>Reads a command's <c>CPNAME</c>/<c>CPVAL</c> list - S2F41's.</summary>
    /// <param name="list">The list.</param>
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

    // This moved to GemItems once there was a host in this assembly reading the same field from the
    // other direction. Kept as a forwarder so every call site here reads the same as it did: the
    // alternative was fifteen edits to prove nothing.
    private static bool TryReadId(SecsItem item, out ulong value) => GemItems.TryReadId(item, out value);

    /// <summary>What crosses the link in the control state this machine is in.</summary>
    /// <remarks>
    /// On the connection and not in <see cref="HandleAsync"/>, because off-line is about the machine:
    /// the wafer maps and carriers of the packages beside this one are as unavailable as stream 2. So
    /// is a spool the host has not emptied: only stream 1 goes in front of what is in it.
    /// </remarks>
    private sealed class ControlGate(GemEquipment owner) : ISecsPrimaryGate
    {
        public bool MayArrive(byte stream, byte function)
            => owner.IsOnline || (stream, function) is (1, 13) or (1, 17);

        public bool MayLeave(SecsMessage primary)
            => (owner.IsOnline && (primary.S == 1 || !owner.IsSpoolActive))
                || primary is { S: 1, F: 13 }
                || (primary is { S: 1, F: 1 } && IsAttempt(owner._control))
                || ReferenceEquals(primary, Volatile.Read(ref owner._farewell))
                || (owner.IsOnline && ReferenceEquals(primary, Volatile.Read(ref owner._spoolSending)));
    }

    private enum LinkEvent
    {
        Selected,
        Deselected,
        RetryDue,
        HostEstablished,
        OnlineRequestDue,
        ControlEventDue,
        TransmitSpool,
        HostFound,
        SpoolEmptied,
        TraceDue,
        VerificationDue,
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
