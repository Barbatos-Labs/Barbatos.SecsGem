// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Carriers;

/// <summary>What is wrong with a slot, or what is in it - one entry of a carrier's <c>SlotMap</c>.</summary>
/// <remarks>The six values E87 gives. A number past them is not a slot state and is refused, never cast.</remarks>
public enum CarrierSlotState : byte
{
    /// <summary>Nobody has looked.</summary>
    Undefined = 0,

    /// <summary>Nothing in it.</summary>
    Empty = 1,

    /// <summary>Something in it, by a machine or a host that cannot say how it sits.</summary>
    NotEmpty = 2,

    /// <summary>One substrate, where it should be.</summary>
    CorrectlyOccupied = 3,

    /// <summary>Two substrates in one slot.</summary>
    DoubleSlotted = 4,

    /// <summary>One substrate across two slots.</summary>
    CrossSlotted = 5,
}

/// <summary>Why a carrier waits for the host, or was refused - the <c>Reason</c> E87 reports with it.</summary>
/// <remarks>
/// <para>
/// Nought to three are what a slot map waits for, with <see cref="CarrierTransition.SlotMapNotReadToWaitingForHost"/>.
/// Two and four go with <see cref="CarrierTransition.IdNotReadToWaitingForHost"/>, and five with the two
/// that end in a refusal.
/// </para>
/// <para>
/// One manufacturer's manual has all of these, and another the first four. The first has a six as well,
/// for a machine that cancels a carrier by itself because its name is taken. This one refuses the
/// reading instead: see <see cref="CarrierManager.DuplicateCarrierId"/>.
/// </para>
/// </remarks>
public enum CarrierReason : byte
{
    /// <summary>The host gave no map to compare it with.</summary>
    VerificationNeeded = 0,

    /// <summary>It is not the map the host gave.</summary>
    VerificationByEquipmentUnsuccessful = 1,

    /// <summary>The machine could not read it: the slot map, or the label.</summary>
    ReadFail = 2,

    /// <summary>A substrate is not where it should be: double or cross slotted.</summary>
    ImproperSubstratePosition = 3,

    /// <summary>It is on a port that was bound to another carrier.</summary>
    WrongPort = 4,

    /// <summary>The host said <c>CancelCarrier</c>.</summary>
    CancelledByHost = 5,
}

/// <summary>What the host says is in one slot - one entry of <c>ContentMap</c>.</summary>
public sealed class CarrierContent
{
    /// <summary>Says what is in a slot.</summary>
    /// <param name="lotId"><c>LotID</c>. Empty for a slot with nothing in it, or with a lot nobody named.</param>
    /// <param name="substrateId"><c>SubstrateID</c>. Empty where it is not known.</param>
    /// <exception cref="ArgumentNullException">Either is <see langword="null"/>.</exception>
    public CarrierContent(string lotId, string substrateId)
    {
        ArgumentNullException.ThrowIfNull(lotId);
        ArgumentNullException.ThrowIfNull(substrateId);

        LotId = lotId;
        SubstrateId = substrateId;
    }

    /// <summary>Gets <c>LotID</c>. May be empty.</summary>
    public string LotId { get; }

    /// <summary>Gets <c>SubstrateID</c>. May be empty.</summary>
    public string SubstrateId { get; }

    /// <summary>Returns the lot and the substrate.</summary>
    /// <returns>For example <c>LOT-7/W03</c>.</returns>
    public override string ToString() => $"{LotId}/{SubstrateId}";
}

/// <summary>
/// What a host may say about a carrier with an action - the <c>CATTRID</c> and <c>CATTRDATA</c> pairs of
/// S3F17.
/// </summary>
/// <remarks>
/// <para>
/// Five attributes, and <see langword="null"/> is "not said". Whatever is given here is what the machine
/// checks the carrier against: a <see cref="SlotMap"/> it later reads the same is agreed without asking
/// again.
/// </para>
/// <para>
/// Both maps have an entry for every slot, so their length is the capacity: the one given here, or
/// <see cref="Carrier.DefaultCapacity"/> when none is.
/// </para>
/// </remarks>
public sealed class CarrierProperties
{
    /// <summary>Gets how many slots the carrier has - <c>Capacity</c>.</summary>
    public byte? Capacity { get; init; }

    /// <summary>Gets how many substrates are in it - <c>SubstrateCount</c>.</summary>
    public byte? SubstrateCount { get; init; }

    /// <summary>Gets what is in each slot by name - <c>ContentMap</c>.</summary>
    public IReadOnlyList<CarrierContent>? ContentMap { get; init; }

    /// <summary>Gets the state of each slot - <c>SlotMap</c>.</summary>
    public IReadOnlyList<CarrierSlotState>? SlotMap { get; init; }

    /// <summary>Gets what the carrier is for, in the fab's own words - <c>Usage</c>.</summary>
    public string? Usage { get; init; }
}
