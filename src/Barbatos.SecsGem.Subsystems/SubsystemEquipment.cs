// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.Subsystems;

/// <summary>The end of stream 18 that the subsystem is on.</summary>
/// <remarks>
/// It only answers: every primary of this stream is a host's, and there is no message by which a subsystem
/// reports something nobody asked for. A request whose body cannot be read is answered with
/// <see cref="SubsystemResult.CommunicationError"/> and the target it named, if that much could be read.
/// </remarks>
public sealed class SubsystemEquipment
{
    private readonly ISubsystemService _service;
    private readonly ILogger _logger;

    /// <summary>Initialises the subsystem's end.</summary>
    /// <param name="service">What answers.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="service"/> is <see langword="null"/>.</exception>
    public SubsystemEquipment(ISubsystemService service, ILogger<SubsystemEquipment>? logger = null)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _logger = logger ?? NullLogger<SubsystemEquipment>.Instance;
    }

    /// <summary>Gets every primary this end answers.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } =
    [
        (18, 1),    // Read Attribute Request
        (18, 3),    // Write Attribute Request
        (18, 5),    // Read Request
        (18, 7),    // Write Data Request
        (18, 9),    // Read ID Request
        (18, 11),   // Write ID Request
        (18, 13),   // Subsystem Command Request
        (18, 15),   // Read 2D Code Condition Request
    ];

    /// <summary>Answers one of the primaries in <see cref="HandledMessages"/>.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the reply is on the wire.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transaction"/> is <see langword="null"/>.</exception>
    /// <remarks>What was asked for is done before the reply bit is looked at, so a write sent without it still happens.</remarks>
    public async ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        var body = transaction.Message.Item;

        var (name, item) = (transaction.S, transaction.F) switch
        {
            (18, 1) => ("ReadAttributeData", await ReadAttributesAsync(body, cancellationToken).ConfigureAwait(false)),
            (18, 3) => ("WriteAttributeAcknowledge", await WriteAttributesAsync(body, cancellationToken).ConfigureAwait(false)),
            (18, 5) => ("ReadData", await ReadDataAsync(body, cancellationToken).ConfigureAwait(false)),
            (18, 7) => ("WriteDataAcknowledge", await WriteDataAsync(body, cancellationToken).ConfigureAwait(false)),
            (18, 9) => ("ReadIdData", await ReadIdAsync(body, cancellationToken).ConfigureAwait(false)),
            (18, 11) => ("WriteIdAcknowledge", await WriteIdAsync(body, cancellationToken).ConfigureAwait(false)),
            (18, 13) => ("SubsystemCommandAcknowledge", await CommandAsync(body, cancellationToken).ConfigureAwait(false)),
            (18, 15) => ("ReadCodeConditionData", await ReadCodeConditionAsync(body, cancellationToken).ConfigureAwait(false)),
            _ => (string.Empty, null),
        };

        if (item is null)
        {
            _logger.LogWarning(
                "S{Stream}F{Function} reached the subsystem's end, which does not answer it.",
                transaction.S,
                transaction.F);

            return;
        }

        using var reply = new SecsMessage(18, (byte)(transaction.F + 1), replyExpected: false) { Name = name, Item = item };

        if (transaction.ReplyExpected)
        {
            await transaction.ReplyAsync(reply, cancellationToken).ConfigureAwait(false);
        }
    }

    private async ValueTask<SecsItem> ReadAttributesAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        var answer = TryOpen(body, 2, out var targetId) && TryReadAttributeIds(body!.Items[1], out var names)
            ? await _service.ReadAttributesAsync(targetId, names, cancellationToken).ConfigureAwait(false)
            : new SubsystemAttributeValues { Result = Refuse(1) };

        return SecsItem.L(
            SubsystemCodec.Target(targetId),
            SubsystemCodec.Result(answer.Result),
            SecsItem.L([.. answer.Values]),
            SubsystemCodec.Status(answer.Status));
    }

    private async ValueTask<SecsItem> WriteAttributesAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        var answer = TryOpen(body, 2, out var targetId) && TryReadAttributes(body!.Items[1], out var attributes)
            ? await _service.WriteAttributesAsync(targetId, attributes, cancellationToken).ConfigureAwait(false)
            : SubsystemReply.Refused(Refuse(3));

        return Acknowledge(targetId, answer);
    }

    private async ValueTask<SecsItem> ReadDataAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        var answer = TryOpen(body, 3, out var targetId)
            && SubsystemCodec.TryReadText(body!.Items[1], out var segment)
            && SubsystemCodec.TryReadLength(body.Items[2], out var length)
                ? await _service.ReadDataAsync(
                    new SubsystemDataRequest { TargetId = targetId, Segment = segment, Length = length },
                    cancellationToken).ConfigureAwait(false)
                : new SubsystemData { Result = Refuse(5) };

        return SecsItem.L(
            SubsystemCodec.Target(targetId),
            SubsystemCodec.Result(answer.Result),
            SubsystemCodec.Data(answer.Data),
            SubsystemCodec.Status(answer.Status));
    }

    private async ValueTask<SecsItem> WriteDataAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        var answer = TryOpen(body, 4, out var targetId)
            && SubsystemCodec.TryReadText(body!.Items[1], out var segment)
            && SubsystemCodec.TryReadLength(body.Items[2], out var length)
            && SubsystemCodec.TryReadData(body.Items[3], out var data)
                ? await _service.WriteDataAsync(
                    new SubsystemDataWrite { TargetId = targetId, Segment = segment, Length = length, Data = data },
                    cancellationToken).ConfigureAwait(false)
                : SubsystemReply.Refused(Refuse(7));

        return Acknowledge(targetId, answer);
    }

    private async ValueTask<SecsItem> ReadIdAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        var answer = TryReadTarget(body, out var targetId)
            ? await _service.ReadIdAsync(targetId, cancellationToken).ConfigureAwait(false)
            : new SubsystemIdentifier { Result = Refuse(9) };

        return SecsItem.L(
            SubsystemCodec.Target(targetId),
            SubsystemCodec.Result(answer.Result),
            SubsystemCodec.Id(answer.Id),
            SubsystemCodec.Status(answer.Status));
    }

    private async ValueTask<SecsItem> WriteIdAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        var answer = TryOpen(body, 2, out var targetId) && SubsystemCodec.TryReadId(body!.Items[1], out var id)
            ? await _service.WriteIdAsync(targetId, id, cancellationToken).ConfigureAwait(false)
            : SubsystemReply.Refused(Refuse(11));

        return Acknowledge(targetId, answer);
    }

    private async ValueTask<SecsItem> CommandAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        var answer = TryOpen(body, 3, out var targetId)
            && SubsystemCodec.TryReadText(body!.Items[1], out var name)
            && TryReadParameters(body.Items[2], out var parameters)
                ? await _service.CommandAsync(
                    new SubsystemCommand { TargetId = targetId, Name = name, Parameters = parameters },
                    cancellationToken).ConfigureAwait(false)
                : SubsystemReply.Refused(Refuse(13));

        return Acknowledge(targetId, answer);
    }

    private async ValueTask<SecsItem> ReadCodeConditionAsync(SecsItem? body, CancellationToken cancellationToken)
    {
        var answer = TryReadTarget(body, out var targetId)
            ? await _service.ReadCodeConditionAsync(targetId, cancellationToken).ConfigureAwait(false)
            : new SubsystemCodeCondition { Result = Refuse(15) };

        return SecsItem.L(
            SubsystemCodec.Target(targetId),
            SubsystemCodec.Result(answer.Result),
            SubsystemCodec.Id(answer.Id),
            SubsystemCodec.Status(answer.Status),
            SubsystemCodec.Texts(answer.Conditions, "CONDITION"));
    }

    private static SecsItem Acknowledge(string targetId, SubsystemReply answer)
        => SecsItem.L(
            SubsystemCodec.Target(targetId),
            SubsystemCodec.Result(answer.Result),
            SubsystemCodec.Status(answer.Status));

    /// <summary>Reads the target at the front of a body of so many entries.</summary>
    /// <remarks>The target is given back even when the count is wrong: it is what the refusal is addressed with.</remarks>
    private static bool TryOpen(SecsItem? body, int count, out string targetId)
    {
        targetId = string.Empty;

        return body is { IsList: true, Count: > 0 }
            && SubsystemCodec.TryReadText(body.Items[0], out targetId)
            && body.Count == count;
    }

    private static bool TryReadTarget(SecsItem? body, out string targetId)
    {
        targetId = string.Empty;

        return body is not null && SubsystemCodec.TryReadText(body, out targetId);
    }

    private static bool TryReadAttributeIds(SecsItem item, out IReadOnlyList<string> names)
    {
        names = [];

        if (!item.IsList)
        {
            return false;
        }

        List<string> read = new(item.Count);

        foreach (var entry in item.Items)
        {
            if (!SubsystemCodec.TryReadAttributeId(entry, out var name))
            {
                return false;
            }

            read.Add(name);
        }

        names = read;

        return true;
    }

    /// <summary>Reads the parameters of a command, none of which is a list: <c>CPVAL</c> has no such format.</summary>
    private static bool TryReadParameters(SecsItem item, out IReadOnlyList<SecsItem> parameters)
    {
        parameters = item.IsList ? [.. item.Items] : [];

        return item.IsList && parameters.All(static parameter => !parameter.IsList);
    }

    private static bool TryReadAttributes(SecsItem item, out IReadOnlyList<SubsystemAttribute> attributes)
    {
        attributes = [];

        if (!item.IsList)
        {
            return false;
        }

        List<SubsystemAttribute> read = new(item.Count);

        foreach (var entry in item.Items)
        {
            if (entry is not { IsList: true, Count: 2 } || !SubsystemCodec.TryReadAttributeId(entry.Items[0], out var name))
            {
                return false;
            }

            read.Add(new SubsystemAttribute { Name = name, Value = entry.Items[1] });
        }

        attributes = read;

        return true;
    }

    private SubsystemResult Refuse(int function)
    {
        _logger.LogWarning("S18F{Function} arrived with a body this end could not read; answering CE.", function);

        return SubsystemResult.CommunicationError;
    }
}
