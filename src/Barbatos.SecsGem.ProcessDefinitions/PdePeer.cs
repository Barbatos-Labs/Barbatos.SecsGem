// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Internal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.ProcessDefinitions;

/// <summary>One end of recipe and parameter management: all of stream 19.</summary>
/// <remarks>
/// <para>
/// Both ends are the same type, because most of the messages go either way. What an end answers depends on what
/// it was given: an <see cref="IPdeLibrary"/> for an end that has elements, and an <see cref="IPdeExecutor"/>
/// for a machine. An end that has neither only asks.
/// </para>
/// <para>
/// <strong>An element never travels in this stream.</strong> It goes in a container, which is a data set of
/// stream 13, and what is here names the container and says what became of each element in it.
/// </para>
/// <para>
/// <strong>What was refused is in the reply and is not an exception.</strong> An exception means that the reply
/// could not be read, or is about something else, or did not come.
/// </para>
/// </remarks>
public sealed class PdePeer
{
    private const string Failed = "It failed.";

    private readonly HsmsConnection _connection;
    private readonly IPdeLibrary? _library;
    private readonly IPdeExecutor? _executor;
    private readonly ILogger _logger;

    /// <summary>Initialises one end over a connection.</summary>
    /// <param name="connection">The link.</param>
    /// <param name="library">The elements this end has, if it has any.</param>
    /// <param name="executor">What a host can have this end do with them, if it is a machine.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
    public PdePeer(
        HsmsConnection connection,
        IPdeLibrary? library = null,
        IPdeExecutor? executor = null,
        ILogger<PdePeer>? logger = null)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _library = library;
        _executor = executor;
        _logger = logger ?? NullLogger<PdePeer>.Instance;
    }

    /// <summary>Raised when the other end says what became of a container it read - S19F13.</summary>
    /// <remarks>
    /// The other end waits for its answer until every handler has returned. The answer says nothing, so an
    /// exception in a handler is logged and that is all.
    /// </remarks>
    public event EventHandler<PdeContainerReportedEventArgs>? Reported;

    /// <summary>Gets the primaries every end answers.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } =
    [
        (19, 13),   // Transfer Container Report
        (19, 19),   // RaP Multi-block Inquire
    ];

    /// <summary>Gets the primaries that an end with a library answers too.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> LibraryMessages { get; } =
    [
        (19, 1),    // Get PDE Directory
        (19, 5),    // Get PDE Header
        (19, 7),    // Get PDE
        (19, 9),    // Request To Send PDE
        (19, 11),   // Send PDE
    ];

    /// <summary>Gets the primaries that a machine with an executor answers too.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> ExecutorMessages { get; } =
    [
        (19, 3),    // Delete PDE
        (19, 15),   // Resolve PDE Request
        (19, 17),   // Verify PDE
    ];

    // ------------------------------------------------------------------ asking

    /// <summary>Asks for a directory - S19F1, answered by S19F2.</summary>
    /// <param name="query">Which elements, and what about them.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The directory, or why there is none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="query"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<PdeListing> ListAsync(PdeQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        using var reply = await AskAsync(1, "GetPDEDirectory", PdeCodec.Query(query), cancellationToken).ConfigureAwait(false);

        return PdeCodec.ReadListing(reply.Item) ?? throw Unreadable(2);
    }

    /// <summary>Asks for elements - S19F7, answered by S19F8.</summary>
    /// <param name="uids">Which - <c>UID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What the container is called that they are in. Stream 13 reads it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="uids"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="uids"/> is empty.</exception>
    /// <exception cref="SecsException">
    /// The reply could not be read, does not say what became of each element, or says that some are in a
    /// container and not which.
    /// </exception>
    public ValueTask<PdeContainer> GetAsync(IReadOnlyList<string> uids, CancellationToken cancellationToken = default)
        => AskForContainerAsync(7, "GetPDE", uids, cancellationToken);

    /// <summary>Asks for the headers of elements - S19F5, answered by S19F6.</summary>
    /// <param name="uids">Which elements - <c>UID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What the container is called that they are in. Stream 13 reads it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="uids"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="uids"/> is empty.</exception>
    /// <exception cref="SecsException">As for <see cref="GetAsync"/>.</exception>
    public ValueTask<PdeContainer> GetHeadersAsync(IReadOnlyList<string> uids, CancellationToken cancellationToken = default)
        => AskForContainerAsync(5, "GetPDEHeader", uids, cancellationToken);

    /// <summary>Asks whether a container may be sent - S19F9, answered by S19F10.</summary>
    /// <param name="containerId">What it is called - <c>TCID</c>.</param>
    /// <param name="size">How long it is, in bytes - <c>TRANSFERSIZE</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The answer. After a yes, <see cref="SendAsync"/>.</returns>
    /// <exception cref="ArgumentException"><paramref name="containerId"/> is <see langword="null"/> or empty.</exception>
    /// <exception cref="SecsException">The reply could not be read, or is about another container.</exception>
    public async ValueTask<PdePermission> RequestToSendAsync(string containerId, ulong size, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(containerId);

        using var reply = await AskAsync(
            9,
            "RequestToSendPDE",
            SecsItem.L(PdeCodec.Text(containerId, "TCID"), SecsItem.U8(size).Named("TRANSFERSIZE")),
            cancellationToken).ConfigureAwait(false);

        if (reply.Item is not { IsList: true, Count: 3 } body
            || PdeCodec.ReadText(body[0]) is not { } about
            || PdeCodec.ReadCode<PdePermissionStatus>(body[1]) is not { } status
            || PdeCodec.ReadText(body[2]) is not { } text)
        {
            throw Unreadable(10);
        }

        var permission = new PdePermission(status, text);

        // An end that refused need not say what: it may not have been able to read it.
        return AreSame(about, containerId) || (about.Length == 0 && !permission.IsGranted)
            ? permission
            : throw new SecsException($"S19F10 is about container '{about}', and the question was about '{containerId}'.");
    }

    /// <summary>Tells the other end to read a container - S19F11, answered by S19F12.</summary>
    /// <param name="containerId">What it is called - <c>TCID</c>. Stream 13 has to find it under that name by now.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>
    /// A task that completes once the other end has answered. The answer says nothing: <see cref="Reported"/>
    /// says what became of the elements.
    /// </returns>
    /// <exception cref="ArgumentException"><paramref name="containerId"/> is <see langword="null"/> or empty.</exception>
    public async ValueTask SendAsync(string containerId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(containerId);

        using var reply = await AskAsync(11, "SendPDE", PdeCodec.Text(containerId, "TCID"), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Says what became of the elements in a container this end has read - S19F13, answered by S19F14.</summary>
    /// <param name="report">What became of them.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the other end has answered. The answer says nothing.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="report"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// This end does it by itself for a container it was sent, with what <see cref="IPdeLibrary.TakeAsync"/>
    /// returns. For one it asked for, with <see cref="GetAsync"/>, the application does.
    /// </remarks>
    public async ValueTask ReportAsync(PdeContainerReport report, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);

        using var reply = await AskAsync(13, "TransferContainerReport", PdeCodec.Report(report), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Has a machine delete elements - S19F3, answered by S19F4. For a host.</summary>
    /// <param name="uids">Which - <c>UID</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What became of each.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="uids"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="uids"/> is empty.</exception>
    /// <exception cref="SecsException">The reply could not be read, or does not say what became of each element.</exception>
    public async ValueTask<IReadOnlyList<PdeOutcome<PdeDeleteStatus>>> DeleteAsync(IReadOnlyList<string> uids, CancellationToken cancellationToken = default)
    {
        RequireUids(uids);

        using var reply = await AskAsync(3, "DeletePDE", PdeCodec.Uids(uids), cancellationToken).ConfigureAwait(false);

        var outcomes = PdeCodec.ReadOutcomes<PdeDeleteStatus>(reply.Item) ?? throw Unreadable(4);

        RequireAll(uids, outcomes, 4);

        return outcomes;
    }

    /// <summary>Asks a machine what the references of an element stand for - S19F15, answered by S19F16. For a host.</summary>
    /// <param name="target">The element to begin with - <c>TARGETPDE</c>.</param>
    /// <param name="inputMap">What some of them stand for. <see langword="null"/> or empty leaves all of them to the machine.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What they stand for.</returns>
    /// <exception cref="ArgumentException"><paramref name="target"/> is <see langword="null"/> or empty.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<PdeResolution> ResolveAsync(
        string target,
        IReadOnlyList<PdeReference>? inputMap = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(target);

        using var reply = await AskAsync(
            15,
            "ResolvePDERequest",
            SecsItem.L(PdeCodec.Text(target, "TARGETPDE"), PdeCodec.Map(inputMap ?? [])),
            cancellationToken).ConfigureAwait(false);

        return reply.Item is { IsList: true, Count: 2 } body
            && PdeCodec.ReadMap(body[0]) is { } map
            && PdeCodec.ReadOutcomes<PdeResolveStatus>(body[1]) is { } outcomes
                ? new PdeResolution { Map = map, Outcomes = outcomes }
                : throw Unreadable(16);
    }

    /// <summary>Has a machine verify an element - S19F17, answered by S19F18. For a host.</summary>
    /// <param name="request">Which, and how.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What it found.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The target of <paramref name="request"/> is <see langword="null"/> or empty.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<PdeVerificationResult> VerifyAsync(PdeVerifyRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrEmpty(request.Target, nameof(request));

        using var reply = await AskAsync(
            17,
            "VerifyPDE",
            SecsItem.L(
                PdeCodec.Text(request.Target, "TARGETPDE"),
                PdeCodec.Map(request.InputMap),
                PdeCodec.Code(request.Verification, "VERIFYTYPE"),
                PdeCodec.Code(request.Depth, "VERIFYDEPTH")),
            cancellationToken).ConfigureAwait(false);

        return reply.Item is { IsList: true, Count: 2 } body
            && body[0] is { Format: SecsFormat.Boolean, Count: 1 } success
            && PdeCodec.ReadOutcomes<PdeVerifyStatus>(body[1]) is { } outcomes
                ? new PdeVerificationResult { IsSuccessful = success.FirstValueOrDefault<bool>(), Outcomes = outcomes }
                : throw Unreadable(18);
    }

    /// <summary>Asks whether a long message may be sent - S19F19, answered by S19F20.</summary>
    /// <param name="length">How long the message is, in bytes - <c>DATALENGTH</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    /// <remarks>Not needed on HSMS, which has no blocks. It is here for an end that insists on being asked.</remarks>
    public async ValueTask<PdeGrant> InquireAsync(uint length, CancellationToken cancellationToken = default)
    {
        using var reply = await AskAsync(19, "RaPMultiBlockInquire", SecsItem.U4(length).Named("DATALENGTH"), cancellationToken).ConfigureAwait(false);

        return PdeCodec.ReadByte(reply.Item) is { } code ? (PdeGrant)Math.Min(code, (byte)PdeGrant.Other) : throw Unreadable(20);
    }

    // ------------------------------------------------------------------ answering

    /// <summary>Answers one of the primaries this end was given something to answer with.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="cancellationToken">
    /// Cancels the work. It has to be the one the connection gave the handler: a container that was sent is read
    /// after this returns, for as long as the link is there.
    /// </param>
    /// <returns>A task that completes once the reply is on the wire.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transaction"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">This end was made without what would answer it.</exception>
    /// <remarks>
    /// A message that cannot be read is answered as a failure of each element it names, and nothing of it
    /// reaches what this end was given.
    /// </remarks>
    public async ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        var function = transaction.F;
        var body = transaction.Message.Item;

        if (transaction.S != 19 || function > 19)
        {
            _logger.LogWarning("S{Stream}F{Function} reached the handler of stream 19, which does not answer it.", transaction.S, function);

            return;
        }

        var library = LibraryMessages.Contains((transaction.S, function))
            ? _library ?? throw new InvalidOperationException("This end was made without a library, and has none to answer with.")
            : null;
        var executor = ExecutorMessages.Contains((transaction.S, function))
            ? _executor ?? throw new InvalidOperationException("This end was made without an executor, and has none to answer with.")
            : null;

        string? sent = null;

        var item = function switch
        {
            1 => await AnswerListAsync(library!, body, cancellationToken).ConfigureAwait(false),
            3 => await AnswerDeleteAsync(executor!, body, cancellationToken).ConfigureAwait(false),
            5 => await AnswerGetAsync(library!.GetHeadersAsync, function, body, cancellationToken).ConfigureAwait(false),
            7 => await AnswerGetAsync(library!.GetAsync, function, body, cancellationToken).ConfigureAwait(false),
            9 => await AnswerRequestToSendAsync(library!, body, cancellationToken).ConfigureAwait(false),
            11 => Take(body, out sent),
            13 => TakeReport(body),
            15 => await AnswerResolveAsync(executor!, body, cancellationToken).ConfigureAwait(false),
            17 => await AnswerVerifyAsync(executor!, body, cancellationToken).ConfigureAwait(false),
            _ => AnswerInquire(body),
        };

        using var reply = new SecsMessage(19, (byte)(function + 1), replyExpected: false) { Item = item };

        if (transaction.ReplyExpected)
        {
            await transaction.ReplyAsync(reply, cancellationToken).ConfigureAwait(false);
        }

        if (sent is not null)
        {
            // Not awaited: the connection gives its handlers one message at a time, and nothing else the other
            // end asks would be answered until the last of the container had come.
            _ = TakeContainerAsync(library!, sent, cancellationToken);
        }
    }

    private async ValueTask<SecsItem> AnswerListAsync(IPdeLibrary library, SecsItem? body, CancellationToken token)
    {
        var (query, wrong) = PdeCodec.ReadQuery(body);

        if (query is null)
        {
            _logger.LogWarning("S19F1 was refused: it could not be read.");

            return PdeCodec.Listing(PdeListing.Refused(wrong, "It could not be read."));
        }

        return PdeCodec.Listing(await TryAsync(
            1,
            () => library.ListAsync(query, token),
            static () => PdeListing.Refused(PdeListStatus.OtherError, Failed),
            token).ConfigureAwait(false));
    }

    private async ValueTask<SecsItem> AnswerDeleteAsync(IPdeExecutor executor, SecsItem? body, CancellationToken token)
    {
        if (!TryReadUids(body, 3, PdeDeleteStatus.OtherError, out var uids, out var refused))
        {
            return PdeCodec.Outcomes(refused, "DELRSPSTAT");
        }

        var outcomes = await TryAsync(
            3,
            () => executor.DeleteAsync(uids, token),
            () => uids.ConvertAll(static uid => new PdeOutcome<PdeDeleteStatus>(uid, PdeDeleteStatus.OtherError, Failed)),
            token).ConfigureAwait(false);

        return PdeCodec.Outcomes(InOrder(uids, outcomes, PdeDeleteStatus.OtherError), "DELRSPSTAT");
    }

    private async ValueTask<SecsItem> AnswerGetAsync(
        Func<IReadOnlyList<string>, CancellationToken, ValueTask<PdeContainer>> get,
        int function,
        SecsItem? body,
        CancellationToken token)
    {
        if (!TryReadUids(body, function, PdeGetStatus.OtherError, out var uids, out var refused))
        {
            return PdeCodec.Container(new PdeContainer { Outcomes = refused });
        }

        return PdeCodec.Container(await TryAsync(
            function,
            async () =>
            {
                var container = await get(uids, token).ConfigureAwait(false);
                var outcomes = InOrder(uids, container.Outcomes, PdeGetStatus.OtherError);

                // With none in it there is no container, and with some there has to be a name to read it by.
                var isThere = outcomes.Any(static one => one.IsSuccessful);

                return isThere && string.IsNullOrEmpty(container.ContainerId)
                    ? throw new InvalidOperationException("The library said that elements are in a container, and not what it is called.")
                    : new PdeContainer { ContainerId = isThere ? container.ContainerId : null, Outcomes = outcomes };
            },
            () => new PdeContainer { Outcomes = uids.ConvertAll(static uid => new PdeOutcome<PdeGetStatus>(uid, PdeGetStatus.OtherError, Failed)) },
            token).ConfigureAwait(false));
    }

    private async ValueTask<SecsItem> AnswerRequestToSendAsync(IPdeLibrary library, SecsItem? body, CancellationToken token)
    {
        var isPair = body is { IsList: true, Count: 2 };
        var containerId = isPair ? PdeCodec.ReadName(body![0]) : null;
        PdePermission permission;

        if (containerId is null || ItemComparison.ReadUnsigned(body![1]) is not { } size)
        {
            _logger.LogWarning("S19F9 was refused: it could not be read.");
            permission = new PdePermission(PdePermissionStatus.OtherDenial, "It could not be read.");
        }
        else
        {
            permission = await TryAsync(
                9,
                () => library.AllowAsync(containerId, size, token),
                static () => new PdePermission(PdePermissionStatus.OtherDenial, Failed),
                token).ConfigureAwait(false);
        }

        return SecsItem.L(
            PdeCodec.Text(containerId ?? string.Empty, "TCID"),
            PdeCodec.Code(permission.Status, "RTSRSPSTAT"),
            PdeCodec.StatusText(permission.Text));
    }

    private SecsItem? Take(SecsItem? body, out string? containerId)
    {
        containerId = PdeCodec.ReadName(body);

        if (containerId is null)
        {
            // S19F12 has no body, so there is nowhere to say so.
            _logger.LogWarning("S19F11 was dropped: it names no container.");
        }

        return null;
    }

    private async Task TakeContainerAsync(IPdeLibrary library, string containerId, CancellationToken token)
    {
        try
        {
            // The connection reads its next message only when this handler has returned, and the library may not
            // be one that gives the thread back.
            await Task.Yield();

            var report = await TryAsync(
                11,
                () => library.TakeAsync(containerId, token),
                static () => new PdeContainerReport { Elements = [new PdeReceived(string.Empty, PdeSendStatus.OtherError, Text: Failed)] },
                token).ConfigureAwait(false);

            await ReportAsync(new PdeContainerReport { ContainerId = containerId, Result = report.Result, Elements = report.Elements }, token).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            // Nobody waits for this task. Without the link there is nobody to tell either.
            _logger.LogWarning(exception, "What became of container {ContainerId} could not be reported.", containerId);
        }
    }

    private SecsItem? TakeReport(SecsItem? body)
    {
        if (PdeCodec.ReadReport(body) is not { } report)
        {
            _logger.LogWarning("S19F13 was dropped: it could not be read.");

            return null;
        }

        try
        {
            Reported?.Invoke(this, new PdeContainerReportedEventArgs(report));
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "A handler of S19F13 failed.");
        }

        return null;
    }

    private async ValueTask<SecsItem> AnswerResolveAsync(IPdeExecutor executor, SecsItem? body, CancellationToken token)
    {
        var isWhole = body is { IsList: true, Count: 2 };
        var target = isWhole ? PdeCodec.ReadName(body![0]) : null;
        var map = isWhole ? PdeCodec.ReadMap(body![1]) : null;

        PdeResolution resolution;

        if (target is null || map is null)
        {
            _logger.LogWarning("S19F15 was refused: it could not be read.");
            resolution = Refuse(target is null ? PdeResolveStatus.OtherError : PdeResolveStatus.InvalidInputMap, "It could not be read.");
        }
        else
        {
            resolution = await TryAsync(
                15,
                () => executor.ResolveAsync(target, map, token),
                () => Refuse(PdeResolveStatus.OtherError, Failed),
                token).ConfigureAwait(false);
        }

        return SecsItem.L(PdeCodec.Map(resolution.Map), PdeCodec.Outcomes(resolution.Outcomes, "RESPDESTAT"));

        PdeResolution Refuse(PdeResolveStatus status, string text)
            => new() { Outcomes = [new PdeOutcome<PdeResolveStatus>(target ?? string.Empty, status, text)] };
    }

    private async ValueTask<SecsItem> AnswerVerifyAsync(IPdeExecutor executor, SecsItem? body, CancellationToken token)
    {
        var isWhole = body is { IsList: true, Count: 4 };
        var target = isWhole ? PdeCodec.ReadName(body![0]) : null;
        var map = isWhole ? PdeCodec.ReadMap(body![1]) : null;

        PdeVerificationResult result;

        if (target is null
            || map is null
            || PdeCodec.ReadCommand<PdeVerification>(body![2]) is not { } verification
            || PdeCodec.ReadCommand<PdeVerificationDepth>(body[3]) is not { } depth)
        {
            _logger.LogWarning("S19F17 was refused: it could not be read.");
            result = Refuse(target is not null && map is null ? PdeVerifyStatus.InvalidInputMap : PdeVerifyStatus.OtherError, "It could not be read.");
        }
        else
        {
            var request = new PdeVerifyRequest { Target = target, InputMap = map, Verification = verification, Depth = depth };

            result = await TryAsync(
                17,
                () => executor.VerifyAsync(request, token),
                () => Refuse(PdeVerifyStatus.OtherError, Failed),
                token).ConfigureAwait(false);
        }

        return SecsItem.L(
            SecsItem.Boolean(result.IsSuccessful).Named("VERIFYSUCCESS"),
            PdeCodec.Outcomes(result.Outcomes, "VERIFYRSPSTAT"));

        PdeVerificationResult Refuse(PdeVerifyStatus status, string text)
            => new() { IsSuccessful = false, Outcomes = [new PdeOutcome<PdeVerifyStatus>(target ?? string.Empty, status, text)] };
    }

    private SecsItem AnswerInquire(SecsItem? body)
    {
        var length = body is null ? null : ItemComparison.ReadUnsigned(body);

        var grant = length switch
        {
            null => PdeGrant.Busy,
            { } bytes when bytes > (ulong)_connection.MaxMessageLength => PdeGrant.NoSpace,
            _ => PdeGrant.Granted,
        };

        if (length is null)
        {
            _logger.LogWarning("S19F19 was not granted: DATALENGTH could not be read.");
        }

        return SecsItem.B((byte)grant).Named("GRANT");
    }

    /// <summary>Asks this end's application, and answers that it failed when it does.</summary>
    private async ValueTask<T> TryAsync<T>(int function, Func<ValueTask<T>> ask, Func<T> failed, CancellationToken token)
    {
        try
        {
            return await ask().ConfigureAwait(false);
        }
        catch (Exception exception) when (!token.IsCancellationRequested)
        {
            _logger.LogError(exception, "What S19F{Function} asks for failed; saying so.", function);

            return failed();
        }
    }

    /// <summary>Reads a list of identifiers, or makes the refusal of every entry of it.</summary>
    /// <remarks>
    /// Nothing is done for a list with an entry that cannot be read. The entries that can be read keep their
    /// place and their name in the refusal. A list of none is not allowed, and is answered by a list of none.
    /// </remarks>
    private bool TryReadUids<TStatus>(
        SecsItem? body,
        int function,
        TStatus refusal,
        out List<string> uids,
        out List<PdeOutcome<TStatus>> refused)
        where TStatus : struct, Enum
    {
        uids = [];
        refused = [];

        if (body is { IsList: true })
        {
            var names = body.Items.ToArray().Select(PdeCodec.ReadName).ToList();

            if (names.Count > 0 && !names.Contains(null))
            {
                uids = names!;

                return true;
            }

            refused = names.ConvertAll(uid => new PdeOutcome<TStatus>(uid ?? string.Empty, refusal, "A UID could not be read, and nothing was done."));
        }
        else
        {
            refused = [new PdeOutcome<TStatus>(string.Empty, refusal, "It could not be read.")];
        }

        _logger.LogWarning("S19F{Function} was refused: it is not a list of identifiers.", function);

        return false;
    }

    /// <summary>Puts what an application said in the order it was asked in, with an error where it said nothing.</summary>
    private static List<PdeOutcome<TStatus>> InOrder<TStatus>(List<string> uids, IReadOnlyList<PdeOutcome<TStatus>> outcomes, TStatus missing)
        where TStatus : struct, Enum
        => uids.ConvertAll(uid => outcomes.FirstOrDefault(one => AreSame(one.Uid, uid)) is { } found
            ? found with { Uid = uid }
            : new PdeOutcome<TStatus>(uid, missing, "Nothing was said about it."));

    // ------------------------------------------------------------------ asking, the parts

    private async ValueTask<PdeContainer> AskForContainerAsync(byte function, string name, IReadOnlyList<string> uids, CancellationToken cancellationToken)
    {
        RequireUids(uids);

        using var reply = await AskAsync(function, name, PdeCodec.Uids(uids), cancellationToken).ConfigureAwait(false);

        var container = PdeCodec.ReadContainer(reply.Item) ?? throw Unreadable(function + 1);

        RequireAll(uids, container.Outcomes, function + 1);

        return container.ContainerId is null && container.Outcomes.Any(static one => one.IsSuccessful)
            ? throw new SecsException($"S19F{function + 1} says that elements are in a container, and not what it is called.")
            : container;
    }

    private async ValueTask<SecsMessage> AskAsync(byte function, string name, SecsItem body, CancellationToken cancellationToken)
    {
        using var primary = new SecsMessage(19, function, replyExpected: true) { Name = name, Item = body };

        return await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);
    }

    private static void RequireUids(IReadOnlyList<string> uids)
    {
        ArgumentNullException.ThrowIfNull(uids);

        if (uids.Count == 0 || uids.Any(string.IsNullOrEmpty))
        {
            throw new ArgumentException("There has to be an element to ask about, and each needs its identifier.", nameof(uids));
        }
    }

    /// <summary>Holds what came back against what was asked about: an element nobody mentions was not done.</summary>
    private static void RequireAll<TStatus>(IReadOnlyList<string> uids, IReadOnlyList<PdeOutcome<TStatus>> outcomes, int function)
        where TStatus : struct, Enum
    {
        if (uids.FirstOrDefault(uid => !outcomes.Any(one => AreSame(one.Uid, uid))) is { } missing)
        {
            throw new SecsException($"S19F{function} does not say what became of '{missing}'.");
        }
    }

    /// <summary>Whether two identifiers are one. They are GUIDs, whose letters may be written either way.</summary>
    private static bool AreSame(string one, string other)
        => one.AsSpan().TrimEnd(' ').Equals(other.AsSpan().TrimEnd(' '), StringComparison.OrdinalIgnoreCase);

    private static SecsException Unreadable(int function) => new($"S19F{function} could not be read.");
}
