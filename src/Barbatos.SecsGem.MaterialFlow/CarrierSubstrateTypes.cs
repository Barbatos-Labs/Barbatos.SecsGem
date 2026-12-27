// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGem.Carriers;
using Barbatos.SecsGem.Substrates;

namespace Barbatos.SecsGem.MaterialFlow;

/// <summary>
/// How a carrier's slot map becomes substrates: one convention, written down where it can be
/// replaced.
/// </summary>
/// <remarks>
/// <para>
/// E87 says what the machine read off a carrier. E90 says what the machine is tracking. Neither
/// says how one becomes the other - not the names, not which slot states mean a wafer, not
/// whether a wafer goes back where it came from. The E87 and E90 packages say so and leave the
/// join to the application, which is correct and is also a loop every application then writes.
/// </para>
/// <para>
/// This class is that loop's decisions, each one a property rather than a line of code somebody
/// has to read: the defaults are what this repository's own sample used, and a fab that names its
/// slots differently sets two delegates instead of rewriting the loop.
/// </para>
/// </remarks>
public sealed class CarrierSubstrateOptions
{
    /// <summary>What a slot of a carrier is called as a substrate location.</summary>
    /// <remarks>
    /// Default: <c>CAR-001-SLOT-03</c>. E90 leaves location naming to the equipment, so this is a
    /// convention and not a rule - and the locations are declared as they are needed, because
    /// declaring a location twice is harmless.
    /// </remarks>
    public Func<string, byte, string> SlotLocationName { get; set; }
        = (carrierId, slot) => $"{carrierId}-SLOT-{slot.ToString("00", CultureInfo.InvariantCulture)}";

    /// <summary>What the substrate in a slot is called.</summary>
    /// <remarks>
    /// Default: <c>CAR-001-03</c>, whatever the host said is in the slot. A host that names every wafer in
    /// the content map is served by a delegate that reads <see cref="Carrier.ContentMap"/>. A fab that scribes its wafers reads the identifier off the
    /// wafer instead and sets it with <c>SubstrateTracker.Describe</c> as an acquired identifier -
    /// E90 keeps those two apart for a reason.
    /// </remarks>
    public Func<string, byte, string> SubstrateName { get; set; }
        = (carrierId, slot) => $"{carrierId}-{slot.ToString("00", CultureInfo.InvariantCulture)}";

    /// <summary>Whether a slot in a state is one with a substrate to track.</summary>
    /// <remarks>
    /// Default: anything but <see cref="CarrierSlotState.Undefined"/> and
    /// <see cref="CarrierSlotState.Empty"/>, which is how the E87 package counts
    /// <c>SubstrateCount</c>. A double-slotted slot is one substrate by that reading, and a cross-slotted
    /// wafer is two; a machine that goes on with either, because the host said to proceed, decides here.
    /// </remarks>
    public Func<CarrierSlotState, bool> IsOccupied { get; set; }
        = state => state is not (CarrierSlotState.Undefined or CarrierSlotState.Empty);

    /// <summary>Whether a substrate's destination is set to the slot it came out of.</summary>
    /// <remarks>
    /// <para>
    /// Default <see langword="true"/>, because a carrier in is usually the carrier out, and a host that
    /// reads <c>SubstDestination</c> is told where the wafer will be. Off, that attribute is empty, which
    /// E90 has mean the same place. A machine that sorts wafers into other carriers turns this off and sets
    /// each destination itself.
    /// </para>
    /// <para>
    /// It does not make the substrate <see cref="Barbatos.SecsGem.Substrates.SubstrateTransportState.AtDestination"/>
    /// on the spot: a destination is where it is going, and the transport state follows a move
    /// rather than a description.
    /// </para>
    /// </remarks>
    public bool ReturnsToItsOwnSlot { get; set; } = true;

    /// <summary>Whether the lot the host gave for a slot is copied onto the substrate in it.</summary>
    /// <remarks>
    /// Default <see langword="true"/>. It comes from <see cref="Carrier.ContentMap"/>, which has a lot for
    /// each slot. A carrier whose host sent none has substrates without one.
    /// </remarks>
    public bool CopiesLotId { get; set; } = true;

    /// <summary>What a carrier's usage makes its substrates for, or <see langword="null"/> to leave that unsaid.</summary>
    /// <remarks>
    /// E87's usage is a word and E90's is a number. Default: <c>PRODUCT</c>, <c>TEST</c>, <c>FILLER</c> and
    /// <c>CLEANING</c> in any case, with <c>DUMMY</c> the other word for a filler. Any other word leaves the
    /// usage unsaid, because a guess here is read by a host as a fact. A fab with words of its own sets
    /// this, and one that wants nothing copied has it answer <see langword="null"/>.
    /// </remarks>
    public Func<string, SubstrateUsage?> UsageOf { get; set; } = static usage => usage.ToUpperInvariant() switch
    {
        "PRODUCT" => SubstrateUsage.Product,
        "TEST" => SubstrateUsage.Test,
        "FILLER" or "DUMMY" => SubstrateUsage.Filler,
        "CLEANING" => SubstrateUsage.Cleaning,
        _ => null,
    };

    /// <summary>What kind of substrate these are, or <see langword="null"/> to leave that unsaid.</summary>
    /// <remarks>
    /// <see langword="null"/> by default, and deliberately not <see cref="SubstrateKind.Wafer"/>: a package
    /// that guessed would put its guess in a host's reports.
    /// </remarks>
    public SubstrateKind? SubstrateKind { get; set; }

    /// <summary>Whether a verified slot map creates the substrates by itself.</summary>
    /// <remarks>
    /// Default <see langword="true"/>, and the one trigger in E87 that is unambiguous: a map the
    /// host has agreed is a bill of materials, and nothing before that is.
    /// </remarks>
    public bool OpensWhenSlotMapVerified { get; set; } = true;

    /// <summary>Whether a carrier reaching an ending forgets its substrates.</summary>
    /// <remarks>
    /// Default <see langword="false"/>, which is the cautious way round. A finished carrier still
    /// has its records, and plenty of applications want them - a history, a report, a lot
    /// genealogy. Turn this on when nothing downstream needs them, and the substrates still have
    /// to be somewhere E90 allows forgetting from: at their destination, or lost.
    /// </remarks>
    public bool ClosesWhenCarrierFinished { get; set; }

    /// <summary>Whether a carrier that leaves the machine takes its substrates with it.</summary>
    /// <remarks>
    /// Default <see langword="true"/>. They are not in the machine any more, and the carrier may come back
    /// under the same name with other wafers in it. That goes for every wafer in its own slot, worked on or
    /// not. One that is somewhere else in the machine stays, and until it is dealt with a carrier of that
    /// name is not opened again.
    /// </remarks>
    public bool ClosesWhenCarrierRemoved { get; set; } = true;
}

/// <summary>What happened to one slot.</summary>
public sealed class CarrierSubstrateEntry
{
    /// <summary>Which slot, counting from one.</summary>
    public required byte Slot { get; init; }

    /// <summary>What the substrate is called.</summary>
    public required string SubstrateId { get; init; }

    /// <summary>Where it is, or was.</summary>
    public required string LocationId { get; init; }
}

/// <summary>What happened to a carrier's worth of substrates.</summary>
/// <remarks>
/// A list of what was done and a list of what was not, rather than one boolean: a slot the tracker
/// refused is a real event with a reason, and a carrier where twenty-four slots worked and one did
/// not is the case this type exists for.
/// </remarks>
public sealed class CarrierSubstrateResult
{
    /// <summary>Whether the carrier itself could be dealt with.</summary>
    /// <remarks>
    /// <see langword="false"/> only when nothing was attempted - no such carrier, a slot map the
    /// host has not agreed, a carrier already open. A carrier where some slots were refused is
    /// still accepted, and <see cref="Refused"/> says which.
    /// </remarks>
    public required bool IsAccepted { get; init; }

    /// <summary>Why nothing was attempted. Empty when it was.</summary>
    public string Reason { get; init; } = string.Empty;

    /// <summary>Which carrier.</summary>
    public required string CarrierId { get; init; }

    /// <summary>The substrates created, or removed.</summary>
    public IReadOnlyList<CarrierSubstrateEntry> Substrates { get; init; } = [];

    /// <summary>The slots that were refused, and why.</summary>
    /// <remarks>
    /// Keyed by slot. The reason is the tracker's own - a location already occupied, a substrate
    /// already tracked under that name, a substrate not yet at its destination - and nothing is
    /// rolled back to tidy it up: a wafer already tracked under that name is somebody else's
    /// wafer, and removing it to make room would be worse than saying so.
    /// </remarks>
    public IReadOnlyDictionary<byte, string> Refused { get; init; }
        = new Dictionary<byte, string>();

    /// <summary>Gets how many substrates were created, or removed.</summary>
    public int Count => Substrates.Count;

    internal static CarrierSubstrateResult Denied(string carrierId, string reason)
        => new() { IsAccepted = false, CarrierId = carrierId, Reason = reason };
}

/// <summary>A carrier's substrates were created, or forgotten.</summary>
public sealed class CarrierSubstrateEventArgs : EventArgs
{
    /// <summary>What happened.</summary>
    public required CarrierSubstrateResult Result { get; init; }
}
