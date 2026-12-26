// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGem.Internal;
using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ProcessJobs;

/// <summary>The bodies of stream 16.</summary>
/// <remarks>
/// Every nesting here is the catalogue's row, and the tests hold each message against it. A reader takes
/// a body whole or not at all, because a job that is missing one of its slots is another job.
/// </remarks>
internal static class ProcessJobCodec
{
    private const string TimeFormat = "yyyyMMddHHmmssff";

    private static readonly string[] TimeFormats =
    [
        TimeFormat,
        "yyyyMMddHHmmss",
        "yyMMddHHmmss",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK",
    ];

    // ------------------------------------------------------------- the definition

    /// <summary>Writes S16F3, which lists material by name and never by slot.</summary>
    internal static SecsItem CreateBody(uint dataId, ProcessJobDefinition definition)
        => SecsItem.L(
            DataId(dataId),
            MaterialFormat(definition.Material),
            SecsItem.L([.. Names(definition.Material).Select(static name => SecsItem.A(name).Named("MID"))]),
            Recipe(definition),
            StartMethod(definition.StartsAutomatically));

    /// <summary>Writes S16F11.</summary>
    internal static SecsItem CreateEnhancedBody(uint dataId, ProcessJobDefinition definition)
        => SecsItem.L([DataId(dataId), .. JobItems(definition)]);

    /// <summary>Writes S16F15.</summary>
    internal static SecsItem CreateAllBody(uint dataId, IReadOnlyList<ProcessJobDefinition> definitions)
        => SecsItem.L(
            DataId(dataId),
            SecsItem.L([.. definitions.Select(static definition => SecsItem.L(JobItems(definition)))]));

    /// <summary>Reads S16F3.</summary>
    internal static ProcessJobDefinition? TryReadCreate(SecsItem? body)
        => body is { IsList: true, Count: 5 }
            && TryReadMaterial(body.Items[1], body.Items[2], byName: true) is { } material
            && TryReadRecipe(body.Items[3], out var recipe)
            && ServiceReplyItems.TryReadFlag(body.Items[4], out var startsAutomatically)
                ? Definition(null, material, recipe, startsAutomatically, [])
                : null;

    /// <summary>Reads one job: the six items S16F15 lists, which S16F11 has after its first.</summary>
    /// <param name="body">The list they are in.</param>
    /// <param name="first">Where in it they begin. They run to its end.</param>
    internal static ProcessJobDefinition? TryReadJob(SecsItem? body, int first)
        => body is { IsList: true }
            && body.Count == first + 6
            && TryReadText(body.Items[first], out var processJobId)
            && TryReadMaterial(body.Items[first + 1], body.Items[first + 2], byName: false) is { } material
            && TryReadRecipe(body.Items[first + 3], out var recipe)
            && ServiceReplyItems.TryReadFlag(body.Items[first + 4], out var startsAutomatically)
            && TryReadNumbers(body.Items[first + 5]) is { } pauseEventIds
                ? Definition(processJobId, material, recipe, startsAutomatically, pauseEventIds)
                : null;

    private static ProcessJobDefinition Definition(
        string? processJobId,
        ProcessJobMaterial material,
        (ProcessJobRecipeMethod Method, string Id, List<ProcessJobParameter> Parameters) recipe,
        bool startsAutomatically,
        List<uint> pauseEventIds) => new()
    {
        ProcessJobId = processJobId,
        Material = material,
        RecipeId = recipe.Id,
        RecipeMethod = recipe.Method,
        Parameters = recipe.Parameters,
        StartsAutomatically = startsAutomatically,
        PauseEventIds = pauseEventIds,
    };

    private static SecsItem[] JobItems(ProcessJobDefinition definition) =>
    [
        SecsItem.A(definition.ProcessJobId ?? string.Empty).Named("PRJOBID"),
        MaterialFormat(definition.Material),
        MaterialList(definition.Material),
        Recipe(definition),
        StartMethod(definition.StartsAutomatically),
        SecsItem.L([.. definition.PauseEventIds.Select(static id => SecsItem.U4(id))]).Named("PRPAUSEEVENT"),
    ];

    /// <summary>Writes the material: each carrier with its slots, or each piece by name.</summary>
    internal static SecsItem MaterialList(ProcessJobMaterial material)
        => material.Format is ProcessJobMaterialFormat.Carriers
            ? SecsItem.L([.. material.Carriers.Select(static carrier => SecsItem.L(
                SecsItem.A(carrier.CarrierId).Named("CARRIERID"),
                SecsItem.L([.. carrier.Slots.Select(static slot => SecsItem.U1(slot).Named("SLOTID"))])))])
            : SecsItem.L([.. material.MaterialIds.Select(static name => SecsItem.A(name).Named("MID"))]);

    private static IEnumerable<string> Names(ProcessJobMaterial material)
        => material.Format is ProcessJobMaterialFormat.Carriers
            ? material.Carriers.Select(static carrier => carrier.CarrierId)
            : material.MaterialIds;

    private static SecsItem DataId(uint dataId) => SecsItem.U4(dataId).Named("DATAID");

    private static SecsItem MaterialFormat(ProcessJobMaterial material)
        => SecsItem.B((byte)material.Format).Named("MF");

    private static SecsItem StartMethod(bool startsAutomatically)
        => SecsItem.Boolean(startsAutomatically).Named("PRPROCESSSTART");

    private static SecsItem Recipe(ProcessJobDefinition definition)
        => SecsItem.L(
            SecsItem.U4((uint)definition.RecipeMethod).Named("PRRECIPEMETHOD"),
            SecsItem.A(definition.RecipeId).Named("RCPSPEC"),
            Parameters(definition.Parameters, "RCPPARNM", "RCPPARVAL"));

    private static bool TryReadRecipe(
        SecsItem item,
        out (ProcessJobRecipeMethod Method, string Id, List<ProcessJobParameter> Parameters) recipe)
    {
        recipe = default;

        if (item is not { IsList: true, Count: 3 }
            || !ServiceReplyItems.TryReadUnsigned(item.Items[0], byte.MaxValue, out var method)
            || !Enum.IsDefined((ProcessJobRecipeMethod)method)
            || !TryReadText(item.Items[1], out var recipeId)
            || TryReadParameters(item.Items[2]) is not { } parameters)
        {
            return false;
        }

        recipe = ((ProcessJobRecipeMethod)method, recipeId, parameters);
        return true;
    }

    /// <summary>Reads <c>MF</c> and the list it decides the shape of.</summary>
    private static ProcessJobMaterial? TryReadMaterial(SecsItem format, SecsItem listed, bool byName)
    {
        if (!listed.IsList
            || !ServiceReplyItems.TryReadUnsigned(format, byte.MaxValue, out var code)
            || !Enum.IsDefined((ProcessJobMaterialFormat)code))
        {
            return null;
        }

        var kind = (ProcessJobMaterialFormat)code;

        if (kind is not ProcessJobMaterialFormat.Carriers)
        {
            return TryReadTexts(listed) is { } names ? ProcessJobMaterial.Named(kind, names) : null;
        }

        List<ProcessJobCarrier> carriers = new(listed.Count);

        foreach (var entry in listed.Items)
        {
            if (byName)
            {
                if (!TryReadText(entry, out var name))
                {
                    return null;
                }

                carriers.Add(new ProcessJobCarrier(name));
                continue;
            }

            if (entry is not { IsList: true, Count: 2 }
                || !TryReadText(entry.Items[0], out var carrierId)
                || TryReadSlots(entry.Items[1]) is not { } slots)
            {
                return null;
            }

            carriers.Add(new ProcessJobCarrier(carrierId, slots));
        }

        return ProcessJobMaterial.InCarriers(carriers);
    }

    /// <summary>Reads the slots, which may come as a list of numbers or as one array of them.</summary>
    private static List<byte>? TryReadSlots(SecsItem item)
    {
        if (item.Format is SecsFormat.U1)
        {
            return [.. item.GetSpan<byte>()];
        }

        if (!item.IsList)
        {
            return null;
        }

        List<byte> slots = new(item.Count);

        foreach (var entry in item.Items)
        {
            if (!ServiceReplyItems.TryReadUnsigned(entry, byte.MaxValue, out var slot))
            {
                return null;
            }

            slots.Add((byte)slot);
        }

        return slots;
    }

    // ----------------------------------------------------- names, numbers and pairs

    internal static bool TryReadText(SecsItem item, out string text)
    {
        text = item.Format.IsText() && item.Count > 0 ? item.GetString().TrimEnd() : string.Empty;

        return item.Format.IsText();
    }

    internal static List<string>? TryReadTexts(SecsItem? item)
    {
        if (item is not { IsList: true })
        {
            return null;
        }

        List<string> texts = new(item.Count);

        foreach (var entry in item.Items)
        {
            if (!TryReadText(entry, out var text))
            {
                return null;
            }

            texts.Add(text);
        }

        return texts;
    }

    internal static List<uint>? TryReadNumbers(SecsItem item)
    {
        if (!item.IsList)
        {
            return null;
        }

        List<uint> numbers = new(item.Count);

        foreach (var entry in item.Items)
        {
            if (!ServiceReplyItems.TryReadUnsigned(entry, uint.MaxValue, out var number))
            {
                return null;
            }

            numbers.Add((uint)number);
        }

        return numbers;
    }

    internal static SecsItem Parameters(IReadOnlyList<ProcessJobParameter> parameters, string name, string value)
        => SecsItem.L([.. parameters.Select(parameter => SecsItem.L(
            SecsItem.A(parameter.Name).Named(name),
            parameter.CreateValue().Named(value)))]);

    /// <summary>Reads a list of name and value, where the name may be a number and the value is no list.</summary>
    internal static List<ProcessJobParameter>? TryReadParameters(SecsItem item)
    {
        if (!item.IsList)
        {
            return null;
        }

        List<ProcessJobParameter> parameters = new(item.Count);

        foreach (var entry in item.Items)
        {
            if (entry is not { IsList: true, Count: 2 } || entry.Items[1].IsList)
            {
                return null;
            }

            if (!TryReadText(entry.Items[0], out var name))
            {
                if (!ServiceReplyItems.TryReadUnsigned(entry.Items[0], ulong.MaxValue, out var number))
                {
                    return null;
                }

                name = number.ToString(CultureInfo.InvariantCulture);
            }

            parameters.Add(new ProcessJobParameter(name, entry.Items[1]));
        }

        return parameters;
    }

    // ---------------------------------------------------------------- the requests

    internal static SecsItem InquireBody(uint dataId, uint length)
        => SecsItem.L(DataId(dataId), SecsItem.U4(length).Named("DATALENGTH"));

    internal static SecsItem CommandBody(
        uint dataId,
        string processJobId,
        string command,
        IReadOnlyList<ProcessJobParameter> parameters)
        => SecsItem.L(
            DataId(dataId),
            SecsItem.A(processJobId).Named("PRJOBID"),
            SecsItem.A(command).Named("PRCMDNAME"),
            Parameters(parameters, "CPNAME", "CPVAL"));

    internal static SecsItem JobIds(IReadOnlyList<string> processJobIds)
        => SecsItem.L([.. processJobIds.Select(static id => SecsItem.A(id).Named("PRJOBID"))]);

    internal static SecsItem VariablesBody(string processJobId, IReadOnlyList<ProcessJobParameter> parameters)
        => SecsItem.L(SecsItem.A(processJobId).Named("PRJOBID"), Parameters(parameters, "RCPPARNM", "RCPPARVAL"));

    internal static SecsItem StartMethodBody(IReadOnlyList<string> processJobIds, bool startsAutomatically)
        => SecsItem.L(JobIds(processJobIds), StartMethod(startsAutomatically));

    // ----------------------------------------------------------------- the replies

    /// <summary>Writes <c>{PRJOBID,{ACKA,{*{ERRCODE,ERRTEXT}}}}</c>: S16F4, S16F6 and S16F12.</summary>
    internal static SecsItem JobResultBody(ProcessJobResult result)
        => SecsItem.L(
            SecsItem.A(result.ProcessJobId).Named("PRJOBID"),
            ServiceReplyItems.Result(result.IsAccepted, result.Errors));

    internal static ProcessJobResult? TryReadJobResult(SecsItem? body)
        => body is { IsList: true, Count: 2 }
            && TryReadText(body.Items[0], out var processJobId)
            && ServiceReplyItems.TryReadResult(body.Items[1], out var isAccepted, out var errors)
                ? new ProcessJobResult { ProcessJobId = processJobId, IsAccepted = isAccepted, Errors = errors }
                : null;

    /// <summary>Writes <c>{{*PRJOBID},{ACKA,{*{ERRCODE,ERRTEXT}}}}</c>: S16F16, S16F18 and S16F26.</summary>
    internal static SecsItem JobsResultBody(ProcessJobsResult result)
        => SecsItem.L(JobIds(result.ProcessJobIds), ServiceReplyItems.Result(result.IsAccepted, result.Errors));

    internal static ProcessJobsResult? TryReadJobsResult(SecsItem? body)
        => body is { IsList: true, Count: 2 }
            && TryReadTexts(body.Items[0]) is { } processJobIds
            && ServiceReplyItems.TryReadResult(body.Items[1], out var isAccepted, out var errors)
                ? new ProcessJobsResult { ProcessJobIds = processJobIds, IsAccepted = isAccepted, Errors = errors }
                : null;

    internal static SecsItem JobListBody(IEnumerable<ProcessJob> jobs)
        => SecsItem.L([.. jobs.Select(static job => SecsItem.L(
            SecsItem.A(job.ProcessJobId).Named("PRJOBID"),
            SecsItem.U1((byte)job.State).Named("PRSTATE")))]);

    internal static List<ProcessJobStatus>? TryReadJobList(SecsItem? body)
    {
        if (body is not { IsList: true })
        {
            return null;
        }

        List<ProcessJobStatus> jobs = new(body.Count);

        foreach (var entry in body.Items)
        {
            if (entry is not { IsList: true, Count: 2 } || !TryReadText(entry.Items[0], out var processJobId))
            {
                return null;
            }

            byte? code = ServiceReplyItems.TryReadUnsigned(entry.Items[1], byte.MaxValue, out var state)
                ? (byte)state
                : null;

            jobs.Add(new ProcessJobStatus
            {
                ProcessJobId = processJobId,
                State = code is { } known && Enum.IsDefined((ProcessJobState)known) ? (ProcessJobState)known : null,
                StateCode = code,
            });
        }

        return jobs;
    }

    // ---------------------------------------------------------------- the reports

    internal static SecsItem AlertBody(
        DateTimeOffset at,
        string processJobId,
        ProcessJobMilestone milestone,
        bool isSuccessful,
        IReadOnlyList<ServiceError> errors)
        => SecsItem.L(
            Time(at),
            SecsItem.A(processJobId).Named("PRJOBID"),
            SecsItem.U4((uint)milestone).Named("PRJOBMILESTONE"),
            ServiceReplyItems.Result(isSuccessful, errors));

    internal static ProcessJobAlertEventArgs? TryReadAlert(SecsItem? body)
        => body is { IsList: true, Count: 4 }
            && TryReadText(body.Items[1], out var processJobId)
            && ServiceReplyItems.TryReadUnsigned(body.Items[2], uint.MaxValue, out var code)
            && ServiceReplyItems.TryReadResult(body.Items[3], out var isSuccessful, out var errors)
                ? new ProcessJobAlertEventArgs
                {
                    At = ReadTime(body.Items[0]),
                    ProcessJobId = processJobId,
                    Milestone = code <= byte.MaxValue && Enum.IsDefined((ProcessJobMilestone)code)
                        ? (ProcessJobMilestone)code
                        : null,
                    MilestoneCode = (uint)code,
                    IsSuccessful = isSuccessful,
                    Errors = errors,
                }
                : null;

    internal static SecsItem EventBody(
        DateTimeOffset at,
        string processJobId,
        ProcessJobEvent processJobEvent,
        IReadOnlyList<ProcessJobVariable> variables)
        => SecsItem.L(
            SecsItem.U4((uint)processJobEvent).Named("PREVENTID"),
            Time(at),
            SecsItem.A(processJobId).Named("PRJOBID"),
            SecsItem.L([.. variables.Select(static variable => SecsItem.L(
                (variable.VariableId is { } id ? SecsItem.U4(id) : SecsItem.U4()).Named("VID"),
                variable.CreateValue().Named("V")))]));

    internal static ProcessJobEventEventArgs? TryReadEvent(SecsItem? body)
    {
        if (body is not { IsList: true, Count: 4 }
            || !ServiceReplyItems.TryReadUnsigned(body.Items[0], uint.MaxValue, out var code)
            || !TryReadText(body.Items[2], out var processJobId)
            || !body.Items[3].IsList)
        {
            return null;
        }

        List<ProcessJobVariable> variables = new(body.Items[3].Count);

        foreach (var entry in body.Items[3].Items)
        {
            if (entry is not { IsList: true, Count: 2 })
            {
                return null;
            }

            // One whose number cannot be read keeps its place and its value, and says so.
            variables.Add(new ProcessJobVariable(
                ServiceReplyItems.TryReadUnsigned(entry.Items[0], uint.MaxValue, out var id) ? (uint)id : (uint?)null,
                entry.Items[1]));
        }

        return new ProcessJobEventEventArgs
        {
            At = ReadTime(body.Items[1]),
            ProcessJobId = processJobId,
            Event = code <= byte.MaxValue && Enum.IsDefined((ProcessJobEvent)code) ? (ProcessJobEvent)code : null,
            EventCode = (uint)code,
            Variables = variables,
        };
    }

    private static SecsItem Time(DateTimeOffset at)
        => SecsItem.A(at.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture)).Named("TIMESTAMP");

    private static DateTime? ReadTime(SecsItem item)
        => TryReadText(item, out var text)
            && DateTime.TryParseExact(
                text,
                TimeFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var at)
                ? at
                : null;
}
