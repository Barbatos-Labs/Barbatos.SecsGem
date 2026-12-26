// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.DataSets;

/// <summary>One end of stream 13: it reads the other end's data sets, and gives its own to be read.</summary>
/// <remarks>
/// <para>
/// <strong>A data set is always read by the end that wants it.</strong> That end opens it under a handle, reads
/// until it is told that there is no more, and closes it. An end that wants to send one only says that there is
/// one, with <see cref="OfferAsync"/>, and the other end comes for it.
/// </para>
/// <para>
/// Both ends are the same type, because every message here goes either way. That is also so for a process
/// program too large for one message, which stream 7 names and stream 13 moves.
/// </para>
/// <para>
/// When the other end offers a data set and the store wants it, this end fetches it after the reply, hands it
/// to <see cref="IDataSetStore.SaveAsync"/> and raises <see cref="Received"/>.
/// </para>
/// </remarks>
public sealed class DataSetPeer
{
    /// <summary>What S13F6 has around its data: the header, the lists, the handle, the code and the checkpoint.</summary>
    private const int Envelope = 64;

    /// <summary>What an item adds to what is in it: a byte for its format and three for its length.</summary>
    private const int ItemHeader = 4;

    private readonly HsmsConnection _connection;
    private readonly IDataSetStore _store;
    private readonly DataSetOptions _options;
    private readonly TimeProvider _clock;
    private readonly ILogger _logger;
    private readonly DataSetHandles _handles;
    private readonly HashSet<string> _arriving = new(StringComparer.Ordinal);
    private CancellationTokenSource _reset = new();
    private uint _lastHandle;

    /// <summary>Initialises one end over a connection.</summary>
    /// <param name="connection">The link.</param>
    /// <param name="store">The data sets this end has.</param>
    /// <param name="options">How data sets are read, and how many may be open. <see langword="null"/> is the defaults.</param>
    /// <param name="timeProvider">The clock. <see langword="null"/> is the machine's.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> or <paramref name="store"/> is <see langword="null"/>.</exception>
    public DataSetPeer(
        HsmsConnection connection,
        IDataSetStore store,
        DataSetOptions? options = null,
        TimeProvider? timeProvider = null,
        ILogger<DataSetPeer>? logger = null)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _options = options ?? new DataSetOptions();
        _clock = timeProvider ?? TimeProvider.System;
        _logger = logger ?? NullLogger<DataSetPeer>.Instance;
        _handles = new DataSetHandles(_options, _clock);

        // A handle means something to the reader that chose it, and with the link the reader is gone. Kept, it
        // would be in the way of the next one.
        _connection.StateChanged += (_, change) =>
        {
            if (change.Previous is HsmsConnectionState.Selected)
            {
                Forget();
            }
        };
    }

    /// <summary>Raised when the other end is done with a data set of this end's.</summary>
    /// <remarks>
    /// The place to report that a file has been collected, or to delete it. The connection's next message waits
    /// until the handler returns.
    /// </remarks>
    public event EventHandler<DataSetClosedEventArgs>? Closed;

    /// <summary>Raised when a data set the other end offered has arrived, or has failed to.</summary>
    public event EventHandler<DataSetReceivedEventArgs>? Received;

    /// <summary>Gets every primary an end answers. They are the same for a host and a machine.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } =
    [
        (7, 37),    // Large Process Program Send
        (7, 39),    // Large Formatted Process Program Send
        (7, 41),    // Large Process Program Request
        (7, 43),    // Large Formatted Process Program Request
        (13, 1),    // Send Data Set Send
        (13, 3),    // Open Data Set Request
        (13, 5),    // Read Data Set Request
        (13, 7),    // Close Data Set Send
        (13, 9),    // Reset Data Set Send
    ];

    // ------------------------------------------------------------------ asking

    /// <summary>Reads a data set of the other end's from beginning to end - S13F3, F5 until there is no more, and F7.</summary>
    /// <param name="name">Which - <c>DSNAME</c>.</param>
    /// <param name="kind">What the data set is to be called at this end. It is not sent.</param>
    /// <param name="cancellationToken">Cancels the work. The data set is closed first.</param>
    /// <returns>The data set, or what the other end said instead.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">
    /// A reply could not be read, the data set is longer than <see cref="DataSetOptions.MaximumLength"/>, or a
    /// read gave nothing and did not say that it was the end.
    /// </exception>
    /// <remarks>
    /// The data set goes to the caller and not into this end's store. The other end is asked again when it says
    /// <see cref="DataSetAcknowledgement.TryLater"/>, as <see cref="DataSetOptions.MaximumRetries"/> says.
    /// </remarks>
    public async ValueTask<DataSetResult> ReceiveAsync(
        string name,
        DataSetKind kind = DataSetKind.Data,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(name);

        var opening = await PatientlyAsync(() => OpenAsync(name, 0, cancellationToken), static it => it.Acknowledgement, cancellationToken)
            .ConfigureAwait(false);

        if (!opening.IsAccepted)
        {
            return DataSetResult.Refused(opening.Acknowledgement);
        }

        await using var reader = opening.Reader;

        var content = new DataSetContentBuilder();

        while (true)
        {
            var before = content.Pieces;

            var (code, _) = await PatientlyAsync(() => ReadAsync(reader, content, cancellationToken), static it => it.Code, cancellationToken)
                .ConfigureAwait(false);

            if (code is not (DataSetAcknowledgement.Accepted or DataSetAcknowledgement.EndOfData))
            {
                return DataSetResult.Refused(code);
            }

            if (content.Length > _options.MaximumLength)
            {
                throw new SecsException($"Data set '{name}' is longer than the {_options.MaximumLength} bytes this end takes.");
            }

            if (code is DataSetAcknowledgement.EndOfData)
            {
                return DataSetResult.Found(new DataSet { Name = name, Kind = kind, Content = content.Build(reader.RecordType) });
            }

            if (content.Pieces == before)
            {
                // Asked again, it might answer that for ever.
                throw new SecsException($"A read of data set '{name}' gave nothing, and did not say that it was the end.");
            }
        }
    }

    /// <summary>Opens a data set of the other end's - S13F3, answered by S13F4.</summary>
    /// <param name="name">Which - <c>DSNAME</c>.</param>
    /// <param name="checkpoint">Where to begin - <c>CKPNT</c>: nought for the beginning, or what a read gave.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What reads it, or why it was not opened.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read, or is about another data set or handle.</exception>
    /// <remarks>
    /// For a data set too large to hold in memory, or a transfer that broke and is to go on.
    /// <see cref="ReceiveAsync"/> does the rest otherwise.
    /// </remarks>
    public async ValueTask<DataSetOpening> OpenAsync(string name, uint checkpoint = 0, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(name);

        var handle = Interlocked.Increment(ref _lastHandle);

        using var reply = await AskAsync(
            13,
            3,
            "OpenDataSetRequest",
            SecsItem.L(DataSetCodec.Handle(handle), DataSetCodec.Name(name), DataSetCodec.Checkpoint(checkpoint)),
            cancellationToken).ConfigureAwait(false);

        if (reply.Item is not { IsList: true, Count: 5 } body)
        {
            throw Unreadable(13, 4);
        }

        var code = ReadAcknowledgement(body[2], 4);

        if (code is not DataSetAcknowledgement.Accepted)
        {
            return new DataSetOpening(code, null);
        }

        RequireHandle(handle, body[0], 4);

        if (!DataSetCodec.TryReadText(body[1], out var about))
        {
            throw Unreadable(13, 4);
        }

        if (about.TrimEnd() != name.TrimEnd())
        {
            throw new SecsException($"S13F4 is about data set '{about}', and the question was about '{name}'.");
        }

        return DataSetCodec.ReadNumber(body[3]) is (0 or 1) and { } recordType && DataSetCodec.ReadLength(body[4]) is { } recordLength
            ? new DataSetOpening(code, new DataSetReader(this, handle, name, (DataSetRecordType)recordType, recordLength))
            : throw Unreadable(13, 4);
    }

    /// <summary>Tells the other end that a data set is here for it - S13F1, answered by S13F2.</summary>
    /// <param name="name">Which - <c>DSNAME</c>. The store has to have it by now.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the other end will come for it. <see cref="Closed"/> says when it has.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read, or is about another data set.</exception>
    public async ValueTask<DataSetAcknowledgement> OfferAsync(string name, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(name);

        using var reply = await AskAsync(13, 1, "SendDataSetSend", SecsItem.L(DataSetCodec.Name(name)), cancellationToken).ConfigureAwait(false);

        // Older editions of E5 printed neither S13F1 nor F2 with its list, and with none F2 is the code alone.
        if (reply.Item is not { IsList: true, Count: 2 } body)
        {
            return ReadAcknowledgement(reply.Item, 2);
        }

        var code = ReadAcknowledgement(body[1], 2);

        return code is DataSetAcknowledgement.Accepted && DataSetCodec.TryReadText(body[0], out var about) && about.TrimEnd() != name.TrimEnd()
            ? throw new SecsException($"S13F2 is about data set '{about}', and the question was about '{name}'.")
            : code;
    }

    /// <summary>Tells the other end that a large process program is here for it - S7F37 or S7F39.</summary>
    /// <param name="name">Which. The store has to have it by now.</param>
    /// <param name="kind">Whether it is a formatted one.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the other end will come for it. <see cref="Closed"/> says when it has.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a process program.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<LargeProcessProgramAcknowledgement> OfferProgramAsync(
        string name,
        DataSetKind kind = DataSetKind.ProcessProgram,
        CancellationToken cancellationToken = default)
        => AskAboutProgramAsync(IsFormatted(kind) ? (byte)39 : (byte)37, name, cancellationToken);

    /// <summary>Asks the other end to have a large process program ready - S7F41 or S7F43.</summary>
    /// <param name="name">Which.</param>
    /// <param name="kind">Whether a formatted one is wanted.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it is ready. After a yes, <see cref="ReceiveAsync"/> reads it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a process program.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    /// <remarks>
    /// The question makes a machine write its program out. Without it, there may be no data set of that name.
    /// </remarks>
    public ValueTask<LargeProcessProgramAcknowledgement> RequestProgramAsync(
        string name,
        DataSetKind kind = DataSetKind.ProcessProgram,
        CancellationToken cancellationToken = default)
        => AskAboutProgramAsync(IsFormatted(kind) ? (byte)43 : (byte)41, name, cancellationToken);

    /// <summary>Has both ends forget every data set that is open or on its way - S13F9, answered by S13F10.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the other end has done so, and this one.</returns>
    /// <remarks>For an end that has lost count: after it started again on a link that stayed up, for one.</remarks>
    public async ValueTask ResetAsync(CancellationToken cancellationToken = default)
    {
        using var reply = await AskAsync(13, 9, "ResetDataSetSend", null, cancellationToken).ConfigureAwait(false);

        Forget();
    }

    // --------------------------------------------------------------- answering

    /// <summary>Answers one of the primaries in <see cref="HandledMessages"/>.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="cancellationToken">
    /// Cancels the work. It has to be the one the connection gave the handler: a data set that was offered is
    /// fetched after this returns, for as long as the link is there.
    /// </param>
    /// <returns>A task that completes once the reply is on the wire.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transaction"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// A name that cannot be read is answered as one nobody knows, a checkpoint as one that is illegal, and a
    /// handle as one under which nothing is open.
    /// </remarks>
    public async ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        var (stream, function) = (transaction.S, transaction.F);

        if (!HandledMessages.Contains((stream, function)))
        {
            _logger.LogWarning("S{Stream}F{Function} reached the data set handler, which does not answer it.", stream, function);

            return;
        }

        Announce(_handles.CloseForgotten(), isReset: false);

        if (stream == 13 && function is 3 or 5 && !transaction.ReplyExpected)
        {
            // The data set is in the answers. Nobody asked for one.
            return;
        }

        var body = transaction.Message.Item;

        var answer = (stream, function) switch
        {
            (13, 1) => await AnswerOfferAsync(body, cancellationToken).ConfigureAwait(false),
            (13, 3) => await AnswerOpenAsync(body, cancellationToken).ConfigureAwait(false),
            (13, 5) => AnswerRead(body),
            (13, 7) => AnswerClose(body),
            (13, 9) => AnswerReset(),
            (_, 37) => await AnswerProgramOfferAsync(body, DataSetKind.ProcessProgram, cancellationToken).ConfigureAwait(false),
            (_, 39) => await AnswerProgramOfferAsync(body, DataSetKind.FormattedProcessProgram, cancellationToken).ConfigureAwait(false),
            (_, 41) => await AnswerProgramRequestAsync(body, DataSetKind.ProcessProgram, cancellationToken).ConfigureAwait(false),
            _ => await AnswerProgramRequestAsync(body, DataSetKind.FormattedProcessProgram, cancellationToken).ConfigureAwait(false),
        };

        using var reply = new SecsMessage(stream, (byte)(function + 1), replyExpected: false) { Name = answer.Name, Item = answer.Body };

        try
        {
            if (transaction.ReplyExpected)
            {
                await transaction.ReplyAsync(reply, cancellationToken).ConfigureAwait(false);
            }
        }
        catch when (answer.Wanted is not null)
        {
            Arrived(answer.Wanted.Name);
            throw;
        }

        if (answer.Wanted is { } wanted)
        {
            // Not awaited: the connection gives its handlers one message at a time, and the other end would have
            // no other question answered until the last of the data had come.
            _ = FetchAsync(wanted, Volatile.Read(ref _reset).Token, cancellationToken);
        }

        Announce(answer.Closed ?? [], isReset: function == 9);
    }

    /// <summary>Reads on into content that is being collected - S13F5, answered by S13F6.</summary>
    internal async ValueTask<(DataSetAcknowledgement Code, uint? Checkpoint)> ReadAsync(
        DataSetReader reader,
        DataSetContentBuilder content,
        CancellationToken cancellationToken)
    {
        var length = reader.RecordType is DataSetRecordType.Discrete
            ? Math.Max((uint)_options.ReadLength, reader.RecordLength)
            : (uint)_options.ReadLength;

        using var reply = await AskAsync(
            13,
            5,
            "ReadDataSetRequest",
            SecsItem.L(DataSetCodec.Handle(reader.Handle), DataSetCodec.ReadLength(length)),
            cancellationToken).ConfigureAwait(false);

        if (reply.Item is not { IsList: true, Count: 4 } body)
        {
            throw Unreadable(13, 6);
        }

        var code = ReadAcknowledgement(body[1], 6);

        if (code is not (DataSetAcknowledgement.Accepted or DataSetAcknowledgement.EndOfData))
        {
            return (code, null);
        }

        RequireHandle(reader.Handle, body[0], 6);

        if (!body[3].IsList)
        {
            throw Unreadable(13, 6);
        }

        foreach (var data in body[3].Items)
        {
            if (!DataSetCodec.TryAppend(data, content))
            {
                throw Unreadable(13, 6);
            }
        }

        return (code, DataSetCodec.ReadCheckpoint(body[2]));
    }

    /// <summary>Closes a data set of the other end's - S13F7, answered by S13F8.</summary>
    internal async ValueTask<DataSetAcknowledgement> CloseAsync(DataSetReader reader, CancellationToken cancellationToken)
    {
        using var reply = await AskAsync(
            13,
            7,
            "CloseDataSetSend",
            SecsItem.L(DataSetCodec.Handle(reader.Handle)),
            cancellationToken).ConfigureAwait(false);

        if (reply.Item is not { IsList: true, Count: 2 } body)
        {
            throw Unreadable(13, 8);
        }

        var code = ReadAcknowledgement(body[1], 8);

        if (code is DataSetAcknowledgement.Accepted)
        {
            RequireHandle(reader.Handle, body[0], 8);
        }

        return code;
    }

    internal void LogNotClosed(DataSetReader reader, Exception exception)
        => _logger.LogWarning(exception, "Data set {Name} could not be closed at the other end.", reader.Name);

    private async ValueTask<Reply> AnswerOfferAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        if (!DataSetCodec.TryReadName(body, out var name))
        {
            LogUnread(13, 1, "DSNAME");

            return Write(string.Empty, DataSetAcknowledgement.UnknownDataSet);
        }

        if (!Expect(name))
        {
            return Write(name, DataSetAcknowledgement.PendingTransaction);
        }

        var code = await AskStoreAsync(
            () => _store.InquireAsync(name, cancellationToken),
            name,
            DataSetAcknowledgement.CannotContinue,
            cancellationToken).ConfigureAwait(false);

        return Write(name, code) with { Wanted = Keep(name, DataSetKind.Data, code is DataSetAcknowledgement.Accepted) };

        static Reply Write(string name, DataSetAcknowledgement code)
            => new("SendDataSetAcknowledge", SecsItem.L(DataSetCodec.Name(name), DataSetCodec.Acknowledgement(code)));
    }

    private async ValueTask<Reply> AnswerProgramOfferAsync(SecsItem? body, DataSetKind kind, CancellationToken cancellationToken)
    {
        if (!DataSetCodec.TryReadName(body, out var name))
        {
            LogUnread(7, IsFormatted(kind) ? 39 : 37, "DSNAME");

            return Write(LargeProcessProgramAcknowledgement.ProgramNotFound);
        }

        if (!Expect(name))
        {
            // One is on its way under that name. Stream 7 has no code that says so.
            return Write(LargeProcessProgramAcknowledgement.PermissionNotGranted);
        }

        var code = await AskStoreAsync(
            () => _store.InquireProgramAsync(name, kind, cancellationToken),
            name,
            LargeProcessProgramAcknowledgement.PermissionNotGranted,
            cancellationToken).ConfigureAwait(false);

        return Write(code) with { Wanted = Keep(name, kind, code is LargeProcessProgramAcknowledgement.Accepted) };

        static Reply Write(LargeProcessProgramAcknowledgement code)
            => new("LargeProcessProgramAcknowledge", DataSetCodec.Acknowledgement(code));
    }

    private async ValueTask<Reply> AnswerProgramRequestAsync(SecsItem? body, DataSetKind kind, CancellationToken cancellationToken)
    {
        if (!DataSetCodec.TryReadName(body, out var name))
        {
            LogUnread(7, IsFormatted(kind) ? 43 : 41, "DSNAME");

            return Write(LargeProcessProgramAcknowledgement.ProgramNotFound);
        }

        return Write(await AskStoreAsync(
            () => _store.PrepareProgramAsync(name, kind, cancellationToken),
            name,
            LargeProcessProgramAcknowledgement.PermissionNotGranted,
            cancellationToken).ConfigureAwait(false));

        static Reply Write(LargeProcessProgramAcknowledgement code)
            => new("LargeProcessProgramRequestAcknowledge", DataSetCodec.Acknowledgement(code));
    }

    private async ValueTask<Reply> AnswerOpenAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        if (body is not { IsList: true, Count: 3 })
        {
            LogUnread(13, 3, "The message");

            return Write(null, string.Empty, DataSetAcknowledgement.CannotContinue);
        }

        var isNamed = DataSetCodec.TryReadText(body[1], out var name);

        if (DataSetCodec.ReadNumber(body[0]) is not { } handle)
        {
            // Opened under no handle, it could be neither read nor closed.
            LogUnread(13, 3, "HANDLE");

            return Write(null, name, DataSetAcknowledgement.CannotContinue);
        }

        if (!isNamed)
        {
            LogUnread(13, 3, "DSNAME");

            return Write(body[0], name, DataSetAcknowledgement.UnknownDataSet);
        }

        if (DataSetCodec.ReadCheckpoint(body[2]) is not { } checkpoint)
        {
            LogUnread(13, 3, "CKPNT");

            return Write(body[0], name, DataSetAcknowledgement.IllegalCheckpoint);
        }

        if (_handles.Inquire(handle, name) is not DataSetAcknowledgement.Accepted and var refusal)
        {
            return Write(body[0], name, refusal);
        }

        var found = await AskStoreAsync(
            () => _store.GetAsync(name, cancellationToken),
            name,
            DataSetResult.Refused(DataSetAcknowledgement.CannotContinue),
            cancellationToken).ConfigureAwait(false);

        if (!found.IsAccepted)
        {
            return Write(body[0], name, found.Acknowledgement);
        }

        var content = found.DataSet.Content;

        if (content.End > uint.MaxValue)
        {
            _logger.LogError("Data set {Name} is longer than a checkpoint can say, and cannot be read by the other end.", name);

            return Write(body[0], name, DataSetAcknowledgement.CannotContinue);
        }

        if (checkpoint > content.End)
        {
            return Write(body[0], name, DataSetAcknowledgement.IllegalCheckpoint);
        }

        _handles.Add(handle, found.DataSet, checkpoint);

        return Write(
            body[0],
            name,
            DataSetAcknowledgement.Accepted,
            content.RecordType,
            content.RecordType is DataSetRecordType.Discrete ? (uint)content.RecordLength : (uint)_options.MaximumReadLength);

        static Reply Write(
            SecsItem? handle,
            string name,
            DataSetAcknowledgement code,
            DataSetRecordType recordType = DataSetRecordType.Stream,
            uint recordLength = 0)
            => new("OpenDataSetData", SecsItem.L(
                DataSetCodec.Echo(handle),
                DataSetCodec.Name(name),
                DataSetCodec.Acknowledgement(code),
                SecsItem.U1((byte)recordType).Named("RTYPE"),
                SecsItem.U4(recordLength).Named("RECLEN")));
    }

    private Reply AnswerRead(SecsItem? body)
    {
        if (body is not { IsList: true, Count: 2 } || DataSetCodec.ReadNumber(body[0]) is not { } handle)
        {
            LogUnread(13, 5, "HANDLE");

            return Write(null, DataSetAcknowledgement.NotOpen, 0, []);
        }

        if (_handles.Use(handle) is not { } open)
        {
            return Write(body[0], DataSetAcknowledgement.NotOpen, 0, []);
        }

        if (open.IsAtEnd)
        {
            return Write(body[0], DataSetAcknowledgement.EndOfData, open.Position, []);
        }

        List<SecsItem> data = [];

        if (DataSetCodec.ReadLength(body[1]) is { } length)
        {
            data = Take(open, length);
        }
        else
        {
            LogUnread(13, 5, "READLN");
        }

        // Nothing was taken, so the next record is longer than was asked for, or than a message of this link.
        return Write(body[0], data.Count > 0 ? DataSetAcknowledgement.Accepted : DataSetAcknowledgement.CannotContinue, open.Position, data);

        static Reply Write(SecsItem? handle, DataSetAcknowledgement code, uint checkpoint, List<SecsItem> data)
            => new("ReadDataSetData", SecsItem.L(
                DataSetCodec.Echo(handle),
                DataSetCodec.Acknowledgement(code),
                DataSetCodec.Checkpoint(checkpoint),
                SecsItem.L([.. data])));
    }

    /// <summary>Takes the next bytes of a stream as one item, or as many of the next records as there is room for.</summary>
    private List<SecsItem> Take(DataSetHandles.Open open, uint length)
    {
        var content = open.DataSet.Content;

        // An answer longer than the link takes would never reach the reader.
        var room = (long)_connection.MaxMessageLength - Envelope;

        if (content.RecordType is DataSetRecordType.Stream)
        {
            var taken = (int)Math.Min(Math.Min(length, _options.MaximumReadLength), Math.Min(content.Length - open.Position, room - ItemHeader));

            if (taken <= 0)
            {
                return [];
            }

            var piece = DataSetCodec.Data(content, open.Position, taken);
            open.Position += (uint)taken;

            return [piece];
        }

        List<SecsItem> records = [];
        var asked = (long)length;
        var given = 0L;

        while (!open.IsAtEnd)
        {
            var index = (int)open.Position;
            var record = content.GetRecordLength(index);

            asked -= record;
            given += record + ItemHeader;

            // The first is given whatever this end gives at once, because a record is not divided. The headers
            // count, or an answer could have any number of records with nothing in them.
            if (asked < 0 || given > room || (records.Count > 0 && given > _options.MaximumReadLength))
            {
                break;
            }

            records.Add(DataSetCodec.Data(content, content.Start(index), record));
            open.Position++;
        }

        return records;
    }

    private Reply AnswerClose(SecsItem? body)
    {
        // The list around the one item may be missing here too.
        var handle = body is { IsList: true, Count: 1 } ? body[0] : body;
        var closed = handle is not null && DataSetCodec.ReadNumber(handle) is { } number ? _handles.Close(number) : null;

        return new Reply(
            "CloseDataSetAcknowledge",
            SecsItem.L(
                DataSetCodec.Echo(handle),
                DataSetCodec.Acknowledgement(closed is null ? DataSetAcknowledgement.NotOpen : DataSetAcknowledgement.Accepted)),
            Closed: closed is null ? null : [closed]);
    }

    private Reply AnswerReset() => new("ResetDataSetAcknowledge", null, Closed: Abandon());

    // --------------------------------------------------------------- the pieces

    /// <summary>Counts a data set as on its way, unless one of that name is already.</summary>
    private bool Expect(string name)
    {
        lock (_arriving)
        {
            return _arriving.Add(name);
        }
    }

    private void Arrived(string name)
    {
        lock (_arriving)
        {
            _arriving.Remove(name);
        }
    }

    /// <summary>Gives what is to be fetched, or takes the name back when it is not wanted.</summary>
    private Wanted? Keep(string name, DataSetKind kind, bool isWanted)
    {
        if (isWanted)
        {
            return new Wanted(name, kind);
        }

        Arrived(name);

        return null;
    }

    /// <summary>Fetches a data set the other end offered. Nobody is waiting, so what became of it is an event.</summary>
    private async Task FetchAsync(Wanted wanted, CancellationToken reset, CancellationToken cancellationToken)
    {
        // Off the loop that is running the handler before anything here can take time.
        await Task.Yield();

        var (name, kind) = wanted;
        DataSetReceivedEventArgs came;

        try
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, reset);
            var result = await ReceiveAsync(name, kind, stop.Token).ConfigureAwait(false);

            if (result.IsAccepted)
            {
                await _store.SaveAsync(result.DataSet, stop.Token).ConfigureAwait(false);
            }
            else
            {
                _logger.LogWarning("The other end offered data set {Name} and then said {Code}.", name, result.Acknowledgement);
            }

            came = new DataSetReceivedEventArgs(name, kind, result.Acknowledgement, null);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Data set {Name} was offered and is not here.", name);

            came = new DataSetReceivedEventArgs(name, kind, DataSetAcknowledgement.CannotContinue, exception);
        }

        // Before it is announced, so that a handler finds the name free.
        Arrived(name);
        Raise(Received, came);
    }

    /// <summary>Closes what the other end has open and stops what is on its way here.</summary>
    private IReadOnlyList<DataSetHandles.Open> Abandon()
    {
        Interlocked.Exchange(ref _reset, new CancellationTokenSource()).Cancel();

        return _handles.CloseAll();
    }

    private void Forget() => Announce(Abandon(), isReset: true);

    private void Announce(IReadOnlyList<DataSetHandles.Open> closed, bool isReset)
    {
        foreach (var open in closed)
        {
            Raise(Closed, new DataSetClosedEventArgs(open.DataSet.Name, isComplete: open.IsAtEnd && !isReset));
        }
    }

    private void Raise<T>(EventHandler<T>? handlers, T args)
    {
        try
        {
            handlers?.Invoke(this, args);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "A handler of a data set event failed.");
        }
    }

    /// <summary>Asks the store, and takes what it throws for an answer.</summary>
    private async ValueTask<T> AskStoreAsync<T>(Func<ValueTask<T>> ask, string name, T failed, CancellationToken cancellationToken)
    {
        try
        {
            return await ask().ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(exception, "The store failed when it was asked about data set {Name}.", name);

            return failed;
        }
    }

    /// <summary>Asks again for as long as the answer is to try later.</summary>
    private async ValueTask<T> PatientlyAsync<T>(Func<ValueTask<T>> ask, Func<T, DataSetAcknowledgement> read, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            var answer = await ask().ConfigureAwait(false);

            if (read(answer) is not DataSetAcknowledgement.TryLater || attempt == _options.MaximumRetries)
            {
                return answer;
            }

            await Task.Delay(_options.RetryDelay, _clock, cancellationToken).ConfigureAwait(false);
        }
    }

    private async ValueTask<LargeProcessProgramAcknowledgement> AskAboutProgramAsync(byte function, string name, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(name);

        using var reply = await AskAsync(7, function, function < 41 ? "LargeProcessProgramSend" : "LargeProcessProgramRequest", DataSetCodec.Name(name), cancellationToken)
            .ConfigureAwait(false);

        return DataSetCodec.ReadCode(reply.Item) is { } code
            ? (LargeProcessProgramAcknowledgement)Math.Min(code, (byte)LargeProcessProgramAcknowledgement.Other)
            : throw Unreadable(7, function + 1);
    }

    private async ValueTask<SecsMessage> AskAsync(byte stream, byte function, string name, SecsItem? body, CancellationToken cancellationToken)
    {
        using var primary = new SecsMessage(stream, function, replyExpected: true) { Name = name, Item = body };

        return await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);
    }

    private static bool IsFormatted(DataSetKind kind)
        => kind switch
        {
            DataSetKind.ProcessProgram => false,
            DataSetKind.FormattedProcessProgram => true,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Only a process program goes by stream 7."),
        };

    private static DataSetAcknowledgement ReadAcknowledgement(SecsItem? item, int function)
        => DataSetCodec.ReadCode(item) is { } code
            ? (DataSetAcknowledgement)Math.Min(code, (byte)DataSetAcknowledgement.Other)
            : throw Unreadable(13, function);

    /// <summary>Refuses an answer about something else. A refusal may leave the handle out, and is not looked at.</summary>
    private static void RequireHandle(uint handle, SecsItem given, int function)
    {
        if (DataSetCodec.ReadNumber(given) is not { } about)
        {
            throw Unreadable(13, function);
        }

        if (about != handle)
        {
            throw new SecsException($"S13F{function} is about handle {about}, and the question was about {handle}.");
        }
    }

    private void LogUnread(int stream, int function, string field)
        => _logger.LogWarning("{Field} of S{Stream}F{Function} could not be read. It was refused.", field, stream, function);

    private static SecsException Unreadable(int stream, int function) => new($"S{stream}F{function} arrived with a body this end could not read.");

    private readonly record struct Reply(string Name, SecsItem? Body, Wanted? Wanted = null, IReadOnlyList<DataSetHandles.Open>? Closed = null);

    private sealed record Wanted(string Name, DataSetKind Kind);
}
