// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;

namespace Barbatos.SecsGem.Substrates;

/// <summary>
/// A substrate, as E90 models one.
/// </summary>
/// <remarks>
/// <para>
/// Public getters and internal setters, the same rule E87's carrier follows: the only thing that
/// can move a substrate is <see cref="SubstrateTracker"/>, where the transitions are. An
/// application that could assign <see cref="ProcessingState"/> directly could mark a wafer
/// <see cref="SubstrateProcessingState.Processed"/> without processing it, and a state machine
/// nobody has to go through is a diagram rather than a guarantee.
/// </para>
/// <para>
/// The labels - lot, usage, kind - are set when the substrate is created and through
/// <see cref="SubstrateTracker.Describe"/>, because they are what a host tells the machine rather
/// than what the machine works out.
/// </para>
/// </remarks>
public sealed class Substrate
{
    internal Substrate(string substrateId) => SubstrateId = substrateId;

    /// <summary>What the substrate is called.</summary>
    public string SubstrateId { get; }

    /// <summary>Where it is in its journey.</summary>
    public SubstrateTransportState TransportState { get; internal set; }

    /// <summary>What has happened to it.</summary>
    public SubstrateProcessingState ProcessingState { get; internal set; }

    /// <summary>The location it is at now.</summary>
    public string LocationId { get; internal set; } = string.Empty;

    /// <summary>The location it started at.</summary>
    public string SourceLocationId { get; internal set; } = string.Empty;

    /// <summary>The location it is going to.</summary>
    /// <remarks>
    /// Empty until somebody says, and then the place it came from is its destination too. Empty is what a
    /// host reads as well, because E90 has an empty destination mean exactly that.
    /// </remarks>
    public string DestinationLocationId { get; internal set; } = string.Empty;

    /// <summary>The places it has been in the machine, in order, with the times it came and went.</summary>
    /// <remarks>
    /// <para>
    /// E90's <c>SubstHistory</c>. The first is where it was found, and the last is where it is. That one
    /// has no <see cref="SubstrateVisit.TimeOut"/>, and still has none when the substrate is forgotten.
    /// </para>
    /// <para>
    /// A list that is handed out does not change. How long one gets is
    /// <see cref="SubstrateTracker.HistoryCapacity"/>.
    /// </para>
    /// </remarks>
    public IReadOnlyList<SubstrateVisit> History { get; internal set; } = [];

    /// <summary>Which slot of its carrier it came out of.</summary>
    /// <remarks>
    /// For the application, and not an attribute a host reads: E90 has none for it, and says where a
    /// substrate came from with the location it started at. A substrate that never came out of a carrier
    /// leaves it at zero.
    /// </remarks>
    public byte SlotId { get; internal set; }

    /// <summary>The lot it belongs to.</summary>
    public string LotId { get; internal set; } = string.Empty;

    /// <summary>How its processing came out by the machine's own measure - <c>MaterialStatus</c>.</summary>
    /// <remarks>
    /// The numbers are the machine's, and <see langword="null"/> when nobody said one. E94 sends material on
    /// by this number: <c>MtrlOutByStatus</c> of a control job.
    /// </remarks>
    public byte? MaterialStatus { get; internal set; }

    /// <summary>What it is for, or <see langword="null"/> when nobody said.</summary>
    /// <remarks>
    /// A number <see cref="SubstrateUsage"/> has no name for is a usage of the fab's own, and is kept.
    /// </remarks>
    public SubstrateUsage? Usage { get; internal set; }

    /// <summary>What kind of substrate it is, or <see langword="null"/> when nobody said.</summary>
    public SubstrateKind? Kind { get; internal set; }

    /// <summary>The identifier read off the substrate itself, when one was read.</summary>
    /// <remarks>
    /// Not the same thing as <see cref="SubstrateId"/>, and E90 keeps them apart for a reason: one
    /// is what the system calls this wafer and the other is what is scribed on it. A fab finds out
    /// they disagree exactly once, and then wants both.
    /// </remarks>
    public string AcquiredId { get; internal set; } = string.Empty;

    /// <summary>What is known of its identifier, or <see langword="null"/> on a machine that reads none.</summary>
    public SubstrateIdState? IdState { get; internal set; }

    /// <summary>Gets a value indicating whether the machine is finished with this substrate.</summary>
    /// <remarks>
    /// True for every ending E90 names, <see cref="SubstrateProcessingState.Skipped"/> and
    /// <see cref="SubstrateProcessingState.Lost"/> included. The one derived property worth having,
    /// because an application that writes the condition out itself will eventually write it with
    /// four of the five endings in it.
    /// </remarks>
    public bool IsFinished => ProcessingState
        is SubstrateProcessingState.Processed
        or SubstrateProcessingState.Aborted
        or SubstrateProcessingState.Stopped
        or SubstrateProcessingState.Rejected
        or SubstrateProcessingState.Lost
        or SubstrateProcessingState.Skipped;
}

/// <summary>
/// A place a substrate can be, as E90 models one.
/// </summary>
/// <remarks>
/// One substrate at a time - a location is not a carrier, and anything with slots is modelled as
/// several locations. The state follows the substrates rather than being set, so a location cannot
/// be occupied by nothing.
/// </remarks>
public sealed class SubstrateLocation
{
    internal SubstrateLocation(string locationId, SubstrateBatchLocation? batch = null, string batchPosition = "")
    {
        LocationId = locationId;
        Batch = batch;
        BatchPosition = batchPosition;
    }

    /// <summary>What the location is called.</summary>
    public string LocationId { get; }

    /// <summary>Whether something is there.</summary>
    public SubstrateLocationState State { get; internal set; } = SubstrateLocationState.Unoccupied;

    /// <summary>What is there, or <see langword="null"/>.</summary>
    public string? SubstrateId { get; internal set; }

    /// <summary>Whether nobody is to be told when it fills up or empties - E90's <c>DisableEvents</c>.</summary>
    /// <remarks><see cref="SubstrateTracker.SetEventsDisabled"/> sets it, and so may a host.</remarks>
    public bool AreEventsDisabled { get; internal set; }

    /// <summary>The batch location this is a position in, or <see langword="null"/> for a place of its own.</summary>
    /// <remarks>
    /// A position is not an object of its own to a host. It has no <c>SubstLoc</c>, and what fills up and
    /// empties is the batch location.
    /// </remarks>
    public SubstrateBatchLocation? Batch { get; }

    /// <summary>Which position it is, or empty for a place of its own - E90's <c>SubstPosInBatch</c>.</summary>
    public string BatchPosition { get; }
}

/// <summary>A place that holds several substrates at once, such as the boat of a furnace - E90's <c>BatchLoc</c>.</summary>
/// <remarks>
/// Each position in it is a <see cref="SubstrateLocation"/> that is called by the two names with a dot
/// between them, <c>BOAT.3</c>. That is how E90 writes one in a history, and it is what
/// <see cref="SubstrateTracker.MoveTo"/> takes.
/// </remarks>
public sealed class SubstrateBatchLocation
{
    internal SubstrateBatchLocation(string batchLocationId, int positions)
    {
        BatchLocationId = batchLocationId;
        Positions =
        [
            .. Enumerable.Range(1, positions)
                .Select(static number => number.ToString(CultureInfo.InvariantCulture))
                .Select(position => new SubstrateLocation(NameOf(batchLocationId, position), this, position)),
        ];
    }

    /// <summary>What it is called.</summary>
    public string BatchLocationId { get; }

    /// <summary>The positions, in order. The first is <c>1</c>.</summary>
    public IReadOnlyList<SubstrateLocation> Positions { get; }

    /// <summary>Whether anything is in it. One substrate is enough.</summary>
    public SubstrateLocationState State { get; internal set; } = SubstrateLocationState.Unoccupied;

    /// <summary>Whether nobody is to be told when it fills up or empties - E90's <c>DisableEvents</c>.</summary>
    /// <remarks><see cref="SubstrateTracker.SetBatchEventsDisabled"/> sets it, and so may a host.</remarks>
    public bool AreEventsDisabled { get; internal set; }

    /// <summary>What a position in a batch location is called.</summary>
    internal static string NameOf(string batchLocationId, string position) => $"{batchLocationId}.{position}";
}

/// <summary>The answer to anything that would move a substrate.</summary>
/// <remarks>
/// E90 has no acknowledgement code, because E90 has no messages: it is an object model, and the
/// only things on a wire are its attributes on stream 14 and whatever collection events the
/// equipment defines. So a refusal here is a reason in words rather than a number - and an
/// application that has to answer a host maps it to whatever code that message carries.
/// </remarks>
public sealed class SubstrateResult
{
    /// <summary>Whether it was allowed.</summary>
    public required bool IsAccepted { get; init; }

    /// <summary>Why not.</summary>
    /// <remarks>Every refusal names the state that refused it. Empty when accepted.</remarks>
    public string Reason { get; init; } = string.Empty;

    /// <summary>An accepted answer.</summary>
    internal static SubstrateResult Ok { get; } = new() { IsAccepted = true };

    /// <summary>A refusal.</summary>
    /// <param name="reason">What was wrong, naming the state.</param>
    /// <returns>The result.</returns>
    internal static SubstrateResult Refused(string reason) => new() { IsAccepted = false, Reason = reason };
}

/// <summary>One place a substrate has been - an entry of E90's <c>SubstHistory</c>.</summary>
/// <param name="LocationId">Which place.</param>
/// <param name="TimeIn">When it came.</param>
/// <param name="TimeOut">When it went, or <see langword="null"/> while it is there.</param>
/// <remarks>
/// A <see cref="SubstrateTracker"/> is told of a move once it has happened, so the time out of one place
/// and the time into the next are the same instant.
/// </remarks>
public sealed record SubstrateVisit(string LocationId, DateTimeOffset TimeIn, DateTimeOffset? TimeOut = null);

/// <summary>A substrate changed state - E90.</summary>
/// <remarks>
/// <para>
/// E90 defines collection events for these, and this is where they come out. As with E87, this
/// package does not publish them: a <c>CEID</c> belongs to the equipment that defines it, so an
/// application wires these to its own reports in a few lines, and a machine with no GEM layer can
/// still track substrates.
/// </para>
/// <para>
/// Raised after the state has moved and inside the tracker's lock. A handler reading the substrate
/// sees the state the event announces, and must not call back in.
/// </para>
/// <para>
/// While a substrate moves its <see cref="Substrates.Substrate.LocationId"/> is the place it left, so an event
/// that says it was picked up is raised with that one. The place it went to is there when
/// <see cref="SubstrateTracker.LocationChanged"/> says that place is occupied.
/// </para>
/// </remarks>
public sealed class SubstrateStateChangedEventArgs : EventArgs
{
    /// <summary>The substrate.</summary>
    public required Substrate Substrate { get; init; }

    /// <summary>Which of its state machines moved.</summary>
    public required SubstrateStateMachine StateMachine { get; init; }

    /// <summary>Which of E90's transitions it was.</summary>
    public required SubstrateTransition Transition { get; init; }

    /// <summary>What it was, or <see langword="null"/> for the two states a substrate begins in.</summary>
    public required int? Previous { get; init; }

    /// <summary>What it is, or <see langword="null"/> when the substrate is not tracked any more.</summary>
    public required int? Current { get; init; }
}

/// <summary>E90's transitions of a substrate, by the numbers E90 gives them.</summary>
/// <remarks>
/// <para>
/// One manufacturer's manual prints the fourteen with their numbers. Another prints the same moves by
/// their names and without a number, with an event for each way that work can end.
/// </para>
/// <para>
/// The first nine are <see cref="SubstrateStateMachine.TransportState"/>'s and the next five
/// <see cref="SubstrateStateMachine.ProcessingState"/>'s.
/// </para>
/// <para>
/// <strong>The last six have no number in either manual.</strong> They are
/// <see cref="SubstrateStateMachine.IdState"/>'s. The second manual prints them by name, and here they go
/// on counting in the order it prints them. It has the way from not confirmed to waiting twice and does not
/// say what sets the two apart; that one is for another identifier and the other for none is how this
/// library reads it.
/// </para>
/// </remarks>
public enum SubstrateTransition
{
    /// <summary>A substrate begins, at its source.</summary>
    CreatedAtSource = 1,

    /// <summary>It was taken from its source.</summary>
    SourceToWork = 2,

    /// <summary>It was put back at its source, with the work not done.</summary>
    WorkToSource = 3,

    /// <summary>It went from one place in the machine to another.</summary>
    WorkToWork = 4,

    /// <summary>It was put down at its destination.</summary>
    WorkToDestination = 5,

    /// <summary>It was taken from its destination again.</summary>
    DestinationToWork = 6,

    /// <summary>It left the machine from its destination.</summary>
    RemovedFromDestination = 7,

    /// <summary>Somebody says that the place it is at is its source again.</summary>
    DestinationToSource = 8,

    /// <summary>Somebody says that it is gone, wherever it was.</summary>
    Removed = 9,

    /// <summary>A substrate begins, with everything still to be done.</summary>
    CreatedNeedsProcessing = 10,

    /// <summary>Work on it started.</summary>
    NeedsProcessingToInProcess = 11,

    /// <summary>Work on it ended, in one of the states that <see cref="Substrates.Substrate.IsFinished"/> is true for.</summary>
    InProcessToComplete = 12,

    /// <summary>One step of its work ended and there is another to come.</summary>
    InProcessToNeedsProcessing = 13,

    /// <summary>There will be no work on it: it was skipped, or it was lost.</summary>
    NeedsProcessingToComplete = 14,

    /// <summary>A substrate begins, and nobody has read its identifier.</summary>
    CreatedNotConfirmed = 15,

    /// <summary>Its identifier was read, and it is the one.</summary>
    NotConfirmedToConfirmed = 16,

    /// <summary>Its identifier was read, and it is another.</summary>
    NotConfirmedToWaitingWithAnother = 17,

    /// <summary>Its identifier could not be read.</summary>
    NotConfirmedToWaitingUnread = 18,

    /// <summary>A host says that it is the one, whatever was read.</summary>
    WaitingToConfirmed = 19,

    /// <summary>A host says that it is not.</summary>
    WaitingToConfirmationFailed = 20,
}

/// <summary>A machine's reader of substrate identifiers can be used, or cannot any more - E90.</summary>
public sealed class SubstrateIdReaderChangedEventArgs : EventArgs
{
    /// <summary>Whether it can be used now.</summary>
    public required bool IsAvailable { get; init; }
}

/// <summary>The first substrate came into a batch location, or the last one left it - E90.</summary>
public sealed class SubstrateBatchLocationChangedEventArgs : EventArgs
{
    /// <summary>The batch location.</summary>
    public required SubstrateBatchLocation BatchLocation { get; init; }

    /// <summary>1 for the first that came, 2 for the last that left.</summary>
    /// <remarks>Neither manual numbers them. They are counted like a location's, which have numbers.</remarks>
    public int Transition => Current is SubstrateLocationState.Occupied ? 1 : 2;

    /// <summary>What it was.</summary>
    public required SubstrateLocationState Previous { get; init; }

    /// <summary>What it is.</summary>
    public required SubstrateLocationState Current { get; init; }
}

/// <summary>A substrate location filled up or emptied - E90.</summary>
public sealed class SubstrateLocationChangedEventArgs : EventArgs
{
    /// <summary>The location.</summary>
    public required SubstrateLocation Location { get; init; }

    /// <summary>Which of E90's two transitions of a location it was: 1 for filled up, 2 for emptied.</summary>
    /// <remarks>Counted apart from <see cref="SubstrateTransition"/>, because a location is another object.</remarks>
    public int Transition => Current is SubstrateLocationState.Occupied ? 1 : 2;

    /// <summary>What it was.</summary>
    public required SubstrateLocationState Previous { get; init; }

    /// <summary>What it is.</summary>
    public required SubstrateLocationState Current { get; init; }
}
