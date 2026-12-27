// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Options;

namespace Barbatos.SecsGem.Gem;

/// <summary>
/// How the GEM layer behaves. Bound from <c>Barbatos:Gem</c> and validated on start.
/// </summary>
/// <remarks>
/// Separate from <c>SecsGemOptions</c> on purpose: those are E37 - addresses, timers, frame limits
/// - and these are E30. A fab changes the port without touching the model name, and a model name
/// has no business in a section about sockets.
/// </remarks>
public sealed class GemOptions
{
    /// <summary>The configuration section these are bound from.</summary>
    public const string SectionName = "Barbatos:Gem";

    /// <summary>E30's cap on the length of MDLN and SOFTREV.</summary>
    public const int MaxIdentityLength = 20;

    /// <summary>E30's cap on the length of alarm text.</summary>
    public const int MaxAlarmTextLength = 120;

    /// <summary>Gets or sets MDLN - the equipment model name, as S1F2 and S1F14 report it.</summary>
    public string ModelName { get; set; } = "BRBTOS";

    /// <summary>Gets or sets SOFTREV - the software revision, as S1F2 and S1F14 report it.</summary>
    public string SoftwareRevision { get; set; } = "0.1.0";

    /// <summary>Gets or sets a value indicating whether communication may be established at all.</summary>
    /// <remarks>
    /// <see langword="false"/> is E30's DISABLED state: no S1F13 goes out, and one that arrives is
    /// denied. It exists for equipment that is physically cabled to a host it has not been
    /// commissioned to talk to yet.
    /// </remarks>
    public bool CommunicationEnabled { get; set; } = true;

    /// <summary>Gets or sets how long to wait before retrying S1F13 after a denial or a timeout.</summary>
    /// <remarks>
    /// E30's WAIT DELAY. Without it, two entities that come up together spend the day exchanging
    /// denied requests, each one a transaction the other has to answer.
    /// </remarks>
    public TimeSpan EstablishCommunicationsRetryInterval { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Gets or sets the control state the equipment starts in.</summary>
    /// <remarks>
    /// <para>
    /// From the start, and only then: a link that goes and comes back leaves the control state as the
    /// operator or the host last left it.
    /// </para>
    /// <para>
    /// <see cref="GemControlState.OnlineRemote"/> suits equipment that exists to be driven;
    /// <see cref="GemControlState.OnlineLocal"/> suits a machine where a person is normally in
    /// charge; <see cref="GemControlState.EquipmentOffline"/> means it will not go on-line until
    /// <see cref="GemEquipment.GoOnlineAsync"/> is called, and <see cref="GemControlState.HostOffline"/>
    /// until the host sends S1F17.
    /// </para>
    /// <para>
    /// <see cref="GemControlState.AttemptOnline"/> asks the first host there is. The machine waits in
    /// that state until communications are established, sends its S1F1, and goes on-line or to
    /// <see cref="FailedOnlineControlState"/>.
    /// </para>
    /// </remarks>
    public GemControlState DefaultControlState { get; set; } = GemControlState.OnlineRemote;

    /// <summary>Gets or sets the off-line state an attempt to go on-line ends in when the host does not agree.</summary>
    /// <remarks>
    /// <para>
    /// <see cref="GemControlState.HostOffline"/> leaves the next word to the host, which brings the
    /// machine on-line with S1F17 when it is ready. <see cref="GemControlState.EquipmentOffline"/>
    /// leaves it to the operator: S1F17 is refused, and <see cref="GemEquipment.GoOnlineAsync"/> asks
    /// again.
    /// </para>
    /// <para>
    /// The default is the first, because the operator has said the machine is to be on-line.
    /// </para>
    /// </remarks>
    public GemControlState FailedOnlineControlState { get; set; } = GemControlState.HostOffline;

    /// <summary>Gets or sets which message an event is reported with.</summary>
    /// <remarks>
    /// S6F11 unless a host wants one of the others. The reports are the ones it linked either way;
    /// S6F13 adds each value's VID and S6F3 its name.
    /// </remarks>
    public GemEventReportForm EventReportForm { get; set; } = GemEventReportForm.EventReport;

    /// <summary>Gets or sets a value indicating whether an event report asks for an answer.</summary>
    /// <remarks>
    /// With the W bit set, an event report occupies a transaction until the host answers or T3
    /// expires. Clearing it makes reporting fire-and-forget, which is the right trade for
    /// high-rate trace data and the wrong one for anything a host must not miss.
    /// </remarks>
    public bool EventReportsExpectReply { get; set; } = true;

    /// <summary>Gets or sets the form of every time this equipment sends.</summary>
    /// <remarks>
    /// <para>
    /// <c>TIME</c> in S2F18, <c>TIMESTAMP</c> in the reports of exceptions, <c>STIME</c> of a trace, and
    /// the clock and the spool's two times of <see cref="GemStandardVariable"/>. A report that waited in
    /// a spool keeps the form it was written in. What the equipment reads may have any of the three.
    /// </para>
    /// <para>
    /// The extended form says that the time is in UTC. A host that set the clock to its own local time, in
    /// a form that names no zone, gets that time back with the wrong one.
    /// </para>
    /// </remarks>
    public SecsTimeFormat TimeFormat { get; set; } = SecsTimeFormat.Characters16;

    /// <summary>Gets or sets a value indicating whether S5F1 asks for an S5F2.</summary>
    public bool AlarmReportsExpectReply { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether S5F9, S5F11 and S5F15 ask for a reply.</summary>
    /// <remarks>
    /// Its own setting rather than a share of <see cref="AlarmReportsExpectReply"/>. An alarm is a
    /// condition a host can ask about again with S5F5; nothing in stream 5 lists the exceptions a
    /// machine has posted, so the message is the only time it is ever said, and a machine may
    /// reasonably insist on hearing that one arrived and not the other.
    /// </remarks>
    public bool ExceptionPostsExpectReply { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether S2F31 may set the equipment clock.</summary>
    /// <remarks>
    /// This never touches the operating system clock. The GEM layer keeps an offset of its own and
    /// applies it to the time it <em>reports</em>, so a host that sets the clock changes S2F18 and
    /// the timestamps on reports, and changes nothing else on the machine. Refusing instead is a
    /// matter of setting this to <see langword="false"/>, which answers TIACK 1. A machine that asks
    /// for the time itself, with <see cref="GemEquipment.SynchronizeClockAsync"/>, takes it either way.
    /// </remarks>
    public bool AcceptHostClockSet { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether the equipment holds reports for an absent host.</summary>
    /// <remarks>
    /// <para>
    /// This is the configuration override, not the switch. Spooling happens only when an
    /// <see cref="IGemSpool"/> is configured - <c>AddGemSpooling</c> - and equipment that never
    /// calls it does not spool and does not answer S6F23, whatever this says. Having registered a
    /// spool, the sensible default is to use it, so this defaults to <see langword="true"/>; set it
    /// to <see langword="false"/> in <c>Barbatos:Gem</c> to turn a spooling build off without
    /// rebuilding it.
    /// </para>
    /// <para>
    /// Spooling off means a report that cannot be delivered is logged and dropped, which is the
    /// right answer for most equipment: a report about something that happened an hour ago is
    /// rarely worth acting on. Spooling on means the equipment holds what it could not send and
    /// waits for the host to ask with S6F23. It never pushes the backlog unasked - the host decides
    /// whether it wants an hour of history or a clean start.
    /// </para>
    /// </remarks>
    public bool SpoolingEnabled { get; set; } = true;

    /// <summary>Gets or sets how many messages the default spool will hold.</summary>
    public int SpoolCapacity { get; set; } = 1_000;

    /// <summary>Gets or sets what the default spool does when it is full.</summary>
    public GemSpoolOverflowPolicy SpoolOverflow { get; set; } = GemSpoolOverflowPolicy.DiscardNewest;

    /// <summary>Gets or sets how many traces may run at once, of each kind.</summary>
    /// <remarks>
    /// S2F23's traces and S17F5's are counted apart. <c>ERRCODE</c> 15 reports it for the second.
    /// E30 leaves the number to the equipment, and a cap is what TIAACK 2 exists to report. Four is
    /// a working default: a trace is a timer and a group of samples held in memory, so the cost of
    /// one is small and the cost of a host starting a hundred is not.
    /// </remarks>
    public int MaxTraces { get; set; } = 4;

    /// <summary>Gets or sets how many variables one trace may sample.</summary>
    /// <remarks>What TIAACK 1 reports. A trace of every variable a machine has is a request worth refusing.</remarks>
    public int MaxTraceVariables { get; set; } = 64;

    /// <summary>Gets or sets the shortest time a trace may leave between two samples.</summary>
    /// <remarks>
    /// What TIAACK 3 and <c>ERRCODE</c> 36 report. S2F23 has a period in hundredths of a second, which
    /// is where the default comes from; S17F5 has one in seconds with as many places as it likes.
    /// </remarks>
    public TimeSpan MinTracePeriod { get; set; } = TimeSpan.FromMilliseconds(10);

    /// <summary>Gets or sets how many samples of a trace may be held to travel in one message.</summary>
    /// <remarks>
    /// What TIAACK 5 and <c>ERRCODE</c> 37 report. They stay in memory until the group is full, and a
    /// trace that S17F5 creates need not end, so its own length is no bound.
    /// </remarks>
    public int MaxTraceGroupSize { get; set; } = 10_000;

    /// <summary>Gets or sets where a durable spool keeps its records.</summary>
    /// <remarks>
    /// Used by <c>AddGemFileSpooling</c> when it is called without a directory of its own, so the
    /// path can come from configuration rather than from the code that wires the equipment up -
    /// which is where a path belongs when the same binary is deployed to more than one machine.
    /// Ignored entirely by the in-memory spool.
    /// </remarks>
    public string? SpoolDirectory { get; set; }

    /// <summary>Gets or sets how many messages one S6F23 transmit will send. Zero means all of them.</summary>
    /// <remarks>
    /// E30's MaxSpoolTransmit. A cap matters because the alternative is a thousand transactions
    /// back to back the moment a link recovers, which is how a host that has just come up gets
    /// knocked over by the equipment that was waiting for it.
    /// </remarks>
    public int MaxSpoolTransmit { get; set; }

    /// <summary>Gets or sets a value indicating whether the link going down resets the host's configuration.</summary>
    /// <remarks>
    /// On by default. A host that reconnects has no reason to believe its report definitions
    /// survived, and E30 does not promise they did - so keeping them would be inventing a
    /// guarantee that only shows up as a host receiving a report it never asked for.
    /// </remarks>
    public bool ResetLinkStateOnDisconnect { get; set; } = true;
}

/// <summary>Validates <see cref="GemOptions"/> on start.</summary>
/// <remarks>
/// A model name too long for MDLN is the kind of mistake that surfaces as equipment a host refuses
/// to talk to, days later and somewhere else. Failing the host at start is cheaper.
/// </remarks>
public sealed class GemOptionsValidator : IValidateOptions<GemOptions>
{
    /// <inheritdoc/>
    public ValidateOptionsResult Validate(string? name, GemOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        List<string> failures = [];

        if (string.IsNullOrWhiteSpace(options.ModelName))
        {
            failures.Add($"{nameof(GemOptions.ModelName)} (MDLN) must not be empty.");
        }
        else if (options.ModelName.Length > GemOptions.MaxIdentityLength)
        {
            failures.Add(
                $"{nameof(GemOptions.ModelName)} is {options.ModelName.Length} characters; "
                + $"E30 allows {GemOptions.MaxIdentityLength}.");
        }

        if (options.SoftwareRevision.Length > GemOptions.MaxIdentityLength)
        {
            failures.Add(
                $"{nameof(GemOptions.SoftwareRevision)} is {options.SoftwareRevision.Length} characters; "
                + $"E30 allows {GemOptions.MaxIdentityLength}.");
        }

        if (options.EstablishCommunicationsRetryInterval <= TimeSpan.Zero)
        {
            failures.Add(
                $"{nameof(GemOptions.EstablishCommunicationsRetryInterval)} must be positive; "
                + "a zero delay is a denial loop at the speed of the link.");
        }

        if (options.SpoolingEnabled && options.SpoolCapacity < 1)
        {
            failures.Add(
                $"{nameof(GemOptions.SpoolCapacity)} must be at least 1 when spooling is enabled; "
                + "a spool that holds nothing is a slower way of dropping the message.");
        }

        if (options.MaxSpoolTransmit < 0)
        {
            failures.Add($"{nameof(GemOptions.MaxSpoolTransmit)} must not be negative. Zero means all of them.");
        }

        if (!Enum.IsDefined(options.TimeFormat))
        {
            failures.Add($"{nameof(GemOptions.TimeFormat)} is {options.TimeFormat}, and a time has one of three forms.");
        }

        if (options.MaxTraces < 1)
        {
            failures.Add(
                $"{nameof(GemOptions.MaxTraces)} must be at least 1; zero would refuse every trace "
                + "with TIAACK 2, which is a slower way of not declaring the capability.");
        }

        if (options.MaxTraceVariables < 1)
        {
            failures.Add($"{nameof(GemOptions.MaxTraceVariables)} must be at least 1.");
        }

        if (options.MaxTraceGroupSize < 1)
        {
            failures.Add($"{nameof(GemOptions.MaxTraceGroupSize)} must be at least 1.");
        }

        if (options.MinTracePeriod < TimeSpan.FromMilliseconds(1))
        {
            failures.Add($"{nameof(GemOptions.MinTracePeriod)} must be at least a millisecond, which is the finest a timer has.");
        }

        // Set but blank, rather than not set. The second is how most equipment is configured; the
        // first is a typo in a configuration file, and it would otherwise surface as a directory
        // called "" the first time a host went away.
        if (options.SpoolDirectory is not null && string.IsNullOrWhiteSpace(options.SpoolDirectory))
        {
            failures.Add(
                $"{nameof(GemOptions.SpoolDirectory)} is set to blank. Leave it unset for no durable "
                + "spool, or give it a path.");
        }

        if (!Enum.IsDefined(options.DefaultControlState))
        {
            failures.Add(
                $"{nameof(GemOptions.DefaultControlState)} is {(int)options.DefaultControlState}, which is no "
                + "control state. They are numbered from 1.");
        }

        if (options.FailedOnlineControlState is not (GemControlState.EquipmentOffline or GemControlState.HostOffline))
        {
            failures.Add(
                $"{nameof(GemOptions.FailedOnlineControlState)} is {options.FailedOnlineControlState}. An attempt "
                + "to go on-line that fails ends in EquipmentOffline or HostOffline.");
        }

        if (!Enum.IsDefined(options.EventReportForm))
        {
            failures.Add(
                $"{nameof(GemOptions.EventReportForm)} is {(byte)options.EventReportForm}, which is no form of "
                + "event report. It is EventReport, AnnotatedEventReport or DiscreteVariables.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
