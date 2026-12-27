// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.Carriers;

/// <summary>
/// The carriers and load ports a machine has, and E87's rules about what may happen to them.
/// </summary>
/// <remarks>
/// <para>
/// This is the package. Everything else - the message handlers, the object provider, the
/// registration - is plumbing around this class, and this class has no connection. A state machine is
/// the one part of a protocol stack that can be tested exhaustively without a wire.
/// </para>
/// <para>
/// <strong>What "enforced" means.</strong> Every method that would move a state checks whether E87
/// allows that move from the state the thing is in, and refuses with a code and a text that names the
/// state that refused. A carrier cannot be accessed before its identifier and its slot map are agreed; a
/// port cannot be bound while something is on it; a finished carrier cannot be accessed again.
/// </para>
/// <para>
/// <strong>The machine says what happened, and not what it thinks of it.</strong> It places a carrier,
/// reads the label and reads the slot map. Whether the label is the expected one is decided here, from
/// what the host said before, and everything that is not expected waits for the host. A machine that
/// runs without one gives the host's answer itself, with <see cref="Perform(CarrierActionRequest)"/>.
/// </para>
/// <para>
/// <strong>On provenance.</strong> E87 defines behaviour, and the catalogue has only its messages. The
/// states, what each action needs and which code refuses it follow a manufacturer's published manual for
/// its own E87 software. Where that is silent the rule is this library's, and says so.
/// </para>
/// <para>
/// Thread safety: one lock around every transition. The events are raised inside it, so a handler should
/// queue work and not transact.
/// </para>
/// </remarks>
public sealed class CarrierManager
{
    private readonly Dictionary<string, Carrier> _carriers = new(StringComparer.Ordinal);
    private readonly SortedDictionary<byte, LoadPort> _ports = [];
    private readonly SortedDictionary<string, CarrierStorageLocation> _storage = new(StringComparer.Ordinal);
    private readonly List<CarrierOutRequest> _outQueue = [];
    private bool _bypassReadId;
#if NET9_0_OR_GREATER
    private readonly Lock _gate = new();
#else
    private readonly object _gate = new();
#endif

    /// <summary>Raised when a carrier begins: announced, bound, read or named by the host.</summary>
    /// <remarks>
    /// Raised inside the manager's lock. Queue the work; do not call back in. The states it begins in
    /// follow as three <see cref="CarrierStateChanged"/>.
    /// </remarks>
    public event EventHandler<CarrierEventArgs>? CarrierCreated;

    /// <summary>Raised when a carrier ends: gone from the machine, taken back or started over.</summary>
    /// <remarks>Raised inside the manager's lock. Queue the work; do not call back in.</remarks>
    public event EventHandler<CarrierEventArgs>? CarrierRemoved;

    /// <summary>Raised after one of a carrier's state machines moves.</summary>
    /// <remarks>Raised inside the manager's lock. Queue the work; do not call back in.</remarks>
    public event EventHandler<CarrierStateChangedEventArgs>? CarrierStateChanged;

    /// <summary>Raised after one of a load port's state machines moves.</summary>
    /// <remarks>
    /// Raised inside the manager's lock. Queue the work; do not call back in. A port that gets another
    /// carrier than the one it was bound to goes from associated to associated, which is a move too.
    /// </remarks>
    public event EventHandler<PortStateChangedEventArgs>? PortStateChanged;

    /// <summary>Raised after a carrier went from one place in the machine to another.</summary>
    /// <remarks>Raised inside the manager's lock. Queue the work; do not call back in.</remarks>
    public event EventHandler<CarrierLocationChangedEventArgs>? CarrierLocationChanged;

    /// <summary>Raised when the label of a carrier could not be read and its port expected nobody by name.</summary>
    /// <remarks>
    /// Raised inside the manager's lock. Queue the work; do not call back in. There is no carrier yet, so
    /// no transition says it: the host learns of it by this, and names the carrier with
    /// <c>ProceedWithCarrier</c> or <c>CancelCarrier</c>. On a port that is bound it is
    /// <see cref="CarrierTransition.IdNotReadToWaitingForHost"/> instead.
    /// </remarks>
    public event EventHandler<PortEventArgs>? CarrierIdReadFailed;

    /// <summary>Raised when a carrier is on a port that has no working reader and expected nobody by name.</summary>
    /// <remarks>
    /// Raised inside the manager's lock. Queue the work; do not call back in. The host answers it as it does
    /// <see cref="CarrierIdReadFailed"/>.
    /// </remarks>
    public event EventHandler<PortEventArgs>? UnknownCarrierId;

    /// <summary>Raised when a label says the name of a carrier that is already here.</summary>
    /// <remarks>
    /// Raised inside the manager's lock. Queue the work; do not call back in. The reading is refused and
    /// nothing changes; what is on the port has to be unloaded.
    /// </remarks>
    public event EventHandler<PortEventArgs>? DuplicateCarrierId;

    /// <summary>Raised when the reader of a port stops working, or works again.</summary>
    /// <remarks>
    /// Raised inside the manager's lock. Queue the work; do not call back in.
    /// <see cref="LoadPort.IsIdReaderAvailable"/> says which.
    /// </remarks>
    public event EventHandler<PortEventArgs>? IdReaderChanged;

    /// <summary>Raised after a carrier action was accepted, with whatever the machine now has to do.</summary>
    /// <remarks>Raised inside the manager's lock. Queue the work; do not call back in.</remarks>
    public event EventHandler<CarrierActionEventArgs>? ActionAccepted;

    /// <summary>Gets or sets whether a bound carrier is let through when there is no reader to check it - <c>BypassReadID</c>.</summary>
    /// <remarks>
    /// <para>
    /// E87 makes this an equipment constant, so a host sets it over stream 2, and the application hands it
    /// on. It is not in a snapshot: the constant is kept where the other constants are.
    /// </para>
    /// <para>
    /// False, which is the default, leaves it to the host. It says nothing about a port that is not bound:
    /// there nobody knows which carrier to let through.
    /// </para>
    /// </remarks>
    public bool BypassReadId
    {
        get
        {
            lock (_gate)
            {
                return _bypassReadId;
            }
        }
        set
        {
            lock (_gate)
            {
                _bypassReadId = value;
            }
        }
    }

    /// <summary>Gets the carriers this machine knows about, those that are only expected included.</summary>
    public IReadOnlyCollection<Carrier> Carriers
    {
        get
        {
            lock (_gate)
            {
                return [.. _carriers.Values];
            }
        }
    }

    /// <summary>Gets the load ports, by number.</summary>
    public IReadOnlyCollection<LoadPort> Ports
    {
        get
        {
            lock (_gate)
            {
                return [.. _ports.Values];
            }
        }
    }

    /// <summary>Gets the places in the machine's buffer, by name. Empty for a machine that has none.</summary>
    public IReadOnlyCollection<CarrierStorageLocation> StorageLocations
    {
        get
        {
            lock (_gate)
            {
                return [.. _storage.Values];
            }
        }
    }

    /// <summary>Gets the carriers the host wants out of the buffer, in the order it asked.</summary>
    /// <remarks>
    /// One leaves the queue when <see cref="FetchCarrier"/> takes it to a port, or when the host changes
    /// its mind.
    /// </remarks>
    public IReadOnlyList<CarrierOutRequest> CarrierOutQueue
    {
        get
        {
            lock (_gate)
            {
                return [.. _outQueue];
            }
        }
    }

    /// <summary>Reads what a variable is made of at one moment, the ports and the places in order.</summary>
    internal T Read<T>(
        Func<IEnumerable<LoadPort>, IEnumerable<CarrierStorageLocation>, IEnumerable<Carrier>, IEnumerable<CarrierOutRequest>, T> read)
    {
        lock (_gate)
        {
            return read(_ports.Values, _storage.Values, _carriers.Values, _outQueue);
        }
    }

    // ------------------------------------------------------------ what the machine has

    /// <summary>Declares a load port. Out of service until something says otherwise.</summary>
    /// <param name="portId">Which port - <c>PTN</c>.</param>
    /// <param name="locationId">What it is called as a place - <c>LOCID</c>. By default <c>LP</c> and the number.</param>
    /// <returns>The port. The one already declared, when there is one.</returns>
    /// <exception cref="ArgumentException"><paramref name="locationId"/> is empty, or another place has that name.</exception>
    /// <remarks>
    /// Ports are the machine's own hardware, so they are declared rather than created by a message. The
    /// four states a port begins in are raised as four <see cref="PortStateChanged"/>, which a handler
    /// added afterwards has missed.
    /// </remarks>
    public LoadPort AddPort(byte portId, string? locationId = null)
    {
        locationId ??= $"LP{portId}";

        lock (_gate)
        {
            if (_ports.TryGetValue(portId, out var existing))
            {
                return existing;
            }

            ThrowIfTaken(locationId);

            var port = new LoadPort(portId, locationId);
            _ports[portId] = port;

            Raise(port, PortStateMachine.TransferState, null, (int)port.TransferState, 1);
            Raise(port, PortStateMachine.AccessMode, null, (int)port.AccessMode, 1);
            Raise(port, PortStateMachine.AssociationState, null, (int)port.AssociationState, 1);
            Raise(port, PortStateMachine.ReservationState, null, (int)port.ReservationState, 1);

            return port;
        }
    }

    /// <summary>Declares a place in the machine's buffer.</summary>
    /// <param name="locationId">What it is called - <c>LOCID</c>.</param>
    /// <returns>The place. The one already declared, when there is one.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="locationId"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="locationId"/> is empty, or a load port has that name.</exception>
    /// <remarks>
    /// A machine that has at least one is what E87 calls internal buffer equipment: a host may ask it to
    /// move carriers out and in.
    /// </remarks>
    public CarrierStorageLocation AddStorageLocation(string locationId)
    {
        ArgumentNullException.ThrowIfNull(locationId);

        lock (_gate)
        {
            if (_storage.TryGetValue(locationId, out var existing))
            {
                return existing;
            }

            ThrowIfTaken(locationId);

            var declared = new CarrierStorageLocation(locationId);
            _storage[locationId] = declared;

            return declared;
        }
    }

    // --------------------------------------------------------- outliving the process

    /// <summary>Writes down everything this manager holds.</summary>
    /// <returns>A faithful record, including the states a restart will not claim again.</returns>
    /// <remarks>
    /// A consistent snapshot: taken under the manager's lock, so it is never half of one
    /// transition and half of the next. What is done with it afterwards - a file, a row, a key -
    /// is the application's, and this package depends on no serializer to make that possible.
    /// </remarks>
    public CarrierManagerSnapshot Capture()
    {
        lock (_gate)
        {
            return new CarrierManagerSnapshot
            {
                Ports = [.. _ports.Values.Select(port => new LoadPortSnapshot
                {
                    PortId = port.PortId,
                    TransferState = port.TransferState,
                    AccessMode = port.AccessMode,
                    AssociationState = port.AssociationState,
                    ReservationState = port.ReservationState,
                    AssociatedCarrierId = port.AssociatedCarrierId,
                    IsOccupied = port.IsOccupied,
                    IsTransferring = port.IsTransferring,
                    IsIdReaderAvailable = port.IsIdReaderAvailable,
                })],
                Carriers = [.. _carriers.Values.Select(carrier => new CarrierSnapshot
                {
                    CarrierId = carrier.CarrierId,
                    IdStatus = carrier.IdStatus,
                    SlotMapStatus = carrier.SlotMapStatus,
                    AccessStatus = carrier.AccessStatus,
                    LocationId = carrier.LocationId,
                    SlotMap = carrier.SlotMap,
                    ContentMap = [.. carrier.ContentMap.Select(content => new CarrierContentSnapshot
                    {
                        LotId = content.LotId,
                        SubstrateId = content.SubstrateId,
                    })],
                    Capacity = carrier.Capacity,
                    SubstrateCount = carrier.SubstrateCount,
                    Usage = carrier.Usage,
                })],
                CarrierOutQueue = [.. _outQueue.Select(wanted => new CarrierOutSnapshot
                {
                    CarrierId = wanted.CarrierId,
                    PortId = wanted.PortId,
                })],
            };
        }
    }

    /// <summary>Reads a snapshot back into a manager that has no carriers yet.</summary>
    /// <param name="snapshot">What <see cref="Capture"/> wrote.</param>
    /// <returns>What came back, and what a restarted machine was not allowed to claim.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// <strong>The rule: what the host told this machine comes back, and what the machine
    /// observed does not.</strong> A reboot does not change what a host asked for, and it says
    /// nothing at all about where the boxes are now.
    /// </para>
    /// <para>
    /// So a port's access mode, whether it is in service, a reservation and a bind whose carrier had not
    /// arrived all come back, and so do the carriers the host wants out. Which carrier was on a port, or in
    /// the buffer, does not: that is sensed, and a machine that has just started has sensed nothing. Every
    /// port that was in service comes back <see cref="PortTransferState.TransferBlocked"/>.
    /// </para>
    /// <para>
    /// A carrier comes back as one the host has announced: unread, with what the host said about it. A
    /// slot map comes back only if it was the host's own. So the machine reads the label again and agrees
    /// it by itself, and asks the host about the slots again unless the host had given them.
    /// </para>
    /// <para>
    /// <strong>A carrier that was in access comes back
    /// <see cref="CarrierAccessStatus.CarrierStopped"/>.</strong> The substrates in it have been touched,
    /// and losing power part way through a carrier is a fault. The two endings come back as themselves,
    /// because they are history rather than a claim about now.
    /// </para>
    /// <para>
    /// <strong>A snapshot does not invent hardware.</strong> A port that this manager was not given with
    /// <see cref="AddPort"/> is reported and skipped.
    /// </para>
    /// <para>
    /// Refused outright for a manager that already has carriers, because merging two beliefs about
    /// the same box has no right answer. Nothing is raised while restoring.
    /// </para>
    /// </remarks>
    public CarrierRestoreReport Restore(CarrierManagerSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        lock (_gate)
        {
            if (_carriers.Count > 0)
            {
                return CarrierRestoreReport.Denied(
                    $"this manager already has {_carriers.Count} carrier(s); a snapshot is read into an empty one.");
            }

            List<string> restored = [];
            Dictionary<string, string> adjusted = new(StringComparer.Ordinal);

            foreach (var carrier in snapshot.Carriers)
            {
                if (carrier.CarrierId.Length > 0)
                {
                    Restore(carrier, adjusted);
                    restored.Add(carrier.CarrierId);
                }
            }

            foreach (var port in snapshot.Ports)
            {
                if (_ports.TryGetValue(port.PortId, out var existing))
                {
                    Restore(port, existing, adjusted);
                    restored.Add($"port {port.PortId}");
                }
                else
                {
                    adjusted[$"port {port.PortId}"] =
                        "the snapshot has this port and this manager does not; ports are declared from "
                        + "configuration, so it was skipped rather than invented.";
                }
            }

            foreach (var wanted in snapshot.CarrierOutQueue)
            {
                if (_carriers.ContainsKey(wanted.CarrierId))
                {
                    _outQueue.Add(new CarrierOutRequest(wanted.CarrierId, wanted.PortId));
                }
            }

            return new CarrierRestoreReport
            {
                IsAccepted = true,
                Restored = restored,
                Adjusted = adjusted,
            };
        }
    }

    private void Restore(CarrierSnapshot carrier, Dictionary<string, string> adjusted)
    {
        var access = carrier.AccessStatus is CarrierAccessStatus.InAccess
            ? CarrierAccessStatus.CarrierStopped
            : carrier.AccessStatus;

        // Until the machine reads a map, the one a carrier has is the host's.
        var hostsMap = carrier.SlotMapStatus is CarrierSlotMapStatus.SlotMapNotRead;

        _carriers[carrier.CarrierId] = new Carrier(carrier.CarrierId)
        {
            AccessStatus = access,
            Capacity = carrier.Capacity,
            SubstrateCount = hostsMap ? carrier.SubstrateCount : (byte)0,
            SlotMap = hostsMap ? [.. carrier.SlotMap] : [],
            ContentMap = [.. carrier.ContentMap.Select(content => new CarrierContent(content.LotId, content.SubstrateId))],
            Usage = carrier.Usage,
        };

        if (access != carrier.AccessStatus)
        {
            adjusted[carrier.CarrierId] =
                $"was {carrier.AccessStatus} when the machine stopped, so it comes back {access}: the "
                + "substrates in it have been touched, and losing power part way through a carrier is a fault.";
        }
        else if (carrier.IdStatus is not CarrierIdStatus.IdNotRead || !hostsMap)
        {
            adjusted[carrier.CarrierId] =
                $"was identifier {carrier.IdStatus}, slot map {carrier.SlotMapStatus}; both go back to "
                + "unread, because a machine that has just started has read nothing.";
        }
        else if (carrier.LocationId.Length > 0)
        {
            adjusted[carrier.CarrierId] = $"was at '{carrier.LocationId}'; where a carrier is, is sensed and not remembered.";
        }
    }

    private void Restore(LoadPortSnapshot port, LoadPort existing, Dictionary<string, string> adjusted)
    {
        existing.AccessMode = port.AccessMode;
        existing.ReservationState = port.ReservationState;
        existing.TransferState = port.TransferState is PortTransferState.OutOfService
            ? PortTransferState.OutOfService
            : PortTransferState.TransferBlocked;

        // A bind is the host's word until the carrier is there. After that the association says what is
        // on the port, and that is not remembered.
        var bound = port.AssociationState is PortAssociationState.Associated
            && !port.IsOccupied
            && port.AssociatedCarrierId is { } carrierId
            && _carriers.ContainsKey(carrierId);

        existing.IsOccupied = false;
        existing.IsTransferring = false;
        existing.AssociationState = bound ? PortAssociationState.Associated : PortAssociationState.NotAssociated;
        existing.AssociatedCarrierId = bound ? port.AssociatedCarrierId : null;

        if (port.IsOccupied)
        {
            adjusted[$"port {port.PortId}"] =
                $"had '{port.AssociatedCarrierId}' on it; which carrier is on a port is sensed, not remembered.";
        }
        else if (port.IsTransferring)
        {
            adjusted[$"port {port.PortId}"] = "had a carrier on its way to it; a transfer that was interrupted is over.";
        }
        else if (port.TransferState != existing.TransferState)
        {
            adjusted[$"port {port.PortId}"] =
                $"was {port.TransferState}; a restarted machine has sensed nothing, so it is "
                + $"{PortTransferState.TransferBlocked}.";
        }
        else if (port.IsIdReaderAvailable != existing.IsIdReaderAvailable)
        {
            adjusted[$"port {port.PortId}"] =
                $"had a reader that {(port.IsIdReaderAvailable ? "worked" : "did not work")}; whether it does now is tried and not remembered.";
        }
    }

    /// <summary>Finds a carrier.</summary>
    /// <param name="carrierId">Which one.</param>
    /// <returns>The carrier, or <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="carrierId"/> is <see langword="null"/>.</exception>
    public Carrier? FindCarrier(string carrierId)
    {
        ArgumentNullException.ThrowIfNull(carrierId);

        lock (_gate)
        {
            return _carriers.GetValueOrDefault(carrierId);
        }
    }

    /// <summary>Finds a load port.</summary>
    /// <param name="portId">Which one.</param>
    /// <returns>The port, or <see langword="null"/>.</returns>
    public LoadPort? FindPort(byte portId)
    {
        lock (_gate)
        {
            return _ports.GetValueOrDefault(portId);
        }
    }

    /// <summary>Finds a place in the buffer.</summary>
    /// <param name="locationId">Which one - <c>LOCID</c>.</param>
    /// <returns>The place, or <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="locationId"/> is <see langword="null"/>.</exception>
    public CarrierStorageLocation? FindStorageLocation(string locationId)
    {
        ArgumentNullException.ThrowIfNull(locationId);

        lock (_gate)
        {
            return _storage.GetValueOrDefault(locationId);
        }
    }

    // ------------------------------------------------- what the machine itself does

    /// <summary>A carrier has set out for a port, or from it.</summary>
    /// <param name="portId">Which port.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <remarks>
    /// <para>
    /// For a machine that sees a transfer begin and not only what came of it. The port is
    /// <see cref="PortTransferState.TransferBlocked"/> from here, as E87 has it, and what ends the transfer
    /// is one of <see cref="PlaceCarrier"/>, <see cref="RemoveCarrier"/>, <see cref="StoreCarrier"/>,
    /// <see cref="FetchCarrier"/> and <see cref="FailTransfer"/>. A machine that does not see it calls the
    /// first four alone, and the port goes to blocked with them.
    /// </para>
    /// <para>
    /// Allowed from <see cref="PortTransferState.ReadyToLoad"/>, for a carrier that is coming, and from
    /// <see cref="PortTransferState.ReadyToUnload"/>, for one that is going.
    /// </para>
    /// </remarks>
    public CarrierActionResult BeginTransfer(byte portId)
    {
        lock (_gate)
        {
            if (!_ports.TryGetValue(portId, out var port))
            {
                return NoPort(portId);
            }

            if (port.TransferState is not (PortTransferState.ReadyToLoad or PortTransferState.ReadyToUnload))
            {
                return NotNow($"port {portId} is {port.TransferState}, and a transfer begins at one that is ready for it.");
            }

            port.IsTransferring = true;
            MoveTransfer(port, PortTransferState.TransferBlocked);

            return CarrierActionResult.Ok;
        }
    }

    /// <summary>The transfer that had begun at a port did not happen.</summary>
    /// <param name="portId">Which port.</param>
    /// <returns>Whether there was one.</returns>
    /// <remarks>
    /// The port is ready for the same transfer again: to load when there is nothing on it, and to unload
    /// when there is. One that may not be tried again is blocked with <see cref="SetTransferState"/>.
    /// </remarks>
    public CarrierActionResult FailTransfer(byte portId)
    {
        lock (_gate)
        {
            if (!_ports.TryGetValue(portId, out var port))
            {
                return NoPort(portId);
            }

            if (!port.IsTransferring)
            {
                return NotNow($"no transfer has begun at port {portId}, which is {port.TransferState}.");
            }

            MoveTransfer(port, port.IsOccupied ? PortTransferState.ReadyToUnload : PortTransferState.ReadyToLoad, hasFailed: true);

            return CarrierActionResult.Ok;
        }
    }

    /// <summary>The reader of a port has stopped working, or works again.</summary>
    /// <param name="portId">Which port.</param>
    /// <param name="isAvailable">Whether it works. False for a port that has none as well.</param>
    /// <returns>Whether there is such a port.</returns>
    /// <remarks>
    /// It decides what <see cref="ReadCarrierId"/> makes of a label that is <see langword="null"/>: the
    /// machine looked and could not read it, or it could not look.
    /// </remarks>
    public CarrierActionResult SetIdReaderAvailable(byte portId, bool isAvailable)
    {
        lock (_gate)
        {
            if (!_ports.TryGetValue(portId, out var port))
            {
                return NoPort(portId);
            }

            if (port.IsIdReaderAvailable != isAvailable)
            {
                port.IsIdReaderAvailable = isAvailable;
                IdReaderChanged?.Invoke(this, new PortEventArgs { Port = port });
            }

            return CarrierActionResult.Ok;
        }
    }

    /// <summary>A carrier has been put on a port from outside.</summary>
    /// <param name="portId">Which port.</param>
    /// <returns>Whether the port could take one.</returns>
    /// <remarks>
    /// <para>
    /// Which carrier it is comes next, with <see cref="ReadCarrierId"/>: until then the port is occupied
    /// by something without a name, whoever it was reserved for. The reservation has served its purpose and
    /// ends here.
    /// </para>
    /// <para>
    /// Allowed only from <see cref="PortTransferState.ReadyToLoad"/>, or after <see cref="BeginTransfer"/>
    /// from there. A carrier appearing on a port that was not ready for one is a material handling fault,
    /// and accepting it would hide the fault.
    /// </para>
    /// </remarks>
    public CarrierActionResult PlaceCarrier(byte portId)
    {
        lock (_gate)
        {
            if (!_ports.TryGetValue(portId, out var port))
            {
                return NoPort(portId);
            }

            if (port.TransferState is not PortTransferState.ReadyToLoad && !IsLoading(port))
            {
                return NotNow($"port {portId} is {port.TransferState}, and a carrier is only placed on one that is {PortTransferState.ReadyToLoad}.");
            }

            port.IsOccupied = true;
            port.IsTransferring = false;

            MoveReservation(port, PortReservationState.NotReserved);
            MoveTransfer(port, PortTransferState.TransferBlocked);

            return CarrierActionResult.Ok;
        }
    }

    /// <summary>The machine has tried to read the label of the carrier on a port.</summary>
    /// <param name="portId">Which port.</param>
    /// <param name="carrierId">What it says, or <see langword="null"/> when it could not be read, for want of a reader too.</param>
    /// <returns>Whether the reading was taken. What came of it is on the port and its carrier.</returns>
    /// <remarks>
    /// <list type="bullet">
    /// <item><description>The carrier the port was bound to, or on any other port one the host has
    /// announced: <see cref="CarrierIdStatus.IdVerificationOk"/>.</description></item>
    /// <item><description>Another than the port was bound to, or one nobody announced:
    /// <see cref="CarrierIdStatus.WaitingForHost"/>. The carrier the port was bound to is not coming, and
    /// ends.</description></item>
    /// <item><description>Not readable, on a bound port: the carrier it was bound to is
    /// <see cref="CarrierIdStatus.WaitingForHost"/>. When there is no reader, <see cref="BypassReadId"/>
    /// may let it through instead.</description></item>
    /// <item><description>Not readable, on any other port: there is no carrier to be in a state, and
    /// <see cref="LoadPort.AssociatedCarrierId"/> stays <see langword="null"/>. The host is told by
    /// <see cref="CarrierIdReadFailed"/>, or <see cref="UnknownCarrierId"/> when there is no reader, and
    /// answers with <c>ProceedWithCarrier</c> or <c>CancelCarrier</c>, a name and the
    /// port.</description></item>
    /// </list>
    /// <para>
    /// A name is taken as read whether the reader works or not: somebody may have typed it.
    /// </para>
    /// <para>
    /// A label that says the name of a carrier which is already somewhere in this machine is refused with
    /// <see cref="ServiceErrorCodes.ObjectIdentifierInUse"/>, and nothing changes.
    /// <see cref="DuplicateCarrierId"/> is raised.
    /// </para>
    /// </remarks>
    public CarrierActionResult ReadCarrierId(byte portId, string? carrierId)
    {
        lock (_gate)
        {
            if (!_ports.TryGetValue(portId, out var port))
            {
                return NoPort(portId);
            }

            if (carrierId is { Length: 0 })
            {
                return CarrierActionResult.Refused(
                    ServiceErrorCodes.InvalidParameter,
                    "a carrier identifier is not empty; a label that could not be read is null.");
            }

            if (!port.IsOccupied)
            {
                return CarrierActionResult.Refused(ServiceErrorCodes.MissingCarrier, $"there is no carrier on port {portId}.");
            }

            var expected = port.AssociatedCarrierId is { } name ? _carriers[name] : null;

            if (expected is not null && expected.IdStatus is not CarrierIdStatus.IdNotRead)
            {
                return NotNow($"carrier '{expected.CarrierId}' on port {portId} is already {expected.IdStatus}.");
            }

            if (carrierId is null)
            {
                if (expected is null)
                {
                    var tell = port.IsIdReaderAvailable ? CarrierIdReadFailed : UnknownCarrierId;
                    tell?.Invoke(this, new PortEventArgs { Port = port });

                    return CarrierActionResult.Ok;
                }

                Seat(expected, port);

                if (port.IsIdReaderAvailable)
                {
                    MoveId(expected, CarrierIdStatus.WaitingForHost, CarrierReason.ReadFail);
                }
                else
                {
                    MoveId(
                        expected,
                        _bypassReadId ? CarrierIdStatus.IdVerificationOk : CarrierIdStatus.WaitingForHost,
                        isUnread: true);
                }

                return CarrierActionResult.Ok;
            }

            if (string.Equals(expected?.CarrierId, carrierId, StringComparison.Ordinal))
            {
                Seat(expected!, port);
                MoveId(expected!, CarrierIdStatus.IdVerificationOk);

                return CarrierActionResult.Ok;
            }

            var announced = _carriers.GetValueOrDefault(carrierId);

            if (announced is not null
                && (announced.IdStatus is not CarrierIdStatus.IdNotRead || announced.LocationId.Length > 0))
            {
                DuplicateCarrierId?.Invoke(this, new PortEventArgs { Port = port, Carrier = announced });

                return CarrierActionResult.Refused(
                    ServiceErrorCodes.ObjectIdentifierInUse,
                    $"carrier '{carrierId}' is already here, {(announced.LocationId.Length > 0 ? $"at '{announced.LocationId}'" : $"{announced.IdStatus}")}.");
            }

            if (expected is not null)
            {
                End(expected);
            }

            if (announced is null)
            {
                Begin(new Carrier(carrierId) { IdStatus = CarrierIdStatus.WaitingForHost }, port);

                return CarrierActionResult.Ok;
            }

            // Bound to another port, and here all the same: that port is free again.
            if (BoundPort(carrierId) is { } other)
            {
                Release(other);
            }

            Associate(announced, port);

            if (expected is null)
            {
                MoveId(announced, CarrierIdStatus.IdVerificationOk);
            }
            else
            {
                MoveId(announced, CarrierIdStatus.WaitingForHost, CarrierReason.WrongPort);
            }

            return CarrierActionResult.Ok;
        }
    }

    /// <summary>The machine has tried to read which slots of a carrier have something in them.</summary>
    /// <param name="carrierId">Which carrier.</param>
    /// <param name="slotMap">The state of each slot, the first slot first, or <see langword="null"/> when it could not be read.</param>
    /// <returns>Whether the reading was taken.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="carrierId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// <para>
    /// Agreed at once when the host gave a map and this one has something in the same slots. Everything else
    /// waits for the host, with a <see cref="Carrier.SlotMapReason"/>.
    /// </para>
    /// <para>
    /// Allowed only once the identifier is agreed: the slots of a carrier nobody has accepted are nobody's
    /// business yet.
    /// </para>
    /// </remarks>
    public CarrierActionResult ReadSlotMap(string carrierId, IReadOnlyList<CarrierSlotState>? slotMap)
    {
        ArgumentNullException.ThrowIfNull(carrierId);

        lock (_gate)
        {
            if (!_carriers.TryGetValue(carrierId, out var carrier))
            {
                return NoCarrier(carrierId);
            }

            if (carrier.IdStatus is not CarrierIdStatus.IdVerificationOk)
            {
                return NotNow($"carrier '{carrierId}' is {carrier.IdStatus}, and its slots are read once that is {CarrierIdStatus.IdVerificationOk}.");
            }

            if (carrier.SlotMapStatus is not CarrierSlotMapStatus.SlotMapNotRead)
            {
                return NotNow($"carrier '{carrierId}' is already {carrier.SlotMapStatus}.");
            }

            if (slotMap is not null
                && (slotMap.Count is 0 or > byte.MaxValue || slotMap.Any(state => state > CarrierSlotState.CrossSlotted)))
            {
                return CarrierActionResult.Refused(
                    ServiceErrorCodes.InvalidParameter,
                    "a slot map has between 1 and 255 slots, each in one of the six states.");
            }

            var reason = Judge(slotMap, carrier.SlotMap);

            if (slotMap is not null)
            {
                carrier.SlotMap = [.. slotMap];
                carrier.Capacity = (byte)slotMap.Count;
                carrier.SubstrateCount = CountOccupied(slotMap);
            }

            carrier.SlotMapReason = reason;

            MoveSlotMap(
                carrier,
                reason is null ? CarrierSlotMapStatus.SlotMapVerificationOk : CarrierSlotMapStatus.WaitingForHost,
                reason);

            return CarrierActionResult.Ok;
        }
    }

    /// <summary>The machine has started on a carrier.</summary>
    /// <param name="carrierId">Which carrier.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="carrierId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// The rule this package exists for: a carrier whose identifier or slot map is not agreed
    /// cannot be accessed. A machine that starts on a carrier the host has not confirmed is
    /// how a lot ends up processed with the wrong recipe.
    /// </remarks>
    public CarrierActionResult BeginAccess(string carrierId)
    {
        ArgumentNullException.ThrowIfNull(carrierId);

        lock (_gate)
        {
            if (!_carriers.TryGetValue(carrierId, out var carrier))
            {
                return NoCarrier(carrierId);
            }

            if (carrier.AccessStatus is not CarrierAccessStatus.NotAccessed)
            {
                return NotNow($"carrier '{carrierId}' is {carrier.AccessStatus}.");
            }

            if (!carrier.IsVerified)
            {
                return NotNow($"carrier '{carrierId}' is not verified: identifier {carrier.IdStatus}, slot map {carrier.SlotMapStatus}.");
            }

            MoveAccess(carrier, CarrierAccessStatus.InAccess);

            return CarrierActionResult.Ok;
        }
    }

    /// <summary>The machine has finished a carrier.</summary>
    /// <param name="carrierId">Which carrier.</param>
    /// <param name="stopped">Whether it ended early - a fault, or a host that said stop.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="carrierId"/> is <see langword="null"/>.</exception>
    public CarrierActionResult EndAccess(string carrierId, bool stopped = false)
    {
        ArgumentNullException.ThrowIfNull(carrierId);

        lock (_gate)
        {
            if (!_carriers.TryGetValue(carrierId, out var carrier))
            {
                return NoCarrier(carrierId);
            }

            if (carrier.AccessStatus is not CarrierAccessStatus.InAccess)
            {
                return NotNow($"carrier '{carrierId}' is {carrier.AccessStatus} and only one {CarrierAccessStatus.InAccess} can finish.");
            }

            MoveAccess(carrier, stopped ? CarrierAccessStatus.CarrierStopped : CarrierAccessStatus.CarrierComplete);

            return CarrierActionResult.Ok;
        }
    }

    /// <summary>The carrier has been taken off a port and out of the machine.</summary>
    /// <param name="portId">Which port.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <remarks>
    /// Allowed only from <see cref="PortTransferState.ReadyToUnload"/>, or after <see cref="BeginTransfer"/>
    /// from there. The carrier ends here. One that goes into the machine's own buffer is
    /// <see cref="StoreCarrier"/> instead.
    /// </remarks>
    public CarrierActionResult RemoveCarrier(byte portId)
    {
        lock (_gate)
        {
            if (!_ports.TryGetValue(portId, out var port))
            {
                return NoPort(portId);
            }

            if (port.TransferState is not PortTransferState.ReadyToUnload && !(port.IsTransferring && port.IsOccupied))
            {
                return NotNow($"port {portId} is {port.TransferState}, and a carrier is only taken from one that is {PortTransferState.ReadyToUnload}.");
            }

            var carrier = port.AssociatedCarrierId is { } carrierId ? _carriers[carrierId] : null;

            Vacate(port);

            if (carrier is not null)
            {
                End(carrier);
            }

            return CarrierActionResult.Ok;
        }
    }

    /// <summary>A carrier has been put into the machine's buffer.</summary>
    /// <param name="locationId">Where - <c>LOCID</c>.</param>
    /// <param name="carrierId">Which carrier.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException">Either is <see langword="null"/>.</exception>
    /// <remarks>
    /// From the port it is on, which is free again; from another place in the buffer; or from nowhere, for
    /// a machine that finds after a restart what it already had. The carrier has to have a name by then.
    /// </remarks>
    public CarrierActionResult StoreCarrier(string locationId, string carrierId)
    {
        ArgumentNullException.ThrowIfNull(locationId);
        ArgumentNullException.ThrowIfNull(carrierId);

        lock (_gate)
        {
            if (!_storage.TryGetValue(locationId, out var place))
            {
                return NoPlace(locationId);
            }

            if (!_carriers.TryGetValue(carrierId, out var carrier))
            {
                return NoCarrier(carrierId);
            }

            if (place.IsOccupied)
            {
                return NotNow($"'{locationId}' already has carrier '{place.CarrierId}' in it.");
            }

            if (BoundPort(carrierId) is { } expecting)
            {
                return NotNow($"carrier '{carrierId}' is bound to port {expecting.PortId} and has not arrived there.");
            }

            if (carrier.PortId is { } portId)
            {
                Vacate(_ports[portId]);
            }
            else if (_storage.Values.FirstOrDefault(other => other.CarrierId == carrierId) is { } before)
            {
                before.CarrierId = null;
            }

            place.CarrierId = carrierId;
            Relocate(carrier, portId: null, locationId);

            return CarrierActionResult.Ok;
        }
    }

    /// <summary>A carrier has been moved from the machine's buffer to a load port.</summary>
    /// <param name="locationId">Where it was - <c>LOCID</c>.</param>
    /// <param name="portId">Where it is now.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="locationId"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// The machine knows which carrier it carried, so nothing is read again. It leaves
    /// <see cref="CarrierOutQueue"/> if it was there.
    /// </remarks>
    public CarrierActionResult FetchCarrier(string locationId, byte portId)
    {
        ArgumentNullException.ThrowIfNull(locationId);

        lock (_gate)
        {
            if (!_storage.TryGetValue(locationId, out var place))
            {
                return NoPlace(locationId);
            }

            if (!_ports.TryGetValue(portId, out var port))
            {
                return NoPort(portId);
            }

            if (place.CarrierId is not { } carrierId)
            {
                return CarrierActionResult.Refused(ServiceErrorCodes.MissingCarrier, $"there is no carrier in '{locationId}'.");
            }

            if (Unavailable(port, isArriving: true) is { } refusal)
            {
                return refusal;
            }

            var carrier = _carriers[carrierId];

            place.CarrierId = null;
            port.IsOccupied = true;
            port.IsTransferring = false;
            _outQueue.RemoveAll(wanted => wanted.CarrierId == carrierId);

            Relocate(carrier, port.PortId, port.LocationId);
            Associate(carrier, port);
            MoveTransfer(port, PortTransferState.TransferBlocked);

            return CarrierActionResult.Ok;
        }
    }

    /// <summary>Moves a port between the three in-service transfer states.</summary>
    /// <param name="portId">Which port.</param>
    /// <param name="state">What it is ready to do.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <remarks>
    /// <see cref="PortTransferState.OutOfService"/> is not reachable this way: that is
    /// <see cref="SetServiceStatus"/>. A port that waits for the carrier it is bound to is ready to load
    /// like any other empty one.
    /// </remarks>
    public CarrierActionResult SetTransferState(byte portId, PortTransferState state)
    {
        lock (_gate)
        {
            if (!_ports.TryGetValue(portId, out var port))
            {
                return NoPort(portId);
            }

            if (state is PortTransferState.OutOfService)
            {
                return CarrierActionResult.Refused(
                    ServiceErrorCodes.InvalidParameter,
                    $"{PortTransferState.OutOfService} is a service decision; use {nameof(SetServiceStatus)}.");
            }

            if (!port.IsInService)
            {
                return NotNow($"port {portId} is {PortTransferState.OutOfService}.");
            }

            if (state is PortTransferState.ReadyToUnload && !port.IsOccupied)
            {
                return CarrierActionResult.Refused(ServiceErrorCodes.MissingCarrier, $"port {portId} has no carrier on it to unload.");
            }

            if (state is PortTransferState.ReadyToLoad && port.IsOccupied)
            {
                return CarrierActionResult.Refused(ServiceErrorCodes.LoadPortInUse, $"port {portId} already has {Occupant(port)} on it.");
            }

            MoveTransfer(port, state);

            return CarrierActionResult.Ok;
        }
    }

    /// <summary>Puts a port in or out of service, for the machine or for a host's <c>ChangeServiceStatus</c>.</summary>
    /// <param name="portId">Which port.</param>
    /// <param name="inService">Whether it is usable.</param>
    /// <returns>Whether it was allowed.</returns>
    /// <remarks>
    /// A port with a carrier on it, or one that is held for a carrier on its way, is not taken out of
    /// service. That rule is this library's: the carrier would be stranded on a port nobody may use.
    /// </remarks>
    public CarrierActionResult SetServiceStatus(byte portId, bool inService)
    {
        lock (_gate)
        {
            if (!_ports.TryGetValue(portId, out var port))
            {
                return NoPort(portId);
            }

            if (port.IsInService == inService)
            {
                return CarrierActionResult.Ok;
            }

            if (!inService && port.IsOccupied)
            {
                return NotNow($"port {portId} still has {Occupant(port)} on it.");
            }

            if (!inService && port.IsTransferring)
            {
                return NotNow($"a carrier has set out for port {portId}.");
            }

            if (!inService && port.ReservationState is PortReservationState.Reserved)
            {
                return NotNow($"port {portId} is {PortReservationState.Reserved}, and a carrier may be on its way to it.");
            }

            MoveTransfer(port, inService ? PortTransferState.TransferBlocked : PortTransferState.OutOfService);

            return CarrierActionResult.Ok;
        }
    }

    // --------------------------------------------------------- what the host asks for

    /// <summary>Performs a carrier action - S3F17.</summary>
    /// <param name="request">What the host asked for.</param>
    /// <returns>The answer, with the refusing state named when it is a refusal.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// An action this method does not know is <see cref="CarrierAcknowledgement.InvalidCommand"/>
    /// rather than an exception, because <c>CARRIERACTION</c> is free text.
    /// </remarks>
    public CarrierActionResult Perform(CarrierActionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        lock (_gate)
        {
            var (result, carrierId, portId) = request.Action switch
            {
                CarrierActions.Bind => Bind(request),
                CarrierActions.CancelBind => CancelBind(request),
                CarrierActions.CarrierNotification => Notify(request),
                CarrierActions.CancelCarrierNotification => CancelNotification(request),
                CarrierActions.ProceedWithCarrier => Settle(request, proceed: true),
                CarrierActions.CancelCarrier => Settle(request, proceed: false),
                CarrierActions.CancelCarrierAtPort => CancelAtPort(request),
                CarrierActions.CarrierOut => Out(request),
                CarrierActions.CancelCarrierOut => CancelOut(request),
                CarrierActions.CarrierIn => In(request),
                CarrierActions.CarrierReCreate => ReCreate(request),
                CarrierActions.CarrierRelease => ReleaseCarrier(request),
                _ => Refuse(ServiceErrorCodes.InvalidCommand, $"'{request.Action}' is not an action this equipment knows."),
            };

            if (result.IsAccepted)
            {
                Accepted(request.Action, carrierId, portId);
            }

            return result;
        }
    }

    /// <summary>Takes back every <c>CarrierOut</c> that has not happened yet - S3F19.</summary>
    /// <returns>Refused by a machine without a buffer, and performed by any other, whatever is waiting.</returns>
    public CarrierActionResult CancelAllCarrierOut()
    {
        lock (_gate)
        {
            if (_storage.Count == 0)
            {
                return NotNow(NoBuffer);
            }

            CarrierOutRequest[] waiting = [.. _outQueue];
            _outQueue.Clear();

            foreach (var wanted in waiting)
            {
                Accepted(CarrierActions.CancelCarrierOut, wanted.CarrierId, wanted.PortId);
            }

            return CarrierActionResult.Ok;
        }
    }

    /// <summary>Performs a port action - S3F25.</summary>
    /// <param name="request">What the host asked for.</param>
    /// <returns>The answer, with the refusing state named when it is a refusal.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> is <see langword="null"/>.</exception>
    public CarrierActionResult Perform(PortActionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        lock (_gate)
        {
            if (request.Action is not (PortActions.ChangeServiceStatus or PortActions.ReserveAtPort or PortActions.CancelReservationAtPort))
            {
                return CarrierActionResult.Refused(
                    ServiceErrorCodes.InvalidCommand,
                    $"'{request.Action}' is not a port action this equipment knows.");
            }

            if (request.OtherParameters.Count > 0)
            {
                return CarrierActionResult.Refused(
                    CarrierAcknowledgement.InvalidData,
                    [.. request.OtherParameters.Select(parameter => new ServiceError(
                        ServiceErrorCodes.ParametersImproperlySpecified,
                        $"{request.Action} has no parameter '{parameter.Name}'."))]);
            }

            if (request.PortId is not { } portId)
            {
                return CarrierActionResult.Refused(ServiceErrorCodes.InsufficientParameters, $"{request.Action} needs a port.");
            }

            if (request.Action is PortActions.ChangeServiceStatus)
            {
                return request.InService is { } inService
                    ? SetServiceStatus(portId, inService)
                    : CarrierActionResult.Refused(ServiceErrorCodes.InsufficientParameters, $"{request.Action} needs a ServiceStatus.");
            }

            if (!_ports.TryGetValue(portId, out var port))
            {
                return NoPort(portId);
            }

            if (request.Action is PortActions.ReserveAtPort)
            {
                if (Unavailable(port) is { } refusal)
                {
                    return refusal;
                }

                MoveReservation(port, PortReservationState.Reserved);

                return CarrierActionResult.Ok;
            }

            // A port that is bound is reserved for a carrier by name, and CancelBind undoes that.
            if (port.TransferState is not PortTransferState.ReadyToLoad
                || port.AssociationState is PortAssociationState.Associated
                || port.ReservationState is PortReservationState.NotReserved)
            {
                return NotNow(
                    $"port {portId} is {port.TransferState}, {port.AssociationState} and {port.ReservationState}; there "
                    + "is a reservation to cancel on one that is ready to load, not associated and reserved.");
            }

            MoveReservation(port, PortReservationState.NotReserved);

            return CarrierActionResult.Ok;
        }
    }

    /// <summary>Changes who drives a port - S3F27.</summary>
    /// <param name="mode">Who is to.</param>
    /// <param name="portIds">Which ports. <strong>None means all of them.</strong></param>
    /// <returns>The answer, with an error for each port that did not change.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="portIds"/> is <see langword="null"/>.</exception>
    /// <remarks>
    /// Refused for a port that is reserved, because somebody has set out for it in the mode it has, and for
    /// one that is <see cref="PortTransferState.TransferBlocked"/>. A port that already has the mode is
    /// refused in those two states as well: the answer is about whether a change is allowed.
    /// </remarks>
    public ChangeAccessResult ChangeAccess(PortAccessMode mode, IReadOnlyList<byte> portIds)
    {
        ArgumentNullException.ThrowIfNull(portIds);

        lock (_gate)
        {
            IReadOnlyList<byte> wanted = portIds.Count == 0 ? [.. _ports.Keys] : portIds;
            List<PortError> errors = [];

            if (mode is not (PortAccessMode.Manual or PortAccessMode.Auto))
            {
                return new ChangeAccessResult
                {
                    Acknowledgement = CarrierAcknowledgement.InvalidData,
                    Errors = [.. wanted.Select(portId => new PortError(portId, new ServiceError(
                        ServiceErrorCodes.ParametersImproperlySpecified,
                        $"{(byte)mode} is not an access mode.")))],
                };
            }

            foreach (var portId in wanted)
            {
                if (!_ports.TryGetValue(portId, out var port))
                {
                    errors.Add(new PortError(portId, NoPort(portId).Errors[0]));
                }
                else if (port.ReservationState is PortReservationState.Reserved)
                {
                    errors.Add(new PortError(portId, NotNow($"port {portId} is {PortReservationState.Reserved}.").Errors[0]));
                }
                else if (port.TransferState is PortTransferState.TransferBlocked)
                {
                    errors.Add(new PortError(portId, NotNow($"port {portId} is {PortTransferState.TransferBlocked}.").Errors[0]));
                }
                else
                {
                    MoveAccessMode(port, mode);
                }
            }

            return new ChangeAccessResult
            {
                Acknowledgement = errors.Count == 0
                    ? CarrierAcknowledgement.Performed
                    : errors.Count < wanted.Count
                        ? CarrierAcknowledgement.PerformedWithErrors
                        : errors.TrueForAll(one => one.Error.Code == ServiceErrorCodes.LoadPortDoesNotExist)
                            ? CarrierAcknowledgement.Rejected
                            : CarrierAcknowledgement.CannotPerformNow,
                Errors = errors,
            };
        }
    }

    // ------------------------------------------------------------------ the actions

    private const string NoBuffer = "this equipment has no buffer to move carriers out of or into.";

    private (CarrierActionResult Result, string CarrierId, byte? PortId) Bind(CarrierActionRequest request)
    {
        if (request.CarrierId.Length == 0 || request.PortId is not { } portId)
        {
            return Refuse(ServiceErrorCodes.InsufficientParameters, "a bind needs a carrier and a port.");
        }

        if (!_ports.TryGetValue(portId, out var port))
        {
            return Refuse(NoPort(portId));
        }

        if (_carriers.ContainsKey(request.CarrierId))
        {
            return Refuse(AlreadyKnown(request.CarrierId));
        }

        if (Unavailable(port) is { } refusal)
        {
            return Refuse(refusal);
        }

        var carrier = new Carrier(request.CarrierId);

        if (Wrong(request, carrier) is { } wrong)
        {
            return Refuse(wrong);
        }

        Apply(request.Properties, carrier);
        Begin(carrier, port: null);

        MoveReservation(port, PortReservationState.Reserved);
        MoveAssociation(port, PortAssociationState.Associated, carrier.CarrierId);

        return (CarrierActionResult.Ok, carrier.CarrierId, portId);
    }

    private (CarrierActionResult Result, string CarrierId, byte? PortId) CancelBind(CarrierActionRequest request)
    {
        if (request.CarrierId.Length == 0 && request.PortId is null)
        {
            return Refuse(ServiceErrorCodes.InsufficientParameters, "cancelling a bind needs the carrier or the port.");
        }

        LoadPort? port;

        // The carrier decides when both are given.
        if (request.CarrierId.Length > 0)
        {
            if (!_carriers.ContainsKey(request.CarrierId))
            {
                return Refuse(NoCarrier(request.CarrierId));
            }

            port = BoundPort(request.CarrierId);

            if (port is null)
            {
                return Refuse(NotNow($"carrier '{request.CarrierId}' is not bound to a port it has yet to arrive at."));
            }
        }
        else if (!_ports.TryGetValue(request.PortId!.Value, out port))
        {
            return Refuse(NoPort(request.PortId.Value));
        }

        if (port.IsOccupied || port.AssociatedCarrierId is not { } carrierId)
        {
            return Refuse(NotNow($"port {port.PortId} is not waiting for a carrier that was bound to it."));
        }

        Release(port);
        End(_carriers[carrierId]);

        return (CarrierActionResult.Ok, carrierId, port.PortId);
    }

    private (CarrierActionResult Result, string CarrierId, byte? PortId) Notify(CarrierActionRequest request)
    {
        if (request.CarrierId.Length == 0)
        {
            return Refuse(ServiceErrorCodes.InsufficientParameters, "a notification needs a carrier.");
        }

        if (_carriers.ContainsKey(request.CarrierId))
        {
            return Refuse(AlreadyKnown(request.CarrierId));
        }

        var carrier = new Carrier(request.CarrierId);

        if (Wrong(request, carrier) is { } wrong)
        {
            return Refuse(wrong);
        }

        Apply(request.Properties, carrier);
        Begin(carrier, port: null);

        return (CarrierActionResult.Ok, carrier.CarrierId, null);
    }

    private (CarrierActionResult Result, string CarrierId, byte? PortId) CancelNotification(CarrierActionRequest request)
    {
        if (!TryFind(request.CarrierId, out var carrier, out var refusal))
        {
            return Refuse(refusal);
        }

        if (carrier.LocationId.Length > 0)
        {
            return Refuse(NotNow($"carrier '{carrier.CarrierId}' has arrived and is at '{carrier.LocationId}'."));
        }

        if (BoundPort(carrier.CarrierId) is { } port)
        {
            return Refuse(NotNow($"carrier '{carrier.CarrierId}' is bound to port {port.PortId}; that is undone with {CarrierActions.CancelBind}."));
        }

        End(carrier);

        return (CarrierActionResult.Ok, carrier.CarrierId, null);
    }

    private (CarrierActionResult Result, string CarrierId, byte? PortId) Settle(CarrierActionRequest request, bool proceed)
    {
        // Proceeding is over once it is said. A carrier that is cancelled still has to be unloaded.
        var done = proceed ? CarrierActionResult.Ok : CarrierActionResult.Deferred;

        if (request.CarrierId.Length == 0)
        {
            return Refuse(ServiceErrorCodes.InsufficientParameters, $"{request.Action} needs a carrier.");
        }

        if (!_carriers.TryGetValue(request.CarrierId, out var carrier))
        {
            return Name(request, proceed, done);
        }

        var waitsForId = carrier.IdStatus is CarrierIdStatus.WaitingForHost;

        if (!waitsForId && carrier.SlotMapStatus is not CarrierSlotMapStatus.WaitingForHost)
        {
            // The host names a carrier nobody could read, and the name is taken by one that is expected.
            return request.PortId is { } portId && _ports.TryGetValue(portId, out var port) && IsNameless(port)
                ? Refuse(AlreadyKnown(carrier.CarrierId))
                : Refuse(NotNow($"carrier '{carrier.CarrierId}' is not waiting for the host: identifier {carrier.IdStatus}, slot map {carrier.SlotMapStatus}."));
        }

        if (proceed)
        {
            if (Wrong(request, carrier) is { } wrong)
            {
                return Refuse(wrong);
            }

            Apply(request.Properties, carrier);
        }

        if (waitsForId)
        {
            MoveId(
                carrier,
                proceed ? CarrierIdStatus.IdVerificationOk : CarrierIdStatus.IdVerificationFailed,
                proceed ? null : CarrierReason.CancelledByHost);
        }
        else
        {
            MoveSlotMap(
                carrier,
                proceed ? CarrierSlotMapStatus.SlotMapVerificationOk : CarrierSlotMapStatus.SlotMapVerificationFailed,
                proceed ? null : CarrierReason.CancelledByHost);
        }

        return (done, carrier.CarrierId, carrier.PortId);
    }

    /// <summary>The host says what the carrier is that the machine could not read.</summary>
    private (CarrierActionResult Result, string CarrierId, byte? PortId) Name(
        CarrierActionRequest request,
        bool proceed,
        CarrierActionResult done)
    {
        if (request.PortId is not { } portId)
        {
            return Refuse(NoCarrier(request.CarrierId));
        }

        if (!_ports.TryGetValue(portId, out var port))
        {
            return Refuse(NoPort(portId));
        }

        if (port.AssociatedCarrierId is { } other)
        {
            return Refuse(ServiceErrorCodes.LoadPortInUse, $"port {portId} is associated with carrier '{other}'.");
        }

        if (!IsNameless(port) || port.TransferState is not PortTransferState.TransferBlocked)
        {
            return Refuse(NotNow($"port {portId} has no carrier on it that waits for a name."));
        }

        var carrier = new Carrier(request.CarrierId)
        {
            IdStatus = proceed ? CarrierIdStatus.IdVerificationOk : CarrierIdStatus.IdVerificationFailed,
        };

        if (proceed)
        {
            if (Wrong(request, carrier) is { } wrong)
            {
                return Refuse(wrong);
            }

            Apply(request.Properties, carrier);
        }

        Begin(carrier, port);

        return (done, carrier.CarrierId, portId);
    }

    private (CarrierActionResult Result, string CarrierId, byte? PortId) CancelAtPort(CarrierActionRequest request)
    {
        if (request.PortId is not { } portId)
        {
            return Refuse(ServiceErrorCodes.InsufficientParameters, $"{request.Action} needs a port.");
        }

        if (!_ports.TryGetValue(portId, out var port))
        {
            return Refuse(NoPort(portId));
        }

        if (port.TransferState is PortTransferState.OutOfService or PortTransferState.ReadyToUnload)
        {
            return Refuse(NotNow($"port {portId} is {port.TransferState}."));
        }

        if (!port.IsOccupied || port.AssociatedCarrierId is not { } carrierId)
        {
            return Refuse(ServiceErrorCodes.MissingCarrier, $"port {portId} has no carrier on it that has a name.");
        }

        return _carriers[carrierId].AccessStatus is CarrierAccessStatus.InAccess
            ? Refuse(NotNow($"carrier '{carrierId}' is {CarrierAccessStatus.InAccess}."))
            : (CarrierActionResult.Deferred, carrierId, portId);
    }

    private (CarrierActionResult Result, string CarrierId, byte? PortId) Out(CarrierActionRequest request)
    {
        if (_storage.Count == 0)
        {
            return Refuse(NotNow(NoBuffer));
        }

        if (!TryFind(request.CarrierId, out var carrier, out var refusal))
        {
            return Refuse(refusal);
        }

        if (carrier.PortId is not null || carrier.LocationId.Length == 0)
        {
            return Refuse(NotNow($"carrier '{carrier.CarrierId}' is not in the buffer."));
        }

        if (carrier.AccessStatus is CarrierAccessStatus.InAccess)
        {
            return Refuse(NotNow($"carrier '{carrier.CarrierId}' is {CarrierAccessStatus.InAccess}."));
        }

        if (_outQueue.Exists(wanted => wanted.CarrierId == carrier.CarrierId))
        {
            return Refuse(NotNow($"carrier '{carrier.CarrierId}' is already waiting to be moved out."));
        }

        if (request.PortId is { } portId)
        {
            if (!_ports.TryGetValue(portId, out var port))
            {
                return Refuse(NoPort(portId));
            }

            if (!port.IsInService)
            {
                return Refuse(NotNow($"port {portId} is {PortTransferState.OutOfService}."));
            }
        }

        _outQueue.Add(new CarrierOutRequest(carrier.CarrierId, request.PortId));

        return (CarrierActionResult.Deferred, carrier.CarrierId, request.PortId);
    }

    private (CarrierActionResult Result, string CarrierId, byte? PortId) CancelOut(CarrierActionRequest request)
    {
        if (_storage.Count == 0)
        {
            return Refuse(NotNow(NoBuffer));
        }

        if (!TryFind(request.CarrierId, out var carrier, out var refusal))
        {
            return Refuse(refusal);
        }

        if (_outQueue.Find(one => one.CarrierId == carrier.CarrierId) is not { } wanted)
        {
            return Refuse(NotNow($"carrier '{carrier.CarrierId}' is not waiting to be moved out."));
        }

        _outQueue.Remove(wanted);

        return (CarrierActionResult.Ok, carrier.CarrierId, wanted.PortId);
    }

    private (CarrierActionResult Result, string CarrierId, byte? PortId) In(CarrierActionRequest request)
    {
        if (_storage.Count == 0)
        {
            return Refuse(NotNow(NoBuffer));
        }

        if (!TryFind(request.CarrierId, out var carrier, out var refusal))
        {
            return Refuse(refusal);
        }

        return carrier.PortId is { } portId && _ports[portId].TransferState is PortTransferState.ReadyToUnload
            ? (CarrierActionResult.Deferred, carrier.CarrierId, portId)
            : Refuse(NotNow($"carrier '{carrier.CarrierId}' is not on a port that is {PortTransferState.ReadyToUnload}."));
    }

    private (CarrierActionResult Result, string CarrierId, byte? PortId) ReCreate(CarrierActionRequest request)
    {
        if (!TryFind(request.CarrierId, out var old, out var refusal))
        {
            return Refuse(refusal);
        }

        if (old.PortId is not { } portId || _ports[portId].TransferState is not PortTransferState.ReadyToUnload)
        {
            return Refuse(NotNow($"carrier '{old.CarrierId}' is not on a port that is {PortTransferState.ReadyToUnload}."));
        }

        var port = _ports[portId];

        if (request.Properties is null && request.OtherAttributes.Count == 0)
        {
            // Nothing is said about it, so nothing is known: what is on the port is to be read again.
            End(old);
            MoveAssociation(port, PortAssociationState.NotAssociated, carrierId: null);
            MoveTransfer(port, PortTransferState.TransferBlocked);

            return (CarrierActionResult.Ok, old.CarrierId, portId);
        }

        var carrier = new Carrier(old.CarrierId);

        if (Wrong(request, carrier) is { } wrong)
        {
            return Refuse(wrong);
        }

        Apply(request.Properties, carrier);
        End(old);
        Begin(carrier, port);
        MoveTransfer(port, PortTransferState.TransferBlocked);

        return (CarrierActionResult.Ok, carrier.CarrierId, portId);
    }

    private (CarrierActionResult Result, string CarrierId, byte? PortId) ReleaseCarrier(CarrierActionRequest request)
    {
        if (request.CarrierId.Length == 0 && request.PortId is null)
        {
            return Refuse(ServiceErrorCodes.InsufficientParameters, $"{request.Action} needs the carrier or the port.");
        }

        LoadPort? port = null;

        if (request.PortId is { } portId && !_ports.TryGetValue(portId, out port))
        {
            return Refuse(NoPort(portId));
        }

        if (request.CarrierId.Length == 0)
        {
            return port!.IsOccupied
                ? (CarrierActionResult.Ok, port.AssociatedCarrierId ?? string.Empty, port.PortId)
                : Refuse(ServiceErrorCodes.MissingCarrier, $"there is no carrier on port {port.PortId}.");
        }

        if (!_carriers.TryGetValue(request.CarrierId, out var carrier))
        {
            return Refuse(NoCarrier(request.CarrierId));
        }

        return carrier.PortId is { } on && (port is null || port.PortId == on)
            ? (CarrierActionResult.Ok, carrier.CarrierId, on)
            : Refuse(NotNow($"carrier '{carrier.CarrierId}' is not on {(port is null ? "a port" : $"port {port.PortId}")}."));
    }

    // ------------------------------------------------------- what the host says of a carrier

    /// <summary>What is wrong with what the host says about a carrier, or <see langword="null"/>.</summary>
    /// <remarks>Everything that is wrong, and asked before anything has moved.</remarks>
    private static CarrierActionResult? Wrong(CarrierActionRequest request, Carrier carrier)
    {
        List<ServiceError> errors = [.. request.OtherAttributes.Select(attribute => new ServiceError(
            ServiceErrorCodes.UnknownAttributeName,
            $"a carrier has no attribute '{attribute.Name}' that a host sets."))];

        if (request.Properties is { } said)
        {
            var capacity = said.Capacity ?? carrier.Capacity;
            var map = said.SlotMap ?? (carrier.SlotMap.Count > 0 ? carrier.SlotMap : null);
            var contents = said.ContentMap ?? (carrier.ContentMap.Count > 0 ? carrier.ContentMap : null);

            void Check(bool isRight, string text)
            {
                if (!isRight)
                {
                    errors.Add(new ServiceError(ServiceErrorCodes.InvalidAttributeValue, text));
                }
            }

            Check(capacity > 0, "a carrier has at least one slot.");
            Check(said.SubstrateCount is not { } count || count <= capacity, $"SubstrateCount is {said.SubstrateCount} and Capacity {capacity}.");
            Check(map is null || map.Count == capacity, $"SlotMap has {map?.Count} slots and Capacity is {capacity}.");
            Check(contents is null || contents.Count == capacity, $"ContentMap has {contents?.Count} slots and Capacity is {capacity}.");
            Check(map is null || map.All(state => state <= CarrierSlotState.CrossSlotted), "SlotMap has a state that is not one of the six.");
        }

        return errors.Count == 0 ? null : CarrierActionResult.Refused(CarrierAcknowledgement.InvalidData, errors);
    }

    private static void Apply(CarrierProperties? said, Carrier carrier)
    {
        if (said is null)
        {
            return;
        }

        carrier.Capacity = said.Capacity ?? carrier.Capacity;
        carrier.ContentMap = said.ContentMap is { } contents ? [.. contents] : carrier.ContentMap;
        carrier.Usage = said.Usage ?? carrier.Usage;

        if (said.SlotMap is { } map)
        {
            carrier.SlotMap = [.. map];
            carrier.SubstrateCount = CountOccupied(map);
        }

        carrier.SubstrateCount = said.SubstrateCount ?? carrier.SubstrateCount;
    }

    /// <summary>Why a slot map waits for the host, or <see langword="null"/> when it does not.</summary>
    private static CarrierReason? Judge(IReadOnlyList<CarrierSlotState>? read, IReadOnlyList<CarrierSlotState> expected)
    {
        if (read is null)
        {
            return CarrierReason.ReadFail;
        }

        if (read.Any(state => state is CarrierSlotState.DoubleSlotted or CarrierSlotState.CrossSlotted))
        {
            return CarrierReason.ImproperSubstratePosition;
        }

        if (expected.Count == 0)
        {
            return CarrierReason.VerificationNeeded;
        }

        // By whether there is something in the slot: a host says "not empty" of what a machine that has
        // looked calls correctly occupied. A slot the machine cannot speak for is not the same as either.
        return read.Contains(CarrierSlotState.Undefined) || !read.Select(IsOccupied).SequenceEqual(expected.Select(IsOccupied))
            ? CarrierReason.VerificationByEquipmentUnsuccessful
            : null;
    }

    private static bool IsOccupied(CarrierSlotState state)
        => state is not (CarrierSlotState.Undefined or CarrierSlotState.Empty);

    private static byte CountOccupied(IReadOnlyList<CarrierSlotState> slotMap) => (byte)slotMap.Count(IsOccupied);

    // ------------------------------------------------------------------- the pieces

    /// <summary>A carrier exists from here on, and when it is on a port it belongs to it.</summary>
    private void Begin(Carrier carrier, LoadPort? port)
    {
        _carriers[carrier.CarrierId] = carrier;

        if (port is not null)
        {
            // Set before it is announced: a handler of the creation sees a carrier that is somewhere.
            carrier.PortId = port.PortId;
            carrier.LocationId = port.LocationId;
        }

        CarrierCreated?.Invoke(this, new CarrierEventArgs { Carrier = carrier });

        Raise(
            carrier,
            CarrierStateMachine.IdStatus,
            carrier.IdStatus switch
            {
                CarrierIdStatus.IdNotRead => CarrierTransition.BeginsIdNotRead,
                CarrierIdStatus.WaitingForHost => CarrierTransition.BeginsWaitingForHost,
                CarrierIdStatus.IdVerificationOk => CarrierTransition.BeginsIdVerificationOk,
                _ => CarrierTransition.BeginsIdVerificationFailed,
            },
            previous: null,
            (int)carrier.IdStatus);
        Raise(carrier, CarrierStateMachine.SlotMapStatus, CarrierTransition.BeginsSlotMapNotRead, previous: null, (int)carrier.SlotMapStatus);
        Raise(carrier, CarrierStateMachine.AccessStatus, CarrierTransition.BeginsNotAccessed, previous: null, (int)carrier.AccessStatus);

        if (port is not null)
        {
            MoveAssociation(port, PortAssociationState.Associated, carrier.CarrierId);
        }
    }

    private void End(Carrier carrier)
    {
        _carriers.Remove(carrier.CarrierId);
        _outQueue.RemoveAll(wanted => wanted.CarrierId == carrier.CarrierId);

        carrier.PortId = null;
        carrier.LocationId = string.Empty;

        CarrierRemoved?.Invoke(this, new CarrierEventArgs { Carrier = carrier });
    }

    private static void Seat(Carrier carrier, LoadPort port) => Locate(carrier, port.PortId, port.LocationId);

    private static void Locate(Carrier carrier, byte? portId, string locationId)
    {
        carrier.PortId = portId;
        carrier.LocationId = locationId;
    }

    /// <summary>A carrier moved inside the machine, unless this is the first place it has here.</summary>
    private void Relocate(Carrier carrier, byte? portId, string locationId)
    {
        var previous = carrier.LocationId;

        Locate(carrier, portId, locationId);

        if (previous.Length > 0)
        {
            CarrierLocationChanged?.Invoke(this, new CarrierLocationChangedEventArgs
            {
                Carrier = carrier,
                Previous = previous,
                Current = locationId,
            });
        }
    }

    private void Associate(Carrier carrier, LoadPort port)
    {
        Seat(carrier, port);
        MoveAssociation(port, PortAssociationState.Associated, carrier.CarrierId);
    }

    /// <summary>A port no longer waits for the carrier it was bound to.</summary>
    private void Release(LoadPort port)
    {
        MoveReservation(port, PortReservationState.NotReserved);
        MoveAssociation(port, PortAssociationState.NotAssociated, carrierId: null);
    }

    /// <summary>There is nothing on a port any more.</summary>
    private void Vacate(LoadPort port)
    {
        port.IsOccupied = false;
        port.IsTransferring = false;

        MoveAssociation(port, PortAssociationState.NotAssociated, carrierId: null);
        MoveTransfer(port, PortTransferState.TransferBlocked);
    }

    private LoadPort? BoundPort(string carrierId)
        => _ports.Values.FirstOrDefault(port =>
            !port.IsOccupied && string.Equals(port.AssociatedCarrierId, carrierId, StringComparison.Ordinal));

    private static bool IsNameless(LoadPort port) => port.IsOccupied && port.AssociatedCarrierId is null;

    /// <summary>Whether a carrier has set out for a port and has not arrived.</summary>
    private static bool IsLoading(LoadPort port) => port.IsTransferring && !port.IsOccupied;

    private static string Occupant(LoadPort port)
        => port.AssociatedCarrierId is { } carrierId ? $"carrier '{carrierId}'" : "a carrier without a name";

    /// <summary>Why a port cannot be promised to a carrier, or <see langword="null"/> when it can.</summary>
    /// <param name="port">The port.</param>
    /// <param name="isArriving">Whether the carrier is the one the port was blocked for by its own transfer.</param>
    private static CarrierActionResult? Unavailable(LoadPort port, bool isArriving = false)
        => (isArriving && IsLoading(port) ? PortTransferState.ReadyToLoad : port.TransferState) switch
        {
            PortTransferState.OutOfService => NotNow($"port {port.PortId} is {PortTransferState.OutOfService}."),
            PortTransferState.ReadyToLoad when port.AssociatedCarrierId is { } carrierId
                => CarrierActionResult.Refused(ServiceErrorCodes.LoadPortInUse, $"port {port.PortId} is bound to carrier '{carrierId}'."),
            PortTransferState.ReadyToLoad when port.ReservationState is PortReservationState.Reserved
                => CarrierActionResult.Refused(ServiceErrorCodes.LoadPortInUse, $"port {port.PortId} is already {PortReservationState.Reserved}."),
            PortTransferState.ReadyToLoad => null,
            _ => CarrierActionResult.Refused(ServiceErrorCodes.LoadPortInUse, $"port {port.PortId} is {port.TransferState}."),
        };

    private bool TryFind(
        string carrierId,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Carrier? carrier,
        out CarrierActionResult refusal)
    {
        refusal = carrierId.Length == 0
            ? CarrierActionResult.Refused(ServiceErrorCodes.InsufficientParameters, "that action needs a carrier.")
            : NoCarrier(carrierId);

        return _carriers.TryGetValue(carrierId, out carrier);
    }

    private void ThrowIfTaken(string locationId)
    {
        ArgumentException.ThrowIfNullOrEmpty(locationId);

        if (_storage.ContainsKey(locationId) || _ports.Values.Any(port => port.LocationId == locationId))
        {
            throw new ArgumentException($"There is already a place called '{locationId}'.", nameof(locationId));
        }
    }

    private static (CarrierActionResult Result, string CarrierId, byte? PortId) Refuse(CarrierActionResult refusal)
        => (refusal, string.Empty, null);

    private static (CarrierActionResult Result, string CarrierId, byte? PortId) Refuse(uint code, string text)
        => Refuse(CarrierActionResult.Refused(code, text));

    private static CarrierActionResult NotNow(string text)
        => CarrierActionResult.Refused(ServiceErrorCodes.CommandNotValidForState, text);

    private static CarrierActionResult NoPort(byte portId)
        => CarrierActionResult.Refused(ServiceErrorCodes.LoadPortDoesNotExist, $"there is no port {portId}.");

    private static CarrierActionResult NoCarrier(string carrierId)
        => CarrierActionResult.Refused(ServiceErrorCodes.UnknownObjectInstance, $"there is no carrier '{carrierId}'.");

    private static CarrierActionResult NoPlace(string locationId)
        => CarrierActionResult.Refused(ServiceErrorCodes.UnknownObjectInstance, $"there is no place '{locationId}' in the buffer.");

    private static CarrierActionResult AlreadyKnown(string carrierId)
        => CarrierActionResult.Refused(ServiceErrorCodes.ObjectIdentifierInUse, $"carrier '{carrierId}' is already known here.");

    private void Accepted(string action, string carrierId, byte? portId)
        => ActionAccepted?.Invoke(this, new CarrierActionEventArgs
        {
            Action = action,
            CarrierId = carrierId,
            PortId = portId,
        });

    private void MoveId(Carrier carrier, CarrierIdStatus next, CarrierReason? reason = null, bool isUnread = false)
    {
        var previous = carrier.IdStatus;
        carrier.IdStatus = next;

        var transition = (previous, next) switch
        {
            (CarrierIdStatus.IdNotRead, CarrierIdStatus.IdVerificationOk) when isUnread => CarrierTransition.IdNotReadToVerificationOkWithoutReader,
            (CarrierIdStatus.IdNotRead, _) when isUnread => CarrierTransition.IdNotReadToWaitingForHostWithoutReader,
            (CarrierIdStatus.IdNotRead, CarrierIdStatus.IdVerificationOk) => CarrierTransition.IdNotReadToVerificationOk,
            (CarrierIdStatus.IdNotRead, _) => CarrierTransition.IdNotReadToWaitingForHost,
            (_, CarrierIdStatus.IdVerificationOk) => CarrierTransition.IdWaitingForHostToVerificationOk,
            _ => CarrierTransition.IdWaitingForHostToVerificationFailed,
        };

        Raise(carrier, CarrierStateMachine.IdStatus, transition, (int)previous, (int)next, reason);
    }

    private void MoveSlotMap(Carrier carrier, CarrierSlotMapStatus next, CarrierReason? reason)
    {
        var previous = carrier.SlotMapStatus;
        carrier.SlotMapStatus = next;

        var transition = (previous, next) switch
        {
            (CarrierSlotMapStatus.SlotMapNotRead, CarrierSlotMapStatus.SlotMapVerificationOk) => CarrierTransition.SlotMapNotReadToVerificationOk,
            (CarrierSlotMapStatus.SlotMapNotRead, _) => CarrierTransition.SlotMapNotReadToWaitingForHost,
            (_, CarrierSlotMapStatus.SlotMapVerificationOk) => CarrierTransition.SlotMapWaitingForHostToVerificationOk,
            _ => CarrierTransition.SlotMapWaitingForHostToVerificationFailed,
        };

        Raise(carrier, CarrierStateMachine.SlotMapStatus, transition, (int)previous, (int)next, reason);
    }

    private void MoveAccess(Carrier carrier, CarrierAccessStatus next)
    {
        var previous = carrier.AccessStatus;
        carrier.AccessStatus = next;

        var transition = next switch
        {
            CarrierAccessStatus.InAccess => CarrierTransition.NotAccessedToInAccess,
            CarrierAccessStatus.CarrierComplete => CarrierTransition.InAccessToComplete,
            _ => CarrierTransition.InAccessToStopped,
        };

        Raise(carrier, CarrierStateMachine.AccessStatus, transition, (int)previous, (int)next);
    }

    private void Raise(
        Carrier carrier,
        CarrierStateMachine machine,
        CarrierTransition transition,
        int? previous,
        int current,
        CarrierReason? reason = null)
        => CarrierStateChanged?.Invoke(this, new CarrierStateChangedEventArgs
        {
            Carrier = carrier,
            StateMachine = machine,
            Transition = transition,
            Previous = previous,
            Current = current,
            Reason = reason,
        });

    private void MoveTransfer(LoadPort port, PortTransferState next, bool hasFailed = false)
    {
        if (port.TransferState == next)
        {
            return;
        }

        var previous = port.TransferState;
        port.TransferState = next;

        if (next is not PortTransferState.TransferBlocked)
        {
            port.IsTransferring = false;
        }

        int[] transitions = (previous, next) switch
        {
            // In service first, and then blocked, which is where a port goes from there.
            (PortTransferState.OutOfService, _) => [2, 4],
            (_, PortTransferState.OutOfService) => [3],
            (PortTransferState.ReadyToLoad, _) => [6],
            (PortTransferState.ReadyToUnload, _) => [7],

            // Ready for a transfer first, and then for the one of the two that it was.
            _ when hasFailed => [10, 5],
            (_, PortTransferState.ReadyToLoad) => [8],
            _ => [9],
        };

        Raise(port, PortStateMachine.TransferState, (int)previous, (int)next, transitions);
    }

    private void MoveAccessMode(LoadPort port, PortAccessMode next)
    {
        if (port.AccessMode == next)
        {
            return;
        }

        var previous = port.AccessMode;
        port.AccessMode = next;

        Raise(port, PortStateMachine.AccessMode, (int)previous, (int)next, next is PortAccessMode.Auto ? 2 : 3);
    }

    private void MoveAssociation(LoadPort port, PortAssociationState next, string? carrierId)
    {
        var previous = port.AssociationState;

        port.AssociationState = next;
        port.AssociatedCarrierId = carrierId;

        // From one carrier to another is a move, and so is from a carrier to the same one started over.
        if (previous != next || next is PortAssociationState.Associated)
        {
            Raise(
                port,
                PortStateMachine.AssociationState,
                (int)previous,
                (int)next,
                next is PortAssociationState.NotAssociated ? 3 : previous is PortAssociationState.Associated ? 4 : 2);
        }
    }

    private void MoveReservation(LoadPort port, PortReservationState next)
    {
        if (port.ReservationState == next)
        {
            return;
        }

        var previous = port.ReservationState;
        port.ReservationState = next;

        Raise(port, PortStateMachine.ReservationState, (int)previous, (int)next, next is PortReservationState.Reserved ? 2 : 3);
    }

    /// <summary>Raises a port transition, after the port has already moved.</summary>
    /// <remarks>
    /// After: a handler reading the port it was just told about has to see the state the event is
    /// announcing. The same order the carrier transitions use.
    /// </remarks>
    private void Raise(LoadPort port, PortStateMachine machine, int? previous, int current, params int[] transitions)
        => PortStateChanged?.Invoke(this, new PortStateChangedEventArgs
        {
            Port = port,
            StateMachine = machine,
            Transitions = transitions,
            Previous = previous,
            Current = current,
        });
}
