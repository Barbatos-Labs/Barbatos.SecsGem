// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Carriers;
using Barbatos.SecsGem.ControlJobs;
using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.Substrates;

namespace Barbatos.SecsGem.MaterialFlow;

/// <summary>Gives the wafers of a control job the destinations its host asked for.</summary>
/// <remarks>
/// <para>
/// A host says in E94 where material goes when it is done: slot for slot in <c>MtrlOutSpec</c>, and by how it
/// came out in <c>MtrlOutByStatus</c>. The wafers are E90's and have a <c>SubstDestination</c> each. Neither
/// standard joins the two.
/// </para>
/// <para>
/// A destination is where a wafer is to go. This bridge moves none.
/// </para>
/// <para>
/// Attached, it listens to the control jobs and to <see cref="CarrierSubstrateBridge.Opened"/>. Its handlers
/// run inside the locks of whoever raised the event and go on to the substrates, which come last.
/// <see cref="Grade"/> also asks the carriers, so it is not to be called from a handler of the control jobs or
/// of the substrates.
/// </para>
/// </remarks>
public sealed class ControlJobSubstrateBridge
{
    private readonly CarrierManager _carriers;
    private readonly ControlJobManager _jobs;
    private readonly SubstrateTracker _substrates;
    private readonly CarrierSubstrateBridge _wafers;
#if NET9_0_OR_GREATER
    private readonly Lock _gate = new();
#else
    private readonly object _gate = new();
#endif

    /// <summary>Creates a bridge. It listens to nothing until <see cref="Attach"/>.</summary>
    /// <param name="carriers">The carriers, for how many slots one has.</param>
    /// <param name="jobs">The control jobs.</param>
    /// <param name="substrates">The wafers.</param>
    /// <param name="wafers">The bridge that made the wafers, whose names for them and for their slots are used.</param>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public ControlJobSubstrateBridge(
        CarrierManager carriers,
        ControlJobManager jobs,
        SubstrateTracker substrates,
        CarrierSubstrateBridge wafers)
    {
        _carriers = carriers ?? throw new ArgumentNullException(nameof(carriers));
        _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
        _substrates = substrates ?? throw new ArgumentNullException(nameof(substrates));
        _wafers = wafers ?? throw new ArgumentNullException(nameof(wafers));
    }

    /// <summary>Raised after the bridge by itself has looked at the output of a job that names one.</summary>
    /// <remarks>Raised inside the lock of whoever woke the bridge. Queue the work; do not call back in.</remarks>
    public event EventHandler<ControlJobSubstrateEventArgs>? Directed;

    /// <summary>Whether it is listening.</summary>
    public bool IsAttached { get; private set; }

    /// <summary>Listens, so that a job that starts sends its wafers by itself. Attaching twice listens once.</summary>
    /// <remarks>
    /// The wafers of a carrier that comes in while the job is running are sent when they are made, and those
    /// whose destination a host left empty when it says one.
    /// </remarks>
    public void Attach()
    {
        lock (_gate)
        {
            if (!IsAttached)
            {
                _jobs.JobStateChanged += OnJobStateChanged;
                _jobs.JobChanged += OnJobChanged;
                _wafers.Opened += OnCarrierOpened;
                IsAttached = true;
            }
        }
    }

    /// <summary>Stops listening. The destinations that were given stay.</summary>
    public void Detach()
    {
        lock (_gate)
        {
            if (IsAttached)
            {
                _jobs.JobStateChanged -= OnJobStateChanged;
                _jobs.JobChanged -= OnJobChanged;
                _wafers.Opened -= OnCarrierOpened;
                IsAttached = false;
            }
        }
    }

    /// <summary>Gives each wafer the destination <c>MtrlOutSpec</c> has for it.</summary>
    /// <param name="controlJobId">Which job, in any state.</param>
    /// <returns>Where each went. A job that names no output has sent nothing.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="controlJobId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// A source named without slots is all of its carrier's, in ascending order, and a destination named
    /// without slots is the same slots as the source.
    /// </para>
    /// <para>
    /// A wafer whose status <c>MtrlOutByStatus</c> has a place for is passed over: how it came out is the later
    /// word.
    /// </para>
    /// </remarks>
    public ControlJobSubstrateResult Direct(string controlJobId)
    {
        ArgumentNullException.ThrowIfNull(controlJobId);

        return _jobs.Find(controlJobId) is { } job
            ? Direct(job, carrierId: null)
            : ControlJobSubstrateResult.Denied(controlJobId, $"there is no control job '{controlJobId}'.");
    }

    /// <summary>Says how a wafer came out, and sends it where the job sends such ones.</summary>
    /// <param name="controlJobId">Which job.</param>
    /// <param name="substrateId">Which wafer.</param>
    /// <param name="materialStatus">How it came out - <c>MaterialStatus</c>, a number of the machine's own.</param>
    /// <returns>Where it went. A status the job says nothing about leaves the destination as it is.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// The slot is the first in the order the host gave that no other wafer is in or is on its way to. One the
    /// wafer is on its way to already is kept, so the same grade twice is the same slot.
    /// </para>
    /// <para>
    /// A host that names a carrier and no slots means any free one. How many there are is in the carrier's slot
    /// map, so a carrier whose map is not agreed yet takes nothing this way.
    /// </para>
    /// <para>
    /// A wafer that finds no place has its status all the same, and is in
    /// <see cref="ControlJobSubstrateResult.Refused"/>.
    /// </para>
    /// </remarks>
    public ControlJobSubstrateResult Grade(string controlJobId, string substrateId, byte materialStatus)
    {
        ArgumentNullException.ThrowIfNull(controlJobId);
        ArgumentNullException.ThrowIfNull(substrateId);

        if (_jobs.Find(controlJobId) is not { } job)
        {
            return ControlJobSubstrateResult.Denied(controlJobId, $"there is no control job '{controlJobId}'.");
        }

        var destinations = job.MaterialOutputByStatus
            .Where(output => output.MaterialStatus == materialStatus)
            .Select(static output => output.Destination)
            .ToArray();
        List<string> places = [];
        List<string> unread = [];

        // The carriers are asked before the lock of this bridge is taken.
        foreach (var destination in destinations.OfType<ControlJobSlots>())
        {
            IReadOnlyList<byte> slots = destination.Slots;

            if (slots.Count == 0)
            {
                if (_carriers.FindCarrier(destination.CarrierId) is not { SlotMapStatus: CarrierSlotMapStatus.SlotMapVerificationOk } carrier)
                {
                    unread.Add(destination.CarrierId);
                    continue;
                }

                slots = AllSlots(carrier.SlotMap.Count);
            }

            places.AddRange(slots
                .Select(slot => _wafers.Options.SlotLocationName(destination.CarrierId, slot))
                .Where(static name => name.Length > 0));
        }

        lock (_gate)
        {
            var graded = _substrates.Describe(substrateId, materialStatus: materialStatus);

            if (!graded.IsAccepted)
            {
                return ControlJobSubstrateResult.Denied(controlJobId, graded.Reason);
            }

            Outcome outcome = new();

            if (destinations.Length > 0 && destinations.All(static one => one is null))
            {
                outcome.Undecided.Add(substrateId);
            }
            else if (destinations.Length > 0)
            {
                var others = _substrates.Substrates.Where(other => other.SubstrateId != substrateId).ToArray();
                var taken = others.Select(static other => other.LocationId)
                    .Concat(others.Select(DestinationOf))
                    .ToHashSet(StringComparer.Ordinal);
                var current = _substrates.FindSubstrate(substrateId) is { } substrate ? DestinationOf(substrate) : string.Empty;
                var free = places.Where(place => !taken.Contains(place)).ToArray();

                if (free.Length > 0)
                {
                    Send(substrateId, free.Contains(current, StringComparer.Ordinal) ? current : free[0], outcome);
                }
                else
                {
                    outcome.Refused[substrateId] = unread.Count > 0
                        ? $"the slot map of carrier '{unread[0]}' is not agreed, so nobody knows which slots are free."
                        : $"no slot that material of status {materialStatus} goes to is free.";
                }
            }

            return outcome.For(controlJobId);
        }
    }

    /// <summary>Whether the output a host asks for can be followed.</summary>
    /// <param name="controlJobId">Which job. One that is being created is not there yet.</param>
    /// <param name="properties">What was said about it. What was not said is taken from the job.</param>
    /// <returns>What is wrong, or <see langword="null"/>. For <see cref="ControlJobManager.CheckProperties"/>.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <remarks>
    /// Refused are a destination with no source, a source that is not one of the job's carriers where it names
    /// any, a destination with another number of slots than its source, and a slot that is named twice on one
    /// side.
    /// </remarks>
    public ServiceError? Check(string controlJobId, ControlJobProperties properties)
    {
        ArgumentNullException.ThrowIfNull(controlJobId);
        ArgumentNullException.ThrowIfNull(properties);

        var job = _jobs.Find(controlJobId);
        var carriers = properties.Carriers ?? job?.Carriers ?? [];
        HashSet<(string, byte)> sources = [];
        HashSet<(string, byte)> destinations = [];

        foreach (var move in properties.MaterialOutput ?? job?.MaterialOutput ?? [])
        {
            if (move.Source is not { } source)
            {
                if (move.Destination is not null)
                {
                    return Wrong($"material goes to {move.Destination} and nobody said from where.");
                }

                continue;
            }

            if (carriers.Count > 0 && !carriers.Contains(source.CarrierId, StringComparer.Ordinal))
            {
                return Wrong($"material comes from '{source.CarrierId}', which is no carrier of this job.");
            }

            if (Again(source.CarrierId, source.Slots, sources) is { } twice)
            {
                return Wrong($"slot {twice} of '{source.CarrierId}' is a source twice.");
            }

            if (move.Destination is not { } destination)
            {
                continue;
            }

            if (source.Slots.Count > 0 && destination.Slots.Count > 0 && source.Slots.Count != destination.Slots.Count)
            {
                return Wrong($"{source} and {destination} have not the same number of slots.");
            }

            var slots = destination.Slots.Count > 0 ? destination.Slots : source.Slots;

            if (Again(destination.CarrierId, slots, destinations) is { } again)
            {
                return Wrong($"slot {again} of '{destination.CarrierId}' is a destination twice.");
            }
        }

        return null;
    }

    // --------------------------------------------------------------- the pieces

    /// <summary>What has become of the wafers so far.</summary>
    private sealed class Outcome
    {
        public Dictionary<string, string> Destinations { get; } = new(StringComparer.Ordinal);

        public List<string> Undecided { get; } = [];

        public List<string> Missing { get; } = [];

        public Dictionary<string, string> Refused { get; } = new(StringComparer.Ordinal);

        public ControlJobSubstrateResult For(string controlJobId) => new()
        {
            IsAccepted = true,
            ControlJobId = controlJobId,
            Destinations = Destinations,
            Undecided = Undecided,
            Missing = Missing,
            Refused = Refused,
        };
    }

    private static ServiceError Wrong(string what) => new(ServiceErrorCodes.ParametersImproperlySpecified, what);

    /// <summary>The first slot that has been named before, or <see langword="null"/>.</summary>
    private static byte? Again(string carrierId, IReadOnlyList<byte> slots, HashSet<(string, byte)> named)
    {
        foreach (var slot in slots)
        {
            if (!named.Add((carrierId, slot)))
            {
                return slot;
            }
        }

        return null;
    }

    private static IReadOnlyList<byte> AllSlots(int count)
        => [.. Enumerable.Range(1, Math.Min(count, byte.MaxValue)).Select(static slot => (byte)slot)];

    /// <summary>Where a wafer is going. E90 has no destination mean the place it came from.</summary>
    private static string DestinationOf(Substrate substrate)
        => substrate.DestinationLocationId.Length > 0 ? substrate.DestinationLocationId : substrate.SourceLocationId;

    private ControlJobSubstrateResult Direct(ControlJob job, string? carrierId)
    {
        Outcome outcome = new();

        lock (_gate)
        {
            foreach (var move in job.MaterialOutput)
            {
                if (move.Source is { } source && (carrierId ?? source.CarrierId) == source.CarrierId)
                {
                    Direct(job, source, move.Destination, outcome);
                }
            }
        }

        return outcome.For(job.ControlJobId);
    }

    private void Direct(ControlJob job, ControlJobSlots source, ControlJobSlots? destination, Outcome outcome)
    {
        var isWhole = source.Slots.Count == 0;
        var slots = isWhole ? AllSlots(byte.MaxValue) : source.Slots;
        var isThere = false;

        for (var index = 0; index < slots.Count; index++)
        {
            var name = _wafers.Options.SubstrateName(source.CarrierId, slots[index]);

            if (_substrates.FindSubstrate(name) is not { } substrate)
            {
                if (!isWhole)
                {
                    outcome.Missing.Add(name);
                }

                continue;
            }

            isThere = true;

            if (job.MaterialOutputByStatus.Any(output => output.MaterialStatus == substrate.MaterialStatus))
            {
                continue;
            }

            if (destination is null)
            {
                outcome.Undecided.Add(name);
            }
            else if (destination.Slots.Count > 0 && index >= destination.Slots.Count)
            {
                outcome.Refused[name] = $"{destination} has no slot for it.";
            }
            else
            {
                Send(
                    name,
                    _wafers.Options.SlotLocationName(
                        destination.CarrierId,
                        destination.Slots.Count > 0 ? destination.Slots[index] : slots[index]),
                    outcome);
            }
        }

        if (isWhole && !isThere)
        {
            outcome.Missing.Add(source.CarrierId);
        }
    }

    private void Send(string substrateId, string locationId, Outcome outcome)
    {
        if (locationId.Length == 0)
        {
            outcome.Refused[substrateId] = "the naming convention gave an empty name.";
            return;
        }

        // An empty slot has no location until something is to go there.
        _substrates.AddLocation(locationId);

        var sent = _substrates.Describe(substrateId, destinationLocationId: locationId);

        if (sent.IsAccepted)
        {
            outcome.Destinations[substrateId] = locationId;
        }
        else
        {
            outcome.Refused[substrateId] = sent.Reason;
        }
    }

    private void DirectByItself(ControlJob job, string? carrierId)
    {
        if (job.MaterialOutput.Any(move => move.Source is { } source && (carrierId ?? source.CarrierId) == source.CarrierId))
        {
            // Outside the call below, whose arguments are not evaluated while nobody listens.
            var result = Direct(job, carrierId);

            Directed?.Invoke(this, new ControlJobSubstrateEventArgs { Result = result });
        }
    }

    private void OnJobStateChanged(object? sender, ControlJobStateChangedEventArgs arguments)
    {
        if (arguments.Transition is ControlJobTransition.SelectedToExecuting or ControlJobTransition.WaitingForStartToExecuting)
        {
            DirectByItself(arguments.Job, carrierId: null);
        }
    }

    private void OnJobChanged(object? sender, ControlJobChangedEventArgs arguments)
    {
        if (arguments.Job.IsActive && arguments.Properties.MaterialOutput is not null)
        {
            DirectByItself(arguments.Job, carrierId: null);
        }
    }

    private void OnCarrierOpened(object? sender, CarrierSubstrateEventArgs arguments)
    {
        foreach (var job in _jobs.Jobs)
        {
            if (job.State is ControlJobState.Executing or ControlJobState.Paused)
            {
                DirectByItself(job, arguments.Result.CarrierId);
            }
        }
    }
}
