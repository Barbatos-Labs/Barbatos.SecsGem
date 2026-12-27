// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using System.Security.Cryptography;
using CommunityToolkit.HighPerformance.Buffers;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Gem;

// Data reports, their links and their traces, one request at a time: stream 17, and S6F27 to F30.
public sealed partial class GemEquipment
{
    // The traces, and everything in them, are read and written under this gate. No variable is read
    // under it, because reading one runs the application.
    private readonly object _reportTraceGate = new();
    private readonly Dictionary<uint, ReportTrace> _reportTraces = [];
    private readonly ConcurrentQueue<ReportTraceWork> _reportTraceDue = new();

    /// <summary>The messages about data reports and their traces, answered only when they are enabled.</summary>
    /// <remarks>
    /// <para>
    /// S17F1 to F11 define, link, unlink and delete the same reports as S2F33 and S2F35, one at a time
    /// and with a reason for a refusal. S17F5, F7 and F13 create, delete and reset a trace of whole
    /// reports, which S6F27 sends and S6F29 asks for.
    /// </para>
    /// <para>
    /// Opt-in through <c>AddGemDataReports</c>, which needs nothing registered with it. S6F27 is the
    /// equipment's to send, so it is not here.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> DataReportMessages { get; } =
    [
        (6, 29),   // Trace Report Request
        (17, 1),   // Data Report Create Request
        (17, 3),   // Data Report Delete Request
        (17, 5),   // Trace Create Request
        (17, 7),   // Trace Delete Request
        (17, 9),   // Collection Event Link Request
        (17, 11),  // Collection Event Unlink Request
        (17, 13),  // Trace Reset Request
    ];

    private SecsMessage OnReportCreate(SecsMessage request)
    {
        var code = GemReportErrors.SyntaxError;
        uint? named = null;

        if (request.Item is { IsList: true, Count: 4 } body)
        {
            named = GemItems.TryReadU4(body[1], out var id) ? id : null;

            if (named is not null
                && GemReportCodec.TryReadSource(body[2], out var source)
                && GemReportCodec.TryReadIds(body[3], out var variables))
            {
                // One lock in the model for the whole of it, so two hosts' worth of requests at once
                // cannot both find the identifier free.
                code = source.Length > 0 ? GemReportErrors.UnknownSource
                    : variables.Length == 0 ? GemReportErrors.InsufficientParameters
                    : Model.DefineReports([(id, variables)]) switch
                    {
                        GemDefineReportAcknowledgement.Accepted => GemReportErrors.None,
                        GemDefineReportAcknowledgement.ReportAlreadyDefined => GemReportErrors.DuplicateReport,
                        _ => GemReportErrors.UnknownVariable,
                    };
            }
        }

        return Answered(17, 2, "DataReportCreateAcknowledge", code, Echo(named, "RPTID"));
    }

    private SecsMessage OnReportDelete(SecsMessage request) => EachOf(
        request,
        "DataReportDeleteAcknowledge",
        "RPTID",
        () => [.. Model.DefinedReports],
        id => Model.DeleteReport(id) ? null : (GemReportErrors.UnknownReport, "Unknown data report."));

    private SecsMessage OnReportLink(SecsMessage request)
    {
        var code = GemReportErrors.SyntaxError;
        uint? named = null;
        var source = string.Empty;

        if (request.Item is { IsList: true, Count: 4 } body)
        {
            named = GemItems.TryReadU4(body[2], out var id) ? id : null;

            if (GemReportCodec.TryReadSource(body[1], out source)
                && named is not null
                && GemReportCodec.TryReadIds(body[3], out var reports))
            {
                code = source.Length > 0 ? GemReportErrors.UnknownSource
                    : reports.Length == 0 ? GemReportErrors.InsufficientParameters
                    : Model.LinkReports(id, reports);
            }
        }

        return Answered(
            17,
            10,
            "CollectionEventLinkAcknowledge",
            code,
            SecsItem.A(source).Named("EVNTSRC"),
            Echo(named, "CEID"));
    }

    private SecsMessage OnReportUnlink(SecsMessage request)
    {
        var code = GemReportErrors.SyntaxError;
        uint? eventNamed = null, reportNamed = null;
        var source = string.Empty;

        if (request.Item is { IsList: true, Count: 3 } body)
        {
            eventNamed = GemItems.TryReadU4(body[1], out var eventId) ? eventId : null;
            reportNamed = GemItems.TryReadU4(body[2], out var reportId) ? reportId : null;

            if (GemReportCodec.TryReadSource(body[0], out source) && eventNamed is not null && reportNamed is not null)
            {
                code = source.Length > 0 ? GemReportErrors.UnknownSource : Model.UnlinkReport(eventId, reportId);
            }
        }

        return Answered(
            17,
            12,
            "CollectionEventUnlinkAcknowledge",
            code,
            SecsItem.A(source).Named("EVNTSRC"),
            Echo(eventNamed, "CEID"),
            Echo(reportNamed, "RPTID"));
    }

    private SecsMessage OnReportTraceCreate(SecsMessage request)
    {
        var code = GemReportCodec.ReadTrace(request.Item, out var trace);

        if (trace is not null)
        {
            code = CreateReportTrace(trace);
        }

        uint? named = request.Item is { IsList: true, Count: > 1 } body && GemItems.TryReadU4(body[1], out var id) ? id : null;

        return Answered(17, 6, "TraceCreateAcknowledge", code, Echo(named, "TRID"));
    }

    private uint CreateReportTrace(GemReportTrace request)
    {
        if (request.StartEventSource.Length > 0 || request.StopEventSource.Length > 0)
        {
            return GemReportErrors.UnknownSource;
        }

        if (request.Period < _options.MinTracePeriod)
        {
            return GemReportErrors.PeriodOutOfRange;
        }

        if (request.TotalSamples == 0 || request.GroupSize == 0)
        {
            return GemReportErrors.InvalidParameter;
        }

        if (request.GroupSize > (request.TotalSamples ?? uint.MaxValue) || request.GroupSize > _options.MaxTraceGroupSize)
        {
            return GemReportErrors.GroupTooLarge;
        }

        if ((request.StartEventId is { } start && !Model.Events.ContainsKey(start))
            || (request.StopEventId is { } stop && !Model.Events.ContainsKey(stop)))
        {
            return GemReportErrors.UnknownEvent;
        }

        if (request.ReportIds.Count == 0)
        {
            return GemReportErrors.InsufficientParameters;
        }

        if (request.ReportIds.Distinct().Count() < request.ReportIds.Count)
        {
            return GemReportErrors.DuplicateReport;
        }

        TracedReport[] reports = [.. request.ReportIds.Select(id => new TracedReport(id, Model.VariablesForReport(id)))];

        if (reports.Any(static report => report.Variables.Count == 0))
        {
            return GemReportErrors.UnknownReport;
        }

        if (reports.Sum(static report => report.Variables.Count) > _options.MaxTraceVariables)
        {
            return GemReportErrors.TooManyReports;
        }

        lock (_reportTraceGate)
        {
            DropDeletedReports();

            if (_reportTraces.ContainsKey(request.Id))
            {
                return GemReportErrors.DuplicateTrace;
            }

            if (_reportTraces.Count >= _options.MaxTraces)
            {
                return GemReportErrors.Busy;
            }

            var trace = new ReportTrace(request, reports);

            _reportTraces[request.Id] = trace;
            Restart(trace);
        }

        _logger.LogInformation("Created {Trace}.", request);

        return GemReportErrors.None;
    }

    private SecsMessage OnReportTraceDelete(SecsMessage request) => EachOf(
        request,
        "TraceDeleteAcknowledge",
        "TRID",
        ReportTraceIds,
        id =>
        {
            lock (_reportTraceGate)
            {
                return DeleteReportTrace(id) ? null : (GemReportErrors.UnknownTrace, "Unknown trace.");
            }
        });

    private SecsMessage OnReportTraceReset(SecsMessage request) => EachOf(
        request,
        "TraceResetAcknowledge",
        "TRID",
        ReportTraceIds,
        id =>
        {
            lock (_reportTraceGate)
            {
                if (!_reportTraces.TryGetValue(id, out var trace))
                {
                    return (GemReportErrors.UnknownTrace, "Unknown trace.");
                }

                Restart(trace);
                return null;
            }
        });

    private SecsMessage OnTraceReportRequest(SecsMessage request)
    {
        TracedReport[]? reports = null;
        uint? named = request.Item is { } item && GemItems.TryReadU4(item, out var id) ? id : null;

        if (named is { } asked)
        {
            lock (_reportTraceGate)
            {
                DropDeletedReports();
                reports = _reportTraces.TryGetValue(asked, out var trace) ? trace.Reports : null;
            }
        }

        return new SecsMessage(6, 30, replyExpected: false)
        {
            Name = "TraceReportData",
            Item = SecsItem.L(
                Echo(named, "TRID"),
                SecsItem.L(reports is null ? [] : ReadSample(reports).ConvertAll(static one => one.ToItem())),
                reports is not null ? SecsItem.U4().Named("ERRCODE")
                    : GemReportCodec.ErrorCode(named is null ? GemReportErrors.SyntaxError : GemReportErrors.UnknownTrace)),
        };
    }

    /// <summary>Does one thing to each report or trace a request names, or to every one when it names none.</summary>
    /// <remarks>
    /// An entry that cannot be read is answered in its place and the others are done, so a list of one
    /// such entry is never the empty list that means every one.
    /// </remarks>
    private static SecsMessage EachOf(
        SecsMessage request,
        string name,
        string idName,
        Func<uint[]> every,
        Func<uint, (uint Code, string Text)?> act)
    {
        List<(SecsItem Id, uint Code, string Text)> faults = [];

        if (request.Item is { IsList: true, Count: 0 })
        {
            // One that went by itself in the meantime is gone, as was asked.
            foreach (var id in every())
            {
                act(id);
            }
        }
        else if (request.Item is { } body && (body.IsList || body.Count == 1))
        {
            foreach (var entry in body.IsList ? body.Items : new[] { body })
            {
                if (!GemItems.TryReadU4(entry, out var id))
                {
                    faults.Add((entry.Format.IsText() ? SecsItem.A(entry.GetString()) : SecsItem.U4(), GemReportErrors.SyntaxError, $"{idName} could not be read."));
                }
                else if (act(id) is { } fault)
                {
                    faults.Add((SecsItem.U4(id), fault.Code, fault.Text));
                }
            }
        }
        else
        {
            faults.Add((SecsItem.U4(), GemReportErrors.SyntaxError, "The message could not be read."));
        }

        return new SecsMessage(17, (byte)(request.F + 1), replyExpected: false)
        {
            Name = name,
            Item = GemReportCodec.ListResult(faults, idName),
        };
    }

    private SecsMessage Answered(byte stream, byte function, string name, uint code, params SecsItem[] echoed)
    {
        if (code != GemReportErrors.None)
        {
            _logger.LogWarning("S{S}F{F} was refused with ERRCODE {Code}.", stream, function - 1, code);
        }

        return new SecsMessage(stream, function, replyExpected: false)
        {
            Name = name,
            Item = SecsItem.L([.. echoed, GemReportCodec.ErrorCode(code)]),
        };
    }

    private static SecsItem Echo(uint? id, string name) => (id is { } read ? SecsItem.U4(read) : SecsItem.U4()).Named(name);

    // ----------------------------------------------------------------- the traces themselves

    private uint[] ReportTraceIds()
    {
        lock (_reportTraceGate)
        {
            return [.. _reportTraces.Keys];
        }
    }

    /// <summary>Takes a trace to its beginning. The gate is held.</summary>
    private void Restart(ReportTrace trace)
    {
        trace.Clear();
        trace.State = !trace.Request.IsEnabled ? ReportTraceState.Idle : ReportTraceState.Waiting;

        if (trace.State is ReportTraceState.Waiting && trace.Request.StartEventId is null)
        {
            StartSampling(trace);
        }
    }

    private void StartSampling(ReportTrace trace)
    {
        trace.State = ReportTraceState.Sampling;

        var tick = new ReportTraceWork(trace, trace.Round, IsEnd: false);

        // Only a nudge, as for S2F23: the loop takes the sample and sends it.
        trace.Timer = _timeProvider.CreateTimer(_ => Enqueue(tick), null, trace.Request.Period, trace.Request.Period);
    }

    private void Enqueue(ReportTraceWork work)
    {
        _reportTraceDue.Enqueue(work);
        _events.Writer.TryWrite(LinkEvent.TraceDue);
    }

    private bool DeleteReportTrace(uint id)
    {
        if (!_reportTraces.Remove(id, out var trace))
        {
            return false;
        }

        trace.Clear();
        _logger.LogInformation("Deleted trace {Trace} of data reports.", id);

        return true;
    }

    private void DeleteEveryReportTrace()
    {
        lock (_reportTraceGate)
        {
            foreach (var id in _reportTraces.Keys.ToArray())
            {
                DeleteReportTrace(id);
            }
        }
    }

    /// <summary>
    /// Takes reports that have been deleted out of the traces, and a trace that has none left out of
    /// the machine. The gate is held.
    /// </summary>
    /// <remarks>
    /// S2F33 and the application delete reports too, so this looks at the model and not at a message.
    /// The definition itself is compared: a report that was deleted and defined again under the same
    /// identifier is another report.
    /// </remarks>
    private void DropDeletedReports()
    {
        foreach (var trace in _reportTraces.Values.ToArray())
        {
            foreach (var report in trace.Reports.Where(report => !ReferenceEquals(Model.VariablesForReport(report.Id), report.Variables)))
            {
                _logger.LogInformation("Report {Report} is deleted, and out of trace {Trace}.", report.Id, trace.Request.Id);
                trace.Drop(report);
            }

            if (trace.Reports.Length == 0)
            {
                DeleteReportTrace(trace.Request.Id);
            }
        }
    }

    /// <summary>Starts the traces that waited for a collection event, and ends the ones it ends.</summary>
    /// <remarks>
    /// Whether the event is enabled has nothing to do with it: S2F37 is about what the host is told.
    /// </remarks>
    private void ApplyEventToTraces(uint eventId)
    {
        lock (_reportTraceGate)
        {
            foreach (var trace in _reportTraces.Values)
            {
                if (trace.State is ReportTraceState.Waiting && trace.Request.StartEventId == eventId)
                {
                    StartSampling(trace);
                }
                else if (trace.State is ReportTraceState.Sampling && trace.Request.StopEventId == eventId)
                {
                    // Samples that were due before the event are in the queue already, and are taken.
                    trace.StopTimer();
                    Enqueue(new ReportTraceWork(trace, trace.Round, IsEnd: true));
                }
            }
        }
    }

    private async ValueTask SampleReportTracesAsync(CancellationToken cancellationToken)
    {
        while (_reportTraceDue.TryDequeue(out var due))
        {
            TracedReport[] reports;

            lock (_reportTraceGate)
            {
                DropDeletedReports();
                reports = due.IsCurrent ? due.Trace.Reports : [];
            }

            if (reports.Length == 0)
            {
                continue;
            }

            var sample = due.IsEnd ? null : ReadSample(reports);
            SecsItem? group;

            lock (_reportTraceGate)
            {
                // Read while nothing was held, so the trace may have been reset or deleted since.
                DropDeletedReports();

                if (!due.IsCurrent)
                {
                    sample?.ForEach(static one => one.Values.Dispose());
                    continue;
                }

                group = due.Trace.Add(sample, due.IsEnd, out var isOver);

                if (isOver && due.Trace.Request.DeletesItself)
                {
                    DeleteReportTrace(due.Trace.Request.Id);
                }
            }

            if (group is not null)
            {
                await SendTraceReportAsync(due.Trace.Request.Id, group, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private List<ReportSample> ReadSample(TracedReport[] reports)
        => [.. reports.Select(report => new ReportSample(report, SecsItem.L(ReadVariables(report.Variables))))];

    private async ValueTask SendTraceReportAsync(uint traceId, SecsItem samples, CancellationToken cancellationToken)
    {
        using var message = new SecsMessage(6, 27, replyExpected: _options.EventReportsExpectReply)
        {
            Name = "TraceReportSend",
            Item = SecsItem.L(
                SecsItem.U4((uint)Interlocked.Increment(ref _dataId)).Named("DATAID"),
                SecsItem.U4(traceId).Named("TRID"),
                samples),
        };

        await SendOrSpoolAsync(message, cancellationToken).ConfigureAwait(false);
    }

    private enum ReportTraceState
    {
        /// <summary>Defined with <c>CEED</c> false.</summary>
        Idle,

        /// <summary>For the event that starts it.</summary>
        Waiting,
        Sampling,

        /// <summary>It has all its samples, or the event that ends it came.</summary>
        Over,
    }

    /// <summary>A report as it was defined when the trace was created.</summary>
    private sealed record TracedReport(uint Id, IReadOnlyList<uint> Variables);

    /// <summary>One report in one sample. The values are the sample's to dispose until they are sent.</summary>
    private readonly record struct ReportSample(TracedReport Report, SecsItem Values)
    {
        internal SecsItem ToItem() => SecsItem.L(SecsItem.U4(Report.Id).Named("RPTID"), Values);
    }

    /// <summary>A sample that is due, or the end of a trace. It counts for the round it was made in.</summary>
    private sealed record ReportTraceWork(ReportTrace Trace, int Round, bool IsEnd)
    {
        internal bool IsCurrent => Round == Trace.Round && Trace.State is ReportTraceState.Sampling;
    }

    private sealed class ReportTrace(GemReportTrace request, TracedReport[] reports)
    {
        private readonly List<List<ReportSample>> _group = [];
        private readonly Dictionary<uint, byte[]> _sent = [];
        private uint _taken;

        internal GemReportTrace Request { get; } = request;

        internal TracedReport[] Reports { get; private set; } = reports;

        internal ReportTraceState State { get; set; }

        /// <summary>Counts how often the trace was taken to its beginning, so that nothing due before is taken after.</summary>
        internal int Round { get; private set; }

        internal ITimer? Timer { get; set; }

        internal void StopTimer()
        {
            Timer?.Dispose();
            Timer = null;
        }

        /// <summary>Adds a sample and gives the group back when it is time to send it.</summary>
        internal SecsItem? Add(List<ReportSample>? sample, bool isEnd, out bool isOver)
        {
            if (sample is not null)
            {
                // A report may have been deleted while its values were being read.
                DropFrom(sample, one => !Reports.Contains(one.Report));
                _taken++;
                _group.Add(Request.SendsOnlyChanges ? sample.FindAll(HasChanged) : sample);
            }

            isOver = isEnd || _taken == Request.TotalSamples;

            if (isOver)
            {
                StopTimer();
                State = ReportTraceState.Over;
            }

            if (!isOver && _group.Count < Request.GroupSize)
            {
                return null;
            }

            // What is left goes although it is no whole group: nothing will ever fill it.
            var isWorthSending = _group.Exists(static one => one.Count > 0);
            var samples = _group.ConvertAll(static one => SecsItem.L(one.ConvertAll(static report => report.ToItem())));

            _group.Clear();

            return isWorthSending ? SecsItem.L(samples) : null;
        }

        /// <summary>Takes a report out of the trace, and out of the samples that have not been sent.</summary>
        internal void Drop(TracedReport report)
        {
            Reports = [.. Reports.Where(one => !ReferenceEquals(one, report))];

            foreach (var sample in _group)
            {
                DropFrom(sample, one => ReferenceEquals(one.Report, report));
            }
        }

        private static void DropFrom(List<ReportSample> sample, Predicate<ReportSample> isOut)
        {
            sample.FindAll(isOut).ForEach(static one => one.Values.Dispose());
            sample.RemoveAll(isOut);
        }

        internal void Clear()
        {
            StopTimer();
            Round++;
            State = ReportTraceState.Idle;
            _taken = 0;
            _sent.Clear();
            _group.ForEach(static sample => sample.ForEach(static one => one.Values.Dispose()));
            _group.Clear();
        }

        private bool HasChanged(ReportSample one)
        {
            // A digest and not the bytes: a report may be large, and this is kept for each.
            using var encoded = new ArrayPoolBufferWriter<byte>();
            one.Values.EncodeTo(encoded);
            var digest = SHA256.HashData(encoded.WrittenSpan);

            if (_sent.TryGetValue(one.Report.Id, out var before) && before.AsSpan().SequenceEqual(digest))
            {
                one.Values.Dispose();
                return false;
            }

            _sent[one.Report.Id] = digest;
            return true;
        }
    }
}
