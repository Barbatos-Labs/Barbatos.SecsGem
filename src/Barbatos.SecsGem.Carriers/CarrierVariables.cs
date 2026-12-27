// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Carriers;

/// <summary>The status variables that E87 names, read from a machine's carriers and ports.</summary>
/// <remarks>
/// <para>
/// A host asks for these with S1F3, and has them in its reports: where each carrier is, and what each port is
/// ready to do. Each method makes the value of one, with the nesting that public sources print, and is what a
/// status variable reads:
/// </para>
/// <code>
/// model.AddStatusVariable(5109, "CarrierLocationMatrix", variables.CarrierLocationMatrix);
/// </code>
/// <para>
/// The <c>VID</c>s are the machine's, and so is which of them it has. The name in a method's summary is the
/// variable's. Every list of ports is in the order of the port numbers, with an element for each port.
/// </para>
/// <para>
/// One vendor's manual prints all of these, and another's five of them. The two agree about the five, except
/// the order inside <c>PortStateInfo</c>: see <see cref="TransferStateFirst"/>. <see cref="PortList"/>,
/// <see cref="PortAccessModeList"/> and <see cref="CarrierOutQueue"/> have the one witness.
/// </para>
/// </remarks>
public sealed class CarrierVariables
{
    private readonly CarrierManager _manager;

    /// <summary>Reads the variables of a machine.</summary>
    /// <param name="manager">The state machines.</param>
    /// <exception cref="ArgumentNullException"><paramref name="manager"/> is <see langword="null"/>.</exception>
    public CarrierVariables(CarrierManager manager)
        => _manager = manager ?? throw new ArgumentNullException(nameof(manager));

    /// <summary>Gets whether <c>PortStateInfo</c> has the transfer state before the association state.</summary>
    /// <remarks>
    /// By default it has the association state first, as two manuals of one vendor print it. Another vendor's
    /// manual prints them the other way round, and nothing in the value says which is which. So a machine's
    /// own documentation has to.
    /// </remarks>
    public bool TransferStateFirst { get; init; }

    /// <summary>Reads <c>CarrierLocationMatrix</c>: each place in the machine, and the carrier that is there.</summary>
    /// <returns>A list of <c>{LocationID, CarrierID}</c>, the ports before the buffer.</returns>
    /// <remarks>
    /// Zero-length for a place with nothing in it, and for a port with a carrier that nobody could name. One
    /// that the host has announced, or bound to a port, is in no place until it is there. A carrier that is
    /// being moved is where it was until the machine says that it has arrived.
    /// </remarks>
    public SecsItem CarrierLocationMatrix() => _manager.Read((ports, places, carriers, _) => SecsItem.L(
    [
        .. ports.Select(port => Place(
            port.LocationId,
            carriers.FirstOrDefault(carrier => carrier.PortId == port.PortId)?.CarrierId)),
        .. places.Select(static place => Place(place.LocationId, place.CarrierId)),
    ]));

    /// <summary>Reads <c>PortList</c>: the number of each load port.</summary>
    /// <returns>A list of <c>U1</c>.</returns>
    public SecsItem PortList() => EachPort(static port => SecsItem.U1(port.PortId));

    /// <summary>Reads <c>PortAccessModeList</c>: who drives each load port.</summary>
    /// <returns>A list of <c>U1</c>, each a <see cref="PortAccessMode"/>.</returns>
    public SecsItem PortAccessModeList() => EachPort(static port => SecsItem.U1((byte)port.AccessMode));

    /// <summary>Reads <c>PortAssociationStateList</c>: whether a carrier belongs to each load port.</summary>
    /// <returns>A list of <c>U1</c>, each a <see cref="PortAssociationState"/>.</returns>
    public SecsItem PortAssociationStateList() => EachPort(static port => SecsItem.U1((byte)port.AssociationState));

    /// <summary>Reads <c>LoadPortReservationStateList</c>: whether each load port is held for a carrier.</summary>
    /// <returns>A list of <c>U1</c>, each a <see cref="PortReservationState"/>.</returns>
    /// <remarks>One of the two vendors calls it <c>PortReservationStateList</c>.</remarks>
    public SecsItem LoadPortReservationStateList() => EachPort(static port => SecsItem.U1((byte)port.ReservationState));

    /// <summary>Reads <c>PortTransferStateList</c>: what each load port is ready to do.</summary>
    /// <returns>A list of <c>U1</c>, each a <see cref="PortTransferState"/>.</returns>
    public SecsItem PortTransferStateList() => EachPort(static port => SecsItem.U1((byte)port.TransferState));

    /// <summary>Reads <c>PortStateInfoList</c>: the association and the transfer state of each load port.</summary>
    /// <returns>A list of lists of two <c>U1</c>, in the order that <see cref="TransferStateFirst"/> says.</returns>
    public SecsItem PortStateInfoList() => EachPort(StateInfo);

    /// <summary>Makes <c>PortStateInfo</c>: the association and the transfer state of one load port.</summary>
    /// <param name="port">The port.</param>
    /// <returns>A list of two <c>U1</c>, in the order that <see cref="TransferStateFirst"/> says.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="port"/> is <see langword="null"/>.</exception>
    /// <remarks>The data variable of a port's event, which goes into the report of that event.</remarks>
    public SecsItem PortStateInfo(LoadPort port)
    {
        ArgumentNullException.ThrowIfNull(port);

        return _manager.Read((_, _, _, _) => StateInfo(port));
    }

    /// <summary>Reads <c>CarrierOutQueue</c>: the carriers the host wants out of the buffer, the next one first.</summary>
    /// <returns>A list of <c>{CarrierID, PortID}</c>. The port is a <c>U1</c> with no value where the host left it open.</returns>
    public SecsItem CarrierOutQueue() => _manager.Read(static (_, _, _, wanted) => SecsItem.L(
    [
        .. wanted.Select(static one => SecsItem.L(
            SecsItem.A(one.CarrierId),
            one.PortId is { } port ? SecsItem.U1(port) : SecsItem.U1())),
    ]));

    private SecsItem EachPort(Func<LoadPort, SecsItem> read)
        => _manager.Read((ports, _, _, _) => SecsItem.L([.. ports.Select(read)]));

    private SecsItem StateInfo(LoadPort port)
    {
        var association = SecsItem.U1((byte)port.AssociationState);
        var transfer = SecsItem.U1((byte)port.TransferState);

        return TransferStateFirst ? SecsItem.L(transfer, association) : SecsItem.L(association, transfer);
    }

    private static SecsItem Place(string locationId, string? carrierId)
        => SecsItem.L(SecsItem.A(locationId), SecsItem.A(carrierId ?? string.Empty));
}
