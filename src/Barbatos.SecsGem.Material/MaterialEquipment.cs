// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Internal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.Material;

/// <summary>The equipment side of material status: stream 3 up to S3F16.</summary>
/// <remarks>
/// <para>
/// Both ends of this half of the stream ask and both answer. The host asks what is here, how long it
/// still needs, and says what the material at a port is called; that comes out of an
/// <see cref="IMaterialSource"/>. The machine says that material turned up or went missing, that one piece
/// has two names, and asks what the material at a port is called.
/// </para>
/// <para>
/// <c>ACKC3</c> says no and never why. A machine that has something to explain has stream 5 for it.
/// </para>
/// </remarks>
public sealed class MaterialEquipment
{
    private readonly IMaterialSource _source;
    private readonly HsmsConnection _connection;
    private readonly ILogger _logger;

    /// <summary>Initialises the equipment side over a connection and an inventory.</summary>
    /// <param name="source">What this machine knows about its material.</param>
    /// <param name="connection">The link. This object does not run it; it only uses it.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or <paramref name="connection"/> is <see langword="null"/>.</exception>
    public MaterialEquipment(
        IMaterialSource source,
        HsmsConnection connection,
        ILogger<MaterialEquipment>? logger = null)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _logger = logger ?? NullLogger<MaterialEquipment>.Instance;
    }

    /// <summary>Gets every primary this end answers: the four the host sends.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } =
    [
        (3, 1),    // Material Status Request
        (3, 3),    // Time to Completion Request
        (3, 13),   // Material ID Send
        (3, 15),   // Material Multi-block Inquire
    ];

    /// <summary>Answers one of the primaries in <see cref="HandledMessages"/>.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the reply is on the wire.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transaction"/> is <see langword="null"/>.</exception>
    public async ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        using var reply = transaction.S == 3
            ? await BuildReplyAsync(transaction, cancellationToken).ConfigureAwait(false)
            : null;

        if (reply is null)
        {
            _logger.LogWarning(
                "S{Stream}F{Function} reached the material equipment, which does not answer it.",
                transaction.S,
                transaction.F);

            return;
        }

        if (transaction.ReplyExpected)
        {
            await transaction.ReplyAsync(reply, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Tells the host that material turned up - S3F5, answered by S3F6.</summary>
    /// <param name="material">How many of what.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the host took it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="material"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="material"/> has a name, which S3F5 has no place for.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<MaterialAcknowledgement> ReportFoundAsync(
        MaterialCount material,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(material);

        if (material.MaterialId.Length > 0)
        {
            throw new ArgumentException("S3F5 has no place for a name. S3F9 says that two names are one piece.", nameof(material));
        }

        return SendAsync(5, "MaterialFoundSend", MaterialCodec.FoundBody(material), cancellationToken);
    }

    /// <summary>Tells the host that material has gone missing - S3F7, answered by S3F8.</summary>
    /// <param name="material">How many of what, and what it is called.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the host took it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="material"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<MaterialAcknowledgement> ReportLostAsync(
        MaterialCount material,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(material);

        return SendAsync(7, "MaterialLostSend", MaterialCodec.LostBody(material), cancellationToken);
    }

    /// <summary>Tells the host that one piece of material has two names - S3F9, answered by S3F10.</summary>
    /// <param name="materialId">What it is called - <c>MID</c>.</param>
    /// <param name="equivalentMaterialId">What it is called as well - <c>EMID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the host took it.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<MaterialAcknowledgement> EquateAsync(
        string materialId,
        string equivalentMaterialId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(materialId);
        ArgumentNullException.ThrowIfNull(equivalentMaterialId);

        return SendAsync(9, "MaterialIdEquateSend", MaterialCodec.EquateBody(materialId, equivalentMaterialId), cancellationToken);
    }

    /// <summary>Asks the host what the material at a port is called - S3F11, answered by S3F12.</summary>
    /// <param name="portId">Which port - <c>PTN</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The name, or why there is none.</returns>
    /// <exception cref="SecsException">The reply could not be read, or is about another port.</exception>
    public async ValueTask<MaterialIdAnswer> RequestMaterialIdAsync(
        byte portId,
        CancellationToken cancellationToken = default)
    {
        using var primary = new SecsMessage(3, 11, replyExpected: true)
        {
            Name = "MaterialIdRequest",
            Item = MaterialCodec.PortBody(portId),
        };

        using var reply = await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);

        if (MaterialCodec.TryReadIdAnswer(reply.Item, out var answeredPort) is not { } answer)
        {
            throw MaterialCodec.Unreadable(3, 12);
        }

        return answeredPort == portId
            ? answer
            : throw new SecsException($"S3F12 is about port {answeredPort?.ToString(CultureInfo.InvariantCulture) ?? "?"}, and port {portId} was asked for.");
    }

    private async ValueTask<SecsMessage?> BuildReplyAsync(
        SecsTransaction transaction,
        CancellationToken cancellationToken)
    {
        switch (transaction.F)
        {
            case 1:
                return Reply(
                    2,
                    "MaterialStatusData",
                    MaterialCodec.StatusBody(await _source.GetStatusAsync(cancellationToken).ConfigureAwait(false)));

            case 3:
                return Reply(
                    4,
                    "TimeToCompletionData",
                    MaterialCodec.CompletionBody(await _source.GetTimeToCompletionAsync(cancellationToken).ConfigureAwait(false)));

            case 13:
            {
                var answer = MaterialIdAcknowledgement.InvalidPort;

                if (MaterialCodec.TryReadPortAndMaterial(transaction.Message.Item, out var portId, out var materialId))
                {
                    answer = await _source.AcceptMaterialIdAsync(portId, materialId, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    _logger.LogWarning("S3F13 arrived with a body this end could not read; answering that there is no such port.");
                }

                return Reply(14, "MaterialIdAcknowledge", SecsItem.B((byte)answer).Named("MIDAC"));
            }

            case 15:
            {
                var grant = MaterialGrant.DuplicateDataId;

                if (MaterialCodec.TryReadInquiry(transaction.Message.Item, out var dataId, out var length))
                {
                    grant = length > uint.MaxValue
                        ? MaterialGrant.NoSpace
                        : await _source.InquireMultiBlockAsync(dataId, (uint)length, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    _logger.LogWarning("S3F15 arrived with a body this end could not read; refusing it.");
                }

                return Reply(16, "MaterialMultiBlockGrant", SecsItem.B((byte)grant).Named("GRANT"));
            }

            default:
                return null;
        }
    }

    private async ValueTask<MaterialAcknowledgement> SendAsync(
        byte function,
        string name,
        SecsItem body,
        CancellationToken cancellationToken)
    {
        using var primary = new SecsMessage(3, function, replyExpected: true) { Name = name, Item = body };
        using var reply = await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);

        return (MaterialAcknowledgement)MaterialCodec.ReadCode(reply, (byte)MaterialAcknowledgement.Denied);
    }

    private static SecsMessage Reply(byte function, string name, SecsItem body)
        => new(3, function, replyExpected: false) { Name = name, Item = body };
}
