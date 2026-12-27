// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Carriers;

/// <summary>
/// One carrier, as something that can be written down and read back.
/// </summary>
/// <remarks>
/// <para>
/// A faithful record: every state a <see cref="Carrier"/> had when it was captured, including the
/// ones <see cref="CarrierManager.Restore(CarrierManagerSnapshot)"/> will refuse to claim again. That is on purpose. The
/// file says what was true; the library decides what a restarted machine is entitled to say it
/// knows, and keeping those two apart is what makes the second one testable.
/// </para>
/// <para>
/// Plain properties with <c>init</c> accessors and no constructor, so
/// <c>System.Text.Json</c> - or whatever the application already stores things with - round-trips
/// it without this package taking a dependency on a serializer.
/// </para>
/// </remarks>
public sealed class CarrierSnapshot
{
    /// <summary>Gets what the carrier is called.</summary>
    public required string CarrierId { get; init; }

    /// <summary>Gets whether its identifier had been read and believed.</summary>
    /// <remarks>Recorded, and not restored.</remarks>
    public CarrierIdStatus IdStatus { get; init; }

    /// <summary>Gets whether its slot map had been read and believed.</summary>
    /// <remarks>Recorded, and not restored. It says whose map <see cref="SlotMap"/> is.</remarks>
    public CarrierSlotMapStatus SlotMapStatus { get; init; }

    /// <summary>Gets how far through it the equipment had got.</summary>
    public CarrierAccessStatus AccessStatus { get; init; }

    /// <summary>Gets where it was. Empty when it was nowhere in the machine.</summary>
    /// <remarks>Recorded, and not restored: where a box is sitting is something a machine senses.</remarks>
    public string LocationId { get; init; } = string.Empty;

    /// <summary>Gets the state of each slot.</summary>
    /// <remarks>Restored when it was the host's, and not when the machine had read it.</remarks>
    public IReadOnlyList<CarrierSlotState> SlotMap { get; init; } = [];

    /// <summary>Gets what the host said is in each slot.</summary>
    public IReadOnlyList<CarrierContentSnapshot> ContentMap { get; init; } = [];

    /// <summary>Gets how many slots it has.</summary>
    public byte Capacity { get; init; }

    /// <summary>Gets how many substrates were in it.</summary>
    /// <remarks>Restored with <see cref="SlotMap"/>, or not.</remarks>
    public byte SubstrateCount { get; init; }

    /// <summary>Gets what it is for.</summary>
    public string Usage { get; init; } = string.Empty;
}

/// <summary>One entry of a content map, as something that can be written down and read back.</summary>
public sealed class CarrierContentSnapshot
{
    /// <summary>Gets the lot.</summary>
    public string LotId { get; init; } = string.Empty;

    /// <summary>Gets the substrate.</summary>
    public string SubstrateId { get; init; } = string.Empty;
}

/// <summary>One carrier the host wanted out of the buffer, as something that can be written down and read back.</summary>
public sealed class CarrierOutSnapshot
{
    /// <summary>Gets which carrier.</summary>
    public required string CarrierId { get; init; }

    /// <summary>Gets which port, or <see langword="null"/> when the host left it to the machine.</summary>
    public byte? PortId { get; init; }
}

/// <summary>One load port, as something that can be written down and read back.</summary>
/// <remarks>As with <see cref="CarrierSnapshot"/>, a faithful record rather than a filtered one.</remarks>
public sealed class LoadPortSnapshot
{
    /// <summary>Gets which port.</summary>
    public required byte PortId { get; init; }

    /// <summary>Gets what it was ready to do.</summary>
    /// <remarks>
    /// Only whether it was in service is restored. Whether a transfer may happen this second is not
    /// something a machine that has just started knows.
    /// </remarks>
    public PortTransferState TransferState { get; init; }

    /// <summary>Gets who drives it.</summary>
    public PortAccessMode AccessMode { get; init; }

    /// <summary>Gets whether a carrier belonged to it.</summary>
    /// <remarks>Restored when the carrier was bound and had not arrived, and not when it was there.</remarks>
    public PortAssociationState AssociationState { get; init; }

    /// <summary>Gets whether it was held for a carrier.</summary>
    public PortReservationState ReservationState { get; init; }

    /// <summary>Gets the carrier that belonged to it.</summary>
    /// <remarks>Restored with <see cref="AssociationState"/>, or not.</remarks>
    public string? AssociatedCarrierId { get; init; }

    /// <summary>Gets whether there was a carrier on it.</summary>
    /// <remarks>Recorded, and not restored.</remarks>
    public bool IsOccupied { get; init; }

    /// <summary>Gets whether a carrier was on its way onto it, or off it.</summary>
    /// <remarks>Recorded, and not restored: a transfer that was interrupted is over.</remarks>
    public bool IsTransferring { get; init; }

    /// <summary>Gets whether the reader of its labels worked.</summary>
    /// <remarks>Recorded, and not restored: a machine that has just started tries it.</remarks>
    public bool IsIdReaderAvailable { get; init; } = true;
}

/// <summary>
/// Everything <see cref="CarrierManager"/> holds, as one value.
/// </summary>
/// <remarks>
/// Written by <see cref="CarrierManager.Capture"/> and read by
/// <see cref="CarrierManager.Restore(CarrierManagerSnapshot)"/>. What an application does with it in between - a file, a
/// row, a key in a cache - is its own business, and this package has no opinion and no
/// dependency on one.
/// </remarks>
public sealed class CarrierManagerSnapshot
{
    /// <summary>The load ports, ordered by number.</summary>
    public IReadOnlyList<LoadPortSnapshot> Ports { get; init; } = [];

    /// <summary>The carriers.</summary>
    public IReadOnlyList<CarrierSnapshot> Carriers { get; init; } = [];

    /// <summary>The carriers the host wanted out of the buffer, in the order it asked.</summary>
    public IReadOnlyList<CarrierOutSnapshot> CarrierOutQueue { get; init; } = [];
}

/// <summary>
/// What came back from a snapshot, and what a restarted machine was not allowed to claim.
/// </summary>
/// <remarks>
/// The second list is the useful one, and the reason this is a report rather than a
/// <see langword="void"/>. A machine that reboots mid-lot has to tell a host something, and
/// "CAR-001 was in access, so it comes back stopped" is the sentence somebody acts on.
/// </remarks>
public sealed class CarrierRestoreReport
{
    /// <summary>Whether the snapshot was applied at all.</summary>
    /// <remarks>
    /// <see langword="false"/> only when nothing was attempted - a manager that already has
    /// carriers. Per-item adjustments do not make a restore a failure; that is what
    /// <see cref="Adjusted"/> is for.
    /// </remarks>
    public required bool IsAccepted { get; init; }

    /// <summary>Why nothing was attempted. Empty when something was.</summary>
    public string Reason { get; init; } = string.Empty;

    /// <summary>The carriers and ports that came back, named.</summary>
    public IReadOnlyList<string> Restored { get; init; } = [];

    /// <summary>What was not restored as recorded, and why.</summary>
    /// <remarks>
    /// Keyed by carrier identifier or by <c>port 1</c>. Every entry is a rule in
    /// <see cref="CarrierManager.Restore(CarrierManagerSnapshot)"/> doing its job, not a problem with the snapshot.
    /// </remarks>
    public IReadOnlyDictionary<string, string> Adjusted { get; init; }
        = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Gets how many carriers and ports came back.</summary>
    public int Count => Restored.Count;

    internal static CarrierRestoreReport Denied(string reason)
        => new() { IsAccepted = false, Reason = reason };
}
