// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.ControlJobs.Internal;
using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Objects;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.ControlJobs;

/// <summary>The equipment side of <c>S16F27</c>, the one message that commands a control job.</summary>
/// <remarks>
/// <para>
/// A translator and nothing else: every refusal it sends for a job comes from the
/// <see cref="ControlJobManager"/>, which has no idea a wire exists.
/// </para>
/// <para>
/// A job is created, read and deleted as an object on stream 14, by
/// <see cref="ControlJobObjectProvider"/>. It can be commanded there as well, and the answer there is a
/// code that cannot say why; this one can.
/// </para>
/// </remarks>
public sealed class ControlJobEquipment
{
    private readonly ControlJobManager _manager;
    private readonly ILogger _logger;

    /// <summary>Initialises the equipment side over a manager.</summary>
    /// <param name="manager">The state machines.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="manager"/> is <see langword="null"/>.</exception>
    public ControlJobEquipment(ControlJobManager manager, ILogger<ControlJobEquipment>? logger = null)
    {
        _manager = manager ?? throw new ArgumentNullException(nameof(manager));
        _logger = logger ?? NullLogger<ControlJobEquipment>.Instance;
    }

    /// <summary>Gets every primary this end answers.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } =
    [
        (16, 27),   // Control Job Command Request
    ];

    /// <summary>
    /// Gets or sets who takes the parameter of a command, or <see langword="null"/> when nobody does.
    /// </summary>
    /// <remarks>
    /// The arguments are the job, the command and what came with it. Asked before the command is
    /// performed, and only for one that has a parameter; a returned error refuses it. With nobody here
    /// such a command is refused, because performing it would tell the host its parameter was obeyed.
    /// </remarks>
    public Func<string, ControlJobCommand, ControlJobCommandParameter, ServiceError?>? AcceptCommandParameter { get; set; }

    /// <summary>Answers one of the primaries in <see cref="HandledMessages"/>.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the reply is on the wire.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transaction"/> is <see langword="null"/>.</exception>
    public async ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        if ((transaction.S, transaction.F) is not (16, 27))
        {
            _logger.LogWarning(
                "S{Stream}F{Function} reached the control job equipment, which does not answer it.",
                transaction.S,
                transaction.F);

            return;
        }

        var error = Perform(transaction.Message.Item);

        if (transaction.ReplyExpected)
        {
            using var reply = new SecsMessage(16, 28, replyExpected: false)
            {
                Name = "ControlJobCommandAcknowledge",
                Item = ControlJobCodec.AcknowledgeBody(error),
            };

            await transaction.ReplyAsync(reply, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Performs a command, and returns what was wrong with it.</summary>
    private ServiceError? Perform(SecsItem? body)
    {
        ServiceError? error;

        if (!ControlJobCodec.TryReadCommand(body, out var controlJobId, out var command, out var parameter))
        {
            error = new ServiceError(ServiceErrorCodes.SyntaxError, "the message could not be read.");
        }
        else if (parameter is null)
        {
            error = _manager.Command(controlJobId, command).Error;
        }
        else
        {
            error = AcceptCommandParameter is { } accept
                ? accept(controlJobId, command, parameter)
                : new ServiceError(
                    ServiceErrorCodes.ParametersImproperlySpecified,
                    $"this equipment takes no parameter '{parameter.Name}' with a command.");

            error ??= _manager.Command(controlJobId, command).Error;
        }

        if (error is not null)
        {
            _logger.LogWarning("A control job command was refused: {Reason}", error.Text);
        }

        return error;
    }
}
