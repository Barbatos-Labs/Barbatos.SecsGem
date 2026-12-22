// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.DataSets;

/// <summary>
/// The host side of data set transfer: the end that drives every transaction.
/// </summary>
/// <remarks>
/// <para>
/// Eight methods for eight primaries - the open is one method because S13F1 and S13F5 differ by a
/// field and a direction, and both are answered by a grant; and the blocked send of S13F9 is two,
/// one block at a time and a whole data set cut into blocks after its open.
/// </para>
/// <para>
/// <strong>The sequence is documented and not enforced.</strong> E5 names the steps and this class
/// will send them in whatever order it is asked to, which is the choice
/// <c>Barbatos.SecsGem.Material</c> makes about streams 3 and 4 and the opposite of the one
/// <c>Barbatos.SecsGem.Carriers</c> makes about E87. The difference is always what there is to
/// check against: E87 defines state machines, and stream 13 is sixteen message rows with no state
/// model anywhere in this reference. A host that refused to send S13F3 before S13F1 would be
/// enforcing this library's reading of the function names.
/// </para>
/// <para>
/// What this end does do is read its replies properly. A reply that carries no code at all is a
/// <see cref="SecsException"/> rather than a guess, and S13F8 is checked for echoing back the
/// identifiers it was asked with - the rule <c>Barbatos.SecsGem.Objects</c> already keeps for
/// S2F64, and the only correlation stream 13 offers.
/// </para>
/// <para>
/// One instance sits on one <see cref="HsmsConnection"/>. It holds nothing that needs releasing
/// and is not disposable.
/// </para>
/// </remarks>
public sealed class DataSetHost
{
    private readonly HsmsConnection _connection;
    private readonly ILogger _logger;
    private int _dataId;

    /// <summary>Initialises the host side over a connection.</summary>
    /// <param name="connection">The link.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
    public DataSetHost(HsmsConnection connection, ILogger<DataSetHost>? logger = null)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _logger = logger ?? NullLogger<DataSetHost>.Instance;
    }

    /// <summary>Every primary this end answers: none.</summary>
    /// <remarks>
    /// <para>
    /// Empty, and that is the fact rather than an omission. All eight of stream 13's primaries are
    /// marked host to equipment in the catalogue and all eight replies the other way, so nothing in
    /// this stream ever arrives at a host unasked - not a report, not an error, not a notification
    /// that a new data set exists. This is one of two ends in this repository with nothing to
    /// declare - <c>ControlProgramHost</c> is the other, stream 8 being the other one-way stream -
    /// and <c>AddDataSetHost</c> accordingly adds no route to the message table.
    /// </para>
    /// <para>
    /// It is still here, and still public, because that claim is worth asserting in a test rather
    /// than leaving in a comment.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } = [];

    /// <summary>Opens a data set - S13F1 or S13F5, answered by S13F2 or S13F6.</summary>
    /// <param name="dataSetId">Which data set - <c>DSID</c>.</param>
    /// <param name="mode">Whether this is an open to send into or an open to read from.</param>
    /// <param name="length">How long the data set is - <c>LENGTH</c>. Carried by S13F1 only, and ignored for an open to read.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The grant, and for an open to read the length the equipment says the data set is.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not one of the two.</exception>
    /// <exception cref="SecsException">The reply carried no grant code.</exception>
    /// <remarks>
    /// Worth doing before a large data set rather than after: the open carries the length, so an
    /// equipment with no room can refuse for the price of two small messages. On an open to read,
    /// a refusal is <see cref="DataSetGrant.NoSpace"/> whether the equipment is unwilling or simply
    /// does not have that data set - <c>GRANT6</c> has no code for the second, which is what
    /// <see cref="StatusAsync"/> is for.
    /// </remarks>
    public async ValueTask<DataSetOpening> OpenAsync(
        uint dataSetId,
        DataSetOpenMode mode,
        uint length = 0,
        CancellationToken cancellationToken = default)
    {
        var (function, name, body) = mode switch
        {
            DataSetOpenMode.Send => (
                (byte)1,
                "OpenDataSetSend",
                DataSetCodec.OpenSendBody(dataSetId, length)),
            DataSetOpenMode.Request => (
                (byte)5,
                "OpenDataSetRequest",
                DataSetCodec.DataSetIdBody(dataSetId)),
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Stream 13 has two opens: S13F1 and S13F5."),
        };

        using var reply = await RequestAsync(
            new SecsMessage(13, function, replyExpected: true) { Name = name, Item = body },
            cancellationToken).ConfigureAwait(false);

        if (!DataSetCodec.TryReadOpening(reply.Item, out var code, out var declared))
        {
            throw new SecsException($"S13F{function + 1} carried no GRANT6.");
        }

        return new DataSetOpening
        {
            Grant = ReadGrant(code, function),
            Length = declared,
        };
    }

    /// <summary>Sends a data set - S13F3, answered by S13F4.</summary>
    /// <param name="dataSetId">Which data set - <c>DSID</c>.</param>
    /// <param name="data">The contents - <c>DSDATA</c>. <strong>Taken</strong>: it goes into the outgoing message and is disposed with it.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the equipment took it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no acknowledgement code.</exception>
    /// <remarks>
    /// <para>
    /// The item goes out as it is given. This library has no opinion about what a data set is,
    /// because the dictionary defines no format for <c>DSDATA</c> - a list, a block of bytes, a
    /// string, all of them cross unaltered.
    /// </para>
    /// <para>
    /// <strong>The item is consumed</strong>, which is the contract
    /// <c>Barbatos.SecsGem.Objects</c> already states for an attribute value handed to this
    /// library: it becomes part of the message, and the message releases it. A caller who wants to
    /// send the same data set twice sends a <see cref="DataSetPayload"/> instead, which decodes a
    /// fresh item each time.
    /// </para>
    /// <para>
    /// The <c>DATAID</c> is this end's own, incremented per send, and is not a parameter: it is a
    /// correlation number rather than a name for anything, so letting a caller choose it would
    /// invite two sends with the same one. See <see cref="DataSetRequest.DataId"/> for why that is
    /// what the item is taken to mean.
    /// </para>
    /// </remarks>
    public async ValueTask<DataSetAcknowledgement> SendAsync(
        uint dataSetId,
        SecsItem data,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(data);

        using var reply = await RequestAsync(
            new SecsMessage(13, 3, replyExpected: true)
            {
                Name = "DataSetSend",
                Item = DataSetCodec.ContentBody(dataSetId, NextDataId(), data),
            },
            cancellationToken).ConfigureAwait(false);

        return ReadAcknowledgement(reply, "S13F4");
    }

    /// <summary>Sends a data set that is already held as bytes - S13F3, answered by S13F4.</summary>
    /// <param name="dataSetId">Which data set - <c>DSID</c>.</param>
    /// <param name="data">The contents. Stays the caller's, and may be sent again.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the equipment took it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no acknowledgement code, or the payload is not a well-formed item.</exception>
    /// <remarks>
    /// The overload to use when forwarding: a data set that came back from
    /// <see cref="GetAsync"/> goes straight into this one and crosses the second link as the same
    /// bytes it crossed the first. A fresh item is decoded for the message, so the payload is
    /// untouched and reusable.
    /// </remarks>
    public async ValueTask<DataSetAcknowledgement> SendAsync(
        uint dataSetId,
        DataSetPayload data,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(data);

        using var reply = await RequestAsync(
            new SecsMessage(13, 3, replyExpected: true)
            {
                Name = "DataSetSend",
                Item = DataSetCodec.ContentBody(dataSetId, NextDataId(), data.Decode()),
            },
            cancellationToken).ConfigureAwait(false);

        return ReadAcknowledgement(reply, "S13F4");
    }

    /// <summary>Sends one block of a data set - S13F9, answered by S13F10.</summary>
    /// <param name="dataSetId">Which data set - <c>DSID</c>.</param>
    /// <param name="dataId">
    /// The run's correlation number - <c>DATAID</c>, the same in every block of one run. A parameter
    /// here where <see cref="SendAsync(uint, SecsItem, CancellationToken)"/> chooses its own, because a
    /// run is several messages and only the caller knows which run a block belongs to;
    /// <see cref="SendInBlocksAsync"/> chooses one per run itself.
    /// </param>
    /// <param name="blockNumber">
    /// Which block - <c>BLKNUM</c>. The shipped stores take the first block's number as the base and
    /// then each number after it; <see cref="SendInBlocksAsync"/> counts from
    /// <see cref="DataSetBlock.FirstNumber"/>.
    /// </param>
    /// <param name="data">
    /// The block - <c>DSDATA</c>: an item of the whole data set's format carrying a run of its values.
    /// <strong>Taken</strong>: it goes into the outgoing message and is disposed with it.
    /// </param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the equipment took the block - and, for the last one, the data set.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no acknowledgement code.</exception>
    /// <remarks>
    /// <para>
    /// <strong>Open first, with the whole data set's value count as its length.</strong> S13F9
    /// carries no <c>BLKEND</c>, and the equipment knows the last block by the <c>LENGTH</c> S13F1
    /// declared: the block that brings the values it has taken to that count stores the data set. A
    /// value is an element of a list, a character of text, a number of anything numeric.
    /// </para>
    /// <para>
    /// The shipped stores change nothing when they refuse a block, so the blocks already taken
    /// stand: send the right one, or open again, which begins a new transfer. A close in the middle
    /// of a run is refused, because fewer values than were declared are not the data set.
    /// </para>
    /// </remarks>
    public async ValueTask<DataSetAcknowledgement> SendBlockAsync(
        uint dataSetId,
        uint dataId,
        uint blockNumber,
        SecsItem data,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(data);

        using var reply = await RequestAsync(
            new SecsMessage(13, 9, replyExpected: true)
            {
                Name = "DataSetSendBlock",
                Item = DataSetCodec.SendBlockBody(dataSetId, dataId, blockNumber, data),
            },
            cancellationToken).ConfigureAwait(false);

        return ReadAcknowledgement(reply, "S13F10");
    }

    /// <summary>Opens a data set for send, then sends it a block at a time if the open was granted - S13F1 and a run of S13F9s.</summary>
    /// <param name="dataSetId">Which data set - <c>DSID</c>.</param>
    /// <param name="data">The whole data set. Stays the caller's, and may be sent again.</param>
    /// <param name="blockSize">
    /// The most bytes of values a block carries. At most <see cref="DataSetBlock.MaximumSize"/>. A
    /// value is never split, so a block of a list carries more than this only when one element of
    /// the list alone is larger.
    /// </param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The grant, and the acknowledgement of the last block sent when there was one to get.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="blockSize"/> is below one or above <see cref="DataSetBlock.MaximumSize"/>.</exception>
    /// <exception cref="SecsException">The payload is not one well-formed item, or a reply carried no code.</exception>
    /// <remarks>
    /// <para>
    /// The length declared is the data set's value count - its elements if it is a list, its
    /// characters if it is text, its numbers otherwise - which is how the equipment knows the last
    /// block. Every block is an item of the data set's own format carrying the next run of its
    /// values, all of them under one <c>DATAID</c> and numbered from
    /// <see cref="DataSetBlock.FirstNumber"/>; an empty data set is one empty block. The block size
    /// is this end's choice and never travels.
    /// </para>
    /// <para>
    /// It stops at the first refused block and returns that refusal. The shipped stores have then
    /// changed nothing, so the run is still waiting; the next open abandons it. The data set is not
    /// closed here, as <see cref="SendAsync(uint, DataSetPayload, CancellationToken)"/> does not close
    /// one: <see cref="CloseAsync"/> is the caller's next step either way.
    /// </para>
    /// </remarks>
    public async ValueTask<(DataSetGrant Grant, DataSetAcknowledgement? Acknowledgement)> SendInBlocksAsync(
        uint dataSetId,
        DataSetPayload data,
        int blockSize = DataSetBlock.MaximumSize,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentOutOfRangeException.ThrowIfLessThan(blockSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(blockSize, DataSetBlock.MaximumSize);

        // Cut before the open, so a payload that is not one item is refused here and the equipment
        // is never told a length for a data set that will not arrive.
        if (!DataSetCodec.TryCut(data.Encoded, blockSize, out var blocks, out var values))
        {
            throw new SecsException("The data set is not one well-formed encoded item, so it cannot be cut into blocks.");
        }

        var opening = await OpenAsync(dataSetId, DataSetOpenMode.Send, (uint)values, cancellationToken)
            .ConfigureAwait(false);

        if (!opening.IsGranted)
        {
            return (opening.Grant, null);
        }

        var dataId = NextDataId();
        var number = DataSetBlock.FirstNumber;
        var acknowledgement = DataSetAcknowledgement.Accepted;

        foreach (var block in blocks)
        {
            acknowledgement = await SendBlockAsync(dataSetId, dataId, number, SecsItem.Decode(block), cancellationToken)
                .ConfigureAwait(false);

            if (acknowledgement != DataSetAcknowledgement.Accepted)
            {
                break;
            }

            number++;
        }

        return (opening.Grant, acknowledgement);
    }

    /// <summary>Asks for a data set - S13F7, answered by S13F8.</summary>
    /// <param name="dataSetId">Which data set - <c>DSID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The data set, or <see langword="null"/> when the equipment has none.</returns>
    /// <exception cref="SecsException">The reply was not a data set, or was about another one.</exception>
    /// <remarks>
    /// <para>
    /// <see langword="null"/> is what a zero-length <c>DSDATA</c> means: S13F8 has no
    /// acknowledgement code, so "I do not have it" and "here it is" arrive in the same message
    /// shape and are told apart by the payload being empty. A host that needs the difference
    /// spelled out asks <see cref="StatusAsync"/>, whose reply carries an <c>ACKC13</c>.
    /// </para>
    /// <para>
    /// The returned payload is the caller's and outlives the reply message, which is the whole
    /// point of <see cref="DataSetPayload"/>: the item in the reply is released when the reply is,
    /// so what comes back is a copy.
    /// </para>
    /// </remarks>
    public async ValueTask<DataSetPayload?> GetAsync(
        uint dataSetId,
        CancellationToken cancellationToken = default)
    {
        var dataId = NextDataId();

        using var reply = await RequestAsync(
            new SecsMessage(13, 7, replyExpected: true)
            {
                Name = "DataSetGet",
                Item = DataSetCodec.RequestBody(dataSetId, dataId),
            },
            cancellationToken).ConfigureAwait(false);

        if (reply.Item is { IsList: true, Count: 0 })
        {
            // The shape this library's own equipment end sends for a request it could not read.
            _logger.LogWarning("S13F8 for data set {DataSetId} carried a zero-length body.", dataSetId);
            return null;
        }

        if (!DataSetCodec.TryReadContent(reply.Item, out var echoedDataSet, out var echoedDataId, out var data)
            || data is null)
        {
            throw new SecsException("S13F8 did not carry a data set.");
        }

        if (echoedDataSet != dataSetId)
        {
            // The payload comes back alone, so nothing but this can tell the caller that filing it
            // would put one data set's contents under another's identifier.
            throw new SecsException(
                $"S13F8 echoed data set {echoedDataSet} for a request that asked for {dataSetId}.");
        }

        if (echoedDataId != dataId)
        {
            // This end's own correlation number names nothing the caller asked about, and the
            // system bytes have already matched the reply: said, as Objects says it of S2F64.
            _logger.LogWarning(
                "S13F8 echoed data set {EchoedDataSet} #{EchoedDataId} for a request that asked for {DataSetId} #{DataId}.",
                echoedDataSet,
                echoedDataId,
                dataSetId,
                dataId);
        }

        return data.IsEmpty ? null : data;
    }

    /// <summary>Asks what data sets the equipment has - S13F11, answered by S13F12.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Their identifiers. Empty when the equipment has none.</returns>
    /// <exception cref="SecsException">
    /// An entry held no identifier this end could read - it was not a number, or a <c>U4</c> could
    /// not hold it. A directory one entry short says the machine has no such data set, and an
    /// empty one says it has none at all; neither is what an unreadable reply said.
    /// </exception>
    /// <remarks>
    /// The only primary in stream 13 with no body: it asks nothing in particular, so there is
    /// nothing to get wrong.
    /// </remarks>
    public async ValueTask<IReadOnlyList<uint>> ListAsync(CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            new SecsMessage(13, 11, replyExpected: true) { Name = "DataSetDirectoryRequest" },
            cancellationToken).ConfigureAwait(false);

        if (!DataSetCodec.TryReadDirectory(reply.Item, out var dataSetIds))
        {
            throw new SecsException("S13F12 listed an entry with no DSID this end could read as a U4.");
        }

        return dataSetIds;
    }

    /// <summary>Closes a data set - S13F13, answered by S13F14.</summary>
    /// <param name="dataSetId">Which data set - <c>DSID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was closed.</returns>
    /// <exception cref="SecsException">The reply carried no acknowledgement code.</exception>
    /// <remarks>Closing is not deleting: stream 13 has no message that removes a data set from an equipment.</remarks>
    public async ValueTask<DataSetAcknowledgement> CloseAsync(
        uint dataSetId,
        CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            new SecsMessage(13, 13, replyExpected: true)
            {
                Name = "DataSetClose",
                Item = DataSetCodec.DataSetIdBody(dataSetId),
            },
            cancellationToken).ConfigureAwait(false);

        return ReadAcknowledgement(reply, "S13F14");
    }

    /// <summary>Asks whether a data set is there and how big - S13F15, answered by S13F16.</summary>
    /// <param name="dataSetId">Which data set - <c>DSID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The status.</returns>
    /// <exception cref="SecsException">The reply was not a data set status.</exception>
    /// <remarks>
    /// The transaction to send first. Of stream 13's eight replies this is the only one that
    /// carries a length and an acknowledgement together, so it is the only way to tell "I have not
    /// got that" from "I will not give it to you" before committing to an open.
    /// </remarks>
    public async ValueTask<DataSetStatus> StatusAsync(
        uint dataSetId,
        CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            new SecsMessage(13, 15, replyExpected: true)
            {
                Name = "DataSetStatusRequest",
                Item = DataSetCodec.DataSetIdBody(dataSetId),
            },
            cancellationToken).ConfigureAwait(false);

        if (!DataSetCodec.TryReadStatus(reply.Item, out var echoed, out var length, out var code))
        {
            throw new SecsException("S13F16 did not carry a data set status.");
        }

        if (echoed != dataSetId)
        {
            _logger.LogWarning(
                "S13F16 reported on data set {Echoed} for a request that asked about {DataSetId}.",
                echoed,
                dataSetId);
        }

        return new DataSetStatus
        {
            DataSetId = echoed,
            Length = length,
            Acknowledgement = ReadAcknowledgement(code, "S13F16"),
        };
    }

    // ---------------------------------------------------------------- the pieces

    private uint NextDataId() => (uint)Interlocked.Increment(ref _dataId);

    private DataSetGrant ReadGrant(byte code, byte function)
    {
        if (code < (byte)DataSetGrant.Other)
        {
            return (DataSetGrant)code;
        }

        _logger.LogInformation(
            "S13F{Function} refused the open with GRANT6 {Code}, which the table reserves and does not name.",
            function + 1,
            code);

        return DataSetGrant.Other;
    }

    private DataSetAcknowledgement ReadAcknowledgement(SecsMessage reply, string what)
        => ReadAcknowledgement(
            DataSetCodec.ReadCode(reply.Item) ?? throw new SecsException($"{what} carried no ACKC13."),
            what);

    private DataSetAcknowledgement ReadAcknowledgement(byte code, string what)
    {
        if (code < (byte)DataSetAcknowledgement.Other)
        {
            return (DataSetAcknowledgement)code;
        }

        _logger.LogInformation(
            "{What} carried ACKC13 {Code}, which that table does not name at all - it lists four codes and declares no reserved range.",
            what,
            code);

        return DataSetAcknowledgement.Other;
    }

    private async ValueTask<SecsMessage> RequestAsync(SecsMessage primary, CancellationToken cancellationToken)
    {
        // The primary is built by the caller and of no use afterwards, so it is disposed here. The
        // reply belongs to whoever reads it, which is this class in every case.
        using (primary)
        {
            return await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);
        }
    }
}
