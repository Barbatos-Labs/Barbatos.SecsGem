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

    private static readonly string[] SubstrateAttributeNames =
    [
        "SubstState",
        "SubstProcState",
        "SubstLocID",
        "SubstSource",
        "SubstDestination",
        "SubstHistory",
        "LotID",
        "SubstType",
        "SubstUsage",
        "AcquiredID",
    ];

    private static readonly string[] LocationAttributeNames =
    [
        "SubstLocState",
        "SubstID",
    ];

    private static readonly string[] SettableNames =
    [
        "LotID",
        "SubstType",
        "SubstUsage",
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
                => Collect(attributes, attribute => attribute is "SubstHistory"
                    ? History(substrate)
                    : SubstrateAttribute(substrate, attribute)),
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
        // E90 calls the transport state the substrate state, and this package calls it what E90
        // calls it on the wire while naming it for what it is in code.
        "SubstState" => SecsItem.U1((byte)substrate.TransportState),
        "SubstProcState" => SecsItem.U1((byte)substrate.ProcessingState),
        "SubstLocID" => SecsItem.A(substrate.LocationId),
        "SubstSource" => SecsItem.A(substrate.SourceLocationId),
        "SubstDestination" => SecsItem.A(substrate.DestinationLocationId),
        "LotID" => SecsItem.A(substrate.LotId),

        // Nought is a wafer and nought is product, so what nobody said is an empty item and not a zero.
        "SubstType" => substrate.Kind is { } kind ? SecsItem.U1((byte)kind) : SecsItem.U1(),
        "SubstUsage" => substrate.Usage is { } usage ? SecsItem.U1((byte)usage) : SecsItem.U1(),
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

    /// <summary>Reads one code, or <see langword="null"/> when there is none to read.</summary>
    private static byte? Code(SecsItem item)
        => ServiceReplyItems.TryReadUnsigned(item, byte.MaxValue, out var code) ? (byte)code : null;

    /// <summary>Reads text that may be empty, refusing an item that is there and is not text.</summary>
    private static bool TryReadText(SecsItem item, out string? text)
    {
        text = item.Format.IsText() && item.Count > 0 ? item.GetString().TrimEnd() : string.Empty;

        return item.Count == 0 || item.Format.IsText();
    }
}
