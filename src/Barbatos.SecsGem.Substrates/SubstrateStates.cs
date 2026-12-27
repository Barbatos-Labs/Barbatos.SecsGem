// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Substrates;

/// <summary>
/// Where a substrate is in its journey through the machine - E90.
/// </summary>
/// <remarks>
/// <para>
/// Three states, and they are about the <em>job</em> rather than about geography: a substrate is
/// at the place it came from, at the place the work happens, or at the place it is going. A
/// twelve-chamber cluster tool has one <see cref="AtWork"/> for all twelve, because what a host
/// tracks is whether the wafer has left its carrier and whether it has come back.
/// </para>
/// <code>
///  1 (none) ------- begins --------------------------------&gt; AtSource
///  2 AtSource ----- picked up -----------------------------&gt; AtWork
///  3 AtWork ------- put back, with the work not done ------&gt; AtSource
///  4 AtWork ------- moved to another place in the machine -&gt; AtWork
///  5 AtWork ------- put down at its destination -----------&gt; AtDestination
///  6 AtDestination  picked up again -----------------------&gt; AtWork
///  7 AtDestination  left the machine ----------------------&gt; (none)
///  8 AtDestination  somebody says it is at its source ------&gt; AtSource
///  9 any ---------- somebody says it is gone ---------------&gt; (none)
/// </code>
/// <para>
/// The numbers are E90's: see <see cref="SubstrateTransition"/>. A substrate that nobody gave a
/// destination goes back where it came from, so its source and its destination are one place, and what
/// was done to it decides which of the two it is at: <see cref="AtDestination"/> once its work is over,
/// and <see cref="AtSource"/> while it still needs some.
/// </para>
/// <para>
/// <strong>On provenance.</strong> E90 defines an object model and no messages, so there is no message
/// for a second source to print. The states, their numbers and the moves between them are what the
/// manuals of two equipment suites print, and one of them numbers the moves. What this library refuses
/// beyond that - a move while the recipe runs, work on a substrate in its carrier - is its own.
/// </para>
/// </remarks>
public enum SubstrateTransportState
{
    /// <summary>Where it came from: in its carrier, in a slot, waiting.</summary>
    AtSource = 0,

    /// <summary>Out of the carrier and in the machine's hands.</summary>
    AtWork = 1,

    /// <summary>Put down where it was going.</summary>
    AtDestination = 2,
}

/// <summary>
/// What has happened to a substrate - E90.
/// </summary>
/// <remarks>
/// <para>
/// Eight states, five of which are endings, and the distinctions between the endings are the
/// reason E90 exists. A host that only knows "done" cannot tell a wafer that was processed from
/// one that was skipped, and the two have different consequences for the lot.
/// </para>
/// <code>
/// 10 (none) ---------- begins --------------------------&gt; NeedsProcessing
/// 11 NeedsProcessing - work started --------------------&gt; InProcess
/// 12 InProcess ------- finished ------------------------&gt; Processed
///        |     ------- the recipe failed ---------------&gt; Aborted
///        |     ------- stopped by a host or an operator &gt; Stopped
///        |     ------- processed and found wanting -----&gt; Rejected
///        |     ------- the rest is not to be done ------&gt; Skipped
///        |     ------- the machine cannot find it ------&gt; Lost
/// 13 InProcess ------- one step done, another to come --&gt; NeedsProcessing
/// 14 NeedsProcessing - not to be processed after all ---&gt; Skipped
///        |     ------- the machine cannot find it ------&gt; Lost
/// </code>
/// <para>
/// Nothing is reachable from an ending. A substrate that disappears after its work is over keeps the
/// ending it has, because what was done to it is still true, and
/// <see cref="SubstrateTracker.AcknowledgeRemoval"/> says that it is gone. One that was lost and is found
/// is a new one, which is the same rule E87 has for a re-created carrier.
/// </para>
/// </remarks>
public enum SubstrateProcessingState
{
    /// <summary>Nothing has been done to it yet.</summary>
    NeedsProcessing = 0,

    /// <summary>Being worked on.</summary>
    InProcess = 1,

    /// <summary>Done, as intended.</summary>
    Processed = 2,

    /// <summary>The work failed part way through.</summary>
    Aborted = 3,

    /// <summary>Somebody stopped it part way through.</summary>
    Stopped = 4,

    /// <summary>Processed, and then found not good enough.</summary>
    Rejected = 5,

    /// <summary>The machine does not know where it is, and its work was not over.</summary>
    Lost = 6,

    /// <summary>Deliberately not processed.</summary>
    Skipped = 7,
}

/// <summary>What is known of a substrate's identifier - E90's <c>SubstIDStatus</c>.</summary>
/// <remarks>Only a machine that reads the identifiers off its substrates has one: see <see cref="SubstrateTracker.HasIdReader"/>.</remarks>
public enum SubstrateIdState
{
    /// <summary>Nobody has read it yet.</summary>
    NotConfirmed = 0,

    /// <summary>It was not read, or it was another, and a host has to say what becomes of the substrate.</summary>
    WaitingForHost = 1,

    /// <summary>It is the substrate that it was taken for, by the reader's word or by the host's.</summary>
    Confirmed = 2,

    /// <summary>The host says that it is not.</summary>
    ConfirmationFailed = 3,
}

/// <summary>Whether something is in a substrate location - E90.</summary>
/// <remarks>
/// A location holds one substrate, which is what separates it from a carrier: a carrier has slots
/// and a location does not. The state follows the substrates rather than being set, so a location
/// cannot be <see cref="Occupied"/> by nothing.
/// </remarks>
public enum SubstrateLocationState
{
    /// <summary>Empty.</summary>
    Unoccupied = 0,

    /// <summary>A substrate is there.</summary>
    Occupied = 1,
}

/// <summary>Which of a substrate's state machines an event is about.</summary>
/// <remarks>
/// The states come back as <see cref="int"/> on the event arguments, because two different enums
/// cannot share one property. Cast to the enum this names.
/// </remarks>
public enum SubstrateStateMachine
{
    /// <summary>The states are <see cref="SubstrateTransportState"/>.</summary>
    TransportState = 0,

    /// <summary>The states are <see cref="SubstrateProcessingState"/>.</summary>
    ProcessingState = 1,

    /// <summary>The states are <see cref="SubstrateIdState"/>.</summary>
    IdState = 2,
}

/// <summary>What kind of substrate a substrate is - E90's <c>SubstType</c>.</summary>
public enum SubstrateKind : byte
{
    /// <summary>A wafer.</summary>
    Wafer = 0,

    /// <summary>A flat panel.</summary>
    FlatPanel = 1,

    /// <summary>A compact disc.</summary>
    CompactDisc = 2,

    /// <summary>A mask, or a reticle.</summary>
    MaskOrReticle = 3,
}

/// <summary>What a substrate is for - E90's <c>SubstUsage</c>.</summary>
/// <remarks>
/// Open on purpose: the numbers past these are a fab's own, so a value with no name here is a usage and
/// not a mistake. Of the two manuals the codes come from only one prints <see cref="Cleaning"/>.
/// </remarks>
public enum SubstrateUsage : byte
{
    /// <summary>Product.</summary>
    Product = 0,

    /// <summary>A test substrate.</summary>
    Test = 1,

    /// <summary>A filler, there to make the load whole.</summary>
    Filler = 2,

    /// <summary>One that cleans the machine.</summary>
    Cleaning = 3,
}
