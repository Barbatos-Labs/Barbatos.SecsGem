// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Internal;
using Barbatos.SecsGem.Objects;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.ProcessJobs;

/// <summary>
/// The equipment side of stream 16: it answers the host out of a <see cref="ProcessJobManager"/>, and
/// tells it what became of a job.
/// </summary>
/// <remarks>
/// <para>
/// A translator and nothing else: every refusal it sends for a job comes from the manager, which has no
/// idea a wire exists.
/// </para>
/// <para>
/// <strong>S16F13 is not answered.</strong> It duplicates a job, and no public source says what its body
/// is. S16F27, the command for a control job, belongs to <c>Barbatos.SecsGem.ControlJobs</c>.
/// </para>
/// <para>
/// <strong>A state change sends nothing by itself.</strong> The manager raises its event inside its own
/// lock, so a send started there would hold the lock across the start of a transaction. The application
/// queues the arguments and gives them to
/// <see cref="AlertAsync(ProcessJobStateChangedEventArgs, CancellationToken)"/>; the README shows how.
/// </para>
/// </remarks>
public sealed class ProcessJobEquipment
{
    private const string Unreadable = "the message could not be read.";

    private readonly ProcessJobManager _manager;
    private readonly HsmsConnection _connection;
    private readonly TimeProvider _clock;
    private readonly ILogger _logger;

    /// <summary>Initialises the equipment side over a connection and a manager.</summary>
    /// <param name="manager">The state machines.</param>
    /// <param name="connection">The link. This object does not run it; it only uses it.</param>
    /// <param name="clock">Where a <c>TIMESTAMP</c> comes from. <see langword="null"/> uses the system clock.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="manager"/> or <paramref name="connection"/> is <see langword="null"/>.</exception>
    public ProcessJobEquipment(
        ProcessJobManager manager,
        HsmsConnection connection,
        TimeProvider? clock = null,
        ILogger<ProcessJobEquipment>? logger = null)
    {
        _manager = manager ?? throw new ArgumentNullException(nameof(manager));
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _clock = clock ?? TimeProvider.System;
        _logger = logger ?? NullLogger<ProcessJobEquipment>.Instance;
    }

    /// <summary>Gets every primary this end answers.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } =
    [
        (16, 1),    // Multi-block Process Job Data Inquire
        (16, 3),    // Process Job Create Request
        (16, 5),    // Process Job Command Request
        (16, 11),   // Create, with a name, slots and pause events
        (16, 15),   // Create several
        (16, 17),   // Dequeue
        (16, 19),   // Get all jobs
        (16, 21),   // Get space
        (16, 23),   // Set recipe variables
        (16, 25),   // Set start method
        (16, 29),   // Set material order
    ];

    /// <summary>Gets or sets the answer to a host that wants to send a long message - S16F1.</summary>
    /// <remarks>
    /// The parameters are <c>DATAID</c> and <c>DATALENGTH</c>. Grants by default. Nothing here holds a
    /// host to it: a create that comes without asking is served all the same.
    /// </remarks>
    public Func<uint, uint, ProcessJobGrant> AnswerMultiBlockInquiry { get; set; }
        = static (_, _) => ProcessJobGrant.Granted;

    /// <summary>Gets or sets the form of <c>TIMESTAMP</c> in the two reports.</summary>
    /// <remarks>
    /// This package does not know GEM's <c>TimeFormat</c> constant. An application that has it sets both.
    /// </remarks>
    public SecsTimeFormat TimeFormat { get; set; } = SecsTimeFormat.Characters16;

    /// <summary>
    /// Gets or sets who takes the parameters of a command, or <see langword="null"/> when nobody does.
    /// </summary>
    /// <remarks>
    /// The arguments are the job, the command and what came with it. Asked before the command is
    /// performed, and only for one that has parameters; a returned error refuses it. With nobody here
    /// such a command is refused, because performing it would tell the host its parameters were obeyed.
    /// </remarks>
    public Func<string, string, IReadOnlyList<ProcessJobParameter>, ServiceError?>? AcceptCommandParameters { get; set; }

    /// <summary>Answers one of the primaries in <see cref="HandledMessages"/>.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the reply is on the wire.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transaction"/> is <see langword="null"/>.</exception>
    public async ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        var body = transaction.Message.Item;
        var reply = transaction.S != 16 ? null : transaction.F switch
        {
            1 => Reply(2, "ProcessJobDataGrant", SecsItem.B((byte)Inquired(body)).Named("GRANT")),
            3 => JobReply(4, "ProcessJobCreateAcknowledge", Create(ProcessJobCodec.TryReadCreate(body), string.Empty)),
            5 => JobReply(6, "ProcessJobCommandAcknowledge", Command(body)),
            11 => JobReply(12, "ProcessJobCreateEnhAcknowledge", Create(ProcessJobCodec.TryReadJob(body, first: 1), NameIn(body))),
            15 => JobsReply(16, "ProcessJobMultiCreateAcknowledge", CreateAll(body)),
            17 => JobsReply(18, "ProcessJobDequeueAcknowledge", ForEach(body, 17, _manager.Dequeue)),
            19 => Reply(20, "ProcessJobAllJobsSend", ProcessJobCodec.JobListBody(_manager.Jobs)),
            21 => Reply(22, "ProcessJobSpaceSend", SecsItem.U2(_manager.RemainingSpace).Named("PRJOBSPACE")),
            23 => VariablesReply(body),
            25 => JobsReply(26, "ProcessJobStartMethodAcknowledge", SetStartMethod(body)),
            29 => Reply(30, "ProcessJobMaterialOrderAcknowledge", SecsItem.Boolean(SetMaterialOrder(body)).Named("ACKA")),
            _ => null,
        };

        if (reply is null)
        {
            _logger.LogWarning(
                "S{Stream}F{Function} reached the process job equipment, which does not answer it.",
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

    /// <summary>Tells the host that a job reached a milestone - S16F7, confirmed by S16F8.</summary>
    /// <param name="processJobId">Which job - <c>PRJOBID</c>.</param>
    /// <param name="milestone">What it reached.</param>
    /// <param name="errors">What was wrong. Any at all makes <c>ACKA</c> false.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes when the host has confirmed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobId"/> is <see langword="null"/>.</exception>
    public ValueTask AlertAsync(
        string processJobId,
        ProcessJobMilestone milestone,
        IReadOnlyList<ServiceError>? errors = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(processJobId);

        return NotifyAsync(
            7,
            "ProcessJobAlertNotify",
            ProcessJobCodec.AlertBody(ProcessJobCodec.Time(_clock.GetUtcNow(), TimeFormat), processJobId, milestone, errors is not { Count: > 0 }, errors ?? []),
            cancellationToken);
    }

    /// <summary>Tells the host about a state change, when it is a milestone.</summary>
    /// <param name="change">What <see cref="ProcessJobManager.JobStateChanged"/> raised.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes when the host has confirmed, or at once when there is nothing to say.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="change"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// A job that was stopped, aborted or cancelled is complete and did not end well, so its alert has
    /// <c>ACKA</c> false and the error that says which.
    /// </remarks>
    public ValueTask AlertAsync(ProcessJobStateChangedEventArgs change, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(change);

        ServiceError? error = change.Completion switch
        {
            ProcessJobCompletion.Stopped => new(ServiceErrorCodes.JobStopped, "the job was stopped."),
            ProcessJobCompletion.Aborted => new(ServiceErrorCodes.JobAborted, "the job was aborted."),
            ProcessJobCompletion.Cancelled => new(ServiceErrorCodes.JobCancelled, "the job was cancelled."),
            _ => null,
        };

        return change.Milestone is { } milestone
            ? AlertAsync(change.Job.ProcessJobId, milestone, error is null ? [] : [error], cancellationToken)
            : ValueTask.CompletedTask;
    }

    /// <summary>Tells the host that something happened to a job - S16F9, confirmed by S16F10.</summary>
    /// <param name="processJobId">Which job - <c>PRJOBID</c>.</param>
    /// <param name="processJobEvent">What happened.</param>
    /// <param name="variables">What to report with it.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes when the host has confirmed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="processJobId"/> is <see langword="null"/>.</exception>
    public ValueTask NotifyAsync(
        string processJobId,
        ProcessJobEvent processJobEvent,
        IReadOnlyList<ProcessJobVariable>? variables = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(processJobId);

        return NotifyAsync(
            9,
            "ProcessJobEventNotify",
            ProcessJobCodec.EventBody(ProcessJobCodec.Time(_clock.GetUtcNow(), TimeFormat), processJobId, processJobEvent, variables ?? []),
            cancellationToken);
    }

    private async ValueTask NotifyAsync(byte function, string name, SecsItem body, CancellationToken cancellationToken)
    {
        using var primary = new SecsMessage(16, function, replyExpected: true) { Name = name, Item = body };

        // Header only: there is nothing in the reply to read.
        using var reply = await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);
    }

    private ProcessJobGrant Inquired(SecsItem? body)
    {
        // DATAID names the message the grant is for, so one that cannot be read is granted nothing. A
        // length no U4 holds is more than the delegate can be told about, and more than there is room for.
        if (body is not { IsList: true, Count: 2 }
            || !ServiceReplyItems.TryReadUnsigned(body.Items[0], uint.MaxValue, out var dataId)
            || !ServiceReplyItems.TryReadUnsigned(body.Items[1], ulong.MaxValue, out var length))
        {
            Warn(1);
            return ProcessJobGrant.DuplicateDataId;
        }

        return length > uint.MaxValue ? ProcessJobGrant.NoSpace : AnswerMultiBlockInquiry((uint)dataId, (uint)length);
    }

    /// <summary>The job a message names, for a refusal of a message that says nothing else readable.</summary>
    private static string NameIn(SecsItem? body)
        => body is { IsList: true, Count: > 1 }
            && ProcessJobCodec.TryReadText(body.Items[1], out var processJobId)
                ? processJobId
                : string.Empty;

    private ProcessJobResult Create(ProcessJobDefinition? definition, string processJobId)
        => definition is null
            ? ProcessJobResult.Refused(processJobId, ServiceErrorCodes.SyntaxError, Unreadable)
            : _manager.Create(definition);

    private ProcessJobResult Command(SecsItem? body)
    {
        if (body is not { IsList: true, Count: 4 }
            || !ProcessJobCodec.TryReadText(body.Items[1], out var processJobId)
            || !ProcessJobCodec.TryReadText(body.Items[2], out var command)
            || ProcessJobCodec.TryReadParameters(body.Items[3]) is not { } parameters)
        {
            return ProcessJobResult.Refused(NameIn(body), ServiceErrorCodes.SyntaxError, Unreadable);
        }

        if (parameters.Count > 0)
        {
            var error = AcceptCommandParameters is { } accept
                ? accept(processJobId, command, parameters)
                : new ServiceError(
                    ServiceErrorCodes.ParametersImproperlySpecified,
                    $"this equipment takes no parameters with '{command}'.");

            if (error is not null)
            {
                return ProcessJobResult.Refused(processJobId, error);
            }
        }

        return _manager.Command(processJobId, command);
    }

    private ProcessJobsResult CreateAll(SecsItem? body)
    {
        if (body is not { IsList: true, Count: 2 } || !body.Items[1].IsList)
        {
            return Unread(15);
        }

        List<ProcessJobDefinition> definitions = new(body.Items[1].Count);

        // Read whole before any is created: a list with one job in it that cannot be read is not a list
        // of the others.
        foreach (var entry in body.Items[1].Items)
        {
            if (ProcessJobCodec.TryReadJob(entry, first: 0) is not { } definition)
            {
                return Unread(15);
            }

            definitions.Add(definition);
        }

        return ForEach(definitions, _manager.Create);
    }

    private ProcessJobsResult SetStartMethod(SecsItem? body)
        => body is { IsList: true, Count: 2 }
            && ServiceReplyItems.TryReadFlag(body.Items[1], out var startsAutomatically)
                ? ForEach(body.Items[0], 25, id => _manager.SetStartMethod(id, startsAutomatically))
                : Unread(25);

    private ProcessJobsResult ForEach(SecsItem? list, byte function, Func<string, ProcessJobResult> act)
        => ProcessJobCodec.TryReadTexts(list) is { } processJobIds ? ForEach(processJobIds, act) : Unread(function);

    /// <summary>Does something for each job, and reports which it worked for and why not the others.</summary>
    /// <remarks>
    /// An empty list is refused. It could mean no job or every job, no public source says which, and
    /// taking every job out of the queue is not something to do on a guess.
    /// </remarks>
    private ProcessJobsResult ForEach<T>(List<T> jobs, Func<T, ProcessJobResult> act)
    {
        if (jobs.Count == 0)
        {
            return new ProcessJobsResult
            {
                IsAccepted = false,
                Errors = [new ServiceError(ServiceErrorCodes.InsufficientParameters, "no process job is named.")],
            };
        }

        List<string> done = [];
        List<ServiceError> errors = [];

        foreach (var job in jobs)
        {
            var result = act(job);

            if (result.IsAccepted)
            {
                done.Add(result.ProcessJobId);
            }
            else
            {
                errors.AddRange(result.Errors);
            }
        }

        return new ProcessJobsResult { ProcessJobIds = done, IsAccepted = errors.Count == 0, Errors = errors };
    }

    private ProcessJobsResult Unread(byte function)
    {
        Warn(function);

        return new ProcessJobsResult
        {
            IsAccepted = false,
            Errors = [new ServiceError(ServiceErrorCodes.SyntaxError, Unreadable)],
        };
    }

    private SecsMessage VariablesReply(SecsItem? body)
    {
        var result = body is { IsList: true, Count: 2 }
            && ProcessJobCodec.TryReadText(body.Items[0], out var processJobId)
            && ProcessJobCodec.TryReadParameters(body.Items[1]) is { } parameters
                ? _manager.SetRecipeVariables(processJobId, parameters)
                : ProcessJobResult.Refused(string.Empty, ServiceErrorCodes.SyntaxError, Unreadable);

        LogRefusal(23, result);

        // The one of them that does not say which job it is about.
        return Reply(24, "ProcessJobRecipeVariableAcknowledge", ServiceReplyItems.Result(result.IsAccepted, result.Errors));
    }

    private bool SetMaterialOrder(SecsItem? body)
    {
        if (body is null || !ServiceReplyItems.TryReadUnsigned(body, byte.MaxValue, out var code))
        {
            Warn(29);
            return false;
        }

        var isSet = _manager.SetMaterialOrder((ProcessJobMaterialOrder)code);

        if (!isSet)
        {
            // S16F30 has no room for a reason, so this is the only place that has one.
            _logger.LogInformation("S16F29 refused: material order {Order} is not one this equipment has.", code);
        }

        return isSet;
    }

    private SecsMessage JobReply(byte function, string name, ProcessJobResult result)
    {
        LogRefusal((byte)(function - 1), result);

        return Reply(function, name, ProcessJobCodec.JobResultBody(result));
    }

    private static SecsMessage JobsReply(byte function, string name, ProcessJobsResult result)
        => Reply(function, name, ProcessJobCodec.JobsResultBody(result));

    private static SecsMessage Reply(byte function, string name, SecsItem body)
        => new(16, function, replyExpected: false) { Name = name, Item = body };

    private void LogRefusal(byte function, ProcessJobResult result)
    {
        if (!result.IsAccepted)
        {
            _logger.LogInformation("S16F{Function} refused: {Reason}", function, result.Reason);
        }
    }

    private void Warn(byte function)
        => _logger.LogWarning("S16F{Function} arrived with a body this end could not read; refusing it.", function);
}
