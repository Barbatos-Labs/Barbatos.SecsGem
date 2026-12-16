// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.ControlPrograms;

/// <summary>
/// The equipment side of control program transfer: the end that answers.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Stream 8 runs one way.</strong> All eight primaries are the host's and all eight replies
/// the equipment's, so nothing in this stream ever arrives at a host unasked - no report, and no
/// message saying a new control program exists. Stream 13 works the same way, which makes these the
/// two streams in this stack that do; stream 12 is the mirror of them with the equipment sending
/// everything, and streams 3 and 18 have both ends sending.
/// </para>
/// <para>
/// So this class takes no <see cref="HsmsConnection"/>: it has no primary to send, no timer, no
/// state and nothing to dispose. It decodes all eight primaries, hands each to an
/// <see cref="IControlProgramStore"/> and sends back what the store decided.
/// </para>
/// <para>
/// <strong>What a body it cannot read is refused with varies by row, and the differences are
/// E5's.</strong> S8F2 carries a <c>GRANT</c>, so an unreadable inquire is refused
/// <see cref="ControlProgramGrant.DuplicateOrInvalid"/> - the table's own word for "or not one this
/// end recognises", and the only final refusal it has that is not about space. S8F4, S8F8 and S8F14
/// carry an <c>ACKC8</c>, whose single refusal carries no reason because the item has no table to put one
/// in. S8F6, S8F10, S8F12 and S8F16 carry no code at all, so an unreadable request is answered with
/// an empty body: the reply cannot name a program whose identifier this end failed to read.
/// </para>
/// </remarks>
public sealed class ControlProgramEquipment
{
    private readonly IControlProgramStore _store;
    private readonly ILogger _logger;

    /// <summary>Initialises the equipment side over a store.</summary>
    /// <param name="store">Where control programs are kept and where an arriving one goes.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="store"/> is <see langword="null"/>.</exception>
    /// <remarks>No connection, because this end never sends a primary. Every reply goes out through the transaction it is answering.</remarks>
    public ControlProgramEquipment(IControlProgramStore store, ILogger<ControlProgramEquipment>? logger = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _logger = logger ?? NullLogger<ControlProgramEquipment>.Instance;
    }

    /// <summary>Every primary this end answers: all eight of stream 8's.</summary>
    /// <remarks>
    /// <para>
    /// Stream 8 has eight pairs and this is all of them. The two block rows came last. S8F9/F10, the
    /// blocked request: its <c>BLKNUM</c> and <c>BLKEND</c> have no dictionary entries, and neither
    /// had stream 21's - the same two items - when <c>Barbatos.SecsGem.ItemTransfer</c> read them as
    /// a <c>U4</c> and a <c>BOOLEAN</c> and served S21F11. An item name is the reference's and not a
    /// stream's, so that reading is this row's too.
    /// </para>
    /// <para>
    /// S8F7/F8, the blocked send, carries no <c>BLKEND</c>, and that kept it out one chapter longer
    /// than the request - until the reference's four block-carrying messages were read side by side:
    /// the two that name an end are the two whose receiver was never told a <c>LENGTH</c>, and S8F7
    /// comes after S8F1, which declares one. The block that brings what has arrived to the granted
    /// length is the last.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } =
    [
        (8, 1),    // Boot/Control Program Load Inquire
        (8, 3),    // Boot/Control Program Send
        (8, 5),    // Control Program Request
        (8, 7),    // Control Program Send Block
        (8, 9),    // Control Program Request Block
        (8, 11),   // Control Program Directory Request
        (8, 13),   // Control Program Transfer Abort
        (8, 15),   // Control Program Status Request
    ];

    /// <summary>Answers one of the primaries in <see cref="HandledMessages"/>.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the reply is on the wire.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transaction"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// The store is asked before the reply bit is looked at, so a program sent without the reply
    /// bit is still stored. A message that asked for no acknowledgement is not a message that asked
    /// to be ignored.
    /// </remarks>
    public async ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        var reply = transaction.S == 8
            ? await BuildReplyAsync(transaction, cancellationToken).ConfigureAwait(false)
            : null;

        if (reply is null)
        {
            _logger.LogWarning(
                "S{S}F{F} reached the control program equipment handler with nothing to answer it.",
                transaction.S,
                transaction.F);

            return;
        }

        using (reply)
        {
            if (transaction.ReplyExpected)
            {
                await transaction.ReplyAsync(reply, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async ValueTask<SecsMessage?> BuildReplyAsync(
        SecsTransaction transaction,
        CancellationToken cancellationToken)
        => transaction.F switch
        {
            1 => await OnInquireAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            3 => await OnSendAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            5 => await OnRequestAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            7 => await OnSendBlockAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            9 => await OnBlockRequestAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            11 => await OnDirectoryAsync(cancellationToken).ConfigureAwait(false),
            13 => await OnAbortAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            15 => await OnRevisionAsync(transaction.Message, cancellationToken).ConfigureAwait(false),
            _ => null,
        };

    // ------------------------------------------------------------- the boot program

    private async ValueTask<SecsMessage> OnInquireAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!ControlProgramCodec.TryReadInquire(message.Item, out var length))
        {
            _logger.LogWarning(
                "S8F1 arrived with a body this end could not read; answering GRANT {Code}.",
                ControlProgramGrant.DuplicateOrInvalid);

            return Reply(
                2,
                "BootControlProgramLoadGrant",
                ControlProgramCodec.CodeBody((byte)ControlProgramGrant.DuplicateOrInvalid, "GRANT"));
        }

        var grant = await _store.InquireAsync(length, cancellationToken).ConfigureAwait(false);

        return Reply(2, "BootControlProgramLoadGrant", ControlProgramCodec.CodeBody((byte)grant, "GRANT"));
    }

    private async ValueTask<SecsMessage> OnSendAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        // S8F3's whole body is a CPBODY, so there is no identifier to fail to read - but an item
        // this end cannot take bytes out of still has to be refused rather than stored as nothing.
        // One check and not two: an earlier version tested for a list here as well, and a control
        // proved the codec's own guard was then unreachable, which is a rule in two places and
        // live in one.
        if (!ControlProgramCodec.TryReadProgramBody(message.Item, out var body))
        {
            _logger.LogWarning("S8F3 carried a CPBODY this end cannot read bytes out of; answering ACKC8 Denied.");

            return Reply(
                4,
                "BootControlProgramSendAcknowledge",
                ControlProgramCodec.CodeBody((byte)ControlProgramAcknowledgement.Denied, "ACKC8"));
        }

        var acknowledgement = await _store.SaveAsync(body, cancellationToken).ConfigureAwait(false);

        return Reply(
            4,
            "BootControlProgramSendAcknowledge",
            ControlProgramCodec.CodeBody((byte)acknowledgement, "ACKC8"));
    }

    // ------------------------------------------------------- named control programs

    private async ValueTask<SecsMessage> OnRequestAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!ControlProgramCodec.TryReadId(message.Item, out var controlProgramId))
        {
            return Nothing(6, "ControlProgramData", "S8F5");
        }

        var body = await _store.LoadAsync(controlProgramId, cancellationToken).ConfigureAwait(false);

        // An empty CPBODY is "no such program": S8F6 has no code to say it with, so the identifier
        // comes back and the program does not.
        return Reply(
            6,
            "ControlProgramData",
            ControlProgramCodec.ProgramBody(controlProgramId, body ?? default));
    }

    private async ValueTask<SecsMessage> OnSendBlockAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!ControlProgramCodec.TryReadSendBlock(message.Item, out var controlProgramId, out var blockNumber, out var block))
        {
            // S8F8 carries an ACKC8, so an unreadable block is refused out loud rather than with a
            // zero-length body - S8F13's rule, and S8F3's.
            _logger.LogWarning("S8F7 arrived with a body this end could not read; answering ACKC8 Denied.");

            return Reply(
                8,
                "ControlProgramSendBlockAcknowledge",
                ControlProgramCodec.CodeBody((byte)ControlProgramAcknowledgement.Denied, "ACKC8"));
        }

        var acknowledgement = await _store
            .SaveBlockAsync(controlProgramId, blockNumber, block, cancellationToken)
            .ConfigureAwait(false);

        return Reply(
            8,
            "ControlProgramSendBlockAcknowledge",
            ControlProgramCodec.CodeBody((byte)acknowledgement, "ACKC8"));
    }

    private async ValueTask<SecsMessage> OnBlockRequestAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!ControlProgramCodec.TryReadBlockRequest(message.Item, out var controlProgramId, out var blockNumber))
        {
            return Nothing(10, "ControlProgramBlockData", "S8F9");
        }

        var block = await _store.LoadBlockAsync(controlProgramId, blockNumber, cancellationToken).ConfigureAwait(false);

        if (block is null)
        {
            // No program, or no such block of one - a number below the first or past the last.
            // S8F10 has no code to say which, so it says neither, in the shape every reply here
            // with no acknowledgement item says no with. Not a warning: a host finding out where
            // counting starts asks exactly this.
            _logger.LogInformation(
                "S8F9 asked for block {Block} of control program '{Id}', which this machine does not have; answering a zero-length list.",
                blockNumber,
                controlProgramId);

            return Reply(10, "ControlProgramBlockData", SecsItem.L());
        }

        // The block's own identifier and number, not the request's: a store that answered a
        // different block from the one it was asked for is then caught by the host's echo check,
        // which is the only correlation this row has.
        return Reply(
            10,
            "ControlProgramBlockData",
            ControlProgramCodec.BlockBody(block.ControlProgramId, block.Number, block.IsLast, block.Body));
    }

    private async ValueTask<SecsMessage> OnDirectoryAsync(CancellationToken cancellationToken)
    {
        var controlProgramIds = await _store.ListAsync(cancellationToken).ConfigureAwait(false);

        return Reply(12, "ControlProgramDirectoryData", ControlProgramCodec.DirectoryBody(controlProgramIds));
    }

    private async ValueTask<SecsMessage> OnAbortAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!ControlProgramCodec.TryReadId(message.Item, out var controlProgramId))
        {
            _logger.LogWarning("S8F13 arrived with a body this end could not read; answering ACKC8 Denied.");

            return Reply(
                14,
                "ControlProgramTransferAbortAcknowledge",
                ControlProgramCodec.CodeBody((byte)ControlProgramAcknowledgement.Denied, "ACKC8"));
        }

        var acknowledgement = await _store.AbortAsync(controlProgramId, cancellationToken).ConfigureAwait(false);

        return Reply(
            14,
            "ControlProgramTransferAbortAcknowledge",
            ControlProgramCodec.CodeBody((byte)acknowledgement, "ACKC8"));
    }

    private async ValueTask<SecsMessage> OnRevisionAsync(SecsMessage message, CancellationToken cancellationToken)
    {
        if (!ControlProgramCodec.TryReadId(message.Item, out var controlProgramId))
        {
            return Nothing(16, "ControlProgramStatusData", "S8F15");
        }

        var revision = await _store.RevisionAsync(controlProgramId, cancellationToken).ConfigureAwait(false);

        return Reply(
            16,
            "ControlProgramStatusData",
            ControlProgramCodec.RevisionBody(controlProgramId, revision ?? string.Empty));
    }

    // ---------------------------------------------------------------- the pieces

    private static SecsMessage Reply(byte function, string name, SecsItem body)
        => new(8, function, replyExpected: false) { Name = name, Item = body };

    private SecsMessage Nothing(byte function, string name, string primary)
    {
        _logger.LogWarning(
            "{Primary} arrived with a body this end could not read, and its reply has no code to say so; answering a zero-length list.",
            primary);

        return Reply(function, name, SecsItem.L());
    }
}
