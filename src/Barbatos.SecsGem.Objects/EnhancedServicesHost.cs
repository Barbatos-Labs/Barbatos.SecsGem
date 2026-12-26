// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.Objects;

/// <summary>
/// The asking end of the enhanced remote command, S2F49: S2F41 addressed to one object.
/// </summary>
/// <remarks>
/// This class declares no handlers, because a host answers nothing here. An equipment uses
/// <see cref="EnhancedServicesEquipment"/>.
/// </remarks>
public sealed class EnhancedServicesHost
{
    private readonly HsmsConnection _connection;
    private readonly ILogger _logger;

    /// <summary>Initialises the asking end over a connection.</summary>
    /// <param name="connection">The link. This object does not run it; it only uses it.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
    public EnhancedServicesHost(HsmsConnection connection, ILogger<EnhancedServicesHost>? logger = null)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _logger = logger ?? NullLogger<EnhancedServicesHost>.Instance;
    }

    /// <summary>Tells one object to do something - S2F49, answered by S2F50.</summary>
    /// <param name="objectSpecification">Which object.</param>
    /// <param name="command">What to do - <c>RCMD</c>.</param>
    /// <param name="parameters">What to do it with. <see langword="null"/> sends an empty list.</param>
    /// <param name="dataId">The host's own correlation number - <c>DATAID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The code, and anything wrong with a parameter.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="objectSpecification"/> or <paramref name="command"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    /// <remarks>
    /// Read <see cref="EnhancedCommandResult.IsAccepted"/> rather than comparing the code to
    /// nought: <see cref="EnhancedCommandAcknowledgement.CompletionLater"/> is also a success, and
    /// treating it as a failure is the commonest mistake a host makes against this message.
    /// </remarks>
    public async ValueTask<EnhancedCommandResult> CommandAsync(
        string objectSpecification,
        string command,
        IReadOnlyList<ObjectParameter>? parameters = null,
        uint dataId = 0,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(objectSpecification);
        ArgumentNullException.ThrowIfNull(command);

        var request = new EnhancedCommandRequest
        {
            ObjectSpecification = objectSpecification,
            Command = command,
            DataId = dataId,
            Parameters = parameters ?? [],
        };

        using var reply = await RequestAsync(
            new SecsMessage(2, 49, replyExpected: true)
            {
                Name = "EnhancedRemoteCommandSend",
                Item = EnhancedCodec.CommandBody(request),
            },
            cancellationToken).ConfigureAwait(false);

        return EnhancedCodec.ReadCommandResult(reply.Item, _logger)
            ?? throw new SecsException("S2F50 did not have the body it should, and nothing in it can be relied on.");
    }

    private async ValueTask<SecsMessage> RequestAsync(SecsMessage primary, CancellationToken cancellationToken)
    {
        using (primary)
        {
            return await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);
        }
    }
}
