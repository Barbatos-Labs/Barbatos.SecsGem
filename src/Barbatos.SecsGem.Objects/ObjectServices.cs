// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Hsms;
using Barbatos.SecsGem.Internal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Barbatos.SecsGem.Objects;

/// <summary>Object services (E39): what objects the other end has, what they are, and what can be done with them.</summary>
/// <remarks>
/// <para>
/// One class and not an equipment and a host, because every message of stream 14 travels both ways: a host
/// reads a carrier from a machine, and a machine may read an object from a host. An end that only asks is
/// one without a provider.
/// </para>
/// <para>
/// <strong>What this package does not define is the objects.</strong> A carrier is E87's, a substrate E90's
/// and a control job E94's; they come in through <see cref="IObjectProvider"/>.
/// </para>
/// <para>
/// Every reply says how it ended, in an <see cref="ObjectStatus"/>. Read it: a get that could not find one
/// of three objects still brings the other two.
/// </para>
/// </remarks>
public sealed class ObjectServices
{
    private readonly HsmsConnection _connection;
    private readonly IObjectProvider? _provider;
    private readonly ObjectResponder? _responder;
    private readonly ILogger _logger;

    /// <summary>Initialises object services over a connection.</summary>
    /// <param name="connection">The link. This object does not run it; it only uses it.</param>
    /// <param name="provider">The objects this end has. <see langword="null"/> for an end that only asks.</param>
    /// <param name="logger">Diagnostics. <see langword="null"/> discards them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <see langword="null"/>.</exception>
    public ObjectServices(
        HsmsConnection connection,
        IObjectProvider? provider = null,
        ILogger<ObjectServices>? logger = null)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _provider = provider;
        _logger = logger ?? NullLogger<ObjectServices>.Instance;
        _responder = provider is null ? null : new ObjectResponder(provider, _logger);
    }

    /// <summary>The other end finished a service it had begun - S14F21.</summary>
    /// <remarks>
    /// Raised while the other end waits for its answer, and never for a message that could not be read.
    /// With nobody listening the answer is <see cref="ObjectDataAcknowledgement.UnknownDataId"/>.
    /// </remarks>
    public event EventHandler<ObjectServiceCompletedEventArgs>? ServiceCompleted;

    /// <summary>The requests this class answers out of a provider.</summary>
    /// <remarks>
    /// Declare them only on an end that has one: an end with no objects is right to answer S9F5. S1F19 is the
    /// one request about objects outside stream 14.
    /// </remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledMessages { get; } =
    [
        (1, 19),    // Get Attribute
        (14, 1),    // GetAttr
        (14, 3),    // SetAttr
        (14, 5),    // GetType
        (14, 7),    // GetAttrName
        (14, 9),    // Create Object
        (14, 11),   // Delete Object
        (14, 13),   // Object Attach
        (14, 15),   // Attached Object Action
        (14, 17),   // Supervised Object Action
        (14, 19),   // Generic Service
        (14, 23),   // Multi-block Generic Service Data Inquire
        (14, 25),   // Get Service Name
        (14, 27),   // Get Service Parameter Name
    ];

    /// <summary>The message that comes back to the end that asked, after a service it asked for has ended.</summary>
    /// <remarks>For every end that uses <see cref="RequestServiceAsync"/>, with a provider or without.</remarks>
    public static IReadOnlyList<(byte Stream, byte Function)> HandledCompletions { get; } =
    [
        (14, 21),   // Generic Service Completion Information
    ];

    /// <summary>Gets a value indicating whether this end can answer as well as ask.</summary>
    public bool CanAnswer => _provider is not null;

    /// <summary>Gets the objects this end answers out of, or <see langword="null"/> for an end that only asks.</summary>
    /// <remarks>
    /// Where several packages brought objects this is the <see cref="CompositeObjectProvider"/> of them all.
    /// Asking a container for an <see cref="IObjectProvider"/> gives only the last one registered.
    /// </remarks>
    public IObjectProvider? Provider => _provider;

    /// <summary>Gets or sets what answers S14F23, given the <c>DATAID</c> and the length. Grants everything by default.</summary>
    /// <remarks>
    /// The inquiry is for SECS-I, where a long message goes in blocks. HSMS has none, so there is nothing to
    /// save space for.
    /// </remarks>
    public Func<uint, uint, ObjectServiceGrant> AnswerMultiBlockInquiry { get; set; }
        = static (_, _) => ObjectServiceGrant.Granted;

    // -------------------------------------------------------------- answering

    /// <summary>Answers one of <see cref="HandledMessages"/> or <see cref="HandledCompletions"/>.</summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once the reply is on the wire.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="transaction"/> is <see langword="null"/>.</exception>
    public async ValueTask HandleAsync(SecsTransaction transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        var (stream, function, body) = (transaction.S, transaction.F, transaction.Message.Item);

        var answer = (stream, function) switch
        {
            (14, 21) => SecsItem.B((byte)Completed(body)).Named("DATAACK"),
            (14, 23) => SecsItem.B((byte)Inquired(body)).Named("GRANT"),
            _ when _responder is not null =>
                await _responder.AnswerAsync(stream, function, body, cancellationToken).ConfigureAwait(false),
            _ => null,
        };

        if (answer is null)
        {
            _logger.LogWarning("S{S}F{F} reached object services with nothing to answer it.", stream, function);
            return;
        }

        using var reply = new SecsMessage(stream, (byte)(function + 1), replyExpected: false)
        {
            Name = NameOf(stream, function + 1),
            Item = answer,
        };

        if (transaction.ReplyExpected)
        {
            await transaction.ReplyAsync(reply, cancellationToken).ConfigureAwait(false);
        }
    }

    private ObjectDataAcknowledgement Completed(SecsItem? body)
    {
        // OPID and LINKID say what has ended. Without both of them there is nothing to raise.
        if (body is not { IsList: true, Count: 5 }
            || !ServiceReplyItems.TryReadUnsigned(body.Items[0], uint.MaxValue, out var dataId)
            || !ServiceReplyItems.TryReadUnsigned(body.Items[1], ulong.MaxValue, out var operationId)
            || !ServiceReplyItems.TryReadUnsigned(body.Items[2], uint.MaxValue, out var linkId)
            || !ObjectCodec.TryReadParameters(body.Items[3], out var parameters)
            || ReadServiceStatus(body.Items[4]) is not { } status)
        {
            _logger.LogWarning("S14F21 arrived with a body this end could not read. Nothing was raised.");
            return ObjectDataAcknowledgement.InvalidParameter;
        }

        if (ServiceCompleted is not { } raise)
        {
            _logger.LogWarning("Operation {Operation} ended, and nobody here listens for it.", operationId);
            return ObjectDataAcknowledgement.UnknownDataId;
        }

        var args = new ObjectServiceCompletedEventArgs(new ObjectServiceCompletion
        {
            DataId = (uint)dataId,
            OperationId = operationId,
            LinkId = (uint)linkId,
            Acknowledgement = status.Acknowledgement,
            Parameters = parameters,
            Errors = status.Errors,
        });

        raise(this, args);

        return args.Acknowledgement;
    }

    private ObjectServiceGrant Inquired(SecsItem? body)
    {
        // DATAID names the message the grant is for, so one that cannot be read is granted nothing. A length
        // no U4 holds is more than there is room for.
        if (body is not { IsList: true, Count: 2 }
            || !ServiceReplyItems.TryReadUnsigned(body.Items[0], uint.MaxValue, out var dataId)
            || !ServiceReplyItems.TryReadUnsigned(body.Items[1], ulong.MaxValue, out var length))
        {
            _logger.LogWarning("S14F23 arrived with a body this end could not read. Nothing was granted.");
            return ObjectServiceGrant.DuplicateDataId;
        }

        return length > uint.MaxValue ? ObjectServiceGrant.NoSpace : AnswerMultiBlockInquiry((uint)dataId, (uint)length);
    }

    // ----------------------------------------------------- what there is

    /// <summary>Asks what kinds of object the other end has - S14F5.</summary>
    /// <param name="objectSpecification">Whose - <c>OBJSPEC</c>. Empty for the other end's own.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The types.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="objectSpecification"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<ObjectListReply> GetObjectTypesAsync(
        string objectSpecification = "",
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(objectSpecification);

        using var reply = await AskAsync(14, 5, SecsItem.A(objectSpecification).Named("OBJSPEC"), cancellationToken)
            .ConfigureAwait(false);

        return reply.Item is { IsList: true, Count: 2 } body
            && ObjectCodec.TryReadNames(body.Items[0], out var types)
            && ObjectCodec.ReadStatus(body.Items[1]) is { } status
                ? new ObjectListReply { Names = types, Status = status }
                : throw Unreadable(14, 6);
    }

    /// <summary>Asks which objects of a type there are - S14F1, asking for nothing but <c>ObjID</c>.</summary>
    /// <param name="objectType">The type - <c>OBJTYPE</c>.</param>
    /// <param name="qualifiers">What they have to meet. <see langword="null"/> for no condition.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The identifiers.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="objectType"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    /// <remarks>Stream 14 has no message for this. A get that names no object asks for all of them.</remarks>
    public async ValueTask<ObjectListReply> GetObjectIdsAsync(
        string objectType,
        IReadOnlyList<ObjectQualifier>? qualifiers = null,
        CancellationToken cancellationToken = default)
    {
        List<string> objectIds = [];

        var status = await GetAttributesAsync(
            new ObjectAttributeRequest
            {
                ObjectType = objectType,
                Qualifiers = qualifiers ?? [],
                Attributes = [ObjectAttributeNames.ObjectId],
            },
            objects => objectIds.AddRange(objects.Select(static one => one.ObjectId)),
            cancellationToken).ConfigureAwait(false);

        return new ObjectListReply { Names = objectIds, Status = status };
    }

    /// <summary>Asks what attributes types have - S14F7.</summary>
    /// <param name="objectTypes">Which types - <c>OBJTYPE</c>. <see langword="null"/> or empty for every one.</param>
    /// <param name="objectSpecification">Whose - <c>OBJSPEC</c>. Empty for the other end's own.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The names, a list for each type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="objectSpecification"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<ObjectNamesReply> GetAttributeNamesAsync(
        IReadOnlyList<string>? objectTypes = null,
        string objectSpecification = "",
        CancellationToken cancellationToken = default)
        => NamesAsync(7, SpecifiedBody(objectSpecification, ObjectCodec.Names(objectTypes ?? [], "OBJTYPE")), cancellationToken);

    /// <summary>Asks what services types have, for <see cref="RequestServiceAsync"/> - S14F25.</summary>
    /// <param name="objectTypes">Which types - <c>OBJTYPE</c>. <see langword="null"/> or empty for every one.</param>
    /// <param name="objectSpecification">Whose - <c>OBJSPEC</c>. Empty for the other end's own.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The names, a list for each type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="objectSpecification"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<ObjectNamesReply> GetServiceNamesAsync(
        IReadOnlyList<string>? objectTypes = null,
        string objectSpecification = "",
        CancellationToken cancellationToken = default)
        => NamesAsync(25, SpecifiedBody(objectSpecification, ObjectCodec.Names(objectTypes ?? [], "OBJTYPE")), cancellationToken);

    /// <summary>Asks what the services of a type take - S14F27.</summary>
    /// <param name="objectType">Which type - <c>OBJTYPE</c>.</param>
    /// <param name="services">Which services - <c>SVCNAME</c>. <see langword="null"/> or empty for every one.</param>
    /// <param name="objectSpecification">Whose - <c>OBJSPEC</c>. Empty for the other end's own.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The names, a list for each service.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<ObjectNamesReply> GetServiceParameterNamesAsync(
        string objectType,
        IReadOnlyList<string>? services = null,
        string objectSpecification = "",
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(objectType);

        return NamesAsync(
            27,
            SpecifiedBody(objectSpecification, SecsItem.A(objectType).Named("OBJTYPE"), ObjectCodec.Names(services ?? [], "SVCNAME")),
            cancellationToken);
    }

    // ---------------------------------------------------------- attributes

    /// <summary>Reads attributes of objects - S14F1.</summary>
    /// <param name="request">Which objects, and which attributes. <strong>An empty list is every one.</strong></param>
    /// <param name="read">Called once with the objects, while the reply is alive. Copy what is kept.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it ended. An object there is none of is not among the objects, and is an error here.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<ObjectStatus> GetAttributesAsync(
        ObjectAttributeRequest request,
        Action<IReadOnlyList<ObjectAttributeValues>> read,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(read);

        using var reply = await AskAsync(
            14,
            1,
            SpecifiedBody(
                request.ObjectSpecification,
                SecsItem.A(request.ObjectType).Named("OBJTYPE"),
                ObjectCodec.Names(request.ObjectIds, "OBJID"),
                ObjectCodec.Qualifiers(request.Qualifiers),
                ObjectCodec.Names(request.Attributes, "ATTRID")),
            cancellationToken).ConfigureAwait(false);

        return Values(reply, 2, read);
    }

    /// <summary>Reads attributes of one object - S14F1.</summary>
    /// <param name="objectType">Its type - <c>OBJTYPE</c>.</param>
    /// <param name="objectId">Which one - <c>OBJID</c>.</param>
    /// <param name="attributes">Which attributes - <c>ATTRID</c>. <strong>Empty asks for every one.</strong></param>
    /// <param name="read">Called with the object while the reply is alive, and not at all when there is none.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it ended.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read, or was about another object.</exception>
    public ValueTask<ObjectStatus> GetAttributesAsync(
        string objectType,
        string objectId,
        IReadOnlyList<string> attributes,
        Action<ObjectAttributeValues> read,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(objectId);
        ArgumentNullException.ThrowIfNull(read);

        return GetAttributesAsync(
            new ObjectAttributeRequest { ObjectType = objectType, ObjectIds = [objectId], Attributes = attributes },
            objects => OnlyOne(objects, objectId, 2, read),
            cancellationToken);
    }

    /// <summary>Sets attributes of objects - S14F3.</summary>
    /// <param name="write">Which objects and what to make them. <strong>No object named is every one.</strong></param>
    /// <param name="read">Called with what the attributes are now, while the reply is alive.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it ended. With an error some of the objects may still have been set: see what they are now.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="write"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<ObjectStatus> SetAttributesAsync(
        ObjectAttributeWrite write,
        Action<IReadOnlyList<ObjectAttributeValues>>? read = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(write);

        using var reply = await AskAsync(
            14,
            3,
            SpecifiedBody(
                write.ObjectSpecification,
                SecsItem.A(write.ObjectType).Named("OBJTYPE"),
                ObjectCodec.Names(write.ObjectIds, "OBJID"),
                ObjectCodec.Attributes(write.Attributes)),
            cancellationToken).ConfigureAwait(false);

        return Values(reply, 4, read);
    }

    /// <summary>Sets attributes of one object - S14F3.</summary>
    /// <param name="objectType">Its type - <c>OBJTYPE</c>.</param>
    /// <param name="objectId">Which one - <c>OBJID</c>.</param>
    /// <param name="attributes">The attributes and what to make them.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it ended.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public ValueTask<ObjectStatus> SetAttributesAsync(
        string objectType,
        string objectId,
        IReadOnlyList<ObjectAttribute> attributes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(objectId);

        return SetAttributesAsync(
            new ObjectAttributeWrite { ObjectType = objectType, ObjectIds = [objectId], Attributes = attributes },
            read: null,
            cancellationToken);
    }

    /// <summary>Reads attributes of objects with the message of stream 1 - S1F19.</summary>
    /// <param name="objectType">The type - <c>OBJTYPE</c>.</param>
    /// <param name="objectIds">Which objects - <c>OBJID</c>. <strong>Empty asks for every one.</strong></param>
    /// <param name="attributes">Which attributes - <c>ATTRID</c>. <strong>Empty asks for every one.</strong></param>
    /// <param name="read">
    /// Called with a row for each object and in it a value for each attribute, in the order they were asked
    /// for. The row is empty for an object there is none of.
    /// </param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What was wrong. Empty when nothing was.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read, or has another number of rows or values than were asked for.</exception>
    /// <remarks>
    /// <strong>The reply names nothing.</strong> Which object a row is and which attribute a value is can only
    /// be told by their place, so ask for things by name here, or use S14F1, which says.
    /// </remarks>
    public async ValueTask<IReadOnlyList<ServiceError>> GetAttributeDataAsync(
        string objectType,
        IReadOnlyList<string> objectIds,
        IReadOnlyList<string> attributes,
        Action<IReadOnlyList<IReadOnlyList<SecsItem>>> read,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(objectType);
        ArgumentNullException.ThrowIfNull(objectIds);
        ArgumentNullException.ThrowIfNull(attributes);
        ArgumentNullException.ThrowIfNull(read);

        using var reply = await AskAsync(
            1,
            19,
            SecsItem.L(
                SecsItem.A(objectType).Named("OBJTYPE"),
                ObjectCodec.Names(objectIds, "OBJID"),
                ObjectCodec.Names(attributes, "ATTRID")),
            cancellationToken).ConfigureAwait(false);

        if (reply.Item is not { IsList: true, Count: 2 } body
            || body.Items[0] is not { IsList: true } rows
            || rows.Items.ToArray().Any(static row => !row.IsList)
            || ServiceReplyItems.ReadErrors(body.Items[1]) is not { } errors)
        {
            throw Unreadable(1, 20);
        }

        // No rows at all says that the type is not known.
        if (rows.Count > 0 && objectIds.Count > 0 && rows.Count != objectIds.Count)
        {
            throw new SecsException($"S1F20 has {rows.Count} objects for the {objectIds.Count} asked for, and names none.");
        }

        if (attributes.Count > 0 && rows.Items.ToArray().FirstOrDefault(row => row.Count > 0 && row.Count != attributes.Count) is { } odd)
        {
            throw new SecsException($"S1F20 has {odd.Count} values for the {attributes.Count} attributes asked for, and names none.");
        }

        read([.. rows.Items.ToArray().Select(static row => (IReadOnlyList<SecsItem>)row.Items.ToArray())]);

        return errors;
    }

    // ------------------------------------------------------------- objects

    /// <summary>Asks for an object to be made - S14F9.</summary>
    /// <param name="objectType">What kind - <c>OBJTYPE</c>.</param>
    /// <param name="attributes">What it should start out as. An <see cref="ObjectAttributeNames.ObjectId"/> among them is its name.</param>
    /// <param name="read">Called with what it is, while the reply is alive.</param>
    /// <param name="objectSpecification">Where - <c>OBJSPEC</c>. Empty for the other end itself.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What it is called, and how it ended.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<ObjectCreateReply> CreateAsync(
        string objectType,
        IReadOnlyList<ObjectAttribute> attributes,
        Action<IReadOnlyList<ObjectAttribute>>? read = null,
        string objectSpecification = "",
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(objectType);
        ArgumentNullException.ThrowIfNull(attributes);

        using var reply = await AskAsync(
            14,
            9,
            SpecifiedBody(objectSpecification, SecsItem.A(objectType).Named("OBJTYPE"), ObjectCodec.Attributes(attributes)),
            cancellationToken).ConfigureAwait(false);

        if (reply.Item is not { IsList: true, Count: 3 } body
            || !ObjectCodec.TryReadText(body.Items[0], out var made)
            || !ObjectCodec.TryReadAttributes(body.Items[1], out var values)
            || ObjectCodec.ReadStatus(body.Items[2]) is not { } status)
        {
            throw Unreadable(14, 10);
        }

        read?.Invoke(values);

        return new ObjectCreateReply { ObjectSpecification = made, Status = status };
    }

    /// <summary>Asks for an object to be removed - S14F11.</summary>
    /// <param name="objectSpecification">Which object - <c>OBJSPEC</c>. See <see cref="ObjectName"/>.</param>
    /// <param name="attributes">
    /// What it has to be, or it stays: every one has to be an attribute the object has, with that value.
    /// <see langword="null"/> for whatever it is.
    /// </param>
    /// <param name="read">Called with what it was, while the reply is alive.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it ended.</returns>
    /// <remarks>
    /// Not every machine holds itself to the attributes. One of two manuals has them as a condition; the
    /// other ignores the values. This library's own end has them as a condition.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="objectSpecification"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<ObjectStatus> DeleteAsync(
        string objectSpecification,
        IReadOnlyList<ObjectAttribute>? attributes = null,
        Action<IReadOnlyList<ObjectAttribute>>? read = null,
        CancellationToken cancellationToken = default)
    {
        using var reply = await AskAsync(
            14,
            11,
            SpecifiedBody(objectSpecification, ObjectCodec.Attributes(attributes ?? [])),
            cancellationToken).ConfigureAwait(false);

        return Described(reply, 12, read);
    }

    /// <summary>Asks to be attached to an object - S14F13.</summary>
    /// <param name="objectSpecification">Which object - <c>OBJSPEC</c>.</param>
    /// <param name="attributes">What to send with it. <see langword="null"/> for nothing.</param>
    /// <param name="read">Called with what the reply says of the object, while it is alive.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The token for <see cref="ActOnAttachedAsync"/>, and how it ended.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="objectSpecification"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read, or was a yes with no token.</exception>
    public async ValueTask<ObjectAttachReply> AttachAsync(
        string objectSpecification,
        IReadOnlyList<ObjectAttribute>? attributes = null,
        Action<IReadOnlyList<ObjectAttribute>>? read = null,
        CancellationToken cancellationToken = default)
    {
        using var reply = await AskAsync(
            14,
            13,
            SpecifiedBody(objectSpecification, ObjectCodec.Attributes(attributes ?? [])),
            cancellationToken).ConfigureAwait(false);

        if (reply.Item is not { IsList: true, Count: 3 } body
            || !ObjectCodec.TryReadAttributes(body.Items[1], out var values)
            || ObjectCodec.ReadStatus(body.Items[2]) is not { } status)
        {
            throw Unreadable(14, 14);
        }

        uint? token = ServiceReplyItems.TryReadUnsigned(body.Items[0], uint.MaxValue, out var given) ? (uint)given : null;

        if (token is null && status.IsSuccessful)
        {
            throw new SecsException("S14F14 says that this end is attached, and has no OBJTOKEN this end can read.");
        }

        read?.Invoke(values);

        return new ObjectAttachReply { Token = token, Status = status };
    }

    /// <summary>Has an object this end is attached to do something - S14F15.</summary>
    /// <param name="objectSpecification">Which object - <c>OBJSPEC</c>.</param>
    /// <param name="command">What to do - <c>OBJCMD</c>.</param>
    /// <param name="token">What <see cref="AttachAsync"/> gave - <c>OBJTOKEN</c>.</param>
    /// <param name="attributes">What to send with it. <see langword="null"/> for nothing.</param>
    /// <param name="read">Called with what the reply says of the object, while it is alive.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it ended.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="objectSpecification"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<ObjectStatus> ActOnAttachedAsync(
        string objectSpecification,
        ObjectCommand command,
        uint token,
        IReadOnlyList<ObjectAttribute>? attributes = null,
        Action<IReadOnlyList<ObjectAttribute>>? read = null,
        CancellationToken cancellationToken = default)
    {
        using var reply = await AskAsync(
            14,
            15,
            SpecifiedBody(
                objectSpecification,
                SecsItem.U1((byte)command).Named("OBJCMD"),
                SecsItem.U4(token).Named("OBJTOKEN"),
                ObjectCodec.Attributes(attributes ?? [])),
            cancellationToken).ConfigureAwait(false);

        return Described(reply, 16, read);
    }

    /// <summary>Has an object make another do something - S14F17.</summary>
    /// <param name="objectSpecification">The object that supervises - <c>OBJSPEC</c>.</param>
    /// <param name="command">What to do - <c>OBJCMD</c>.</param>
    /// <param name="targetSpecification">The object it is done to - <c>TARGETSPEC</c>.</param>
    /// <param name="attributes">What to send with it. <see langword="null"/> for nothing.</param>
    /// <param name="read">Called with what the reply says of the object, while it is alive.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>How it ended.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<ObjectStatus> ActOnSupervisedAsync(
        string objectSpecification,
        ObjectCommand command,
        string targetSpecification,
        IReadOnlyList<ObjectAttribute>? attributes = null,
        Action<IReadOnlyList<ObjectAttribute>>? read = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(targetSpecification);

        using var reply = await AskAsync(
            14,
            17,
            SpecifiedBody(
                objectSpecification,
                SecsItem.U1((byte)command).Named("OBJCMD"),
                SecsItem.A(targetSpecification).Named("TARGETSPEC"),
                ObjectCodec.Attributes(attributes ?? [])),
            cancellationToken).ConfigureAwait(false);

        return Described(reply, 18, read);
    }

    // ------------------------------------------------------ generic services

    /// <summary>Asks an object for a service that has no message of its own - S14F19.</summary>
    /// <param name="request">Which object, what is wanted, and what with.</param>
    /// <param name="read">Called with what the service gave, while the reply is alive.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What came of it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read, or said two different things.</exception>
    /// <remarks>
    /// After <see cref="ObjectServiceAcknowledgement.CompletionLater"/> the end of it comes with
    /// <see cref="ServiceCompleted"/>, under the same <see cref="ObjectServiceReply.LinkId"/>. It may come before
    /// this method has returned.
    /// </remarks>
    public async ValueTask<ObjectServiceReply> RequestServiceAsync(
        ObjectServiceRequest request,
        Action<IReadOnlyList<ObjectParameter>>? read = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var reply = await AskAsync(
            14,
            19,
            SecsItem.L(
                SecsItem.U4(request.DataId).Named("DATAID"),
                ObjectCodec.Number(request.OperationId).Named("OPID"),
                SecsItem.A(request.ObjectSpecification).Named("OBJSPEC"),
                SecsItem.A(request.Service).Named("SVCNAME"),
                ObjectCodec.Parameters(request.Parameters, "SPNAME")),
            cancellationToken).ConfigureAwait(false);

        if (reply.Item is not { IsList: true, Count: 4 } body
            || !ServiceReplyItems.TryReadUnsigned(body.Items[0], byte.MaxValue, out var code)
            || !ObjectCodec.TryReadParameters(body.Items[2], out var parameters)
            || ReadServiceStatus(body.Items[3]) is not { } status)
        {
            throw Unreadable(14, 20);
        }

        // The same item in two places. Two answers to one question is no answer.
        if (ReadServiceCode((byte)code) != status.Acknowledgement)
        {
            throw new SecsException($"S14F20 has the SVCACK {code} and, beside the errors, {(byte)status.Acknowledgement}.");
        }

        read?.Invoke(parameters);

        return new ObjectServiceReply
        {
            Acknowledgement = status.Acknowledgement,
            LinkId = ServiceReplyItems.TryReadUnsigned(body.Items[1], uint.MaxValue, out var linkId) ? (uint)linkId : null,
            Errors = status.Errors,
        };
    }

    /// <summary>Says that a service which began has ended - S14F21.</summary>
    /// <param name="completion">Which one, and how.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>What the other end made of it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="completion"/> is <see langword="null"/>.</exception>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    public async ValueTask<ObjectDataAcknowledgement> CompleteServiceAsync(
        ObjectServiceCompletion completion,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(completion);

        using var reply = await AskAsync(
            14,
            21,
            SecsItem.L(
                SecsItem.U4(completion.DataId).Named("DATAID"),
                ObjectCodec.Number(completion.OperationId).Named("OPID"),
                SecsItem.U4(completion.LinkId).Named("LINKID"),
                ObjectCodec.Parameters(completion.Parameters, "SPNAME"),
                SecsItem.L(
                    SecsItem.B((byte)completion.Acknowledgement).Named("SVCACK"),
                    ServiceReplyItems.Errors(completion.Errors))),
            cancellationToken).ConfigureAwait(false);

        return reply.Item is { } item
            && ServiceReplyItems.TryReadUnsigned(item, (byte)ObjectDataAcknowledgement.InvalidParameter, out var code)
                ? (ObjectDataAcknowledgement)code
                : throw Unreadable(14, 22);
    }

    /// <summary>Asks whether there is room for a long S14F19 or S14F21 - S14F23.</summary>
    /// <param name="dataId">The number that message will have - <c>DATAID</c>.</param>
    /// <param name="length">How long it is, in bytes - <c>DATALENGTH</c>.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="SecsException">The reply could not be read.</exception>
    /// <remarks>
    /// Not needed on HSMS, and one of the catalogue's sources advises against implementing it. It is here for a
    /// machine that insists on being asked.
    /// </remarks>
    public async ValueTask<ObjectServiceGrant> InquireAsync(
        uint dataId,
        uint length,
        CancellationToken cancellationToken = default)
    {
        using var reply = await AskAsync(
            14,
            23,
            SecsItem.L(SecsItem.U4(dataId).Named("DATAID"), SecsItem.U4(length).Named("DATALENGTH")),
            cancellationToken).ConfigureAwait(false);

        return reply.Item is { } item && ServiceReplyItems.TryReadUnsigned(item, byte.MaxValue, out var code)
            ? (ObjectServiceGrant)Math.Min((byte)code, (byte)ObjectServiceGrant.Other)
            : throw Unreadable(14, 24);
    }

    // ----------------------------------------------------------- the pieces

    private async ValueTask<ObjectNamesReply> NamesAsync(byte function, SecsItem request, CancellationToken cancellationToken)
    {
        using var reply = await AskAsync(14, function, request, cancellationToken).ConfigureAwait(false);

        return reply.Item is { IsList: true, Count: 2 } body
            && ObjectCodec.TryReadNameLists(body.Items[0], out var lists)
            && ObjectCodec.ReadStatus(body.Items[1]) is { } status
                ? new ObjectNamesReply { Lists = lists, Status = status }
                : throw Unreadable(14, (byte)(function + 1));
    }

    private static ObjectStatus Values(SecsMessage reply, byte function, Action<IReadOnlyList<ObjectAttributeValues>>? read)
    {
        if (reply.Item is not { IsList: true, Count: 2 } body
            || !ObjectCodec.TryReadValues(body.Items[0], out var values)
            || ObjectCodec.ReadStatus(body.Items[1]) is not { } status)
        {
            throw Unreadable(14, function);
        }

        read?.Invoke(values);

        return status;
    }

    private static ObjectStatus Described(SecsMessage reply, byte function, Action<IReadOnlyList<ObjectAttribute>>? read)
    {
        if (reply.Item is not { IsList: true, Count: 2 } body
            || !ObjectCodec.TryReadAttributes(body.Items[0], out var attributes)
            || ObjectCodec.ReadStatus(body.Items[1]) is not { } status)
        {
            throw Unreadable(14, function);
        }

        read?.Invoke(attributes);

        return status;
    }

    private static void OnlyOne(
        IReadOnlyList<ObjectAttributeValues> objects,
        string objectId,
        byte function,
        Action<ObjectAttributeValues> read)
    {
        if (objects.Count == 0)
        {
            return;
        }

        if (objects is not [var one] || !string.Equals(one.ObjectId, objectId, StringComparison.Ordinal))
        {
            throw new SecsException(
                $"S14F{function} is about {string.Join(", ", objects.Select(static each => each.ObjectId))}, and {objectId} was asked for.");
        }

        read(one);
    }

    private readonly record struct ServiceStatus(ObjectServiceAcknowledgement Acknowledgement, IReadOnlyList<ServiceError> Errors);

    private static ServiceStatus? ReadServiceStatus(SecsItem item)
        => item is { IsList: true, Count: 2 }
            && ServiceReplyItems.TryReadUnsigned(item.Items[0], byte.MaxValue, out var code)
            && ServiceReplyItems.ReadErrors(item.Items[1]) is { } errors
                ? new ServiceStatus(ReadServiceCode((byte)code), errors)
                : null;

    private static ObjectServiceAcknowledgement ReadServiceCode(byte code)
        => (ObjectServiceAcknowledgement)Math.Min(code, (byte)ObjectServiceAcknowledgement.Other);

    private static SecsItem SpecifiedBody(string objectSpecification, params SecsItem[] rest)
    {
        ArgumentNullException.ThrowIfNull(objectSpecification);

        return SecsItem.L([SecsItem.A(objectSpecification).Named("OBJSPEC"), .. rest]);
    }

    private async ValueTask<SecsMessage> AskAsync(byte stream, byte function, SecsItem body, CancellationToken cancellationToken)
    {
        using var primary = new SecsMessage(stream, function, replyExpected: true)
        {
            Name = NameOf(stream, function),
            Item = body,
        };

        return await _connection.SendAsync(primary, cancellationToken).ConfigureAwait(false);
    }

    private static SecsException Unreadable(byte stream, byte function)
        => new($"S{stream}F{function} did not have the body it should, and nothing in it can be relied on.");

    private static string NameOf(byte stream, int function) => (stream, function) switch
    {
        (1, 19) => "GetAttribute",
        (1, 20) => "AttributeData",
        (14, 1) => "GetAttrRequest",
        (14, 2) => "GetAttrData",
        (14, 3) => "SetAttrRequest",
        (14, 4) => "SetAttrData",
        (14, 5) => "GetTypeRequest",
        (14, 6) => "GetTypeData",
        (14, 7) => "GetAttrNameRequest",
        (14, 8) => "GetAttrNameData",
        (14, 9) => "CreateObjectRequest",
        (14, 10) => "CreateObjectAcknowledge",
        (14, 11) => "DeleteObjectRequest",
        (14, 12) => "DeleteObjectAcknowledge",
        (14, 13) => "ObjectAttachRequest",
        (14, 14) => "ObjectAttachAcknowledge",
        (14, 15) => "AttachedObjectActionRequest",
        (14, 16) => "AttachedObjectActionAcknowledge",
        (14, 17) => "SupervisedObjectActionRequest",
        (14, 18) => "SupervisedObjectActionAcknowledge",
        (14, 19) => "GenericServiceRequest",
        (14, 20) => "GenericServiceAcknowledge",
        (14, 21) => "GenericServiceCompletion",
        (14, 22) => "GenericServiceCompletionAcknowledge",
        (14, 23) => "GenericServiceDataInquire",
        (14, 24) => "GenericServiceDataGrant",
        (14, 25) => "GetServiceNameRequest",
        (14, 26) => "GetServiceNameData",
        (14, 27) => "GetServiceParameterNameRequest",
        _ => "GetServiceParameterNameData",
    };
}
