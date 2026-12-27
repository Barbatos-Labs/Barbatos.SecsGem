// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Diagnostics.CodeAnalysis;

namespace Barbatos.SecsGem.Substrates;

/// <summary>
/// The substrates a machine is tracking, and E90's rules about what may happen to them.
/// </summary>
/// <remarks>
/// <para>
/// The whole package, and it has no connection, no transport and no messages - because E90 has
/// none either. A substrate reaches a host as an object with attributes on stream 14 and as
/// whatever collection events the equipment defines; what this class does is keep the states true
/// while that happens.
/// </para>
/// <para>
/// <strong>The rules.</strong> A substrate cannot be processed unless it is
/// <see cref="SubstrateTransportState.AtWork"/>; it cannot be processed once its work is over; it
/// cannot move to a location that already holds something, or while it is being worked on; and a
/// substrate that has been lost can only be forgotten. Each of those is a test that names the rule and
/// shows the refusal.
/// </para>
/// <para>
/// <strong>Occupancy is kept, not set.</strong> Moving a substrate empties the location it left
/// and fills the one it arrived at, in one step under one lock, so there is no moment where a
/// wafer is in two places or in none. A location state nobody can assign is a location state that
/// cannot disagree with the substrates.
/// </para>
/// <para>
/// Thread safety: one lock around every transition. The events are raised inside it, after the
/// state has moved, so a handler must queue rather than call back in.
/// </para>
/// </remarks>
public sealed class SubstrateTracker
{
    private readonly Dictionary<string, Substrate> _substrates = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SubstrateLocation> _locations = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SubstrateBatchLocation> _batches = new(StringComparer.Ordinal);
#if NET9_0_OR_GREATER
    private readonly Lock _gate = new();
#else
    private readonly object _gate = new();
#endif
    private readonly TimeProvider _timeProvider;
    private int _historyCapacity = 256;
    private Func<DateTimeOffset, string> _formatTime = static time => SecsTime.Format(time);

    /// <summary>Starts with no locations and no substrates.</summary>
    /// <param name="timeProvider">The clock behind <see cref="Substrate.History"/>. <see langword="null"/> means <see cref="TimeProvider.System"/>.</param>
    public SubstrateTracker(TimeProvider? timeProvider = null) => _timeProvider = timeProvider ?? TimeProvider.System;

    /// <summary>Raised after one of a substrate's state machines moves, begins or ends.</summary>
    /// <remarks>
    /// Raised inside the tracker's lock. Queue the work; do not call back in. A substrate begins with two,
    /// three on a machine with <see cref="HasIdReader"/>, one for each state machine. It ends with one, after
    /// it is forgotten.
    /// </remarks>
    public event EventHandler<SubstrateStateChangedEventArgs>? SubstrateStateChanged;

    /// <summary>Raised after a location fills up or empties.</summary>
    /// <remarks>
    /// Not for one whose events are disabled. A machine that reports this event to its host then says
    /// nothing, which is what the host asked for, and need not look at
    /// <see cref="SubstrateLocation.AreEventsDisabled"/> itself. Where the substrate went is still in
    /// <see cref="SubstrateStateChanged"/>.
    /// </remarks>
    public event EventHandler<SubstrateLocationChangedEventArgs>? LocationChanged;

    /// <summary>Raised after the first substrate came into a batch location, or the last one left it.</summary>
    /// <remarks>
    /// Raised inside the tracker's lock, like the others, and not for one whose events are disabled. A
    /// position in a batch location raises no <see cref="LocationChanged"/>.
    /// </remarks>
    public event EventHandler<SubstrateBatchLocationChangedEventArgs>? BatchLocationChanged;

    /// <summary>Raised when the reader of identifiers can be used, or cannot any more.</summary>
    /// <remarks>Raised inside the tracker's lock, like the others.</remarks>
    public event EventHandler<SubstrateIdReaderChangedEventArgs>? IdReaderChanged;

    /// <summary>How many places a substrate's <see cref="Substrate.History"/> keeps.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Less than two.</exception>
    /// <remarks>
    /// Default 256, which is more than a wafer sees on its way through. A filler that lives in the machine
    /// is moved for as long as the machine runs, and its history would grow with it. When it is full the
    /// oldest place but the first goes, because E90 has the first be where the substrate came from. A
    /// smaller number shortens a history at the next move.
    /// </remarks>
    public int HistoryCapacity
    {
        get => _historyCapacity;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 2);

            _historyCapacity = value;
        }
    }

    /// <summary>How a time in <see cref="Substrate.History"/> is written for a host.</summary>
    /// <exception cref="ArgumentNullException">Set to <see langword="null"/>.</exception>
    /// <remarks>
    /// Default sixteen characters of UTC, <c>YYYYMMDDhhmmsscc</c>, which is what one manual prints. The
    /// other has the times follow the form the machine's clock is set to. A machine with GEM has that form
    /// in its <c>GemOptions.TimeFormat</c>, and an offset on its clock once a host has set it; this package
    /// knows nothing of either, so a machine that has them says here what its times look like.
    /// </remarks>
    public Func<DateTimeOffset, string> FormatTime
    {
        get => _formatTime;
        set => _formatTime = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Whether a host may register a substrate with S14F9 and have one forgotten with S14F11.</summary>
    /// <remarks>
    /// <para>
    /// Default <see langword="false"/>. E90 has both as something a machine may do beside what it has to,
    /// and whether this one takes a host's word for a wafer that it has not seen is for whoever builds it.
    /// </para>
    /// <para>
    /// On, a host's substrate begins like any other, and one the host says is gone is gone: that is
    /// <see cref="AcknowledgeRemoval"/>, from whatever state it is in.
    /// </para>
    /// </remarks>
    public bool AllowsHostRegistration { get; set; }

    /// <summary>Whether a host may tell this machine about a substrate with <c>UpdateSubstrateObject</c>, an S14F19.</summary>
    /// <remarks>
    /// <para>
    /// Default <see langword="false"/>, and then there is no such service. E90 has it as one more thing a
    /// machine may do beside what it has to.
    /// </para>
    /// <para>
    /// On, a host puts a substrate somewhere, labels it, and says that one is to be skipped. A substrate it
    /// names that this machine does not have begins like any other. How far its work is stays the machine's to
    /// say.
    /// </para>
    /// </remarks>
    public bool AllowsHostUpdates { get; set; }

    /// <summary>Whether this machine reads the identifiers off its substrates.</summary>
    /// <remarks>
    /// Default <see langword="false"/>, and then a substrate has no <see cref="Substrate.IdState"/>. E90 has
    /// that state as something a machine may do beside what it has to. It is for the substrates that begin
    /// after it was set.
    /// </remarks>
    public bool HasIdReader { get; set; }

    /// <summary>Whether the reader can be used. <see langword="true"/> until somebody says otherwise.</summary>
    public bool IsIdReaderAvailable { get; private set; } = true;

    /// <summary>Gets the substrates being tracked.</summary>
    public IReadOnlyCollection<Substrate> Substrates
    {
        get
        {
            lock (_gate)
            {
                return [.. _substrates.Values];
            }
        }
    }

    /// <summary>Gets the batch locations.</summary>
    public IReadOnlyCollection<SubstrateBatchLocation> BatchLocations
    {
        get
        {
            lock (_gate)
            {
                return [.. _batches.Values];
            }
        }
    }

    /// <summary>Gets the locations a substrate can be at, the positions in batch locations among them.</summary>
    public IReadOnlyCollection<SubstrateLocation> Locations
    {
        get
        {
            lock (_gate)
            {
                return [.. _locations.Values];
            }
        }
    }

    /// <summary>Declares a place a substrate can be.</summary>
    /// <param name="locationId">What to call it.</param>
    /// <returns>The location.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="locationId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Locations are the machine's own geography - a slot, an aligner, a chuck - so they are
    /// declared rather than created by a message. Declaring one twice returns the same location and
    /// resets nothing.
    /// </remarks>
    public SubstrateLocation AddLocation(string locationId)
    {
        ArgumentNullException.ThrowIfNull(locationId);

        lock (_gate)
        {
            if (_locations.TryGetValue(locationId, out var existing))
            {
                return existing;
            }

            var location = new SubstrateLocation(locationId);
            _locations[locationId] = location;

            return location;
        }
    }

    /// <summary>Declares a place that holds several substrates at once, such as the boat of a furnace.</summary>
    /// <param name="batchLocationId">What to call it.</param>
    /// <param name="positions">How many substrates it holds.</param>
    /// <returns>The batch location.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="batchLocationId"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="positions"/> is less than one.</exception>
    /// <exception cref="ArgumentException">
    /// It is there with another number of positions, or one of its positions is called like a location that is.
    /// </exception>
    /// <remarks>
    /// Its positions are locations like any other to this tracker, called <c>BOAT.1</c>, <c>BOAT.2</c> and
    /// so on. Declaring one twice returns the same one and resets nothing.
    /// </remarks>
    public SubstrateBatchLocation AddBatchLocation(string batchLocationId, int positions)
    {
        ArgumentNullException.ThrowIfNull(batchLocationId);
        ArgumentOutOfRangeException.ThrowIfLessThan(positions, 1);

        lock (_gate)
        {
            if (_batches.TryGetValue(batchLocationId, out var existing))
            {
                return existing.Positions.Count == positions
                    ? existing
                    : throw new ArgumentException(
                        $"'{batchLocationId}' has {existing.Positions.Count} position(s) already.",
                        nameof(positions));
            }

            var batch = new SubstrateBatchLocation(batchLocationId, positions);

            if (batch.Positions.FirstOrDefault(position => _locations.ContainsKey(position.LocationId)) is { } taken)
            {
                throw new ArgumentException($"there is a location '{taken.LocationId}' already.", nameof(batchLocationId));
            }

            _batches[batchLocationId] = batch;

            foreach (var position in batch.Positions)
            {
                _locations[position.LocationId] = position;
            }

            return batch;
        }
    }

    /// <summary>Finds a batch location.</summary>
    /// <param name="batchLocationId">Which one.</param>
    /// <returns>The batch location, or <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="batchLocationId"/> is <see langword="null"/>.</exception>
    public SubstrateBatchLocation? FindBatchLocation(string batchLocationId)
    {
        ArgumentNullException.ThrowIfNull(batchLocationId);

        lock (_gate)
        {
            return _batches.GetValueOrDefault(batchLocationId);
        }
    }

    /// <summary>Says whether anybody is to be told when a location fills up or empties.</summary>
    /// <param name="locationId">Which location. A position in a batch location says nothing by itself, and is refused.</param>
    /// <param name="isDisabled"><see langword="true"/> for nobody.</param>
    /// <returns>Whether there is such a location.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="locationId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// A host sets the same with S14F3, in <c>DisableEvents</c>, and may set it back. A machine whose robot
    /// goes past an aligner a thousand times an hour starts it off here.
    /// </remarks>
    public SubstrateResult SetEventsDisabled(string locationId, bool isDisabled)
    {
        ArgumentNullException.ThrowIfNull(locationId);

        lock (_gate)
        {
            if (!_locations.TryGetValue(locationId, out var location))
            {
                return SubstrateResult.Refused($"there is no location '{locationId}'.");
            }

            if (location.Batch is { } holder)
            {
                return SubstrateResult.Refused(
                    $"'{locationId}' is a position in '{holder.BatchLocationId}', and that is what has events.");
            }

            location.AreEventsDisabled = isDisabled;

            return SubstrateResult.Ok;
        }
    }

    /// <summary>Says whether anybody is to be told when a batch location fills up or empties.</summary>
    /// <param name="batchLocationId">Which batch location.</param>
    /// <param name="isDisabled"><see langword="true"/> for nobody.</param>
    /// <returns>Whether there is such a batch location.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="batchLocationId"/> is <see langword="null"/>.</exception>
    /// <remarks>A host sets the same with S14F3, in <c>DisableEvents</c> of the <c>BatchLoc</c>.</remarks>
    public SubstrateResult SetBatchEventsDisabled(string batchLocationId, bool isDisabled)
    {
        ArgumentNullException.ThrowIfNull(batchLocationId);

        lock (_gate)
        {
            if (!_batches.TryGetValue(batchLocationId, out var batch))
            {
                return SubstrateResult.Refused($"there is no batch location '{batchLocationId}'.");
            }

            batch.AreEventsDisabled = isDisabled;

            return SubstrateResult.Ok;
        }
    }

    /// <summary>Finds a substrate.</summary>
    /// <param name="substrateId">Which one.</param>
    /// <returns>The substrate, or <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="substrateId"/> is <see langword="null"/>.</exception>
    public Substrate? FindSubstrate(string substrateId)
    {
        ArgumentNullException.ThrowIfNull(substrateId);

        lock (_gate)
        {
            return _substrates.GetValueOrDefault(substrateId);
        }
    }

    /// <summary>Finds a location.</summary>
    /// <param name="locationId">Which one.</param>
    /// <returns>The location, or <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="locationId"/> is <see langword="null"/>.</exception>
    public SubstrateLocation? FindLocation(string locationId)
    {
        ArgumentNullException.ThrowIfNull(locationId);

        lock (_gate)
        {
            return _locations.GetValueOrDefault(locationId);
        }
    }

    // --------------------------------------------------------- outliving the process

    /// <summary>Writes down everything this tracker holds.</summary>
    /// <returns>A faithful record, including the state a restart will not claim again.</returns>
    /// <remarks>Taken under the tracker's lock, so it is never half of one transition and half of the next.</remarks>
    public SubstrateTrackerSnapshot Capture()
    {
        lock (_gate)
        {
            return new SubstrateTrackerSnapshot
            {
                Locations =
                [
                    .. _locations.Values
                        .Where(static location => location.Batch is null)
                        .Select(static location => location.LocationId)
                        .Order(StringComparer.Ordinal),
                ],
                BatchLocations =
                [
                    .. _batches.Values
                        .OrderBy(static batch => batch.BatchLocationId, StringComparer.Ordinal)
                        .Select(static batch => new SubstrateBatchLocationSnapshot
                        {
                            BatchLocationId = batch.BatchLocationId,
                            Positions = batch.Positions.Count,
                            AreEventsDisabled = batch.AreEventsDisabled,
                        }),
                ],
                SilentLocations =
                [
                    .. _locations.Values
                        .Where(static location => location.Batch is null && location.AreEventsDisabled)
                        .Select(static location => location.LocationId)
                        .Order(StringComparer.Ordinal),
                ],
                Substrates = [.. _substrates.Values.Select(substrate => new SubstrateSnapshot
                {
                    SubstrateId = substrate.SubstrateId,
                    LocationId = substrate.LocationId,
                    SourceLocationId = substrate.SourceLocationId,
                    DestinationLocationId = substrate.DestinationLocationId,
                    TransportState = substrate.TransportState,
                    ProcessingState = substrate.ProcessingState,
                    SlotId = substrate.SlotId,
                    LotId = substrate.LotId,
                    MaterialStatus = substrate.MaterialStatus,
                    Usage = substrate.Usage,
                    Kind = substrate.Kind,
                    AcquiredId = substrate.AcquiredId,
                    IdState = substrate.IdState,
                    History = substrate.History,
                })],
            };
        }
    }

    /// <summary>Reads a snapshot back into a tracker that has no substrates yet.</summary>
    /// <param name="snapshot">What <see cref="Capture"/> wrote.</param>
    /// <returns>What came back, and what a restarted machine was not allowed to claim.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// <strong>This is the one place in the stack where a snapshot keeps an observation, and it is
    /// worth being plain about why.</strong> Everywhere else the rule is that what a host said
    /// comes back and what the machine sensed does not - a carrier's label is re-read, a load
    /// port's association is sensed again. A wafer's position cannot be. Most tools have no way to
    /// find out what is on a chuck or in a slot without moving it, and a tracker that came back
    /// empty would have lost the lot: twenty-five wafers somewhere inside a machine with nothing
    /// recording that they exist. So the location and the transport state come back as recorded,
    /// and this paragraph is the exception rather than a gap somebody will have to find.
    /// </para>
    /// <para>
    /// The identity does too, which needs no defence: a lot identifier, a substrate type and an
    /// identifier read off the wafer are all things the machine was told. And so does the history, which is
    /// a record of what has happened: the time out of the place it is at is still to come.
    /// </para>
    /// <para>
    /// What is known of the identifier comes back with it, because most readers are at a place that the
    /// substrate has left, and a host that had not answered can still answer. Whether there is such a state
    /// at all is <see cref="HasIdReader"/>'s to say and not the snapshot's: a machine that has had a reader
    /// fitted since has confirmed none, and one that has lost its reader has nothing to say of them.
    /// </para>
    /// <para>
    /// <strong>A substrate that was in process comes back
    /// <see cref="SubstrateProcessingState.Stopped"/>.</strong> Work that was happening when the
    /// power went did not finish, and E90 ends work only from
    /// <see cref="SubstrateProcessingState.InProcess"/> - so a wafer restored as in process would
    /// be one nothing is ever coming back for, waiting for a recipe that stopped running before
    /// the restart. Stopped is E90's own word for work that ended early, which is what happened.
    /// The other processing states are a record of work already finished or not yet begun, and
    /// come back as themselves.
    /// </para>
    /// <para>
    /// Locations come back by name, as the machine's own geography; which of them is occupied is
    /// worked out again from the substrates rather than taken from the snapshot, so the two can
    /// never disagree. A location a substrate names that the snapshot did not list is declared,
    /// because a wafer somewhere unnamed would be worse than an extra name. One whose events were disabled
    /// stays silent, and one that a host had let speak again does not, whatever the machine says of them
    /// when it starts: a host may have said so since.
    /// </para>
    /// <para>
    /// Refused outright for a tracker that already has substrates. Nothing is raised while
    /// restoring: these are not transitions a host should hear about as though the machine had
    /// just made them.
    /// </para>
    /// </remarks>
    public SubstrateRestoreReport Restore(SubstrateTrackerSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        lock (_gate)
        {
            if (_substrates.Count > 0)
            {
                return SubstrateRestoreReport.Denied(
                    $"this tracker already has {_substrates.Count} substrate(s); a snapshot is read into an empty one.");
            }

            foreach (var locationId in snapshot.Locations)
            {
                if (locationId.Length > 0)
                {
                    _locations.TryAdd(locationId, new SubstrateLocation(locationId));
                }
            }

            HashSet<string> positions = new(StringComparer.Ordinal);

            foreach (var recorded in snapshot.BatchLocations)
            {
                var written = new SubstrateBatchLocation(recorded.BatchLocationId, Math.Max(recorded.Positions, 1));

                positions.UnionWith(written.Positions.Select(static position => position.LocationId));

                // What the machine has declared is as the machine declared it: the boat may be another one by
                // now, or its places may be places of their own.
                if (!_batches.TryGetValue(recorded.BatchLocationId, out var batch)
                    && !written.Positions.Any(position => _locations.ContainsKey(position.LocationId)))
                {
                    batch = written;
                    _batches[recorded.BatchLocationId] = batch;

                    foreach (var position in batch.Positions)
                    {
                        _locations[position.LocationId] = position;
                    }
                }

                batch?.AreEventsDisabled = recorded.AreEventsDisabled;
            }

            foreach (var location in _locations.Values)
            {
                // Only of those the snapshot knows. A chamber fitted since is as the machine declared it.
                if (snapshot.Locations.Contains(location.LocationId, StringComparer.Ordinal))
                {
                    location.AreEventsDisabled = snapshot.SilentLocations.Contains(location.LocationId, StringComparer.Ordinal);
                }
            }

            List<string> restored = [];
            Dictionary<string, string> adjusted = new(StringComparer.Ordinal);

            foreach (var substrate in snapshot.Substrates)
            {
                if (substrate.SubstrateId.Length == 0)
                {
                    continue;
                }

                var processing = substrate.ProcessingState is SubstrateProcessingState.InProcess
                    ? SubstrateProcessingState.Stopped
                    : substrate.ProcessingState;

                var idState = HasIdReader ? substrate.IdState ?? SubstrateIdState.NotConfirmed : (SubstrateIdState?)null;

                _substrates[substrate.SubstrateId] = new Substrate(substrate.SubstrateId)
                {
                    LocationId = substrate.LocationId,
                    SourceLocationId = substrate.SourceLocationId,
                    DestinationLocationId = substrate.DestinationLocationId,
                    TransportState = substrate.TransportState,
                    ProcessingState = processing,
                    SlotId = substrate.SlotId,
                    LotId = substrate.LotId,
                    MaterialStatus = substrate.MaterialStatus,
                    Usage = substrate.Usage,
                    Kind = substrate.Kind,
                    AcquiredId = substrate.AcquiredId,
                    IdState = idState,
                    History = [.. substrate.History],
                };

                List<string> differences = [];

                // A wafer whose location was never declared is still a wafer, so the name is
                // declared rather than the substrate dropped.
                if (substrate.LocationId.Length > 0)
                {
                    var location = _locations.TryGetValue(substrate.LocationId, out var known)
                        ? known
                        : _locations[substrate.LocationId] = new SubstrateLocation(substrate.LocationId);

                    location.State = SubstrateLocationState.Occupied;
                    location.SubstrateId = substrate.SubstrateId;

                    if (location.Batch is { } holder)
                    {
                        holder.State = SubstrateLocationState.Occupied;
                    }
                    else if (positions.Contains(location.LocationId))
                    {
                        differences.Add(
                            $"was at '{location.LocationId}' in a batch location, and this machine has no such "
                            + "position: that is a place of its own now.");
                    }
                }

                if (processing != substrate.ProcessingState)
                {
                    differences.Add(
                        $"was {substrate.ProcessingState} when the machine stopped, so it comes back {processing}: "
                        + "work that was happening when the power went did not finish, and E90 ends work only "
                        + "from in process, so nothing would ever have come back for it.");
                }

                if (idState != substrate.IdState)
                {
                    differences.Add(HasIdReader
                        ? $"comes back {idState}: this machine reads identifiers, and the one that wrote this did not."
                        : $"was {substrate.IdState}, and this machine reads no identifiers.");
                }

                if (differences.Count > 0)
                {
                    adjusted[substrate.SubstrateId] = string.Join(" It ", differences);
                }

                restored.Add(substrate.SubstrateId);
            }

            return new SubstrateRestoreReport
            {
                IsAccepted = true,
                Restored = restored,
                Adjusted = adjusted,
            };
        }
    }

    /// <summary>A substrate has been found at its source - the start of everything E90 tracks.</summary>
    /// <param name="substrateId">What to call it.</param>
    /// <param name="sourceLocationId">Where it is, which must be a declared and empty location.</param>
    /// <param name="slotId">Which slot of its carrier it is in, or zero.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// This is what a mapped carrier turns into: one of these per occupied slot. A substrate
    /// starts <see cref="SubstrateTransportState.AtSource"/> and
    /// <see cref="SubstrateProcessingState.NeedsProcessing"/>, which are the only states E90 lets
    /// one begin in.
    /// </remarks>
    public SubstrateResult Add(string substrateId, string sourceLocationId, byte slotId = 0)
    {
        ArgumentNullException.ThrowIfNull(substrateId);
        ArgumentNullException.ThrowIfNull(sourceLocationId);

        return Add(new Substrate(substrateId) { SourceLocationId = sourceLocationId, SlotId = slotId });
    }

    /// <summary>Begins a substrate with whatever labels it was given.</summary>
    /// <remarks>
    /// In one step, so that the two events it begins with are raised for a substrate that has its labels,
    /// and one that is refused leaves nothing.
    /// </remarks>
    internal SubstrateResult Add(Substrate substrate)
    {
        var (substrateId, sourceLocationId) = (substrate.SubstrateId, substrate.SourceLocationId);

        lock (_gate)
        {
            if (_substrates.ContainsKey(substrateId))
            {
                return SubstrateResult.Refused($"substrate '{substrateId}' is already being tracked.");
            }

            if (!_locations.TryGetValue(sourceLocationId, out var location))
            {
                return SubstrateResult.Refused($"there is no location '{sourceLocationId}'.");
            }

            if (location.State is SubstrateLocationState.Occupied)
            {
                return SubstrateResult.Refused(
                    $"location '{sourceLocationId}' already holds substrate '{location.SubstrateId}'.");
            }

            if (substrate.DestinationLocationId.Length > 0 && !_locations.ContainsKey(substrate.DestinationLocationId))
            {
                return SubstrateResult.Refused($"there is no location '{substrate.DestinationLocationId}'.");
            }

            substrate.LocationId = sourceLocationId;
            substrate.History = [new SubstrateVisit(sourceLocationId, _timeProvider.GetUtcNow())];

            substrate.IdState = HasIdReader ? SubstrateIdState.NotConfirmed : null;

            _substrates[substrateId] = substrate;

            Raise(
                substrate,
                SubstrateStateMachine.TransportState,
                SubstrateTransition.CreatedAtSource,
                previous: null,
                (int)substrate.TransportState);
            Raise(
                substrate,
                SubstrateStateMachine.ProcessingState,
                SubstrateTransition.CreatedNeedsProcessing,
                previous: null,
                (int)substrate.ProcessingState);

            if (substrate.IdState is { } idState)
            {
                Raise(
                    substrate,
                    SubstrateStateMachine.IdState,
                    SubstrateTransition.CreatedNotConfirmed,
                    previous: null,
                    (int)idState);
            }

            Fill(location, substrateId);

            return SubstrateResult.Ok;
        }
    }

    /// <summary>Sets the labels a host owns: the lot, the usage, the kind, the destination, the acquired identifier.</summary>
    /// <param name="substrateId">Which substrate.</param>
    /// <param name="lotId">The lot, or <see langword="null"/> to leave it.</param>
    /// <param name="usage">What it is for, or <see langword="null"/> to leave it.</param>
    /// <param name="kind">What kind it is, or <see langword="null"/> to leave it.</param>
    /// <param name="destinationLocationId">Where it is going, or <see langword="null"/> to leave it.</param>
    /// <param name="acquiredId">What was read off the substrate, or <see langword="null"/> to leave it.</param>
    /// <param name="materialStatus">How its processing came out by the machine's own measure, or <see langword="null"/> to leave it.</param>
    /// <returns>Whether the substrate is there.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="substrateId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Labels rather than states, which is why they are settable at all and why they are settable
    /// at any time: a host that learns the lot after the wafer has come out of the carrier is the
    /// normal case, not a protocol error. A destination that names no declared location is refused,
    /// because a substrate cannot be sent somewhere that does not exist, and so is a kind that is none of
    /// <see cref="SubstrateKind"/>. A usage may be any number: those past the last name are the fab's own.
    /// </remarks>
    public SubstrateResult Describe(
        string substrateId,
        string? lotId = null,
        SubstrateUsage? usage = null,
        SubstrateKind? kind = null,
        string? destinationLocationId = null,
        string? acquiredId = null,
        byte? materialStatus = null)
    {
        ArgumentNullException.ThrowIfNull(substrateId);

        lock (_gate)
        {
            if (!TryFind(substrateId, out var substrate, out var refusal))
            {
                return refusal;
            }

            if (destinationLocationId is not null
                && destinationLocationId.Length > 0
                && !_locations.ContainsKey(destinationLocationId))
            {
                return SubstrateResult.Refused($"there is no location '{destinationLocationId}'.");
            }

            if (kind is { } one && !Enum.IsDefined(one))
            {
                return SubstrateResult.Refused($"{(byte)one} is no kind of substrate.");
            }

            substrate.LotId = lotId ?? substrate.LotId;
            substrate.Usage = usage ?? substrate.Usage;
            substrate.Kind = kind ?? substrate.Kind;
            substrate.DestinationLocationId = destinationLocationId ?? substrate.DestinationLocationId;
            substrate.AcquiredId = acquiredId ?? substrate.AcquiredId;
            substrate.MaterialStatus = materialStatus ?? substrate.MaterialStatus;

            return SubstrateResult.Ok;
        }
    }

    /// <summary>Takes a host's word for a substrate, all of it or none.</summary>
    /// <remarks>
    /// A state in it is not written but compared: with where the substrate is once it has been moved, and with
    /// how far its work is. The one a host may change is one that needs no work of the machine's, which is that
    /// a substrate is to be skipped.
    /// </remarks>
    internal SubstrateResult Update(
        string substrateId,
        string? locationId,
        SubstrateTransportState? transportState,
        SubstrateProcessingState? processingState,
        string? lotId,
        SubstrateUsage? usage,
        SubstrateKind? kind,
        string? destinationLocationId,
        byte? materialStatus)
    {
        lock (_gate)
        {
            if (!TryFind(substrateId, out var substrate, out var refusal))
            {
                return refusal;
            }

            var isSkipped = processingState is SubstrateProcessingState.Skipped
                && substrate.ProcessingState is SubstrateProcessingState.NeedsProcessing;

            if (processingState is { } state && state != substrate.ProcessingState && !isSkipped)
            {
                return SubstrateResult.Refused(
                    $"substrate '{substrateId}' is {substrate.ProcessingState}, and that it is {state} is not a host's to say.");
            }

            var expected = substrate.TransportState;
            var isMoved = locationId is not null && !string.Equals(locationId, substrate.LocationId, StringComparison.Ordinal);

            if (isMoved)
            {
                if (WhyNotTo(substrate, locationId!) is { } reason)
                {
                    return SubstrateResult.Refused(reason);
                }

                expected = TransportStateFor(
                    substrate.SourceLocationId,
                    destinationLocationId ?? substrate.DestinationLocationId,
                    substrate.IsFinished || isSkipped,
                    locationId!);
            }

            if (transportState is { } said && said != expected)
            {
                return SubstrateResult.Refused(
                    $"substrate '{substrateId}' would be {expected} at '{locationId ?? substrate.LocationId}', and not {said}.");
            }

            var described = Describe(substrateId, lotId, usage, kind, destinationLocationId, materialStatus: materialStatus);

            if (!described.IsAccepted)
            {
                return described;
            }

            if (isSkipped)
            {
                Skip(substrateId);
            }

            return isMoved ? MoveTo(substrateId, locationId!) : SubstrateResult.Ok;
        }
    }

    /// <summary>Moves a substrate to a location.</summary>
    /// <param name="substrateId">Which substrate.</param>
    /// <param name="locationId">Where to.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// The transport state follows from where it went: its destination makes it
    /// <see cref="SubstrateTransportState.AtDestination"/>, its source
    /// <see cref="SubstrateTransportState.AtSource"/>, and anywhere else is
    /// <see cref="SubstrateTransportState.AtWork"/>. Deriving it from the geography beats asking a caller
    /// to keep the two in step.
    /// </para>
    /// <para>
    /// <strong>Where the two are one place, the work decides.</strong> A substrate nobody gave a
    /// destination goes back where it came from, and so does one that was given that place by name. Put
    /// back with its work over it is at its destination, and put back with work still to do it is at its
    /// source.
    /// </para>
    /// <para>
    /// E90 has no way from a source to a destination but through work, and none from one destination to
    /// another. A move between such places is two transitions, and raises both.
    /// </para>
    /// <para>
    /// Refused while <see cref="SubstrateProcessingState.InProcess"/>, because a wafer on a chuck with the
    /// recipe running is not available to a robot. That rule is this library's. A machine whose wafer goes
    /// from chamber to chamber ends each step with <see cref="SubstrateProcessingState.NeedsProcessing"/>.
    /// </para>
    /// </remarks>
    public SubstrateResult MoveTo(string substrateId, string locationId)
    {
        ArgumentNullException.ThrowIfNull(substrateId);
        ArgumentNullException.ThrowIfNull(locationId);

        lock (_gate)
        {
            if (!TryFind(substrateId, out var substrate, out var refusal))
            {
                return refusal;
            }

            if (WhyNotTo(substrate, locationId) is { } reason)
            {
                return SubstrateResult.Refused(reason);
            }

            if (string.Equals(substrate.LocationId, locationId, StringComparison.Ordinal))
            {
                return SubstrateResult.Ok;
            }

            var destination = _locations[locationId];
            var now = _timeProvider.GetUtcNow();

            Depart(substrate, now);

            if (_locations.TryGetValue(substrate.LocationId, out var leaving))
            {
                // From one position to another of the same batch location, nothing has left it.
                Empty(leaving, isStaying: leaving.Batch is { } holder && holder == destination.Batch);
            }

            // On its way it is at work, and still named at the place it left. The machine has it.
            var wasAtWork = substrate.TransportState is SubstrateTransportState.AtWork;

            if (!wasAtWork)
            {
                MoveTransport(substrate, SubstrateTransportState.AtWork);
            }

            substrate.LocationId = locationId;
            Arrive(substrate, now);
            Fill(destination, substrateId);

            var arrived = TransportStateFor(substrate, locationId);

            // From one place in the machine to another is a transition too, with the same state at both ends.
            if (wasAtWork || arrived is not SubstrateTransportState.AtWork)
            {
                MoveTransport(substrate, arrived);
            }

            return SubstrateResult.Ok;
        }
    }

    /// <summary>Somebody says that a substrate at its destination is at its source again.</summary>
    /// <param name="substrateId">Which substrate.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="substrateId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// E90's transition 8, for an operator or a machine that sees the substrate where it began. Nothing
    /// moves, so it is allowed only for one that is at its destination and whose destination is its
    /// source. What was done to it stays: E90 has no way back from an ending.
    /// </remarks>
    public SubstrateResult AcknowledgeAtSource(string substrateId)
    {
        ArgumentNullException.ThrowIfNull(substrateId);

        lock (_gate)
        {
            if (!TryFind(substrateId, out var substrate, out var refusal))
            {
                return refusal;
            }

            if (substrate.TransportState is not SubstrateTransportState.AtDestination)
            {
                return SubstrateResult.Refused(
                    $"substrate '{substrateId}' is {substrate.TransportState} and only one that is "
                    + $"{SubstrateTransportState.AtDestination} can be said to be at its source.");
            }

            if (!string.Equals(substrate.LocationId, substrate.SourceLocationId, StringComparison.Ordinal))
            {
                return SubstrateResult.Refused(
                    $"substrate '{substrateId}' is at '{substrate.LocationId}' and its source is "
                    + $"'{substrate.SourceLocationId}'.");
            }

            MoveTransport(substrate, SubstrateTransportState.AtSource);

            return SubstrateResult.Ok;
        }
    }

    /// <summary>The machine has started work on a substrate.</summary>
    /// <param name="substrateId">Which substrate.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="substrateId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Allowed only from <see cref="SubstrateProcessingState.NeedsProcessing"/> and only while
    /// <see cref="SubstrateTransportState.AtWork"/>. A substrate still in its carrier is not being
    /// processed, whatever a recipe thinks, and one whose work is over is not going through again: E90 has
    /// no way back from an ending. Work in several steps is one <see cref="EndProcessing"/> with
    /// <see cref="SubstrateProcessingState.NeedsProcessing"/> after each step but the last.
    /// </remarks>
    public SubstrateResult BeginProcessing(string substrateId)
    {
        ArgumentNullException.ThrowIfNull(substrateId);

        lock (_gate)
        {
            if (!TryFind(substrateId, out var substrate, out var refusal))
            {
                return refusal;
            }

            if (substrate.ProcessingState is not SubstrateProcessingState.NeedsProcessing)
            {
                return SubstrateResult.Refused(
                    $"substrate '{substrateId}' is {substrate.ProcessingState} and only one that "
                    + $"{SubstrateProcessingState.NeedsProcessing} can start.");
            }

            if (substrate.IdState is SubstrateIdState.WaitingForHost or SubstrateIdState.ConfirmationFailed)
            {
                return SubstrateResult.Refused(
                    $"the identifier of substrate '{substrateId}' is {substrate.IdState}, and there is no work on one "
                    + "that may be another.");
            }

            if (substrate.TransportState is not SubstrateTransportState.AtWork)
            {
                return SubstrateResult.Refused(
                    $"substrate '{substrateId}' is {substrate.TransportState} and work can only start on one that is "
                    + $"{SubstrateTransportState.AtWork}.");
            }

            MoveProcessing(substrate, SubstrateProcessingState.InProcess);

            return SubstrateResult.Ok;
        }
    }

    /// <summary>The machine has finished work on a substrate.</summary>
    /// <param name="substrateId">Which substrate.</param>
    /// <param name="state">How it ended, or <see cref="SubstrateProcessingState.NeedsProcessing"/> when only a step of it did.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="substrateId"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="state"/> is neither one of the four endings work can have nor <see cref="SubstrateProcessingState.NeedsProcessing"/>.</exception>
    /// <remarks>
    /// <para>
    /// The four endings work can have are <see cref="SubstrateProcessingState.Processed"/>,
    /// <see cref="SubstrateProcessingState.Aborted"/>, <see cref="SubstrateProcessingState.Stopped"/>
    /// and <see cref="SubstrateProcessingState.Rejected"/>. <see cref="Skip"/> and
    /// <see cref="Lose"/> are the other two endings and are not reachable from here, because
    /// neither of them is a way for work to finish.
    /// </para>
    /// <para>
    /// <see cref="SubstrateProcessingState.NeedsProcessing"/> is not an ending. It is for a substrate with
    /// another step to come, and lets it be moved to where that one happens.
    /// </para>
    /// </remarks>
    public SubstrateResult EndProcessing(string substrateId, SubstrateProcessingState state)
    {
        ArgumentNullException.ThrowIfNull(substrateId);

        if (state is not (SubstrateProcessingState.Processed
            or SubstrateProcessingState.Aborted
            or SubstrateProcessingState.Stopped
            or SubstrateProcessingState.Rejected
            or SubstrateProcessingState.NeedsProcessing))
        {
            throw new ArgumentOutOfRangeException(
                nameof(state),
                state,
                "work ends as Processed, Aborted, Stopped or Rejected, or a step of it with NeedsProcessing; "
                + "Skipped and Lost are not endings of work.");
        }

        lock (_gate)
        {
            if (!TryFind(substrateId, out var substrate, out var refusal))
            {
                return refusal;
            }

            if (substrate.ProcessingState is not SubstrateProcessingState.InProcess)
            {
                return SubstrateResult.Refused(
                    $"substrate '{substrateId}' is {substrate.ProcessingState} and only one that is "
                    + $"{SubstrateProcessingState.InProcess} can finish.");
            }

            MoveProcessing(substrate, state);

            return SubstrateResult.Ok;
        }
    }

    /// <summary>A substrate is not to be processed after all, or not any further.</summary>
    /// <param name="substrateId">Which substrate.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="substrateId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// From <see cref="SubstrateProcessingState.NeedsProcessing"/>, and from
    /// <see cref="SubstrateProcessingState.InProcess"/> when the rest of the work will not be done. A
    /// substrate whose work was broken off is stopped rather than skipped, and the difference matters to
    /// whoever reads the lot afterwards.
    /// </remarks>
    public SubstrateResult Skip(string substrateId)
    {
        ArgumentNullException.ThrowIfNull(substrateId);

        lock (_gate)
        {
            if (!TryFind(substrateId, out var substrate, out var refusal))
            {
                return refusal;
            }

            if (substrate.IsFinished)
            {
                return SubstrateResult.Refused(
                    $"substrate '{substrateId}' is {substrate.ProcessingState}; only one that is "
                    + $"{SubstrateProcessingState.NeedsProcessing} or {SubstrateProcessingState.InProcess} can be skipped.");
            }

            MoveProcessing(substrate, SubstrateProcessingState.Skipped);

            return SubstrateResult.Ok;
        }
    }

    /// <summary>The machine does not know where a substrate is.</summary>
    /// <param name="substrateId">Which substrate.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="substrateId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// The location it was at is emptied: a location that holds a substrate nobody can find is worse than
    /// an empty one, because a robot will believe it.
    /// </para>
    /// <para>
    /// <strong>Refused once its work is over.</strong> E90 has no way from one ending to another, and
    /// "lost" written over "processed" would tell a host that the wafer never was.
    /// <see cref="AcknowledgeRemoval"/> says that such a one is gone, and says nothing else about it.
    /// </para>
    /// </remarks>
    public SubstrateResult Lose(string substrateId)
    {
        ArgumentNullException.ThrowIfNull(substrateId);

        lock (_gate)
        {
            if (!TryFind(substrateId, out var substrate, out var refusal))
            {
                return refusal;
            }

            if (substrate.ProcessingState is SubstrateProcessingState.Lost)
            {
                return SubstrateResult.Ok;
            }

            if (substrate.IsFinished)
            {
                return SubstrateResult.Refused(
                    $"substrate '{substrateId}' is {substrate.ProcessingState}, and that stays true of one nobody "
                    + "can find; say that it is gone instead.");
            }

            Depart(substrate, _timeProvider.GetUtcNow());
            Vacate(substrate);

            substrate.LocationId = string.Empty;

            MoveProcessing(substrate, SubstrateProcessingState.Lost);

            return SubstrateResult.Ok;
        }
    }

    /// <summary>The machine has read the identifier off a substrate, or has failed to.</summary>
    /// <param name="substrateId">Which substrate it was taken for.</param>
    /// <param name="acquiredId">What was read, or <see langword="null"/> when nothing could be.</param>
    /// <returns>Whether it was allowed. Another identifier than the substrate's is not a refusal.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="substrateId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// The one it was taken for is <see cref="SubstrateIdState.Confirmed"/>. Another, or none, is
    /// <see cref="SubstrateIdState.WaitingForHost"/>: a host says with <see cref="Proceed"/> or
    /// <see cref="Cancel"/> what becomes of it. E90 has no way back from there, so a machine that reads
    /// twice does that before it says anything. Where one read is not compared letter for letter - a check
    /// digit, a prefix - the machine takes that off first.
    /// </remarks>
    public SubstrateResult ReportId(string substrateId, string? acquiredId)
    {
        ArgumentNullException.ThrowIfNull(substrateId);

        lock (_gate)
        {
            if (!TryFind(substrateId, SubstrateIdState.NotConfirmed, out var substrate, out var refusal))
            {
                return refusal;
            }

            substrate.AcquiredId = acquiredId ?? string.Empty;

            if (string.Equals(acquiredId, substrateId, StringComparison.Ordinal))
            {
                MoveId(substrate, SubstrateIdState.Confirmed, SubstrateTransition.NotConfirmedToConfirmed);
            }
            else
            {
                MoveId(
                    substrate,
                    SubstrateIdState.WaitingForHost,
                    acquiredId is null
                        ? SubstrateTransition.NotConfirmedToWaitingUnread
                        : SubstrateTransition.NotConfirmedToWaitingWithAnother);
            }

            return SubstrateResult.Ok;
        }
    }

    /// <summary>A host says that a substrate is the one it was taken for - E90's <c>ProceedWithSubstrate</c>.</summary>
    /// <param name="substrateId">Which substrate.</param>
    /// <returns>Whether it was allowed. Only one that is <see cref="SubstrateIdState.WaitingForHost"/> can be.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="substrateId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Neither manual prints a message for it, so how a host says so is the application's: a remote command,
    /// for example.
    /// </remarks>
    public SubstrateResult Proceed(string substrateId)
        => Answer(substrateId, SubstrateIdState.Confirmed, SubstrateTransition.WaitingToConfirmed);

    /// <summary>A host says that a substrate is not the one it was taken for - E90's <c>CancelSubstrate</c>.</summary>
    /// <param name="substrateId">Which substrate.</param>
    /// <returns>Whether it was allowed. Only one that is <see cref="SubstrateIdState.WaitingForHost"/> can be.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="substrateId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// There is no work on it any more, and nothing else happens to it: to skip it and to take it back is
    /// the machine's, with <see cref="Skip"/> and <see cref="MoveTo"/>.
    /// </remarks>
    public SubstrateResult Cancel(string substrateId)
        => Answer(substrateId, SubstrateIdState.ConfirmationFailed, SubstrateTransition.WaitingToConfirmationFailed);

    /// <summary>The reader of identifiers can be used, or cannot any more.</summary>
    /// <param name="isAvailable">Whether it can.</param>
    /// <returns>Whether it was allowed. A machine without <see cref="HasIdReader"/> has none.</returns>
    /// <remarks>E90 wants an event for each from a machine that has one. Saying the same again raises nothing.</remarks>
    public SubstrateResult SetIdReaderAvailable(bool isAvailable)
    {
        lock (_gate)
        {
            if (!HasIdReader)
            {
                return SubstrateResult.Refused("this machine reads no substrate identifiers.");
            }

            if (IsIdReaderAvailable != isAvailable)
            {
                IsIdReaderAvailable = isAvailable;
                IdReaderChanged?.Invoke(this, new SubstrateIdReaderChangedEventArgs { IsAvailable = isAvailable });
            }

            return SubstrateResult.Ok;
        }
    }

    /// <summary>Forgets a substrate that has left the machine the way it was meant to.</summary>
    /// <param name="substrateId">Which substrate.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="substrateId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// A machine does not track a wafer for ever, and E90 ends a substrate's life when it leaves.
    /// Allowed once it is <see cref="SubstrateTransportState.AtDestination"/> or
    /// <see cref="SubstrateProcessingState.Lost"/>, and refused otherwise: forgetting a substrate that is
    /// still on a chuck is how a machine ends up with a wafer nobody is tracking. For one that did not
    /// leave that way there is <see cref="AcknowledgeRemoval"/>.
    /// </remarks>
    public SubstrateResult Remove(string substrateId)
    {
        ArgumentNullException.ThrowIfNull(substrateId);

        lock (_gate)
        {
            if (!TryFind(substrateId, out var substrate, out var refusal))
            {
                return refusal;
            }

            if (substrate.TransportState is not SubstrateTransportState.AtDestination
                && substrate.ProcessingState is not SubstrateProcessingState.Lost)
            {
                return SubstrateResult.Refused(
                    $"substrate '{substrateId}' is {substrate.TransportState} and "
                    + $"{substrate.ProcessingState}; only one at its destination or lost can be forgotten.");
            }

            Forget(
                substrate,
                substrate.ProcessingState is SubstrateProcessingState.Lost
                    ? SubstrateTransition.Removed
                    : SubstrateTransition.RemovedFromDestination);

            return SubstrateResult.Ok;
        }
    }

    /// <summary>Forgets a substrate because somebody says that it is gone, wherever it was.</summary>
    /// <param name="substrateId">Which substrate.</param>
    /// <returns>Whether it was allowed, which is whether the substrate was there.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="substrateId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// E90's transition 9, from any state: a wafer that an operator took off the chuck, one that broke, or
    /// one whose carrier left the machine with it untouched. The tracker cannot check it, so whoever calls
    /// this answers for it. What had been done to the substrate is still on it in the event.
    /// </remarks>
    public SubstrateResult AcknowledgeRemoval(string substrateId)
    {
        ArgumentNullException.ThrowIfNull(substrateId);

        lock (_gate)
        {
            if (!TryFind(substrateId, out var substrate, out var refusal))
            {
                return refusal;
            }

            Forget(substrate, SubstrateTransition.Removed);

            return SubstrateResult.Ok;
        }
    }

    // ------------------------------------------------------------------- the pieces

    /// <summary>Works out the transport state from where the substrate has arrived.</summary>
    /// <remarks>
    /// An empty destination is the source: both manuals print that. Where the two are one place, a
    /// substrate that still needs work has only been put back.
    /// </remarks>
    private static SubstrateTransportState TransportStateFor(Substrate substrate, string locationId)
        => TransportStateFor(substrate.SourceLocationId, substrate.DestinationLocationId, substrate.IsFinished, locationId);

    private static SubstrateTransportState TransportStateFor(string source, string destination, bool isFinished, string locationId)
    {
        var isSource = string.Equals(source, locationId, StringComparison.Ordinal);
        var isDestination = destination.Length > 0
            ? string.Equals(destination, locationId, StringComparison.Ordinal)
            : isSource;

        if (isDestination && (isFinished || !isSource))
        {
            return SubstrateTransportState.AtDestination;
        }

        return isSource ? SubstrateTransportState.AtSource : SubstrateTransportState.AtWork;
    }

    /// <summary>Why a substrate cannot be at a location, or <see langword="null"/> when it can.</summary>
    private string? WhyNotTo(Substrate substrate, string locationId)
        => substrate.ProcessingState is SubstrateProcessingState.Lost
            ? $"substrate '{substrate.SubstrateId}' is {SubstrateProcessingState.Lost}."
            : substrate.ProcessingState is SubstrateProcessingState.InProcess
                ? $"substrate '{substrate.SubstrateId}' is {SubstrateProcessingState.InProcess} and cannot be moved."
                : !_locations.TryGetValue(locationId, out var location)
                    ? $"there is no location '{locationId}'."
                    : location.SubstrateId is { } holds && holds != substrate.SubstrateId
                        ? $"location '{locationId}' already holds substrate '{holds}'."
                        : null;

    /// <summary>Which of E90's transitions a change of transport state is.</summary>
    private static SubstrateTransition TransitionOf(SubstrateTransportState previous, SubstrateTransportState next)
        => (previous, next) switch
        {
            (SubstrateTransportState.AtSource, _) => SubstrateTransition.SourceToWork,
            (SubstrateTransportState.AtWork, SubstrateTransportState.AtSource) => SubstrateTransition.WorkToSource,
            (SubstrateTransportState.AtWork, SubstrateTransportState.AtDestination) => SubstrateTransition.WorkToDestination,
            (SubstrateTransportState.AtWork, _) => SubstrateTransition.WorkToWork,
            (_, SubstrateTransportState.AtWork) => SubstrateTransition.DestinationToWork,
            _ => SubstrateTransition.DestinationToSource,
        };

    /// <summary>Which of E90's transitions a change of processing state is.</summary>
    private static SubstrateTransition TransitionOf(SubstrateProcessingState previous, SubstrateProcessingState next)
        => (previous, next) switch
        {
            (SubstrateProcessingState.NeedsProcessing, SubstrateProcessingState.InProcess) => SubstrateTransition.NeedsProcessingToInProcess,
            (SubstrateProcessingState.NeedsProcessing, _) => SubstrateTransition.NeedsProcessingToComplete,
            (_, SubstrateProcessingState.NeedsProcessing) => SubstrateTransition.InProcessToNeedsProcessing,
            _ => SubstrateTransition.InProcessToComplete,
        };

    /// <summary>Writes down when a substrate left the place it is at.</summary>
    /// <remarks>
    /// A list of its own each time, because the one before may be in somebody's hands. One restored from a
    /// snapshot with no history in it has no entry to end.
    /// </remarks>
    private static void Depart(Substrate substrate, DateTimeOffset now)
    {
        if (substrate.History is [.., { TimeOut: null } last])
        {
            substrate.History = [.. substrate.History.SkipLast(1), last with { TimeOut = now }];
        }
    }

    /// <summary>Writes down when a substrate came to the place it is at.</summary>
    private void Arrive(Substrate substrate, DateTimeOffset now)
    {
        List<SubstrateVisit> history = [.. substrate.History, new SubstrateVisit(substrate.LocationId, now)];
        var excess = history.Count - _historyCapacity;

        if (excess > 0)
        {
            history.RemoveRange(1, excess);
        }

        substrate.History = [.. history];
    }

    /// <summary>Empties the place a substrate is at, if it is at one.</summary>
    private void Vacate(Substrate substrate)
    {
        if (_locations.TryGetValue(substrate.LocationId, out var location)
            && string.Equals(location.SubstrateId, substrate.SubstrateId, StringComparison.Ordinal))
        {
            Empty(location);
        }
    }

    /// <summary>Stops tracking a substrate, and says so when nothing can find it any more.</summary>
    private void Forget(Substrate substrate, SubstrateTransition transition)
    {
        Vacate(substrate);

        _substrates.Remove(substrate.SubstrateId);

        Raise(
            substrate,
            SubstrateStateMachine.TransportState,
            transition,
            (int)substrate.TransportState,
            current: null);
    }

    private bool TryFind(
        string substrateId,
        [NotNullWhen(true)] out Substrate? substrate,
        out SubstrateResult refusal)
    {
        if (!_substrates.TryGetValue(substrateId, out substrate))
        {
            refusal = SubstrateResult.Refused($"there is no substrate '{substrateId}'.");

            return false;
        }

        refusal = SubstrateResult.Ok;

        return true;
    }

    /// <summary>Finds a substrate whose identifier is in one state.</summary>
    private bool TryFind(
        string substrateId,
        SubstrateIdState state,
        [NotNullWhen(true)] out Substrate? substrate,
        out SubstrateResult refusal)
    {
        if (!TryFind(substrateId, out substrate, out refusal))
        {
            return false;
        }

        if (substrate.IdState != state)
        {
            refusal = SubstrateResult.Refused(substrate.IdState is { } now
                ? $"the identifier of substrate '{substrateId}' is {now}, and this is for one that is {state}."
                : $"nobody reads the identifier of substrate '{substrateId}'.");

            return false;
        }

        return true;
    }

    /// <summary>Takes a host's answer about a substrate that waits for one.</summary>
    private SubstrateResult Answer(string substrateId, SubstrateIdState next, SubstrateTransition transition)
    {
        ArgumentNullException.ThrowIfNull(substrateId);

        lock (_gate)
        {
            if (!TryFind(substrateId, SubstrateIdState.WaitingForHost, out var substrate, out var refusal))
            {
                return refusal;
            }

            MoveId(substrate, next, transition);

            return SubstrateResult.Ok;
        }
    }

    private void Fill(SubstrateLocation location, string substrateId)
    {
        var previous = location.State;

        location.State = SubstrateLocationState.Occupied;
        location.SubstrateId = substrateId;

        if (previous != SubstrateLocationState.Occupied)
        {
            Raise(location, previous, SubstrateLocationState.Occupied);
        }
    }

    private void Empty(SubstrateLocation location, bool isStaying = false)
    {
        var previous = location.State;

        location.State = SubstrateLocationState.Unoccupied;
        location.SubstrateId = null;

        if (previous != SubstrateLocationState.Unoccupied && !isStaying)
        {
            Raise(location, previous, SubstrateLocationState.Unoccupied);
        }
    }

    /// <summary>Makes a batch location what its positions are, and says so when that is another state.</summary>
    private void Follow(SubstrateBatchLocation batch)
    {
        var previous = batch.State;
        var current = batch.Positions.Any(static position => position.State is SubstrateLocationState.Occupied)
            ? SubstrateLocationState.Occupied
            : SubstrateLocationState.Unoccupied;

        if (previous == current)
        {
            return;
        }

        batch.State = current;

        if (!batch.AreEventsDisabled)
        {
            BatchLocationChanged?.Invoke(this, new SubstrateBatchLocationChangedEventArgs
            {
                BatchLocation = batch,
                Previous = previous,
                Current = current,
            });
        }
    }

    private void MoveTransport(Substrate substrate, SubstrateTransportState next)
    {
        var previous = substrate.TransportState;
        substrate.TransportState = next;

        Raise(substrate, SubstrateStateMachine.TransportState, TransitionOf(previous, next), (int)previous, (int)next);
    }

    private void MoveProcessing(Substrate substrate, SubstrateProcessingState next)
    {
        var previous = substrate.ProcessingState;
        substrate.ProcessingState = next;

        Raise(substrate, SubstrateStateMachine.ProcessingState, TransitionOf(previous, next), (int)previous, (int)next);
    }

    private void MoveId(Substrate substrate, SubstrateIdState next, SubstrateTransition transition)
    {
        var previous = substrate.IdState;
        substrate.IdState = next;

        Raise(substrate, SubstrateStateMachine.IdState, transition, (int?)previous, (int)next);
    }

    /// <summary>Raises a substrate transition, after the substrate has already moved.</summary>
    /// <remarks>After, so a handler reading the substrate sees the state the event announces.</remarks>
    private void Raise(
        Substrate substrate,
        SubstrateStateMachine machine,
        SubstrateTransition transition,
        int? previous,
        int? current)
        => SubstrateStateChanged?.Invoke(this, new SubstrateStateChangedEventArgs
        {
            Substrate = substrate,
            StateMachine = machine,
            Transition = transition,
            Previous = previous,
            Current = current,
        });

    private void Raise(SubstrateLocation location, SubstrateLocationState previous, SubstrateLocationState current)
    {
        if (location.Batch is { } batch)
        {
            Follow(batch);

            return;
        }

        if (location.AreEventsDisabled)
        {
            return;
        }

        LocationChanged?.Invoke(this, new SubstrateLocationChangedEventArgs
        {
            Location = location,
            Previous = previous,
            Current = current,
        });
    }
}
