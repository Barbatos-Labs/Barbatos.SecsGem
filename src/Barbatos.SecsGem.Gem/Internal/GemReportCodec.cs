// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;

namespace Barbatos.SecsGem.Gem;

/// <summary>Reads and writes the bodies of stream 17, for both ends.</summary>
internal static class GemReportCodec
{
    internal static SecsItem ErrorCode(uint code) => SecsItem.U4(code).Named("ERRCODE");

    /// <summary>S17F4, S17F8 and S17F14: whether all of it was done, and what was not.</summary>
    internal static SecsItem ListResult(List<(SecsItem Id, uint Code, string Text)> faults, string idName) => SecsItem.L(
        SecsItem.Boolean(faults.Count == 0).Named("ACKA"),
        SecsItem.L([.. faults.Select(fault => SecsItem.L(
            fault.Id.Named(idName),
            ErrorCode(fault.Code),
            SecsItem.A(fault.Text).Named("ERRTEXT")))]));

    internal static GemReportListResult? ReadListResult(SecsItem? item)
    {
        if (item is not { IsList: true, Count: 2 } || !TryReadFlag(item[0], out var isAccepted) || !item[1].IsList)
        {
            return null;
        }

        List<GemReportFault> faults = [];

        // An entry this end cannot read is still something that was not done, so it keeps its place.
        foreach (var entry in item[1].Items)
        {
            var fields = entry is { IsList: true, Count: 3 } ? entry : null;

            faults.Add(new GemReportFault(
                fields is not null && GemItems.TryReadU4(fields[0], out var id) ? id : null,
                fields is not null && fields[1].Count > 0 && TryReadErrorCode(fields[1], out var code) ? code : null,
                fields is not null ? GemItems.ReadText(fields[2]) : string.Empty));
        }

        return new GemReportListResult(isAccepted, faults);
    }

    /// <summary>Reads an ERRCODE, in which a zero-length one is no error.</summary>
    internal static bool TryReadErrorCode(SecsItem item, out uint code)
    {
        code = 0;

        return !item.IsList && !item.Format.IsText() && (item.Count == 0 || GemItems.TryReadU4(item, out code));
    }

    internal static bool TryReadFlag(SecsItem item, out bool value)
    {
        value = item is { Format: SecsFormat.Boolean, Count: 1 } && item.FirstValue<bool>();

        return item is { Format: SecsFormat.Boolean, Count: 1 };
    }

    /// <summary>Reads a data source or an event source. A zero-length item is the machine itself.</summary>
    internal static bool TryReadSource(SecsItem item, out string source)
    {
        source = GemItems.ReadText(item);

        return !item.IsList && (item.Count == 0 || item.Format.IsText());
    }

    /// <summary>Reads a list of identifiers, or one sent without the list around it.</summary>
    /// <returns><see langword="false"/> when one is not an identifier a <c>U4</c> holds, or there is neither a list nor a value.</returns>
    internal static bool TryReadIds(SecsItem item, out uint[] ids)
    {
        ids = [];

        if (item is { IsList: false, Count: not 1 })
        {
            return false;
        }

        var entries = item.IsList ? item.Items : new[] { item };
        var read = new uint[entries.Length];

        for (var i = 0; i < read.Length; i++)
        {
            if (!GemItems.TryReadU4(entries[i], out read[i]))
            {
                return false;
            }
        }

        ids = read;
        return true;
    }

    internal static SecsItem Ids(IReadOnlyList<uint> ids, string name)
        => SecsItem.L([.. ids.Select(id => SecsItem.U4(id).Named(name))]);

    internal static SecsItem Trace(GemReportTrace trace, SecsItem dataId) => SecsItem.L(
        dataId,
        SecsItem.U4(trace.Id).Named("TRID"),
        SecsItem.Boolean(trace.IsEnabled).Named("CEED"),
        Ids(trace.ReportIds, "RPTID"),
        SecsItem.F8(trace.Period.TotalSeconds).Named("TRSPER"),
        SecsItem.L(
            Optional(trace.TotalSamples, "TOTSMP"),
            SecsItem.U4(trace.GroupSize).Named("REPGSZ"),
            SecsItem.A(trace.StartEventSource).Named("EVNTSRC"),
            Optional(trace.StartEventId, "CEID"),
            SecsItem.A(trace.StopEventSource).Named("EVNTSRC"),
            Optional(trace.StopEventId, "CEID"),
            SecsItem.Boolean(trace.DeletesItself).Named("TRAUTOD"),
            SecsItem.Boolean(trace.SendsOnlyChanges).Named("RPTOC")));

    /// <summary>Reads S17F5.</summary>
    /// <returns>The code to refuse it with, or nought.</returns>
    internal static uint ReadTrace(SecsItem? body, out GemReportTrace? trace)
    {
        trace = null;

        if (body is not { IsList: true, Count: 6 }
            || !GemItems.TryReadU4(body[1], out var id)
            || !TryReadFlag(body[2], out var isEnabled)
            || !TryReadIds(body[3], out var reports)
            || !TryReadSeconds(body[4], out var seconds)
            || body[5] is not { IsList: true, Count: 0 or 8 } options)
        {
            return GemReportErrors.SyntaxError;
        }

        uint? total = null, group = null, start = null, stop = null;
        string startSource = string.Empty, stopSource = string.Empty;
        bool deletes = false, changes = false;

        // The list may be left empty, and so may each item in it. What is there has to be readable.
        if (options.Count > 0
            && !(TryReadOptional(options[0], out total)
                && TryReadOptional(options[1], out group)
                && TryReadSource(options[2], out startSource)
                && TryReadOptional(options[3], out start)
                && TryReadSource(options[4], out stopSource)
                && TryReadOptional(options[5], out stop)
                && (options[6] is { IsList: false, Count: 0 } || TryReadFlag(options[6], out deletes))
                && (options[7] is { IsList: false, Count: 0 } || TryReadFlag(options[7], out changes))))
        {
            return GemReportErrors.SyntaxError;
        }

        // Longer than any timer runs, which includes what no TimeSpan holds.
        if (!(seconds > 0 && seconds < uint.MaxValue / 1000d))
        {
            return GemReportErrors.PeriodOutOfRange;
        }

        trace = new GemReportTrace
        {
            Id = id,
            IsEnabled = isEnabled,
            ReportIds = reports,
            Period = TimeSpan.FromSeconds(seconds),
            TotalSamples = total,
            GroupSize = group ?? 1,
            StartEventSource = startSource,
            StartEventId = start,
            StopEventSource = stopSource,
            StopEventId = stop,
            DeletesItself = deletes,
            SendsOnlyChanges = changes,
        };

        return GemReportErrors.None;
    }

    private static SecsItem Optional(uint? value, string name)
        => (value is { } number ? SecsItem.U4(number) : SecsItem.U4()).Named(name);

    private static bool TryReadOptional(SecsItem item, out uint? value)
    {
        value = null;

        if (item is { IsList: false, Count: 0 })
        {
            return true;
        }

        if (!GemItems.TryReadU4(item, out var number))
        {
            return false;
        }

        value = number;
        return true;
    }

    private static bool TryReadSeconds(SecsItem item, out double seconds)
    {
        seconds = 0;

        switch (item)
        {
            case { Format: SecsFormat.F8, Count: 1 }:
                seconds = item.FirstValue<double>();
                return true;

            // By way of its digits: a tenth of a second is not a tenth once an F4 is widened.
            case { Format: SecsFormat.F4, Count: 1 }:
                seconds = double.Parse(
                    item.FirstValue<float>().ToString("R", CultureInfo.InvariantCulture),
                    CultureInfo.InvariantCulture);
                return true;

            default:
                var isNumber = GemItems.TryReadU4(item, out var whole);
                seconds = whole;
                return isNumber && !item.Format.IsText();
        }
    }
}
