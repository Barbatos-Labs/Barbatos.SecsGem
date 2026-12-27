// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;

namespace Barbatos.SecsGem.Gem;

/// <summary>The <c>ERRCODE</c>s that answer a request about data reports and their traces.</summary>
/// <remarks>
/// <para>
/// Numbers from the item's one table, which streams 3, 5, 14, 15 and 16 answer from as well. 29 to 37
/// are there for these messages and nothing else. A machine's own run from 64 to 32767, so a code is
/// a number here and not an enum.
/// </para>
/// </remarks>
public static class GemReportErrors
{
    /// <summary>No error.</summary>
    public const uint None = 0;

    /// <summary>The data source or event source is not one the machine has.</summary>
    public const uint UnknownSource = 1;

    /// <summary>A variable the machine does not have.</summary>
    /// <remarks>
    /// The table's words are "unknown attribute name". It has no code of its own for a <c>VID</c>, and
    /// this is what this library's equipment answers.
    /// </remarks>
    public const uint UnknownVariable = 4;

    /// <summary>The request, or an entry of it, could not be read.</summary>
    public const uint SyntaxError = 8;

    /// <summary>Something the request needs was not in it.</summary>
    public const uint InsufficientParameters = 13;

    /// <summary>As many traces as the machine allows are defined.</summary>
    public const uint Busy = 15;

    /// <summary>A collection event the machine does not have.</summary>
    public const uint UnknownEvent = 29;

    /// <summary>A report with that <c>RPTID</c> is there already, or is linked to the event already.</summary>
    public const uint DuplicateReport = 30;

    /// <summary>A report nobody has defined.</summary>
    public const uint UnknownReport = 31;

    /// <summary>The report is not linked to the event.</summary>
    public const uint ReportNotLinked = 32;

    /// <summary>A trace nobody has defined.</summary>
    public const uint UnknownTrace = 33;

    /// <summary>A trace with that <c>TRID</c> is there already.</summary>
    public const uint DuplicateTrace = 34;

    /// <summary>More data than the machine will sample in one trace.</summary>
    public const uint TooManyReports = 35;

    /// <summary>The machine cannot sample at that period.</summary>
    public const uint PeriodOutOfRange = 36;

    /// <summary>More samples in one message than the machine will hold, or than the trace has.</summary>
    public const uint GroupTooLarge = 37;

    /// <summary>A value that cannot be meant, such as a trace of no samples.</summary>
    public const uint InvalidParameter = 47;
}

/// <summary>What a machine answered about one report, trace or link.</summary>
public sealed class GemReportResult
{
    internal GemReportResult(uint errorCode) => ErrorCode = errorCode;

    /// <summary>Gets a value indicating whether the machine did as it was asked.</summary>
    public bool IsSuccessful => ErrorCode == GemReportErrors.None;

    /// <summary>Gets <c>ERRCODE</c>. <see cref="GemReportErrors"/> names the ones to expect.</summary>
    /// <remarks>
    /// A zero-length one is nought. S6F30 is printed with that meaning, and the other messages of the
    /// family are read the same way.
    /// </remarks>
    public uint ErrorCode { get; }

    /// <summary>Returns whether it was done, and the code when it was not.</summary>
    /// <returns>For example <c>refused: 31</c>.</returns>
    public override string ToString()
        => IsSuccessful ? "done" : string.Create(CultureInfo.InvariantCulture, $"refused: {ErrorCode}");
}

/// <summary>One report or trace that a request about several was not done for.</summary>
public sealed class GemReportFault
{
    internal GemReportFault(uint? id, uint? errorCode, string errorText)
    {
        Id = id;
        ErrorCode = errorCode;
        ErrorText = errorText;
    }

    /// <summary>Gets the <c>RPTID</c> or <c>TRID</c>, or <see langword="null"/> when the machine named none this end can read.</summary>
    public uint? Id { get; }

    /// <summary>Gets <c>ERRCODE</c>, or <see langword="null"/> when there was none this end can read.</summary>
    public uint? ErrorCode { get; }

    /// <summary>Gets <c>ERRTEXT</c>. Empty for none.</summary>
    public string ErrorText { get; }

    /// <summary>Returns which one, and why.</summary>
    /// <returns>For example <c>7: 33 Unknown trace.</c>.</returns>
    public override string ToString()
        => $"{Text(Id, "unnamed")}: {Text(ErrorCode, "no code")} {ErrorText}".TrimEnd();

    private static string Text(uint? number, string none) => number?.ToString(CultureInfo.InvariantCulture) ?? none;
}

/// <summary>What a machine answered about several reports or traces.</summary>
/// <remarks>
/// This library's equipment does what it can: what is not in <see cref="Faults"/> was done, even
/// where <see cref="IsAccepted"/> is <see langword="false"/>. No public source says whether every
/// machine does.
/// </remarks>
public sealed class GemReportListResult
{
    internal GemReportListResult(bool isAccepted, IReadOnlyList<GemReportFault> faults)
    {
        IsAccepted = isAccepted;
        Faults = faults;
    }

    /// <summary>Gets <c>ACKA</c>.</summary>
    public bool IsAccepted { get; }

    /// <summary>Gets what went wrong, one entry for each the machine sent.</summary>
    public IReadOnlyList<GemReportFault> Faults { get; }

    /// <summary>Returns whether it was accepted, and every fault.</summary>
    /// <returns>For example <c>refused: 7: 33 Unknown trace.</c>.</returns>
    public override string ToString()
        => Faults.Count == 0
            ? IsAccepted ? "accepted" : "refused"
            : $"{(IsAccepted ? "accepted" : "refused")}: {string.Join("; ", Faults)}";
}

/// <summary>A trace of whole reports, as S17F5 asks for one.</summary>
/// <remarks>
/// <para>
/// <see cref="GemTraceRequest"/> names status variables and its data comes back as one long list. This
/// names reports that are defined already, its data comes back divided into samples and reports, and it
/// can wait for one collection event and end at another.
/// </para>
/// <para>
/// The two kinds have nothing to do with each other: a <c>TRID</c> may be used once for each, and
/// S2F61 lists the other kind only.
/// </para>
/// </remarks>
public sealed class GemReportTrace
{
    /// <summary>Gets <c>TRID</c>.</summary>
    public required uint Id { get; init; }

    /// <summary>Gets the <c>RPTID</c>s to sample, in the order they are sent.</summary>
    public required IReadOnlyList<uint> ReportIds { get; init; }

    /// <summary>Gets <c>TRSPER</c>, the time from one sample to the next. It travels as seconds.</summary>
    public required TimeSpan Period { get; init; }

    /// <summary>Gets <c>TOTSMP</c>, how many samples to take, or <see langword="null"/> to go on until something ends the trace.</summary>
    public uint? TotalSamples { get; init; }

    /// <summary>Gets <c>REPGSZ</c>, how many samples travel in one message.</summary>
    public uint GroupSize { get; init; } = 1;

    /// <summary>Gets the collection event that starts the sampling, or <see langword="null"/> to start at once.</summary>
    public uint? StartEventId { get; init; }

    /// <summary>Gets the collection event that ends it, or <see langword="null"/> for none.</summary>
    public uint? StopEventId { get; init; }

    /// <summary>Gets the event source of <see cref="StartEventId"/>. Empty is the machine itself.</summary>
    public string StartEventSource { get; init; } = string.Empty;

    /// <summary>Gets the event source of <see cref="StopEventId"/>. Empty is the machine itself.</summary>
    public string StopEventSource { get; init; } = string.Empty;

    /// <summary>Gets a value indicating whether the machine deletes the trace once it has ended - <c>TRAUTOD</c>.</summary>
    public bool DeletesItself { get; init; }

    /// <summary>Gets a value indicating whether only what has changed is sent - <c>RPTOC</c>.</summary>
    /// <remarks>
    /// This library's equipment leaves a report out of a sample when every value in it is what it was,
    /// keeps the sample's place, and sends no message in which nothing has changed.
    /// </remarks>
    public bool SendsOnlyChanges { get; init; }

    /// <summary>Gets a value indicating whether the trace is to run - <c>CEED</c>.</summary>
    /// <remarks>
    /// One that is not is defined and does nothing, and S6F29 can ask for its data. No message turns it
    /// on afterwards: delete it and create it again.
    /// </remarks>
    public bool IsEnabled { get; init; } = true;

    /// <summary>Returns the identifier and what it samples.</summary>
    /// <returns>For example <c>trace 1: 2 report(s) every 00:00:01, 60 samples in groups of 10</c>.</returns>
    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture,
        $"trace {Id}: {ReportIds.Count} report(s) every {Period}, {TotalSamples?.ToString(CultureInfo.InvariantCulture) ?? "any number of"} samples in groups of {GroupSize}");
}

/// <summary>What a trace has to say now - S6F30.</summary>
/// <remarks>The values are views into the reply, which the caller owns.</remarks>
public sealed class GemReceivedTraceReport
{
    internal GemReceivedTraceReport(IReadOnlyList<GemReceivedReport> reports, uint errorCode)
    {
        Reports = reports;
        ErrorCode = errorCode;
    }

    /// <summary>Gets the reports of the trace, with the values they have now.</summary>
    public IReadOnlyList<GemReceivedReport> Reports { get; }

    /// <summary>Gets <c>ERRCODE</c>, which is nought for none. <see cref="GemReportErrors"/> names the ones to expect.</summary>
    public uint ErrorCode { get; }

    /// <summary>Returns how many reports there are, or the code.</summary>
    /// <returns>For example <c>2 report(s)</c>.</returns>
    public override string ToString()
        => string.Create(CultureInfo.InvariantCulture, $"{Reports.Count} report(s){(ErrorCode == 0 ? "" : $", error {ErrorCode}")}");
}

/// <summary>A group of samples of a trace of reports - S6F27.</summary>
/// <remarks>
/// <strong><see cref="Samples"/> is alive only while the handler runs</strong>, like the values of an
/// event report. Read what you are keeping, and keep the value and not the item.
/// </remarks>
public sealed class GemTraceReportEventArgs : EventArgs
{
    internal GemTraceReportEventArgs(uint dataId, uint traceId, IReadOnlyList<IReadOnlyList<GemReceivedReport>> samples)
    {
        DataId = dataId;
        TraceId = traceId;
        Samples = samples;
    }

    /// <summary>Gets <c>DATAID</c>.</summary>
    public uint DataId { get; }

    /// <summary>Gets <c>TRID</c>, the trace this group belongs to.</summary>
    public uint TraceId { get; }

    /// <summary>Gets the samples in the order they were taken, each the reports that were in it. Valid only inside the handler.</summary>
    /// <remarks>
    /// A sample with nothing in it is one in which nothing had changed, from a trace that
    /// <see cref="GemReportTrace.SendsOnlyChanges"/>.
    /// </remarks>
    public IReadOnlyList<IReadOnlyList<GemReceivedReport>> Samples { get; }

    /// <summary>Returns the trace and how many samples arrived.</summary>
    /// <returns>For example <c>trace 1: 10 sample(s)</c>.</returns>
    public override string ToString()
        => string.Create(CultureInfo.InvariantCulture, $"trace {TraceId}: {Samples.Count} sample(s)");
}
