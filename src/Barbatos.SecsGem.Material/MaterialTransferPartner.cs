// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Objects;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.Material;

/// <summary>One of two machines that hand something over between themselves, S4F27 to S4F41.</summary>
/// <remarks>
/// <para>
/// A host has given each of them a transfer job with the same <c>TRLINK</c>, and this is the
/// conversation they then have: both say that they are ready, the primary commands and the secondary
/// reports each command done, and both say how it ended. Either may take back that it is ready, or stop.
/// </para>
/// <para>
/// <strong>None of the eight has a reply.</strong> What answers one is another, so all are posted, and
/// nothing here waits or keeps count: which handoffs are open, and what comes next in each, is the
/// application's.
/// </para>
/// </remarks>
public sealed class MaterialTransferPartner
{
    private readonly HsmsConnection _connection;
    private readonly ILogger _logger;

    /// <summary>Initialises one of the two over the connection to the other.</summary>
    /// <param name="connection">The link. This object does not run it; it only uses it.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
    public MaterialTransferPartner(HsmsConnection connection, ILogger<MaterialTransferPartner>? logger = null)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _logger = logger ?? NullLogger<MaterialTransferPartner>.Instance;
    }

    /// <summary>Gets every primary this end takes, which is every primary it also sends.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } =
    [
        (4, 27),   // Handoff Ready
        (4, 29),   // Handoff Command
        (4, 31),   // Handoff Command Complete
        (4, 33),   // Handoff Verified
        (4, 35),   // Handoff Cancel Ready
        (4, 37),   // Handoff Cancel Ready Acknowledge
        (4, 39),   // Handoff Halt
        (4, 41),   // Handoff Halt Acknowledge
    ];

    /// <summary>Raised when the other machine is ready - S4F27.</summary>
    /// <remarks>Neither event is raised for a message this end could not read. There is no reply to refuse it with, so it is logged.</remarks>
    public event EventHandler<MaterialTransferReadyEventArgs>? PartnerReady;

    /// <summary>Raised for every other message - S4F29 to S4F41.</summary>
    public event EventHandler<MaterialTransferNoticeEventArgs>? NoticeReceived;

    /// <summary>Says that this machine is ready for a handoff - S4F27.</summary>
    /// <param name="equipmentName">What this machine is called - <c>EQNAME</c>.</param>
    /// <param name="transfer">The movement, as this machine sees it.</param>
    /// <param name="eleventh">
    /// What to put in the entry nobody names. <see langword="null"/> sends an empty text. Taken: build a
    /// new one for each call.
    /// </param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the message is on the wire.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="equipmentName"/> or <paramref name="transfer"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <strong>One entry of this message is unknown.</strong> Both public sources print a list of eleven
    /// and name ten. If the other machine is particular about the last, its manual says what it is, and
    /// <paramref name="eleventh"/> is where it goes. When one arrives it is not looked at.
    /// </remarks>
    public ValueTask ReportReadyAsync(
        string equipmentName,
        MaterialTransfer transfer,
        SecsItem? eleventh = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(equipmentName);
        ArgumentNullException.ThrowIfNull(transfer);

        return PostAsync(27, "HandoffReady", MaterialTransferCodec.ReadyBody(equipmentName, transfer, eleventh), cancellationToken);
    }

    /// <summary>Commands the other machine, as the primary - S4F29.</summary>
    /// <param name="link">Which handoff - <c>TRLINK</c>.</param>
    /// <param name="index">Which command - <c>MCINDEX</c>. Its completion comes back with the same number.</param>
    /// <param name="command">What to do - <c>HOCMDNAME</c>. No source lists the commands there are.</param>
    /// <param name="parameters">What comes with it. <see langword="null"/> is none.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the message is on the wire.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="command"/> is <see langword="null"/>.</exception>
    public ValueTask SendCommandAsync(
        uint link,
        uint index,
        string command,
        IReadOnlyList<MaterialCommandParameter>? parameters = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return PostAsync(
            29,
            "HandoffCommand",
            MaterialTransferCodec.HandoffCommandBody(link, index, command, parameters ?? []),
            cancellationToken);
    }

    /// <summary>Says that a command has been carried out, or could not be - S4F31.</summary>
    /// <param name="link">Which handoff - <c>TRLINK</c>.</param>
    /// <param name="index">Which command - the <c>MCINDEX</c> it came with.</param>
    /// <param name="errors">What went wrong. Any at all makes <c>HOACK</c> false.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the message is on the wire.</returns>
    public ValueTask ReportCommandCompleteAsync(
        uint link,
        uint index,
        IReadOnlyList<ServiceError>? errors = null,
        CancellationToken cancellationToken = default)
        => PostAsync(
            31,
            "HandoffCommandComplete",
            MaterialTransferCodec.HandoffCompleteBody(link, index, errors ?? []),
            cancellationToken);

    /// <summary>Says how the handoff ended, as this machine sees it - S4F33.</summary>
    /// <param name="link">Which handoff - <c>TRLINK</c>.</param>
    /// <param name="errors">What went wrong. Any at all makes <c>HOACK</c> false.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the message is on the wire.</returns>
    public ValueTask ReportVerifiedAsync(
        uint link,
        IReadOnlyList<ServiceError>? errors = null,
        CancellationToken cancellationToken = default)
        => PostAsync(33, "HandoffVerified", MaterialTransferCodec.HandoffVerifiedBody(link, errors ?? []), cancellationToken);

    /// <summary>Takes back that this machine is ready - S4F35. The other end answers with S4F37.</summary>
    /// <param name="link">Which handoff - <c>TRLINK</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the message is on the wire.</returns>
    public ValueTask RequestCancelAsync(uint link, CancellationToken cancellationToken = default)
        => PostAsync(35, "HandoffCancelReady", MaterialTransferCodec.LinkBody(link), cancellationToken);

    /// <summary>Answers a <see cref="MaterialTransferNotice.CancelRequest"/> - S4F37.</summary>
    /// <param name="link">Which handoff - <c>TRLINK</c>.</param>
    /// <param name="acknowledgement">The answer - <c>HOCANCELACK</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the message is on the wire.</returns>
    public ValueTask AnswerCancelAsync(
        uint link,
        MaterialTransferCancelAcknowledgement acknowledgement,
        CancellationToken cancellationToken = default)
        => PostAsync(
            37,
            "HandoffCancelReadyAcknowledge",
            MaterialTransferCodec.LinkAnswerBody(link, (byte)acknowledgement, "HOCANCELACK"),
            cancellationToken);

    /// <summary>Asks for everything to stop - S4F39. The other end answers with S4F41.</summary>
    /// <param name="link">Which handoff - <c>TRLINK</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the message is on the wire.</returns>
    /// <remarks>A message and not a safety device: what must stop a machine that would hurt somebody is wired.</remarks>
    public ValueTask RequestHaltAsync(uint link, CancellationToken cancellationToken = default)
        => PostAsync(39, "HandoffHalt", MaterialTransferCodec.LinkBody(link), cancellationToken);

    /// <summary>Answers a <see cref="MaterialTransferNotice.HaltRequest"/> - S4F41.</summary>
    /// <param name="link">Which handoff - <c>TRLINK</c>.</param>
    /// <param name="acknowledgement">The answer - <c>HOHALTACK</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the message is on the wire.</returns>
    public ValueTask AnswerHaltAsync(
        uint link,
        MaterialTransferHaltAcknowledgement acknowledgement,
        CancellationToken cancellationToken = default)
        => PostAsync(
            41,
            "HandoffHaltAcknowledge",
            MaterialTransferCodec.LinkAnswerBody(link, (byte)acknowledgement, "HOHALTACK"),
            cancellationToken);

    /// <summary>Takes one of the primaries in <see cref="HandledMessages"/>.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A completed task: none of them has a reply.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transaction"/> is <see langword="null"/>.</exception>
    public ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        var body = transaction.Message.Item;
        var notice = (MaterialTransferNotice)transaction.F;

        if (transaction.S != 4 || (transaction.F != 27 && !Enum.IsDefined(notice)))
        {
            _logger.LogWarning(
                "S{Stream}F{Function} reached the transfer partner, which does not take it.",
                transaction.S,
                transaction.F);
        }
        else if (transaction.F == 27 && MaterialTransferCodec.TryReadReady(body) is { } ready)
        {
            PartnerReady?.Invoke(this, ready);
        }
        else if (transaction.F != 27 && MaterialTransferCodec.TryReadNotice(notice, body) is { } received)
        {
            NoticeReceived?.Invoke(this, received);
        }
        else
        {
            _logger.LogWarning(
                "S4F{Function} arrived with a body this end could not read; raising nothing.",
                transaction.F);
        }

        return ValueTask.CompletedTask;
    }

    private async ValueTask PostAsync(byte function, string name, SecsItem body, CancellationToken cancellationToken)
    {
        using var message = new SecsMessage(4, function, replyExpected: false) { Name = name, Item = body };

        await _connection.PostAsync(message, cancellationToken).ConfigureAwait(false);
    }
}
