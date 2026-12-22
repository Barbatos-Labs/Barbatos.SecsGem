// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.Material;

/// <summary>Material handed over port to port, S4F1 to S4F18, for either end of it.</summary>
/// <remarks>
/// <para>
/// <strong>One type, because the two ends are a sender and a receiver.</strong> Either of them may be the
/// host, or neither: a machine and the machine beside it can do this between themselves. Each end sends
/// and answers the same nine primaries.
/// </para>
/// <para>
/// <strong>The order of the steps is not enforced.</strong> E5 has the messages and no state machine for
/// them, so a step that comes too early is raised like any other. Two of the nine have an answer. The
/// other seven are posted, and what says that one of them was heard is the step that follows it.
/// </para>
/// <para>
/// For a transfer that a host schedules, see <see cref="MaterialTransferJobs"/>.
/// </para>
/// </remarks>
public sealed class MaterialHandoff
{
    private readonly HsmsConnection _connection;
    private readonly ILogger _logger;

    /// <summary>Initialises one end of a handshake over a connection.</summary>
    /// <param name="connection">The link. This object does not run it; it only uses it.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
    public MaterialHandoff(HsmsConnection connection, ILogger<MaterialHandoff>? logger = null)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _logger = logger ?? NullLogger<MaterialHandoff>.Instance;
    }

    /// <summary>Gets every primary this end answers, which is every primary it also sends.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } =
    [
        (4, 1),    // Ready to Send Materials
        (4, 3),    // Send Material
        (4, 5),    // Handshake Complete
        (4, 7),    // Not Ready to Send
        (4, 9),    // Stuck in Sender
        (4, 11),   // Stuck in Receiver
        (4, 13),   // Send Incomplete Timeout
        (4, 15),   // Material Received
        (4, 17),   // Request to Receive
    ];

    /// <summary>Raised for every step the other end takes.</summary>
    /// <remarks>
    /// The two that are answered as well, before <see cref="AnswerOffer"/> or <see cref="AnswerRequest"/>
    /// is asked. Not raised for a step whose port or material this end could not read: nought is a port
    /// like any other, so an argument could not say it.
    /// </remarks>
    public event EventHandler<MaterialHandoffEventArgs>? HandoffReported;

    /// <summary>Gets or sets the answer to an offer - S4F1. The arguments are the port and the material.</summary>
    /// <remarks>
    /// Says that there is no such port until somebody says otherwise. An end that agrees to material
    /// nobody has made room for is an end that has it dropped on it.
    /// </remarks>
    public Func<byte, string, MaterialSendAcknowledgement> AnswerOffer { get; set; }
        = static (_, _) => MaterialSendAcknowledgement.InvalidPort;

    /// <summary>Gets or sets the answer to a request for material - S4F17. The arguments are the port and the material.</summary>
    /// <remarks>Refuses until somebody says otherwise, as <see cref="AnswerOffer"/> does.</remarks>
    public Func<byte, string, MaterialReceiveAcknowledgement> AnswerRequest { get; set; }
        = static (_, _) => MaterialReceiveAcknowledgement.InvalidPort;

    /// <summary>Offers material to the other end - S4F1, answered by S4F2.</summary>
    /// <param name="portId">Which port - <c>PTN</c>.</param>
    /// <param name="materialId">Which material - <c>MID</c>. May be empty.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the other end will take it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="materialId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<MaterialSendAcknowledgement> OfferAsync(
        byte portId,
        string materialId,
        CancellationToken cancellationToken = default)
        => (MaterialSendAcknowledgement)await RequestAsync(
            MaterialHandoffStep.ReadyToSend,
            portId,
            materialId,
            (byte)MaterialSendAcknowledgement.Other,
            cancellationToken).ConfigureAwait(false);

    /// <summary>Asks the other end for material - S4F17, answered by S4F18.</summary>
    /// <param name="portId">Which port - <c>PTN</c>.</param>
    /// <param name="materialId">Which material - <c>MID</c>. Empty for whatever is there.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the other end will send it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="materialId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<MaterialReceiveAcknowledgement> RequestMaterialAsync(
        byte portId,
        string materialId,
        CancellationToken cancellationToken = default)
        => (MaterialReceiveAcknowledgement)await RequestAsync(
            MaterialHandoffStep.RequestToReceive,
            portId,
            materialId,
            (byte)MaterialReceiveAcknowledgement.Other,
            cancellationToken).ConfigureAwait(false);

    /// <summary>Tells the other end one of the seven steps that have no answer.</summary>
    /// <param name="step">Which step.</param>
    /// <param name="portId">Which port - <c>PTN</c>.</param>
    /// <param name="materialId">Which material - <c>MID</c>. May be empty.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the message is on the wire.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="materialId"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="step"/> has an answer, or is no step.</exception>
    public async ValueTask ReportAsync(
        MaterialHandoffStep step,
        byte portId,
        string materialId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(materialId);

        if (!Enum.IsDefined(step) || IsAnswered(step))
        {
            throw new ArgumentOutOfRangeException(
                nameof(step),
                step,
                $"not a step to report: {nameof(OfferAsync)} and {nameof(RequestMaterialAsync)} are the two with an answer.");
        }

        using var message = Message(step, portId, materialId, replyExpected: false);

        await _connection.PostAsync(message, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Answers one of the primaries in <see cref="HandledMessages"/>.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once any reply is on the wire.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transaction"/> is <see langword="null"/>.</exception>
    public async ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        var step = (MaterialHandoffStep)transaction.F;

        if (transaction.S != 4 || !Enum.IsDefined(step))
        {
            _logger.LogWarning(
                "S{Stream}F{Function} reached the material handoff, which does not answer it.",
                transaction.S,
                transaction.F);

            return;
        }

        var isRead = MaterialCodec.TryReadPortAndMaterial(transaction.Message.Item, out var portId, out var materialId);

        if (isRead)
        {
            HandoffReported?.Invoke(this, new MaterialHandoffEventArgs
            {
                Step = step,
                PortId = portId,
                MaterialId = materialId,
            });
        }
        else
        {
            _logger.LogWarning(
                "S4F{Function} arrived with a port or a material this end could not read; raising nothing.",
                transaction.F);
        }

        if (!transaction.ReplyExpected || !IsAnswered(step))
        {
            return;
        }

        var code = (step, isRead) switch
        {
            (MaterialHandoffStep.ReadyToSend, true) => (byte)AnswerOffer(portId, materialId),
            (MaterialHandoffStep.ReadyToSend, false) => (byte)MaterialSendAcknowledgement.InvalidPort,
            (_, true) => (byte)AnswerRequest(portId, materialId),
            _ => (byte)MaterialReceiveAcknowledgement.InvalidPort,
        };

        using var reply = new SecsMessage(4, (byte)(transaction.F + 1), replyExpected: false)
        {
            Name = $"{step}Acknowledge",
            Item = SecsItem.B(code).Named(step is MaterialHandoffStep.ReadyToSend ? "RSACK" : "RRACK"),
        };

        await transaction.ReplyAsync(reply, cancellationToken).ConfigureAwait(false);
    }

    private static bool IsAnswered(MaterialHandoffStep step)
        => step is MaterialHandoffStep.ReadyToSend or MaterialHandoffStep.RequestToReceive;

    private static SecsMessage Message(MaterialHandoffStep step, byte portId, string materialId, bool replyExpected)
        => new(4, (byte)step, replyExpected)
        {
            Name = step.ToString(),
            Item = MaterialCodec.PortAndMaterialBody(portId, materialId),
        };

    private async ValueTask<byte> RequestAsync(
        MaterialHandoffStep step,
        byte portId,
        string materialId,
        byte last,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(materialId);

        using var primary = Message(step, portId, materialId, replyExpected: true);
        using var reply = await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);

        return MaterialCodec.ReadCode(reply, last);
    }
}
