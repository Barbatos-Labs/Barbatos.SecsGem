// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Internal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.ProcessJobs;

/// <summary>
/// The host side of stream 16: what it asks and commands, and the two reports it confirms.
/// </summary>
/// <remarks>
/// A host has no process jobs of its own, so this class holds no state. A refusal is a result with errors
/// in it and not an exception; a reply this end cannot read is one.
/// </remarks>
public sealed class ProcessJobHost
{
    private readonly HsmsConnection _connection;
    private readonly ILogger _logger;
    private uint _dataId;

    /// <summary>Initialises the host side over a connection.</summary>
    /// <param name="connection">The link. This object does not run it; it only uses it.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
    public ProcessJobHost(HsmsConnection connection, ILogger<ProcessJobHost>? logger = null)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _logger = logger ?? NullLogger<ProcessJobHost>.Instance;
    }

    /// <summary>Gets every primary this end answers.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } =
    [
        (16, 7),    // Process Job Alert Notify
        (16, 9),    // Process Job Event Notify
    ];

    /// <summary>Raised when a job reaches a milestone - S16F7.</summary>
    /// <remarks>
    /// Raised only for a report this end could read. S16F8 is a header and nothing else, so a handler
    /// cannot refuse one: it is told, and that is all.
    /// </remarks>
    public event EventHandler<ProcessJobAlertEventArgs>? Alerted;

    /// <summary>Raised when something else happens to a job - S16F9.</summary>
    /// <remarks>Raised only for a report this end could read. The confirmation cannot refuse it either.</remarks>
    public event EventHandler<ProcessJobEventEventArgs>? EventNotified;

    /// <summary>Answers one of the primaries in <see cref="HandledMessages"/>.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the reply is on the wire.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transaction"/> is <see langword="null"/>.</exception>
    public async ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        switch (transaction.S, transaction.F)
        {
            case (16, 7) when ProcessJobCodec.TryReadAlert(transaction.Message.Item) is { } alert:
                Alerted?.Invoke(this, alert);
                break;

            case (16, 9) when ProcessJobCodec.TryReadEvent(transaction.Message.Item) is { } happened:
                EventNotified?.Invoke(this, happened);
                break;

            case (16, 7 or 9):
                _logger.LogWarning(
                    "S16F{Function} arrived with a body this end could not read; confirming it and raising nothing.",
                    transaction.F);
                break;

            default:
                _logger.LogWarning(
                    "S{Stream}F{Function} reached the process job host, which does not answer it.",
                    transaction.S,
                    transaction.F);
                return;
        }

        if (transaction.ReplyExpected)
        {
            using var reply = new SecsMessage(16, (byte)(transaction.F + 1), replyExpected: false)
            {
                Name = transaction.F == 7 ? "ProcessJobAlertConfirm" : "ProcessJobEventConfirm",
            };

            await transaction.ReplyAsync(reply, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Asks whether a long message may be sent - S16F1, answered by S16F2.</summary>
    /// <param name="dataId">The <c>DATAID</c> the message will have.</param>
    /// <param name="length">How long it is - <c>DATALENGTH</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    /// <remarks>
    /// For SECS-I, where a message of more than one block needs leave. HSMS has no blocks, and nothing
    /// here asks by itself.
    /// </remarks>
    public async ValueTask<ProcessJobGrant> InquireAsync(
        uint dataId,
        uint length,
        CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            1,
            "ProcessJobDataInquire",
            ProcessJobCodec.InquireBody(dataId, length),
            cancellationToken).ConfigureAwait(false);

        return reply.Item is { } item && ServiceReplyItems.TryReadUnsigned(item, byte.MaxValue, out var code)
            ? (ProcessJobGrant)Math.Min((byte)code, (byte)ProcessJobGrant.Other)
            : throw Unreadable(2);
    }

    /// <summary>Creates a process job and names it - S16F11, answered by S16F12.</summary>
    /// <param name="definition">What it is to be.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the machine took it, and what was wrong when it did not.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="definition"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="definition"/> has no name. <see cref="CreateUnnamedAsync"/> is for that.
    /// </exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<ProcessJobResult> CreateAsync(
        ProcessJobDefinition definition,
        CancellationToken cancellationToken = default)
    {
        ThrowIfUnnamed(definition, nameof(definition));

        return JobAsync(11, "ProcessJobCreateEnh", ProcessJobCodec.CreateEnhancedBody(NextDataId(), definition), cancellationToken);
    }

    /// <summary>Creates a process job and lets the machine name it - S16F3, answered by S16F4.</summary>
    /// <param name="definition">What it is to be.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the machine took it, with the name it gave the job.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="definition"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="definition"/> has something this message cannot carry: a name, slots of a carrier
    /// or events that pause the job.
    /// </exception>
    /// <exception cref="SecsException">The reply could not be read, or it accepted the job and named none.</exception>
    public async ValueTask<ProcessJobResult> CreateUnnamedAsync(
        ProcessJobDefinition definition,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(definition);

        if (definition.ProcessJobId is not null
            || definition.PauseEventIds.Count > 0
            || definition.Material.Carriers.Any(static carrier => carrier.Slots.Count > 0))
        {
            throw new ArgumentException(
                "S16F3 carries no job name, no slots and no pause events. CreateAsync sends the message that does.",
                nameof(definition));
        }

        var result = await JobAsync(
            3,
            "ProcessJobCreateRequest",
            ProcessJobCodec.CreateBody(NextDataId(), definition),
            cancellationToken).ConfigureAwait(false);

        return result is { IsAccepted: true, ProcessJobId.Length: 0 }
            ? throw new SecsException("S16F4 accepted a process job and did not say what it is called.")
            : result;
    }

    /// <summary>Creates several process jobs - S16F15, answered by S16F16.</summary>
    /// <param name="definitions">What they are to be.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The jobs that were created, and what was wrong with the others.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="definitions"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">One of them has no name.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<ProcessJobsResult> CreateAllAsync(
        IReadOnlyList<ProcessJobDefinition> definitions,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(definitions);

        foreach (var definition in definitions)
        {
            ThrowIfUnnamed(definition, nameof(definitions));
        }

        return JobsAsync(15, "ProcessJobMultiCreate", ProcessJobCodec.CreateAllBody(NextDataId(), definitions), cancellationToken);
    }

    /// <summary>Commands a process job - S16F5, answered by S16F6.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <param name="command">What to do. See <see cref="ProcessJobCommands"/>.</param>
    /// <param name="parameters">What to say with it - <c>CPNAME</c> and <c>CPVAL</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the machine did it, and what was wrong when it did not.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobId"/> or <paramref name="command"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<ProcessJobResult> CommandAsync(
        string processJobId,
        string command,
        IReadOnlyList<ProcessJobParameter>? parameters = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(processJobId);
        ArgumentNullException.ThrowIfNull(command);

        return JobAsync(
            5,
            "ProcessJobCommandRequest",
            ProcessJobCodec.CommandBody(NextDataId(), processJobId, command, parameters ?? []),
            cancellationToken);
    }

    /// <summary>Takes jobs out of the queue - S16F17, answered by S16F18.</summary>
    /// <param name="processJobIds">Which jobs.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The jobs that were taken out, and what was wrong with the others.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobIds"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<ProcessJobsResult> DequeueAsync(
        IReadOnlyList<string> processJobIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(processJobIds);

        return JobsAsync(17, "ProcessJobDequeue", ProcessJobCodec.JobIds(processJobIds), cancellationToken);
    }

    /// <summary>Lists every process job the machine has - S16F19, answered by S16F20.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Each job and its state.</returns>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<IReadOnlyList<ProcessJobStatus>> ListAsync(CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(19, "ProcessJobGetAllJobs", null, cancellationToken).ConfigureAwait(false);

        return ProcessJobCodec.TryReadJobList(reply.Item) ?? throw Unreadable(20);
    }

    /// <summary>Asks how many more jobs can be created - S16F21, answered by S16F22.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns><c>PRJOBSPACE</c>.</returns>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<ushort> GetSpaceAsync(CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(21, "ProcessJobGetSpace", null, cancellationToken).ConfigureAwait(false);

        return reply.Item is { } item && ServiceReplyItems.TryReadUnsigned(item, ushort.MaxValue, out var space)
            ? (ushort)space
            : throw Unreadable(22);
    }

    /// <summary>Sets recipe variables of a job - S16F23, answered by S16F24.</summary>
    /// <param name="processJobId">Which job.</param>
    /// <param name="parameters">The variables.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the machine took them, and what was wrong when it did not.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<ProcessJobResult> SetRecipeVariablesAsync(
        string processJobId,
        IReadOnlyList<ProcessJobParameter> parameters,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(processJobId);
        ArgumentNullException.ThrowIfNull(parameters);

        using var reply = await RequestAsync(
            23,
            "ProcessJobSetRecipeVariable",
            ProcessJobCodec.VariablesBody(processJobId, parameters),
            cancellationToken).ConfigureAwait(false);

        return ServiceReplyItems.TryReadResult(reply.Item, out var isAccepted, out var errors)
            ? new ProcessJobResult { ProcessJobId = processJobId, IsAccepted = isAccepted, Errors = errors }
            : throw Unreadable(24);
    }

    /// <summary>Says who starts jobs once they are set up - S16F25, answered by S16F26.</summary>
    /// <param name="processJobIds">Which jobs.</param>
    /// <param name="startsAutomatically">Whether the machine does - <c>PRPROCESSSTART</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The jobs that now start that way, and what was wrong with the others.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobIds"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<ProcessJobsResult> SetStartMethodAsync(
        IReadOnlyList<string> processJobIds,
        bool startsAutomatically,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(processJobIds);

        return JobsAsync(
            25,
            "ProcessJobSetStartMethod",
            ProcessJobCodec.StartMethodBody(processJobIds, startsAutomatically),
            cancellationToken);
    }

    /// <summary>Says in what order material is worked through - S16F29, answered by S16F30.</summary>
    /// <param name="order">The order.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the machine took it. The reply has no room to say why not.</returns>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<bool> SetMaterialOrderAsync(
        ProcessJobMaterialOrder order,
        CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            29,
            "ProcessJobSetMaterialOrder",
            SecsItem.U1((byte)order).Named("PRMTRLORDER"),
            cancellationToken).ConfigureAwait(false);

        return reply.Item is { } item && ServiceReplyItems.TryReadFlag(item, out var isAccepted)
            ? isAccepted
            : throw Unreadable(30);
    }

    private static void ThrowIfUnnamed(ProcessJobDefinition definition, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(definition, parameterName);

        if (string.IsNullOrEmpty(definition.ProcessJobId))
        {
            throw new ArgumentException("the process job has no name.", parameterName);
        }
    }

    private uint NextDataId() => Interlocked.Increment(ref _dataId);

    private async ValueTask<ProcessJobResult> JobAsync(
        byte function,
        string name,
        SecsItem body,
        CancellationToken cancellationToken)
    {
        using var reply = await RequestAsync(function, name, body, cancellationToken).ConfigureAwait(false);

        return ProcessJobCodec.TryReadJobResult(reply.Item) ?? throw Unreadable(function + 1);
    }

    private async ValueTask<ProcessJobsResult> JobsAsync(
        byte function,
        string name,
        SecsItem body,
        CancellationToken cancellationToken)
    {
        using var reply = await RequestAsync(function, name, body, cancellationToken).ConfigureAwait(false);

        return ProcessJobCodec.TryReadJobsResult(reply.Item) ?? throw Unreadable(function + 1);
    }

    private async ValueTask<SecsMessage> RequestAsync(
        byte function,
        string name,
        SecsItem? body,
        CancellationToken cancellationToken)
    {
        using var primary = new SecsMessage(16, function, replyExpected: true) { Name = name, Item = body };

        return await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);
    }

    private static SecsException Unreadable(int function)
        => new($"S16F{function} arrived with a body this end could not read.");
}
