// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Internal;
using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.Carriers;

/// <summary>The bodies of the six carrier transactions in stream 3.</summary>
/// <remarks>
/// Every nesting here is the catalogue's row, and the tests hold each message against it. A body is read
/// whole or not at all; what is wrong with one attribute of a carrier is said by name, because the reply
/// has room for it.
/// </remarks>
internal static class CarrierCodec
{
    internal const string Capacity = "Capacity";
    internal const string SubstrateCount = "SubstrateCount";
    internal const string ContentMap = "ContentMap";
    internal const string SlotMap = "SlotMap";
    internal const string Usage = "Usage";
    internal const string ServiceStatus = "ServiceStatus";

    // ------------------------------------------------------------------ requests

    /// <summary>Writes S3F17.</summary>
    internal static SecsItem CarrierActionBody(uint dataId, CarrierActionRequest request)
    {
        List<SecsItem> attributes = [];

        if (request.Properties is { } said)
        {
            if (said.Capacity is { } capacity)
            {
                attributes.Add(Attribute(Capacity, SecsItem.U1(capacity)));
            }

            if (said.SubstrateCount is { } count)
            {
                attributes.Add(Attribute(SubstrateCount, SecsItem.U1(count)));
            }

            if (said.ContentMap is { } contents)
            {
                attributes.Add(Attribute(ContentMap, ContentMapItem(contents)));
            }

            if (said.SlotMap is { } slots)
            {
                attributes.Add(Attribute(SlotMap, SlotMapItem(slots)));
            }

            if (said.Usage is { } usage)
            {
                attributes.Add(Attribute(Usage, SecsItem.A(usage)));
            }
        }

        attributes.AddRange(request.OtherAttributes.Select(static one => Attribute(one.Name, one.Value)));

        return SecsItem.L(
            SecsItem.U4(dataId).Named("DATAID"),
            SecsItem.A(request.Action).Named("CARRIERACTION"),
            SecsItem.A(request.CarrierId).Named("CARRIERID"),
            Port(request.PortId),
            SecsItem.L([.. attributes]));

        static SecsItem Attribute(string name, SecsItem value)
            => SecsItem.L(SecsItem.A(name).Named("CATTRID"), value.Named("CATTRDATA"));
    }

    /// <summary>Reads S3F17.</summary>
    /// <param name="body">What arrived.</param>
    /// <param name="refusal">What is wrong with it, when it is not a request.</param>
    internal static CarrierActionRequest? TryReadCarrierAction(SecsItem? body, out CarrierActionResult refusal)
    {
        refusal = Unread;

        if (body is not { IsList: true, Count: 5 }
            || !TryReadText(body.Items[1], out var action)
            || !TryReadText(body.Items[2], out var carrierId)
            || !TryReadPort(body.Items[3], out var portId)
            || TryReadPairs(body.Items[4]) is not { } pairs)
        {
            return null;
        }

        var properties = (Said: (CarrierProperties?)null, Others: (List<ObjectAttribute>)[]);

        // With the other actions the attributes mean nothing, and what is wrong with them is not either.
        if (CarrierActions.TakesProperties(action))
        {
            List<ServiceError> errors = [];
            properties = ReadProperties(pairs, errors);

            if (errors.Count > 0)
            {
                refusal = CarrierActionResult.Refused(CarrierAcknowledgement.InvalidData, errors);
                return null;
            }
        }

        return new CarrierActionRequest
        {
            Action = action,
            CarrierId = carrierId,
            PortId = portId,
            Properties = properties.Said,
            OtherAttributes = properties.Others,
        };
    }

    private static (CarrierProperties? Said, List<ObjectAttribute> Others) ReadProperties(
        List<ObjectAttribute> pairs,
        List<ServiceError> errors)
    {
        byte? capacity = null;
        byte? count = null;
        List<CarrierContent>? contents = null;
        List<CarrierSlotState>? slots = null;
        string? usage = null;
        var isSaid = false;
        List<ObjectAttribute> others = [];
        HashSet<string> seen = new(StringComparer.Ordinal);

        foreach (var pair in pairs)
        {
            if (!seen.Add(pair.Name))
            {
                errors.Add(new ServiceError(ServiceErrorCodes.ParametersImproperlySpecified, $"attribute '{pair.Name}' is given twice."));
                continue;
            }

            bool isRead;

            switch (pair.Name)
            {
                case Capacity:
                    isRead = (capacity = ReadByte(pair.Value)) is not null;
                    break;
                case SubstrateCount:
                    isRead = (count = ReadByte(pair.Value)) is not null;
                    break;
                case ContentMap:
                    isRead = (contents = ReadContentMap(pair.Value)) is not null;
                    break;
                case SlotMap:
                    isRead = (slots = ReadSlotMap(pair.Value)) is not null;
                    break;
                case Usage:
                    isRead = TryReadText(pair.Value, out var text);
                    usage = text;
                    break;

                // The carrier's own attributes that only the machine decides. A host that sends them back
                // is describing the carrier in full, and nothing it could be told would help it.
                case "ObjType" or "ObjID" or "CarrierIDStatus" or "CarrierAccessingStatus" or "SlotMapStatus" or "LocationID" or "Reason":
                    continue;
                default:
                    others.Add(pair);
                    continue;
            }

            isSaid = true;

            if (!isRead)
            {
                errors.Add(new ServiceError(ServiceErrorCodes.InvalidAttributeValue, $"{pair.Name} is not a value this end reads."));
            }
        }

        return (
            isSaid
                ? new CarrierProperties
                {
                    Capacity = capacity,
                    SubstrateCount = count,
                    ContentMap = contents,
                    SlotMap = slots,
                    Usage = usage,
                }
                : null,
            others);
    }

    /// <summary>Writes S3F25.</summary>
    internal static SecsItem PortActionBody(PortActionRequest request)
    {
        List<SecsItem> parameters = [];

        if (request.InService is { } inService)
        {
            parameters.Add(Parameter(ServiceStatus, SecsItem.U1(inService ? (byte)1 : (byte)0)));
        }

        parameters.AddRange(request.OtherParameters.Select(static one => Parameter(one.Name, one.Value)));

        return SecsItem.L(
            SecsItem.A(request.Action).Named("PORTACTION"),
            Port(request.PortId),
            SecsItem.L([.. parameters]));

        static SecsItem Parameter(string name, SecsItem value)
            => SecsItem.L(SecsItem.A(name).Named("PARAMNAME"), value.Named("PARAMVAL"));
    }

    /// <summary>Reads S3F25.</summary>
    internal static PortActionRequest? TryReadPortAction(SecsItem? body, out CarrierActionResult refusal)
    {
        refusal = Unread;

        if (body is not { IsList: true, Count: 3 }
            || !TryReadText(body.Items[0], out var action)
            || !TryReadPort(body.Items[1], out var portId)
            || TryReadPairs(body.Items[2]) is not { } pairs)
        {
            return null;
        }

        bool? inService = null;
        List<ObjectAttribute> others = [];

        foreach (var pair in pairs)
        {
            if (pair.Name != ServiceStatus || action != PortActions.ChangeServiceStatus)
            {
                others.Add(pair);
                continue;
            }

            if (inService is not null || !ServiceReplyItems.TryReadUnsigned(pair.Value, 1, out var status))
            {
                refusal = CarrierActionResult.Refused(
                    ServiceErrorCodes.ParametersImproperlySpecified,
                    $"{ServiceStatus} is given once, as 0 or 1.");

                return null;
            }

            inService = status == 1;
        }

        return new PortActionRequest
        {
            Action = action,
            PortId = portId,
            InService = inService,
            OtherParameters = others,
        };
    }

    /// <summary>Writes S3F27.</summary>
    internal static SecsItem ChangeAccessBody(PortAccessMode mode, IReadOnlyList<byte> portIds)
        => SecsItem.L(
            SecsItem.U1((byte)mode).Named("ACCESSMODE"),
            SecsItem.L([.. portIds.Select(static portId => Port(portId))]));

    /// <summary>Reads S3F27.</summary>
    /// <remarks>
    /// A port number that cannot be read refuses the message. Leaving it out would change the others and
    /// say nothing of it, and when it was the only one the list would mean every port.
    /// </remarks>
    internal static (PortAccessMode Mode, List<byte> PortIds)? TryReadChangeAccess(SecsItem? body)
    {
        if (body is not { IsList: true, Count: 2 }
            || !ServiceReplyItems.TryReadUnsigned(body.Items[0], byte.MaxValue, out var mode)
            || !body.Items[1].IsList)
        {
            return null;
        }

        List<byte> portIds = new(body.Items[1].Count);

        foreach (var entry in body.Items[1].Items)
        {
            if (!TryReadPort(entry, out var portId) || portId is null)
            {
                return null;
            }

            portIds.Add(portId.Value);
        }

        return ((PortAccessMode)(byte)mode, portIds);
    }

    /// <summary>Writes S3F29, or S3F31 when there is data.</summary>
    internal static SecsItem TagBody(CarrierTagRequest request, string? data)
    {
        SecsItem[] which =
        [
            SecsItem.A(request.LocationId).Named("LOCID"),
            SecsItem.A(request.CarrierSpecification).Named("CARRIERSPEC"),
            SecsItem.A(request.DataSegment).Named("DATASEG"),
            (request.DataLength is { } length ? SecsItem.U4(length) : SecsItem.U4()).Named("DATALENGTH"),
        ];

        return data is null ? SecsItem.L(which) : SecsItem.L([.. which, SecsItem.A(data).Named("DATA")]);
    }

    /// <summary>Reads S3F29, or the first four items of S3F31.</summary>
    internal static CarrierTagRequest? TryReadTagRequest(SecsItem? body, int count)
    {
        if (body is not { IsList: true }
            || body.Count != count
            || !TryReadText(body.Items[0], out var locationId)
            || !TryReadText(body.Items[1], out var specification)
            || !TryReadText(body.Items[2], out var segment))
        {
            return null;
        }

        uint? length = null;

        if (!IsNotGiven(body.Items[3]))
        {
            if (!ServiceReplyItems.TryReadUnsigned(body.Items[3], uint.MaxValue, out var given))
            {
                return null;
            }

            length = (uint)given;
        }

        return new CarrierTagRequest
        {
            LocationId = locationId,
            CarrierSpecification = specification,
            DataSegment = segment,
            DataLength = length,
        };
    }

    // ------------------------------------------------------------------- replies

    /// <summary>What a request nobody could read is answered with.</summary>
    internal static CarrierActionResult Unread { get; }
        = CarrierActionResult.Refused(ServiceErrorCodes.SyntaxError, "the request is not laid out the way this end reads it.");

    /// <summary>Writes <c>{CAACK,{*{ERRCODE,ERRTEXT}}}</c>.</summary>
    internal static SecsItem ResultBody(CarrierActionResult result)
        => SecsItem.L(Acknowledgement(result.Acknowledgement), ServiceReplyItems.Errors(result.Errors));

    internal static CarrierActionResult? TryReadResult(SecsItem? body)
        => body is { IsList: true, Count: 2 }
            && TryReadAcknowledgement(body.Items[0]) is { } acknowledgement
            && ServiceReplyItems.ReadErrors(body.Items[1]) is { } errors
                ? new CarrierActionResult { Acknowledgement = acknowledgement, Errors = errors }
                : null;

    /// <summary>Writes S3F28.</summary>
    internal static SecsItem ChangeAccessResultBody(ChangeAccessResult result)
        => SecsItem.L(
            Acknowledgement(result.Acknowledgement),
            SecsItem.L([.. result.Errors.Select(static one => SecsItem.L(
                Port(one.PortId),
                (one.Error.Code is { } code ? SecsItem.U4(code) : SecsItem.U4()).Named("ERRCODE"),
                SecsItem.A(one.Error.Text).Named("ERRTEXT")))]));

    internal static ChangeAccessResult? TryReadChangeAccessResult(SecsItem? body)
    {
        if (body is not { IsList: true, Count: 2 }
            || TryReadAcknowledgement(body.Items[0]) is not { } acknowledgement
            || !body.Items[1].IsList)
        {
            return null;
        }

        List<PortError> errors = new(body.Items[1].Count);

        foreach (var entry in body.Items[1].Items)
        {
            if (entry is not { IsList: true, Count: 3 })
            {
                return null;
            }

            // An entry keeps its place whatever in it cannot be read: that a port did not change is the
            // point, and null says that this end does not know which.
            errors.Add(new PortError(
                TryReadPort(entry.Items[0], out var portId) ? portId : null,
                new ServiceError(
                    ServiceReplyItems.TryReadUnsigned(entry.Items[1], uint.MaxValue, out var code) ? (uint)code : null,
                    TryReadText(entry.Items[2], out var text) ? text : string.Empty)));
        }

        return new ChangeAccessResult { Acknowledgement = acknowledgement, Errors = errors };
    }

    /// <summary>Writes S3F30.</summary>
    internal static SecsItem TagReadBody(CarrierTagReadResult result)
        => SecsItem.L(SecsItem.A(result.Data).Named("DATA"), ResultBody(result.Result));

    internal static CarrierTagReadResult? TryReadTagRead(SecsItem? body)
        => body is { IsList: true, Count: 2 }
            && TryReadData(body.Items[0], out var data)
            && TryReadResult(body.Items[1]) is { } result
                ? new CarrierTagReadResult { Data = data, Result = result }
                : null;

    // -------------------------------------------------------------------- pieces

    internal static SecsItem SlotMapItem(IReadOnlyList<CarrierSlotState> slotMap)
        => SecsItem.L([.. slotMap.Select(static state => SecsItem.U1((byte)state))]);

    internal static SecsItem ContentMapItem(IReadOnlyList<CarrierContent> contentMap)
        => SecsItem.L([.. contentMap.Select(static content => SecsItem.L(
            SecsItem.A(content.LotId),
            SecsItem.A(content.SubstrateId)))]);

    /// <summary>Reads text whose trailing blanks are part of it, which a tag's are.</summary>
    internal static bool TryReadData(SecsItem item, out string text)
    {
        text = item.Format.IsText() && item.Count > 0 ? item.GetString() : string.Empty;

        return item.Format.IsText();
    }

    private static bool TryReadText(SecsItem item, out string text)
    {
        var isText = TryReadData(item, out text);
        text = text.TrimEnd();

        return isText;
    }

    private static SecsItem Port(byte? portId)
        => (portId is { } given ? SecsItem.U1(given) : SecsItem.U1()).Named("PTN");

    /// <summary>Reads <c>PTN</c>, where nothing in it is no port and anything else unreadable is a fault.</summary>
    private static bool TryReadPort(SecsItem item, out byte? portId)
    {
        portId = null;

        if (IsNotGiven(item))
        {
            return true;
        }

        portId = ReadByte(item);

        return portId is not null;
    }

    private static bool IsNotGiven(SecsItem item) => item is { IsList: false, Count: 0 };

    private static byte? ReadByte(SecsItem item)
        => ServiceReplyItems.TryReadUnsigned(item, byte.MaxValue, out var value) ? (byte)value : null;

    private static List<CarrierSlotState>? ReadSlotMap(SecsItem item)
    {
        if (!item.IsList)
        {
            return null;
        }

        List<CarrierSlotState> slots = new(item.Count);

        foreach (var entry in item.Items)
        {
            if (!ServiceReplyItems.TryReadUnsigned(entry, (byte)CarrierSlotState.CrossSlotted, out var state))
            {
                return null;
            }

            slots.Add((CarrierSlotState)state);
        }

        return slots;
    }

    private static List<CarrierContent>? ReadContentMap(SecsItem item)
    {
        if (!item.IsList)
        {
            return null;
        }

        List<CarrierContent> contents = new(item.Count);

        foreach (var entry in item.Items)
        {
            if (entry is not { IsList: true, Count: 2 }
                || !TryReadText(entry.Items[0], out var lotId)
                || !TryReadText(entry.Items[1], out var substrateId))
            {
                return null;
            }

            contents.Add(new CarrierContent(lotId, substrateId));
        }

        return contents;
    }

    /// <summary>Reads <c>{*{name,value}}</c>, or <see langword="null"/> when that is not what it is.</summary>
    /// <remarks>The values are the message's own items and last as long as it does.</remarks>
    private static List<ObjectAttribute>? TryReadPairs(SecsItem item)
    {
        if (!item.IsList)
        {
            return null;
        }

        List<ObjectAttribute> pairs = new(item.Count);

        foreach (var entry in item.Items)
        {
            if (entry is not { IsList: true, Count: 2 } || !TryReadText(entry.Items[0], out var name))
            {
                return null;
            }

            pairs.Add(new ObjectAttribute { Name = name, Value = entry.Items[1] });
        }

        return pairs;
    }

    private static SecsItem Acknowledgement(CarrierAcknowledgement acknowledgement)
        => SecsItem.U1((byte)acknowledgement).Named("CAACK");

    private static CarrierAcknowledgement? TryReadAcknowledgement(SecsItem item)
        => ReadByte(item) is { } code
            ? (CarrierAcknowledgement)Math.Min(code, (byte)CarrierAcknowledgement.Other)
            : null;
}
