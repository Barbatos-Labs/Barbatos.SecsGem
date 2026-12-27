// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Internal;
using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.Substrates;

/// <summary>
/// E90's substrates and substrate locations as stream 14 objects.
/// </summary>
/// <remarks>
/// <para>
/// This is the whole of E90's wire presence. The standard defines no messages: a substrate is an
/// object, its attributes are read with <c>GetAttr</c>, and the only other thing a host sees is
/// whichever collection events the equipment chose to define for the transitions. So where E87 had
/// five transactions and this to fall back on, E90 has only this.
/// </para>
/// <para>
/// <strong>States are readable and not writable.</strong> A host moves a substrate by telling the
/// machine to do something - a remote command, a process job - not by assigning <c>SubstProcState</c>
/// over S14F3, which would mark a wafer processed without processing it. Where a substrate is, where it
/// is going and what was read off it are the machine's as well. What a host may set is what it knows and
/// the machine cannot: <c>LotID</c>, <c>SubstType</c> and <c>SubstUsage</c>.
/// </para>
/// <para>
/// <strong>On provenance.</strong> The attribute names, their formats, their codes and which of them a
/// host may set are what the manuals of two equipment suites print, which agree. Neither is SEMI E90.
/// </para>
/// </remarks>
public sealed class SubstrateObjectProvider : IObjectProvider
{
    /// <summary>The object type a substrate is - E90's own name for it.</summary>
    public const string SubstrateType = "Substrate";

    /// <summary>The object type a substrate location is.</summary>
    public const string SubstrateLocationType = "SubstLoc";

    /// <summary>The object type a batch location is.</summary>
    public const string BatchLocationType = "BatchLoc";

    /// <summary>The service with which a host tells a machine about a substrate - <c>SVCNAME</c> of S14F19.</summary>
    public const string UpdateService = "UpdateSubstrateObject";

    private static readonly string[] SubstrateAttributeNames =
    [
        "SubstState",
        "SubstProcState",
        "SubstLocID",
        "SubstSource",
        "SubstDestination",
        "SubstHistory",
        "BatchLocID",
        "SubstPosInBatch",
        "LotID",
        "MaterialStatus",
        "SubstType",
        "SubstUsage",
        "SubstIDStatus",
        "AcquiredID",
    ];

    private static readonly string[] LocationAttributeNames =
    [
        "SubstLocState",
        "SubstID",
        "DisableEvents",
    ];

    private static readonly string[] SettableNames =
    [
        "LotID",
        "SubstType",
        "SubstUsage",
    ];

    /// <summary>What a host may give in an <see cref="UpdateService"/>, with <c>ObjID</c>.</summary>
    private static readonly string[] UpdatableNames =
    [
        "BatchLocID",
        "LotID",
        "MaterialStatus",
        "SubstDestination",
        "SubstHistory",
        "SubstLocID",
        "SubstPosInBatch",
        "SubstProcState",
        "SubstSource",
        "SubstState",
        "SubstType",
        "SubstUsage",
    ];

    private static readonly string[] BatchAttributeNames =
    [
        "BatchLocState",
        "BatchSubstIDMap",
        "DisableEvents",
    ];

    private static readonly string[] SettableLocationNames = ["DisableEvents"];

    private readonly SubstrateTracker _tracker;

    /// <summary>Exposes a tracker's substrates and locations as objects.</summary>
    /// <param name="tracker">The state machines.</param>
    /// <exception cref="ArgumentNullException"><paramref name="tracker"/> is <see langword="null"/>.</exception>
    public SubstrateObjectProvider(SubstrateTracker tracker)
        => _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<string>> GetObjectTypesAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult<IReadOnlyList<string>>(_tracker.BatchLocations.Count > 0
            ? [SubstrateType, SubstrateLocationType, BatchLocationType]
            : [SubstrateType, SubstrateLocationType]);
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<string>> GetInstancesAsync(string objectType, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(objectType);
        cancellationToken.ThrowIfCancellationRequested();

        List<string> instances = [];

        if (string.Equals(objectType, SubstrateType, StringComparison.Ordinal))
        {
            foreach (var substrate in _tracker.Substrates)
            {
                instances.Add(substrate.SubstrateId);
            }
        }
        else if (string.Equals(objectType, SubstrateLocationType, StringComparison.Ordinal))
        {
            foreach (var location in _tracker.Locations.Where(static location => location.Batch is null))
            {
                instances.Add(location.LocationId);
            }
        }
        else if (string.Equals(objectType, BatchLocationType, StringComparison.Ordinal))
        {
            foreach (var batch in _tracker.BatchLocations)
            {
                instances.Add(batch.BatchLocationId);
            }
        }

        return ValueTask.FromResult<IReadOnlyList<string>>(instances);
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<string>> GetAttributeNamesAsync(string objectType, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(objectType);
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult<IReadOnlyList<string>>(objectType switch
        {
            SubstrateType => SubstrateAttributeNames,
            SubstrateLocationType => LocationAttributeNames,
            BatchLocationType => BatchAttributeNames,
            _ => [],
        });
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<ObjectAttribute>?> ReadAsync(
        ObjectName name,
        IReadOnlyList<string> attributes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult(name.ObjectType switch
        {
            SubstrateType when _tracker.FindSubstrate(name.ObjectId) is { } substrate
                => Collect(attributes, attribute => SubstrateAttribute(substrate, _tracker.FindLocation(substrate.LocationId), attribute)),
            SubstrateLocationType when _tracker.FindLocation(name.ObjectId) is { Batch: null } location
                => Collect(attributes, attribute => LocationAttribute(location, attribute)),
            BatchLocationType when _tracker.FindBatchLocation(name.ObjectId) is { } batch
                => Collect(attributes, attribute => BatchAttribute(batch, attribute)),
            _ => null,
        });
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Of a location, and of a batch location, a host may set <c>DisableEvents</c>. Its occupancy follows the substrates, and its name
    /// is its name.
    /// </remarks>
    public ValueTask<IReadOnlyList<ServiceError>> WriteAsync(
        ObjectName name,
        IReadOnlyList<ObjectAttribute> attributes,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult(name.ObjectType switch
        {
            SubstrateLocationType => WriteLocation(name, LocationAttributeNames, attributes),
            BatchLocationType => WriteLocation(name, BatchAttributeNames, attributes),
            _ => Write(name.ObjectId, attributes),
        });
    }

    /// <inheritdoc/>
    /// <remarks>
    /// <para>
    /// E90's "register substrate", and only with <see cref="SubstrateTracker.AllowsHostRegistration"/>. The
    /// host names the substrate and the place it is at, which has to be one the machine has and to be empty:
    /// in <c>SubstLocID</c>, or in <c>BatchLocID</c> and <c>SubstPosInBatch</c>, and not in all three. The
    /// rest has defaults.
    /// </para>
    /// <para>
    /// It begins at its source with everything still to do, which is the only way E90 has one begin. So a
    /// <c>SubstState</c>, a <c>SubstProcState</c> or a <c>SubstIDStatus</c> other than nought is refused, and so are a
    /// <c>SubstSource</c> that is another place and a <c>SubstHistory</c> with places in it: a substrate
    /// that is not what the host said would be worse than none.
    /// </para>
    /// </remarks>
    public ValueTask<ObjectCreateResult> CreateAsync(ObjectCreateRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult(Register(request) is { Count: > 0 } errors
            ? ObjectCreateResult.Refused([.. errors])
            : ObjectCreateResult.Created(request.ObjectId!));
    }

    /// <inheritdoc/>
    /// <remarks>
    /// E90's "remove substrate", and only with <see cref="SubstrateTracker.AllowsHostRegistration"/>. The
    /// host says that the substrate is gone, whatever state it is in, and that is
    /// <see cref="SubstrateTracker.AcknowledgeRemoval"/>. The attributes sent with it are what the host
    /// says the substrate is, and object services has compared them by now.
    /// </remarks>
    public ValueTask<IReadOnlyList<ServiceError>> DeleteAsync(
        ObjectName name,
        IReadOnlyList<ObjectAttribute> attributes,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult<IReadOnlyList<ServiceError>>(name.ObjectType != SubstrateType || !_tracker.AllowsHostRegistration
            ? [ObjectErrors.Unsupported($"a {name.ObjectType} is not removed with S14F11")]
            : _tracker.AcknowledgeRemoval(name.ObjectId).IsAccepted
                ? []
                : [ObjectErrors.UnknownInstance(name.ObjectType, name.ObjectId)]);
    }

    /// <inheritdoc/>
    /// <remarks><see cref="UpdateService"/> alone, and only where <see cref="SubstrateTracker.AllowsHostUpdates"/> is set.</remarks>
    public ValueTask<IReadOnlyList<string>> GetServiceNamesAsync(string objectType, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult<IReadOnlyList<string>>(Serves(objectType, UpdateService) ? [UpdateService] : []);
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<string>> GetServiceParameterNamesAsync(
        string objectType,
        string service,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult<IReadOnlyList<string>>(Serves(objectType, service)
            ? ["ObjectAction", "ObjSpec", "OperationID", "SubstrateObjectAttributes"]
            : []);
    }

    /// <inheritdoc/>
    /// <remarks>A host may tell a machine of a substrate that it does not have, and it then has it.</remarks>
    public ValueTask<bool> CreatesWithServiceAsync(string objectType, string service, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult(Serves(objectType, service));
    }

    /// <inheritdoc/>
    public ValueTask<ObjectServiceResult> RequestServiceAsync(ObjectServiceRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult(request.Target is { } target && Serves(target.ObjectType, request.Service)
            ? Update(request, target)
            : ObjectServiceResult.From(ObjectServiceAcknowledgement.UnknownService));
    }

    /// <summary>Makes the request with which a host tells a machine about a substrate.</summary>
    /// <param name="substrateId">Which substrate. One the machine does not have begins there.</param>
    /// <param name="attributes">
    /// What to say of it. <c>SubstType</c> has to be there, and <c>SubstState</c> or <c>SubstProcState</c>.
    /// <c>ObjID</c> is put in front.
    /// </param>
    /// <returns>For <see cref="ObjectServices.RequestServiceAsync"/>.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static ObjectServiceRequest UpdateRequest(string substrateId, IReadOnlyList<ObjectAttribute> attributes)
    {
        ArgumentNullException.ThrowIfNull(substrateId);
        ArgumentNullException.ThrowIfNull(attributes);

        var specification = $"{SubstrateType}:{substrateId}";

        return new ObjectServiceRequest
        {
            ObjectSpecification = specification,
            Service = UpdateService,
            Parameters =
            [
                ObjectParameter.Of("ObjectAction", UpdateService),
                ObjectParameter.Of("ObjSpec", specification),
                new ObjectParameter
                {
                    Name = "SubstrateObjectAttributes",
                    Value = Listed([new ObjectAttribute { Name = "ObjID", Value = SecsItem.A(substrateId) }, .. attributes]),
                },
            ],
        };
    }

    private bool Serves(string objectType, string service)
        => objectType == SubstrateType && service == UpdateService && _tracker.AllowsHostUpdates;

    private static IReadOnlyList<ObjectAttribute> Collect(IReadOnlyList<string> names, Func<string, SecsItem?> read)
    {
        List<ObjectAttribute> attributes = new(names.Count);

        foreach (var name in names)
        {
            if (read(name) is { } value)
            {
                attributes.Add(new ObjectAttribute { Name = name, Value = value });
            }
        }

        return attributes;
    }

    private SecsItem? SubstrateAttribute(Substrate substrate, SubstrateLocation? location, string name) => name switch
    {
        // E90 calls the transport state the substrate state, and this package calls it what E90
        // calls it on the wire while naming it for what it is in code.
        "SubstState" => SecsItem.U1((byte)substrate.TransportState),
        "SubstProcState" => SecsItem.U1((byte)substrate.ProcessingState),

        // One in a batch location is at no substrate location, and has the two names that say where instead.
        "SubstLocID" => SecsItem.A(location?.Batch is null ? substrate.LocationId : string.Empty),
        "BatchLocID" => SecsItem.A(location?.Batch?.BatchLocationId ?? string.Empty),
        "SubstPosInBatch" => SecsItem.A(location?.BatchPosition ?? string.Empty),
        "SubstHistory" => History(substrate),
        "SubstSource" => SecsItem.A(substrate.SourceLocationId),
        "SubstDestination" => SecsItem.A(substrate.DestinationLocationId),
        "LotID" => SecsItem.A(substrate.LotId),
        "MaterialStatus" => substrate.MaterialStatus is { } status ? SecsItem.U1(status) : SecsItem.U1(),

        // Nought is a wafer and nought is product, so what nobody said is an empty item and not a zero.
        "SubstType" => substrate.Kind is { } kind ? SecsItem.U1((byte)kind) : SecsItem.U1(),
        "SubstUsage" => substrate.Usage is { } usage ? SecsItem.U1((byte)usage) : SecsItem.U1(),
        "SubstIDStatus" => substrate.IdState is { } idState ? SecsItem.U1((byte)idState) : SecsItem.U1(),
        "AcquiredID" => SecsItem.A(substrate.AcquiredId),
        _ => null,
    };

    /// <summary>The places a substrate has been, each with the times it came and went.</summary>
    /// <remarks>The time out of the place it is at is an empty item. Both manuals print that.</remarks>
    private SecsItem History(Substrate substrate)
        => SecsItem.L([.. substrate.History.Select(visit => SecsItem.L(
            SecsItem.A(visit.LocationId),
            SecsItem.A(_tracker.FormatTime(visit.TimeIn)),
            SecsItem.A(visit.TimeOut is { } timeOut ? _tracker.FormatTime(timeOut) : string.Empty)))]);

    private static SecsItem? LocationAttribute(SubstrateLocation location, string name) => name switch
    {
        "SubstLocState" => SecsItem.U1((byte)location.State),
        "SubstID" => SecsItem.A(location.SubstrateId ?? string.Empty),
        "DisableEvents" => SecsItem.Boolean(location.AreEventsDisabled),
        _ => null,
    };

    private static SecsItem? BatchAttribute(SubstrateBatchLocation batch, string name) => name switch
    {
        "BatchLocState" => SecsItem.U1((byte)batch.State),

        // As long as the batch location is: a place that is empty has an empty name, and keeps the rest in order.
        "BatchSubstIDMap" => SecsItem.L([.. batch.Positions.Select(static position => SecsItem.A(position.SubstrateId ?? string.Empty))]),
        "DisableEvents" => SecsItem.Boolean(batch.AreEventsDisabled),
        _ => null,
    };

    /// <summary>Begins a substrate a host has asked for.</summary>
    /// <returns>What was wrong. None is a substrate that is there.</returns>
    private IReadOnlyList<ServiceError> Register(ObjectCreateRequest request)
    {
        if (request.ObjectType != SubstrateType || !_tracker.AllowsHostRegistration)
        {
            return [ObjectErrors.Unsupported($"a {request.ObjectType} is not made with S14F9")];
        }

        if (ObjectErrors.NotSettable(SubstrateType, request.Attributes, SubstrateAttributeNames, SubstrateAttributeNames) is { Count: > 0 } unknown)
        {
            return unknown;
        }

        // A machine may name a job, but a wafer has a name before anybody asks.
        if (string.IsNullOrEmpty(request.ObjectId))
        {
            return [new ServiceError(ServiceErrorCodes.InsufficientParameters, "a substrate is registered by its name, in ObjID or OBJSPEC")];
        }

        return ReadGiven(request.Attributes, out var given) is { Count: > 0 } unread
            ? unread
            : Begin(request.ObjectId, given);
    }

    /// <summary>Begins a substrate as a host describes it.</summary>
    private IReadOnlyList<ServiceError> Begin(string substrateId, Given given)
    {
        // Nought is the only state a substrate begins in.
        if ((given.TransportState ?? 0) != 0)
        {
            return [ObjectErrors.InvalidValue("SubstState")];
        }

        if ((given.ProcessingState ?? 0) != 0)
        {
            return [ObjectErrors.InvalidValue("SubstProcState")];
        }

        if ((given.IdState ?? 0) != 0)
        {
            return [ObjectErrors.InvalidValue("SubstIDStatus")];
        }

        if (PlaceOf(given, out var location) is { } nowhere)
        {
            return [nowhere];
        }

        if (location is null)
        {
            return [Unplaced("a substrate is registered at a place, in SubstLocID or in BatchLocID and SubstPosInBatch")];
        }

        if (given.Source is { Length: > 0 } source && source != location)
        {
            return [new ServiceError(
                ServiceErrorCodes.InvalidAttributeValue,
                $"a substrate begins at its source, and SubstSource is '{source}' where it is at '{location}'")];
        }

        var substrate = new Substrate(substrateId)
        {
            SourceLocationId = location,
            DestinationLocationId = given.Destination ?? string.Empty,
            LotId = given.LotId ?? string.Empty,
            AcquiredId = given.AcquiredId ?? string.Empty,
            Kind = given.Kind,
            Usage = given.Usage,
            MaterialStatus = given.MaterialStatus,
        };

        // The name is looked at again inside, where nobody can take it in between. Out here it is only to say
        // which of the two refusals it was.
        var isTaken = _tracker.FindSubstrate(substrate.SubstrateId) is not null;
        var result = _tracker.Add(substrate);

        return result.IsAccepted
            ? []
            : [new ServiceError(isTaken ? ServiceErrorCodes.ObjectIdentifierInUse : ServiceErrorCodes.InvalidAttributeValue, result.Reason)];
    }

    private static ServiceError Unplaced(string what) => new(ServiceErrorCodes.InsufficientParameters, what);

    /// <summary>The location a host means, or <see langword="null"/> when it named none.</summary>
    private ServiceError? PlaceOf(Given given, out string? locationId)
    {
        // Empty is what an object says of the way it is not at: one in a batch location has no SubstLocID.
        var (location, batch, position) = (given.Location ?? string.Empty, given.Batch ?? string.Empty, given.Position ?? string.Empty);

        locationId = location.Length > 0 ? location : null;

        if (location.Length > 0 && batch.Length + position.Length > 0)
        {
            return new ServiceError(
                ServiceErrorCodes.ParametersImproperlySpecified,
                "a substrate is at SubstLocID or at BatchLocID and SubstPosInBatch, and not at both");
        }

        if (location.Length > 0)
        {
            return _tracker.FindLocation(location) is { Batch: not null }
                ? new ServiceError(
                    ServiceErrorCodes.InvalidAttributeValue,
                    $"there is no substrate location '{location}': that is a position in a batch location")
                : null;
        }

        if (batch.Length + position.Length == 0)
        {
            return null;
        }

        if (batch.Length == 0 || position.Length == 0)
        {
            return Unplaced("a place in a batch location is named by BatchLocID and SubstPosInBatch together");
        }

        // Found and not put together: a place may be called BOAT.3 and be no position of any boat.
        locationId = _tracker.FindBatchLocation(batch)?.Positions.FirstOrDefault(one => one.BatchPosition == position)?.LocationId;

        return locationId is null
            ? new ServiceError(
                ServiceErrorCodes.InvalidAttributeValue,
                $"there is no position '{position}' in a batch location '{batch}'")
            : null;
    }

    /// <summary>What a host says of a substrate. <see langword="null"/> is what it did not say.</summary>
    private sealed class Given
    {
        public byte? TransportState;
        public byte? ProcessingState;
        public byte? IdState;
        public byte? MaterialStatus;
        public string? Location;
        public string? Batch;
        public string? Position;
        public string? Source;
        public string? Destination;
        public string? LotId;
        public string? AcquiredId;
        public SubstrateKind? Kind;
        public SubstrateUsage? Usage;
    }

    private static IReadOnlyList<ServiceError> ReadGiven(IReadOnlyList<ObjectAttribute> attributes, out Given given)
    {
        given = new Given();

        foreach (var attribute in attributes)
        {
            var value = attribute.Value;
            byte? kind = null;
            byte? usage = null;

            var isRead = attribute.Name switch
            {
                "SubstState" => TryReadCode(value, out given.TransportState),
                "SubstProcState" => TryReadCode(value, out given.ProcessingState),
                "SubstIDStatus" => TryReadCode(value, out given.IdState),
                "MaterialStatus" => TryReadCode(value, out given.MaterialStatus),
                "SubstLocID" => TryReadText(value, out given.Location),
                "BatchLocID" => TryReadText(value, out given.Batch),
                "SubstPosInBatch" => TryReadText(value, out given.Position),
                "SubstSource" => TryReadText(value, out given.Source),
                "SubstDestination" => TryReadText(value, out given.Destination),
                "SubstHistory" => value is { IsList: true, Count: 0 },
                "LotID" => TryReadText(value, out given.LotId),
                "SubstType" => TryReadCode(value, out kind) && (kind is null || Enum.IsDefined((SubstrateKind)kind)),
                "SubstUsage" => TryReadCode(value, out usage),
                _ => TryReadText(value, out given.AcquiredId),
            };

            if (!isRead)
            {
                return [ObjectErrors.InvalidValue(attribute.Name)];
            }

            given.Kind = (SubstrateKind?)kind ?? given.Kind;
            given.Usage = (SubstrateUsage?)usage ?? given.Usage;
        }

        return [];
    }

    // ------------------------------------------------------------ UpdateSubstrateObject

    private ObjectServiceResult Update(ObjectServiceRequest request, ObjectName target)
    {
        IReadOnlyList<ObjectAttribute>? attributes = null;
        var (hasAction, hasSpecification) = (false, false);

        foreach (var parameter in request.Parameters)
        {
            var isRight = parameter.Name switch
            {
                "ObjectAction" => hasAction = TryReadText(parameter.Value, out var action) && action == UpdateService,
                "ObjSpec" => hasSpecification = TryReadText(parameter.Value, out var specification)
                    && ObjectName.TryParse(specification!, out var path)
                    && path is [var one]
                    && one.ObjectId == target.ObjectId
                    && (one.ObjectType.Length == 0 || one.ObjectType == target.ObjectType),
                "OperationID" => true,
                "SubstrateObjectAttributes" => (attributes = ReadAttributes(parameter.Value)) is not null,
                _ => false,
            };

            if (!isRight)
            {
                return Refused(ObjectServiceAcknowledgement.InvalidParameter, new ServiceError(
                    ServiceErrorCodes.ParametersImproperlySpecified,
                    $"the value given for {parameter.Name} is not one {UpdateService} takes"));
            }
        }

        if (!hasAction || !hasSpecification || attributes is null)
        {
            return Refused(ObjectServiceAcknowledgement.InvalidParameter, Unplaced(
                $"{UpdateService} is asked for with ObjectAction, ObjSpec and SubstrateObjectAttributes"));
        }

        ObjectAttribute[] names = [.. attributes.Where(static one => one.Name == "ObjID")];
        ObjectAttribute[] rest = [.. attributes.Where(static one => one.Name != "ObjID")];

        if (names is not [var name] || !TryReadText(name.Value, out var substrateId) || substrateId != target.ObjectId)
        {
            return Refused(ObjectServiceAcknowledgement.InvalidParameter, ObjectErrors.InvalidValue("ObjID"));
        }

        if (ObjectErrors.NotSettable(SubstrateType, rest, ["ObjType", .. SubstrateAttributeNames], UpdatableNames) is { Count: > 0 } refused)
        {
            return Refused(ObjectServiceAcknowledgement.InvalidParameter, [.. refused]);
        }

        if (ReadGiven(rest, out var given) is { Count: > 0 } unread)
        {
            return Refused(ObjectServiceAcknowledgement.InvalidParameter, [.. unread]);
        }

        if (given.Kind is null || (given.TransportState is null && given.ProcessingState is null))
        {
            return Refused(ObjectServiceAcknowledgement.InvalidParameter, Unplaced(
                $"{UpdateService} needs SubstType, and SubstState or SubstProcState"));
        }

        var errors = _tracker.FindSubstrate(substrateId) is { } substrate ? Change(substrate, given) : Begin(substrateId, given);

        return errors.Count > 0
            ? Refused(ObjectServiceAcknowledgement.NotCompleted, [.. errors])
            : Answer(
                ObjectServiceAcknowledgement.Completed,
                [],
                [new ObjectAttribute { Name = "ObjID", Value = SecsItem.A(substrateId) }, .. Told(substrateId, rest)]);
    }

    /// <summary>What the machine has now for each attribute it was given.</summary>
    private IReadOnlyList<ObjectAttribute> Told(string substrateId, IReadOnlyList<ObjectAttribute> given)
        => _tracker.FindSubstrate(substrateId) is { } substrate
            ? Collect(
                [.. given.Select(static one => one.Name)],
                attribute => SubstrateAttribute(substrate, _tracker.FindLocation(substrate.LocationId), attribute))
            : [];

    private IReadOnlyList<ServiceError> Change(Substrate substrate, Given given)
    {
        if (PlaceOf(given, out var location) is { } nowhere)
        {
            return [nowhere];
        }

        if (given.Source is { Length: > 0 } source && source != substrate.SourceLocationId)
        {
            return [new ServiceError(
                ServiceErrorCodes.InvalidAttributeValue,
                $"substrate '{substrate.SubstrateId}' came from '{substrate.SourceLocationId}', and not from '{source}'")];
        }

        var result = _tracker.Update(
            substrate.SubstrateId,
            location,
            (SubstrateTransportState?)given.TransportState,
            (SubstrateProcessingState?)given.ProcessingState,
            given.LotId,
            given.Usage,
            given.Kind,
            given.Destination,
            given.MaterialStatus);

        return result.IsAccepted ? [] : [new ServiceError(ServiceErrorCodes.InvalidAttributeValue, result.Reason)];
    }

    private static List<ObjectAttribute>? ReadAttributes(SecsItem item)
    {
        if (!item.IsList)
        {
            return null;
        }

        List<ObjectAttribute> attributes = new(item.Count);

        foreach (var entry in item.Items)
        {
            if (entry is not { IsList: true, Count: 2 } || !TryReadText(entry[0], out var name) || name is null or "")
            {
                return null;
            }

            attributes.Add(new ObjectAttribute { Name = name, Value = entry[1] });
        }

        return attributes;
    }

    private static ObjectServiceResult Refused(ObjectServiceAcknowledgement acknowledgement, params ServiceError[] errors)
        => Answer(acknowledgement, errors, []);

    /// <summary>S14F20 as the service answers it, which says the acknowledgement once more inside.</summary>
    private static ObjectServiceResult Answer(
        ObjectServiceAcknowledgement acknowledgement,
        IReadOnlyList<ServiceError> errors,
        IReadOnlyList<ObjectAttribute> attributes)
        => new()
        {
            Acknowledgement = acknowledgement,
            Errors = errors,
            Parameters =
            [
                ObjectParameter.Of("ObjectLinkID", 0u),
                new ObjectParameter { Name = "ObjectActionStatus", Value = SecsItem.U1((byte)acknowledgement) },
                new ObjectParameter { Name = "ObjectActionParameterResult", Value = Listed(attributes) },
            ],
        };

    private static SecsItem Listed(IEnumerable<ObjectAttribute> attributes)
        => SecsItem.L([.. attributes.Select(static one => SecsItem.L(SecsItem.A(one.Name), one.Value))]);

    private IReadOnlyList<ServiceError> Write(string substrateId, IReadOnlyList<ObjectAttribute> attributes)
    {
        // Every name and every value is checked before anything is written, so a set with one thing wrong
        // changes nothing.
        if (ObjectErrors.NotSettable(SubstrateType, attributes, SubstrateAttributeNames, SettableNames) is { Count: > 0 } refused)
        {
            return refused;
        }

        string? lotId = null;
        SubstrateUsage? usage = null;
        SubstrateKind? kind = null;

        foreach (var attribute in attributes)
        {
            var read = attribute.Name switch
            {
                "LotID" => TryReadText(attribute.Value, out lotId),
                "SubstType" => (kind = (SubstrateKind?)Code(attribute.Value)) is not null,
                _ => (usage = (SubstrateUsage?)Code(attribute.Value)) is not null,
            };

            if (!read)
            {
                return [ObjectErrors.InvalidValue(attribute.Name)];
            }
        }

        // Through the tracker rather than onto the field, so a kind there is none of is refused here as
        // anywhere else - and in one call, so it leaves the labels beside it alone too.
        var result = _tracker.Describe(substrateId, lotId, usage, kind);

        return result.IsAccepted ? [] : [new ServiceError(ServiceErrorCodes.InvalidAttributeValue, result.Reason)];
    }

    private IReadOnlyList<ServiceError> WriteLocation(ObjectName name, string[] known, IReadOnlyList<ObjectAttribute> attributes)
    {
        if (ObjectErrors.NotSettable(name.ObjectType, attributes, known, SettableLocationNames) is { Count: > 0 } refused)
        {
            return refused;
        }

        bool? isDisabled = null;

        foreach (var attribute in attributes)
        {
            if (!ServiceReplyItems.TryReadFlag(attribute.Value, out var read))
            {
                return [ObjectErrors.InvalidValue(attribute.Name)];
            }

            isDisabled = read;
        }

        if (isDisabled is not { } said)
        {
            return [];
        }

        var done = name.ObjectType == BatchLocationType
            ? _tracker.SetBatchEventsDisabled(name.ObjectId, said)
            : _tracker.SetEventsDisabled(name.ObjectId, said);

        return done.IsAccepted
            ? []
            : [ObjectErrors.UnknownInstance(name.ObjectType, name.ObjectId)];
    }

    /// <summary>Reads one code, or <see langword="null"/> when there is none to read.</summary>
    /// <summary>Reads a code. An empty one is one nobody gave.</summary>
    private static bool TryReadCode(SecsItem item, out byte? code)
    {
        code = item.Count == 0 ? null : Code(item);

        return item.Count == 0 || code is not null;
    }

    private static byte? Code(SecsItem item)
        => ServiceReplyItems.TryReadUnsigned(item, byte.MaxValue, out var code) ? (byte)code : null;

    /// <summary>Reads text that may be empty, refusing an item that is there and is not text.</summary>
    private static bool TryReadText(SecsItem item, out string? text)
    {
        text = item.Format.IsText() && item.Count > 0 ? item.GetString().TrimEnd() : string.Empty;

        return item.Count == 0 || item.Format.IsText();
    }
}
