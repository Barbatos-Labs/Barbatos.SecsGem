// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGem.Internal;
using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.DataSets;

/// <summary>Reads and writes the bodies of S13F11 to F16.</summary>
/// <remarks>
/// A list is read whole or not at all. In S13F15 an empty list of columns or of keys means all of them, and in
/// the others an element is known by its place.
/// </remarks>
internal static class DataTableCodec
{
    // ------------------------------------------------------------------ writing

    internal static SecsItem Inquire(uint dataId, string objectSpecification, uint length)
        => SecsItem.L(DataId(dataId), Owner(objectSpecification), SecsItem.U4(length).Named("DATALENGTH"));

    internal static SecsItem Transfer(DataTableTransfer transfer)
        => SecsItem.L(
            DataId(transfer.DataId),
            Owner(transfer.ObjectSpecification),
            Type(transfer.Table.Type),
            Id(transfer.Table.Id),
            Command(transfer.Command),
            Attributes(transfer.Table.Attributes),
            Columns(transfer.Table.Columns),
            Rows(transfer.Table.Rows));

    internal static SecsItem Request(DataTableRequest request)
        => SecsItem.L(
            DataId(request.DataId),
            Owner(request.ObjectSpecification),
            Type(request.Type),
            Id(request.Id),
            Command(request.Command),
            Columns(request.Columns),
            SecsItem.L([.. request.Keys.Select(static key => key.Named("TBLELT"))]));

    internal static SecsItem Table(string type, string id, DataTable? table, DataTableReply reply)
        => SecsItem.L(
            Type(type),
            Id(id),
            Attributes(table?.Attributes ?? []),
            Columns(table?.Columns ?? []),
            Rows(table?.Rows ?? []),
            Reply(reply));

    internal static SecsItem Reply(DataTableReply reply)
        => SecsItem.L(SecsItem.U1(reply.IsAccepted ? (byte)0 : (byte)1).Named("TBLACK"), ServiceReplyItems.Errors(reply.Errors));

    // ------------------------------------------------------------------ reading

    /// <summary>Reads S13F13, or names the field that could not be read.</summary>
    internal static string? ReadTransfer(SecsItem? body, out DataTableTransfer transfer)
    {
        transfer = null!;

        if (body is not { IsList: true, Count: 8 })
        {
            return "the message";
        }

        if (ReadHead(body, out var objectSpecification, out var type, out var id, out var command) is { } unread)
        {
            return unread;
        }

        if (ReadContents(body, 5, out var attributes, out var columns, out var rows) is { } unreadable)
        {
            return unreadable;
        }

        transfer = new DataTableTransfer
        {
            DataId = ReadDataId(body[0]),
            ObjectSpecification = objectSpecification,
            Command = command,
            Table = new DataTable { Type = type, Id = id, Attributes = attributes, Columns = columns, Rows = rows },
        };

        return null;
    }

    /// <summary>Reads S13F15, or names the field that could not be read.</summary>
    internal static string? ReadRequest(SecsItem? body, out DataTableRequest request)
    {
        request = null!;

        if (body is not { IsList: true, Count: 7 })
        {
            return "the message";
        }

        if (ReadHead(body, out var objectSpecification, out var type, out var id, out var command) is { } unread)
        {
            return unread;
        }

        if (!TryReadColumns(body[5], out var columns))
        {
            return "COLHDR";
        }

        if (!body[6].IsList)
        {
            return "TBLELT";
        }

        request = new DataTableRequest
        {
            DataId = ReadDataId(body[0]),
            ObjectSpecification = objectSpecification,
            Type = type,
            Id = id,
            Command = command,
            Columns = columns,
            Keys = [.. body[6].Items],
        };

        return null;
    }

    /// <summary>Reads the attributes, the columns and the rows, which are next to each other.</summary>
    internal static string? ReadContents(
        SecsItem body,
        int at,
        out IReadOnlyList<ObjectAttribute> attributes,
        out IReadOnlyList<string> columns,
        out IReadOnlyList<IReadOnlyList<SecsItem>> rows)
    {
        columns = [];
        rows = [];

        if (!TryReadAttributes(body[at], out attributes))
        {
            return "ATTRID";
        }

        if (!TryReadColumns(body[at + 1], out columns))
        {
            return "COLHDR";
        }

        if (!body[at + 2].IsList)
        {
            return "TBLELT";
        }

        List<IReadOnlyList<SecsItem>> read = new(body[at + 2].Count);

        foreach (var row in body[at + 2].Items)
        {
            if (!row.IsList)
            {
                return "TBLELT";
            }

            read.Add([.. row.Items]);
        }

        rows = read;

        return null;
    }

    /// <summary>Reads <c>{TBLACK,{*{ERRCODE,ERRTEXT}}}</c>. Nought is a yes, and nothing else is.</summary>
    internal static DataTableReply? ReadReply(SecsItem? item)
        => item is { IsList: true, Count: 2 } && DataSetCodec.ReadCode(item[0]) is { } code && ServiceReplyItems.ReadErrors(item[1]) is { } errors
            ? new DataTableReply { IsAccepted = code == 0, Errors = errors }
            : null;

    private static string? ReadHead(
        SecsItem body,
        out string objectSpecification,
        out string type,
        out string id,
        out DataTableCommand command)
    {
        type = id = string.Empty;
        command = default;

        if (!DataSetCodec.TryReadText(body[1], out objectSpecification))
        {
            return "OBJSPEC";
        }

        if (!DataSetCodec.TryReadText(body[2], out type))
        {
            return "TBLTYP";
        }

        if (!DataSetCodec.TryReadText(body[3], out id))
        {
            return "TBLID";
        }

        if (!ServiceReplyItems.TryReadUnsigned(body[4], (ulong)DataTableCommand.ReplaceColumns, out var number))
        {
            return "TBLCMD";
        }

        command = (DataTableCommand)number;

        return null;
    }

    private static uint? ReadDataId(SecsItem item)
        => ServiceReplyItems.TryReadUnsigned(item, uint.MaxValue, out var dataId) ? (uint)dataId : null;

    private static bool TryReadColumns(SecsItem item, out IReadOnlyList<string> columns)
    {
        columns = [];

        if (!item.IsList)
        {
            return false;
        }

        List<string> read = new(item.Count);

        foreach (var header in item.Items)
        {
            if (!DataSetCodec.TryReadText(header, out var text))
            {
                return false;
            }

            read.Add(text);
        }

        columns = read;

        return true;
    }

    /// <summary>Reads the attributes. A number for a name is its digits.</summary>
    private static bool TryReadAttributes(SecsItem item, out IReadOnlyList<ObjectAttribute> attributes)
    {
        attributes = [];

        if (!item.IsList)
        {
            return false;
        }

        List<ObjectAttribute> read = new(item.Count);

        foreach (var entry in item.Items)
        {
            if (entry is not { IsList: true, Count: 2 })
            {
                return false;
            }

            if (!DataSetCodec.TryReadText(entry[0], out var name))
            {
                if (DataSetCodec.ReadNumber(entry[0]) is not { } number)
                {
                    return false;
                }

                name = number.ToString(CultureInfo.InvariantCulture);
            }

            read.Add(new ObjectAttribute { Name = name, Value = entry[1] });
        }

        attributes = read;

        return true;
    }

    private static SecsItem DataId(uint? dataId) => SecsItem.U4(dataId ?? 0).Named("DATAID");

    private static SecsItem Owner(string objectSpecification) => SecsItem.A(objectSpecification).Named("OBJSPEC");

    private static SecsItem Type(string type) => SecsItem.A(type).Named("TBLTYP");

    private static SecsItem Id(string id) => SecsItem.A(id).Named("TBLID");

    private static SecsItem Command(DataTableCommand command) => SecsItem.U1((byte)command).Named("TBLCMD");

    private static SecsItem Columns(IReadOnlyList<string> columns)
        => SecsItem.L([.. columns.Select(static header => SecsItem.A(header).Named("COLHDR"))]);

    private static SecsItem Rows(IReadOnlyList<IReadOnlyList<SecsItem>> rows)
        => SecsItem.L([.. rows.Select(static row => SecsItem.L([.. row.Select(static element => element.Named("TBLELT"))]))]);

    private static SecsItem Attributes(IReadOnlyList<ObjectAttribute> attributes)
        => SecsItem.L([.. attributes.Select(static attribute => SecsItem.L(
            SecsItem.A(attribute.Name).Named("ATTRID"),
            attribute.Value.Named("ATTRDATA")))]);
}
