// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Internal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.Material;

/// <summary>The host side of material status: stream 3 up to S3F16.</summary>
/// <remarks>
/// What a machine tells comes in as events whose answer is already a yes, so a host that subscribes to
/// none still answers. What a machine <em>asks</em> - what the material at a port is called - is
/// <see cref="AnswerMaterialIdRequest"/>, because only the application knows.
/// </remarks>
public sealed class MaterialHost
{
    private readonly HsmsConnection _connection;
    private readonly ILogger _logger;

    /// <summary>Initialises the host side over a connection.</summary>
    /// <param name="connection">The link. This object does not run it; it only uses it.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
    public MaterialHost(HsmsConnection connection, ILogger<MaterialHost>? logger = null)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _logger = logger ?? NullLogger<MaterialHost>.Instance;
    }

    /// <summary>Gets every primary this end answers: the four the machine sends.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } =
    [
        (3, 5),    // Material Found Send
        (3, 7),    // Material Lost Send
        (3, 9),    // Material ID Equate Send
        (3, 11),   // Material ID Request
    ];

    /// <summary>Raised when material turned up - S3F5.</summary>
    /// <remarks>Not raised for a body this end could not read, which is not accepted. The same goes for the other two.</remarks>
    public event EventHandler<MaterialCountEventArgs>? MaterialFound;

    /// <summary>Raised when material went missing - S3F7.</summary>
    public event EventHandler<MaterialCountEventArgs>? MaterialLost;

    /// <summary>Raised when a machine says that two names are one piece of material - S3F9.</summary>
    public event EventHandler<MaterialEquatedEventArgs>? MaterialEquated;

    /// <summary>Gets or sets what the material at a port is called - the answer to S3F11.</summary>
    /// <remarks>
    /// The argument is the port. Refuses by default: a name nobody gave would be somebody else's lot. An
    /// application that has to look it up answers <see cref="MaterialIdRequestAcknowledgement.WillBeSent"/>
    /// and calls <see cref="SendMaterialIdAsync"/> when it knows.
    /// </remarks>
    public Func<byte, MaterialIdAnswer> AnswerMaterialIdRequest { get; set; }
        = static _ => new MaterialIdAnswer { Acknowledgement = MaterialIdRequestAcknowledgement.Rejected };

    /// <summary>Answers one of the primaries in <see cref="HandledMessages"/>.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the reply is on the wire.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transaction"/> is <see langword="null"/>.</exception>
    public async ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        var body = transaction.Message.Item;

        using var reply = (transaction.S, transaction.F) switch
        {
            (3, 5) => Acknowledge(5, "MaterialFoundAcknowledge", OnCount(5, MaterialCodec.TryReadFound(body), MaterialFound)),
            (3, 7) => Acknowledge(7, "MaterialLostAcknowledge", OnCount(7, MaterialCodec.TryReadLost(body), MaterialLost)),
            (3, 9) => Acknowledge(9, "MaterialIdEquateAcknowledge", OnEquated(body)),
            (3, 11) => new SecsMessage(3, 12, replyExpected: false)
            {
                Name = "MaterialIdRequestAcknowledge",
                Item = OnIdRequested(body),
            },
            _ => null,
        };

        if (reply is null)
        {
            _logger.LogWarning(
                "S{Stream}F{Function} reached the material host, which does not answer it.",
                transaction.S,
                transaction.F);

            return;
        }

        if (transaction.ReplyExpected)
        {
            await transaction.ReplyAsync(reply, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Asks what the machine holds, and where - S3F1, answered by S3F2.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What it holds.</returns>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<MaterialStatus> RequestStatusAsync(CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(1, "MaterialStatusRequest", null, cancellationToken).ConfigureAwait(false);

        return MaterialCodec.TryReadStatus(reply.Item) ?? throw MaterialCodec.Unreadable(3, 2);
    }

    /// <summary>Asks how long the machine still needs - S3F3, answered by S3F4.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What it is working on.</returns>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<MaterialCompletion> RequestTimeToCompletionAsync(CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(3, "TimeToCompletionRequest", null, cancellationToken).ConfigureAwait(false);

        return MaterialCodec.TryReadCompletion(reply.Item) ?? throw MaterialCodec.Unreadable(3, 4);
    }

    /// <summary>Tells the machine what the material at a port is called - S3F13, answered by S3F14.</summary>
    /// <param name="portId">Which port - <c>PTN</c>.</param>
    /// <param name="materialId">The name - <c>MID</c>. Empty says that there is none.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the machine took it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="materialId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<MaterialIdAcknowledgement> SendMaterialIdAsync(
        byte portId,
        string materialId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(materialId);

        using var reply = await RequestAsync(
            13,
            "MaterialIdSend",
            MaterialCodec.PortAndMaterialBody(portId, materialId),
            cancellationToken).ConfigureAwait(false);

        return (MaterialIdAcknowledgement)MaterialCodec.ReadCode(reply, (byte)MaterialIdAcknowledgement.Other);
    }

    /// <summary>Asks whether a long message may be sent - S3F15, answered by S3F16.</summary>
    /// <param name="dataId">The <c>DATAID</c> the message will have.</param>
    /// <param name="length">How long it is - <c>DATALENGTH</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    /// <remarks>
    /// For SECS-I, where a message of more than one block needs leave. HSMS has no blocks, and nothing
    /// here asks by itself.
    /// </remarks>
    public async ValueTask<MaterialGrant> InquireMultiBlockAsync(
        uint dataId,
        uint length,
        CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            15,
            "MaterialMultiBlockInquire",
            MaterialCodec.InquiryBody(dataId, length),
            cancellationToken).ConfigureAwait(false);

        return (MaterialGrant)MaterialCodec.ReadCode(reply, (byte)MaterialGrant.Other);
    }

    private MaterialAcknowledgement OnCount(
        byte function,
        MaterialCount? material,
        EventHandler<MaterialCountEventArgs>? handler)
    {
        if (material is null)
        {
            return Unread(function);
        }

        var arguments = new MaterialCountEventArgs { Material = material };
        handler?.Invoke(this, arguments);

        return arguments.Acknowledgement;
    }

    private MaterialAcknowledgement OnEquated(SecsItem? body)
    {
        if (!MaterialCodec.TryReadEquated(body, out var materialId, out var equivalent))
        {
            return Unread(9);
        }

        var arguments = new MaterialEquatedEventArgs { MaterialId = materialId, EquivalentMaterialId = equivalent };
        MaterialEquated?.Invoke(this, arguments);

        return arguments.Acknowledgement;
    }

    private SecsItem OnIdRequested(SecsItem? body)
    {
        if (body is not null && MaterialCodec.TryReadPort(body, out var portId))
        {
            return MaterialCodec.IdAnswerBody(portId, AnswerMaterialIdRequest(portId));
        }

        _logger.LogWarning("S3F11 arrived with a port this end could not read; refusing it.");

        return MaterialCodec.IdAnswerBody(
            null,
            new MaterialIdAnswer { Acknowledgement = MaterialIdRequestAcknowledgement.Rejected });
    }

    private MaterialAcknowledgement Unread(byte function)
    {
        _logger.LogWarning(
            "S3F{Function} arrived with a body this end could not read; refusing it and raising nothing.",
            function);

        return MaterialAcknowledgement.Denied;
    }

    private static SecsMessage Acknowledge(byte primary, string name, MaterialAcknowledgement acknowledgement)
        => new(3, (byte)(primary + 1), replyExpected: false)
        {
            Name = name,
            Item = SecsItem.B((byte)acknowledgement).Named("ACKC3"),
        };

    private async ValueTask<SecsMessage> RequestAsync(
        byte function,
        string name,
        SecsItem? body,
        CancellationToken cancellationToken)
    {
        using var primary = new SecsMessage(3, function, replyExpected: true) { Name = name, Item = body };

        return await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);
    }
}
