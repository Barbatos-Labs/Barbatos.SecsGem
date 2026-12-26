// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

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
/// machine to do something - a remote command, a process job - not by assigning
/// <c>SubstrateProcessingState</c> over S14F3, which would mark a wafer processed without
/// processing it. The settable attributes are the labels a host owns: <c>LotID</c>,
/// <c>SubstrateUsage</c>, <c>SubstrateType</c>, <c>SubstrateDestinationLocID</c> and
/// <c>AcquiredID</c>, and the destination goes through the tracker so a location that does not
/// exist is refused rather than stored.
/// </para>
/// <para>
/// The attribute names are spelled the way E90 spells them, and a host discovers them with S14F7
/// rather than assuming them.
/// </para>
/// </remarks>
public sealed class SubstrateObjectProvider : IObjectProvider
{
    /// <summary>The object type a substrate is - E90's own name for it.</summary>
    public const string SubstrateType = "Substrate";

    /// <summary>The object type a substrate location is.</summary>
    public const string SubstrateLocationType = "SubstrateLocation";

    private static readonly string[] SubstrateAttributeNames =
    [
        "SubstrateID",
        "SubstrateState",
        "SubstrateProcessingState",
        "SubstrateLocID",
        "SubstrateSourceLocID",
        "SubstrateDestinationLocID",
        "SlotID",
        "LotID",
        "SubstrateUsage",
        "SubstrateType",
        "AcquiredID",
    ];

    private static readonly string[] LocationAttributeNames =
    [
        "SubstrateLocID",
        "SubstrateLocState",
        "SubstrateID",
    ];

    private static readonly string[] SettableNames =
    [
        "LotID",
        "SubstrateUsage",
        "SubstrateType",
        "SubstrateDestinationLocID",
        "AcquiredID",
    ];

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

        return ValueTask.FromResult<IReadOnlyList<string>>([SubstrateType, SubstrateLocationType]);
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
            foreach (var location in _tracker.Locations)
            {
                instances.Add(location.LocationId);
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
                => Collect(attributes, attribute => SubstrateAttribute(substrate, attribute)),
            SubstrateLocationType when _tracker.FindLocation(name.ObjectId) is { } location
                => Collect(attributes, attribute => LocationAttribute(location, attribute)),
            _ => null,
        });
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A location has nothing a host may set: its occupancy follows the substrates, and its name is its name.
    /// </remarks>
    public ValueTask<IReadOnlyList<ServiceError>> WriteAsync(
        ObjectName name,
        IReadOnlyList<ObjectAttribute> attributes,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult(name.ObjectType == SubstrateLocationType
            ? ObjectErrors.NotSettable(name.ObjectType, attributes, LocationAttributeNames, settable: [])
            : Write(name.ObjectId, attributes));
    }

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

    private static SecsItem? SubstrateAttribute(Substrate substrate, string name) => name switch
    {
        "SubstrateID" => SecsItem.A(substrate.SubstrateId),

        // E90 calls the transport state the substrate state, and this package calls it what E90
        // calls it on the wire while naming it for what it is in code.
        "SubstrateState" => SecsItem.A(substrate.TransportState.ToString()),
        "SubstrateProcessingState" => SecsItem.A(substrate.ProcessingState.ToString()),
        "SubstrateLocID" => SecsItem.A(substrate.LocationId),
        "SubstrateSourceLocID" => SecsItem.A(substrate.SourceLocationId),
        "SubstrateDestinationLocID" => SecsItem.A(substrate.DestinationLocationId),
        "SlotID" => SecsItem.U1(substrate.SlotId),
        "LotID" => SecsItem.A(substrate.LotId),
        "SubstrateUsage" => SecsItem.A(substrate.Usage),
        "SubstrateType" => SecsItem.A(substrate.SubstrateType),
        "AcquiredID" => SecsItem.A(substrate.AcquiredId),
        _ => null,
    };

    private static SecsItem? LocationAttribute(SubstrateLocation location, string name) => name switch
    {
        "SubstrateLocID" => SecsItem.A(location.LocationId),
        "SubstrateLocState" => SecsItem.A(location.State.ToString()),
        "SubstrateID" => SecsItem.A(location.SubstrateId ?? string.Empty),
        _ => null,
    };

    private IReadOnlyList<ServiceError> Write(string substrateId, IReadOnlyList<ObjectAttribute> attributes)
    {
        // Every name and every value is checked before anything is written, so a set with one thing wrong
        // changes nothing.
        if (ObjectErrors.NotSettable(SubstrateType, attributes, SubstrateAttributeNames, SettableNames) is { Count: > 0 } refused)
        {
            return refused;
        }

        string? lotId = null;
        string? usage = null;
        string? substrateType = null;
        string? destination = null;
        string? acquiredId = null;

        foreach (var attribute in attributes)
        {
            var read = attribute.Name switch
            {
                "LotID" => TryReadText(attribute.Value, out lotId),
                "SubstrateUsage" => TryReadText(attribute.Value, out usage),
                "SubstrateType" => TryReadText(attribute.Value, out substrateType),
                "SubstrateDestinationLocID" => TryReadText(attribute.Value, out destination),
                _ => TryReadText(attribute.Value, out acquiredId),
            };

            if (!read)
            {
                return [ObjectErrors.InvalidValue(attribute.Name)];
            }
        }

        // Through the tracker rather than onto the field, so a destination that names no declared location is
        // refused here as anywhere else - and in one call, so it leaves the labels beside it alone too.
        var result = _tracker.Describe(substrateId, lotId, usage, substrateType, destination, acquiredId);

        return result.IsAccepted ? [] : [new ServiceError(ServiceErrorCodes.InvalidAttributeValue, result.Reason)];
    }

    /// <summary>Reads text that may be empty, refusing an item that is there and is not text.</summary>
    private static bool TryReadText(SecsItem item, out string? text)
    {
        text = item.Format.IsText() && item.Count > 0 ? item.GetString().TrimEnd() : string.Empty;

        return item.Count == 0 || item.Format.IsText();
    }
}
