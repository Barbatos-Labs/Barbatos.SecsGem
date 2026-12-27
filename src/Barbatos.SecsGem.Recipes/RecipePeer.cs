// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Internal;
using Barbatos.SecsGem.Objects;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.Recipes;

/// <summary>One end of recipe management: S15F1 to F36, S15F49 to F54, and S6F25.</summary>
/// <remarks>
/// <para>
/// Both ends are the same type, because most of the messages go either way. What an end answers depends on what
/// it was given: an <see cref="IRecipeNamespaceService"/> for an end that has recipe namespaces, and an
/// <see cref="IRecipeExecutor"/> for a machine that uses recipes. An end that has neither only asks.
/// </para>
/// <para>
/// <strong>What was refused is in the reply and is not an exception.</strong> An exception means that the reply
/// could not be read, or is about something else, or did not come.
/// </para>
/// <para>
/// S15F37 to F48, which keep one namespace in several places, are not here. The messages are known and what
/// they are for is not: no public source says what an approval or a rebuild does.
/// </para>
/// </remarks>
public sealed partial class RecipePeer
{
    private readonly HsmsConnection _connection;
    private readonly IRecipeNamespaceService? _namespaces;
    private readonly IRecipeExecutor? _executor;
    private readonly ILargeRecipeService? _large;
    private readonly ILogger _logger;

    /// <summary>Initialises one end over a connection.</summary>
    /// <param name="connection">The link.</param>
    /// <param name="namespaces">The recipe namespaces this end has, if it has any.</param>
    /// <param name="executor">What uses recipes at this end, if anything does.</param>
    /// <param name="large">What moves recipes too large for one message. Without it S15F49 and F51 are answered <see cref="LargeRecipeAcknowledgement.Unspecified"/>.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
    public RecipePeer(
        HsmsConnection connection,
        IRecipeNamespaceService? namespaces = null,
        IRecipeExecutor? executor = null,
        ILargeRecipeService? large = null,
        ILogger<RecipePeer>? logger = null)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _namespaces = namespaces;
        _executor = executor;
        _large = large;
        _logger = logger ?? NullLogger<RecipePeer>.Instance;
    }

    /// <summary>Raised when the other end says that something has happened to a recipe - S6F25.</summary>
    /// <remarks>
    /// The other end waits for its answer until every handler has returned, and is told that it failed when one
    /// throws.
    /// </remarks>
    public event EventHandler<RecipeNotifiedEventArgs>? Notified;

    /// <summary>Raised when a machine says what it found in a recipe it fetched - S15F53.</summary>
    /// <remarks>The machine waits for its answer until every handler has returned.</remarks>
    public event EventHandler<RecipeVerifiedEventArgs>? Verified;

    /// <summary>Gets the primaries every end answers.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } =
    [
        (6, 25),    // Notification Report Send
        (15, 1),    // Recipe Management Multi-block Inquire
        (15, 53),   // Recipe Verification Send
    ];

    /// <summary>Gets the primaries that an end with recipe namespaces answers too.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> NamespaceMessages { get; } =
    [
        (15, 3),    // Recipe Namespace Action Request
        (15, 5),    // Recipe Namespace Rename Request
        (15, 7),    // Recipe Space Request
        (15, 9),    // Recipe Status Request
        (15, 11),   // Recipe Version Request
        (15, 13),   // Recipe Create Request
        (15, 15),   // Recipe Store Request
        (15, 17),   // Recipe Retrieve Request
        (15, 19),   // Recipe Rename Request
        (15, 21),   // Recipe Action Request
        (15, 23),   // Recipe Descriptor Request
        (15, 25),   // Recipe Parameter Update Request
    ];

    /// <summary>Gets the primaries that a machine with a recipe executor answers too.</summary>
    public static IReadOnlyList<(byte Stream, byte Function)> ExecutorMessages { get; } =
    [
        (15, 27),   // Recipe Download Request
        (15, 29),   // Recipe Verify Request
        (15, 31),   // Recipe Upload Request
        (15, 33),   // Recipe Select Request
        (15, 35),   // Recipe Delete Request
        (15, 49),   // Large Recipe Download Request
        (15, 51),   // Large Recipe Upload Request
    ];

    // ------------------------------------------------------------------ either way

    /// <summary>Asks whether a long message may be sent - S15F1, answered by S15F2.</summary>
    /// <param name="recipe">Which recipe it is about - <c>RCPSPEC</c>.</param>
    /// <param name="length">How long the message is, in bytes - <c>RMDATASIZE</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="recipe"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    /// <remarks>
    /// Not needed on HSMS, which has no blocks. It is here for an end that insists on being asked. The
    /// <c>DATAID</c> is nought here and in every message of this library, so the one belongs to the other.
    /// </remarks>
    public async ValueTask<RecipeGrant> InquireAsync(string recipe, ulong length, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipe);

        using var reply = await AskAsync(
            1,
            "RecipeManagementMultiBlockInquire",
            SecsItem.L(RecipeCodec.DataId(), RecipeCodec.Text(recipe, "RCPSPEC"), RecipeCodec.Size(length, "RMDATASIZE")),
            cancellationToken).ConfigureAwait(false);

        return (RecipeGrant)ReadCode(reply.Item, 2);
    }

    /// <summary>Says that something has happened to a recipe - S6F25, answered by S6F26.</summary>
    /// <param name="notification">What.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Whether the other end took it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="notification"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<bool> NotifyAsync(RecipeNotification notification, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notification);

        using var reply = await AskAsync(
            6,
            25,
            "NotificationReportSend",
            SecsItem.L(
                RecipeCodec.DataId(),
                RecipeCodec.Number(notification.OperationId, "OPID"),
                RecipeCodec.Number(notification.LinkId, "LINKID"),
                RecipeCodec.Text(notification.Specification, "RCPSPEC"),
                RecipeCodec.Number((uint)notification.Change, "RMCHGSTAT"),
                RecipeCodec.Attributes(notification.Attributes),
                RecipeCodec.Reply(notification.Reply)),
            cancellationToken).ConfigureAwait(false);

        return ReadCode(reply.Item, 26, stream: 6) == 0;
    }

    // ------------------------------------------------------------------ answering

    /// <summary>Answers one of the primaries this end was given something to answer with.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the reply is on the wire.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transaction"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">This end was made without what would answer it.</exception>
    /// <remarks>
    /// A message that cannot be read is answered as a failure that names the field, and nothing of it reaches
    /// what this end was given.
    /// </remarks>
    public async ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        var (stream, function) = (transaction.S, transaction.F);
        var body = transaction.Message.Item;

        SecsItem? item;

        if (HandledMessages.Contains((stream, function)))
        {
            item = function switch
            {
                1 => AnswerInquire(body),
                25 => AnswerNotification(body),
                _ => TakeVerification(body),
            };
        }
        else if (NamespaceMessages.Contains((stream, function)))
        {
            item = await AnswerNamespaceAsync(
                _namespaces ?? throw new InvalidOperationException("This end was made without recipe namespaces, and has none to answer with."),
                function,
                body,
                cancellationToken).ConfigureAwait(false);
        }
        else if (ExecutorMessages.Contains((stream, function)))
        {
            item = await AnswerExecutorAsync(
                _executor ?? throw new InvalidOperationException("This end was made without a recipe executor, and has none to answer with."),
                function,
                body,
                cancellationToken).ConfigureAwait(false);
        }
        else
        {
            _logger.LogWarning("S{Stream}F{Function} reached the recipe handler, which does not answer it.", stream, function);

            return;
        }

        using var reply = new SecsMessage(stream, (byte)(function + 1), replyExpected: false) { Item = item };

        if (transaction.ReplyExpected)
        {
            await transaction.ReplyAsync(reply, cancellationToken).ConfigureAwait(false);
        }
    }

    private SecsItem AnswerInquire(SecsItem? body)
    {
        var fields = new RecipeFields(body, 3);
        fields.Text(1, "RCPSPEC");

        var length = fields.Size(2, "RMDATASIZE");
        var grant = RecipeGrant.Granted;

        if (fields.Unread is { } unread)
        {
            _logger.LogWarning("S15F1 was not granted: {Field} could not be read.", unread);
            grant = RecipeGrant.NotNow;
        }
        else if (length > (ulong)_connection.MaxMessageLength)
        {
            grant = RecipeGrant.NoSpace;
        }

        return SecsItem.B((byte)grant).Named("RMGRNT");
    }

    private SecsItem AnswerNotification(SecsItem? body)
    {
        var fields = new RecipeFields(body, 7);

        var notification = new RecipeNotification
        {
            OperationId = fields.Identifier(1, "OPID"),
            LinkId = fields.Identifier(2, "LINKID"),
            Specification = fields.Text(3, "RCPSPEC"),
            Change = (RecipeChange)fields.Identifier(4, "RMCHGSTAT"),
            Attributes = fields.Attributes(5),
            Reply = fields.Reply(6),
        };

        return SecsItem.B(Raise(fields, "S6F25", () => Notified?.Invoke(this, new RecipeNotifiedEventArgs(notification))) ? (byte)0 : (byte)1).Named("ACKC6");
    }

    private SecsItem? TakeVerification(SecsItem? body)
    {
        var fields = new RecipeFields(body, 3);
        var (specification, id, reply) = (fields.Text(0, "RCPSPEC"), fields.Text(1, "RCPID"), fields.Reply(2));

        Raise(fields, "S15F53", () => Verified?.Invoke(this, new RecipeVerifiedEventArgs(specification, id, reply)));

        // S15F54 has no body, so there is nowhere to say that it could not be read.
        return null;
    }

    /// <summary>Raises an event about a message that was read, and says whether that went well.</summary>
    private bool Raise(RecipeFields fields, string message, Action raise)
    {
        if (fields.Unread is { } unread)
        {
            _logger.LogWarning("{Message} was dropped: {Field} could not be read.", message, unread);

            return false;
        }

        try
        {
            raise();

            return true;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "A handler of {Message} failed.", message);

            return false;
        }
    }

    /// <summary>Asks this end's application, unless the question could not be read, and writes what it says.</summary>
    /// <param name="fields">The question.</param>
    /// <param name="ask">Asks.</param>
    /// <param name="refused">Makes the answer of a question that was not asked, or that failed.</param>
    /// <param name="write">Writes the answer.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    private async ValueTask<SecsItem> AnswerAsync<T>(
        RecipeFields fields,
        Func<ValueTask<T>> ask,
        Func<RecipeReply, T> refused,
        Func<T, SecsItem> write,
        CancellationToken cancellationToken)
    {
        if (fields.Unread is { } unread)
        {
            _logger.LogWarning("A recipe service was refused: {Field} could not be read.", unread);

            return write(refused(RecipeReply.Refused(new ServiceError(ServiceErrorCodes.ParametersImproperlySpecified, $"{unread} could not be read."))));
        }

        T answer;

        try
        {
            answer = await ask().ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(exception, "A recipe service failed; answering that it failed.");

            answer = refused(RecipeReply.Refused(new ServiceError(ServiceErrorCodes.FailedDueToErrors, "It failed.")));
        }

        return write(answer);
    }

    // ------------------------------------------------------------------ asking

    private ValueTask<SecsMessage> AskAsync(byte function, string name, SecsItem body, CancellationToken cancellationToken)
        => AskAsync(15, function, name, body, cancellationToken);

    private async ValueTask<SecsMessage> AskAsync(byte stream, byte function, string name, SecsItem? body, CancellationToken cancellationToken)
    {
        using var primary = new SecsMessage(stream, function, replyExpected: true) { Name = name, Item = body };

        return await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Asks a question whose whole answer is how it went.</summary>
    private async ValueTask<RecipeReply> AskForReplyAsync(byte function, string name, SecsItem body, CancellationToken cancellationToken)
    {
        using var reply = await AskAsync(function, name, body, cancellationToken).ConfigureAwait(false);

        return reply.Item is { } item && RecipeCodec.ReadReply(item) is { } read ? read : throw Unreadable(function + 1, "RMACK");
    }

    private static byte ReadCode(SecsItem? item, int function, int stream = 15)
        => item is not null && RecipeCodec.ReadCode(item) is { } code ? code : throw Unreadable(function, "The code", stream);

    private static void RequireRead(RecipeFields fields, int function)
    {
        if (fields.Unread is { } unread)
        {
            throw Unreadable(function, unread);
        }
    }

    /// <summary>Reads the number that later messages have, which a refused request need not have.</summary>
    private static uint ReadLink(SecsItem body, int index, RecipeReply reply, RecipeFields fields)
        => !reply.IsSuccessful && body[index] is { IsList: false, Count: 0 } ? 0 : fields.Identifier(index, "LINKID");

    /// <summary>Holds a name that came back against the one that was asked about.</summary>
    /// <remarks>An end that refused need not repeat it.</remarks>
    private static void RequireSame(string asked, string answered, RecipeReply reply, int function)
    {
        if (answered.TrimEnd() != asked.TrimEnd() && (reply.IsSuccessful || answered.Length > 0))
        {
            throw new SecsException($"S15F{function} is about '{answered}', and the question was about '{asked}'.");
        }
    }

    private static SecsException Unreadable(int function, string field, int stream = 15)
        => new($"S{stream}F{function} could not be read: {field} is not what it should be.");
}
