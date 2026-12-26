// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.Carriers;

/// <summary>
/// E87's carriers as stream 14 objects, and the machine's load ports and buffer beside them.
/// </summary>
/// <remarks>
/// <para>
/// This is how a host asks what a carrier is now: its slot map, its three states, where it is. A state is
/// its number, as E87 gives it, and the slot map is a list with one number for each slot.
/// </para>
/// <para>
/// <strong>Nothing here is writable.</strong> What a host says about a carrier goes with S3F17, and what it
/// wants of a port with S3F25 and S3F27, where a refusal can say why. Setting a state over stream 14 would
/// go around every rule in <see cref="CarrierManager"/>, so each attribute is refused as read-only.
/// </para>
/// <para>
/// <strong>The carrier is the standard's object, and the other two are this library's.</strong> E87 reports
/// a port with status variables and has no object for it. A host that does not know this library will not
/// ask for one; one that asks for the types there are finds them.
/// </para>
/// </remarks>
public sealed class CarrierObjectProvider : IObjectProvider
{
    /// <summary>The object type a carrier is - E87's own name for it.</summary>
    public const string CarrierType = "Carrier";

    /// <summary>The object type a load port is.</summary>
    public const string LoadPortType = "LoadPort";

    /// <summary>The object type a place in the buffer is. Offered only by a machine that has one.</summary>
    public const string StorageLocationType = "StorageLocation";

    private static readonly string[] CarrierAttributeNames =
    [
        CarrierCodec.Capacity,
        CarrierCodec.SubstrateCount,
        CarrierCodec.ContentMap,
        CarrierCodec.SlotMap,
        CarrierCodec.Usage,
        "CarrierIDStatus",
        "CarrierAccessingStatus",
        "SlotMapStatus",
        "LocationID",
        "Reason",
    ];

    private static readonly string[] PortAttributeNames =
    [
        "PTN",
        "LocationID",
        "CarrierID",
        "PortTransferState",
        "AccessMode",
        "PortAssociationState",
        "LoadPortReservationState",
    ];

    private static readonly string[] StorageAttributeNames =
    [
        "LocationID",
        "CarrierID",
    ];

    private readonly CarrierManager _manager;

    /// <summary>Exposes a manager's carriers and ports as objects.</summary>
    /// <param name="manager">The state machines.</param>
    /// <exception cref="ArgumentNullException"><paramref name="manager"/> is <see langword="null"/>.</exception>
    public CarrierObjectProvider(CarrierManager manager)
        => _manager = manager ?? throw new ArgumentNullException(nameof(manager));

    /// <summary>What a load port is called as an object: the type and the number.</summary>
    /// <param name="portId">The port.</param>
    /// <returns>For example <c>LoadPort1</c>.</returns>
    /// <remarks>A bare number would collide with a carrier called "1".</remarks>
    public static string PortSpecification(byte portId)
        => LoadPortType + portId.ToString(CultureInfo.InvariantCulture);

    /// <summary>What a place in the buffer is called as an object: the type, a colon and its name.</summary>
    /// <param name="locationId">The place.</param>
    /// <returns>For example <c>StorageLocation:BUFFER-3</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="locationId"/> is <see langword="null"/>.</exception>
    /// <remarks>A bare name would collide with a carrier that has the same one.</remarks>
    public static string StorageSpecification(string locationId)
    {
        ArgumentNullException.ThrowIfNull(locationId);

        return $"{StorageLocationType}:{locationId}";
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<string>> GetObjectTypesAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult<IReadOnlyList<string>>(_manager.StorageLocations.Count > 0
            ? [CarrierType, LoadPortType, StorageLocationType]
            : [CarrierType, LoadPortType]);
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<string>> GetInstancesAsync(string objectType, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(objectType);
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult<IReadOnlyList<string>>(objectType switch
        {
            CarrierType => [.. _manager.Carriers.Select(static carrier => carrier.CarrierId)],
            LoadPortType => [.. _manager.Ports.Select(static port => PortSpecification(port.PortId))],
            StorageLocationType => [.. _manager.StorageLocations.Select(static place => StorageSpecification(place.LocationId))],
            _ => [],
        });
    }

    /// <inheritdoc/>
    public ValueTask<IReadOnlyList<string>> GetAttributeNamesAsync(string objectType, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(objectType);
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult<IReadOnlyList<string>>(objectType switch
        {
            CarrierType => CarrierAttributeNames,
            LoadPortType => PortAttributeNames,
            StorageLocationType => StorageAttributeNames,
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

        return ValueTask.FromResult(Reader(name) is { } read ? Collect(attributes, read) : null);
    }

    private Func<string, SecsItem?>? Reader(ObjectName name)
    {
        switch (name.ObjectType)
        {
            case CarrierType when _manager.FindCarrier(name.ObjectId) is { } carrier:
                return attribute => Read(carrier, attribute);

            case LoadPortType when _manager.Ports.FirstOrDefault(port => PortSpecification(port.PortId) == name.ObjectId) is { } port:
                return attribute => Read(port, attribute);

            case StorageLocationType when _manager.StorageLocations
                .FirstOrDefault(place => StorageSpecification(place.LocationId) == name.ObjectId) is { } place:
                return attribute => Read(place, attribute);

            default:
                return null;
        }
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

    private static SecsItem? Read(Carrier carrier, string name) => name switch
    {
        CarrierCodec.Capacity => SecsItem.U1(carrier.Capacity),
        CarrierCodec.SubstrateCount => SecsItem.U1(carrier.SubstrateCount),
        CarrierCodec.ContentMap => CarrierCodec.ContentMapItem(carrier.ContentMap),
        CarrierCodec.SlotMap => CarrierCodec.SlotMapItem(carrier.SlotMap),
        CarrierCodec.Usage => SecsItem.A(carrier.Usage),
        "CarrierIDStatus" => SecsItem.U1((byte)carrier.IdStatus),
        "CarrierAccessingStatus" => SecsItem.U1((byte)carrier.AccessStatus),
        "SlotMapStatus" => SecsItem.U1((byte)carrier.SlotMapStatus),
        "LocationID" => SecsItem.A(carrier.LocationId),

        // Nought is a reason, so a map that never waited has an empty item and not a zero.
        "Reason" => carrier.SlotMapReason is { } reason ? SecsItem.U1((byte)reason) : SecsItem.U1(),
        _ => null,
    };

    private static SecsItem? Read(LoadPort port, string name) => name switch
    {
        "PTN" => SecsItem.U1(port.PortId),
        "LocationID" => SecsItem.A(port.LocationId),
        "CarrierID" => SecsItem.A(port.AssociatedCarrierId ?? string.Empty),
        "PortTransferState" => SecsItem.U1((byte)port.TransferState),
        "AccessMode" => SecsItem.U1((byte)port.AccessMode),
        "PortAssociationState" => SecsItem.U1((byte)port.AssociationState),
        "LoadPortReservationState" => SecsItem.U1((byte)port.ReservationState),
        _ => null,
    };

    private static SecsItem? Read(CarrierStorageLocation place, string name) => name switch
    {
        "LocationID" => SecsItem.A(place.LocationId),
        "CarrierID" => SecsItem.A(place.CarrierId ?? string.Empty),
        _ => null,
    };
}
