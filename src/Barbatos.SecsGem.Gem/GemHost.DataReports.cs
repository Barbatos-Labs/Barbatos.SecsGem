// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Microsoft.Extensions.Logging;
using static Barbatos.SecsGem.Gem.Internal.GemReplies;

namespace Barbatos.SecsGem.Gem;

// Data reports, their links and their traces, one request at a time: stream 17, and S6F27 to F30.
public sealed partial class GemHost
{
    /// <summary>Raised when samples of a trace of reports arrive - S6F27.</summary>
    /// <remarks>
    /// <para>
    /// The trace is one <see cref="CreateTraceAsync"/> asked for. <see cref="TraceDataReceived"/> is for
    /// the other kind.
    /// </para>
    /// <para>
    /// S6F28 names the trace and has no code, so a handler cannot refuse a group. For the same reason a
    /// group this end could not read whole is logged and not raised, and the machine is not told.
    /// </para>
    /// </remarks>
    public event EventHandler<GemTraceReportEventArgs>? TraceReportReceived;

    /// <summary>Defines one report - S17F1.</summary>
    /// <param name="reportId">RPTID.</param>
    /// <param name="variableIds">The VIDs, in the order they are to be sent.</param>
    /// <param name="dataSource">DATASRC, whose variables they are. Empty is the machine itself.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was done, and the code when it was not.</returns>
    /// <remarks>
    /// <see cref="DefineReportsAsync"/> does several at once, all or none, and says less about why not.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="variableIds"/> or <paramref name="dataSource"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The answer could not be read, or was about another report.</exception>
    public ValueTask<GemReportResult> CreateReportAsync(
        uint reportId,
        IReadOnlyList<uint> variableIds,
        string dataSource = "",
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(variableIds);
        ArgumentNullException.ThrowIfNull(dataSource);

        return AskOneAsync(
            1,
            "DataReportCreateRequest",
            SecsItem.L(
                NextDataId(),
                SecsItem.U4(reportId).Named("RPTID"),
                SecsItem.A(dataSource).Named("DATASRC"),
                GemReportCodec.Ids(variableIds, "VID")),
            cancellationToken,
            Name(reportId));
    }

    /// <summary>Deletes reports - S17F3.</summary>
    /// <param name="reportIds">The RPTIDs. <strong>An empty list is every report the machine has.</strong></param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether all of it was done, and what was not.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="reportIds"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The answer could not be read.</exception>
    public ValueTask<GemReportListResult> DeleteReportsAsync(
        IReadOnlyList<uint> reportIds,
        CancellationToken cancellationToken = default)
        => AskEachAsync(3, "DataReportDeleteRequest", reportIds, "RPTID", cancellationToken);

    /// <summary>Links reports to a collection event, beside those it has - S17F9.</summary>
    /// <param name="eventId">CEID.</param>
    /// <param name="reportIds">The RPTIDs.</param>
    /// <param name="eventSource">EVNTSRC, whose event it is. Empty is the machine itself.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was done, and the code when it was not.</returns>
    /// <remarks>
    /// <see cref="LinkEventsAsync"/> says what all the reports of an event are, and is refused where the
    /// event has some.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="reportIds"/> or <paramref name="eventSource"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The answer could not be read, or was about another event.</exception>
    public ValueTask<GemReportResult> LinkReportsAsync(
        uint eventId,
        IReadOnlyList<uint> reportIds,
        string eventSource = "",
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reportIds);
        ArgumentNullException.ThrowIfNull(eventSource);

        return AskOneAsync(
            9,
            "CollectionEventLinkRequest",
            SecsItem.L(
                NextDataId(),
                SecsItem.A(eventSource).Named("EVNTSRC"),
                SecsItem.U4(eventId).Named("CEID"),
                GemReportCodec.Ids(reportIds, "RPTID")),
            cancellationToken,
            eventSource,
            Name(eventId));
    }

    /// <summary>Takes one report away from a collection event - S17F11.</summary>
    /// <param name="eventId">CEID.</param>
    /// <param name="reportId">RPTID.</param>
    /// <param name="eventSource">EVNTSRC, whose event it is. Empty is the machine itself.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was done, and the code when it was not.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="eventSource"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The answer could not be read, or was about another link.</exception>
    public ValueTask<GemReportResult> UnlinkReportAsync(
        uint eventId,
        uint reportId,
        string eventSource = "",
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventSource);

        return AskOneAsync(
            11,
            "CollectionEventUnlinkRequest",
            SecsItem.L(
                SecsItem.A(eventSource).Named("EVNTSRC"),
                SecsItem.U4(eventId).Named("CEID"),
                SecsItem.U4(reportId).Named("RPTID")),
            cancellationToken,
            eventSource,
            Name(eventId),
            Name(reportId));
    }

    /// <summary>Creates a trace of reports - S17F5.</summary>
    /// <param name="trace">What to sample, how often, and when to begin and end.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was done, and the code when it was not.</returns>
    /// <remarks>
    /// The samples arrive on <see cref="TraceReportReceived"/>. A <c>TRID</c> in use is refused, where
    /// <see cref="StartTraceAsync"/> replaces the trace that has it.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="trace"/>, or something in it, is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The answer could not be read, or was about another trace.</exception>
    public ValueTask<GemReportResult> CreateTraceAsync(GemReportTrace trace, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(trace);
        ArgumentNullException.ThrowIfNull(trace.ReportIds, nameof(trace));
        ArgumentNullException.ThrowIfNull(trace.StartEventSource, nameof(trace));
        ArgumentNullException.ThrowIfNull(trace.StopEventSource, nameof(trace));

        return AskOneAsync(
            5,
            "TraceCreateRequest",
            GemReportCodec.Trace(trace, NextDataId()),
            cancellationToken,
            Name(trace.Id));
    }

    /// <summary>Deletes traces of reports - S17F7.</summary>
    /// <param name="traceIds">
    /// The TRIDs. <strong>An empty list is every one</strong>, which one public source recommends because no
    /// message lists them. S2F23's traces are not touched.
    /// </param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether all of it was done, and what was not.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="traceIds"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The answer could not be read.</exception>
    public ValueTask<GemReportListResult> DeleteTracesAsync(
        IReadOnlyList<uint> traceIds,
        CancellationToken cancellationToken = default)
        => AskEachAsync(7, "TraceDeleteRequest", traceIds, "TRID", cancellationToken);

    /// <summary>Takes traces of reports back to their beginning - S17F13.</summary>
    /// <param name="traceIds">The TRIDs. <strong>An empty list is every one.</strong></param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether all of it was done, and what was not.</returns>
    /// <remarks>
    /// What a trace that has ended needs to run again. This library's equipment drops samples it has not
    /// sent, counts from nought, and waits for the event that starts the trace if there is one.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="traceIds"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The answer could not be read.</exception>
    public ValueTask<GemReportListResult> ResetTracesAsync(
        IReadOnlyList<uint> traceIds,
        CancellationToken cancellationToken = default)
        => AskEachAsync(13, "TraceResetRequest", traceIds, "TRID", cancellationToken);

    /// <summary>Asks what the reports of a trace say now - S6F29.</summary>
    /// <param name="traceId">TRID, of a trace of reports.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>S6F30. <strong>The caller owns it</strong> and must dispose it. <see cref="ReadTraceReport"/> reads it.</returns>
    /// <exception cref="SecsException">The answer was about another trace.</exception>
    public async ValueTask<SecsMessage> RequestTraceReportAsync(uint traceId, CancellationToken cancellationToken = default)
    {
        var reply = await RequestAsync(
            new SecsMessage(6, 29, replyExpected: true)
            {
                Name = "TraceReportRequest",
                Item = SecsItem.U4(traceId).Named("TRID"),
            },
            cancellationToken).ConfigureAwait(false);

        if (reply.Item is { IsList: true, Count: 3 } body && !GemItems.IsNamed(body[0], Name(traceId)))
        {
            reply.Dispose();
            throw new SecsException($"S6F30 was not about trace {traceId}.");
        }

        return reply;
    }

    /// <summary>Reads what S6F30 carried.</summary>
    /// <param name="reply">The reply from <see cref="RequestTraceReportAsync"/>, which has to outlive what this returns.</param>
    /// <returns>The reports, and the code when there was an error.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="reply"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply was not a TRID, reports and an ERRCODE.</exception>
    public static GemReceivedTraceReport ReadTraceReport(SecsMessage reply)
    {
        ArgumentNullException.ThrowIfNull(reply);

        return reply.Item is { IsList: true, Count: 3 } body
            && TryReadReports(body[1], annotated: false, out var reports)
            && GemReportCodec.TryReadErrorCode(body[2], out var code)
                ? new GemReceivedTraceReport(reports, code)
                : throw Unlisted(reply, "a TRID, reports and an ERRCODE");
    }

    private SecsMessage OnTraceReport(SecsMessage request)
    {
        uint? named = null;
        List<IReadOnlyList<GemReceivedReport>>? samples = null;

        if (request.Item is { IsList: true, Count: 3 } body)
        {
            named = GemItems.TryReadU4(body[1], out var traceId) ? traceId : null;

            if (named is not null && GemItems.TryReadU4(body[0], out var dataId) && TryReadSamples(body[2], out samples))
            {
                TraceReportReceived?.Invoke(this, new GemTraceReportEventArgs(dataId, traceId, samples));
            }
        }

        if (samples is null)
        {
            _logger.LogWarning("S6F27 arrived without a DATAID, a TRID and samples this host could read, so nothing was raised.");
        }

        return new SecsMessage(6, 28, replyExpected: false)
        {
            Name = "TraceReportAcknowledge",
            Item = (named is { } id ? SecsItem.U4(id) : SecsItem.U4()).Named("TRID"),
        };
    }

    private static bool TryReadSamples(SecsItem item, [NotNullWhen(true)] out List<IReadOnlyList<GemReceivedReport>>? samples)
    {
        samples = null;

        if (!item.IsList)
        {
            return false;
        }

        List<IReadOnlyList<GemReceivedReport>> read = new(item.Count);

        foreach (var entry in item.Items)
        {
            if (!TryReadReports(entry, annotated: false, out var reports))
            {
                return false;
            }

            read.Add(reports);
        }

        samples = read;
        return true;
    }

    /// <summary>Sends a request about one thing, whose answer is what it was asked about and an ERRCODE.</summary>
    private async ValueTask<GemReportResult> AskOneAsync(
        byte function,
        string name,
        SecsItem body,
        CancellationToken cancellationToken,
        params string[] asked)
    {
        using var reply = await RequestAsync(
            new SecsMessage(17, function, replyExpected: true) { Name = name, Item = body },
            cancellationToken).ConfigureAwait(false);

        if (reply.Item is not { IsList: true } answer
            || answer.Count != asked.Length + 1
            || !GemReportCodec.TryReadErrorCode(answer[asked.Length], out var code))
        {
            throw Unlisted(reply, "what it was asked about and an ERRCODE");
        }

        for (var i = 0; i < asked.Length; i++)
        {
            if (!GemItems.IsNamed(answer[i], asked[i]))
            {
                throw new SecsException($"S17F{reply.F} was not about '{asked[i]}'.");
            }
        }

        return new GemReportResult(code);
    }

    private async ValueTask<GemReportListResult> AskEachAsync(
        byte function,
        string name,
        IReadOnlyList<uint> ids,
        string idName,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ids);

        using var reply = await RequestAsync(
            new SecsMessage(17, function, replyExpected: true) { Name = name, Item = GemReportCodec.Ids(ids, idName) },
            cancellationToken).ConfigureAwait(false);

        return GemReportCodec.ReadListResult(reply.Item) ?? throw Unlisted(reply, "an ACKA and a list of errors");
    }

    private static string Name(uint id) => id.ToString(CultureInfo.InvariantCulture);
}
