// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Carriers;

/// <summary>
/// A carrier, as E87 models one.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Every state here is read-only from outside.</strong> That is the point of the type: the
/// setters are internal, so the only way a carrier changes state is through
/// <see cref="CarrierManager"/>, which is where E87's rules about what may follow what are
/// written.
/// </para>
/// <para>
/// A carrier begins when a host names it - a bind or a notification - or when the machine reads a label
/// nobody announced, and it ends when it leaves the machine or the host takes it back. One that comes
/// again later is a new carrier with the same name.
/// </para>
/// </remarks>
public sealed class Carrier
{
    /// <summary>How many slots a carrier has when nobody has said - 25, a full FOUP.</summary>
    public const byte DefaultCapacity = 25;

    internal Carrier(string carrierId) => CarrierId = carrierId;

    /// <summary>Gets what the carrier is called - <c>CARRIERID</c>, and the object's <c>ObjID</c>.</summary>
    public string CarrierId { get; }

    /// <summary>Gets whether the identifier has been read, and whether it is believed.</summary>
    public CarrierIdStatus IdStatus { get; internal set; }

    /// <summary>Gets whether the slot map has been read, and whether it is believed.</summary>
    public CarrierSlotMapStatus SlotMapStatus { get; internal set; }

    /// <summary>Gets why the slot map waits for the host, or <see langword="null"/> when it never has.</summary>
    public CarrierSlotMapReason? SlotMapReason { get; internal set; }

    /// <summary>Gets how far through the carrier the equipment has got.</summary>
    public CarrierAccessStatus AccessStatus { get; internal set; }

    /// <summary>Gets which load port it is on, or <see langword="null"/> when it is not on one.</summary>
    /// <remarks>
    /// <see langword="null"/> for a carrier that is only expected: a bound port has the carrier's name in
    /// <see cref="LoadPort.AssociatedCarrierId"/> before there is anything on it.
    /// </remarks>
    public byte? PortId { get; internal set; }

    /// <summary>Gets where in the machine it is - <c>LocationID</c>. Empty when it is nowhere in it.</summary>
    /// <remarks>
    /// The <see cref="LoadPort.LocationId"/> of the port it is on, or the
    /// <see cref="CarrierStorageLocation.LocationId"/> it is stored in. A carrier is in one place.
    /// </remarks>
    public string LocationId { get; internal set; } = string.Empty;

    /// <summary>Gets the state of each slot. Empty when nobody has said and nobody has looked.</summary>
    /// <remarks>
    /// The host's own map until the machine reads one, and what the machine read from then on.
    /// <see cref="SlotMapStatus"/> says which.
    /// </remarks>
    public IReadOnlyList<CarrierSlotState> SlotMap { get; internal set; } = [];

    /// <summary>Gets what the host said is in each slot. Empty when it said nothing.</summary>
    public IReadOnlyList<CarrierContent> ContentMap { get; internal set; } = [];

    /// <summary>Gets how many slots the carrier has.</summary>
    public byte Capacity { get; internal set; } = DefaultCapacity;

    /// <summary>Gets how many substrates are in it, by the host's word or by the slot map.</summary>
    public byte SubstrateCount { get; internal set; }

    /// <summary>Gets what the carrier is for, in the fab's own words.</summary>
    public string Usage { get; internal set; } = string.Empty;

    /// <summary>Gets a value indicating whether both verifications have been settled in the carrier's favour.</summary>
    /// <remarks>
    /// The one derived property worth having: a carrier is not accessed until its identifier and its
    /// slot map are both agreed, and an application that has to write that condition out itself will
    /// eventually write it with an <c>or</c>.
    /// </remarks>
    public bool IsVerified
        => IdStatus is CarrierIdStatus.IdVerificationOk
            && SlotMapStatus is CarrierSlotMapStatus.SlotMapVerificationOk;
}

/// <summary>
/// A load port, as E87 models one.
/// </summary>
/// <remarks>
/// Four of E87's state machines live on a port rather than on a carrier. As with
/// <see cref="Carrier"/>, every state is read-only from outside and changes only through
/// <see cref="CarrierManager"/>.
/// </remarks>
public sealed class LoadPort
{
    internal LoadPort(byte portId, string locationId)
    {
        PortId = portId;
        LocationId = locationId;
    }

    /// <summary>Gets which port this is - <c>PTN</c>.</summary>
    public byte PortId { get; }

    /// <summary>Gets what the port is called as a place - <c>LOCID</c>, for example <c>LP1</c>.</summary>
    public string LocationId { get; }

    /// <summary>Gets what the port is ready to do.</summary>
    public PortTransferState TransferState { get; internal set; } = PortTransferState.OutOfService;

    /// <summary>Gets who drives it.</summary>
    public PortAccessMode AccessMode { get; internal set; } = PortAccessMode.Manual;

    /// <summary>Gets whether a carrier belongs to it.</summary>
    /// <remarks>Not whether one is there: a bound port is associated before its carrier arrives, and a port holding a carrier whose label nobody could read is not.</remarks>
    public PortAssociationState AssociationState { get; internal set; } = PortAssociationState.NotAssociated;

    /// <summary>Gets whether it is held for a carrier that has not arrived.</summary>
    public PortReservationState ReservationState { get; internal set; } = PortReservationState.NotReserved;

    /// <summary>Gets the carrier that belongs to it, or <see langword="null"/>.</summary>
    public string? AssociatedCarrierId { get; internal set; }

    /// <summary>Gets a value indicating whether there is a carrier on it, named or not.</summary>
    public bool IsOccupied { get; internal set; }

    /// <summary>Gets a value indicating whether the port is in service at all.</summary>
    public bool IsInService => TransferState is not PortTransferState.OutOfService;
}

/// <summary>
/// A place inside the equipment where a carrier may sit - E87's internal buffer.
/// </summary>
/// <remarks>
/// A machine that has one of these can be asked to move carriers out of its buffer and into it, with
/// <c>CarrierOut</c> and <c>CarrierIn</c>. A machine that has none works on a carrier where it was put
/// down, and refuses both.
/// </remarks>
public sealed class CarrierStorageLocation
{
    internal CarrierStorageLocation(string locationId) => LocationId = locationId;

    /// <summary>Gets what the location is called - <c>LOCID</c>.</summary>
    public string LocationId { get; }

    /// <summary>Gets the carrier in it, or <see langword="null"/> when it is empty.</summary>
    public string? CarrierId { get; internal set; }

    /// <summary>Gets a value indicating whether there is a carrier in it.</summary>
    public bool IsOccupied => CarrierId is not null;

    /// <summary>Returns the location and what is in it.</summary>
    /// <returns>For example <c>BUFFER-3 (CAR-001)</c>.</returns>
    public override string ToString() => CarrierId is null ? LocationId : $"{LocationId} ({CarrierId})";
}

/// <summary>A carrier began or ended - E87.</summary>
/// <remarks>
/// It begins <see cref="CarrierIdStatus.IdNotRead"/> when it was announced, and in the state the reading
/// or the host's decision gave it when it was not. Neither is a
/// <see cref="CarrierManager.CarrierStateChanged"/>, because there is no state it came from.
/// </remarks>
public sealed class CarrierEventArgs : EventArgs
{
    /// <summary>Gets the carrier.</summary>
    public required Carrier Carrier { get; init; }
}

/// <summary>The host asked for something the machine has to do, or be told of.</summary>
/// <remarks>
/// <para>
/// Raised for every carrier action that was accepted, after the states have moved. For most there is
/// nothing left to do. For <c>CarrierOut</c>, <c>CarrierIn</c>, <c>CarrierRelease</c>,
/// <c>CancelCarrier</c> and <c>CancelCarrierAtPort</c> there is: something has to move, and the host was
/// told that it would.
/// </para>
/// <para>
/// S3F19 raises one of these for each carrier it takes out of the queue, as a <c>CancelCarrierOut</c>.
/// </para>
/// </remarks>
public sealed class CarrierActionEventArgs : EventArgs
{
    /// <summary>Gets what was asked for. See <see cref="CarrierActions"/>.</summary>
    public required string Action { get; init; }

    /// <summary>Gets which carrier, or an empty string when the action was about a port whose carrier has no name.</summary>
    public required string CarrierId { get; init; }

    /// <summary>Gets which port, or <see langword="null"/> when the action has none.</summary>
    public required byte? PortId { get; init; }
}

/// <summary>A carrier changed state - E87.</summary>
/// <remarks>
/// <para>
/// E87 defines collection events for these changes, and this is where they come out. What it does
/// not do is publish them: a collection event needs a <c>CEID</c>, a <c>CEID</c> belongs to the
/// equipment that defines it, and this package has no way of knowing which number a machine gave
/// to "carrier identifier read". So an application wires these to its own
/// <c>TriggerEventAsync</c>, which is five lines and keeps this package off the GEM layer.
/// </para>
/// <para>
/// The carrier is live rather than a snapshot - it is the same object the manager holds - so a
/// handler reading it sees the state it has now, which during a burst of transitions may already
/// be past the one that raised this event. The two state properties here are the transition
/// itself, and they do not change.
/// </para>
/// </remarks>
public sealed class CarrierStateChangedEventArgs : EventArgs
{
    /// <summary>The carrier.</summary>
    public required Carrier Carrier { get; init; }

    /// <summary>Which of the carrier's state machines moved.</summary>
    public required CarrierStateMachine StateMachine { get; init; }

    /// <summary>What it was.</summary>
    public required int Previous { get; init; }

    /// <summary>What it is.</summary>
    public required int Current { get; init; }
}

/// <summary>A load port changed state - E87.</summary>
public sealed class PortStateChangedEventArgs : EventArgs
{
    /// <summary>The port.</summary>
    public required LoadPort Port { get; init; }

    /// <summary>Which of the port's state machines moved.</summary>
    public required PortStateMachine StateMachine { get; init; }

    /// <summary>What it was.</summary>
    public required int Previous { get; init; }

    /// <summary>What it is.</summary>
    public required int Current { get; init; }
}

/// <summary>Which of a carrier's state machines an event is about.</summary>
/// <remarks>
/// The states themselves come back as <see cref="int"/> on the event arguments, because three
/// different enums cannot share one property. Cast to the enum this names:
/// <see cref="CarrierIdStatus"/>, <see cref="CarrierSlotMapStatus"/> or
/// <see cref="CarrierAccessStatus"/>.
/// </remarks>
public enum CarrierStateMachine
{
    /// <summary>The states are <see cref="CarrierIdStatus"/>.</summary>
    IdStatus = 0,

    /// <summary>The states are <see cref="CarrierSlotMapStatus"/>.</summary>
    SlotMapStatus = 1,

    /// <summary>The states are <see cref="CarrierAccessStatus"/>.</summary>
    AccessStatus = 2,
}

/// <summary>Which of a load port's state machines an event is about.</summary>
/// <remarks>
/// Cast the states on the event arguments to the enum this names:
/// <see cref="PortTransferState"/>, <see cref="PortAccessMode"/>,
/// <see cref="PortAssociationState"/> or <see cref="PortReservationState"/>.
/// </remarks>
public enum PortStateMachine
{
    /// <summary>The states are <see cref="PortTransferState"/>.</summary>
    TransferState = 0,

    /// <summary>The states are <see cref="PortAccessMode"/>.</summary>
    AccessMode = 1,

    /// <summary>The states are <see cref="PortAssociationState"/>.</summary>
    AssociationState = 2,

    /// <summary>The states are <see cref="PortReservationState"/>.</summary>
    ReservationState = 3,
}
