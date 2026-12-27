// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics.CodeAnalysis;
using Barbatos.SecsGem.Internal;
using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ControlJobs.Internal;

/// <summary>The attributes of a control job, each written and read in the shape two manuals print.</summary>
/// <remarks>
/// Every reader answers <see langword="null"/> for a value that is not of that shape, however little of it
/// is wrong: a list with an entry left out is another job than the one the host asked for.
/// </remarks>
internal static class ControlJobAttributes
{
    internal const string Processing = "ProcessingCtrlSpec";
    internal const string Carriers = "CarrierInputSpec";
    internal const string MaterialOutput = "MtrlOutSpec";
    internal const string MaterialOutputByStatus = "MtrlOutByStatus";
    internal const string ProcessOrder = "ProcessOrderMgmt";
    internal const string StartMethod = "StartMethod";
    internal const string PauseEvent = "PauseEvent";
    internal const string DataCollectionPlan = "DataCollectionPlan";
    internal const string State = "State";
    internal const string Completion = "Completion";
    internal const string CurrentProcessJobs = "CurrentPRJob";
    internal const string ProcessJobStates = "PRJobStatusList";

    private delegate bool Reader<T>(SecsItem item, out T value);

    internal static byte[] Encode(SecsItem value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return value.IsList
            ? throw new ArgumentException("the value of a rule is not a list.", nameof(value))
            : value.ToByteArray();
    }

    // ------------------------------------------------------------------ writing

    internal static SecsItem? Write(ControlJob job, string name) => name switch
    {
        Processing => SecsItem.L([.. job.Processing.Select(static one => SecsItem.L(
            SecsItem.A(one.ProcessJobId),
            SecsItem.L([.. one.ControlRules.Select(static rule => SecsItem.L(SecsItem.A(rule.Name), rule.CreateValue()))]),
            SecsItem.L([.. one.OutputRules.Select(static rule => SecsItem.L(SecsItem.U1(rule.MaterialStatus), rule.CreateValue()))])))]),
        Carriers => SecsItem.L([.. job.Carriers.Select(static carrier => SecsItem.A(carrier))]),
        MaterialOutput => SecsItem.L([.. job.MaterialOutput.Select(static move => SecsItem.L(Slots(move.Source), Slots(move.Destination)))]),
        MaterialOutputByStatus => SecsItem.L([.. job.MaterialOutputByStatus.Select(static output
            => SecsItem.L(SecsItem.U1(output.MaterialStatus), Slots(output.Destination)))]),
        ProcessOrder => SecsItem.U1((byte)job.ProcessOrder),
        StartMethod => SecsItem.Boolean(job.StartMethod is ControlJobStartMethod.Automatic),
        PauseEvent => SecsItem.L([.. job.PauseEventIds.Select(static id => SecsItem.U4(id))]),
        DataCollectionPlan => SecsItem.A(job.DataCollectionPlan),
        State => SecsItem.U1((byte)job.State),

        // This library's own, and so a word: a number would read as a code somebody had printed. A job
        // that has not ended has a zero-length one.
        Completion => SecsItem.A(job.Completion?.ToString()),
        _ => null,
    };

    /// <summary>The two attributes about the process jobs, for a machine that says what becomes of them.</summary>
    internal static SecsItem? Write(ControlJob job, string name, Func<string, ControlJobProcessStatus?> status) => name switch
    {
        CurrentProcessJobs => SecsItem.L([.. Managed(job, status)
            .Where(static one => one.Status.IsActive)
            .Select(static one => SecsItem.A(one.ProcessJobId))]),
        ProcessJobStates => SecsItem.L([.. Managed(job, status)
            .Select(static one => SecsItem.L(SecsItem.A(one.ProcessJobId), SecsItem.U1(one.Status.State)))]),
        _ => Write(job, name),
    };

    /// <summary>The process jobs that are the control job's, in its order.</summary>
    /// <remarks>
    /// One that the machine does not have is left out. So is one that a finished control job let go of before
    /// it was over: it may be running by now, and for somebody else.
    /// </remarks>
    private static IEnumerable<(string ProcessJobId, ControlJobProcessStatus Status)> Managed(
        ControlJob job,
        Func<string, ControlJobProcessStatus?> status)
    {
        foreach (var processJobId in job.Processing.Select(static one => one.ProcessJobId))
        {
            if (status(processJobId) is { } found && (found.IsFinished || !job.IsFinished))
            {
                yield return (processJobId, found);
            }
        }
    }

    private static SecsItem Slots(ControlJobSlots? slots)
        => slots is null
            ? SecsItem.L()
            : SecsItem.L(
                SecsItem.A(slots.CarrierId),
                SecsItem.L([.. slots.Slots.Select(static slot => SecsItem.U1(slot))]));

    // ------------------------------------------------------------------ reading

    /// <summary>Reads what a host sent, or names the first attribute that could not be read.</summary>
    internal static bool TryRead(
        IReadOnlyList<ObjectAttribute> attributes,
        [NotNullWhen(true)] out ControlJobProperties? properties,
        [NotNullWhen(false)] out string? unreadable)
    {
        List<ControlJobProcessing>? processing = null;
        List<string>? carriers = null;
        List<ControlJobMaterialMove>? moves = null;
        List<ControlJobStatusOutput>? outputs = null;
        List<uint>? pauseEventIds = null;
        ControlJobProcessOrder? processOrder = null;
        ControlJobStartMethod? startMethod = null;
        string? plan = null;

        foreach (var (name, value) in attributes.Select(static one => (one.Name, one.Value)))
        {
            var read = name switch
            {
                // A control job runs at least one process job.
                Processing => (processing = List<ControlJobProcessing>(value, TryReadProcessing)) is { Count: > 0 },
                Carriers => (carriers = List<string>(value, TryReadName)) is not null,
                MaterialOutput => (moves = List<ControlJobMaterialMove>(value, TryReadMove)) is not null,
                MaterialOutputByStatus => (outputs = List<ControlJobStatusOutput>(value, TryReadOutput)) is not null,
                PauseEvent => (pauseEventIds = List<uint>(value, TryReadEvent)) is not null,
                ProcessOrder => (processOrder = ReadOrder(value)) is not null,
                StartMethod => (startMethod = ReadStartMethod(value)) is not null,
                _ => (plan = ReadPlan(value)) is not null,
            };

            if (!read)
            {
                properties = null;
                unreadable = name;
                return false;
            }
        }

        unreadable = null;
        properties = new ControlJobProperties
        {
            Processing = processing,
            Carriers = carriers,
            StartMethod = startMethod,
            ProcessOrder = processOrder,
            MaterialOutput = moves,
            MaterialOutputByStatus = outputs,
            PauseEventIds = pauseEventIds,
            DataCollectionPlan = plan,
        };

        return true;
    }

    /// <summary>Reads a list of n as n, or not at all.</summary>
    private static List<T>? List<T>(SecsItem item, Reader<T> read)
    {
        if (!item.IsList)
        {
            return null;
        }

        List<T> values = new(item.Count);

        foreach (var entry in item.Items)
        {
            if (!read(entry, out var value))
            {
                return null;
            }

            values.Add(value);
        }

        return values;
    }

    private static bool TryReadProcessing(SecsItem item, out ControlJobProcessing value)
    {
        value = null!;

        if (item is not { IsList: true, Count: 3 }
            || !TryReadName(item.Items[0], out var processJobId)
            || List<ControlJobControlRule>(item.Items[1], TryReadControlRule) is not { } controlRules
            || List<ControlJobOutputRule>(item.Items[2], TryReadOutputRule) is not { } outputRules)
        {
            return false;
        }

        value = new ControlJobProcessing(processJobId, controlRules, outputRules);
        return true;
    }

    private static bool TryReadControlRule(SecsItem item, out ControlJobControlRule value)
    {
        value = null!;

        if (item is not { IsList: true, Count: 2 } || !TryReadName(item.Items[0], out var name) || item.Items[1].IsList)
        {
            return false;
        }

        value = ControlJobControlRule.Of(name, item.Items[1]);
        return true;
    }

    private static bool TryReadOutputRule(SecsItem item, out ControlJobOutputRule value)
    {
        value = null!;

        if (item is not { IsList: true, Count: 2 } || !TryReadByte(item.Items[0], out var status) || item.Items[1].IsList)
        {
            return false;
        }

        value = ControlJobOutputRule.Of(status, item.Items[1]);
        return true;
    }

    private static bool TryReadMove(SecsItem item, out ControlJobMaterialMove value)
    {
        value = null!;

        if (item is not { IsList: true, Count: 2 }
            || !TryReadSlots(item.Items[0], out var source)
            || !TryReadSlots(item.Items[1], out var destination))
        {
            return false;
        }

        value = new ControlJobMaterialMove(source, destination);
        return true;
    }

    private static bool TryReadOutput(SecsItem item, out ControlJobStatusOutput value)
    {
        value = null!;

        if (item is not { IsList: true, Count: 2 }
            || !TryReadByte(item.Items[0], out var status)
            || !TryReadSlots(item.Items[1], out var destination))
        {
            return false;
        }

        value = new ControlJobStatusOutput(status, destination);
        return true;
    }

    /// <summary>Reads a carrier and its slots, or the empty list that names none.</summary>
    private static bool TryReadSlots(SecsItem item, out ControlJobSlots? value)
    {
        value = null;

        if (item is { IsList: true, Count: 0 })
        {
            return true;
        }

        if (item is not { IsList: true, Count: 2 }
            || !TryReadName(item.Items[0], out var carrierId)
            || List<byte>(item.Items[1], TryReadByte) is not { } slots)
        {
            return false;
        }

        value = new ControlJobSlots(carrierId, slots);
        return true;
    }

    /// <summary>Reads the name of something, which is never empty.</summary>
    private static bool TryReadName(SecsItem item, out string value)
    {
        value = item.Format.IsText() && item.Count > 0 ? item.GetString().TrimEnd() : string.Empty;

        return value.Length > 0;
    }

    private static bool TryReadByte(SecsItem item, out byte value)
    {
        var read = ServiceReplyItems.TryReadUnsigned(item, byte.MaxValue, out var number);

        value = (byte)number;
        return read;
    }

    private static bool TryReadEvent(SecsItem item, out uint value)
    {
        var read = ServiceReplyItems.TryReadUnsigned(item, uint.MaxValue, out var number);

        value = (uint)number;
        return read;
    }

    /// <summary>Reads one code. Whether there is such an order is the manager's to say.</summary>
    private static ControlJobProcessOrder? ReadOrder(SecsItem item)
        => TryReadByte(item, out var code) ? (ControlJobProcessOrder)code : null;

    private static ControlJobStartMethod? ReadStartMethod(SecsItem item)
        => ServiceReplyItems.TryReadFlag(item, out var isAutomatic)
            ? isAutomatic ? ControlJobStartMethod.Automatic : ControlJobStartMethod.HostInitiated
            : null;

    /// <summary>Reads the plan. A zero-length item is no plan, and is said.</summary>
    private static string? ReadPlan(SecsItem item)
        => item.Count == 0 ? string.Empty : item.Format.IsText() ? item.GetString().TrimEnd() : null;
}
