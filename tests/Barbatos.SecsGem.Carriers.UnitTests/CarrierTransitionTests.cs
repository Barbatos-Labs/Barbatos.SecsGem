// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;
using static Barbatos.SecsGem.Carriers.UnitTests.Machine;

namespace Barbatos.SecsGem.Carriers.UnitTests;

/// <summary>E87's transitions by the numbers two manufacturers' manuals print for them.</summary>
public sealed class CarrierTransitionTests
{
    private const string Other = "CAR-002";

    // ------------------------------------------------------------------- of a carrier

    /// <summary>What a manager says of its carriers, as the number, the states and the reason.</summary>
    private static List<string> Listen(CarrierManager manager)
    {
        List<string> said = [];

        manager.CarrierCreated += (_, args) => said.Add($"{(int)CarrierTransition.Created} {args.Carrier.CarrierId}");
        manager.CarrierRemoved += (_, args) => said.Add($"{(int)CarrierTransition.Removed} {args.Carrier.CarrierId}");
        manager.CarrierStateChanged += (_, args) => said.Add(
            $"{(int)args.Transition} {args.Carrier.CarrierId} {args.StateMachine} {args.Previous?.ToString() ?? "none"}>{args.Current} {args.Reason}".TrimEnd());

        return said;
    }

    [Theory]
    [InlineData("announced", 2, "none>0")]
    [InlineData("read", 3, "none>1")]
    [InlineData("named", 4, "none>2")]
    [InlineData("refused", 5, "none>3")]
    public void A_carrier_begins_with_four_transitions(string how, int number, string states)
    {
        var manager = WithPorts(1);
        var said = Listen(manager);
        manager.CarrierStateChanged += (_, args) => Assert.Same(args.Carrier, manager.FindCarrier(Name));

        if (how is "announced")
        {
            Accepted(manager.Do(CarrierActions.CarrierNotification));
        }
        else
        {
            manager.Land(how is "read" ? Name : null);

            if (how is not "read")
            {
                Assert.Empty(said);
                Accepted(manager.Do(how is "named" ? CarrierActions.ProceedWithCarrier : CarrierActions.CancelCarrier, portId: 1));
            }
        }

        Assert.Equal(
            [$"1 {Name}", $"{number} {Name} IdStatus {states}", $"12 {Name} SlotMapStatus none>0", $"17 {Name} AccessStatus none>0"],
            said);
    }

    [Fact]
    public void A_label_is_settled_by_its_own_number()
    {
        // 6: it is the one that was expected.
        var manager = WithPorts(1);
        Accepted(manager.Do(CarrierActions.Bind, portId: 1));
        var said = Listen(manager);
        manager.Land();
        Assert.Equal([$"6 {Name} IdStatus 0>2"], said);

        // 7 and 8: it cannot be read, and the host lets it through.
        manager = WithPorts(1);
        Accepted(manager.Do(CarrierActions.Bind, portId: 1));
        said = Listen(manager);
        manager.Land(carrierId: null);
        Accepted(manager.Do(CarrierActions.ProceedWithCarrier));
        Assert.Equal([$"7 {Name} IdStatus 0>1 ReadFail", $"8 {Name} IdStatus 1>2"], said);

        // 7 and 9: it was announced, and is on a port that was bound to another. The host refuses it.
        manager = WithPorts(1);
        Accepted(manager.Do(CarrierActions.Bind, Other, portId: 1));
        Accepted(manager.Do(CarrierActions.CarrierNotification));
        said = Listen(manager);
        manager.Land();
        Accepted(manager.Do(CarrierActions.CancelCarrier));
        Assert.Equal([$"21 {Other}", $"7 {Name} IdStatus 0>1 WrongPort", $"9 {Name} IdStatus 1>3 CancelledByHost"], said);
    }

    [Fact]
    public void A_slot_map_is_settled_by_its_own_number()
    {
        // 13: it is the one the host gave.
        var manager = WithPorts(1);
        Accepted(manager.Do(CarrierActions.Bind, portId: 1, properties: FourSlots()));
        manager.Land();
        var said = Listen(manager);
        Accepted(manager.ReadSlotMap(Name, Slots(1, 1, 0, 1)));
        Assert.Equal([$"13 {Name} SlotMapStatus 0>2"], said);

        // 14 and 15: it cannot be read, and the host lets it through.
        manager = WithPorts(1);
        Accepted(manager.Do(CarrierActions.Bind, portId: 1));
        manager.Land();
        said = Listen(manager);
        Accepted(manager.ReadSlotMap(Name, slotMap: null));
        Accepted(manager.Do(CarrierActions.ProceedWithCarrier));
        Assert.Equal([$"14 {Name} SlotMapStatus 0>1 ReadFail", $"15 {Name} SlotMapStatus 1>2"], said);

        // 14 and 16: nobody gave one, and the host refuses it.
        manager = WithPorts(1);
        Accepted(manager.Do(CarrierActions.Bind, portId: 1));
        manager.Land();
        said = Listen(manager);
        Accepted(manager.ReadSlotMap(Name, Slots(1)));
        Accepted(manager.Do(CarrierActions.CancelCarrier));
        Assert.Equal(
            [$"14 {Name} SlotMapStatus 0>1 VerificationNeeded", $"16 {Name} SlotMapStatus 1>3 CancelledByHost"],
            said);

        // What it was left to the host for stays, and what the host then did is the event's.
        Assert.Equal(CarrierReason.VerificationNeeded, manager.Carrier().SlotMapReason);
    }

    [Theory]
    [InlineData(false, 19, "1>2")]
    [InlineData(true, 20, "1>3")]
    public void A_carrier_is_worked_on_and_ends(bool isStopped, int number, string states)
    {
        var manager = WithPorts(1);
        manager.Verify();
        var said = Listen(manager);

        Accepted(manager.BeginAccess(Name));
        Accepted(manager.EndAccess(Name, isStopped));
        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToUnload));
        Accepted(manager.RemoveCarrier(1));

        Assert.Equal([$"18 {Name} AccessStatus 0>1", $"{number} {Name} AccessStatus {states}", $"21 {Name}"], said);
    }

    // ------------------------------------------------------------------- without a reader

    [Theory]
    [InlineData(false, 10, CarrierIdStatus.WaitingForHost)]
    [InlineData(true, 11, CarrierIdStatus.IdVerificationOk)]
    public void A_bound_carrier_nobody_can_check_is_the_hosts_to_judge_or_let_through(
        bool bypasses,
        int number,
        CarrierIdStatus status)
    {
        var manager = WithPorts(1);
        Assert.False(manager.BypassReadId);
        manager.BypassReadId = bypasses;
        Assert.Equal(bypasses, manager.BypassReadId);

        Accepted(manager.SetIdReaderAvailable(1, isAvailable: false));
        Accepted(manager.Do(CarrierActions.Bind, portId: 1));

        var failed = 0;
        manager.CarrierIdReadFailed += (_, _) => failed++;
        manager.UnknownCarrierId += (_, _) => failed++;
        var said = Listen(manager);

        manager.Land(carrierId: null);

        // It has no reason: the machine did not try.
        Assert.Equal([$"{number} {Name} IdStatus 0>{(int)status}"], said);
        Assert.Equal(status, manager.Carrier().IdStatus);
        Assert.Equal((byte)1, manager.Carrier().PortId);
        Assert.Equal(0, failed);
    }

    [Theory]
    [InlineData(true, false, "read fail 1")]
    [InlineData(true, true, "read fail 1")]
    [InlineData(false, false, "unknown 1")]
    [InlineData(false, true, "unknown 1")]
    public void A_host_is_told_of_a_carrier_nobody_expected_and_nobody_could_read(bool hasReader, bool bypasses, string expected)
    {
        var manager = WithPorts(1);
        manager.BypassReadId = bypasses;
        Accepted(manager.SetIdReaderAvailable(1, hasReader));

        List<string> told = [];
        manager.CarrierIdReadFailed += (_, args) => told.Add($"read fail {args.Port.PortId}{args.Carrier?.CarrierId}");
        manager.UnknownCarrierId += (_, args) => told.Add($"unknown {args.Port.PortId}{args.Carrier?.CarrierId}");
        var said = Listen(manager);

        manager.Land(carrierId: null);

        Assert.Equal([expected], told);
        Assert.Empty(said);
        Assert.Empty(manager.Carriers);
    }

    [Fact]
    public void A_name_somebody_typed_is_a_name()
    {
        var manager = WithPorts(1);
        Accepted(manager.SetIdReaderAvailable(1, isAvailable: false));
        Accepted(manager.Do(CarrierActions.Bind, portId: 1));
        var said = Listen(manager);

        manager.Land();

        Assert.Equal([$"6 {Name} IdStatus 0>2"], said);
    }

    [Fact]
    public void A_reader_that_stops_and_works_again_is_said_once_each()
    {
        var manager = WithPorts(1);
        List<bool> said = [];
        manager.IdReaderChanged += (_, args) => said.Add(args.Port.IsIdReaderAvailable);

        Assert.True(manager.Port().IsIdReaderAvailable);

        Accepted(manager.SetIdReaderAvailable(1, isAvailable: true));
        Accepted(manager.SetIdReaderAvailable(1, isAvailable: false));
        Accepted(manager.SetIdReaderAvailable(1, isAvailable: false));
        Accepted(manager.SetIdReaderAvailable(1, isAvailable: true));

        Assert.Equal([false, true], said);
    }

    [Fact]
    public void A_name_that_is_here_already_is_told_with_the_port_it_turned_up_at()
    {
        var manager = WithPorts(1, 2);
        manager.Land();
        Accepted(manager.PlaceCarrier(2));
        List<string> said = [];
        manager.DuplicateCarrierId += (_, args) => said.Add($"{args.Port.PortId} {args.Carrier?.CarrierId}@{args.Carrier?.LocationId}");

        var before = manager.Picture();
        Refused(manager.ReadCarrierId(2, Name), ServiceErrorCodes.ObjectIdentifierInUse, CarrierAcknowledgement.Rejected);

        Assert.Equal([$"2 {Name}@LP1"], said);
        Assert.Equal(before, manager.Picture());
    }

    // ------------------------------------------------------------------- of a port

    /// <summary>What a manager says of its ports, by the numbers.</summary>
    private static List<string> ListenToPorts(CarrierManager manager)
    {
        List<string> said = [];

        manager.PortStateChanged += (_, args) => said.Add(
            $"{args.StateMachine} {string.Join('+', args.Transitions)}: {args.Previous?.ToString() ?? "none"}>{args.Current}");

        return said;
    }

    [Fact]
    public void A_port_goes_out_of_service_and_changes_who_drives_it_by_number()
    {
        var manager = WithPorts(1);
        var said = ListenToPorts(manager);

        Assert.Equal(CarrierAcknowledgement.Performed, manager.ChangeAccess(PortAccessMode.Auto, []).Acknowledgement);
        Assert.Equal(CarrierAcknowledgement.Performed, manager.ChangeAccess(PortAccessMode.Auto, []).Acknowledgement);
        Assert.Equal(CarrierAcknowledgement.Performed, manager.ChangeAccess(PortAccessMode.Manual, []).Acknowledgement);
        Accepted(manager.SetServiceStatus(1, inService: false));

        Assert.Equal(["AccessMode 2: 0>1", "AccessMode 3: 1>0", "TransferState 3: 2>0"], said);
    }

    [Fact]
    public void A_port_that_gets_another_carrier_than_its_own_is_associated_anew()
    {
        var manager = WithPorts(1);
        Accepted(manager.Do(CarrierActions.Bind, Other, portId: 1));
        Accepted(manager.PlaceCarrier(1));
        var said = ListenToPorts(manager);

        Accepted(manager.ReadCarrierId(1, Name));

        Assert.Equal(["AssociationState 4: 1>1"], said);
        Assert.Equal(Name, manager.Port().AssociatedCarrierId);
    }

    [Fact]
    public void A_port_nobody_reserved_stays_in_service_while_a_carrier_is_on_its_way()
    {
        var manager = WithPorts(1);
        Accepted(manager.BeginTransfer(1));

        NotNow(manager.SetServiceStatus(1, inService: false));
        Assert.True(manager.Port().IsInService);

        // Once it will not come, the port is only a port.
        Accepted(manager.FailTransfer(1));
        Accepted(manager.SetServiceStatus(1, inService: false));
    }

    [Fact]
    public void A_transfer_that_is_seen_to_begin_blocks_the_port_until_the_carrier_is_there()
    {
        var manager = WithPorts(1);
        Accepted(manager.DoAtPort(PortActions.ReserveAtPort));
        var said = ListenToPorts(manager);

        Accepted(manager.BeginTransfer(1));
        Assert.True(manager.Port().IsTransferring);
        Assert.Equal(PortTransferState.TransferBlocked, manager.Port().TransferState);

        // It has begun, and nobody else can have the port or take it out of service.
        Refused(manager.DoAtPort(PortActions.ReserveAtPort), ServiceErrorCodes.LoadPortInUse, CarrierAcknowledgement.Rejected);
        NotNow(manager.BeginTransfer(1));
        NotNow(manager.SetServiceStatus(1, inService: false));

        Accepted(manager.PlaceCarrier(1));
        Assert.False(manager.Port().IsTransferring);
        Assert.True(manager.Port().IsOccupied);

        // There is no transfer left to fail, and the port takes no second carrier.
        NotNow(manager.FailTransfer(1));
        NotNow(manager.PlaceCarrier(1));

        Assert.Equal(["TransferState 6: 2>1", "ReservationState 3: 1>0"], said);
    }

    [Fact]
    public void A_transfer_away_ends_with_the_carrier()
    {
        var manager = WithPorts(1);
        manager.Land();
        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToUnload));
        var said = ListenToPorts(manager);

        Accepted(manager.BeginTransfer(1));
        NotNow(manager.PlaceCarrier(1));
        Assert.Single(manager.Carriers);

        Accepted(manager.RemoveCarrier(1));
        Assert.False(manager.Port().IsTransferring);
        Assert.Empty(manager.Carriers);

        // It is gone, and the port is still blocked for the next one.
        NotNow(manager.PlaceCarrier(1));
        NotNow(manager.FailTransfer(1));
        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToLoad));

        Assert.Equal(["TransferState 7: 3>1", "AssociationState 3: 1>0", "TransferState 8: 1>2"], said);
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 3)]
    public void A_transfer_that_failed_leaves_the_port_ready_for_the_same_one(bool isLeaving, int state)
    {
        var manager = WithPorts(1);

        if (isLeaving)
        {
            manager.Land();
            Accepted(manager.SetTransferState(1, PortTransferState.ReadyToUnload));
        }

        NotNow(manager.FailTransfer(1));
        Accepted(manager.BeginTransfer(1));
        var said = ListenToPorts(manager);

        Accepted(manager.FailTransfer(1));

        Assert.Equal([$"TransferState 10+5: 1>{state}"], said);
        Assert.False(manager.Port().IsTransferring);
        Assert.Equal((PortTransferState)state, manager.Port().TransferState);
    }

    [Fact]
    public void A_transfer_begins_at_a_port_that_is_ready_for_one()
    {
        var manager = new CarrierManager();
        manager.AddPort(1);

        NotNow(manager.BeginTransfer(1));
        Accepted(manager.SetServiceStatus(1, inService: true));
        NotNow(manager.BeginTransfer(1));
        Assert.False(manager.Port().IsTransferring);

        // A port that is only blocked expects nobody, and one that is made ready again neither.
        NotNow(manager.PlaceCarrier(1));
        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToLoad));
        Accepted(manager.BeginTransfer(1));
        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToLoad));
        Accepted(manager.SetTransferState(1, PortTransferState.TransferBlocked));
        Assert.False(manager.Port().IsTransferring);
        NotNow(manager.PlaceCarrier(1));

        foreach (var result in (CarrierActionResult[])
            [manager.BeginTransfer(9), manager.FailTransfer(9), manager.SetIdReaderAvailable(9, isAvailable: false)])
        {
            Refused(result, ServiceErrorCodes.LoadPortDoesNotExist, CarrierAcknowledgement.Rejected);
        }
    }

    // ------------------------------------------------------------------- and its place

    [Fact]
    public void A_carrier_that_moves_inside_the_machine_says_from_where_to_where()
    {
        var manager = WithPorts(1, 2);
        manager.AddStorageLocation("BUFFER-1");
        manager.AddStorageLocation("BUFFER-2");

        List<string> moves = [];
        manager.CarrierLocationChanged += (_, args) =>
        {
            Assert.Equal(args.Carrier.LocationId, args.Current);
            moves.Add($"{args.Carrier.CarrierId} {args.Previous}>{args.Current}");
        };

        // Arriving is not moving inside the machine.
        manager.Land();
        Assert.Empty(moves);

        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToUnload));
        Accepted(manager.BeginTransfer(1));
        Accepted(manager.StoreCarrier("BUFFER-1", Name));
        Assert.False(manager.Port().IsTransferring);
        Accepted(manager.StoreCarrier("BUFFER-2", Name));

        Accepted(manager.BeginTransfer(2));
        Accepted(manager.FetchCarrier("BUFFER-2", 2));
        Assert.False(manager.Port(2).IsTransferring);
        Assert.Equal(Name, manager.Port(2).AssociatedCarrierId);

        Assert.Equal([$"{Name} LP1>BUFFER-1", $"{Name} BUFFER-1>BUFFER-2", $"{Name} BUFFER-2>LP2"], moves);

        // Neither is leaving it, nor being found in the buffer after a restart.
        Accepted(manager.SetTransferState(2, PortTransferState.ReadyToUnload));
        Accepted(manager.RemoveCarrier(2));
        Accepted(manager.Do(CarrierActions.CarrierNotification));
        Accepted(manager.StoreCarrier("BUFFER-1", Name));
        Assert.Equal(3, moves.Count);
    }

    [Fact]
    public void A_carrier_from_the_buffer_does_not_take_a_port_that_is_held_for_another()
    {
        var manager = WithPorts(1, 2);
        manager.AddStorageLocation("BUFFER-1");
        manager.Land();
        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToUnload));
        Accepted(manager.StoreCarrier("BUFFER-1", Name));

        Accepted(manager.Do(CarrierActions.Bind, Other, portId: 2));
        Accepted(manager.BeginTransfer(2));

        Refused(manager.FetchCarrier("BUFFER-1", 2), ServiceErrorCodes.LoadPortInUse, CarrierAcknowledgement.Rejected);
        Assert.Equal(Other, manager.Port(2).AssociatedCarrierId);
    }

    // ------------------------------------------------------------------- after a restart

    [Fact]
    public void A_transfer_and_a_reader_are_written_down_and_not_believed()
    {
        var manager = WithPorts(1, 2, 3);
        Accepted(manager.BeginTransfer(1));
        Accepted(manager.SetTransferState(2, PortTransferState.TransferBlocked));
        Accepted(manager.SetIdReaderAvailable(2, isAvailable: false));
        Accepted(manager.SetTransferState(3, PortTransferState.TransferBlocked));

        var snapshot = manager.Capture();
        Assert.Equal([true, false, false], snapshot.Ports.Select(static port => port.IsTransferring));
        Assert.Equal([true, false, true], snapshot.Ports.Select(static port => port.IsIdReaderAvailable));

        var again = new CarrierManager();
        again.AddPort(1);
        again.AddPort(2);
        again.AddPort(3);
        var report = again.Restore(snapshot);

        Assert.True(report.IsAccepted);
        Assert.Equal(["port 1", "port 2"], report.Adjusted.Keys.Order());
        Assert.Contains("interrupted", report.Adjusted["port 1"], StringComparison.Ordinal);
        Assert.Contains("did not work", report.Adjusted["port 2"], StringComparison.Ordinal);
        Assert.All(again.Ports, static port =>
        {
            Assert.False(port.IsTransferring);
            Assert.True(port.IsIdReaderAvailable);
        });

        // Nothing is on its way, so nothing is put down without the port being ready for it.
        NotNow(again.PlaceCarrier(1));
        NotNow(again.FailTransfer(1));
    }
}
