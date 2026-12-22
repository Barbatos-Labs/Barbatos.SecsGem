// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.ControlPrograms;

/// <summary>
/// The host side of control program transfer: the end that drives every transaction.
/// </summary>
/// <remarks>
/// <para>
/// A method for each of stream 8's eight primaries, and two that compose them. Every message in stream 8 is a
/// primary the host sends or a reply to one, so <see cref="HandledMessages"/> is empty and
/// <c>AddControlProgramHost</c> adds no route - which <c>Barbatos.SecsGem.DataSets</c> also does,
/// those two being the one-way streams in this stack.
/// </para>
/// <para>
/// <strong>Sending is two transactions and this class does not run them for you.</strong> E5 says
/// inquire, then send; <see cref="InquireAsync"/> and <see cref="SendAsync"/> are separate because a
/// host that wants to check the grant before committing megabytes is the whole reason the inquire
/// exists, and a method that did both would throw the grant away. <see cref="SendProgramAsync"/> is
/// there for a caller that wants the two in one call and says so, and
/// <see cref="SendProgramInBlocksAsync"/> for one whose program is better sent in pieces.
/// </para>
/// <para>
/// One instance sits on one <see cref="HsmsConnection"/>. It holds nothing that needs releasing and
/// is not disposable.
/// </para>
/// </remarks>
public sealed class ControlProgramHost
{
    private readonly HsmsConnection _connection;
    private readonly ILogger _logger;

    /// <summary>Initialises the host side over a connection.</summary>
    /// <param name="connection">The link.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
    public ControlProgramHost(HsmsConnection connection, ILogger<ControlProgramHost>? logger = null)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _logger = logger ?? NullLogger<ControlProgramHost>.Instance;
    }

    /// <summary>Every primary this end answers: none.</summary>
    /// <remarks>
    /// Empty, and that is the fact rather than an omission - every one of stream 8's eight
    /// primaries is marked host to equipment. There is no message that announces a control
    /// program, which is what <see cref="ListAsync"/> is for. It is still public so the claim can
    /// be asserted in a test.
    /// </remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } = [];

    /// <summary>Asks whether a control program may be sent - S8F1, answered by S8F2.</summary>
    /// <param name="length">How long it is - <c>LENGTH</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The grant.</returns>
    /// <exception cref="SecsException">The reply carried no grant code.</exception>
    /// <remarks>
    /// <para>
    /// <strong>It names nothing.</strong> S8F1's whole body is a length, and so is this method's
    /// whole argument. The grant is for the next transfer, whichever row brings it: the anonymous
    /// boot program in one <see cref="SendAsync"/>, or a named program in a run of
    /// <see cref="SendBlockAsync"/> calls - which name it.
    /// </para>
    /// <para>
    /// For a blocked send the length is the end as well: the machine stores the program with the
    /// block that brings what it has taken to this length, because S8F7 carries no <c>BLKEND</c>.
    /// So declare the whole program's length here, not a block's.
    /// </para>
    /// </remarks>
    public async ValueTask<ControlProgramGrant> InquireAsync(
        uint length,
        CancellationToken cancellationToken = default)
    {
        using var reply = await ExchangeAsync(
            new SecsMessage(8, 1, replyExpected: true)
            {
                Name = "BootControlProgramLoadInquire",
                Item = ControlProgramCodec.InquireBody(length),
            },
            cancellationToken).ConfigureAwait(false);

        var code = ControlProgramCodec.ReadCode(reply.Item)
            ?? throw new SecsException("S8F2 carried no GRANT.");

        if (code < (byte)ControlProgramGrant.Other)
        {
            return (ControlProgramGrant)code;
        }

        _logger.LogInformation(
            "S8F2 refused the load with GRANT {Code}, which the table reserves and does not name.",
            code);

        return ControlProgramGrant.Other;
    }

    /// <summary>Sends the control program - S8F3, answered by S8F4.</summary>
    /// <param name="body">The program - <c>CPBODY</c>. Plain bytes, not an encoded item.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the equipment took it.</returns>
    /// <exception cref="SecsException">The reply carried no acknowledgement code.</exception>
    /// <remarks>
    /// Written as a <c>B</c>, because <c>CPBODY</c> sits where <c>PPBODY</c> sits in stream 7's
    /// design and <c>PPBODY</c> is a <c>B</c>. This is where a reader coming from
    /// <c>Barbatos.SecsGem.DataSets</c> has to be careful: there the bytes are an encoded item
    /// because that stream's payload has no format, and here they are the program itself.
    /// </remarks>
    public async ValueTask<ControlProgramAcknowledgement> SendAsync(
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken = default)
    {
        using var reply = await ExchangeAsync(
            new SecsMessage(8, 3, replyExpected: true)
            {
                Name = "BootControlProgramSend",
                Item = ControlProgramCodec.BodyItem(body),
            },
            cancellationToken).ConfigureAwait(false);

        return ReadAcknowledgement(reply, "S8F4");
    }

    /// <summary>Inquires and then sends, if the inquire was granted - S8F1 and S8F3.</summary>
    /// <param name="body">The program - <c>CPBODY</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The grant, and the acknowledgement when there was one to get.</returns>
    /// <exception cref="SecsException">Either reply carried no code.</exception>
    /// <remarks>
    /// The two-step E5 describes, in one call, for a caller who has the whole program in hand and
    /// nothing to decide between the steps. The length declared is <c>body.Length</c>, which is a
    /// number this package can know because <c>CPBODY</c> has a format - the thing stream 13 could
    /// not do for its own payload.
    /// </remarks>
    public async ValueTask<(ControlProgramGrant Grant, ControlProgramAcknowledgement? Acknowledgement)> SendProgramAsync(
        ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken = default)
    {
        var grant = await InquireAsync((uint)body.Length, cancellationToken).ConfigureAwait(false);

        return grant == ControlProgramGrant.Accepted
            ? (grant, await SendAsync(body, cancellationToken).ConfigureAwait(false))
            : (grant, null);
    }

    /// <summary>Sends one block of a named control program - S8F7, answered by S8F8.</summary>
    /// <param name="controlProgramId">Which program - <c>CPID</c>. Not empty: the boot program is sent whole, by <see cref="SendAsync"/>.</param>
    /// <param name="blockNumber">
    /// Which block - <c>BLKNUM</c>. A machine that appends takes whatever the first block says as
    /// the base and then each number after it; <see cref="SendProgramInBlocksAsync"/> counts from
    /// <see cref="ControlProgramBlock.FirstNumber"/>, the base this library reads blocks back from.
    /// </param>
    /// <param name="block">The block's bytes - <c>CPBODY</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the machine took the block - and, for the last one, the program.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlProgramId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no acknowledgement code.</exception>
    /// <remarks>
    /// <para>
    /// <strong>Inquire first.</strong> The blocks are spent against the grant <see cref="InquireAsync"/>
    /// was given, and the machine knows the last block by its <c>LENGTH</c>: S8F7 carries no
    /// <c>BLKEND</c>, and does not need one where the receiver was told the length in advance. A block
    /// that would carry the total past the grant is refused.
    /// </para>
    /// <para>
    /// A refusal says nothing more - <c>ACKC8</c> has one - and this library's equipment changes
    /// nothing when it refuses a block, so the grant and the blocks already taken stand. Send the
    /// right block, release them with <see cref="AbortAsync"/>, or inquire again: a new grant begins
    /// a new transfer.
    /// </para>
    /// </remarks>
    public async ValueTask<ControlProgramAcknowledgement> SendBlockAsync(
        string controlProgramId,
        uint blockNumber,
        ReadOnlyMemory<byte> block,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(controlProgramId);

        using var reply = await ExchangeAsync(
            new SecsMessage(8, 7, replyExpected: true)
            {
                Name = "ControlProgramSendBlock",
                Item = ControlProgramCodec.SendBlockBody(controlProgramId, blockNumber, block),
            },
            cancellationToken).ConfigureAwait(false);

        return ReadAcknowledgement(reply, "S8F8");
    }

    /// <summary>Inquires, then sends a named program a block at a time if the inquire was granted - S8F1 and a run of S8F7s.</summary>
    /// <param name="controlProgramId">Which program - <c>CPID</c>.</param>
    /// <param name="body">The whole program.</param>
    /// <param name="blockSize">How many bytes each block carries, the last excepted. At most <see cref="ControlProgramBlock.MaximumSize"/>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The grant, and the acknowledgement of the last block sent when there was one to get.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlProgramId"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="blockSize"/> is below one or above <see cref="ControlProgramBlock.MaximumSize"/>.</exception>
    /// <exception cref="SecsException">A reply carried no code.</exception>
    /// <remarks>
    /// <para>
    /// The length declared is <c>body.Length</c>, which is also how the machine knows the last
    /// block. Blocks are numbered from <see cref="ControlProgramBlock.FirstNumber"/>, and an empty
    /// program is one empty block. The block size is this end's choice and never travels: each
    /// block carries its own bytes, capped at <see cref="ControlProgramBlock.MaximumSize"/> because
    /// each is copied into a message, and the cap is what keeps that copy off the large object heap.
    /// </para>
    /// <para>
    /// It stops at the first refused block and returns that refusal. The machine has then changed
    /// nothing, so its grant is still outstanding; <see cref="AbortAsync"/> releases it, and the
    /// next inquire replaces it anyway.
    /// </para>
    /// </remarks>
    public async ValueTask<(ControlProgramGrant Grant, ControlProgramAcknowledgement? Acknowledgement)> SendProgramInBlocksAsync(
        string controlProgramId,
        ReadOnlyMemory<byte> body,
        int blockSize = ControlProgramBlock.MaximumSize,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(controlProgramId);
        ArgumentOutOfRangeException.ThrowIfLessThan(blockSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(blockSize, ControlProgramBlock.MaximumSize);

        var grant = await InquireAsync((uint)body.Length, cancellationToken).ConfigureAwait(false);

        if (grant != ControlProgramGrant.Accepted)
        {
            return (grant, null);
        }

        var number = ControlProgramBlock.FirstNumber;
        var offset = 0;
        ControlProgramAcknowledgement acknowledgement;

        do
        {
            var count = Math.Min(blockSize, body.Length - offset);

            acknowledgement = await SendBlockAsync(controlProgramId, number, body.Slice(offset, count), cancellationToken)
                .ConfigureAwait(false);

            if (acknowledgement != ControlProgramAcknowledgement.Accepted)
            {
                break;
            }

            offset += count;
            number++;
        }
        while (offset < body.Length);

        return (grant, acknowledgement);
    }

    /// <summary>Asks for a named control program - S8F5, answered by S8F6.</summary>
    /// <param name="controlProgramId">Which program - <c>CPID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The program, or <see langword="null"/> when the equipment has none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlProgramId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply was not a control program.</exception>
    /// <remarks>
    /// <see langword="null"/> is what a zero-length <c>CPBODY</c> means: S8F6 carries no
    /// acknowledgement code, so "I do not have it" and "here it is" arrive in the same shape and
    /// are told apart by the body being empty. <see cref="RevisionAsync"/> is the transaction that
    /// can say which, because S8F16's reply carries a <c>SOFTREV</c> that is either there or not.
    /// </remarks>
    public async ValueTask<ControlProgram?> RequestAsync(
        string controlProgramId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(controlProgramId);

        using var reply = await ExchangeAsync(
            new SecsMessage(8, 5, replyExpected: true)
            {
                Name = "ControlProgramRequest",
                Item = ControlProgramCodec.IdBody(controlProgramId),
            },
            cancellationToken).ConfigureAwait(false);

        if (reply.Item is { IsList: true, Count: 0 })
        {
            // The shape this library's own equipment end sends for a request it could not read.
            _logger.LogWarning("S8F6 for '{ControlProgramId}' carried a zero-length body.", controlProgramId);
            return null;
        }

        if (!ControlProgramCodec.TryReadProgram(reply.Item, out var echoed, out var body))
        {
            throw new SecsException("S8F6 did not carry a control program.");
        }

        if (!string.Equals(echoed, ControlProgramCodec.AsAsked(controlProgramId), StringComparison.Ordinal))
        {
            // The only correlation stream 8 offers, and the same check Objects keeps on S2F64: a
            // machine that echoed something else has answered a different question, and acting on
            // it would flash one program under another's name. Said and not thrown, because the
            // program comes back under the name it was sent with and the caller can compare it.
            _logger.LogWarning(
                "S8F6 answered with '{Echoed}' for a request that asked for '{Asked}'.",
                echoed,
                controlProgramId);
        }

        return body.IsEmpty
            ? null
            : new ControlProgram { Id = echoed, Body = body };
    }

    /// <summary>Asks for one block of a named control program - S8F9, answered by S8F10.</summary>
    /// <param name="controlProgramId">Which program - <c>CPID</c>.</param>
    /// <param name="blockNumber">
    /// Which block - <c>BLKNUM</c>. This library's equipment counts from
    /// <see cref="ControlProgramBlock.FirstNumber"/>; pass whatever the machine you are talking to
    /// counts from.
    /// </param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The block, or <see langword="null"/> when the equipment has no such block.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlProgramId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply was not a control program block.</exception>
    /// <remarks>
    /// <para>
    /// <strong>For a program too large for one message.</strong> Ask for the first block, append
    /// what comes back, and ask for the next until one arrives with
    /// <see cref="ControlProgramBlock.IsLast"/> set - the end is on the wire here, because a host
    /// asking for a program was never told its length, where the blocked <em>send</em> needs none
    /// on the wire because the machine was. The block size is the machine's: a host never needs it,
    /// because each reply carries its own bytes.
    /// </para>
    /// <para>
    /// <see langword="null"/> is a zero-length reply, which says no without saying why: no such
    /// program, or a number below the machine's first block or past its last. A host that does not
    /// know where a machine counts from can ask for block nought - a machine that counts from one
    /// says it has none, and no block is ever lost by asking.
    /// </para>
    /// <para>
    /// <strong>Check <see cref="ControlProgramBlock.Number"/> before appending.</strong> The reply
    /// echoes the identifier and the number, and a mismatch is logged and the block returned as it
    /// arrived - the rule S8F6 keeps - so the caller assembling a program is the one who decides
    /// that a block numbered other than it asked is not the next one.
    /// </para>
    /// </remarks>
    public async ValueTask<ControlProgramBlock?> RequestBlockAsync(
        string controlProgramId,
        uint blockNumber,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(controlProgramId);

        using var reply = await ExchangeAsync(
            new SecsMessage(8, 9, replyExpected: true)
            {
                Name = "ControlProgramRequestBlock",
                Item = ControlProgramCodec.BlockRequestBody(controlProgramId, blockNumber),
            },
            cancellationToken).ConfigureAwait(false);

        if (reply.Item is { IsList: true, Count: 0 })
        {
            return null;
        }

        if (!ControlProgramCodec.TryReadBlock(reply.Item, out var echoed, out var number, out var last, out var block))
        {
            throw new SecsException("S8F10 did not carry a control program block.");
        }

        if (!string.Equals(echoed, ControlProgramCodec.AsAsked(controlProgramId), StringComparison.Ordinal) || number != blockNumber)
        {
            _logger.LogWarning(
                "S8F10 answered with block {Echoed} of '{EchoedId}' for a request that asked for block {Asked} of '{AskedId}'.",
                number,
                echoed,
                blockNumber,
                controlProgramId);
        }

        return new ControlProgramBlock
        {
            ControlProgramId = echoed,
            Number = number,
            IsLast = last,
            Body = block,
        };
    }

    /// <summary>Asks what control programs the equipment has - S8F11, answered by S8F12.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Their identifiers. Empty when the equipment has none to offer by name.</returns>
    /// <exception cref="SecsException">
    /// An entry named no program this end could read. A directory one entry short says the machine
    /// does not hold that program, which nobody said.
    /// </exception>
    /// <remarks>The only primary in stream 8 with no body.</remarks>
    public async ValueTask<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default)
    {
        using var reply = await ExchangeAsync(
            new SecsMessage(8, 11, replyExpected: true) { Name = "ControlProgramDirectoryRequest" },
            cancellationToken).ConfigureAwait(false);

        if (!ControlProgramCodec.TryReadDirectory(reply.Item, out var controlProgramIds))
        {
            throw new SecsException("S8F12 listed an entry with no CPID this end could read.");
        }

        return controlProgramIds;
    }

    /// <summary>Aborts a transfer - S8F13, answered by S8F14.</summary>
    /// <param name="controlProgramId">Which program's transfer - <c>CPID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether it was aborted.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlProgramId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply carried no acknowledgement code.</exception>
    /// <remarks>
    /// <para>
    /// The transfer a <c>CPID</c> names is a blocked send - the one transfer in the stream that
    /// carries one - so this library's equipment aborts a run of <see cref="SendBlockAsync"/> calls
    /// only when this names its program, and a grant no block has yet named under any name.
    /// </para>
    /// <para>
    /// Aborting is not deleting: stream 8 has no message that removes a control program from a
    /// machine. What a blocked send had taken is dropped, because it was never a program.
    /// </para>
    /// </remarks>
    public async ValueTask<ControlProgramAcknowledgement> AbortAsync(
        string controlProgramId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(controlProgramId);

        using var reply = await ExchangeAsync(
            new SecsMessage(8, 13, replyExpected: true)
            {
                Name = "ControlProgramTransferAbort",
                Item = ControlProgramCodec.IdBody(controlProgramId),
            },
            cancellationToken).ConfigureAwait(false);

        return ReadAcknowledgement(reply, "S8F14");
    }

    /// <summary>Asks what revision a control program is - S8F15, answered by S8F16.</summary>
    /// <param name="controlProgramId">Which program - <c>CPID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Its revision - <c>SOFTREV</c> - or <see langword="null"/> when the equipment has no such program.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlProgramId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply was not a control program status, or was about another program.</exception>
    /// <remarks>
    /// The one transaction stream 8 has that stream 7 does not, and the cheap way to find out
    /// whether a program is there before asking for all of it.
    /// </remarks>
    public async ValueTask<string?> RevisionAsync(
        string controlProgramId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(controlProgramId);

        using var reply = await ExchangeAsync(
            new SecsMessage(8, 15, replyExpected: true)
            {
                Name = "ControlProgramStatusRequest",
                Item = ControlProgramCodec.IdBody(controlProgramId),
            },
            cancellationToken).ConfigureAwait(false);

        if (!ControlProgramCodec.TryReadRevision(reply.Item, out var echoed, out var revision))
        {
            throw new SecsException("S8F16 did not carry a control program status.");
        }

        if (!string.Equals(echoed, ControlProgramCodec.AsAsked(controlProgramId), StringComparison.Ordinal))
        {
            // A revision comes back alone, so nothing but this can tell the caller whose it is.
            if (echoed.Length > 0)
            {
                throw new SecsException($"S8F16 reported on '{echoed}' for a request about '{controlProgramId}'.");
            }

            _logger.LogWarning(
                "S8F16 reported on '{Echoed}' for a request about '{Asked}'.",
                echoed,
                controlProgramId);
        }

        return revision.Length == 0 ? null : revision;
    }

    // ---------------------------------------------------------------- the pieces

    private ControlProgramAcknowledgement ReadAcknowledgement(SecsMessage reply, string what)
    {
        var code = ControlProgramCodec.ReadCode(reply.Item)
            ?? throw new SecsException($"{what} carried no ACKC8.");

        if (code == (byte)ControlProgramAcknowledgement.Accepted)
        {
            return ControlProgramAcknowledgement.Accepted;
        }

        if (code > (byte)ControlProgramAcknowledgement.Denied)
        {
            // ACKC8 has no table at all, so there is nothing to call this but a refusal. The code
            // is logged because it is the only place it can go.
            _logger.LogInformation(
                "{What} carried ACKC8 {Code}. That item has no table of values, so anything but zero is a refusal with no reason.",
                what,
                code);
        }

        return ControlProgramAcknowledgement.Denied;
    }

    private async ValueTask<SecsMessage> ExchangeAsync(SecsMessage primary, CancellationToken cancellationToken)
    {
        // The primary is built by the caller and of no use afterwards, so it is disposed here. The
        // reply belongs to whoever reads it, which is this class in every case.
        using (primary)
        {
            return await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);
        }
    }
}
