// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Internal;

namespace Barbatos.SecsGem.Material;

/// <summary>The bodies of stream 3 up to S3F16, and the port and name of stream 4's handshake.</summary>
/// <remarks>
/// Every nesting is the catalogue's row, and the tests hold each message against it. An entry whose place
/// or name cannot be read refuses the listing it is in; a quantity or a time that cannot is <c>null</c>.
/// </remarks>
internal static class MaterialCodec
{
    internal static SecsException Unreadable(byte stream, int function)
        => new($"S{stream}F{function} arrived with a body this end could not read.");

    // ------------------------------------------------------------------ stream 3

    internal static SecsItem StatusBody(MaterialStatus status)
        => SecsItem.L(
            Format(status.Format, status.Units),
            SecsItem.L([.. status.Material.Select(static material => SecsItem.L(
                SecsItem.B(material.Location).Named("LOC"),
                Quantity(material.Quantity),
                Material(material.MaterialId)))]));

    internal static MaterialStatus? TryReadStatus(SecsItem? body)
    {
        if (!TryReadListing(body, out var format, out var units, out var entries))
        {
            return null;
        }

        List<MaterialAtLocation> material = new(entries.Count);

        foreach (var entry in entries)
        {
            if (ReadByte(entry.Items[0]) is not { } location || !TryReadText(entry.Items[2], out var materialId))
            {
                return null;
            }

            material.Add(new MaterialAtLocation
            {
                Location = location,
                Quantity = ReadByte(entry.Items[1]),
                MaterialId = materialId,
            });
        }

        return new MaterialStatus { Format = format, Units = units, Material = material };
    }

    internal static SecsItem CompletionBody(MaterialCompletion completion)
        => SecsItem.L(
            Format(completion.Format, completion.Units),
            SecsItem.L([.. completion.Material.Select(static material => SecsItem.L(
                (material.TimeToCompletion is { } time ? SecsItem.U4(time) : SecsItem.U4()).Named("TTC"),
                Quantity(material.Quantity),
                Material(material.MaterialId)))]));

    internal static MaterialCompletion? TryReadCompletion(SecsItem? body)
    {
        if (!TryReadListing(body, out var format, out var units, out var entries))
        {
            return null;
        }

        List<MaterialRemaining> material = new(entries.Count);

        foreach (var entry in entries)
        {
            if (!TryReadText(entry.Items[2], out var materialId))
            {
                return null;
            }

            material.Add(new MaterialRemaining
            {
                TimeToCompletion = TryReadNumber(entry.Items[0], out var time) ? time : null,
                Quantity = ReadByte(entry.Items[1]),
                MaterialId = materialId,
            });
        }

        return new MaterialCompletion { Format = format, Units = units, Material = material };
    }

    internal static SecsItem FoundBody(MaterialCount material)
        => SecsItem.L(Format(material.Format, material.Units), Quantity(material.Quantity));

    internal static MaterialCount? TryReadFound(SecsItem? body)
        => body is { IsList: true, Count: 2 }
            && TryReadFormat(body.Items[0], out var format, out var units)
            && TryReadQuantity(body.Items[1], out var quantity)
                ? new MaterialCount { Format = format, Units = units, Quantity = quantity }
                : null;

    internal static SecsItem LostBody(MaterialCount material)
        => SecsItem.L(
            Format(material.Format, material.Units),
            Quantity(material.Quantity),
            Material(material.MaterialId));

    internal static MaterialCount? TryReadLost(SecsItem? body)
        => body is { IsList: true, Count: 3 }
            && TryReadFormat(body.Items[0], out var format, out var units)
            && TryReadQuantity(body.Items[1], out var quantity)
            && TryReadText(body.Items[2], out var materialId)
                ? new MaterialCount { Format = format, Units = units, Quantity = quantity, MaterialId = materialId }
                : null;

    internal static SecsItem EquateBody(string materialId, string equivalent)
        => SecsItem.L(Material(materialId), SecsItem.A(equivalent).Named("EMID"));

    internal static bool TryReadEquated(SecsItem? body, out string materialId, out string equivalent)
    {
        materialId = equivalent = string.Empty;

        return body is { IsList: true, Count: 2 }
            && TryReadText(body.Items[0], out materialId)
            && TryReadText(body.Items[1], out equivalent);
    }

    internal static SecsItem PortBody(byte portId) => SecsItem.U1(portId).Named("PTN");

    internal static bool TryReadPort(SecsItem item, out byte portId)
    {
        portId = ReadByte(item) ?? 0;

        return ReadByte(item) is not null;
    }

    internal static SecsItem IdAnswerBody(byte? portId, MaterialIdAnswer answer)
        => SecsItem.L(
            portId is { } port ? PortBody(port) : SecsItem.U1().Named("PTN"),
            SecsItem.B((byte)answer.Acknowledgement).Named("MIDRA"),
            Material(answer.Acknowledgement is MaterialIdRequestAcknowledgement.Accepted ? answer.MaterialId : string.Empty));

    /// <summary>Reads S3F12. What is where the name goes means nothing unless the host accepted.</summary>
    internal static MaterialIdAnswer? TryReadIdAnswer(SecsItem? body, out byte? portId)
    {
        portId = null;

        if (body is not { IsList: true, Count: 3 }
            || !ServiceReplyItems.TryReadUnsigned(body.Items[1], byte.MaxValue, out var code))
        {
            return null;
        }

        portId = ReadByte(body.Items[0]);

        var acknowledgement = (MaterialIdRequestAcknowledgement)Math.Min((byte)code, (byte)MaterialIdRequestAcknowledgement.Other);
        var materialId = string.Empty;

        if (acknowledgement is MaterialIdRequestAcknowledgement.Accepted && !TryReadText(body.Items[2], out materialId))
        {
            return null;
        }

        return new MaterialIdAnswer { Acknowledgement = acknowledgement, MaterialId = materialId };
    }

    // ------------------------------------------------------------------ both streams

    internal static SecsItem PortAndMaterialBody(byte portId, string materialId)
        => SecsItem.L(PortBody(portId), Material(materialId));

    internal static bool TryReadPortAndMaterial(SecsItem? body, out byte portId, out string materialId)
    {
        portId = 0;
        materialId = string.Empty;

        return body is { IsList: true, Count: 2 }
            && TryReadPort(body.Items[0], out portId)
            && TryReadText(body.Items[1], out materialId);
    }

    internal static SecsItem InquiryBody(uint dataId, uint length)
        => SecsItem.L(SecsItem.U4(dataId).Named("DATAID"), SecsItem.U4(length).Named("DATALENGTH"));

    internal static bool TryReadInquiry(SecsItem? body, out uint dataId, out ulong length)
    {
        dataId = 0;
        length = 0;

        return body is { IsList: true, Count: 2 }
            && TryReadNumber(body.Items[0], out dataId)
            && ServiceReplyItems.TryReadUnsigned(body.Items[1], ulong.MaxValue, out length);
    }

    /// <summary>Reads a reply that is one code, taking every code from <paramref name="last"/> up as that one.</summary>
    internal static byte ReadCode(SecsMessage reply, byte last)
        => reply.Item is { } item && ServiceReplyItems.TryReadUnsigned(item, byte.MaxValue, out var code)
            ? Math.Min((byte)code, last)
            : throw Unreadable(reply.S, reply.F);

    /// <summary>Reads text, telling an empty one from something that is no text.</summary>
    internal static bool TryReadText(SecsItem item, out string text)
    {
        text = string.Empty;

        if (item.IsList || (item.Count > 0 && !item.Format.IsText()))
        {
            return false;
        }

        if (item.Count > 0)
        {
            text = item.GetString().TrimEnd();
        }

        return true;
    }

    internal static bool TryReadNumber(SecsItem item, out uint value)
    {
        var isRead = ServiceReplyItems.TryReadUnsigned(item, uint.MaxValue, out var number);

        value = isRead ? (uint)number : 0;
        return isRead;
    }

    internal static byte? ReadByte(SecsItem item)
        => ServiceReplyItems.TryReadUnsigned(item, byte.MaxValue, out var value) ? (byte)value : null;

    // ------------------------------------------------------------------ the pieces

    /// <summary>Reads <c>{MF,{*{a,b,c}}}</c>.</summary>
    private static bool TryReadListing(
        SecsItem? body,
        out MaterialFormat? format,
        out string units,
        out List<SecsItem> entries)
    {
        format = null;
        units = string.Empty;
        entries = [];

        if (body is not { IsList: true, Count: 2 }
            || !TryReadFormat(body.Items[0], out format, out units)
            || !body.Items[1].IsList)
        {
            return false;
        }

        foreach (var entry in body.Items[1].Items)
        {
            if (entry is not { IsList: true, Count: 3 })
            {
                return false;
            }

            entries.Add(entry);
        }

        return true;
    }

    private static SecsItem Format(MaterialFormat? format, string units)
        => (units.Length > 0 ? SecsItem.A(units) : format is { } code ? SecsItem.B((byte)code) : SecsItem.B()).Named("MF");

    /// <summary>Reads <c>MF</c>, a code or the units in words. Nought is no code, and says nothing.</summary>
    private static bool TryReadFormat(SecsItem item, out MaterialFormat? format, out string units)
    {
        format = null;

        if (TryReadText(item, out units))
        {
            return true;
        }

        if (ReadByte(item) is not { } code)
        {
            return false;
        }

        format = code == 0 ? null : (MaterialFormat)Math.Min(code, (byte)MaterialFormat.Other);
        return true;
    }

    private static SecsItem Quantity(byte? quantity)
        => (quantity is { } known ? SecsItem.B(known) : SecsItem.B()).Named("QUA");

    /// <summary>Reads <c>QUA</c> where it is what the message is about: one nobody gave is none, and one that cannot be read is not.</summary>
    private static bool TryReadQuantity(SecsItem item, out byte? quantity)
    {
        quantity = ReadByte(item);

        return quantity is not null || item is { IsList: false, Count: 0 };
    }

    private static SecsItem Material(string materialId) => SecsItem.A(materialId).Named("MID");
}
