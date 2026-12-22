// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.Objects;

/// <summary>
/// The answering end of the enhanced remote command, S2F49.
/// </summary>
/// <remarks>
/// <para>
/// S2F41 commands the machine, and a cluster tool has four chambers. S2F49 has an <c>OBJSPEC</c> to
/// say which, and its <c>HCACK</c> has a code for one that is not there. This class has no
/// connection of its own; it answers transactions somebody hands it.
/// </para>
/// <para>
/// <strong>It used to answer S2F51 to S2F63 as well</strong>, with bodies that belong to no
/// message. Those functions read back a host's own reports, links, spooling and traces, and
/// <c>Barbatos.SecsGem.Gem</c> answers them.
/// </para>
/// </remarks>
public sealed class EnhancedServicesEquipment
{
    private readonly IEnhancedServiceProvider _provider;
    private readonly ILogger _logger;

    /// <summary>Initialises the answering end.</summary>
    /// <param name="provider">What this machine's objects can be told to do.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="provider"/> is <see langword="null"/>.</exception>
    public EnhancedServicesEquipment(
        IEnhancedServiceProvider provider,
        ILogger<EnhancedServicesEquipment>? logger = null)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _logger = logger ?? NullLogger<EnhancedServicesEquipment>.Instance;
    }

    /// <summary>The one primary this class answers.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } =
    [
        (2, 49),   // Enhanced Remote Command
    ];

    /// <summary>Gets what this end hands its commands to.</summary>
    public IEnhancedServiceProvider Provider => _provider;

    /// <summary>Answers one of the primaries in <see cref="HandledMessages"/>.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the reply is on the wire.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transaction"/> is <see langword="null"/>.</exception>
    public async ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        var reply = transaction.S == 2
            ? await BuildReplyAsync(transaction, cancellationToken).ConfigureAwait(false)
            : null;

        if (reply is null)
        {
            _logger.LogWarning(
                "S{S}F{F} reached the enhanced services handler with nothing to answer it.",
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
    {
        switch (transaction.F)
        {
            case 49:
            {
                if (!EnhancedCodec.TryReadCommand(transaction.Message.Item, out var request, out var faults)
                    || request is null)
                {
                    // S2F50 has a code, unlike the namelist replies in stream 14, so an unreadable
                    // body is said rather than answered with silence. Three is the only defined
                    // code for "what you sent was wrong" that does not also claim the command does
                    // not exist, which this end cannot know - and the list names each parameter
                    // that could be named, as GEM's S2F42 does. Nothing has run.
                    _logger.LogWarning(
                        "S2F49 arrived with a body this end could not read; {Count} parameter(s) named in the reply.",
                        faults.Count);

                    return Reply(
                        50,
                        "EnhancedRemoteCommandAcknowledge",
                        EnhancedCodec.CommandResultBody(new EnhancedCommandResult
                        {
                            Acknowledgement = EnhancedCommandAcknowledgement.InvalidParameter,
                            Parameters = faults,
                        }));
                }

                var result = await CommandedAsync(request, cancellationToken).ConfigureAwait(false);

                return Reply(50, "EnhancedRemoteCommandAcknowledge", EnhancedCodec.CommandResultBody(result));
            }

            default:
                return null;
        }
    }

    /// <summary>Performs a command, and does not let a throwing handler take the link down.</summary>
    /// <remarks>
    /// The guard GEM puts on a remote command handler: one that throws is a bug in the application
    /// and not a reason to drop a link that is serving everything else.
    /// </remarks>
    private async ValueTask<EnhancedCommandResult> CommandedAsync(
        EnhancedCommandRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _provider.CommandAsync(request, cancellationToken).ConfigureAwait(false)
                ?? EnhancedCommandResult.From(EnhancedCommandAcknowledgement.CannotPerformNow);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(
                exception,
                "The handler for enhanced command '{Command}' on '{Object}' threw.",
                request.Command,
                request.ObjectSpecification);

            return EnhancedCommandResult.From(EnhancedCommandAcknowledgement.CannotPerformNow);
        }
    }

    private static SecsMessage Reply(byte function, string name, SecsItem body)
        => new(2, function, replyExpected: false) { Name = name, Item = body };
}
