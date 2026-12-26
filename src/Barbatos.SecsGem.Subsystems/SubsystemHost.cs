// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;

namespace Barbatos.SecsGem.Subsystems;

/// <summary>The end of stream 18 that asks.</summary>
/// <remarks>
/// <para>
/// It has nothing to answer: no message of this stream goes to a host unasked. So a host that wants to know
/// when a tag arrives has to hear it from the machine the reader is on.
/// </para>
/// <para>
/// <strong>A refusal is a result and not an exception.</strong> What throws is a reply that could not be read,
/// a code that <c>SSACK</c> does not have, and a normal answer that names another target than the one asked.
/// </para>
/// </remarks>
public sealed class SubsystemHost
{
    private readonly HsmsConnection _connection;

    /// <summary>Initialises the host's end over a connection.</summary>
    /// <param name="connection">The link. This object does not run it; it only uses it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
    public SubsystemHost(HsmsConnection connection)
        => _connection = connection ?? throw new ArgumentNullException(nameof(connection));

    /// <summary>Reads attributes - S18F1, answered by S18F2.</summary>
    /// <param name="targetId">Of what - <c>TARGETID</c>.</param>
    /// <param name="attributeIds">Which - <c>ATTRID</c>. <strong>An empty list is every one.</strong></param>
    /// <param name="read">
    /// Called once with the values while the reply is alive, and only when it ended normally. There is one for
    /// each attribute that was asked for, in that order. Copy what is kept.
    /// </param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it ended.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read, or did not have a value for each attribute.</exception>
    /// <remarks>
    /// <strong>Ask for names.</strong> A value comes back with no name beside it, and a subsystem that is asked
    /// for every attribute leaves out the ones it does not support, so nothing says which value is whose.
    /// </remarks>
    public async ValueTask<SubsystemReply> ReadAttributesAsync(
        string targetId,
        IReadOnlyList<string> attributeIds,
        Action<IReadOnlyList<SecsItem>> read,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(attributeIds);
        ArgumentNullException.ThrowIfNull(read);

        using var reply = await RequestAsync(
            1,
            "ReadAttributeRequest",
            targetId,
            [SubsystemCodec.Texts(attributeIds, "ATTRID")],
            cancellationToken).ConfigureAwait(false);

        // Two of the three sources that print this reply have the status at its end, and one leaves it out.
        if (reply.Item is not { IsList: true, Count: 3 or 4 } body || body.Items[2] is not { IsList: true } values)
        {
            throw SubsystemCodec.Unreadable(2);
        }

        var answer = Answer(2, targetId, body, body.Count, body.Count == 4 ? 3 : null);

        if (answer.IsNormal)
        {
            if (attributeIds.Count > 0 && values.Count != attributeIds.Count)
            {
                throw new SecsException(
                    $"S18F2 has {values.Count} value(s) for {attributeIds.Count} attribute(s), so nothing says which is whose.");
            }

            read([.. values.Items]);
        }

        return answer;
    }

    /// <summary>Writes attributes - S18F3, answered by S18F4.</summary>
    /// <param name="targetId">Of what - <c>TARGETID</c>.</param>
    /// <param name="attributes">Which, and what to write. The values are disposed with the message.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it ended. There is one result for all of them, and none that says which was wrong.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<SubsystemReply> WriteAttributesAsync(
        string targetId,
        IReadOnlyList<SubsystemAttribute> attributes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(attributes);

        return AcknowledgedAsync(
            3,
            "WriteAttributeRequest",
            targetId,
            [
                SecsItem.L([.. attributes.Select(static attribute => SecsItem.L(
                    SecsItem.A(attribute.Name).Named("ATTRID"),
                    attribute.Value))]),
            ],
            cancellationToken);
    }

    /// <summary>Reads data from a tag - S18F5, answered by S18F6.</summary>
    /// <param name="request">Which data.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The bytes, and how it ended.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<SubsystemData> ReadDataAsync(
        SubsystemDataRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var reply = await RequestAsync(
            5,
            "ReadRequest",
            request.TargetId,
            [SecsItem.A(request.Segment).Named("DATASEG"), SubsystemCodec.Length(request.Length).Named("DATALENGTH")],
            cancellationToken).ConfigureAwait(false);

        var answer = Answer(6, request.TargetId, reply.Item, 4, 3);
        var data = default(ReadOnlyMemory<byte>);

        return !answer.IsNormal || SubsystemCodec.TryReadData(reply.Item!.Items[2], out data)
            ? new SubsystemData { Result = answer.Result, Data = data, Status = answer.Status }
            : throw SubsystemCodec.Unreadable(6);
    }

    /// <summary>Writes data to a tag - S18F7, answered by S18F8.</summary>
    /// <param name="write">The bytes, and where they go.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it ended.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="write"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<SubsystemReply> WriteDataAsync(SubsystemDataWrite write, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(write);

        return AcknowledgedAsync(
            7,
            "WriteDataRequest",
            write.TargetId,
            [
                SecsItem.A(write.Segment).Named("DATASEG"),
                SubsystemCodec.Length(write.Length).Named("DATALENGTH"),
                SubsystemCodec.Data(write.Data),
            ],
            cancellationToken);
    }

    /// <summary>Reads an identifier - S18F9, answered by S18F10.</summary>
    /// <param name="targetId">With which head - <c>TARGETID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The identifier, and how it ended.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="targetId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<SubsystemIdentifier> ReadIdAsync(string targetId, CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(9, "ReadIdRequest", targetId, null, cancellationToken).ConfigureAwait(false);

        var answer = Answer(10, targetId, reply.Item, 4, 3);

        return new SubsystemIdentifier
        {
            Result = answer.Result,
            Id = Id(10, answer, reply.Item!.Items[2]),
            Status = answer.Status,
        };
    }

    /// <summary>Writes an identifier - S18F11, answered by S18F12.</summary>
    /// <param name="targetId">With which head - <c>TARGETID</c>.</param>
    /// <param name="id">The identifier - <c>MID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it ended.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    /// <remarks>
    /// A reader may take an identifier of one length only, and may take it only in
    /// <see cref="SubsystemCommand.Maintenance"/>.
    /// </remarks>
    public ValueTask<SubsystemReply> WriteIdAsync(string targetId, string id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        return AcknowledgedAsync(11, "WriteIdRequest", targetId, [SubsystemCodec.Id(id)], cancellationToken);
    }

    /// <summary>Sends a command - S18F13, answered by S18F14.</summary>
    /// <param name="command">The command. Its parameters are disposed with the message.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it ended.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="command"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<SubsystemReply> CommandAsync(SubsystemCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return AcknowledgedAsync(
            13,
            "SubsystemCommandRequest",
            command.TargetId,
            [SecsItem.A(command.Name).Named("SSCMD"), SecsItem.L([.. command.Parameters])],
            cancellationToken);
    }

    /// <summary>Reads a 2D code and what state it is in - S18F15, answered by S18F16.</summary>
    /// <param name="targetId">With which reader - <c>TARGETID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The identifier, the condition of the code, and how it ended.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="targetId"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<SubsystemCodeCondition> ReadCodeConditionAsync(
        string targetId,
        CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(15, "ReadCodeConditionRequest", targetId, null, cancellationToken)
            .ConfigureAwait(false);

        var answer = Answer(16, targetId, reply.Item, 5, 3);

        return new SubsystemCodeCondition
        {
            Result = answer.Result,
            Id = Id(16, answer, reply.Item!.Items[2]),
            Status = answer.Status,
            Conditions = SubsystemCodec.TryReadTexts(reply.Item.Items[4], out var conditions)
                ? conditions
                : throw SubsystemCodec.Unreadable(16),
        };
    }

    /// <summary>Reads the target, the result and the status, which every reply of this stream has.</summary>
    /// <param name="function">Which reply, for what is thrown.</param>
    /// <param name="targetId">Which target was asked.</param>
    /// <param name="body">The reply.</param>
    /// <param name="count">How many entries it has.</param>
    /// <param name="statusAt">Which of them is the status, or <see langword="null"/> when it was left out.</param>
    private static SubsystemReply Answer(int function, string targetId, SecsItem? body, int count, int? statusAt)
    {
        var status = SubsystemStatus.None;

        if (body is not { IsList: true }
            || body.Count != count
            || !SubsystemCodec.TryReadText(body.Items[0], out var answered)
            || !SubsystemCodec.TryReadText(body.Items[1], out var code)
            || (statusAt is { } place && !SubsystemCodec.TryReadStatus(body.Items[place], out status)))
        {
            throw SubsystemCodec.Unreadable(function);
        }

        if (!SubsystemCodec.TryReadResult(body.Items[1], out var result))
        {
            throw new SecsException($"S18F{function} says SSACK \"{code}\", which is none of its codes.");
        }

        // A refusal may have no target to give back: the one that was asked is what could be wrong.
        if (result is SubsystemResult.Normal && answered != targetId.TrimEnd())
        {
            throw new SecsException($"S18F{function} answers for target \"{answered}\", and \"{targetId}\" was asked.");
        }

        return new SubsystemReply { Result = result, Status = status };
    }

    private static string Id(int function, SubsystemReply answer, SecsItem item)
    {
        var id = string.Empty;

        return !answer.IsNormal || SubsystemCodec.TryReadId(item, out id) ? id : throw SubsystemCodec.Unreadable(function);
    }

    private async ValueTask<SubsystemReply> AcknowledgedAsync(
        byte function,
        string name,
        string targetId,
        SecsItem[] rest,
        CancellationToken cancellationToken)
    {
        using var reply = await RequestAsync(function, name, targetId, rest, cancellationToken).ConfigureAwait(false);

        return Answer(function + 1, targetId, reply.Item, 3, 2);
    }

    private async ValueTask<SecsMessage> RequestAsync(
        byte function,
        string name,
        string targetId,
        SecsItem[]? rest,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(targetId);

        var target = SubsystemCodec.Target(targetId);

        using var primary = new SecsMessage(18, function, replyExpected: true)
        {
            Name = name,
            Item = rest is null ? target : SecsItem.L([target, .. rest]),
        };

        return await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);
    }
}
