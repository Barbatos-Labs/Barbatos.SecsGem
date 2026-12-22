// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Objects;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.Carriers;

/// <summary>
/// The equipment side of carrier management: six requests, answered out of a <see cref="CarrierManager"/>.
/// </summary>
/// <remarks>
/// <para>
/// This class reads messages and writes replies. Whether a carrier may be accessed, whether a port is free
/// and what an action does are all the manager's. The exception is a carrier's tag, which is hardware: that
/// is an <see cref="ICarrierTagAccess"/>, and without one S3F29 and S3F31 are refused.
/// </para>
/// <para>
/// <strong>A machine tells a host about a carrier by collection event</strong>, so there is no message
/// here for it to send. The events of <see cref="CarrierManager"/> are where those come from.
/// </para>
/// </remarks>
public sealed class CarrierEquipment
{
    private readonly CarrierManager _manager;
    private readonly ICarrierTagAccess? _tags;
    private readonly ILogger _logger;

    /// <summary>Initialises the equipment side over a set of state machines.</summary>
    /// <param name="manager">The state machines.</param>
    /// <param name="tags">What reads and writes a carrier's tag. <see langword="null"/> for a machine that does not.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="manager"/> is <see langword="null"/>.</exception>
    public CarrierEquipment(
        CarrierManager manager,
        ICarrierTagAccess? tags = null,
        ILogger<CarrierEquipment>? logger = null)
    {
        _manager = manager ?? throw new ArgumentNullException(nameof(manager));
        _tags = tags;
        _logger = logger ?? NullLogger<CarrierEquipment>.Instance;
    }

    /// <summary>Gets every primary this end answers.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } =
    [
        (3, 17),    // Carrier Action
        (3, 19),    // Cancel All Carrier Out
        (3, 25),    // Port Action
        (3, 27),    // Change Access
        (3, 29),    // Carrier Tag Read
        (3, 31),    // Carrier Tag Write
    ];

    /// <summary>Answers one of the primaries in <see cref="HandledMessages"/>.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the reply is on the wire.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transaction"/> is <see langword="null"/>.</exception>
    public async ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        var body = transaction.Message.Item;
        var reply = transaction.S != 3 ? null : transaction.F switch
        {
            17 => Reply(18, "CarrierActionAcknowledge", CarrierCodec.ResultBody(Act(body))),
            19 => Reply(20, "CancelAllCarrierOutAcknowledge", CarrierCodec.ResultBody(_manager.CancelAllCarrierOut())),
            25 => Reply(26, "PortActionAcknowledge", CarrierCodec.ResultBody(ActOnPort(body))),
            27 => Reply(28, "ChangeAccessAcknowledge", CarrierCodec.ChangeAccessResultBody(ChangeAccess(body))),
            29 => Reply(30, "CarrierTagReadData", CarrierCodec.TagReadBody(
                await ReadTagAsync(body, cancellationToken).ConfigureAwait(false))),
            31 => Reply(32, "CarrierTagWriteAcknowledge", CarrierCodec.ResultBody(
                await WriteTagAsync(body, cancellationToken).ConfigureAwait(false))),
            _ => null,
        };

        if (reply is null)
        {
            _logger.LogWarning(
                "S{Stream}F{Function} reached the carrier equipment, which does not answer it.",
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

    private CarrierActionResult Act(SecsItem? body)
        => CarrierCodec.TryReadCarrierAction(body, out var refusal) is { } request
            ? _manager.Perform(request)
            : Unread(17, refusal);

    private CarrierActionResult ActOnPort(SecsItem? body)
        => CarrierCodec.TryReadPortAction(body, out var refusal) is { } request
            ? _manager.Perform(request)
            : Unread(25, refusal);

    private ChangeAccessResult ChangeAccess(SecsItem? body)
    {
        if (CarrierCodec.TryReadChangeAccess(body) is { } wanted)
        {
            return _manager.ChangeAccess(wanted.Mode, wanted.PortIds);
        }

        var refusal = Unread(27, CarrierCodec.Unread);

        return new ChangeAccessResult
        {
            Acknowledgement = refusal.Acknowledgement,
            Errors = [new PortError(portId: null, refusal.Errors[0])],
        };
    }

    private async ValueTask<CarrierTagReadResult> ReadTagAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        if (CarrierCodec.TryReadTagRequest(body, count: 4) is not { } request)
        {
            return new CarrierTagReadResult { Result = Unread(29, CarrierCodec.Unread) };
        }

        return _tags is null
            ? new CarrierTagReadResult { Result = NoTags }
            : await _tags.ReadAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask<CarrierActionResult> WriteTagAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        if (CarrierCodec.TryReadTagRequest(body, count: 5) is not { } request
            || !CarrierCodec.TryReadData(body!.Items[4], out var data))
        {
            return Unread(31, CarrierCodec.Unread);
        }

        return _tags is null
            ? NoTags
            : await _tags.WriteAsync(request, data, cancellationToken).ConfigureAwait(false);
    }

    private static CarrierActionResult NoTags { get; }
        = CarrierActionResult.Refused(ServiceErrorCodes.UnsupportedOption, "this equipment does not read or write carrier tags.");

    private CarrierActionResult Unread(byte function, CarrierActionResult refusal)
    {
        _logger.LogWarning("S3F{Function} was refused as it stands: {Refusal}", function, refusal);

        return refusal;
    }

    private static SecsMessage Reply(byte function, string name, SecsItem body)
        => new(3, function, replyExpected: false) { Name = name, Item = body };
}
