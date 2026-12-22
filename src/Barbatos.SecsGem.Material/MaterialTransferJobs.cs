// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Objects;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.Material;

/// <summary>Transfer jobs, S4F19 to S4F26: a host has material moved between machines.</summary>
/// <remarks>
/// <para>
/// The host gives each machine its side of the movement, commands it, and is told when it starts and when
/// it is over. How two machines then agree about the movement between themselves is
/// <see cref="MaterialTransferPartner"/>.
/// </para>
/// <para>
/// One type for both ends, which send different messages: <see cref="EquipmentMessages"/> are the host's,
/// and <see cref="HostMessages"/> the machine's. There is no scheduler here. What a job does is the
/// machine's, and <see cref="AnswerCreate"/> and <see cref="AnswerCommand"/> are where it says so.
/// </para>
/// </remarks>
public sealed class MaterialTransferJobs
{
    private readonly HsmsConnection _connection;
    private readonly ILogger _logger;

    /// <summary>Initialises either end over a connection.</summary>
    /// <param name="connection">The link. This object does not run it; it only uses it.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
    public MaterialTransferJobs(HsmsConnection connection, ILogger<MaterialTransferJobs>? logger = null)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _logger = logger ?? NullLogger<MaterialTransferJobs>.Instance;
    }

    /// <summary>Gets the primaries a machine answers.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> EquipmentMessages { get; } =
    [
        (4, 19),   // Transfer Job Create
        (4, 21),   // Transfer Job Command
        (4, 25),   // Multi-block Inquire
    ];

    /// <summary>Gets the primary a host answers.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> HostMessages { get; } =
    [
        (4, 23),   // Transfer Job Alert
    ];

    /// <summary>Raised when a job starts or is over - S4F23.</summary>
    /// <remarks>S4F24 is a header and nothing else, so a host cannot refuse one. Not raised for one that could not be read.</remarks>
    public event EventHandler<MaterialTransferJobAlertEventArgs>? JobAlerted;

    /// <summary>Gets or sets what a machine answers to a new job - S4F19.</summary>
    /// <remarks>
    /// Refuses until somebody says otherwise. An answer that accepts needs a <c>JobId</c>, and one of
    /// <c>TransferIds</c> for each movement: a host has no other way to tell them apart.
    /// </remarks>
    public Func<MaterialTransferJobRequest, MaterialTransferJobCreated> AnswerCreate { get; set; }
        = static _ => new MaterialTransferJobCreated
        {
            IsAccepted = false,
            Errors = [new ServiceError(ServiceErrorCodes.UnsupportedOption, "this equipment has no transfer jobs.")],
        };

    /// <summary>Gets or sets what a machine answers to a command - S4F21.</summary>
    /// <remarks>The arguments are the job, the command and its parameters. See <see cref="MaterialTransferCommands"/>. Refuses until somebody says otherwise.</remarks>
    public Func<byte, string, IReadOnlyList<MaterialCommandParameter>, MaterialTransferResult> AnswerCommand { get; set; }
        = static (_, _, _) => Refused(ServiceErrorCodes.UnsupportedOption, "this equipment has no transfer jobs.");

    /// <summary>Gets or sets the answer to a host that wants to send a long message - S4F25.</summary>
    /// <remarks>
    /// The arguments are <c>DATAID</c> and <c>DATALENGTH</c>. Grants by default. Nothing here holds a host
    /// to it: a job that comes without asking is served all the same.
    /// </remarks>
    public Func<uint, uint, MaterialGrant> AnswerMultiBlockInquiry { get; set; }
        = static (_, _) => MaterialGrant.Granted;

    /// <summary>Creates a transfer job - S4F19, answered by S4F20.</summary>
    /// <param name="request">What is to be moved.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What the machine calls the job, or what was wrong.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">
    /// The reply could not be read, or accepts a job without naming it and each of its movements.
    /// </exception>
    public async ValueTask<MaterialTransferJobCreated> CreateAsync(
        MaterialTransferJobRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var reply = await RequestAsync(
            19,
            "TransferJobCreate",
            MaterialTransferCodec.JobBody(request),
            cancellationToken).ConfigureAwait(false);

        var created = MaterialTransferCodec.TryReadCreated(reply.Item) ?? throw MaterialCodec.Unreadable(4, 20);

        // The machine has a job either way. What the host cannot do is speak of it.
        if (created.IsAccepted && created.JobId is null)
        {
            throw new SecsException($"S4F20 accepts job '{request.JobName}' and does not say what the machine calls it.");
        }

        return !created.IsAccepted || created.TransferIds.Count == request.Transfers.Count
            ? created
            : throw new SecsException(
                $"S4F20 names {created.TransferIds.Count} transfers of job {created.JobId}, which was given {request.Transfers.Count}.");
    }

    /// <summary>Commands a transfer job - S4F21, answered by S4F22.</summary>
    /// <param name="jobId">What the machine calls it - <c>TRJOBID</c>.</param>
    /// <param name="command">What to do. See <see cref="MaterialTransferCommands"/>.</param>
    /// <param name="parameters">What comes with it. <see langword="null"/> is none.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the machine did it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="command"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<MaterialTransferResult> SendCommandAsync(
        byte jobId,
        string command,
        IReadOnlyList<MaterialCommandParameter>? parameters = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        using var reply = await RequestAsync(
            21,
            "TransferJobCommand",
            MaterialTransferCodec.CommandBody(jobId, command, parameters ?? []),
            cancellationToken).ConfigureAwait(false);

        return reply.Item is { } body && MaterialTransferCodec.TryReadResult(body) is { } result
            ? result
            : throw MaterialCodec.Unreadable(4, 22);
    }

    /// <summary>Asks whether a long message may be sent - S4F25, answered by S4F26.</summary>
    /// <param name="dataId">The <c>DATAID</c> the message will have.</param>
    /// <param name="length">How long it is - <c>DATALENGTH</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    /// <remarks>For SECS-I, as <see cref="MaterialHost.InquireMultiBlockAsync"/> is.</remarks>
    public async ValueTask<MaterialGrant> InquireMultiBlockAsync(
        uint dataId,
        uint length,
        CancellationToken cancellationToken = default)
    {
        using var reply = await RequestAsync(
            25,
            "MultiBlockInquire",
            MaterialCodec.InquiryBody(dataId, length),
            cancellationToken).ConfigureAwait(false);

        return (MaterialGrant)MaterialCodec.ReadCode(reply, (byte)MaterialGrant.Other);
    }

    /// <summary>Tells the host that a job has started or is over - S4F23, answered by S4F24.</summary>
    /// <param name="jobId">What the machine calls it - <c>TRJOBID</c>.</param>
    /// <param name="jobName">What the host calls it - <c>TRJOBNAME</c>.</param>
    /// <param name="milestone">What it has reached - <c>TRJOBMS</c>.</param>
    /// <param name="errors">What went wrong. Any at all makes <c>TRACK</c> false.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the host has confirmed it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="jobName"/> is <see langword="null"/>.</exception>
    public async ValueTask AlertAsync(
        byte jobId,
        string jobName,
        MaterialTransferJobMilestone milestone,
        IReadOnlyList<ServiceError>? errors = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(jobName);

        using var reply = await RequestAsync(
            23,
            "TransferJobAlert",
            MaterialTransferCodec.AlertBody(jobId, jobName, milestone, errors ?? []),
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Answers one of the primaries of either end.</summary>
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
            (4, 19) => Reply(20, "TransferJobAcknowledge", OnCreate(body)),
            (4, 21) => Reply(22, "TransferCommandAcknowledge", OnCommand(body)),
            (4, 23) => OnAlert(body),
            (4, 25) => Reply(26, "MultiBlockGrant", OnInquiry(body)),
            _ => null,
        };

        if (reply is null)
        {
            _logger.LogWarning(
                "S{Stream}F{Function} reached the transfer jobs, which do not answer it.",
                transaction.S,
                transaction.F);

            return;
        }

        if (transaction.ReplyExpected)
        {
            await transaction.ReplyAsync(reply, cancellationToken).ConfigureAwait(false);
        }
    }

    private SecsItem OnCreate(SecsItem? body)
    {
        if (MaterialTransferCodec.TryReadJob(body) is { } job)
        {
            return MaterialTransferCodec.CreatedBody(AnswerCreate(job));
        }

        LogUnread(19);

        return MaterialTransferCodec.CreatedBody(new MaterialTransferJobCreated
        {
            IsAccepted = false,
            Errors = [new ServiceError(ServiceErrorCodes.SyntaxError, Unread)],
        });
    }

    private SecsItem OnCommand(SecsItem? body)
    {
        if (MaterialTransferCodec.TryReadCommand(body, out var jobId, out var command, out var parameters))
        {
            return MaterialTransferCodec.ResultBody(AnswerCommand(jobId, command, parameters));
        }

        LogUnread(21);

        return MaterialTransferCodec.ResultBody(Refused(ServiceErrorCodes.SyntaxError, Unread));
    }

    private SecsMessage OnAlert(SecsItem? body)
    {
        if (MaterialTransferCodec.TryReadAlert(body) is { } alert)
        {
            JobAlerted?.Invoke(this, alert);
        }
        else
        {
            LogUnread(23);
        }

        return new SecsMessage(4, 24, replyExpected: false) { Name = "TransferAlertAcknowledge" };
    }

    private SecsItem OnInquiry(SecsItem? body)
    {
        var grant = MaterialGrant.DuplicateDataId;

        if (MaterialCodec.TryReadInquiry(body, out var dataId, out var length))
        {
            grant = length > uint.MaxValue ? MaterialGrant.NoSpace : AnswerMultiBlockInquiry(dataId, (uint)length);
        }
        else
        {
            LogUnread(25);
        }

        return SecsItem.B((byte)grant).Named("GRANT");
    }

    private const string Unread = "the message could not be read.";

    private void LogUnread(int function)
        => _logger.LogWarning("S4F{Function} arrived with a body this end could not read; nothing came of it.", function);

    private static MaterialTransferResult Refused(uint code, string text)
        => new() { IsAccepted = false, Errors = [new ServiceError(code, text)] };

    private static SecsMessage Reply(byte function, string name, SecsItem body)
        => new(4, function, replyExpected: false) { Name = name, Item = body };

    private async ValueTask<SecsMessage> RequestAsync(
        byte function,
        string name,
        SecsItem body,
        CancellationToken cancellationToken)
    {
        using var primary = new SecsMessage(4, function, replyExpected: true) { Name = name, Item = body };

        return await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);
    }
}
