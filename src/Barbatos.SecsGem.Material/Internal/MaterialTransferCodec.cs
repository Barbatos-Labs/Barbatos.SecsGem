// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGem.Internal;
using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.Material;

/// <summary>The bodies of stream 4 from S4F19: transfer jobs, and the handoff between two machines.</summary>
/// <remarks>
/// Every nesting is the catalogue's row. The one that is not known in full is S4F27, whose eleventh entry
/// no source names. Everything is read whole or not at all: each number here says which port, which
/// handoff or which way.
/// </remarks>
internal static class MaterialTransferCodec
{
    // ------------------------------------------------------------------ transfer jobs

    internal static SecsItem JobBody(MaterialTransferJobRequest request)
        => SecsItem.L(
            SecsItem.U4(request.DataId ?? 0).Named("DATAID"),
            SecsItem.L(
                SecsItem.A(request.JobName).Named("TRJOBNAME"),
                SecsItem.L([.. request.Transfers.Select(static transfer => SecsItem.L(
                    SecsItem.U4(transfer.Link).Named("TRLINK"),
                    SecsItem.U4(transfer.Port).Named("TRPORT"),
                    SecsItem.A(transfer.ObjectName).Named("TROBJNAME"),
                    SecsItem.U4(transfer.ObjectType).Named("TROBJTYPE"),
                    SecsItem.U1((byte)transfer.Role).Named("TRROLE"),
                    SecsItem.A(transfer.Recipe).Named("TRRCP"),
                    SecsItem.A(transfer.PartnerName).Named("TRPTNR"),
                    SecsItem.U4(transfer.PartnerPort).Named("TRPTPORT"),
                    SecsItem.U1((byte)transfer.Direction).Named("TRDIR"),
                    SecsItem.U1((byte)transfer.Type).Named("TRTYPE"),
                    SecsItem.U4(transfer.Location).Named("TRLOCATION"),
                    SecsItem.Boolean(transfer.StartsAutomatically).Named("TRAUTOSTART")))])));

    internal static MaterialTransferJobRequest? TryReadJob(SecsItem? body)
    {
        if (body is not { IsList: true, Count: 2 }
            || body.Items[1] is not { IsList: true, Count: 2 } job
            || !MaterialCodec.TryReadText(job.Items[0], out var name)
            || !job.Items[1].IsList)
        {
            return null;
        }

        List<MaterialTransfer> transfers = new(job.Items[1].Count);

        foreach (var entry in job.Items[1].Items)
        {
            if (entry is not { IsList: true, Count: 12 }
                || !MaterialCodec.TryReadText(entry.Items[5], out var recipe)
                || !ServiceReplyItems.TryReadFlag(entry.Items[11], out var startsAutomatically)
                || TryReadTransfer([.. entry.Items[..5], .. entry.Items[6..11]], recipe, startsAutomatically) is not { } transfer)
            {
                return null;
            }

            transfers.Add(transfer);
        }

        return new MaterialTransferJobRequest
        {
            DataId = MaterialCodec.TryReadNumber(body.Items[0], out var dataId) ? dataId : null,
            JobName = name,
            Transfers = transfers,
        };
    }

    internal static SecsItem CreatedBody(MaterialTransferJobCreated created)
        => SecsItem.L(
            JobId(created.JobId),
            SecsItem.L([.. created.TransferIds.Select(static id => SecsItem.U4(id).Named("TRATOMICID"))]),
            Result(created.IsAccepted, created.Errors, "TRACK"));

    internal static MaterialTransferJobCreated? TryReadCreated(SecsItem? body)
    {
        if (body is not { IsList: true, Count: 3 }
            || !body.Items[1].IsList
            || !ServiceReplyItems.TryReadResult(body.Items[2], out var isAccepted, out var errors))
        {
            return null;
        }

        List<uint> transferIds = new(body.Items[1].Count);

        foreach (var entry in body.Items[1].Items)
        {
            if (!MaterialCodec.TryReadNumber(entry, out var id))
            {
                return null;
            }

            transferIds.Add(id);
        }

        return new MaterialTransferJobCreated
        {
            JobId = MaterialCodec.ReadByte(body.Items[0]),
            TransferIds = transferIds,
            IsAccepted = isAccepted,
            Errors = errors,
        };
    }

    internal static SecsItem CommandBody(byte jobId, string command, IReadOnlyList<MaterialCommandParameter> parameters)
        => SecsItem.L(JobId(jobId), SecsItem.A(command).Named("TRCMDNAME"), Parameters(parameters));

    internal static bool TryReadCommand(
        SecsItem? body,
        out byte jobId,
        out string command,
        out List<MaterialCommandParameter> parameters)
    {
        jobId = 0;
        command = string.Empty;
        parameters = [];

        if (body is not { IsList: true, Count: 3 }
            || MaterialCodec.ReadByte(body.Items[0]) is not { } job
            || !MaterialCodec.TryReadText(body.Items[1], out command)
            || TryReadParameters(body.Items[2]) is not { } read)
        {
            return false;
        }

        jobId = job;
        parameters = read;
        return true;
    }

    internal static SecsItem ResultBody(MaterialTransferResult result) => Result(result.IsAccepted, result.Errors, "TRACK");

    internal static MaterialTransferResult? TryReadResult(SecsItem body)
        => ServiceReplyItems.TryReadResult(body, out var isAccepted, out var errors)
            ? new MaterialTransferResult { IsAccepted = isAccepted, Errors = errors }
            : null;

    internal static SecsItem AlertBody(
        byte jobId,
        string jobName,
        MaterialTransferJobMilestone milestone,
        IReadOnlyList<ServiceError> errors)
        => SecsItem.L(
            JobId(jobId),
            SecsItem.A(jobName).Named("TRJOBNAME"),
            SecsItem.U1((byte)milestone).Named("TRJOBMS"),
            Result(errors.Count == 0, errors, "TRACK"));

    internal static MaterialTransferJobAlertEventArgs? TryReadAlert(SecsItem? body)
        => body is { IsList: true, Count: 4 }
            && MaterialCodec.ReadByte(body.Items[0]) is { } jobId
            && MaterialCodec.TryReadText(body.Items[1], out var jobName)
            && MaterialCodec.ReadByte(body.Items[2]) is { } code
            && ServiceReplyItems.TryReadResult(body.Items[3], out var isSuccessful, out var errors)
                ? new MaterialTransferJobAlertEventArgs
                {
                    JobId = jobId,
                    JobName = jobName,
                    Milestone = Named<MaterialTransferJobMilestone>(code),
                    MilestoneCode = code,
                    IsSuccessful = isSuccessful,
                    Errors = errors,
                }
                : null;

    // ------------------------------------------------------------------ between two machines

    internal static SecsItem ReadyBody(string equipmentName, MaterialTransfer transfer, SecsItem? eleventh)
        => SecsItem.L(
            SecsItem.A(equipmentName).Named("EQNAME"),
            SecsItem.L(
                SecsItem.U4(transfer.Link).Named("TRLINK"),
                SecsItem.U4(transfer.Port).Named("TRPORT"),
                SecsItem.A(transfer.ObjectName).Named("TROBJNAME"),
                SecsItem.U4(transfer.ObjectType).Named("TROBJTYPE"),
                SecsItem.U1((byte)transfer.Role).Named("TRROLE"),
                SecsItem.A(transfer.PartnerName).Named("TRPTNR"),
                SecsItem.U4(transfer.PartnerPort).Named("TRPTPORT"),
                SecsItem.U1((byte)transfer.Direction).Named("TRDIR"),
                SecsItem.U1((byte)transfer.Type).Named("TRTYPE"),
                SecsItem.U4(transfer.Location).Named("TRLOCATION"),
                eleventh ?? SecsItem.A(string.Empty)));

    /// <summary>Reads S4F27. A machine whose manual counts ten sends ten, and what it says is the same.</summary>
    internal static MaterialTransferReadyEventArgs? TryReadReady(SecsItem? body)
        => body is { IsList: true, Count: 2 }
            && MaterialCodec.TryReadText(body.Items[0], out var equipmentName)
            && body.Items[1] is { IsList: true, Count: 10 or 11 } described
            && TryReadTransfer(described.Items[..10], string.Empty, startsAutomatically: false) is { } transfer
                ? new MaterialTransferReadyEventArgs { EquipmentName = equipmentName, Transfer = transfer }
                : null;

    internal static SecsItem HandoffCommandBody(
        uint link,
        uint index,
        string command,
        IReadOnlyList<MaterialCommandParameter> parameters)
        => SecsItem.L(
            LinkBody(link),
            SecsItem.U4(index).Named("MCINDEX"),
            SecsItem.A(command).Named("HOCMDNAME"),
            Parameters(parameters));

    internal static SecsItem HandoffCompleteBody(uint link, uint index, IReadOnlyList<ServiceError> errors)
        => SecsItem.L(LinkBody(link), SecsItem.U4(index).Named("MCINDEX"), Result(errors.Count == 0, errors, "HOACK"));

    internal static SecsItem HandoffVerifiedBody(uint link, IReadOnlyList<ServiceError> errors)
        => SecsItem.L(LinkBody(link), Result(errors.Count == 0, errors, "HOACK"));

    internal static SecsItem LinkBody(uint link) => SecsItem.U4(link).Named("TRLINK");

    internal static SecsItem LinkAnswerBody(uint link, byte code, string name)
        => SecsItem.L(LinkBody(link), SecsItem.U1(code).Named(name));

    internal static MaterialTransferNoticeEventArgs? TryReadNotice(MaterialTransferNotice notice, SecsItem? body)
    {
        if (notice is MaterialTransferNotice.CancelRequest or MaterialTransferNotice.HaltRequest)
        {
            return body is not null && MaterialCodec.TryReadNumber(body, out var asked)
                ? new MaterialTransferNoticeEventArgs { Notice = notice, Link = asked }
                : null;
        }

        if (body is not { IsList: true, Count: > 1 } || !MaterialCodec.TryReadNumber(body.Items[0], out var link))
        {
            return null;
        }

        uint index = 0;
        var command = string.Empty;
        List<MaterialCommandParameter>? parameters = null;
        var isSuccessful = false;
        List<ServiceError> errors = [];
        byte code = 0;

        var isRead = notice switch
        {
            MaterialTransferNotice.Command => body.Count == 4
                && MaterialCodec.TryReadNumber(body.Items[1], out index)
                && MaterialCodec.TryReadText(body.Items[2], out command)
                && (parameters = TryReadParameters(body.Items[3])) is not null,

            MaterialTransferNotice.CommandComplete => body.Count == 3
                && MaterialCodec.TryReadNumber(body.Items[1], out index)
                && ServiceReplyItems.TryReadResult(body.Items[2], out isSuccessful, out errors),

            MaterialTransferNotice.Verified => body.Count == 2
                && ServiceReplyItems.TryReadResult(body.Items[1], out isSuccessful, out errors),

            _ => body.Count == 2 && TryReadCode(body.Items[1], out code),
        };

        if (!isRead)
        {
            return null;
        }

        return new MaterialTransferNoticeEventArgs
        {
            Notice = notice,
            Link = link,
            Index = notice is MaterialTransferNotice.Command or MaterialTransferNotice.CommandComplete ? index : null,
            Command = command,
            Parameters = parameters ?? [],
            IsSuccessful = notice is MaterialTransferNotice.CommandComplete or MaterialTransferNotice.Verified ? isSuccessful : null,
            Errors = errors,
            CancelAcknowledgement = notice is MaterialTransferNotice.CancelAnswer
                ? (MaterialTransferCancelAcknowledgement)Math.Min(code, (byte)MaterialTransferCancelAcknowledgement.Other)
                : null,
            HaltAcknowledgement = notice is MaterialTransferNotice.HaltAnswer
                ? (MaterialTransferHaltAcknowledgement)Math.Min(code, (byte)MaterialTransferHaltAcknowledgement.Other)
                : null,
        };
    }

    // ------------------------------------------------------------------ the pieces

    /// <summary>Reads the ten entries S4F19 and S4F27 share, in the order they have in both.</summary>
    private static MaterialTransfer? TryReadTransfer(ReadOnlySpan<SecsItem> items, string recipe, bool startsAutomatically)
        => MaterialCodec.TryReadNumber(items[0], out var link)
            && MaterialCodec.TryReadNumber(items[1], out var port)
            && MaterialCodec.TryReadText(items[2], out var objectName)
            && MaterialCodec.TryReadNumber(items[3], out var objectType)
            && ReadNamed<MaterialTransferRole>(items[4]) is { } role
            && MaterialCodec.TryReadText(items[5], out var partnerName)
            && MaterialCodec.TryReadNumber(items[6], out var partnerPort)
            && ReadNamed<MaterialTransferDirection>(items[7]) is { } direction
            && ReadNamed<MaterialTransferType>(items[8]) is { } type
            && MaterialCodec.TryReadNumber(items[9], out var location)
                ? new MaterialTransfer
                {
                    Link = link,
                    Port = port,
                    ObjectName = objectName,
                    ObjectType = objectType,
                    Role = role,
                    Recipe = recipe,
                    PartnerName = partnerName,
                    PartnerPort = partnerPort,
                    Direction = direction,
                    Type = type,
                    Location = location,
                    StartsAutomatically = startsAutomatically,
                }
                : null;

    /// <summary>Reads a code that has to be one of an enum's. Another would say that material goes some other way.</summary>
    private static T? ReadNamed<T>(SecsItem item)
        where T : struct, Enum
        => MaterialCodec.ReadByte(item) is { } code ? Named<T>(code) : null;

    private static T? Named<T>(byte code)
        where T : struct, Enum
    {
        var value = (T)Enum.ToObject(typeof(T), code);

        return Enum.IsDefined(value) ? value : null;
    }

    private static bool TryReadCode(SecsItem item, out byte code)
    {
        code = MaterialCodec.ReadByte(item) ?? 0;

        return MaterialCodec.ReadByte(item) is not null;
    }

    private static SecsItem JobId(byte? jobId)
        => (jobId is { } id ? SecsItem.B(id) : SecsItem.B()).Named("TRJOBID");

    private static SecsItem Result(bool isAccepted, IReadOnlyList<ServiceError> errors, string name)
        => SecsItem.L(SecsItem.Boolean(isAccepted).Named(name), ServiceReplyItems.Errors(errors));

    private static SecsItem Parameters(IReadOnlyList<MaterialCommandParameter> parameters)
        => SecsItem.L([.. parameters.Select(static parameter => SecsItem.L(
            SecsItem.A(parameter.Name).Named("CPNAME"),
            parameter.CreateValue().Named("CPVAL")))]);

    /// <summary>Reads a list of name and value, where the name may be a number and the value is no list.</summary>
    private static List<MaterialCommandParameter>? TryReadParameters(SecsItem item)
    {
        if (!item.IsList)
        {
            return null;
        }

        List<MaterialCommandParameter> parameters = new(item.Count);

        foreach (var entry in item.Items)
        {
            if (entry is not { IsList: true, Count: 2 } || entry.Items[1].IsList)
            {
                return null;
            }

            if (!MaterialCodec.TryReadText(entry.Items[0], out var name))
            {
                if (!ServiceReplyItems.TryReadUnsigned(entry.Items[0], ulong.MaxValue, out var number))
                {
                    return null;
                }

                name = number.ToString(CultureInfo.InvariantCulture);
            }

            parameters.Add(new MaterialCommandParameter(name, entry.Items[1]));
        }

        return parameters;
    }
}
