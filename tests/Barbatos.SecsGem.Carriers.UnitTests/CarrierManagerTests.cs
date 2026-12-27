// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;
using static Barbatos.SecsGem.Carriers.UnitTests.Machine;

namespace Barbatos.SecsGem.Carriers.UnitTests;

/// <summary>What the machine does with ports and carriers, with no link anywhere near it.</summary>
/// <remarks>
/// The rules are E87's as this library understands them from public descriptions of it, and the
/// catalogue cannot check them the way it checks a body. These tests make them explicit, so a fab that
/// disagrees has something to point at.
/// </remarks>
public sealed class CarrierManagerTests
{
    // --------------------------------------------------------------------- the ports

    [Fact]
    public void A_port_starts_out_of_service_and_is_put_in_service_blocked()
    {
        var manager = new CarrierManager();
        var port = manager.AddPort(1);

        Assert.Equal(PortTransferState.OutOfService, port.TransferState);
        Assert.False(port.IsInService);
        Assert.Equal("LP1", port.LocationId);
        NotNow(manager.SetTransferState(1, PortTransferState.ReadyToLoad));
        NotNow(manager.PlaceCarrier(1));

        Accepted(manager.SetServiceStatus(1, inService: true));

        // In service is not ready: the machine still has to say that a carrier may be put on it.
        Assert.Equal(PortTransferState.TransferBlocked, port.TransferState);
        NotNow(manager.PlaceCarrier(1));

        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToLoad));
        Accepted(manager.PlaceCarrier(1));
        Assert.True(port.IsOccupied);
        Assert.Equal(PortTransferState.TransferBlocked, port.TransferState);
    }

    [Fact]
    public void A_place_is_declared_once_and_has_one_name()
    {
        var manager = new CarrierManager();
        var port = manager.AddPort(1, "LEFT");

        Assert.Same(port, manager.AddPort(1, "RIGHT"));
        Assert.Equal("LEFT", port.LocationId);
        Assert.Throws<ArgumentException>(() => manager.AddPort(2, "LEFT"));
        Assert.Throws<ArgumentException>(() => manager.AddPort(2, string.Empty));
        Assert.Throws<ArgumentException>(() => manager.AddStorageLocation("LEFT"));

        var place = manager.AddStorageLocation("BUFFER-1");

        Assert.Same(place, manager.AddStorageLocation("BUFFER-1"));
        Assert.Throws<ArgumentException>(() => manager.AddPort(2, "BUFFER-1"));
        Assert.Throws<ArgumentException>(() => manager.AddStorageLocation(string.Empty));
    }

    [Fact]
    public void A_port_there_is_none_of_is_refused_by_every_method_that_names_one()
    {
        var manager = WithPorts(1);

        foreach (var result in (CarrierActionResult[])
        [
            manager.PlaceCarrier(9),
            manager.ReadCarrierId(9, Name),
            manager.RemoveCarrier(9),
            manager.SetTransferState(9, PortTransferState.ReadyToLoad),
            manager.SetServiceStatus(9, inService: true),
        ])
        {
            Refused(result, ServiceErrorCodes.LoadPortDoesNotExist, CarrierAcknowledgement.Rejected);
        }
    }

    [Fact]
    public void A_transfer_state_has_to_fit_what_is_on_the_port()
    {
        var manager = WithPorts(1);

        // A service decision, and it is made by the method that makes it.
        Refused(
            manager.SetTransferState(1, PortTransferState.OutOfService),
            ServiceErrorCodes.InvalidParameter,
            CarrierAcknowledgement.InvalidData);
        Refused(
            manager.SetTransferState(1, PortTransferState.ReadyToUnload),
            ServiceErrorCodes.MissingCarrier,
            CarrierAcknowledgement.Rejected);

        manager.Land();

        Refused(
            manager.SetTransferState(1, PortTransferState.ReadyToLoad),
            ServiceErrorCodes.LoadPortInUse,
            CarrierAcknowledgement.Rejected);
        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToUnload));
        Assert.Equal(PortTransferState.ReadyToUnload, manager.Port().TransferState);
    }

    [Fact]
    public void A_port_is_not_taken_out_of_service_from_under_a_carrier()
    {
        var manager = WithPorts(1, 2);

        manager.Land();
        NotNow(manager.SetServiceStatus(1, inService: false));

        Accepted(manager.DoAtPort(PortActions.ReserveAtPort, 2));
        NotNow(manager.SetServiceStatus(2, inService: false));
        Assert.True(manager.Port(2).IsInService);

        Accepted(manager.DoAtPort(PortActions.CancelReservationAtPort, 2));
        Accepted(manager.SetServiceStatus(2, inService: false));

        // Said twice is not a mistake.
        Accepted(manager.SetServiceStatus(2, inService: false));
        Assert.False(manager.Port(2).IsInService);
    }

    // ----------------------------------------------------------------- a carrier arrives

    [Fact]
    public void A_carrier_nobody_announced_waits_for_the_host_twice()
    {
        var manager = WithPorts(1);

        manager.Land();

        var carrier = manager.Carrier();

        Assert.Equal(CarrierIdStatus.WaitingForHost, carrier.IdStatus);
        Assert.Equal((byte)1, carrier.PortId);
        Assert.Equal("LP1", carrier.LocationId);
        Assert.Equal(Name, manager.Port().AssociatedCarrierId);
        Assert.Equal(PortAssociationState.Associated, manager.Port().AssociationState);
        NotNow(manager.ReadSlotMap(Name, Slots(1)));

        Accepted(manager.Do(CarrierActions.ProceedWithCarrier));
        Accepted(manager.ReadSlotMap(Name, Slots(1, 1, 0, 1)));

        // Nobody said what was in it, so somebody has to say that what was found is right.
        Assert.Equal(CarrierSlotMapStatus.WaitingForHost, carrier.SlotMapStatus);
        Assert.Equal(CarrierReason.VerificationNeeded, carrier.SlotMapReason);
        Assert.Equal(4, carrier.Capacity);
        Assert.Equal(3, carrier.SubstrateCount);
        NotNow(manager.BeginAccess(Name));

        Accepted(manager.Do(CarrierActions.ProceedWithCarrier));
        Assert.True(carrier.IsVerified);
        NotNow(manager.Do(CarrierActions.ProceedWithCarrier));
        Accepted(manager.BeginAccess(Name));
    }

    [Fact]
    public void A_carrier_the_host_described_needs_nobody_to_agree_it()
    {
        var manager = WithPorts(1);

        Accepted(manager.Do(CarrierActions.CarrierNotification, properties: FourSlots()));

        var carrier = manager.Carrier();

        Assert.Equal(CarrierIdStatus.IdNotRead, carrier.IdStatus);
        Assert.Equal(string.Empty, carrier.LocationId);
        Assert.Null(carrier.PortId);

        manager.Land();
        Assert.Same(carrier, manager.Carrier());
        Assert.Equal(CarrierIdStatus.IdVerificationOk, carrier.IdStatus);

        // A host writes "not empty" of what a machine that has looked calls correctly occupied.
        Accepted(manager.ReadSlotMap(Name, Slots(1, 1, 0, 1)));

        Assert.True(carrier.IsVerified);
        Assert.Null(carrier.SlotMapReason);
        Assert.Equal(Slots(1, 1, 0, 1), carrier.SlotMap);
        Assert.Equal("LOT-2", carrier.ContentMap[3].LotId);
        Assert.Equal("PRODUCT", carrier.Usage);
    }

    public static TheoryData<CarrierSlotState[]?, CarrierReason> MapsThatNeedAHost { get; } = new()
    {
        { null, CarrierReason.ReadFail },
        { Slots(1, 1, 1, 1), CarrierReason.VerificationByEquipmentUnsuccessful },
        { Slots(1, 0, 1, 1), CarrierReason.VerificationByEquipmentUnsuccessful },
        { Slots(1, 1, 0), CarrierReason.VerificationByEquipmentUnsuccessful },
        {
            [CarrierSlotState.CorrectlyOccupied, CarrierSlotState.CorrectlyOccupied, CarrierSlotState.Undefined, CarrierSlotState.CorrectlyOccupied],
            CarrierReason.VerificationByEquipmentUnsuccessful
        },
        {
            [CarrierSlotState.CorrectlyOccupied, CarrierSlotState.DoubleSlotted, CarrierSlotState.Empty, CarrierSlotState.CorrectlyOccupied],
            CarrierReason.ImproperSubstratePosition
        },
        {
            [CarrierSlotState.CrossSlotted, CarrierSlotState.CorrectlyOccupied, CarrierSlotState.Empty, CarrierSlotState.CorrectlyOccupied],
            CarrierReason.ImproperSubstratePosition
        },
    };

    [Theory]
    [MemberData(nameof(MapsThatNeedAHost))]
    public void A_map_that_is_not_the_one_the_host_gave_waits_and_says_why(
        CarrierSlotState[]? read,
        CarrierReason reason)
    {
        var manager = WithPorts(1);

        Accepted(manager.Do(CarrierActions.CarrierNotification, properties: FourSlots()));
        manager.Land();
        Accepted(manager.ReadSlotMap(Name, read));

        var carrier = manager.Carrier();

        Assert.Equal(CarrierSlotMapStatus.WaitingForHost, carrier.SlotMapStatus);
        Assert.Equal(reason, carrier.SlotMapReason);

        // What was read, or what the host said where nothing was.
        Assert.Equal(read ?? Slots(2, 2, 0, 2), carrier.SlotMap);

        // Agreed now, and what it was agreed in spite of is still there to be read.
        Accepted(manager.Do(CarrierActions.ProceedWithCarrier));
        Assert.True(carrier.IsVerified);
        Assert.Equal(reason, carrier.SlotMapReason);
    }

    [Fact]
    public void A_map_is_read_once_and_has_slots_and_states_there_are()
    {
        var manager = WithPorts(1);

        manager.Land();
        Accepted(manager.Do(CarrierActions.ProceedWithCarrier));

        foreach (var map in (CarrierSlotState[][])[[], new CarrierSlotState[256], [(CarrierSlotState)6]])
        {
            Refused(manager.ReadSlotMap(Name, map), ServiceErrorCodes.InvalidParameter, CarrierAcknowledgement.InvalidData);
        }

        Accepted(manager.ReadSlotMap(Name, Enumerable.Repeat(CarrierSlotState.CorrectlyOccupied, 255).ToArray()));
        Assert.Equal(255, manager.Carrier().SubstrateCount);
        NotNow(manager.ReadSlotMap(Name, Slots(1)));
        Refused(
            manager.ReadSlotMap("CAR-404", Slots(1)),
            ServiceErrorCodes.UnknownObjectInstance,
            CarrierAcknowledgement.InvalidData);
    }

    // ------------------------------------------------------------------- the label

    [Fact]
    public void The_carrier_a_port_is_bound_to_is_the_one_it_expects()
    {
        var manager = WithPorts(1);

        Accepted(manager.Do(CarrierActions.Bind, portId: 1));
        Assert.Equal(PortReservationState.Reserved, manager.Port().ReservationState);

        manager.Land();

        Assert.Equal(CarrierIdStatus.IdVerificationOk, manager.Carrier().IdStatus);
        Assert.Equal(PortReservationState.NotReserved, manager.Port().ReservationState);
        Assert.Equal(PortAssociationState.Associated, manager.Port().AssociationState);

        // Once is enough.
        NotNow(manager.ReadCarrierId(1, Name));
        NotNow(manager.ReadCarrierId(1, "CAR-002"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Another_carrier_than_the_one_expected_is_the_hosts_to_judge(bool isAnnounced)
    {
        var manager = WithPorts(1);
        List<string> gone = [];
        manager.CarrierRemoved += (_, args) => gone.Add(args.Carrier.CarrierId);

        Accepted(manager.Do(CarrierActions.Bind, portId: 1));

        if (isAnnounced)
        {
            Accepted(manager.Do(CarrierActions.CarrierNotification, "CAR-002"));
        }

        manager.Land("CAR-002");

        // What was expected there is not coming, and the one that came waits even though it is known.
        Assert.Equal([Name], gone);
        Assert.Null(manager.FindCarrier(Name));
        Assert.Equal(CarrierIdStatus.WaitingForHost, manager.Carrier("CAR-002").IdStatus);
        Assert.Equal("CAR-002", manager.Port().AssociatedCarrierId);
    }

    [Fact]
    public void A_carrier_bound_to_one_port_may_turn_up_at_another()
    {
        var manager = WithPorts(1, 2);

        Accepted(manager.Do(CarrierActions.Bind, portId: 2));
        manager.Land(portId: 1);

        Assert.Equal(CarrierIdStatus.IdVerificationOk, manager.Carrier().IdStatus);
        Assert.Equal((byte)1, manager.Carrier().PortId);

        // And the port it was meant for is free again.
        Assert.Equal(PortReservationState.NotReserved, manager.Port(2).ReservationState);
        Assert.Null(manager.Port(2).AssociatedCarrierId);
        manager.Land("CAR-002", 2);
    }

    [Fact]
    public void A_name_is_on_one_port_at_a_time_and_is_not_empty()
    {
        var manager = WithPorts(1, 2);

        manager.Land();
        Accepted(manager.PlaceCarrier(2));

        var before = manager.Picture();

        Refused(manager.ReadCarrierId(2, Name), ServiceErrorCodes.ObjectIdentifierInUse, CarrierAcknowledgement.Rejected);
        Refused(manager.ReadCarrierId(2, string.Empty), ServiceErrorCodes.InvalidParameter, CarrierAcknowledgement.InvalidData);
        Assert.Equal(before, manager.Picture());

        Refused(
            WithPorts(1).ReadCarrierId(1, Name),
            ServiceErrorCodes.MissingCarrier,
            CarrierAcknowledgement.Rejected);
    }

    [Fact]
    public void A_label_nobody_can_read_on_a_bound_port_is_the_expected_carrier_until_the_host_says()
    {
        var manager = WithPorts(1);

        Accepted(manager.Do(CarrierActions.Bind, portId: 1));
        manager.Land(carrierId: null);

        Assert.Equal(CarrierIdStatus.WaitingForHost, manager.Carrier().IdStatus);
        Assert.Equal((byte)1, manager.Carrier().PortId);
        Accepted(manager.Do(CarrierActions.ProceedWithCarrier));
        Assert.Equal(CarrierIdStatus.IdVerificationOk, manager.Carrier().IdStatus);
    }

    // --------------------------------------------------------------- the work and the end

    [Fact]
    public void Access_begins_once_and_ends_one_of_two_ways()
    {
        var manager = WithPorts(1, 2);
        var first = manager.Verify();
        var second = manager.Verify("CAR-002", 2);

        NotNow(manager.EndAccess(Name));
        Accepted(manager.BeginAccess(Name));
        NotNow(manager.BeginAccess(Name));
        Accepted(manager.EndAccess(Name));
        Assert.Equal(CarrierAccessStatus.CarrierComplete, first.AccessStatus);
        NotNow(manager.EndAccess(Name));

        // A carrier that is finished with is not started on again: that is what re-creating it is for.
        NotNow(manager.BeginAccess(Name));

        Accepted(manager.BeginAccess("CAR-002"));
        Accepted(manager.EndAccess("CAR-002", stopped: true));
        Assert.Equal(CarrierAccessStatus.CarrierStopped, second.AccessStatus);

        Refused(manager.BeginAccess("CAR-404"), ServiceErrorCodes.UnknownObjectInstance, CarrierAcknowledgement.InvalidData);
        Refused(manager.EndAccess("CAR-404"), ServiceErrorCodes.UnknownObjectInstance, CarrierAcknowledgement.InvalidData);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_carrier_that_leaves_is_forgotten(bool isNamed)
    {
        var manager = WithPorts(1);
        var gone = 0;
        manager.CarrierRemoved += (_, args) =>
        {
            gone++;
            Assert.Equal(string.Empty, args.Carrier.LocationId);
            Assert.Null(args.Carrier.PortId);
        };

        manager.Land(isNamed ? Name : null);
        NotNow(manager.RemoveCarrier(1));
        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToUnload));
        Accepted(manager.RemoveCarrier(1));

        Assert.Equal(isNamed ? 1 : 0, gone);
        Assert.Empty(manager.Carriers);

        var port = manager.Port();

        Assert.False(port.IsOccupied);
        Assert.Null(port.AssociatedCarrierId);
        Assert.Equal(PortAssociationState.NotAssociated, port.AssociationState);
        Assert.Equal(PortTransferState.TransferBlocked, port.TransferState);

        // And the same name comes back as another carrier.
        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToLoad));
        manager.Land();
        Assert.Equal(CarrierIdStatus.WaitingForHost, manager.Carrier().IdStatus);
    }

    // ------------------------------------------------------------------- what is raised

    [Fact]
    public void Every_change_is_raised_once_with_what_it_was()
    {
        var manager = new CarrierManager();
        List<string> said = [];

        manager.CarrierCreated += (_, args) => said.Add($"+{args.Carrier.CarrierId}@{args.Carrier.LocationId}");
        manager.CarrierRemoved += (_, args) => said.Add($"-{args.Carrier.CarrierId}");
        manager.CarrierStateChanged += (_, args) => said.Add($"{(int)args.Transition}: {args.StateMachine} {args.Previous}>{args.Current}");
        manager.PortStateChanged += (_, args)
            => said.Add($"{args.Port.PortId} {args.StateMachine} {string.Join('+', args.Transitions)}: {args.Previous}>{args.Current}");
        manager.ActionAccepted += (_, args) => said.Add($"{args.Action} {args.CarrierId}/{args.PortId}");

        manager.AddPort(1);
        manager.SetServiceStatus(1, inService: true);
        manager.SetTransferState(1, PortTransferState.ReadyToLoad);
        manager.Do(CarrierActions.Bind, portId: 1);
        manager.PlaceCarrier(1);
        manager.ReadCarrierId(1, Name);
        manager.ReadSlotMap(Name, Slots(1));
        manager.Do(CarrierActions.ProceedWithCarrier);
        manager.BeginAccess(Name);
        manager.EndAccess(Name);
        manager.SetTransferState(1, PortTransferState.ReadyToUnload);
        manager.RemoveCarrier(1);

        Assert.Equal(
        [
            "1 TransferState 1: >0",
            "1 AccessMode 1: >0",
            "1 AssociationState 1: >0",
            "1 ReservationState 1: >0",
            "1 TransferState 2+4: 0>1",
            "1 TransferState 8: 1>2",
            "+CAR-001@",
            "2: IdStatus >0",
            "12: SlotMapStatus >0",
            "17: AccessStatus >0",
            "1 ReservationState 2: 0>1",
            "1 AssociationState 2: 0>1",
            "Bind CAR-001/1",
            "1 ReservationState 3: 1>0",
            "1 TransferState 6: 2>1",
            "6: IdStatus 0>2",
            "14: SlotMapStatus 0>1",
            "15: SlotMapStatus 1>2",
            "ProceedWithCarrier CAR-001/1",
            "18: AccessStatus 0>1",
            "19: AccessStatus 1>2",
            "1 TransferState 9: 1>3",
            "1 AssociationState 3: 1>0",
            "1 TransferState 7: 3>1",
            "-CAR-001",
        ],
        said);
    }

    [Fact]
    public void A_carrier_that_is_announced_where_it_is_is_announced_with_a_place()
    {
        var manager = WithPorts(1);
        var place = string.Empty;
        manager.CarrierCreated += (_, args) => place = args.Carrier.LocationId;

        manager.Land();

        Assert.Equal("LP1", place);
    }

    [Fact]
    public void What_a_caller_is_given_is_a_picture_and_not_the_list()
    {
        var manager = WithPorts(1, 2);
        manager.Land();

        var carriers = manager.Carriers;
        var ports = manager.Ports;

        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToUnload));
        Accepted(manager.RemoveCarrier(1));
        manager.AddPort(3);

        Assert.Single(carriers);
        Assert.Equal(2, ports.Count);
        Assert.Null(manager.FindPort(9));
        Assert.Null(manager.FindCarrier("CAR-404"));
        Assert.Null(manager.FindStorageLocation("BUFFER-404"));
    }

    [Fact]
    public void Nothing_takes_a_null_it_was_not_offered()
    {
        var manager = new CarrierManager();

        Assert.Throws<ArgumentNullException>(() => manager.FindCarrier(null!));
        Assert.Throws<ArgumentNullException>(() => manager.FindStorageLocation(null!));
        Assert.Throws<ArgumentNullException>(() => manager.AddStorageLocation(null!));
        Assert.Throws<ArgumentNullException>(() => manager.ReadSlotMap(null!, []));
        Assert.Throws<ArgumentNullException>(() => manager.BeginAccess(null!));
        Assert.Throws<ArgumentNullException>(() => manager.EndAccess(null!));
        Assert.Throws<ArgumentNullException>(() => manager.StoreCarrier(null!, Name));
        Assert.Throws<ArgumentNullException>(() => manager.StoreCarrier("BUFFER-1", null!));
        Assert.Throws<ArgumentNullException>(() => manager.FetchCarrier(null!, 1));
        Assert.Throws<ArgumentNullException>(() => manager.Perform((CarrierActionRequest)null!));
        Assert.Throws<ArgumentNullException>(() => manager.Perform((PortActionRequest)null!));
        Assert.Throws<ArgumentNullException>(() => manager.ChangeAccess(PortAccessMode.Auto, null!));
        Assert.Throws<ArgumentNullException>(() => manager.Restore(null!));
        Assert.Throws<ArgumentNullException>(() => new CarrierEquipment(null!));
        Assert.Throws<ArgumentNullException>(() => new CarrierHost(null!));
        Assert.Throws<ArgumentNullException>(() => new CarrierObjectProvider(null!));
    }
}
