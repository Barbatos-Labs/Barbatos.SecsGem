// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Objects;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.DataSets;

/// <summary>One end of the tables of stream 13: S13F11 to F16.</summary>
/// <remarks>
/// <para>
/// These have a stream in common with data sets and nothing else: a table goes in one message, with its
/// elements as items. Which tables there are, and what is in them, is for a machine's own manual to say, or for
/// a standard that uses them.
/// </para>
/// <para>Both ends are the same type, because every message here goes either way.</para>
/// </remarks>
public sealed class DataTablePeer
{
    private readonly HsmsConnection _connection;
    private readonly IDataTableService? _tables;
    private readonly ILogger _logger;

    /// <summary>Initialises one end over a connection.</summary>
    /// <param name="connection">The link.</param>
    /// <param name="tables">The tables this end has. <see langword="null"/> for an end that only asks and sends.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
    public DataTablePeer(HsmsConnection connection, IDataTableService? tables = null, ILogger<DataTablePeer>? logger = null)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _tables = tables;
        _logger = logger ?? NullLogger<DataTablePeer>.Instance;
    }

    /// <summary>Gets every primary an end with tables answers.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } =
    [
        (13, 11),   // Data Set Object Multi-block Inquire
        (13, 13),   // Table Data Send
        (13, 15),   // Table Data Request
    ];

    /// <summary>Sends a table, or part of one - S13F13, answered by S13F14.</summary>
    /// <param name="transfer">The table, and what is to be done with it. Its items are disposed with the message.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the other end did it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transfer"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<DataTableReply> SendAsync(DataTableTransfer transfer, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transfer);

        using var reply = await AskAsync(13, "TableDataSend", DataTableCodec.Transfer(transfer), cancellationToken).ConfigureAwait(false);

        return DataTableCodec.ReadReply(reply.Item) ?? throw Unreadable(14);
    }

    /// <summary>Asks for a table, or part of one - S13F15, answered by S13F16.</summary>
    /// <param name="request">Which. Its items are disposed with the message.</param>
    /// <param name="read">Is given the table while its items are there to read. Copy what is kept.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether there was one. <paramref name="read"/> has been called if there was, and not otherwise.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> or <paramref name="read"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read, or is about another table.</exception>
    public async ValueTask<DataTableReply> RequestAsync(
        DataTableRequest request,
        Action<DataTable> read,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(read);

        using var reply = await AskAsync(15, "TableDataRequest", DataTableCodec.Request(request), cancellationToken).ConfigureAwait(false);

        if (reply.Item is not { IsList: true, Count: 6 } body || DataTableCodec.ReadReply(body[5]) is not { } answer)
        {
            throw Unreadable(16);
        }

        if (!answer.IsAccepted)
        {
            return answer;
        }

        if (!DataSetCodec.TryReadText(body[0], out var type)
            || !DataSetCodec.TryReadText(body[1], out var id)
            || DataTableCodec.ReadContents(body, 2, out var attributes, out var columns, out var rows) is not null)
        {
            throw Unreadable(16);
        }

        if (type.TrimEnd() != request.Type.TrimEnd() || id.TrimEnd() != request.Id.TrimEnd())
        {
            throw new SecsException($"S13F16 is about table '{id}' of type '{type}', and the question was about '{request.Id}' of type '{request.Type}'.");
        }

        read(new DataTable { Type = type, Id = id, Attributes = attributes, Columns = columns, Rows = rows });

        return answer;
    }

    /// <summary>Asks whether a long S13F13 may be sent - S13F11, answered by S13F12.</summary>
    /// <param name="dataId">The number that message will have - <c>DATAID</c>.</param>
    /// <param name="length">How long it is, in bytes - <c>DATALENGTH</c>.</param>
    /// <param name="objectSpecification">Which object the table belongs to - <c>OBJSPEC</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="objectSpecification"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    /// <remarks>Not needed on HSMS, which has no blocks. It is here for a machine that insists on being asked.</remarks>
    public async ValueTask<ObjectServiceGrant> InquireAsync(
        uint dataId,
        uint length,
        string objectSpecification = "",
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(objectSpecification);

        using var reply = await AskAsync(
            11,
            "DataSetObjectMultiBlockInquire",
            DataTableCodec.Inquire(dataId, objectSpecification, length),
            cancellationToken).ConfigureAwait(false);

        return DataSetCodec.ReadCode(reply.Item) is { } code
            ? (ObjectServiceGrant)Math.Min(code, (byte)ObjectServiceGrant.Other)
            : throw Unreadable(12);
    }

    /// <summary>Answers one of the primaries in <see cref="HandledMessages"/>.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the reply is on the wire.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transaction"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">This end was made without tables.</exception>
    /// <remarks>
    /// A message that cannot be read is answered as a failure that names the field, and nothing of it reaches the
    /// tables.
    /// </remarks>
    public async ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        var tables = _tables ?? throw new InvalidOperationException("This end was made without tables, and has none to answer with.");
        var function = transaction.F;

        if (!HandledMessages.Contains((transaction.S, function)))
        {
            _logger.LogWarning("S{Stream}F{Function} reached the table handler, which does not answer it.", transaction.S, function);

            return;
        }

        if (function == 15 && !transaction.ReplyExpected)
        {
            // The table is the answer. Nobody asked for one.
            return;
        }

        var body = transaction.Message.Item;

        var (name, item) = function switch
        {
            11 => ("DataSetObjectMultiBlockGrant", await AnswerInquireAsync(tables, body, cancellationToken).ConfigureAwait(false)),
            13 => ("TableDataAcknowledge", await AnswerTransferAsync(tables, body, cancellationToken).ConfigureAwait(false)),
            _ => ("TableData", await AnswerRequestAsync(tables, body, cancellationToken).ConfigureAwait(false)),
        };

        using var reply = new SecsMessage(13, (byte)(function + 1), replyExpected: false) { Name = name, Item = item };

        if (transaction.ReplyExpected)
        {
            await transaction.ReplyAsync(reply, cancellationToken).ConfigureAwait(false);
        }
    }

    private async ValueTask<SecsItem> AnswerInquireAsync(IDataTableService tables, SecsItem? body, CancellationToken cancellationToken)
    {
        // DATAID names the message the grant is for, so one that cannot be read is granted nothing.
        if (body is not { IsList: true, Count: 3 }
            || DataSetCodec.ReadCheckpoint(body[0]) is not { } dataId
            || !DataSetCodec.TryReadText(body[1], out var objectSpecification)
            || DataSetCodec.ReadLength(body[2]) is not { } length)
        {
            _logger.LogWarning("S13F11 arrived with a body this end could not read. Nothing was granted.");

            return Write(ObjectServiceGrant.DuplicateDataId);
        }

        return Write(await AskTablesAsync(
            () => tables.InquireAsync(dataId, objectSpecification, length, cancellationToken),
            static () => ObjectServiceGrant.Busy,
            cancellationToken).ConfigureAwait(false));

        static SecsItem Write(ObjectServiceGrant grant) => SecsItem.B((byte)grant).Named("GRANT");
    }

    private async ValueTask<SecsItem> AnswerTransferAsync(IDataTableService tables, SecsItem? body, CancellationToken cancellationToken)
        => DataTableCodec.Reply(DataTableCodec.ReadTransfer(body, out var transfer) is { } unread
            ? Unread(unread)
            : await AskTablesAsync(() => tables.ReceiveAsync(transfer, cancellationToken), Failed, cancellationToken).ConfigureAwait(false));

    private async ValueTask<SecsItem> AnswerRequestAsync(IDataTableService tables, SecsItem? body, CancellationToken cancellationToken)
    {
        if (DataTableCodec.ReadRequest(body, out var request) is { } unread)
        {
            var isWhole = body is { IsList: true, Count: 7 };

            return DataTableCodec.Table(
                isWhole && DataSetCodec.TryReadText(body![2], out var type) ? type : string.Empty,
                isWhole && DataSetCodec.TryReadText(body![3], out var id) ? id : string.Empty,
                null,
                Unread(unread));
        }

        var result = await AskTablesAsync(
            () => tables.GetAsync(request, cancellationToken),
            static () => DataTableResult.Refused([.. Failed().Errors]),
            cancellationToken).ConfigureAwait(false);

        // Under the name it was asked for by, which is what the other end holds the answer against.
        return DataTableCodec.Table(request.Type, request.Id, result.Table, result.Reply);
    }

    private async ValueTask<T> AskTablesAsync<T>(Func<ValueTask<T>> ask, Func<T> failed, CancellationToken cancellationToken)
    {
        try
        {
            return await ask().ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(exception, "The tables failed when they were asked; answering that it failed.");

            return failed();
        }
    }

    private async ValueTask<SecsMessage> AskAsync(byte function, string name, SecsItem body, CancellationToken cancellationToken)
    {
        using var primary = new SecsMessage(13, function, replyExpected: true) { Name = name, Item = body };

        return await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);
    }

    private static DataTableReply Unread(string field)
        => DataTableReply.Refused(new ServiceError(ServiceErrorCodes.ParametersImproperlySpecified, $"{field} could not be read."));

    private static DataTableReply Failed()
        => DataTableReply.Refused(new ServiceError(ServiceErrorCodes.FailedDueToErrors, "It failed."));

    private static SecsException Unreadable(int function) => new($"S13F{function} arrived with a body this end could not read.");
}
