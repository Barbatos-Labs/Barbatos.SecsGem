// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using System.Globalization;
using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.Gem;

/// <summary>
/// The host side of a GEM conversation: the other end of <see cref="GemEquipment"/>.
/// </summary>
/// <remarks>
/// <para>
/// SEMI E30 models the <em>equipment</em>. A host has no control state to defend, no reports of its
/// own and nothing to spool - it sends primaries and reads replies, which the HSMS layer already
/// does. So this class is not a second state machine. It is the GEM message set written down once
/// from the other direction, which turns out to be most of what a host application was going to
/// write by hand: building the body, checking the reply is the shape E5 defines, and turning an
/// acknowledgement byte into something that cannot be read backwards.
/// </para>
/// <para>
/// That last part is the reason it exists. <c>HCACK</c> 4 means accepted and <c>HCACK</c> 1 means
/// refused; <c>DRACK</c> 0 means accepted and <c>LRACK</c> 0 means accepted and <c>PPGNT</c> 0
/// means send it. A host written against <c>reply.Item?.FirstValueOrDefault&lt;byte&gt;()</c> is one
/// typo away from treating a refusal as a success, and no test it writes will tell it so.
/// </para>
/// <para>
/// <strong>What it covers.</strong> Every primary <see cref="GemEquipment"/> answers - the twenty
/// in <see cref="GemEquipment.HandledMessages"/>, the five in
/// <see cref="GemEquipment.ProcessProgramMessages"/>, the two in
/// <see cref="GemEquipment.FormattedProcessProgramMessages"/> and the one in
/// <see cref="GemEquipment.SpoolMessages"/> - has a method here, and a test asserts that rather
/// than trusting it. The equipment's own primaries are answered by
/// <see cref="HandleAsync"/>: S1F1, S1F13, S2F25, S5F1, S5F9, S6F1, S6F3, S6F5, S6F11, S6F13,
/// S10F1 and stream 9.
/// </para>
/// <para>
/// <strong>Who owns the reply.</strong> Methods whose answer is an acknowledgement code, a list of
/// names or any other shape E5 pins down return that, decoded, and dispose the reply themselves.
/// The four whose answer is equipment data of a shape only the equipment knows - S1F4, S2F14,
/// S6F16 and S6F20 - return the <see cref="SecsMessage"/> itself, and the caller disposes it. A
/// typed wrapper over "whatever this machine calls a value" would be a guess with an API attached.
/// </para>
/// <para>
/// One instance sits on one <see cref="HsmsConnection"/>. It does not run the connection, it uses
/// it - and unlike the equipment it has no loop of its own to run, because a host is an
/// application that already has its own control flow. E30 gives the <em>equipment</em> the duty of
/// retrying until communications are established; a host decides when it wants to talk.
/// </para>
/// </remarks>
public sealed class GemHost : IAsyncDisposable
{
    private readonly GemHostOptions _options;
    private readonly HsmsConnection _connection;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger _logger;

    // How many variables each trace this host started has: S6F1 carries the values of several samples
    // in one list and never says. Kept when a trace ends, because a group that was spooled can arrive
    // after the last one; one number for each TRID this host has used.
    private readonly ConcurrentDictionary<uint, int> _traceVariables = new();

    private int _dataId;
    private bool _communicating;
    private bool _disposed;

    /// <summary>Initialises the host over a connection.</summary>
    /// <param name="options">The host options.</param>
    /// <param name="connection">The link. This object does not run it; it only uses it.</param>
    /// <param name="timeProvider">The clock, for the timestamp S2F31 sets. <see langword="null"/> means <see cref="TimeProvider.System"/>.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> or <paramref name="connection"/> is <see langword="null"/>.</exception>
    public GemHost(
        GemHostOptions options,
        HsmsConnection connection,
        TimeProvider? timeProvider = null,
        ILogger<GemHost>? logger = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger ?? NullLogger<GemHost>.Instance;

        // Subscribed here rather than in a run loop, because there is no run loop. The only thing
        // this listens for is the link going away: communications established over a link that has
        // since dropped are not established, and a host that still believed they were would send
        // into a closed socket and blame the equipment.
        _connection.StateChanged += OnConnectionStateChanged;
    }

    /// <summary>Every primary this object answers.</summary>
    /// <remarks>
    /// <para>
    /// Stream 9 is in here, and it matters: those messages expect no reply, but an entity that has
    /// not declared stream 9 answers an incoming S9F5 with another S9F5, and the two ends then
    /// explain the problem to each other until something gives out.
    /// </para>
    /// <para>
    /// S1F1 is here too. A machine is entitled to ask a host whether it is there.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } =
    [
        (1, 1),    // Are You There
        (1, 13),   // Establish Communications Request

        // The loopback goes either way: a machine testing the link asks the host, and a host
        // that refused it would be the thing under suspicion refusing to be measured.
        (2, 25),   // Loopback Diagnostic Request
        (5, 1),    // Alarm Report Send

        // What a machine says about an exception. S5F13 and S5F17 are the host's to send.
        (5, 9),    // Exception Post Notify
        (5, 11),   // Exception Clear Notify
        (5, 15),   // Exception Recovery Complete Notify
        (6, 1),    // Trace Data Send
        (6, 3),    // Discrete Variable Data Send
        (6, 5),    // Multi-block Data Send Inquire
        (6, 9),    // Unformatted Data Send
        (6, 11),   // Event Report Send
        (6, 13),   // Annotated Event Report Send
        (6, 25),   // Notification Report Send

        // The only two things a machine says first in stream 7. Declared unconditionally, unlike
        // the equipment's stream 7, because a host has no process program capability to opt into -
        // it either hears about a recipe changing or it does not.
        (7, 29),   // Process Program Change Notify
        (7, 39),   // Process Program Selected Notify
        (10, 1),   // Terminal Request
        (10, 7),   // Terminal Not Accessible
        (9, 1),    // Unrecognized Device ID
        (9, 3),    // Unrecognized Stream Type
        (9, 5),    // Unrecognized Function Type
        (9, 7),    // Illegal Data
        (9, 9),    // Transaction Timer Timeout
        (9, 11),   // Data Too Long
        (9, 13),   // Conversation Timeout
    ];

    /// <summary>Raised after an event report arrives, before it is acknowledged.</summary>
    /// <remarks>
    /// <para>
    /// The handler may set <see cref="GemEventReportEventArgs.Acknowledgement"/>. Everything it
    /// reads out of <see cref="GemEventReportEventArgs.Reports"/> is alive only until it returns.
    /// </para>
    /// <para>
    /// <strong>Raised only for a body this end could read whole</strong> - a <c>DATAID</c> a
    /// <c>U4</c> holds, a <c>CEID</c>, and every report in the list. Anything less is answered
    /// <c>ACKC6</c> 1 and logged, and nothing is raised: the arguments hold numbers, nought is a
    /// real one, and a handler that answered what it was handed would answer for an event the
    /// machine never named.
    /// </para>
    /// </remarks>
    public event EventHandler<GemEventReportEventArgs>? EventReportReceived;

    /// <summary>Raised after an alarm arrives, before it is acknowledged.</summary>
    /// <remarks>
    /// <strong>Raised only for a body this end could read whole</strong> - an <c>ALCD</c>, an
    /// <c>ALID</c> and an <c>ALTX</c>. Anything less is answered <c>ACKC5</c> 1 and logged, and
    /// nothing is raised: it used to be raised as alarm nought, category nought, cleared, which is
    /// a real alarm being cleared, and a host that tracks alarms cleared one the machine never named.
    /// </remarks>
    public event EventHandler<GemHostAlarmEventArgs>? AlarmReceived;

    /// <summary>Raised when the machine posts an exception, clears one, or finishes recovering - S5F9, S5F11 and S5F15.</summary>
    /// <remarks>
    /// <para>
    /// Separate from <see cref="AlarmReceived"/> although all of it is stream 5: an alarm is a
    /// condition with a number the host can look up, and an exception is named by text and can
    /// offer ways out that <see cref="RecoverExceptionAsync"/> asks for.
    /// </para>
    /// <para>
    /// <strong>Raised only for a body this end could read</strong>, a <c>TIMESTAMP</c> aside. The
    /// confirmation is header-only and cannot refuse, so a body that did not read is confirmed,
    /// logged as a warning, and raised to nobody.
    /// </para>
    /// </remarks>
    public event EventHandler<GemHostExceptionEventArgs>? ExceptionReceived;

    /// <summary>Raised when the equipment says one of its terminals cannot be reached - S10F7.</summary>
    /// <remarks>
    /// <para>
    /// <strong>Not <c>ACKC10</c> 2 by another route.</strong> That code answers a display request -
    /// a host asked, and the machine says the terminal is not available. This is a primary with no
    /// reply, volunteered before anybody tries: a host that stops sending to terminal 2 on the
    /// strength of it never has to make the failing request. The two were conflated in the reason
    /// this row used to be left out.
    /// </para>
    /// <para>
    /// <strong>The machine sends it and does not answer it.</strong> The reference marks the row as
    /// travelling either way, and there is no method here to send it: a host telling a machine that
    /// one of the host's terminals has gone would be a message nothing in this library answers, and
    /// that is the one thing the Gem README says a host method must not be. The event exists
    /// because this direction is the useful one.
    /// </para>
    /// <para>
    /// Nothing to acknowledge, so these arguments carry no settable code - the row has no reply at
    /// all, which is the same position stream 9 is in.
    /// </para>
    /// <para>
    /// <strong>Not raised for a <c>TID</c> this end cannot read</strong>, which is only logged,
    /// since the row has no reply to refuse with. Terminal nought is the main terminal, so an
    /// unreadable one used to report the operator's own console as gone.
    /// </para>
    /// </remarks>
    public event EventHandler<GemTerminalUnavailableEventArgs>? TerminalNotAccessible;

    /// <summary>Raised when the equipment says a process program changed - S7F29, or was selected - S7F39.</summary>
    /// <remarks>
    /// <para>
    /// One event for two messages, with <see cref="GemProcessProgramNoticeEventArgs.Function"/>
    /// saying which: a program changing is about the store and a program being selected is about
    /// what the machine will run next, and the bodies are identical, so the message number is the
    /// only thing that separates them.
    /// </para>
    /// <para>
    /// <strong>Neither is spooled by the machine</strong>, so a host that was away does not get
    /// these on reconnecting - it asks <see cref="ReadProcessProgramDirectoryAsync"/> instead,
    /// which answers with the directory as it is now rather than with news from an hour ago.
    /// Treat the event as a prompt to look, not as a log.
    /// </para>
    /// </remarks>
    public event EventHandler<GemProcessProgramNoticeEventArgs>? ProcessProgramNoticeReceived;

    /// <summary>Raised when the equipment asks permission to send something large - S6F5.</summary>
    /// <remarks>
    /// <para>
    /// The handler sets <see cref="GemMultiBlockInquiryEventArgs.Grant"/>, and the default is to
    /// grant. A host with nothing attached to this event therefore says yes, which is the right
    /// default for a handshake whose only purpose is to let a host say no: silence that refused
    /// would stop a machine from reporting at all.
    /// </para>
    /// <para>
    /// <strong>Not raised for an inquire this end could not read</strong> - a body of the wrong
    /// shape, a <c>DATAID</c> no <c>U4</c> holds, or a <c>DATALENGTH</c> that is not a number or
    /// that no <c>U4</c> holds. Each is answered <see cref="GemMultiBlockGrant.NoSpace"/> and
    /// logged. It used to be raised with the refusal already set, and with nought where the number
    /// could not be read - so a handler granting whatever fits granted a length of nought.
    /// </para>
    /// </remarks>
    public event EventHandler<GemMultiBlockInquiryEventArgs>? MultiBlockInquired;

    /// <summary>Raised when the equipment sends unformatted data - S6F9.</summary>
    /// <remarks>
    /// <para>
    /// Separate from <see cref="EventReportReceived"/>, which S6F3 shares with S6F11 because both
    /// of those say an event happened. This one says nothing happened: it carries a block of data
    /// and the identifier the machine filed it under, with no <c>CEID</c> anywhere in the row. A
    /// host folding it onto an event report would have to invent the event.
    /// </para>
    /// <para>
    /// A handler that sets nothing accepts. The data itself is a view into the inbound message and
    /// does not outlive the handler.
    /// </para>
    /// </remarks>
    public event EventHandler<GemUnformattedDataEventArgs>? UnformattedDataReceived;

    /// <summary>Raised when the equipment reports an error in stream 9.</summary>
    public event EventHandler<GemHostErrorEventArgs>? ErrorReported;

    /// <summary>Raised when a group of trace samples arrives - S6F1.</summary>
    /// <remarks>
    /// <para>
    /// Everything in <see cref="GemTraceDataEventArgs.Samples"/> is alive only until the handler
    /// returns. A trace of one variable every second for an hour is 3,600 samples: read what you
    /// are keeping and keep the value, not the item.
    /// </para>
    /// <para>
    /// Raised only when <c>TRID</c> and <c>SMPLN</c> are numbers a <c>U4</c> holds and the samples
    /// are a list, and - for a trace this host started - that list is whole samples of the variables
    /// it asked for; anything else is answered <c>ACKC6</c> 1 and logged. A time that will not parse
    /// does not refuse the group, because <see cref="GemTraceDataEventArgs.SampledAt"/> can say so.
    /// </para>
    /// </remarks>
    public event EventHandler<GemTraceDataEventArgs>? TraceDataReceived;

    /// <summary>Raised when an operator at the machine sends the host something - S10F1.</summary>
    /// <remarks>
    /// There is a person waiting on the other end of this one, so a handler that cannot deal with
    /// the message now should say so through
    /// <see cref="GemTerminalRequestEventArgs.Acknowledgement"/> rather than accept it and drop it.
    /// <strong>Not raised for a body this end cannot read</strong> - not a <c>TID</c> and a text,
    /// or a <c>TID</c> that is not a byte - which is answered <c>ACKC10</c> 1, will not be
    /// displayed, and logged. It used to be raised as an empty message from terminal nought.
    /// </remarks>
    public event EventHandler<GemTerminalRequestEventArgs>? TerminalRequestReceived;

    /// <summary>Raised after the host's communication state changes.</summary>
    public event EventHandler<GemHostCommunicationStateChangedEventArgs>? CommunicationStateChanged;

    /// <summary>Gets a value indicating whether application messages may flow.</summary>
    /// <remarks>
    /// Set by an accepted S1F13 in either direction, and cleared when the link leaves Selected.
    /// <strong>Not</strong> the same question as <see cref="HsmsConnection.IsSelected"/>: a
    /// selected link is a socket, and this is an agreement.
    /// </remarks>
    public bool IsCommunicating => Volatile.Read(ref _communicating);

    // ----------------------------------------------------------------- inbound

    /// <summary>Handles one inbound primary. Wired to every pair in <see cref="HandledMessages"/>.</summary>
    /// <param name="transaction">The primary and the means to answer it.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes when the reply has been sent.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transaction"/> is <see langword="null"/>.</exception>
    public async ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        ObjectDisposedException.ThrowIf(_disposed, this);

        // Stream 9 before the switch, because it is the one family that is complete without a
        // reply. Answering an error report would be answering a message that reported a message.
        if (transaction.S == 9)
        {
            OnErrorReport(transaction.Message);
            return;
        }

        var reply = (transaction.S, transaction.F) switch
        {
            (1, 1) => OnAreYouThere(),
            (1, 13) => OnEstablishCommunications(),
            (2, 25) => OnLoopback(transaction.Message),
            (5, 1) => OnAlarmReport(transaction.Message),
            (5, 9) => OnExceptionNotice(transaction.Message, GemExceptionStage.Posted),
            (5, 11) => OnExceptionNotice(transaction.Message, GemExceptionStage.Cleared),
            (5, 15) => OnExceptionNotice(transaction.Message, GemExceptionStage.RecoveryComplete),
            (6, 1) => OnTraceData(transaction.Message),
            (6, 3) => OnBareEventReport(transaction.Message, 4),
            (6, 5) => OnMultiBlockInquire(transaction.Message),
            (6, 9) => OnUnformattedData(transaction.Message),
            (6, 11) => OnEventReport(transaction.Message, 12),
            (6, 13) => OnEventReport(transaction.Message, 14),
            (6, 25) => OnBareEventReport(transaction.Message, 26),
            (7, 29) => OnProgramNotice(transaction.Message, 30),
            (7, 39) => OnProgramNotice(transaction.Message, 40),
            (10, 1) => OnTerminalRequest(transaction.Message),
            (10, 7) => OnTerminalNotAccessible(transaction.Message),
            _ => null,
        };

        if (reply is null)
        {
            _logger.LogWarning(
                "S{S}F{F} reached the GEM host handler with nothing to answer it.",
                transaction.S,
                transaction.F);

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

    // ----------------------------------------------------------------- stream 1

    /// <summary>Asks the equipment whether it is there - S1F1.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The equipment's identity, or <see langword="null"/> when it answered a zero-length list.</returns>
    /// <exception cref="SecsException">
    /// S1F2 carried something, and it was not a model name and a revision. That is not a machine
    /// that is off-line.
    /// </exception>
    /// <remarks>
    /// <see langword="null"/> is not a failure. E30 has off-line equipment answer S1F1 with a
    /// zero-length list rather than its identity, which is how a host learns the machine is alive
    /// but not available without asking a second question.
    /// </remarks>
    public async ValueTask<GemEquipmentIdentity?> AreYouThereAsync(CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            new SecsMessage(1, 1, replyExpected: true) { Name = "AreYouThere" },
            cancellationToken).ConfigureAwait(false);

        return IsNothing(reply)
            ? null
            : ReadIdentity(reply.Item) ?? throw Unlisted(reply, "a MDLN and a SOFTREV");
    }

    /// <summary>Establishes communications - S1F13.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>COMMACK.</returns>
    /// <remarks>
    /// An accepted answer sets <see cref="IsCommunicating"/>. A denial does not: the equipment has
    /// said it is not ready, and E30 leaves it to try again.
    /// </remarks>
    public async ValueTask<GemCommunicationAcknowledgement> EstablishCommunicationsAsync(
        CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            new SecsMessage(1, 13, replyExpected: true)
            {
                Name = "EstablishCommunicationsRequest",
                Item = Identity(),
            },
            cancellationToken).ConfigureAwait(false);

        // S1F14 is L[2]{COMMACK, identity}, so the code is inside the list rather than the body.
        var commack = (GemCommunicationAcknowledgement)ReadNamedCode(reply, 2, "COMMACK", 0);

        if (commack == GemCommunicationAcknowledgement.Accepted)
        {
            SetCommunicating(true, "S1F14 accepted the host's request");
        }

        return commack;
    }

    /// <summary>Reads status variables - S1F3.</summary>
    /// <param name="svids">The identifiers. An empty list asks for every status variable.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>S1F4. <strong>The caller owns it</strong> and must dispose it.</returns>
    /// <exception cref="SecsException">
    /// S1F4 carried another number of values than was asked for. They have no identifiers beside
    /// them, so nothing says which variable each belongs to.
    /// </exception>
    /// <remarks>
    /// The body is a list with one item per identifier requested, in the order requested. E5
    /// answers an unknown identifier with a zero-length item in its place rather than by leaving it
    /// out, so the reply stays aligned with the request - which is the only reason the positions
    /// can be trusted. An empty list is a machine with nothing to say, and is handed over.
    /// </remarks>
    public ValueTask<SecsMessage> ReadStatusAsync(
        IReadOnlyList<ulong> svids,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(svids);

        return RequestValuesAsync(
            new SecsMessage(1, 3, replyExpected: true)
            {
                Name = "SelectedEquipmentStatusRequest",
                Item = GemItems.IdList(svids),
            },
            svids.Count,
            cancellationToken);
    }

    /// <summary>Reads the status variable namelist - S1F11.</summary>
    /// <param name="svids">The identifiers. An empty list asks for every status variable.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>One description per entry, in the order the equipment gave them.</returns>
    /// <exception cref="SecsException">
    /// S1F12 was not a listing, or an entry in it carried no identifier this end could read. Left out, it
    /// would say the machine does not have it - which is what a zero-length entry says, and those are left
    /// out.
    /// </exception>
    public async ValueTask<IReadOnlyList<GemVariableDescription>> ReadStatusNamelistAsync(
        IReadOnlyList<ulong> svids,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(svids);

        using var reply = await RequestAsync(
            new SecsMessage(1, 11, replyExpected: true)
            {
                Name = "StatusVariableNamelistRequest",
                Item = GemItems.IdList(svids),
            },
            cancellationToken).ConfigureAwait(false);

        List<GemVariableDescription> descriptions = [];

        foreach (var entry in Listing(reply))
        {
            // The machine's own answer for an identifier it does not have, and leaving it out says so.
            if (IsNoSuch(entry, svids.Count > 0))
            {
                continue;
            }

            if (entry is not { IsList: true, Count: 3 } || !GemItems.TryReadId(entry[0], out var id))
            {
                throw Unlisted(reply, "an SVID");
            }

            descriptions.Add(new GemVariableDescription(
                id,
                GemItems.ReadText(entry[1]),
                GemItems.ReadText(entry[2])));
        }

        return descriptions;
    }

    /// <summary>Asks for the data variables' names and units - S1F21, answered by S1F22.</summary>
    /// <param name="vids">Which variables, or empty for every one the machine has.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>One description per entry, in the order the machine answered.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="vids"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">
    /// S1F22 was not a listing, or an entry in it carried no identifier this end could read. Left out, it
    /// would say the machine does not have it - which is what a zero-length entry says, and those are left
    /// out.
    /// </exception>
    /// <remarks>
    /// <see cref="ReadStatusNamelistAsync"/>'s sibling for the other kind of variable. A machine
    /// answers an identifier it does not have with its name and units both zero-length rather than
    /// by leaving it out, so the reply stays aligned with the request and
    /// <see cref="GemVariableDescription.Exists"/> is how you tell.
    /// </remarks>
    public async ValueTask<IReadOnlyList<GemVariableDescription>> ReadDataVariableNamelistAsync(
        IReadOnlyList<ulong> vids,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(vids);

        using var reply = await RequestAsync(
            new SecsMessage(1, 21, replyExpected: true)
            {
                Name = "DataVariableNamelistRequest",
                Item = GemItems.IdList(vids),
            },
            cancellationToken).ConfigureAwait(false);

        List<GemVariableDescription> descriptions = [];

        foreach (var entry in Listing(reply))
        {
            // The machine's own answer for an identifier it does not have, and leaving it out says so.
            if (IsNoSuch(entry, vids.Count > 0))
            {
                continue;
            }

            if (entry is not { IsList: true, Count: 3 } || !GemItems.TryReadId(entry[0], out var id))
            {
                throw Unlisted(reply, "a VID");
            }

            descriptions.Add(new GemVariableDescription(
                id,
                GemItems.ReadText(entry[1]),
                GemItems.ReadText(entry[2])));
        }

        return descriptions;
    }

    /// <summary>Asks what the machine's events are called and are about - S1F23, answered by S1F24.</summary>
    /// <param name="ceids">Which events, or empty for every one the machine has.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>One description per entry, in the order the machine answered.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="ceids"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">
    /// S1F24 was not a listing, or an entry in it carried an identifier this end could not read - its own,
    /// or a variable of its list, which shortened would say the event is not about that variable.
    /// </exception>
    /// <remarks>
    /// <para>
    /// The third namelist, and the only one whose entries nest: each carries the identifier, the
    /// name and the variables the <em>equipment</em> says the event is about.
    /// </para>
    /// <para>
    /// <strong>That is not the report a host linked with S2F35.</strong> This answer describes the
    /// machine and does not change when the reporting is reconfigured, which is what makes it
    /// worth asking once at start-up rather than after every change.
    /// </para>
    /// </remarks>
    public async ValueTask<IReadOnlyList<GemEventDescription>> ReadCollectionEventNamelistAsync(
        IReadOnlyList<ulong> ceids,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ceids);

        using var reply = await RequestAsync(
            new SecsMessage(1, 23, replyExpected: true)
            {
                Name = "CollectionEventNamelistRequest",
                Item = GemItems.IdList(ceids),
            },
            cancellationToken).ConfigureAwait(false);

        List<GemEventDescription> descriptions = [];

        foreach (var entry in Listing(reply))
        {
            // The machine's own answer for an identifier it does not have, and leaving it out says so.
            if (IsNoSuch(entry, ceids.Count > 0))
            {
                continue;
            }

            if (entry is not { IsList: true, Count: >= 2 } || !GemItems.TryReadId(entry[0], out var id))
            {
                throw Unlisted(reply, "a CEID");
            }

            List<ulong> variables = [];

            // An event with no variable list is one the machine did not describe that far. A list
            // with a variable in it this end cannot read is different: shortened, it says the event
            // is not about that variable.
            foreach (var vid in entry.Count > 2 ? Identifiers(entry[2]) : [])
            {
                if (!GemItems.TryReadId(vid, out var read))
                {
                    throw Unlisted(reply, "a VID");
                }

                variables.Add(read);
            }

            descriptions.Add(new GemEventDescription(id, GemItems.ReadText(entry[1]), variables));
        }

        return descriptions;
    }

    /// <summary>Sends a command with no parameters - S2F21, answered by S2F22.</summary>
    /// <param name="command">What to do - <c>RCMD</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What happened - <c>CMDA</c>, which names three outcomes.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="command"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no <c>CMDA</c>.</exception>
    /// <remarks>
    /// <strong>Use <see cref="SendCommandAsync"/> unless you need this one.</strong> S2F41 carries
    /// parameters and answers with <c>HCACK</c>'s seven codes; this carries none and answers with
    /// three, so "completion later" and "already in the desired condition" come back as
    /// <see cref="GemRemoteCommandAcknowledgement.CannotPerformNow"/>. The narrowing is the
    /// message's, not this library's - an empty parameter list on S2F41 asks the same thing and
    /// gets the fuller answer.
    /// </remarks>
    public async ValueTask<GemRemoteCommandAcknowledgement> SendRemoteCommandAsync(
        string command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        using var reply = await RequestAsync(
            new SecsMessage(2, 21, replyExpected: true)
            {
                Name = "RemoteCommand",
                Item = SecsItem.A(command).Named("RCMD"),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemRemoteCommandAcknowledgement)ReadNamedCode(reply, 3, "CMDA");
    }

    /// <summary>Asks the machine for one of its resets - S2F19, answered by S2F20.</summary>
    /// <param name="code">Which reset - one of the codes the machine's documentation declares.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the machine accepted it - <c>RAC</c>.</returns>
    /// <exception cref="SecsException">The reply carried no code.</exception>
    /// <remarks>
    /// <para>
    /// <strong>Accepted, not done.</strong> The machine answers before it resets, because a reset
    /// that drops the link would otherwise lose the answer - so <see cref="GemResetAcknowledgement.Ok"/>
    /// can be followed by the connection going away, and a host that sees that after a reset it
    /// asked for has been told the truth twice.
    /// </para>
    /// <para>
    /// <strong>Which code does what is in the machine's documentation.</strong> <c>RIC</c> names 1 as
    /// a power up reset and reserves the rest. One refusal code covers every reason, so a Denied says
    /// only that the machine will not - the equipment's log says why.
    /// </para>
    /// </remarks>
    public async ValueTask<GemResetAcknowledgement> ResetAsync(
        byte code,
        CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            new SecsMessage(2, 19, replyExpected: true)
            {
                Name = "ResetInitializeSend",
                Item = SecsItem.U1(code).Named("RIC"),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemResetAcknowledgement)ReadNamedCode(reply, 2, "RAC");
    }

    /// <summary>Sends bytes and checks the same ones come back - S2F25, answered by S2F26.</summary>
    /// <param name="body">What to send - <c>ABS</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the machine echoed exactly what it was sent.</returns>
    /// <remarks>
    /// <para>
    /// <strong>The one message here that changes nothing</strong>, which is what makes it the right
    /// first thing to send when a link is behaving oddly: it proves a body crosses in both
    /// directions without touching the machine's state. A machine is expected to answer it
    /// off-line as well as on, so a refusal is itself a finding.
    /// </para>
    /// <para>
    /// Returns whether the echo matched rather than the bytes, because a loopback whose answer you
    /// have to compare yourself is a loopback half done. <see cref="LoopbackDataAsync"/> hands back
    /// the bytes for a caller that wants to see them.
    /// </para>
    /// </remarks>
    public async ValueTask<bool> LoopbackAsync(
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken = default)
    {
        var echoed = await LoopbackDataAsync(body, cancellationToken).ConfigureAwait(false);

        return echoed.Span.SequenceEqual(body.Span);
    }

    /// <summary>Sends bytes and hands back what came of them - S2F25, answered by S2F26.</summary>
    /// <param name="body">What to send - <c>ABS</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The echoed bytes, copied out of the reply.</returns>
    /// <remarks>
    /// Copied, because the reply's item borrows pooled memory and is released with it. Empty when
    /// the machine answered with no body at all, which is not the same as answering with zero
    /// bytes - and neither is an error this method raises, because what to make of a bad echo is
    /// the caller's question.
    /// </remarks>
    public async ValueTask<ReadOnlyMemory<byte>> LoopbackDataAsync(
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            new SecsMessage(2, 25, replyExpected: true)
            {
                Name = "LoopbackDiagnosticRequest",
                Item = SecsItem.B(body.ToArray()).Named("ABS"),
            },
            cancellationToken).ConfigureAwait(false);

        return GemItems.ReadBytes(reply.Item);
    }

    /// <summary>Asks the equipment to go off-line - S1F15.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OFLACK.</returns>
    public async ValueTask<GemOfflineAcknowledgement> RequestOfflineAsync(CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            new SecsMessage(1, 15, replyExpected: true) { Name = "RequestOffLine" },
            cancellationToken).ConfigureAwait(false);

        return (GemOfflineAcknowledgement)ReadNamedCode(reply, 1, "OFLACK");
    }

    /// <summary>Asks the equipment to go on-line - S1F17.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>ONLACK.</returns>
    /// <remarks>
    /// <see cref="GemOnlineAcknowledgement.AlreadyOnline"/> is not a failure, and E30 is explicit
    /// about that: the host asked for a state the machine is already in.
    /// </remarks>
    public async ValueTask<GemOnlineAcknowledgement> RequestOnlineAsync(CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            new SecsMessage(1, 17, replyExpected: true) { Name = "RequestOnLine" },
            cancellationToken).ConfigureAwait(false);

        return (GemOnlineAcknowledgement)ReadNamedCode(reply, 3, "ONLACK");
    }

    // ----------------------------------------------------------------- stream 2

    /// <summary>Reads equipment constants - S2F13.</summary>
    /// <param name="ecids">The identifiers. An empty list asks for every constant.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>S2F14. <strong>The caller owns it</strong> and must dispose it.</returns>
    /// <exception cref="SecsException">
    /// S2F14 carried another number of values than was asked for, as for <see cref="ReadStatusAsync"/>.
    /// </exception>
    public ValueTask<SecsMessage> ReadConstantsAsync(
        IReadOnlyList<ulong> ecids,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ecids);

        return RequestValuesAsync(
            new SecsMessage(2, 13, replyExpected: true)
            {
                Name = "EquipmentConstantRequest",
                Item = GemItems.IdList(ecids),
            },
            ecids.Count,
            cancellationToken);
    }

    /// <summary>Writes equipment constants - S2F15.</summary>
    /// <param name="values">The identifiers and their new values.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>EAC.</returns>
    /// <remarks>
    /// <para>
    /// The value items are placed in the request and <strong>disposed with it</strong>, which is
    /// how <see cref="SecsMessage"/> owns its body everywhere else in this stack. Build them for
    /// the call; do not hold them afterwards.
    /// </para>
    /// <para>
    /// E30 makes this all-or-nothing: an equipment that refuses one constant applies none of them.
    /// </para>
    /// </remarks>
    public async ValueTask<GemEquipmentConstantAcknowledgement> WriteConstantsAsync(
        IReadOnlyList<(ulong Id, SecsItem Value)> values,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);

        var entries = new SecsItem[values.Count];

        for (var i = 0; i < values.Count; i++)
        {
            entries[i] = SecsItem.L(
                GemItems.IdItem(values[i].Id).Named("ECID"),
                values[i].Value.Named("ECV"));
        }

        using var reply = await RequestAsync(
            new SecsMessage(2, 15, replyExpected: true)
            {
                Name = "NewEquipmentConstantSend",
                Item = SecsItem.L(entries),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemEquipmentConstantAcknowledgement)ReadNamedCode(reply, 4, "EAC");
    }

    /// <summary>Defines, moves and removes limits on some variables - S2F45.</summary>
    /// <param name="definitions">
    /// What to change. Each changes the limits it names; one that names none removes every limit on
    /// its variable, and an empty list removes every limit on every variable.
    /// </param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>VLAACK, and everything the equipment found wrong.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="definitions"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">S2F46 did not carry a VLAACK and a list.</exception>
    /// <remarks>
    /// <para>
    /// Accepted means the limits are in force, not that anything has crossed one. The crossings
    /// arrive afterwards as the collection event the equipment documents for the variable, which
    /// is why S2F45 carries no CEID: the limit is the host's and the event is the machine's.
    /// </para>
    /// <para>
    /// <strong>All or nothing.</strong> A definition with one fault in it changes nothing, and
    /// <see cref="GemVariableLimitReply.Errors"/> has every fault the machine found.
    /// </para>
    /// </remarks>
    public async ValueTask<GemVariableLimitReply> DefineVariableLimitsAsync(
        IReadOnlyList<GemVariableLimitDefinition> definitions,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(definitions);

        using var reply = await RequestAsync(
            new SecsMessage(2, 45, replyExpected: true)
            {
                Name = "DefineVariableLimitAttributes",
                Item = GemLimitCodec.WriteDefinitions(NextDataId(), definitions),
            },
            cancellationToken).ConfigureAwait(false);

        return GemLimitCodec.TryReadReply(reply.Item)
            ?? throw new SecsException("S2F46 did not carry a VLAACK and a list of what was wrong.");
    }

    /// <summary>Removes every limit on every variable - S2F45 with an empty list.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>VLAACK.</returns>
    public ValueTask<GemVariableLimitReply> DeleteAllVariableLimitsAsync(CancellationToken cancellationToken = default)
        => DefineVariableLimitsAsync([], cancellationToken);

    /// <summary>Asks what limits are in force - S2F47.</summary>
    /// <param name="variableIds">The variables. An empty list asks about every one that can have limits.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>One entry per variable the equipment reported.</returns>
    /// <exception cref="SecsException">
    /// S2F48 was not a listing, or an entry in it could not be read whole. A limit left out is a limit
    /// the machine is not watching.
    /// </exception>
    /// <remarks>
    /// The entries carry the range a boundary has to stay in as well as the limits in force, which
    /// is what a host needs before it asks for one. A variable that cannot be watched, or that the
    /// machine does not have, comes back with
    /// <see cref="GemVariableLimitAttributes.SupportsLimits"/> <see langword="false"/>.
    /// </remarks>
    public async ValueTask<IReadOnlyList<GemVariableLimitAttributes>> ReadVariableLimitsAsync(
        IReadOnlyList<ulong> variableIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(variableIds);

        using var reply = await RequestAsync(
            new SecsMessage(2, 47, replyExpected: true)
            {
                Name = "VariableLimitAttributeRequest",
                Item = GemItems.IdList(variableIds),
            },
            cancellationToken).ConfigureAwait(false);

        List<GemVariableLimitAttributes> attributes = [];

        foreach (var entry in Listing(reply))
        {
            // Not this row's own form for a variable the machine does not have, and a machine that
            // answers with nothing at all in its place has still said so.
            if (IsNoSuch(entry, variableIds.Count > 0))
            {
                continue;
            }

            attributes.Add(GemLimitCodec.TryReadAttributes(entry)
                ?? throw Unlisted(reply, "a VID, its range and its limits"));
        }

        return attributes;
    }

    /// <summary>Starts a trace - S2F23.</summary>
    /// <param name="trace">What to sample, how often, and how many samples travel together.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>TIAACK.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="trace"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The period is not positive, or is longer than the <c>hhmmsscc</c> field can carry.
    /// </exception>
    /// <remarks>
    /// <para>
    /// Refused where it would be refused: DSPER travels as six or eight characters, so a period
    /// finer than a hundredth of a second rounds away and one of a hundred hours or more does not
    /// fit at all. Both are caught here rather than sent and denied, because a TIAACK 3 for a
    /// period the host could have checked is a round trip spent on arithmetic.
    /// </para>
    /// <para>
    /// The samples arrive afterwards as <see cref="TraceDataReceived"/>, in groups of REPGSZ. This
    /// host remembers how many variables the trace has, because S6F1 does not say where one sample
    /// ends and the next begins; see <see cref="GemTraceDataEventArgs.Samples"/>.
    /// </para>
    /// </remarks>
    public async ValueTask<GemTraceAcknowledgement> StartTraceAsync(
        GemTraceRequest trace,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(trace);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(trace.Period, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(trace.Period.TotalHours, 99d);

        var variables = trace.VariableIds.Count;

        // A TRID used before with another number of variables may still have groups on the way, so
        // while the answer is awaited its groups are divided by neither number, which is what nought
        // says here. Otherwise the number goes in before the request does: the first group may be
        // handled before this is resumed.
        var known = _traceVariables.TryGetValue(trace.Id, out var before) && before > 0;

        _traceVariables[trace.Id] = known && before != variables ? 0 : variables;

        GemTraceAcknowledgement? answer = null;

        try
        {
            answer = await InitializeTraceAsync(
                trace.Id,
                GemItems.WritePeriod(trace.Period),
                trace.TotalSamples,
                trace.GroupSize,
                trace.VariableIds,
                cancellationToken).ConfigureAwait(false);

            return answer.Value;
        }
        finally
        {
            // A refusal leaves whatever was running under this TRID as it was, and that may be a
            // trace this host never knew the variables of. A request nobody answered may have been
            // obeyed. Neither leaves a number to divide by.
            if (answer == GemTraceAcknowledgement.Accepted || (known && before == variables))
            {
                _traceVariables[trace.Id] = variables;
            }
            else if (answer is not null && known)
            {
                _traceVariables[trace.Id] = before;
            }
            else
            {
                _traceVariables.TryRemove(trace.Id, out _);
            }
        }
    }

    /// <summary>Stops a trace - S2F23 asking for no samples.</summary>
    /// <param name="traceId">TRID.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>TIAACK.</returns>
    /// <remarks>
    /// E5 defines S2F23 as <em>initialising</em> a trace, so re-initialising one to take no
    /// samples and cancelling it are the same request - see <see cref="GemTraceRequest"/> for why
    /// that reading is the safe one. Accepted for a trace that was not running: the host wanted it
    /// stopped, and it is stopped.
    /// </remarks>
    public ValueTask<GemTraceAcknowledgement> StopTraceAsync(
        uint traceId,
        CancellationToken cancellationToken = default)
        => InitializeTraceAsync(traceId, "000001", 0, 0, [], cancellationToken);

    /// <summary>Reads the equipment's clock - S2F17.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The instant in UTC, or <see langword="null"/> when TIME was not one of E5's formats.</returns>
    public async ValueTask<DateTimeOffset?> ReadClockAsync(CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            new SecsMessage(2, 17, replyExpected: true) { Name = "DateAndTimeRequest" },
            cancellationToken).ConfigureAwait(false);

        if (reply.Item is not { } item || !item.Format.IsText())
        {
            return null;
        }

        return GemItems.TryParseTimestamp(item.GetString(), out var value)
            ? new DateTimeOffset(value, TimeSpan.Zero)
            : null;
    }

    /// <summary>Sets the equipment's clock - S2F31.</summary>
    /// <param name="when">The instant. <see langword="null"/> sends this host's current time.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>TIACK.</returns>
    /// <remarks>
    /// Sent in E5's sixteen-character form, which carries hundredths. The equipment keeps the
    /// difference as an offset rather than touching the operating system clock.
    /// </remarks>
    public async ValueTask<GemTimeAcknowledgement> SetClockAsync(
        DateTimeOffset? when = null,
        CancellationToken cancellationToken = default)
    {
        var instant = (when ?? _timeProvider.GetUtcNow()).UtcDateTime;

        using var reply = await RequestAsync(
            new SecsMessage(2, 31, replyExpected: true)
            {
                Name = "DateAndTimeSetRequest",
                Item = SecsItem.A(instant.ToString("yyyyMMddHHmmssff", CultureInfo.InvariantCulture)).Named("TIME"),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemTimeAcknowledgement)ReadNamedCode(reply, 2, "TIACK");
    }

    /// <summary>Reads the equipment constant namelist - S2F29.</summary>
    /// <param name="ecids">The identifiers. An empty list asks for every constant.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>One description per entry, in the order the equipment gave them.</returns>
    /// <exception cref="SecsException">
    /// S2F30 was not a listing, or an entry in it carried no identifier this end could read. Left out, it
    /// would say the machine does not have it - which is what a zero-length entry says, and those are left
    /// out.
    /// </exception>
    public async ValueTask<IReadOnlyList<GemConstantDescription>> ReadConstantNamelistAsync(
        IReadOnlyList<ulong> ecids,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ecids);

        using var reply = await RequestAsync(
            new SecsMessage(2, 29, replyExpected: true)
            {
                Name = "EquipmentConstantNamelistRequest",
                Item = GemItems.IdList(ecids),
            },
            cancellationToken).ConfigureAwait(false);

        List<GemConstantDescription> descriptions = [];

        foreach (var entry in Listing(reply))
        {
            // The machine's own answer for an identifier it does not have, and leaving it out says so.
            if (IsNoSuch(entry, ecids.Count > 0))
            {
                continue;
            }

            if (entry is not { IsList: true, Count: 6 } || !GemItems.TryReadId(entry[0], out var id))
            {
                throw Unlisted(reply, "an ECID");
            }

            descriptions.Add(new GemConstantDescription(
                id,
                GemItems.ReadText(entry[1]),
                GemItems.ReadText(entry[5]),
                Encode(entry[2]),
                Encode(entry[3]),
                Encode(entry[4])));
        }

        return descriptions;
    }

    /// <summary>Defines reports - S2F33.</summary>
    /// <param name="reports">Each report and the variables it carries, in order.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>DRACK.</returns>
    /// <remarks>
    /// A report that is already defined is redefined. To remove one, define it with no variables;
    /// to remove all of them, call <see cref="DeleteAllReportsAsync"/>.
    /// </remarks>
    public async ValueTask<GemDefineReportAcknowledgement> DefineReportsAsync(
        IReadOnlyList<(ulong ReportId, IReadOnlyList<ulong> VariableIds)> reports,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reports);

        var definitions = new SecsItem[reports.Count];

        for (var i = 0; i < reports.Count; i++)
        {
            definitions[i] = SecsItem.L(
                GemItems.IdItem(reports[i].ReportId).Named("RPTID"),
                GemItems.IdList(reports[i].VariableIds));
        }

        return await SendReportDefinitionsAsync(SecsItem.L(definitions), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Deletes every report definition - S2F33 with an empty list.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>DRACK.</returns>
    /// <remarks>
    /// E30 gives the empty list this meaning, and it is the one place where sending what the host
    /// literally asked for would do far less than it meant. Worth doing before defining a set, so
    /// a host inherits nothing from whoever had the link last.
    /// </remarks>
    public ValueTask<GemDefineReportAcknowledgement> DeleteAllReportsAsync(CancellationToken cancellationToken = default)
        => SendReportDefinitionsAsync(SecsItem.L(), cancellationToken);

    /// <summary>Links reports to collection events - S2F35.</summary>
    /// <param name="links">Each event and the reports it should carry.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>LRACK.</returns>
    public async ValueTask<GemLinkReportAcknowledgement> LinkEventsAsync(
        IReadOnlyList<(ulong EventId, IReadOnlyList<ulong> ReportIds)> links,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(links);

        var entries = new SecsItem[links.Count];

        for (var i = 0; i < links.Count; i++)
        {
            entries[i] = SecsItem.L(
                GemItems.IdItem(links[i].EventId).Named("CEID"),
                GemItems.IdList(links[i].ReportIds));
        }

        using var reply = await RequestAsync(
            new SecsMessage(2, 35, replyExpected: true)
            {
                Name = "LinkEventReport",
                Item = SecsItem.L(NextDataId(), SecsItem.L(entries)),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemLinkReportAcknowledgement)ReadNamedCode(reply, 6, "LRACK");
    }

    /// <summary>Enables or disables collection events - S2F37.</summary>
    /// <param name="enable">Whether the equipment should report them.</param>
    /// <param name="ceids">The events. An empty list means every event the equipment has.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>ERACK.</returns>
    public async ValueTask<GemEnableEventAcknowledgement> EnableEventsAsync(
        bool enable,
        IReadOnlyList<ulong> ceids,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ceids);

        using var reply = await RequestAsync(
            new SecsMessage(2, 37, replyExpected: true)
            {
                Name = "EnableDisableEventReport",
                Item = SecsItem.L(SecsItem.Boolean(enable).Named("CEED"), GemItems.IdList(ceids)),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemEnableEventAcknowledgement)ReadNamedCode(reply, 2, "ERACK");
    }

    /// <summary>Enables or disables the notification form of one event - S6F29.</summary>
    /// <param name="enable">NRED: whether the equipment may announce it with S6F25.</param>
    /// <param name="ceid">The CEID. One per message, because the row carries one and not a list.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>ACKC6.</returns>
    /// <remarks>
    /// <para>
    /// A different switch from <see cref="EnableEventsAsync"/>. S2F37 decides whether an event
    /// reports at all; this decides whether the equipment may announce it as a <em>notification</em>
    /// report rather than as S6F3 or S6F11. Both have to be on before an S6F25 arrives, and every
    /// declared event starts notifying, so a host that never sends this sees exactly what it saw
    /// before the row was served.
    /// </para>
    /// <para>
    /// <strong>`ACKC6` has one refusal code</strong>, so a <see cref="GemReportAcknowledgement.Error"/>
    /// does not say whether the CEID was unknown or the body unreadable. Four rows of this stream
    /// answer with that item and it has named nothing but accepted since the reference was written,
    /// which is the item's limit rather than a choice made here.
    /// </para>
    /// </remarks>
    public async ValueTask<GemReportAcknowledgement> EnableNotificationReportAsync(
        bool enable,
        ulong ceid,
        CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            new SecsMessage(6, 29, replyExpected: true)
            {
                Name = "EnableDisableNotificationReportSend",
                Item = SecsItem.L(SecsItem.Boolean(enable).Named("NRED"), GemItems.IdItem(ceid).Named("CEID")),
            },
            cancellationToken).ConfigureAwait(false);

        // ACKC6 names zero and reserves 1 to 63, so the fold boundary is 1 - which is where
        // GemReportAcknowledgement.Error sits. A 2 here would return a value the enum has no
        // member for, and this is the first site in the repository that READS this item: every
        // other ACKC6 in this package writes one.
        return (GemReportAcknowledgement)ReadNamedCode(reply, 1, "ACKC6");
    }

    /// <summary>Sends a remote command - S2F41 - and returns HCACK alone.</summary>
    /// <param name="command">RCMD.</param>
    /// <param name="parameters">The CPNAME and CPVAL pairs, which may be empty.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>HCACK.</returns>
    /// <remarks>
    /// <para>
    /// <strong>HCACK 4 is a success.</strong> Zero means the command is done and four means it has
    /// been accepted and will finish later, which a host learns about through a collection event.
    /// Anything else is a refusal. This is the acknowledgement code most likely to be read
    /// backwards, which is most of the reason this class exists.
    /// </para>
    /// <para>
    /// Parameter values are text. E5 allows CPVAL to be any item, and a host that needs one builds
    /// the S2F41 itself - but a remote command whose parameters are a lot number and a recipe name
    /// is the overwhelming majority of them.
    /// </para>
    /// <para>
    /// <strong>S2F42 also names the parameters it refused</strong>, and this method drops them. A
    /// host that needs to know which parameter an <c>InvalidParameter</c> was about calls
    /// <see cref="SendHostCommandAsync"/>, which sends the same message and returns the reply whole.
    /// </para>
    /// </remarks>
    public async ValueTask<GemHostCommandAcknowledgement> SendCommandAsync(
        string command,
        IReadOnlyList<(string Name, string Value)> parameters,
        CancellationToken cancellationToken = default)
        => (await SendHostCommandAsync(command, parameters, cancellationToken).ConfigureAwait(false)).Acknowledgement;

    /// <summary>Sends a remote command - S2F41 - and returns S2F42 whole.</summary>
    /// <param name="command">RCMD.</param>
    /// <param name="parameters">The CPNAME and CPVAL pairs, which may be empty.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>HCACK, and each parameter the machine refused with its CPACK.</returns>
    /// <exception cref="SecsException">S2F42 carried no HCACK.</exception>
    /// <remarks>
    /// <para>
    /// The same message as <see cref="SendCommandAsync"/>, read further. A machine that answers
    /// <see cref="GemHostCommandAcknowledgement.InvalidParameter"/> may say which parameters and why
    /// - <see cref="GemEquipment"/> does, for every pair it could not read - and this is the only
    /// place a host can learn it without a trace of the wire.
    /// </para>
    /// <para>
    /// <strong>Every entry in the list is kept, in order.</strong> A <c>CPACK</c> outside the
    /// table - zero included, because the table starts at 1 - or missing altogether reads as
    /// <see cref="GemCommandParameterAcknowledgement.Other"/>, and a reserved code is logged. A
    /// reply list read one entry short would leave the host believing a refused parameter was fine.
    /// </para>
    /// </remarks>
    public async ValueTask<GemHostCommandResult> SendHostCommandAsync(
        string command,
        IReadOnlyList<(string Name, string Value)> parameters,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(parameters);

        var entries = new SecsItem[parameters.Count];

        for (var i = 0; i < parameters.Count; i++)
        {
            entries[i] = SecsItem.L(
                SecsItem.A(parameters[i].Name).Named("CPNAME"),
                SecsItem.A(parameters[i].Value).Named("CPVAL"));
        }

        using var reply = await RequestAsync(
            new SecsMessage(2, 41, replyExpected: true)
            {
                Name = "HostCommandSend",
                Item = SecsItem.L(SecsItem.A(command).Named("RCMD"), SecsItem.L(entries)),
            },
            cancellationToken).ConfigureAwait(false);

        // S2F42 is L[2]{HCACK, L[n]{parameter acknowledgements}}, so the code is inside the list.
        // E5 reserves 7 to 63 for the equipment. Reading one of those as itself would hand back an
        // enum value with no name, which is what this used to do.
        var hcack = (GemHostCommandAcknowledgement)ReadNamedCode(
            reply,
            (byte)GemHostCommandAcknowledgement.Other,
            "HCACK",
            0);

        return new GemHostCommandResult
        {
            Acknowledgement = hcack,
            Faults = ReadParameterFaults(reply),
        };
    }

    // ----------------------------------------------------------------- stream 5

    /// <summary>Enables or disables an alarm - S5F3.</summary>
    /// <param name="enable">Whether the equipment should report it.</param>
    /// <param name="alarmId">The alarm, or zero for every alarm.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>ACKC5.</returns>
    /// <remarks>
    /// ALED is sent as E5 defines it: a binary item whose top bit is the choice. Zero as the
    /// identifier means all of them, which E5 also allows as a zero-length ALID.
    /// </remarks>
    public async ValueTask<GemAlarmAcknowledgement> EnableAlarmAsync(
        bool enable,
        ulong alarmId = 0,
        CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            new SecsMessage(5, 3, replyExpected: true)
            {
                Name = "EnableDisableAlarmSend",
                Item = SecsItem.L(
                    SecsItem.B(enable ? (byte)0x80 : (byte)0x00).Named("ALED"),
                    alarmId == 0 ? SecsItem.L() : GemItems.IdItem(alarmId).Named("ALID")),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemAlarmAcknowledgement)ReadNamedCode(reply, 1, "ACKC5");
    }

    /// <summary>Lists alarms and whether each is in alarm - S5F5.</summary>
    /// <param name="alarmIds">The alarms. An empty list asks for every alarm the equipment has.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>One report per entry.</returns>
    /// <exception cref="SecsException">
    /// The reply was not a listing, or an entry in it had no <c>ALCD</c> or no <c>ALID</c> this end could
    /// read. The top bit of the code is whether the alarm is set, so one read as nought has cleared.
    /// </exception>
    public ValueTask<IReadOnlyList<GemAlarmReport>> ListAlarmsAsync(
        IReadOnlyList<ulong> alarmIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(alarmIds);

        return ReadAlarmListAsync(
            new SecsMessage(5, 5, replyExpected: true)
            {
                Name = "ListAlarmsRequest",

                // One item holding every ALID, not a list of them: S5F5 is the one request here
                // that is written that way. Zero length asks for all.
                Item = GemItems.IdVector(alarmIds).Named("ALID"),
            },
            asked: alarmIds.Count > 0,
            cancellationToken);
    }

    /// <summary>Lists the alarms the equipment is allowed to report - S5F7.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>One report per enabled alarm.</returns>
    /// <exception cref="SecsException">
    /// The reply was not a listing, or an entry in it had no <c>ALCD</c> or no <c>ALID</c> this end could
    /// read. The top bit of the code is whether the alarm is set, so one read as nought has cleared.
    /// </exception>
    /// <remarks>
    /// A different question from <see cref="ListAlarmsAsync"/>: that one answers which alarms are
    /// in alarm, and this one answers which the host has asked to hear about.
    /// </remarks>
    public ValueTask<IReadOnlyList<GemAlarmReport>> ListEnabledAlarmsAsync(CancellationToken cancellationToken = default)
        => ReadAlarmListAsync(
            new SecsMessage(5, 7, replyExpected: true) { Name = "ListEnabledAlarmRequest" },
            asked: false,
            cancellationToken);

    // ----------------------------------------------------------------- stream 6

    /// <summary>Asks for one collection event's reports - S6F15.</summary>
    /// <param name="eventId">CEID.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>S6F16. <strong>The caller owns it</strong> and must dispose it.</returns>
    /// <remarks>A zero-length body means the equipment does not have that event.</remarks>
    public ValueTask<SecsMessage> RequestEventReportAsync(
        ulong eventId,
        CancellationToken cancellationToken = default)
        => RequestAsync(
            new SecsMessage(6, 15, replyExpected: true)
            {
                Name = "EventReportRequest",
                Item = GemItems.IdItem(eventId).Named("CEID"),
            },
            cancellationToken);

    /// <summary>Asks for one report - S6F19.</summary>
    /// <param name="reportId">RPTID.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>S6F20. <strong>The caller owns it</strong> and must dispose it.</returns>
    /// <remarks>A zero-length body means that report is not defined.</remarks>
    public ValueTask<SecsMessage> RequestReportAsync(
        ulong reportId,
        CancellationToken cancellationToken = default)
        => RequestAsync(
            new SecsMessage(6, 19, replyExpected: true)
            {
                Name = "IndividualReportRequest",
                Item = GemItems.IdItem(reportId).Named("RPTID"),
            },
            cancellationToken);

    /// <summary>Asks for one report with its names and units beside the values - S6F17.</summary>
    /// <param name="reportId">RPTID.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>S6F18. <strong>The caller owns it</strong> and must dispose it.</returns>
    /// <remarks>
    /// <para>
    /// The annotated twin of <see cref="RequestReportAsync"/>, and the difference is worth the
    /// extra row: S6F20 answers with values in the order the report defines them, so a host has to
    /// have read S2F11 or S1F12 already to know what the third number means. S6F18 answers with
    /// each value identified and its units attached, which is enough on its own.
    /// </para>
    /// <para>
    /// Pass the reply to <see cref="ReadAnnotatedReport"/> while you still hold it. A zero-length
    /// body means that report is not defined, exactly as it does for S6F19.
    /// </para>
    /// </remarks>
    public ValueTask<SecsMessage> RequestAnnotatedReportAsync(
        ulong reportId,
        CancellationToken cancellationToken = default)
        => RequestAsync(
            new SecsMessage(6, 17, replyExpected: true)
            {
                Name = "AnnotatedIndividualReportRequest",
                Item = GemItems.IdItem(reportId).Named("RPTID"),
            },
            cancellationToken);

    /// <summary>Reads an S6F18 body into its annotated values.</summary>
    /// <param name="reply">The S6F18 from <see cref="RequestAnnotatedReportAsync"/>.</param>
    /// <returns>One entry per value, or an empty list for a report the equipment does not define.</returns>
    /// <exception cref="SecsException">
    /// The body was not a list, or an entry in it was not a <c>VID</c>, a <c>V</c> and <c>UNITS</c>.
    /// </exception>
    /// <remarks>
    /// <strong>Each value is a view into <paramref name="reply"/></strong>, which the caller owns:
    /// the entries are valid for as long as that message is held. A static method rather than
    /// something that hands back owned data, because <c>V</c> has no format in the reference and
    /// this library will not invent one in order to copy it - the same decision S6F11 made.
    /// </remarks>
    public static IReadOnlyList<GemAnnotatedValue> ReadAnnotatedReport(SecsMessage reply)
    {
        ArgumentNullException.ThrowIfNull(reply);

        List<GemAnnotatedValue> values = [];

        foreach (var entry in Listing(reply))
        {
            if (entry is not { IsList: true, Count: 3 } || !GemItems.TryReadId(entry[0], out var variableId))
            {
                throw Unlisted(reply, "a VID, a V and UNITS");
            }

            values.Add(new GemAnnotatedValue(variableId, entry[1], GemItems.ReadText(entry[2])));
        }

        return values;
    }

    /// <summary>Asks for the data the equipment filed under one identifier - S6F7.</summary>
    /// <param name="dataId">DATAID.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>S6F8. <strong>The caller owns it</strong> and must dispose it.</returns>
    /// <remarks>
    /// <para>
    /// The pull half of the unformatted pair: S6F9 is the machine sending data it chose to send,
    /// and this asks for data by the identifier it was sent under. A host knows such an identifier
    /// because it saw one go past - in an S6F5 inquiry, or in an S6F9 it could not store at the
    /// time - so this is how the second attempt gets made.
    /// </para>
    /// <para>
    /// <c>DATAID</c> is defined and carried untouched; what it selects is between the host and the
    /// machine, exactly as a <c>CEID</c> or an <c>RPTID</c> is. A zero-length body means the
    /// equipment has nothing filed under it.
    /// </para>
    /// </remarks>
    public ValueTask<SecsMessage> RequestDataTransferAsync(
        ulong dataId,
        CancellationToken cancellationToken = default)
        => RequestAsync(
            new SecsMessage(6, 7, replyExpected: true)
            {
                Name = "DataTransferRequest",
                Item = GemItems.IdItem(dataId).Named("DATAID"),
            },
            cancellationToken);

    /// <summary>Asks which reports are linked to one collection event - S6F27.</summary>
    /// <param name="eventId">CEID.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The linked report identifiers, empty for an event the equipment does not have.</returns>
    /// <exception cref="SecsException">
    /// S6F28 carried an <c>RPTID</c> this end could not read, or one no <c>U4</c> holds.
    /// </exception>
    /// <remarks>
    /// <para>
    /// <strong>The read-back of S2F35</strong>, which this package has been able to write for as
    /// long as it has existed and until now could not read. A host that restarts, or one that has
    /// taken over from another, holds no record of what the last host linked - and S2F35 is no use
    /// for probing, since sending it is what changes the table.
    /// </para>
    /// <para>
    /// Report identifiers only. What each report contains is a question for S2F11, and what the
    /// values are is one for <see cref="RequestReportAsync"/>.
    /// </para>
    /// </remarks>
    public async ValueTask<IReadOnlyList<uint>> RequestNotificationReportsAsync(
        ulong eventId,
        CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            new SecsMessage(6, 27, replyExpected: true)
            {
                Name = "NotificationReportRequest",
                Item = GemItems.IdItem(eventId).Named("CEID"),
            },
            cancellationToken).ConfigureAwait(false);

        List<uint> reports = [];

        // A zero-length body is a machine with no such event, and any other shape that is not a CEID
        // and its reports is not an answer about this one.
        if (reply.Item is not { Count: > 0 } body)
        {
            return reports;
        }

        if (body is not { IsList: true, Count: 2 })
        {
            throw Unlisted(reply, "a CEID and its reports");
        }

        foreach (var entry in Identifiers(body[1]))
        {
            // A list of n is n, and each entry names a report a host defined: skipped, the answer
            // was a shorter list than the machine sent, and clamped onto 4294967295 it named a
            // report nobody linked. Neither is an answer, so neither is returned.
            if (!GemItems.TryReadU4(entry, out var reportId))
            {
                throw Unlisted(reply, "an RPTID that fits a U4");
            }

            reports.Add(reportId);
        }

        return reports;
    }

    // ----------------------------------------------------------------- stream 2, service programs

    /// <summary>Asks whether a service program may be sent - S2F1.</summary>
    /// <param name="id">SPID.</param>
    /// <param name="length">LENGTH, in bytes.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>GRANT.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <strong>Send this before <see cref="SendServiceProgramAsync"/>, always.</strong> S2F3 carries
    /// only the program - no <c>SPID</c> at all - so the identifier it is filed under is the one from
    /// the inquire that preceded it. An S2F3 with no granted inquire behind it is refused.
    /// </remarks>
    public async ValueTask<GemGrant> InquireServiceProgramAsync(
        string id,
        int length,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        using var reply = await RequestAsync(
            new SecsMessage(2, 1, replyExpected: true)
            {
                Name = "ServiceProgramLoadInquire",
                Item = SecsItem.L(
                    SecsItem.A(id).Named("SPID"),
                    SecsItem.U4((uint)Math.Max(length, 0)).Named("LENGTH")),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemGrant)ReadNamedCode(reply, 4, "GRANT");
    }

    /// <summary>Sends the service program the last inquire was granted for - S2F3.</summary>
    /// <param name="program">SPD. This library's equipment refuses an empty one.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>SPAACK.</returns>
    /// <remarks>
    /// There is no identifier in this row. See <see cref="InquireServiceProgramAsync"/>.
    /// </remarks>
    public async ValueTask<GemServiceProgramAcknowledgement> SendServiceProgramAsync(
        ReadOnlyMemory<byte> program,
        CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            new SecsMessage(2, 3, replyExpected: true)
            {
                Name = "ServiceProgramSend",
                Item = SecsItem.B(program.ToArray()).Named("SPD"),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemServiceProgramAcknowledgement)ReadNamedCode(reply, 1, "SPAACK");
    }

    /// <summary>Asks for a service program back - S2F5.</summary>
    /// <param name="id">SPID.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>SPD, or <see langword="null"/> for a program the equipment does not have.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">
    /// S2F6 carried something that is not binary. The machine has the program, and this end cannot
    /// read what it sent.
    /// </exception>
    /// <remarks>
    /// A zero-length <c>SPD</c> is read as "no such program", because the row carries no
    /// acknowledgement to put a refusal in.
    /// </remarks>
    public async ValueTask<ReadOnlyMemory<byte>?> RequestServiceProgramAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        using var reply = await RequestAsync(
            new SecsMessage(2, 5, replyExpected: true)
            {
                Name = "ServiceProgramLoadRequest",
                Item = SecsItem.A(id).Named("SPID"),
            },
            cancellationToken).ConfigureAwait(false);

        if (IsNothing(reply))
        {
            return null;
        }

        return reply.Item!.Format == SecsFormat.Binary
            ? reply.Item.GetMemory<byte>().ToArray()
            : throw Unlisted(reply, "an SPD");
    }

    /// <summary>Tells the equipment to run a service program - S2F7.</summary>
    /// <param name="id">SPID.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>CSAACK.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Accepted means it started, not that it finished - nothing in the row carries a duration.
    /// <see cref="ReadServiceProgramResultsAsync"/> is how a host asks what it produced.
    /// </remarks>
    public async ValueTask<GemServiceProgramRunAcknowledgement> RunServiceProgramAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        using var reply = await RequestAsync(
            new SecsMessage(2, 7, replyExpected: true)
            {
                Name = "ServiceProgramRunSend",
                Item = SecsItem.A(id).Named("SPID"),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemServiceProgramRunAcknowledgement)ReadNamedCode(reply, 4, "CSAACK");
    }

    /// <summary>Asks what a service program produced - S2F9.</summary>
    /// <param name="id">SPID.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// SPR, in whatever format the machine writes its results. <strong>The caller owns it</strong> and
    /// must dispose it. <see langword="null"/> for a program that has not run or produced nothing: the
    /// row does not tell the two apart.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="id"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">S2F10 carried a list, which an SPR never is.</exception>
    public async ValueTask<SecsItem?> ReadServiceProgramResultsAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        using var reply = await RequestAsync(
            new SecsMessage(2, 9, replyExpected: true)
            {
                Name = "ServiceProgramResultsRequest",
                Item = SecsItem.A(id).Named("SPID"),
            },
            cancellationToken).ConfigureAwait(false);

        if (IsNothing(reply))
        {
            return null;
        }

        // A copy, because the item belongs to the reply and the reply ends here.
        return reply.Item!.IsList ? throw Unlisted(reply, "an SPR") : SecsItem.Decode(reply.Item.ToByteArray());
    }

    /// <summary>Asks which service programs the equipment holds - S2F11.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Every SPID.</returns>
    /// <exception cref="SecsException">S2F12 carried a <c>SPID</c> that is not text.</exception>
    public async ValueTask<IReadOnlyList<string>> ListServiceProgramsAsync(
        CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            new SecsMessage(2, 11, replyExpected: true) { Name = "ServiceProgramDirectoryRequest" },
            cancellationToken).ConfigureAwait(false);

        List<string> ids = [];

        foreach (var entry in reply.Item is { } body ? Identifiers(body) : [])
        {
            // Thrown rather than skipped: a directory one entry short is a machine that holds less
            // than it does. An empty name is a name, and an empty list is not one.
            ids.Add(entry.Format.IsText() ? GemItems.ReadText(entry) : throw Unlisted(reply, "a SPID"));
        }

        return ids;
    }

    // ----------------------------------------------------------------- stream 2, the three singles

    /// <summary>Tells the equipment to start processing - S2F27.</summary>
    /// <param name="programId">PPID.</param>
    /// <param name="location">LOC, or <see langword="null"/> to leave the place to the machine.</param>
    /// <param name="materials">MID, each piece of material, or <see langword="null"/> to name none.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>CMDA.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="programId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// The row predates E40's process jobs, and a machine that has those is better asked with one.
    /// </para>
    /// <para>
    /// <strong>Refused by default</strong> at the other end, because starting processing is the
    /// machine doing something - see <c>GemEquipment.AnswerInitiateProcessing</c>.
    /// </para>
    /// </remarks>
    public async ValueTask<GemRemoteCommandAcknowledgement> InitiateProcessingAsync(
        string programId,
        byte? location = null,
        IReadOnlyList<string>? materials = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(programId);

        using var reply = await RequestAsync(
            new SecsMessage(2, 27, replyExpected: true)
            {
                Name = "InitiateProcessingRequest",
                Item = SecsItem.L(
                    (location is { } place ? SecsItem.B(place) : SecsItem.B()).Named("LOC"),
                    SecsItem.A(programId).Named("PPID"),
                    SecsItem.L([.. (materials ?? []).Select(static id => SecsItem.A(id).Named("MID"))])),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemRemoteCommandAcknowledgement)ReadNamedCode(reply, 3, "CMDA");
    }

    /// <summary>Asks permission to send a message too big for one block - S2F39.</summary>
    /// <param name="dataId">DATAID.</param>
    /// <param name="length">DATALENGTH, in whatever the two ends have agreed it counts.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>GRANT.</returns>
    /// <remarks>
    /// <para>
    /// <strong>S6F5 the other way round.</strong> That one is the machine asking a host; this is a
    /// host asking the machine, and the two rows exist because either end can be the one with no
    /// room. The grant items differ too - this row carries <c>GRANT</c>, with a fourth code for a
    /// duplicate identifier, where S6F6 carries <c>GRANT6</c>, which has no identifier to
    /// duplicate.
    /// </para>
    /// <para>
    /// <strong>Granted by default</strong> at the other end, because a handshake that exists so
    /// the machine can refuse should not refuse by silence.
    /// </para>
    /// </remarks>
    public async ValueTask<GemGrant> InquireMultiBlockAsync(
        ulong dataId,
        uint length,
        CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            new SecsMessage(2, 39, replyExpected: true)
            {
                Name = "MultiBlockInquire",
                Item = SecsItem.L(
                    GemItems.IdItem(dataId).Named("DATAID"),
                    SecsItem.U4(length).Named("DATALENGTH")),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemGrant)ReadNamedCode(reply, 4, "GRANT");
    }

    /// <summary>Chooses which messages the equipment holds while this host is away - S2F43.</summary>
    /// <param name="streams">
    /// The whole selection: a stream that is not in it is not spooled, a stream with no functions is
    /// spooled whole, and <strong>an empty list turns spooling off</strong>.
    /// </param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>RSPACK, and one entry for each stream the equipment found fault with.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="streams"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">S2F44 did not carry an RSPACK and a list.</exception>
    /// <remarks>
    /// <para>
    /// It replaces the selection before it rather than adding to it. The message's name says
    /// <em>reset</em>, and what it resets is the choice.
    /// </para>
    /// <para>
    /// Refused is refused whole: with one stream in error the machine keeps the selection it had.
    /// Stream 1 is always in error, because nothing in it can be spooled.
    /// </para>
    /// </remarks>
    public async ValueTask<GemSpoolSelectionReply> SelectSpoolingAsync(
        IReadOnlyList<GemSpoolSelection> streams,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(streams);

        using var reply = await RequestAsync(
            new SecsMessage(2, 43, replyExpected: true)
            {
                Name = "ResetSpoolingStreamsAndFunctions",
                Item = SecsItem.L([.. streams.Select(static selection => SecsItem.L(
                    SecsItem.U1(selection.Stream).Named("STRID"),
                    SecsItem.L([.. selection.Functions.Select(static function =>
                        SecsItem.U1(function).Named("FCNID"))])))]),
            },
            cancellationToken).ConfigureAwait(false);

        if (reply.Item is not { IsList: true, Count: 2 } body || !body[1].IsList)
        {
            throw new SecsException(
                $"S{reply.S}F{reply.F} did not carry an RSPACK and a list of streams.");
        }

        var acknowledgement = (GemSpoolSelectionAcknowledgement)ReadNamedCode(reply, 2, "RSPACK", 0);
        List<GemSpoolStreamError> errors = [];

        foreach (var entry in body[1].Items)
        {
            // Every entry keeps its place, whatever of it can be read.
            var fields = entry.IsList ? entry.Items : [entry];
            List<byte?> functions = [];

            foreach (var named in fields.Length > 2 ? Identifiers(fields[2]) : [])
            {
                functions.Add(GemItems.TryReadCode(named, out var function) ? function : null);
            }

            errors.Add(new GemSpoolStreamError(
                fields.Length > 0 && GemItems.TryReadCode(fields[0], out var stream) ? stream : null,
                fields.Length > 1 && GemItems.TryReadCode(fields[1], out var strack)
                    && strack is > 0 and < (byte)GemSpoolStreamAcknowledgement.Other
                        ? (GemSpoolStreamAcknowledgement)strack
                        : GemSpoolStreamAcknowledgement.Other,
                functions));
        }

        return new GemSpoolSelectionReply(acknowledgement, errors);
    }

    /// <summary>Asks for the spooled data, or tells the equipment to throw it away - S6F23.</summary>
    /// <param name="request">RSDC.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>RSDA.</returns>
    /// <remarks>
    /// <para>
    /// Accepted means the equipment agreed, not that the messages have arrived. A transmit is
    /// acknowledged now and sent afterwards - inside the handler it would hold the link, and this
    /// very transaction, well past T3 - so the reports arrive as ordinary primaries after this
    /// returns.
    /// </para>
    /// <para>
    /// <see cref="GemSpooledDataAcknowledgement.NothingSpooled"/> and
    /// <see cref="GemSpooledDataAcknowledgement.Busy"/> are apart because only the second is worth
    /// asking again. Equipment that does not spool at all answers S9F5 instead, which arrives as <see cref="ErrorReported"/> and throws
    /// here: "I do not do that" and "no, not now" are different answers, and a host deciding
    /// whether to wait needs them apart.
    /// </para>
    /// </remarks>
    public async ValueTask<GemSpooledDataAcknowledgement> RequestSpooledDataAsync(
        GemSpooledDataRequest request,
        CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            new SecsMessage(6, 23, replyExpected: true)
            {
                Name = "RequestSpooledData",
                Item = SecsItem.U1((byte)request).Named("RSDC"),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemSpooledDataAcknowledgement)ReadNamedCode(reply, 3, "RSDA");
    }

    // ----------------------------------------------------------------- what the machine holds

    /// <summary>Asks which reports are defined - S2F51.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Every RPTID the machine holds a definition for.</returns>
    /// <exception cref="SecsException">
    /// S2F52 was not a listing, or an entry in it was no identifier this end could read. Left out, it
    /// would say the report is not there.
    /// </exception>
    /// <remarks>
    /// The first of seven questions that read back what was sent with S2F23, S2F33, S2F35, S2F37 and
    /// S2F43. A host that has restarted, or taken over from another, has no record of those, and
    /// sending them again to find out is what changes them.
    /// </remarks>
    public ValueTask<IReadOnlyList<ulong>> ReadReportIdsAsync(CancellationToken cancellationToken = default)
        => ReadIdentifiersAsync(51, "ReportIdentifierListRequest", "an RPTID", cancellationToken);

    /// <summary>Asks what reports carry - S2F53.</summary>
    /// <param name="reportIds">Which reports, or empty for every one that is defined.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>One definition per entry, in the order the machine gave them.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="reportIds"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">
    /// S2F54 was not a listing, or an entry carried an RPTID or a VID this end could not read. Without
    /// one of its variables, every value after it would be read as the one before.
    /// </exception>
    public async ValueTask<IReadOnlyList<GemReportDefinition>> ReadReportDefinitionsAsync(
        IReadOnlyList<ulong> reportIds,
        CancellationToken cancellationToken = default)
    {
        using var reply = await AskAboutAsync(53, "ReportDefinitionListRequest", reportIds, cancellationToken).ConfigureAwait(false);

        List<GemReportDefinition> definitions = [];

        foreach (var entry in Listing(reply))
        {
            if (IsNoSuch(entry, reportIds.Count > 0))
            {
                continue;
            }

            if (entry is not { IsList: true, Count: 2 } || !GemItems.TryReadId(entry[0], out var id))
            {
                throw Unlisted(reply, "an RPTID and its VIDs");
            }

            definitions.Add(new GemReportDefinition(id, ReadIdentifiers(reply, entry[1], "a VID")));
        }

        return definitions;
    }

    /// <summary>Asks which reports are linked to events - S2F55.</summary>
    /// <param name="ceids">Which events, or empty for every one the machine has.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>One entry per event, in the order the machine gave them.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="ceids"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">
    /// S2F56 was not a listing, or an entry carried a CEID or an RPTID this end could not read.
    /// </exception>
    /// <remarks>
    /// What S2F35 set, and not what <see cref="ReadCollectionEventNamelistAsync"/> gives: S1F24 has
    /// the variables the machine says an event is about, and no host changes those.
    /// </remarks>
    public async ValueTask<IReadOnlyList<GemEventLinks>> ReadEventLinksAsync(
        IReadOnlyList<ulong> ceids,
        CancellationToken cancellationToken = default)
    {
        using var reply = await AskAboutAsync(55, "EventReportLinkRequest", ceids, cancellationToken).ConfigureAwait(false);

        List<GemEventLinks> links = [];

        foreach (var entry in Listing(reply))
        {
            if (IsNoSuch(entry, ceids.Count > 0))
            {
                continue;
            }

            if (entry is not { IsList: true, Count: 3 }
                || !GemItems.TryReadId(entry[0], out var id)
                || !GemItems.TryReadText(entry[1], out var called))
            {
                throw Unlisted(reply, "a CEID, its name and its RPTIDs");
            }

            links.Add(new GemEventLinks(id, called, ReadIdentifiers(reply, entry[2], "an RPTID")));
        }

        return links;
    }

    /// <summary>Asks which events report - S2F57.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Every CEID that is enabled. One that is not in it is disabled, or not there.</returns>
    /// <exception cref="SecsException">
    /// S2F58 was not a listing, or an entry in it was no identifier this end could read. Left out, it
    /// would say the event is off.
    /// </exception>
    public ValueTask<IReadOnlyList<ulong>> ReadEnabledEventsAsync(CancellationToken cancellationToken = default)
        => ReadIdentifiersAsync(57, "EnabledEventListRequest", "a CEID", cancellationToken);

    /// <summary>Asks what is held while the host is away - S2F59.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>One entry per stream with something selected, in the order the machine gave them.</returns>
    /// <exception cref="SecsException">
    /// S2F60 was not a listing, or an entry carried a STRID or an FCNID this end could not read.
    /// </exception>
    /// <remarks>
    /// The same entries <see cref="SelectSpoolingAsync"/> takes, so what came back can be sent again.
    /// This library's equipment names every function also where the whole stream was selected; from
    /// another machine a stream with none is <see cref="GemSpoolSelection.IsWholeStream"/>.
    /// </remarks>
    public async ValueTask<IReadOnlyList<GemSpoolSelection>> ReadSpoolingAsync(CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            new SecsMessage(2, 59, replyExpected: true) { Name = "SelectedSpoolingRequest" },
            cancellationToken).ConfigureAwait(false);

        List<GemSpoolSelection> selected = [];

        foreach (var entry in Listing(reply))
        {
            if (entry is not { IsList: true, Count: 2 } || !GemItems.TryReadCode(entry[0], out var stream))
            {
                throw Unlisted(reply, "a STRID and its FCNIDs");
            }

            List<byte> functions = [];

            foreach (var named in Identifiers(entry[1]))
            {
                // Skipped, the last one would turn a function into the whole stream.
                if (!GemItems.TryReadCode(named, out var function))
                {
                    throw Unlisted(reply, "an FCNID");
                }

                functions.Add(function);
            }

            selected.Add(new GemSpoolSelection(stream, functions));
        }

        return selected;
    }

    /// <summary>Asks which traces are running - S2F61.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Every TRID. A trace that took its last sample is not running.</returns>
    /// <exception cref="SecsException">S2F62 was not a listing, or an entry in it was no identifier this end could read.</exception>
    public ValueTask<IReadOnlyList<ulong>> ReadTraceIdsAsync(CancellationToken cancellationToken = default)
        => ReadIdentifiersAsync(61, "TraceIdentifierListRequest", "a TRID", cancellationToken);

    /// <summary>Asks what running traces were asked for - S2F63.</summary>
    /// <param name="traceIds">Which traces, or empty for every one that is running.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// One request per entry, as S2F23 would have made it. One with a
    /// <see cref="GemTraceRequest.TotalSamples"/> of nought is a trace that is not running.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="traceIds"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">
    /// S2F64 was not a listing, or an entry carried something this end could not read.
    /// </exception>
    /// <remarks>
    /// <strong>What a restarted host needs before it can read trace data.</strong> S6F1 is one list of
    /// values and does not say how many variables a sample has. This host learns the number here, for a
    /// trace it did not start itself or one that was given other variables since, and divides the
    /// groups that arrive afterwards; see <see cref="GemTraceDataEventArgs.Samples"/>.
    /// </remarks>
    public async ValueTask<IReadOnlyList<GemTraceRequest>> ReadTracesAsync(
        IReadOnlyList<uint> traceIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(traceIds);

        var before = new Dictionary<uint, int>(_traceVariables);

        using var reply = await AskAboutAsync(
            63,
            "TraceDefinitionListRequest",
            [.. traceIds.Select(static id => (ulong)id)],
            cancellationToken).ConfigureAwait(false);

        List<GemTraceRequest> traces = [];

        foreach (var entry in Listing(reply))
        {
            if (IsNoSuch(entry, traceIds.Count > 0))
            {
                continue;
            }

            if (entry is not { IsList: true, Count: 5 }
                || !GemItems.TryReadU4(entry[0], out var id)
                || !GemItems.TryReadU4(entry[2], out var total)
                || !GemItems.TryReadU4(entry[3], out var group)
                || total > int.MaxValue
                || group > int.MaxValue)
            {
                throw Unlisted(reply, "a TRID, DSPER, TOTSMP, REPGSZ and SVIDs");
            }

            var period = TimeSpan.Zero;

            // One that is not running has no period, whatever stands there.
            if (total > 0 && !(entry[1].Format.IsText() && GemItems.TryReadPeriod(entry[1].GetString(), out period)))
            {
                throw Unlisted(reply, "a DSPER");
            }

            List<uint> variables = [];

            foreach (var named in Identifiers(entry[4]))
            {
                if (!GemItems.TryReadU4(named, out var variable))
                {
                    throw Unlisted(reply, "an SVID that fits a U4");
                }

                variables.Add(variable);
            }

            traces.Add(new GemTraceRequest(id, period, (int)total, (int)group, variables));
        }

        // Only once the whole answer was readable, and only where nothing changed while it was on its
        // way. Nought is a StartTraceAsync still waiting, whose answer will say which number is right.
        foreach (var trace in traces.Where(static trace => trace.TotalSamples > 0 && trace.VariableIds.Count > 0))
        {
            if (!before.TryGetValue(trace.Id, out var known))
            {
                _traceVariables.TryAdd(trace.Id, trace.VariableIds.Count);
            }
            else if (known > 0)
            {
                _traceVariables.TryUpdate(trace.Id, trace.VariableIds.Count, known);
            }
        }

        return traces;
    }

    private async ValueTask<IReadOnlyList<ulong>> ReadIdentifiersAsync(
        byte function,
        string name,
        string expected,
        CancellationToken cancellationToken)
    {
        using var reply = await RequestAsync(
            new SecsMessage(2, function, replyExpected: true) { Name = name },
            cancellationToken).ConfigureAwait(false);

        List<ulong> ids = [];

        foreach (var entry in Listing(reply))
        {
            ids.Add(GemItems.TryReadId(entry, out var id) ? id : throw Unlisted(reply, expected));
        }

        return ids;
    }

    private ValueTask<SecsMessage> AskAboutAsync(
        byte function,
        string name,
        IReadOnlyList<ulong> ids,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ids);

        return RequestAsync(
            new SecsMessage(2, function, replyExpected: true) { Name = name, Item = GemItems.IdList(ids) },
            cancellationToken);
    }

    private static List<ulong> ReadIdentifiers(SecsMessage reply, SecsItem list, string expected)
    {
        List<ulong> ids = [];

        foreach (var entry in Identifiers(list))
        {
            ids.Add(GemItems.TryReadId(entry, out var id) ? id : throw Unlisted(reply, expected));
        }

        return ids;
    }

    // ----------------------------------------------------------------- stream 10

    /// <summary>Shows one block of text on an operator's terminal - S10F3.</summary>
    /// <param name="text">TEXT.</param>
    /// <param name="terminalId">TID. Zero is the usual value for equipment with one terminal.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>ACKC10.</returns>
    /// <remarks>
    /// Accepted means the equipment took it for display, not that anybody has read it.
    /// <see cref="GemTerminalAcknowledgement.WillNotDisplay"/> is a decision the machine made and
    /// <see cref="GemTerminalAcknowledgement.TerminalNotAvailable"/> is a fault - only the second
    /// is worth retrying.
    /// </remarks>
    public async ValueTask<GemTerminalAcknowledgement> DisplayTerminalMessageAsync(
        string text,
        byte terminalId = 0,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);

        using var reply = await RequestAsync(
            new SecsMessage(10, 3, replyExpected: true)
            {
                Name = "TerminalDisplaySingle",
                Item = SecsItem.L(
                    SecsItem.B(terminalId).Named("TID"),
                    SecsItem.A(text).Named("TEXT")),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemTerminalAcknowledgement)ReadNamedCode(reply, 3, "ACKC10");
    }

    /// <summary>Shows several blocks of text on an operator's terminal - S10F5.</summary>
    /// <param name="lines">The blocks, in order.</param>
    /// <param name="terminalId">TID.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>ACKC10.</returns>
    /// <remarks>
    /// A one-entry list still sends S10F5. Which function carries one block is the caller's
    /// choice, and this stack's equipment reads either - but a host talking to somebody else's
    /// machine should send the single-block form for a single block.
    /// </remarks>
    public async ValueTask<GemTerminalAcknowledgement> DisplayTerminalMessageAsync(
        IReadOnlyList<string> lines,
        byte terminalId = 0,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(lines);

        var blocks = new SecsItem[lines.Count];

        for (var i = 0; i < lines.Count; i++)
        {
            blocks[i] = SecsItem.A(lines[i]).Named("TEXT");
        }

        using var reply = await RequestAsync(
            new SecsMessage(10, 5, replyExpected: true)
            {
                Name = "MultiBlockTerminalDisplay",
                Item = SecsItem.L(SecsItem.B(terminalId).Named("TID"), SecsItem.L(blocks)),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemTerminalAcknowledgement)ReadNamedCode(reply, 3, "ACKC10");
    }

    /// <summary>Shows text on every terminal the equipment has - S10F9.</summary>
    /// <param name="text">TEXT.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>ACKC10.</returns>
    /// <remarks>
    /// There is no TID in a broadcast: it is for all of them, which is why this takes no terminal
    /// and why equipment with one terminal cannot tell a broadcast from a display without looking
    /// at <see cref="GemTerminalMessage.IsBroadcast"/>.
    /// </remarks>
    public async ValueTask<GemTerminalAcknowledgement> BroadcastAsync(
        string text,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);

        using var reply = await RequestAsync(
            new SecsMessage(10, 9, replyExpected: true)
            {
                Name = "BroadcastMessage",
                Item = SecsItem.A(text).Named("TEXT"),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemTerminalAcknowledgement)ReadNamedCode(reply, 3, "ACKC10");
    }

    // ----------------------------------------------------------------- stream 7

    /// <summary>Asks whether the equipment will accept a process program - S7F1.</summary>
    /// <param name="id">PPID.</param>
    /// <param name="length">How many bytes the body will be.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>PPGNT.</returns>
    /// <remarks>
    /// Worth asking first when a recipe is large: the point of S7F1 existing is that the equipment
    /// gets to refuse before the bytes are on the wire rather than after.
    /// </remarks>
    public async ValueTask<GemProcessProgramGrant> InquireProcessProgramAsync(
        string id,
        int length,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentOutOfRangeException.ThrowIfNegative(length);

        using var reply = await RequestAsync(
            new SecsMessage(7, 1, replyExpected: true)
            {
                Name = "ProcessProgramLoadInquire",
                Item = SecsItem.L(SecsItem.A(id).Named("PPID"), SecsItem.U4((uint)length).Named("LENGTH")),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemProcessProgramGrant)ReadNamedCode(reply, 6, "PPGNT");
    }

    /// <summary>Asks for status in one of the machine's predefined forms - S1F5, answered by S1F6.</summary>
    /// <param name="formCode">SFCD - which form.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The reply, which <strong>the caller disposes</strong>. A zero-length body means no such form.</returns>
    /// <remarks>
    /// <para>
    /// Returns the message for the reason <see cref="ReadStatusAsync"/> does: the body is whatever
    /// this machine calls a value, and a typed wrapper over that would be a guess with an API
    /// attached. The values are a view into the reply and die with it.
    /// </para>
    /// <para>
    /// <strong>Which form a code selects is the machine's to document.</strong> <c>SFCD</c> has no
    /// table in the reference, so nothing here can tell you what form 1 is - and a host that does
    /// not know sends <see cref="ReadFixedFormAsync"/> instead, which answers with the names.
    /// </para>
    /// </remarks>
    public ValueTask<SecsMessage> ReadFormattedStatusAsync(
        byte formCode,
        CancellationToken cancellationToken = default)
        => RequestAsync(
            new SecsMessage(1, 5, replyExpected: true)
            {
                Name = "FormattedStatusRequest",
                Item = SecsItem.B(formCode).Named("SFCD"),
            },
            cancellationToken);

    /// <summary>Asks for the material transfer status - S1F9, answered by S1F10.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What the machine calls the state of its input port and of its output port.</returns>
    /// <exception cref="SecsException">
    /// The connection is not selected, or S1F10 carried something that is not two statuses.
    /// </exception>
    /// <remarks>
    /// <para>
    /// <strong>The one primary in stream 1 with no body at all</strong> besides S1F1, and the last
    /// row of this stream to be served. Both of its fields come back as they arrived, because
    /// <c>TSIP</c> and <c>TSOP</c> are defined and untabled - see
    /// <see cref="GemMaterialTransferStatus"/> for why that is a reason to carry them rather than
    /// to leave the row out, and for the row this repository already serves on worse evidence.
    /// </para>
    /// <para>
    /// A machine with nothing to report answers with both strings empty, which
    /// <see cref="GemMaterialTransferStatus.IsEmpty"/> reports. There is no acknowledgement code in
    /// the row, so that is the only "no" available and it cannot be told apart from a machine whose
    /// ports are genuinely unnamed.
    /// </para>
    /// </remarks>
    public async ValueTask<GemMaterialTransferStatus> RequestMaterialTransferStatusAsync(
        CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            new SecsMessage(1, 9, replyExpected: true) { Name = "MaterialTransferStatusRequest" },
            cancellationToken).ConfigureAwait(false);

        // Two items in the row's order, and a bare pair is the only reading that leaves the
        // message answerable: there is no port identifier anywhere in it, so a machine that sent a
        // list of statuses per side would be handing a host values it could not attribute to a
        // port. A list of one around either item is descended into, which is the tolerance every
        // reader here has.
        // A status that is there and is not text throws, because empty is what a machine with
        // nothing to report sends.
        if (IsNothing(reply))
        {
            return new GemMaterialTransferStatus(string.Empty, string.Empty);
        }

        return reply.Item is { IsList: true, Count: >= 2 } body
            ? new GemMaterialTransferStatus(Only(body[0]), Only(body[1]))
            : throw Unlisted(reply, "a TSIP and a TSOP");

        string Only(SecsItem item)
        {
            var word = item is { IsList: true, Count: 1 } ? item[0] : item;

            return word.Count == 0 || word.Format.IsText()
                ? GemItems.ReadText(word)
                : throw Unlisted(reply, "a TSIP and a TSOP");
        }
    }

    /// <summary>Asks for a form with the variables named - S1F7, answered by S1F8.</summary>
    /// <param name="formCode">SFCD - which form.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The reply, which <strong>the caller disposes</strong>. A zero-length body means no such form.</returns>
    /// <remarks>
    /// S1F5's twin with one item more: S1F8 carries an <c>SVNAME</c> beside every <c>SV</c>, so a
    /// host meeting a machine for the first time can learn what a form contains without a
    /// namelist. Equipment written to this library nests them per entry -
    /// <c>L{ L,2{ SVNAME, SV } }</c> - which is how S1F12 and S2F30 carry a name beside a value,
    /// and the reference gives the row an item list rather than a shape.
    /// </remarks>
    public ValueTask<SecsMessage> ReadFixedFormAsync(
        byte formCode,
        CancellationToken cancellationToken = default)
        => RequestAsync(
            new SecsMessage(1, 7, replyExpected: true)
            {
                Name = "FixedFormRequest",
                Item = SecsItem.B(formCode).Named("SFCD"),
            },
            cancellationToken);

    /// <summary>Asks the machine to recover from an exception - S5F13, answered by S5F14.</summary>
    /// <param name="exceptionId">EXID - which exception.</param>
    /// <param name="action">EXRECVRA - one of the ways out the post offered.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the machine accepted, and its reason when it did not.</returns>
    /// <exception cref="ArgumentNullException">A text argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">
    /// The reply carried no <c>ACKA</c>, or answered for another exception.
    /// </exception>
    /// <remarks>
    /// <strong>Accepted is not recovered.</strong> The machine says when it is over with S5F15,
    /// which arrives on <see cref="ExceptionReceived"/> as
    /// <see cref="GemExceptionStage.RecoveryComplete"/>. Until then
    /// <see cref="AbortExceptionRecoveryAsync"/> can ask it to stop.
    /// </remarks>
    public async ValueTask<GemExceptionRecoveryResult> RecoverExceptionAsync(
        string exceptionId,
        string action,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(exceptionId);
        ArgumentNullException.ThrowIfNull(action);

        using var reply = await RequestAsync(
            new SecsMessage(5, 13, replyExpected: true)
            {
                Name = "ExceptionRecoverRequest",
                Item = SecsItem.L(
                    SecsItem.A(exceptionId).Named("EXID"),
                    SecsItem.A(action).Named("EXRECVRA")),
            },
            cancellationToken).ConfigureAwait(false);

        return ReadRecoveryAnswer(reply, exceptionId);
    }

    /// <summary>Asks the machine to stop recovering from an exception - S5F17, answered by S5F18.</summary>
    /// <param name="exceptionId">EXID - which exception.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the machine accepted, and its reason when it did not.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="exceptionId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">
    /// The reply carried no <c>ACKA</c>, or answered for another exception.
    /// </exception>
    public async ValueTask<GemExceptionRecoveryResult> AbortExceptionRecoveryAsync(
        string exceptionId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(exceptionId);

        using var reply = await RequestAsync(
            new SecsMessage(5, 17, replyExpected: true)
            {
                Name = "ExceptionRecoveryAbortRequest",
                Item = SecsItem.A(exceptionId).Named("EXID"),
            },
            cancellationToken).ConfigureAwait(false);

        return ReadRecoveryAnswer(reply, exceptionId);
    }

    private static GemExceptionRecoveryResult ReadRecoveryAnswer(SecsMessage reply, string exceptionId)
    {
        if (reply.Item is not { IsList: true, Count: 2 } body
            || GemExceptionRecoveryResult.Read(body[1]) is not { } answer)
        {
            throw new SecsException($"S{reply.S}F{reply.F} did not carry an EXID and an ACKA.");
        }

        // An acceptance for something else would tell this caller its own exception is in hand.
        return GemItems.IsNamed(body[0], exceptionId)
            ? answer
            : throw new SecsException(
                $"S{reply.S}F{reply.F} answered for exception '{GemItems.ReadText(body[0])}' and not for '{exceptionId}'.");
    }

    /// <summary>Asks whether a body is the one the machine holds - S7F9, answered by S7F10.</summary>
    /// <param name="id">PPID.</param>
    /// <param name="body">PPBODY, the bytes to compare against.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>ACKC7.</returns>
    /// <remarks>
    /// <para>
    /// <strong><c>Accepted</c> is the only answer that means "yes".</strong> <c>ACKC7</c> has no
    /// code for "those bytes are not these bytes", so a machine written to this library answers
    /// <c>NotFound</c> for an identifier it has not got, <c>LengthError</c> for a body of the wrong
    /// length, and <c>PermissionNotGranted</c> for one of the right length and the wrong contents -
    /// the table's nearest word for "I will not confirm that". Another machine may choose
    /// differently, so treat anything but <c>Accepted</c> as "not verified" rather than reading the
    /// reason out of the code.
    /// </para>
    /// <para>
    /// Worth sending after <see cref="SendProcessProgramAsync"/> on a link that has been
    /// misbehaving, which is the only use the message really has: it is the one transaction in
    /// stream 7 that reads the store without moving a body back.
    /// </para>
    /// </remarks>
    public async ValueTask<GemProcessProgramAcknowledgement> VerifyProcessProgramAsync(
        string id,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        using var reply = await RequestAsync(
            new SecsMessage(7, 9, replyExpected: true)
            {
                Name = "ProcessProgramVerifySend",
                Item = SecsItem.L(
                    SecsItem.A(id).Named("PPID"),
                    SecsItem.B(body.ToArray()).Named("PPBODY")),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemProcessProgramAcknowledgement)ReadNamedCode(reply, 7, "ACKC7");
    }

    /// <summary>Asks whether the equipment will accept a process program matrix - S7F13.</summary>
    /// <param name="id">PPID.</param>
    /// <param name="length">How many bytes the body will be.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>PPGNT.</returns>
    /// <remarks>
    /// <strong>S7F1's question asked of a different store.</strong> The matrix is stream 7's third
    /// capability and the equipment declares it separately, so a machine that answers S7F1 may
    /// answer S9F5 to this one and mean it.
    /// </remarks>
    public async ValueTask<GemProcessProgramGrant> InquireProcessProgramMatrixAsync(
        string id,
        int length,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentOutOfRangeException.ThrowIfNegative(length);

        using var reply = await RequestAsync(
            new SecsMessage(7, 13, replyExpected: true)
            {
                Name = "ProcessProgramMatrixLoadInquire",
                Item = SecsItem.L(SecsItem.A(id).Named("PPID"), SecsItem.U4((uint)length).Named("LENGTH")),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemProcessProgramGrant)ReadNamedCode(reply, 6, "PPGNT");
    }

    /// <summary>Sends a process program matrix - S7F11.</summary>
    /// <param name="id">PPID.</param>
    /// <param name="body">PPBODY - the matrix, as bytes. Copied onto the message.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>ACKC7.</returns>
    /// <remarks>
    /// <strong>There is no matrix request anywhere in the reference</strong>, so what goes up this
    /// way comes back only through
    /// <see cref="VerifyProcessProgramMatrixAsync"/> - which is a comparison rather than a copy,
    /// and is the whole of the read-back E5 offers for a matrix.
    /// </remarks>
    public async ValueTask<GemProcessProgramAcknowledgement> SendProcessProgramMatrixAsync(
        string id,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        using var reply = await RequestAsync(
            new SecsMessage(7, 11, replyExpected: true)
            {
                Name = "ProcessProgramMatrixSend",
                Item = SecsItem.L(
                    SecsItem.A(id).Named("PPID"),
                    SecsItem.B(body.ToArray()).Named("PPBODY")),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemProcessProgramAcknowledgement)ReadNamedCode(reply, 7, "ACKC7");
    }

    /// <summary>Asks whether the equipment holds this matrix - S7F15.</summary>
    /// <param name="id">PPID.</param>
    /// <param name="body">PPBODY - the matrix the host believes the machine holds. Copied onto the message.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>ACKC7. Only <c>Accepted</c> means yes.</returns>
    /// <remarks>
    /// <para>
    /// <strong>The matrix family's read-back, and the row that got the family served.</strong> The
    /// refusal said a matrix can be written and never read, having searched the family for a name
    /// containing Request or Directory. This is the read: the host holds the bytes already, so what
    /// it needs answered is whether the machine holds the same ones.
    /// </para>
    /// <para>
    /// <c>ACKC7</c> has no code for "those bytes are not these bytes", so a mismatch of equal
    /// length comes back as <c>PermissionNotGranted</c> - the table's nearest word for "I will not
    /// confirm that", the same reading <see cref="VerifyProcessProgramAsync"/> documents. Treat
    /// anything but <c>Accepted</c> as "not verified" rather than reading a reason out of the code.
    /// </para>
    /// </remarks>
    public async ValueTask<GemProcessProgramAcknowledgement> VerifyProcessProgramMatrixAsync(
        string id,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        using var reply = await RequestAsync(
            new SecsMessage(7, 15, replyExpected: true)
            {
                Name = "ProcessProgramMatrixVerifySend",
                Item = SecsItem.L(
                    SecsItem.A(id).Named("PPID"),
                    SecsItem.B(body.ToArray()).Named("PPBODY")),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemProcessProgramAcknowledgement)ReadNamedCode(reply, 7, "ACKC7");
    }

    /// <summary>Asks whether a program is on the machine at all - S7F31, answered by S7F32.</summary>
    /// <param name="id">PPID.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>PPGNT.</returns>
    /// <remarks>
    /// <para>
    /// <strong>Two of <c>PPGNT</c>'s codes answer this and the rest answer S7F1.</strong> The item
    /// exists for a load grant, so <c>AlreadyHave</c> is yes and <c>InvalidId</c> is no, while
    /// <c>Ok</c> means "go ahead and send" - which is a reply to a question nobody asked here.
    /// Compare on <c>AlreadyHave</c>, not on "anything but a refusal".
    /// </para>
    /// <para>
    /// Cheaper than <see cref="ReadProcessProgramDirectoryAsync"/> for one identifier, and the
    /// difference is not academic: a machine holding several hundred recipes answers this with one
    /// byte.
    /// </para>
    /// </remarks>
    public async ValueTask<GemProcessProgramGrant> IsProcessProgramAvailableAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        using var reply = await RequestAsync(
            new SecsMessage(7, 31, replyExpected: true)
            {
                Name = "ProcessProgramAvailableRequest",
                Item = SecsItem.A(id).Named("PPID"),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemProcessProgramGrant)ReadNamedCode(reply, 6, "PPGNT");
    }

    /// <summary>Asks permission to send a formatted program - S7F33, answered by S7F34.</summary>
    /// <param name="id">PPID.</param>
    /// <param name="length">LENGTH.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>PPGNT.</returns>
    /// <remarks>
    /// S7F1's twin for the formatted half of the stream. Equipment written to this library cannot
    /// answer <c>NoSpace</c> here, because its formatted store exposes no capacity - so a
    /// <c>PPGNT</c> of <c>Ok</c> is not a promise that S7F23 will be accepted, and the
    /// acknowledgement to that message remains the one that decides.
    /// </remarks>
    public async ValueTask<GemProcessProgramGrant> InquireFormattedProcessProgramAsync(
        string id,
        int length,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentOutOfRangeException.ThrowIfNegative(length);

        using var reply = await RequestAsync(
            new SecsMessage(7, 33, replyExpected: true)
            {
                Name = "FormattedProcessProgramLoadInquire",
                Item = SecsItem.L(SecsItem.A(id).Named("PPID"), SecsItem.U4((uint)length).Named("LENGTH")),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemProcessProgramGrant)ReadNamedCode(reply, 6, "PPGNT");
    }

    /// <summary>Asks whether a formatted program is the one the machine holds - S7F27, answered by S7F28.</summary>
    /// <param name="program">The program to compare against.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>ACKC7.</returns>
    /// <remarks>
    /// S7F9's twin, with the same shortage in <c>ACKC7</c> - and one difference worth knowing: the
    /// comparison is over structure, so equipment written to this library compares the model name
    /// and the software revision as well as the commands. A program whose commands match but which
    /// was written for another machine is not the same program.
    /// </remarks>
    public async ValueTask<GemProcessProgramAcknowledgement> VerifyFormattedProcessProgramAsync(
        GemFormattedProcessProgram program,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(program);

        using var reply = await RequestAsync(
            new SecsMessage(7, 27, replyExpected: true)
            {
                Name = "FormattedProcessProgramVerifySend",
                Item = GemFormattedProcessProgramCodec.Write(program),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemProcessProgramAcknowledgement)ReadNamedCode(reply, 7, "ACKC7");
    }

    /// <summary>Sends a remote command about one process program - S7F37, or S7F41 with parameters.</summary>
    /// <param name="programId">PPID - which program the command is about.</param>
    /// <param name="command">RCMD.</param>
    /// <param name="parameters">The CPNAME and CPVAL pairs. Empty sends S7F37, which carries none.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>CMDA.</returns>
    /// <remarks>
    /// <para>
    /// <strong>S2F21 and S2F41 with a program named.</strong> The same command table on the other
    /// end, the same control-state rule, and the same three <c>CMDA</c> codes - so "will complete
    /// later" arrives as <c>CannotPerformNow</c> here as it does for S2F22.
    /// </para>
    /// <para>
    /// Which function goes out is decided by <paramref name="parameters"/>, because the reference
    /// gives S7F37 two items and S7F41 three: an empty list is the message that carries no list
    /// rather than the message carrying an empty one. A machine that has the program but not the
    /// command answers <c>DoesNotExist</c>; one that has the command but not the program answers
    /// <c>CannotPerformNow</c>, since <c>CMDA</c> has no code for a missing program.
    /// </para>
    /// </remarks>
    public async ValueTask<GemRemoteCommandAcknowledgement> SendProgramCommandAsync(
        string programId,
        string command,
        IReadOnlyList<(string Name, string Value)> parameters,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(programId);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(parameters);

        var withParameters = parameters.Count > 0;
        var items = new List<SecsItem>(parameters.Count);

        foreach (var (name, value) in parameters)
        {
            items.Add(SecsItem.L(
                SecsItem.A(name).Named("CPNAME"),
                SecsItem.A(value).Named("CPVAL")));
        }

        var body = withParameters
            ? SecsItem.L(
                SecsItem.A(programId).Named("PPID"),
                SecsItem.A(command).Named("RCMD"),
                SecsItem.L(items))
            : SecsItem.L(
                SecsItem.A(programId).Named("PPID"),
                SecsItem.A(command).Named("RCMD"));

        using var reply = await RequestAsync(
            new SecsMessage(7, withParameters ? (byte)41 : (byte)37, replyExpected: true)
            {
                Name = withParameters
                    ? "ProcessProgramRelatedRemoteCommandWithParametersSend"
                    : "ProcessProgramRelatedRemoteCommandSend",
                Item = body,
            },
            cancellationToken).ConfigureAwait(false);

        return (GemRemoteCommandAcknowledgement)ReadNamedCode(reply, 3, "CMDA");
    }

    /// <summary>Asks the equipment to cancel a program command sent earlier - S7F43.</summary>
    /// <param name="programId">PPID, as the command named it.</param>
    /// <param name="command">RCMD, as the command named it.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>CMDA.</returns>
    /// <exception cref="ArgumentNullException">Either argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// <strong>The command is named by the same two items that started it</strong>, because that is
    /// all S7F43 carries - there is no command identifier anywhere in stream 7. So a host that sent
    /// one command for a program can cancel it, and a host that sent the same command twice has
    /// said nothing the reference can tell apart.
    /// </para>
    /// <para>
    /// <strong><see cref="GemRemoteCommandAcknowledgement.CannotPerformNow"/> is the refusal to
    /// expect</strong> from a machine that does not track commands in flight - which is the
    /// default at the other end. It means "I will not stop it", where <c>DoesNotExist</c> would
    /// mean the program or the command is unknown.
    /// </para>
    /// </remarks>
    public async ValueTask<GemRemoteCommandAcknowledgement> CancelProgramCommandAsync(
        string programId,
        string command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(programId);
        ArgumentNullException.ThrowIfNull(command);

        using var reply = await RequestAsync(
            new SecsMessage(7, 43, replyExpected: true)
            {
                Name = "ProcessProgramRelatedRemoteCommandCancelSend",
                Item = SecsItem.L(
                    SecsItem.A(programId).Named("PPID"),
                    SecsItem.A(command).Named("RCMD")),
            },
            cancellationToken).ConfigureAwait(false);

        // CMDA's fourth reader in this package, which is a line in GemReservedAcknowledgementTests
        // rather than a comment: a boundary that is right in the enum and unused at one site passes
        // every comparison and fails a fab.
        return (GemRemoteCommandAcknowledgement)ReadNamedCode(reply, 3, "CMDA");
    }

    /// <summary>Sends a process program - S7F3.</summary>
    /// <param name="id">PPID.</param>
    /// <param name="body">PPBODY.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>ACKC7.</returns>
    public async ValueTask<GemProcessProgramAcknowledgement> SendProcessProgramAsync(
        string id,
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        using var reply = await RequestAsync(
            new SecsMessage(7, 3, replyExpected: true)
            {
                Name = "ProcessProgramSend",
                Item = SecsItem.L(
                    SecsItem.A(id).Named("PPID"),
                    SecsItem.B(body.ToArray()).Named("PPBODY")),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemProcessProgramAcknowledgement)ReadNamedCode(reply, 7, "ACKC7");
    }

    /// <summary>Asks for a process program back - S7F5.</summary>
    /// <param name="id">PPID.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>PPBODY, or <see langword="null"/> when the equipment has no such program.</returns>
    /// <exception cref="SecsException">
    /// S7F6 carried something that is not a program of bytes, or one under another <c>PPID</c>. The
    /// machine has the program, and a host told otherwise would send its own over it.
    /// </exception>
    /// <remarks>
    /// S7F6 has no acknowledgement code to carry a refusal, so a zero-length body is the refusal -
    /// which is why this is nullable rather than empty.
    /// </remarks>
    public async ValueTask<ReadOnlyMemory<byte>?> RequestProcessProgramAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        using var reply = await RequestAsync(
            new SecsMessage(7, 5, replyExpected: true)
            {
                Name = "ProcessProgramRequest",
                Item = SecsItem.A(id).Named("PPID"),
            },
            cancellationToken).ConfigureAwait(false);

        if (IsNothing(reply))
        {
            return null;
        }

        if (reply.Item is not { IsList: true, Count: 2 } body
            || (body[1].Format != SecsFormat.Binary && body[1].Count > 0))
        {
            throw Unlisted(reply, "a PPID and a PPBODY of bytes");
        }

        // The bytes come back alone, so nothing but this can tell the caller whose recipe they are.
        if (!GemItems.IsNamed(body[0], id))
        {
            throw new SecsException($"S7F6 carried a process program other than the '{id}' it was asked for.");
        }

        if (body[1].Format != SecsFormat.Binary)
        {
            // Zero-length and in no format this row uses, which is E5's own way of saying no data.
            return null;
        }

        // Copied, because the reply is disposed on the way out of this method.
        return body[1].GetSpan<byte>().ToArray();
    }

    /// <summary>Deletes process programs - S7F17.</summary>
    /// <param name="ids">The identifiers. An empty list means every program.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>ACKC7.</returns>
    public async ValueTask<GemProcessProgramAcknowledgement> DeleteProcessProgramsAsync(
        IReadOnlyList<string> ids,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);

        var entries = new SecsItem[ids.Count];

        for (var i = 0; i < ids.Count; i++)
        {
            entries[i] = SecsItem.A(ids[i]).Named("PPID");
        }

        using var reply = await RequestAsync(
            new SecsMessage(7, 17, replyExpected: true)
            {
                Name = "DeleteProcessProgramSend",
                Item = SecsItem.L(entries),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemProcessProgramAcknowledgement)ReadNamedCode(reply, 7, "ACKC7");
    }

    /// <summary>Asks what process programs the equipment holds - S7F19.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Every PPID, in the order the equipment gave them.</returns>
    /// <exception cref="SecsException">
    /// The reply carried an entry that is not text, or is blank. A directory without it would say the
    /// machine does not hold that program.
    /// </exception>
    public ValueTask<IReadOnlyList<string>> ListProcessProgramsAsync(CancellationToken cancellationToken = default)
        => ReadProgramDirectoryAsync(19, cancellationToken);

    /// <summary>Asks for the process program directory - S7F7, answered by S7F8.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Every PPID the machine holds.</returns>
    /// <exception cref="SecsException">
    /// The reply carried an entry that is not text, or is blank. A directory without it would say the
    /// machine does not hold that program.
    /// </exception>
    /// <remarks>
    /// <para>
    /// <strong>The same question <see cref="ListProcessProgramsAsync"/> asks</strong>, by the other
    /// function number the reference gives it. S7F8 is "Process Program Directory Data" and S7F20
    /// is "Current EPPD Data" - the equipment process program directory - and the reference gives
    /// both bodies one item, a list of <c>PPID</c>. Nothing in it distinguishes them.
    /// </para>
    /// <para>
    /// Both are here because a host does not choose which function the machine on the other end
    /// understands. S7F19/F20 is the pair the reference documents and the one to prefer; this is
    /// for a machine that answers S9F5 to it.
    /// </para>
    /// </remarks>
    public ValueTask<IReadOnlyList<string>> ReadProcessProgramDirectoryAsync(
        CancellationToken cancellationToken = default)
        => ReadProgramDirectoryAsync(7, cancellationToken);

    private async ValueTask<IReadOnlyList<string>> ReadProgramDirectoryAsync(
        byte function,
        CancellationToken cancellationToken)
    {
        using var reply = await RequestAsync(
            new SecsMessage(7, function, replyExpected: true)
            {
                Name = function == 19 ? "CurrentEppdRequest" : "ProcessProgramDirectoryRequest",
            },
            cancellationToken).ConfigureAwait(false);

        List<string> ids = [];

        foreach (var entry in reply.Item is { } body ? Identifiers(body) : [])
        {
            if (GemItems.ReadText(entry) is not { Length: > 0 } id)
            {
                throw Unlisted(reply, "a PPID");
            }

            ids.Add(id);
        }

        return ids;
    }

    /// <summary>Sends a formatted process program - S7F23.</summary>
    /// <param name="program">The program.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>ACKC7.</returns>
    /// <remarks>
    /// <see cref="GemProcessProgramAcknowledgement.ModeUnsupported"/> here means the equipment does
    /// formatted process programs but not this flavour of one - a command code or a parameter in a
    /// form it does not carry - rather than that it does not do them at all.
    /// </remarks>
    public async ValueTask<GemProcessProgramAcknowledgement> SendFormattedProcessProgramAsync(
        GemFormattedProcessProgram program,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(program);

        using var reply = await RequestAsync(
            new SecsMessage(7, 23, replyExpected: true)
            {
                Name = "FormattedProcessProgramSend",
                Item = GemFormattedProcessProgramCodec.Write(program),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemProcessProgramAcknowledgement)ReadNamedCode(reply, 7, "ACKC7");
    }

    /// <summary>Asks for a formatted process program back - S7F25.</summary>
    /// <param name="id">PPID.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The program, or <see langword="null"/> when the equipment has no such program.</returns>
    /// <exception cref="SecsException">
    /// S7F26 carried something this end could not read as a formatted process program, one in a
    /// flavour it does not represent included. S7F36 throws for the same program.
    /// </exception>
    public async ValueTask<GemFormattedProcessProgram?> RequestFormattedProcessProgramAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        using var reply = await RequestAsync(
            new SecsMessage(7, 25, replyExpected: true)
            {
                Name = "FormattedProcessProgramRequest",
                Item = SecsItem.A(id).Named("PPID"),
            },
            cancellationToken).ConfigureAwait(false);

        // A zero-length body is the refusal. The same codec the equipment reads S7F23 with reads
        // everything else, a flavour it does not represent included.
        if (IsNothing(reply))
        {
            return null;
        }

        GemFormattedProcessProgramCodec.TryRead(reply.Item, out var program);

        return program ?? throw Unlisted(reply, "a formatted process program");
    }

    /// <summary>Asks for every formatted process program the equipment holds - S7F35.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The programs, in the order the equipment gave them. Empty when it holds none.</returns>
    /// <exception cref="SecsException">
    /// S7F36 carried an entry this end could not read as a formatted process program, one in a flavour it
    /// does not represent included. <see cref="ListProcessProgramsAsync"/> asks for the names alone.
    /// </exception>
    /// <remarks>
    /// <para>
    /// <strong>Not <see cref="ListProcessProgramsAsync"/> with the bodies attached.</strong> S7F19
    /// asks what a machine holds and is answered for both halves of stream 7 at once; this asks the
    /// formatted half alone, and is the only way a host can tell which of a machine's programs are
    /// structured. The reference records this reply with <c>PPID</c> <em>and</em> <c>PPBODY</c>
    /// where it records the other two directories with <c>PPID</c> alone, which is why each entry
    /// is a whole program rather than a name.
    /// </para>
    /// <para>
    /// <strong>This end writes one reading and reads two.</strong> The nesting is an inference -
    /// the reference records an item list and no shape - so a machine that answers with a single
    /// unwrapped program is understood as well, and that cannot be confused with a directory of
    /// four: a program's first item is text where a directory's is a list. A machine answering this
    /// row with identifiers alone reads as neither, and throws.
    /// </para>
    /// </remarks>
    public async ValueTask<IReadOnlyList<GemFormattedProcessProgram>> RequestFormattedProcessProgramDirectoryAsync(
        CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            new SecsMessage(7, 35, replyExpected: true)
            {
                Name = "FormattedProcessProgramDirectoryRequest",
            },
            cancellationToken).ConfigureAwait(false);

        if (GemFormattedProcessProgramCodec.TryRead(reply.Item, out var single) is GemProcessProgramAcknowledgement.Accepted
            && single is { Id.Length: > 0 })
        {
            return [single];
        }

        List<GemFormattedProcessProgram> programs = [];

        foreach (var entry in Listing(reply))
        {
            GemFormattedProcessProgramCodec.TryRead(entry, out var program);

            // A program in a flavour this end does not represent is not returned without its
            // contents either. ReadProcessProgramDirectoryAsync asks for the names alone.
            if (program is not { Id.Length: > 0 })
            {
                throw Unlisted(reply, "a formatted process program with a PPID");
            }

            programs.Add(program);
        }

        return programs;
    }

    /// <summary>Stops listening to the connection.</summary>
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

        return ValueTask.CompletedTask;
    }

    // ----------------------------------------------------------------- inbound handlers

    private static ReadOnlyMemory<byte> Encode(SecsItem item)
    {
        // A zero-length list is how E5 says "there is no bound documented for this one", and an
        // empty memory is how this says the same thing without making a caller decode two bytes to
        // find out.
        if (item is { IsList: true, Count: 0 })
        {
            return ReadOnlyMemory<byte>.Empty;
        }

        var writer = new ArrayBufferWriter<byte>();
        item.EncodeTo(writer);

        return writer.WrittenSpan.ToArray();
    }

    private static GemEquipmentIdentity? ReadIdentity(SecsItem? item)
        => item is { IsList: true, Count: 2 }
            ? new GemEquipmentIdentity(GemItems.ReadText(item[0]), GemItems.ReadText(item[1]))
            : null;

    /// <summary>The children of a list body, or nothing when the body is not a list.</summary>
    /// <remarks>
    /// A span rather than a sequence, because that is what <see cref="SecsItem.Items"/> is - and so
    /// every loop over it has to finish before the reply is disposed, which is exactly the right
    /// constraint to have the compiler enforce.
    /// </remarks>
    /// <remarks>
    /// <strong>A listing of n is n, or no answer.</strong> A host compares one with its own copy, so
    /// an entry left out says the machine does not have the thing - which is a claim the machine
    /// never made when the reason was that this end could not read it. No body at all, and a
    /// zero-length one, are a machine with nothing to list; anything else that is not a list is not
    /// a listing.
    /// </remarks>
    private static ReadOnlySpan<SecsItem> Listing(SecsMessage reply) => reply.Item switch
    {
        null or { Count: 0 } => [],
        { IsList: true } list => list.Items,
        _ => throw Unlisted(reply, "a list"),
    };

    /// <summary>The identifiers in a list, one sent without the list around it, or none.</summary>
    private static ReadOnlySpan<SecsItem> Identifiers(SecsItem item)
        => item.Count == 0 ? [] : item.IsList ? item.Items : new[] { item };

    /// <summary>
    /// Whether an entry is the zero-length item a machine puts where an identifier it was asked
    /// about would have been - which is how this library's own S5F6 says there is no such alarm.
    /// </summary>
    /// <remarks>Only where the host named identifiers. A machine listing what it has names each.</remarks>
    private static bool IsNoSuch(SecsItem entry, bool asked) => asked && entry.Count == 0;

    /// <summary>Whether a reply is E5's own "no such thing": no body, or a zero-length one.</summary>
    /// <remarks>
    /// The only body that means it. A caller told a machine does not have a thing acts on that, so
    /// a body that says something this end cannot read is an exception and never the same answer.
    /// </remarks>
    private static bool IsNothing(SecsMessage reply) => reply.Item is null or { Count: 0 };

    /// <summary>Asks for values that come back by position, and refuses a list that cannot be lined up.</summary>
    private async ValueTask<SecsMessage> RequestValuesAsync(
        SecsMessage primary,
        int asked,
        CancellationToken cancellationToken)
    {
        var reply = await RequestAsync(primary, cancellationToken).ConfigureAwait(false);

        if (asked == 0 || reply.Item is not { IsList: true, Count: > 0 and var carried } || carried == asked)
        {
            return reply;
        }

        var refusal = new SecsException(
            $"S{reply.S}F{reply.F} carried {carried} value(s) for {asked} identifier(s), so none of them can be told apart.");

        reply.Dispose();
        throw refusal;
    }

    private static SecsException Unlisted(SecsMessage reply, string expected)
        => new($"S{reply.S}F{reply.F} did not carry {expected} where this host looked for one, so it was not an answer.");

    /// <summary>
    /// Reads an acknowledgement code and folds the reserved range onto one member.
    /// </summary>
    /// <param name="reply">The reply.</param>
    /// <param name="reserved">The first code E5 reserves - which is where the enum's catch-all member sits.</param>
    /// <param name="item">The item's name, for the log.</param>
    /// <param name="index">Which item of a list body, or -1 for the whole body.</param>
    /// <returns>The code, or <paramref name="reserved"/> when the arriving one is in the reserved range.</returns>
    /// <remarks>
    /// Every acknowledgement this class reads goes through here. A cast alone gives an equipment that
    /// answers S1F18 with 40 an <c>ONLACK</c> with no name, and a caller switching on it falls through
    /// every case. One test drives each reader with a reserved code and another holds each enum's
    /// boundary against its item's table.
    /// </remarks>
    private byte ReadNamedCode(SecsMessage reply, byte reserved, string item, int index = -1)
    {
        var code = ReadCode(reply, index);

        if (code < reserved)
        {
            return code;
        }

        _logger.LogInformation(
            "S{S}F{F} carried {Item} {Code}, which E5 reserves for the equipment and does not name.",
            reply.S,
            reply.F,
            item,
            code);

        return reserved;
    }

    /// <summary>Reads S2F42's list of refused parameters, every entry of it.</summary>
    /// <param name="reply">The S2F42.</param>
    /// <returns>One fault per entry the machine sent, in order; empty when it sent no list.</returns>
    private List<GemCommandParameterFault> ReadParameterFaults(SecsMessage reply)
    {
        List<GemCommandParameterFault> faults = [];

        if (reply.Item is not { IsList: true, Count: > 1 } body || !body[1].IsList)
        {
            return faults;
        }

        foreach (var entry in body[1].Items)
        {
            var pair = entry.IsList ? entry : null;
            var name = pair is null ? FaultName(entry) : pair.Count > 0 ? FaultName(pair[0]) : string.Empty;
            var hasCode = GemItems.TryReadCode(pair is { Count: > 1 } ? pair[1] : null, out var code);

            if (hasCode && code is >= (byte)GemCommandParameterAcknowledgement.UnknownName
                and < (byte)GemCommandParameterAcknowledgement.Other)
            {
                faults.Add(new GemCommandParameterFault(name, (GemCommandParameterAcknowledgement)code));
                continue;
            }

            // Zero included: CPACK's table starts at 1, so a machine that sent zero has said
            // something the item has no meaning for. And an entry with no code at all is still a
            // parameter the machine named, so it keeps its place rather than vanishing.
            if (hasCode)
            {
                _logger.LogInformation(
                    "S2F42 carried CPACK {Code} for '{Name}', which E5 reserves for the equipment and does not name.",
                    code,
                    name);
            }

            faults.Add(new GemCommandParameterFault(name, GemCommandParameterAcknowledgement.Other));
        }

        return faults;

        static string FaultName(SecsItem item)
            => item.Format.IsText()
                ? GemItems.ReadText(item)
                : !item.IsList && GemItems.TryReadId(item, out var number)
                    ? number.ToString(CultureInfo.InvariantCulture)
                    : string.Empty;
    }

    /// <summary>Reads an acknowledgement code, or says why the reply was not one.</summary>
    /// <param name="reply">The secondary.</param>
    /// <param name="index">Where in a list body the code is, or -1 when the body <em>is</em> the code.</param>
    /// <returns>The code.</returns>
    /// <exception cref="SecsException">The reply did not carry a code at all.</exception>
    /// <remarks>
    /// Throwing rather than returning a refusal. Every one of these enums has zero meaning accepted,
    /// so a missing body read as zero would turn a broken machine into a silent success - and a
    /// reply that is not the shape E5 defines is a protocol fault the operator wants to see, not
    /// something for a host to paper over.
    /// </remarks>
    private static byte ReadCode(SecsMessage reply, int index = -1)
    {
        var item = index < 0
            ? reply.Item
            : reply.Item is { IsList: true } list && list.Count > index ? list[index] : null;

        if (!GemItems.TryReadCode(item, out var code))
        {
            throw new SecsException(
                $"S{reply.S}F{reply.F} did not carry the acknowledgement code E5 defines for it.");
        }

        return code;
    }

    private async ValueTask<GemDefineReportAcknowledgement> SendReportDefinitionsAsync(
        SecsItem definitions,
        CancellationToken cancellationToken)
    {
        using var reply = await RequestAsync(
            new SecsMessage(2, 33, replyExpected: true)
            {
                Name = "DefineReport",
                Item = SecsItem.L(NextDataId(), definitions),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemDefineReportAcknowledgement)ReadNamedCode(reply, 5, "DRACK");
    }

    private async ValueTask<IReadOnlyList<GemAlarmReport>> ReadAlarmListAsync(
        SecsMessage request,
        bool asked,
        CancellationToken cancellationToken)
    {
        using var reply = await RequestAsync(request, cancellationToken).ConfigureAwait(false);

        List<GemAlarmReport> alarms = [];

        foreach (var entry in Listing(reply))
        {
            // The machine's own answer for an identifier it does not have, and leaving it out says so.
            if (IsNoSuch(entry, asked))
            {
                continue;
            }

            // The code as well as the identifier: its top bit is whether the alarm is set, so an
            // ALCD this end could not read used to be an alarm that had cleared.
            if (entry is not { IsList: true, Count: 3 }
                || !GemItems.TryReadCode(entry[0], out var code)
                || !GemItems.TryReadId(entry[1], out var id))
            {
                throw Unlisted(reply, "an ALCD and an ALID");
            }

            alarms.Add(new GemAlarmReport(code, id, GemItems.ReadText(entry[2])));
        }

        return alarms;
    }

    private SecsMessage OnAreYouThere() => new(1, 2, replyExpected: false)
    {
        Name = "OnLineData",
        Item = Identity(),
    };

    private SecsMessage OnEstablishCommunications()
    {
        var accepted = _options.AcceptCommunications;

        if (accepted)
        {
            SetCommunicating(true, "S1F13 from the equipment");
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

    /// <summary>Answers S2F25 by sending the same bytes back.</summary>
    /// <remarks>
    /// The host half of the one diagnostic that changes nothing. A machine is entitled to test the
    /// link in its own direction, and a host that answered only its own loopback would leave the
    /// machine unable to tell a dead link from a deaf host.
    /// </remarks>
    private static SecsMessage OnLoopback(SecsMessage request)
        => new(2, 26, replyExpected: false)
        {
            Name = "LoopbackDiagnosticData",
            Item = SecsItem.B(GemItems.ReadBytes(request.Item).ToArray()).Named("ABS"),
        };

    private SecsMessage OnAlarmReport(SecsMessage request)
    {
        // Refused unless all three were read: an ALCD and an ALID are numbers, nought is a real one
        // of each, and the arguments have no way to say "not read". Chapter 103 asked this of every
        // stream 6 primary and stopped there; S18F13 is this row re-addressed, which is how it was
        // found.
        var acknowledgement = GemAlarmAcknowledgement.Error;

        if (request.Item is { IsList: true, Count: 3 } body
            && GemItems.TryReadCode(body[0], out var code)
            && GemItems.TryReadId(body[1], out var id))
        {
            var args = new GemHostAlarmEventArgs(new GemAlarmReport(code, id, GemItems.ReadText(body[2])));

            _logger.LogInformation("Alarm {Alarm} from the equipment.", args.Alarm);
            AlarmReceived?.Invoke(this, args);
            acknowledgement = args.Acknowledgement;
        }
        else
        {
            _logger.LogWarning(
                "S5F1 arrived with a body this host could not read as ALCD, ALID and ALTX, so it was refused and nothing was raised.");
        }

        return new SecsMessage(5, 2, replyExpected: false)
        {
            Name = "AlarmReportAcknowledge",
            Item = SecsItem.B((byte)acknowledgement).Named("ACKC5"),
        };
    }

    /// <summary>Reads S5F9, S5F11 or S5F15 and confirms it.</summary>
    /// <remarks>
    /// The confirmation is a header and nothing else, so there is no refusing a body that will not
    /// read. It is confirmed and logged, and raised to nobody: arguments with an empty EXID would
    /// name an exception the machine never posted.
    /// </remarks>
    private SecsMessage OnExceptionNotice(SecsMessage request, GemExceptionStage stage)
    {
        if (ReadExceptionNotice(request.Item, stage) is { } args)
        {
            _logger.LogInformation("Exception {Exception} from the equipment: {Stage}.", args.Exception, stage);
            ExceptionReceived?.Invoke(this, args);
        }
        else
        {
            _logger.LogWarning(
                "S5F{Function} arrived with a body this host could not read, so nothing was raised. The confirmation cannot say so.",
                (byte)stage);
        }

        return new SecsMessage(5, (byte)((byte)stage + 1), replyExpected: false)
        {
            Name = stage switch
            {
                GemExceptionStage.Posted => "ExceptionPostConfirm",
                GemExceptionStage.Cleared => "ExceptionClearConfirm",
                _ => "ExceptionRecoveryCompleteConfirm",
            },
        };
    }

    private static GemHostExceptionEventArgs? ReadExceptionNotice(SecsItem? item, GemExceptionStage stage)
    {
        var expected = stage switch
        {
            GemExceptionStage.Posted => 5,
            GemExceptionStage.Cleared => 4,
            _ => 3,
        };

        if (item is not { IsList: true } body || body.Count != expected || !GemItems.TryReadText(body[1], out var id))
        {
            return null;
        }

        // A timestamp that will not parse leaves the instant unknown rather than losing the notice:
        // TIMESTAMP is when the machine says it happened, and the exception is the news.
        DateTime? at = GemItems.TryParseTimestamp(GemItems.ReadText(body[0]), out var instant) ? instant : null;

        if (stage is GemExceptionStage.RecoveryComplete)
        {
            return GemExceptionRecoveryResult.Read(body[2]) is { } recovery
                ? new GemHostExceptionEventArgs(new GemExceptionPost(at, id, string.Empty, string.Empty), stage, recovery)
                : null;
        }

        if (!GemItems.TryReadText(body[2], out var type) || !GemItems.TryReadText(body[3], out var text))
        {
            return null;
        }

        List<string> recoveries = [];

        if (stage is GemExceptionStage.Posted)
        {
            if (!body[4].IsList)
            {
                return null;
            }

            foreach (var offered in body[4].Items)
            {
                if (!GemItems.TryReadText(offered, out var action))
                {
                    return null;
                }

                recoveries.Add(action);
            }
        }

        return new GemHostExceptionEventArgs(new GemExceptionPost(at, id, type, text, recoveries), stage, recovery: null);
    }

    // S6F3 and S6F25, which carry the same two items. One handler rather than two because the
    // bodies are identical and the reference says so: both rows are recorded as DATAID and CEID,
    // and neither names RPTID. What differs is the family each belongs to, and the only thing this
    // end does about that is report which function arrived.
    private SecsMessage OnBareEventReport(SecsMessage request, byte replyFunction)
    {
        var acknowledgement = GemReportAcknowledgement.Error;

        if (request.Item is { IsList: true, Count: 2 } body
            && GemItems.TryReadU4(body[0], out var dataId)
            && GemItems.TryReadId(body[1], out var eventId))
        {
            // Raised on the same event S6F11 raises, with no reports, because a host watching for
            // "event N happened" wants to hear it however the machine said so. What tells them
            // apart is GemEventReportEventArgs.Function, which is why that property exists: an
            // empty report list cannot, since S6F11 with nothing linked to it is also empty - and
            // there are four rows to tell apart now, not three.
            var args = new GemEventReportEventArgs(dataId, eventId, [], (byte)(replyFunction - 1));

            EventReportReceived?.Invoke(this, args);
            acknowledgement = args.Acknowledgement;
        }
        else
        {
            WarnUnreadable(replyFunction - 1, "DATAID and CEID");
        }

        return new SecsMessage(6, replyFunction, replyExpected: false)
        {
            Name = replyFunction == 4 ? "DiscreteVariableDataAcknowledge" : "NotificationReportAcknowledge",
            Item = SecsItem.B((byte)acknowledgement).Named("ACKC6"),
        };
    }

    // Refused and raised to nobody, which is OnUnformattedData's position and is now every stream 6
    // primary's. The line is what the event arguments can say: an exception post that could not
    // be read is still raised, because its identifier is a string that can be empty and its time
    // a value that can be null, but a DATAID, a CEID, a TRID or a length is a number, and nought
    // is a real one. Raised with the refusal, a handler that set its own answer - "accept what
    // was stored", "grant what fits" - acted on numbers the machine never sent: a length of nought
    // fits any room. So the refusal goes back on the wire and the log is where an unreadable body
    // is told apart from one a handler refused.
    private void WarnUnreadable(int function, string what) => _logger.LogWarning(
        "S6F{Function} arrived with a body this host could not read as {What}, so it was refused and nothing was raised.",
        function,
        what);

    private SecsMessage OnUnformattedData(SecsMessage request)
    {
        var acknowledgement = GemReportAcknowledgement.Error;

        // A DATAID no U4 holds is a body this end cannot read, where it used to be clamped onto
        // 4294967295 and handed to the handler as another DATAID.
        if (request.Item is { IsList: true, Count: 2 } body && GemItems.TryReadU4(body[0], out var data))
        {
            // The event args carry the acceptance as their own initialiser, so only a handler's
            // refusal is read back here. Writing both ways round would make that documented
            // default unreachable, which is a thing a control found in this very file once.
            var args = new GemUnformattedDataEventArgs(data, body[1]);

            UnformattedDataReceived?.Invoke(this, args);
            acknowledgement = args.Acknowledgement;
        }
        else
        {
            // Nothing is raised, because there is no data to hand anybody - and ACKC6 1 is all the
            // row can say, the same byte a handler uses to refuse data it understood. The log is
            // the only place the two are told apart.
            _logger.LogWarning(
                "S6F9 arrived with a body this host could not read as DATAID and V, so it was refused.");
        }

        return new SecsMessage(6, 10, replyExpected: false)
        {
            Name = "UnformattedDataAcknowledge",
            Item = SecsItem.B((byte)acknowledgement).Named("ACKC6"),
        };
    }

    /// <summary>Reads S10F7 and raises it. There is no reply, so this answers nothing.</summary>
    /// <remarks>
    /// Returns a message because the dispatch switch is built that way and every other arm has one
    /// to give, and the connection never sends it: <c>transaction.ReplyExpected</c> is false for a
    /// row E5 gives no secondary, so the reply is disposed unsent. The alternative was a second
    /// shape of arm for one message.
    /// </remarks>
    private SecsMessage OnTerminalNotAccessible(SecsMessage request)
    {
        if (GemItems.TryReadCode(request.Item, out var id))
        {
            _logger.LogWarning("The equipment says terminal {Terminal} cannot be reached.", id);
            TerminalNotAccessible?.Invoke(this, new GemTerminalUnavailableEventArgs(id));
        }
        else
        {
            // S10F8 has no body, so there is nothing to refuse with and the log is the record.
            _logger.LogWarning(
                "S10F7 arrived with a TID this host could not read, so nothing was raised.");
        }

        return new SecsMessage(10, 8, replyExpected: false) { Name = "TerminalNotAccessibleIgnored" };
    }

    private SecsMessage OnProgramNotice(SecsMessage request, byte replyFunction)
    {
        var id = request.Item is { } item && item.Format.IsText() ? GemItems.ReadText(item) : string.Empty;

        var args = new GemProcessProgramNoticeEventArgs(id, (byte)(replyFunction - 1))
        {
            // NotFound when the machine named nothing, which is the table's nearest word for a
            // notice about no program - and not Accepted, because accepting one would tell the
            // machine its notice landed when there is nothing a host could act on.
            Acknowledgement = id.Length == 0
                ? GemProcessProgramAcknowledgement.NotFound
                : GemProcessProgramAcknowledgement.Accepted,
        };

        _logger.LogInformation(
            "S7F{Function} from the equipment: process program '{Program}'.",
            args.Function,
            id);

        ProcessProgramNoticeReceived?.Invoke(this, args);

        return new SecsMessage(7, replyFunction, replyExpected: false)
        {
            Name = replyFunction == 30 ? "ProcessProgramChangeAcknowledge" : "ProcessProgramSelectedAcknowledge",
            Item = SecsItem.B((byte)args.Acknowledgement).Named("ACKC7"),
        };
    }

    private SecsMessage OnMultiBlockInquire(SecsMessage request)
    {
        // An inquire this end could not read is refused, and NoSpace is the refusal to use: Busy
        // invites the machine to ask again, and the second attempt would be just as unreadable as
        // the first.
        var grant = GemMultiBlockGrant.NoSpace;

        if (request.Item is { IsList: true, Count: 2 } body
            && GemItems.TryReadU4(body[0], out var dataId)
            && GemItems.TryReadId(body[1], out var length))
        {
            if (length > uint.MaxValue)
            {
                // Ordered, not matched - a handler compares it with the room it has - and more
                // than any room it can be told about, so NoSpace without asking. Clamped, it was
                // 4294967295, which a handler with that much room granted.
                _logger.LogWarning(
                    "S6F5 declared a DATALENGTH of {Length}, which no U4 holds, so it was refused and nothing was raised.",
                    length);
            }
            else
            {
                // Only the handler's answer is read back. The grant itself is the property's own
                // initialiser, so the default a host sees documented on
                // GemMultiBlockInquiryEventArgs.Grant is the default that runs - this used to set
                // both, which made the initialiser unreachable and let a control change it to
                // NoSpace with the whole suite still green.
                var args = new GemMultiBlockInquiryEventArgs(dataId, (uint)length);

                MultiBlockInquired?.Invoke(this, args);
                grant = args.Grant;
            }
        }
        else
        {
            WarnUnreadable(5, "DATAID and DATALENGTH");
        }

        return new SecsMessage(6, 6, replyExpected: false)
        {
            Name = "MultiBlockGrant",
            Item = SecsItem.B((byte)grant).Named("GRANT6"),
        };
    }

    private SecsMessage OnEventReport(SecsMessage request, byte replyFunction)
    {
        var acknowledgement = GemReportAcknowledgement.Error;

        if (request.Item is { IsList: true, Count: 3 } body
            && GemItems.TryReadU4(body[0], out var dataId)
            && GemItems.TryReadId(body[1], out var eventId)
            && TryReadReports(body[2], out var reports))
        {
            var args = new GemEventReportEventArgs(dataId, eventId, reports, (byte)(replyFunction - 1));

            EventReportReceived?.Invoke(this, args);
            acknowledgement = args.Acknowledgement;
        }
        else
        {
            WarnUnreadable(replyFunction - 1, "DATAID, CEID and a list of reports");
        }

        return new SecsMessage(6, replyFunction, replyExpected: false)
        {
            Name = replyFunction == 12 ? "EventReportAcknowledge" : "AnnotatedEventReportAcknowledge",
            Item = SecsItem.B((byte)acknowledgement).Named("ACKC6"),
        };
    }

    // A list of n reports is n. An entry this end could not read used to be skipped and the rest
    // handed over as Accepted, so the machine was told a report had landed that nobody saw.
    private static bool TryReadReports(SecsItem item, out List<GemReceivedReport> reports)
    {
        reports = [];

        if (!item.IsList)
        {
            return false;
        }

        foreach (var entry in item.Items)
        {
            if (entry is not { IsList: true, Count: 2 } || !GemItems.TryReadId(entry[0], out var reportId))
            {
                return false;
            }

            // The values item belongs to the inbound message, which is why the event args say so:
            // this is a view, and the handler is the whole of its life.
            reports.Add(new GemReceivedReport(reportId, entry[1]));
        }

        return true;
    }

    private async ValueTask<GemTraceAcknowledgement> InitializeTraceAsync(
        uint traceId,
        string period,
        int totalSamples,
        int groupSize,
        IReadOnlyList<uint> variableIds,
        CancellationToken cancellationToken)
    {
        var variables = new SecsItem[variableIds.Count];

        for (var i = 0; i < variableIds.Count; i++)
        {
            variables[i] = GemItems.IdItem(variableIds[i]).Named("SVID");
        }

        using var reply = await RequestAsync(
            new SecsMessage(2, 23, replyExpected: true)
            {
                Name = "TraceInitialize",
                Item = SecsItem.L(
                    SecsItem.U4(traceId).Named("TRID"),
                    SecsItem.A(period).Named("DSPER"),
                    SecsItem.U4((uint)totalSamples).Named("TOTSMP"),
                    SecsItem.U4((uint)groupSize).Named("REPGSZ"),
                    SecsItem.L(variables)),
            },
            cancellationToken).ConfigureAwait(false);

        return (GemTraceAcknowledgement)ReadNamedCode(reply, 6, "TIAACK");
    }

    private SecsMessage OnTraceData(SecsMessage request)
    {
        var acknowledgement = GemReportAcknowledgement.Error;

        // TRID names the trace and SMPLN the sample, so both are matched and read as themselves:
        // clamped onto 4294967295 they named a trace this host never started and a sample number
        // two groups could share. STIME is different - the arguments can say "not read" by being
        // null, so a time that will not parse leaves the group standing.
        if (request.Item is { IsList: true, Count: 4 } body
            && GemItems.TryReadU4(body[0], out var traceId)
            && GemItems.TryReadU4(body[1], out var sampleNumber)
            && body[3].IsList)
        {
            // One list of SV, however many samples it holds, so what divides it is the trace this
            // host started. A list that is not whole samples puts every value after the gap under
            // the wrong variable, and nothing says where the gap is.
            var known = _traceVariables.TryGetValue(traceId, out var variables) && variables > 0;

            if (known && body[3].Count % variables != 0)
            {
                WarnUnreadable(1, $"whole samples of the {variables} variable(s) trace {traceId} asked for");
                return TraceDataAcknowledge(acknowledgement);
            }

            DateTimeOffset? sampledAt = null;

            if (body[2].Format.IsText() && GemItems.TryParseTimestamp(body[2].GetString(), out var taken))
            {
                sampledAt = new DateTimeOffset(taken, TimeSpan.Zero);
            }

            // The sample items belong to the inbound message, which is why the event arguments
            // say so: this is a view, and the handler is the whole of its life.
            var args = new GemTraceDataEventArgs(
                traceId,
                sampleNumber,
                sampledAt,
                body[3].Items.ToArray(),
                known ? variables : null);

            TraceDataReceived?.Invoke(this, args);
            acknowledgement = args.Acknowledgement;
        }
        else
        {
            WarnUnreadable(1, "TRID, SMPLN, STIME and a list of samples");
        }

        return TraceDataAcknowledge(acknowledgement);
    }

    private static SecsMessage TraceDataAcknowledge(GemReportAcknowledgement acknowledgement)
        => new(6, 2, replyExpected: false)
        {
            Name = "TraceDataAcknowledge",
            Item = SecsItem.B((byte)acknowledgement).Named("ACKC6"),
        };

    private SecsMessage OnTerminalRequest(SecsMessage request)
    {
        // Terminal nought is the main terminal, so a TID this end could not read is refused rather
        // than raised as a blank message from the operator's own console.
        var acknowledgement = GemTerminalAcknowledgement.WillNotDisplay;

        if (request.Item is { IsList: true, Count: 2 } body
            && GemItems.TryReadCode(body[0], out var terminalId)
            && GemItems.ReadTextBlocks(body[1]) is { } blocks)
        {
            // S10F1 carries one block. A machine that sent S10F5's list of them has every line
            // raised, where the first used to be raised alone and the rest accepted unread.
            var text = string.Join('\n', blocks);
            var args = new GemTerminalRequestEventArgs(terminalId, text);

            _logger.LogInformation("Terminal {Terminal} sent: {Text}", terminalId, text);
            TerminalRequestReceived?.Invoke(this, args);
            acknowledgement = args.Acknowledgement;
        }
        else
        {
            _logger.LogWarning(
                "S10F1 arrived with a body this host could not read as TID and TEXT, so it was refused and nothing was raised.");
        }

        return new SecsMessage(10, 2, replyExpected: false)
        {
            Name = "TerminalAcknowledge",
            Item = SecsItem.B((byte)acknowledgement).Named("ACKC10"),
        };
    }

    private void OnErrorReport(SecsMessage message)
    {
        ReadOnlyMemory<byte> header = ReadOnlyMemory<byte>.Empty;
        var description = string.Empty;

        if (message.F == 13)
        {
            if (message.Item is { IsList: true, Count: 2 } body)
            {
                description = $"{GemItems.ReadText(body[0])}: {GemItems.ReadText(body[1])}";
            }
        }
        else if (message.Item is { } item && item.Format == SecsFormat.Binary && item.Count > 0)
        {
            // Copied. Ten bytes, and the alternative is an event argument pointing into a buffer
            // the transaction hands back to the pool.
            header = item.GetSpan<byte>().ToArray();
        }

        var args = new GemHostErrorEventArgs(message.F, header, description);

        _logger.LogWarning("{Report} from the equipment.", args);
        ErrorReported?.Invoke(this, args);
    }

    private void OnConnectionStateChanged(object? sender, HsmsConnectionStateChangedEventArgs e)
    {
        if (e.Previous == HsmsConnectionState.Selected && e.Current != HsmsConnectionState.Selected)
        {
            SetCommunicating(false, "the link left Selected");
        }
    }

    private void SetCommunicating(bool communicating, string reason)
    {
        if (Volatile.Read(ref _communicating) == communicating)
        {
            return;
        }

        Volatile.Write(ref _communicating, communicating);
        _logger.LogInformation("Host communication state: {State} ({Reason}).", communicating, reason);
        CommunicationStateChanged?.Invoke(this, new GemHostCommunicationStateChangedEventArgs(communicating, reason));
    }

    private SecsItem Identity() => SecsItem.L(
        SecsItem.A(_options.ModelName).Named("MDLN"),
        SecsItem.A(_options.SoftwareRevision).Named("SOFTREV"));

    private SecsItem NextDataId()
        => SecsItem.U4((uint)Interlocked.Increment(ref _dataId)).Named("DATAID");

    private async ValueTask<SecsMessage> RequestAsync(SecsMessage primary, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        // The primary is built by the method that called this and is of no use afterwards, so it is
        // disposed here. The secondary is the caller's, whether it keeps it or reads one byte out
        // of it - which is why every method that returns a decoded answer disposes it itself.
        using (primary)
        {
            return await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);
        }
    }
}
