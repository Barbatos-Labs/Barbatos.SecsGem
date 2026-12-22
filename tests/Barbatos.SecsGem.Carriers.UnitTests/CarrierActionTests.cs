// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;
using static Barbatos.SecsGem.Carriers.UnitTests.Machine;

namespace Barbatos.SecsGem.Carriers.UnitTests;

/// <summary>What a host asks for, against the state machines themselves.</summary>
public sealed class CarrierActionTests
{
    // --------------------------------------------------------------- bind and notify

    [Fact]
    public void A_bind_holds_the_port_for_one_carrier()
    {
        var manager = WithPorts(1, 2);

        Accepted(manager.Do(CarrierActions.Bind, portId: 1, properties: FourSlots()));

        Assert.Equal(PortReservationState.Reserved, manager.Port().ReservationState);
        Assert.Equal(PortAssociationState.Associated, manager.Port().AssociationState);
        Assert.Equal(Name, manager.Port().AssociatedCarrierId);
        Assert.False(manager.Port().IsOccupied);
        Assert.Equal(4, manager.Carrier().Capacity);
        Assert.Equal(3, manager.Carrier().SubstrateCount);
        Assert.Null(manager.Carrier().PortId);

        var before = manager.Picture();

        Refused(manager.Do(CarrierActions.Bind, "CAR-002", 1), ServiceErrorCodes.LoadPortInUse, CarrierAcknowledgement.Rejected);
        Refused(manager.Do(CarrierActions.Bind, portId: 2), ServiceErrorCodes.ObjectIdentifierInUse, CarrierAcknowledgement.Rejected);
        Refused(manager.Do(CarrierActions.Bind, "CAR-002", 9), ServiceErrorCodes.LoadPortDoesNotExist, CarrierAcknowledgement.Rejected);
        Refused(manager.Do(CarrierActions.Bind, "CAR-002"), ServiceErrorCodes.InsufficientParameters, CarrierAcknowledgement.InvalidData);
        Refused(manager.Do(CarrierActions.Bind, string.Empty, 2), ServiceErrorCodes.InsufficientParameters, CarrierAcknowledgement.InvalidData);
        NotNow(manager.Do(CarrierActions.CancelCarrierNotification));
        Assert.Equal(before, manager.Picture());
    }

    [Fact]
    public void A_bind_needs_a_port_a_carrier_can_be_put_on()
    {
        var manager = WithPorts(1, 2, 3);

        Accepted(manager.DoAtPort(PortActions.ReserveAtPort));
        manager.Land("CAR-002", 2);
        Accepted(manager.SetServiceStatus(3, inService: false));

        Refused(manager.Do(CarrierActions.Bind, portId: 1), ServiceErrorCodes.LoadPortInUse, CarrierAcknowledgement.Rejected);
        Refused(manager.Do(CarrierActions.Bind, portId: 2), ServiceErrorCodes.LoadPortInUse, CarrierAcknowledgement.Rejected);
        NotNow(manager.Do(CarrierActions.Bind, portId: 3));
        Assert.Null(manager.FindCarrier(Name));
    }

    [Theory]
    [InlineData(Name, null)]
    [InlineData("", 1)]
    [InlineData(Name, 2)]
    public void A_bind_is_cancelled_by_the_carrier_or_by_the_port(string carrierId, int? portId)
    {
        var manager = WithPorts(1, 2);

        Accepted(manager.Do(CarrierActions.Bind, portId: 1));

        // The third says both, and says the wrong port: the carrier decides.
        Accepted(manager.Do(CarrierActions.CancelBind, carrierId, (byte?)portId));

        Assert.Empty(manager.Carriers);
        Assert.Equal(PortReservationState.NotReserved, manager.Port().ReservationState);
        Assert.Equal(PortAssociationState.NotAssociated, manager.Port().AssociationState);
        Assert.Null(manager.Port().AssociatedCarrierId);
    }

    [Fact]
    public void There_is_nothing_to_unbind_once_the_carrier_is_there()
    {
        var manager = WithPorts(1, 2);

        Accepted(manager.Do(CarrierActions.Bind, portId: 1));
        manager.Land();

        var before = manager.Picture();

        NotNow(manager.Do(CarrierActions.CancelBind));
        NotNow(manager.Do(CarrierActions.CancelBind, string.Empty, 1));
        NotNow(manager.Do(CarrierActions.CancelBind, string.Empty, 2));
        Refused(manager.Do(CarrierActions.CancelBind, string.Empty, 9), ServiceErrorCodes.LoadPortDoesNotExist, CarrierAcknowledgement.Rejected);
        Refused(manager.Do(CarrierActions.CancelBind, "CAR-404"), ServiceErrorCodes.UnknownObjectInstance, CarrierAcknowledgement.InvalidData);
        Refused(manager.Do(CarrierActions.CancelBind, string.Empty), ServiceErrorCodes.InsufficientParameters, CarrierAcknowledgement.InvalidData);
        Assert.Equal(before, manager.Picture());
    }

    [Fact]
    public void A_carrier_is_announced_once_and_taken_back_until_it_arrives()
    {
        var manager = WithPorts(1);

        Refused(manager.Do(CarrierActions.CarrierNotification, string.Empty), ServiceErrorCodes.InsufficientParameters, CarrierAcknowledgement.InvalidData);
        Accepted(manager.Do(CarrierActions.CarrierNotification));
        Refused(manager.Do(CarrierActions.CarrierNotification), ServiceErrorCodes.ObjectIdentifierInUse, CarrierAcknowledgement.Rejected);
        Accepted(manager.Do(CarrierActions.CancelCarrierNotification));
        Assert.Empty(manager.Carriers);
        Refused(manager.Do(CarrierActions.CancelCarrierNotification), ServiceErrorCodes.UnknownObjectInstance, CarrierAcknowledgement.InvalidData);
        Refused(manager.Do(CarrierActions.CancelCarrierNotification, string.Empty), ServiceErrorCodes.InsufficientParameters, CarrierAcknowledgement.InvalidData);

        Accepted(manager.Do(CarrierActions.CarrierNotification));
        manager.Land();
        NotNow(manager.Do(CarrierActions.CancelCarrierNotification));
    }

    // ------------------------------------------------------------- proceed and cancel

    [Fact]
    public void A_host_may_say_what_is_in_a_carrier_as_it_lets_it_through()
    {
        var manager = WithPorts(1);

        manager.Land();
        Accepted(manager.Do(CarrierActions.ProceedWithCarrier, properties: FourSlots()));
        Accepted(manager.ReadSlotMap(Name, Slots(1, 1, 0, 1)));

        // Said in time, so the machine can judge it alone.
        Assert.True(manager.Carrier().IsVerified);
        Assert.Equal("W4", manager.Carrier().ContentMap[3].SubstrateId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_carrier_the_host_turns_down_is_still_to_be_unloaded(bool isTheMap)
    {
        var manager = WithPorts(1);

        manager.Land();

        if (isTheMap)
        {
            Accepted(manager.Do(CarrierActions.ProceedWithCarrier));
            Accepted(manager.ReadSlotMap(Name, Slots(1, 1)));
        }

        var result = manager.Do(CarrierActions.CancelCarrier);

        Assert.Equal(CarrierAcknowledgement.WillBePerformed, result.Acknowledgement);
        Assert.True(result.IsAccepted);

        var carrier = manager.Carrier();

        Assert.Equal(isTheMap ? CarrierIdStatus.IdVerificationOk : CarrierIdStatus.IdVerificationFailed, carrier.IdStatus);
        Assert.Equal(isTheMap ? CarrierSlotMapStatus.SlotMapVerificationFailed : CarrierSlotMapStatus.SlotMapNotRead, carrier.SlotMapStatus);
        Assert.True(manager.Port().IsOccupied);
        NotNow(manager.BeginAccess(Name));
        NotNow(manager.Do(CarrierActions.ProceedWithCarrier));
        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToUnload));
        Accepted(manager.RemoveCarrier(1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_host_names_the_carrier_nobody_could_read(bool proceeds)
    {
        var manager = WithPorts(1, 2);
        var action = proceeds ? CarrierActions.ProceedWithCarrier : CarrierActions.CancelCarrier;
        var created = 0;

        manager.CarrierCreated += (_, _) => created++;
        manager.Land(carrierId: null);
        Assert.Empty(manager.Carriers);
        Assert.Equal(PortAssociationState.NotAssociated, manager.Port().AssociationState);

        // A name on its own does not say which carrier, and a port has to have one that waits for it.
        Refused(manager.Do(action), ServiceErrorCodes.UnknownObjectInstance, CarrierAcknowledgement.InvalidData);
        Refused(manager.Do(action, portId: 9), ServiceErrorCodes.LoadPortDoesNotExist, CarrierAcknowledgement.Rejected);
        Refused(manager.Do(action, string.Empty, 1), ServiceErrorCodes.InsufficientParameters, CarrierAcknowledgement.InvalidData);
        NotNow(manager.Do(action, portId: 2));
        Assert.Empty(manager.Carriers);

        Accepted(manager.Do(action, portId: 1, properties: proceeds ? FourSlots() : null));

        Assert.Equal(1, created);
        Assert.Equal(proceeds ? CarrierIdStatus.IdVerificationOk : CarrierIdStatus.IdVerificationFailed, manager.Carrier().IdStatus);
        Assert.Equal((byte)1, manager.Carrier().PortId);
        Assert.Equal(Name, manager.Port().AssociatedCarrierId);
        Assert.Equal(proceeds ? 4 : Carrier.DefaultCapacity, manager.Carrier().Capacity);

        // The name is taken now, and so is the port.
        Refused(manager.Do(action, "CAR-002", 1), ServiceErrorCodes.LoadPortInUse, CarrierAcknowledgement.Rejected);
    }

    [Fact]
    public void A_name_that_is_expected_elsewhere_is_not_given_to_a_carrier_nobody_could_read()
    {
        var manager = WithPorts(1);

        Accepted(manager.Do(CarrierActions.CarrierNotification));
        manager.Land(carrierId: null);

        Refused(
            manager.Do(CarrierActions.ProceedWithCarrier, portId: 1),
            ServiceErrorCodes.ObjectIdentifierInUse,
            CarrierAcknowledgement.Rejected);
        Assert.Null(manager.Port().AssociatedCarrierId);

        // Which the host undoes by taking the announcement back.
        Accepted(manager.Do(CarrierActions.CancelCarrierNotification));
        Accepted(manager.Do(CarrierActions.ProceedWithCarrier, portId: 1));
    }

    [Fact]
    public void A_nameless_carrier_that_is_being_unloaded_is_not_named_any_more()
    {
        var manager = WithPorts(1);

        manager.Land(carrierId: null);
        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToUnload));

        NotNow(manager.Do(CarrierActions.ProceedWithCarrier, portId: 1));
        Assert.Empty(manager.Carriers);
    }

    [Fact]
    public void A_carrier_is_cancelled_at_its_port_until_the_machine_is_in_it()
    {
        var manager = WithPorts(1, 2);

        Refused(manager.Do(CarrierActions.CancelCarrierAtPort), ServiceErrorCodes.InsufficientParameters, CarrierAcknowledgement.InvalidData);
        Refused(manager.Do(CarrierActions.CancelCarrierAtPort, portId: 9), ServiceErrorCodes.LoadPortDoesNotExist, CarrierAcknowledgement.Rejected);
        Refused(manager.Do(CarrierActions.CancelCarrierAtPort, portId: 1), ServiceErrorCodes.MissingCarrier, CarrierAcknowledgement.Rejected);

        manager.Verify();

        var named = string.Empty;
        manager.ActionAccepted += (_, args) => named = args.CarrierId;

        Assert.Equal(
            CarrierAcknowledgement.WillBePerformed,
            manager.Do(CarrierActions.CancelCarrierAtPort, string.Empty, 1).Acknowledgement);
        Assert.Equal(Name, named);

        Accepted(manager.BeginAccess(Name));
        NotNow(manager.Do(CarrierActions.CancelCarrierAtPort, portId: 1));
        Accepted(manager.EndAccess(Name));
        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToUnload));
        NotNow(manager.Do(CarrierActions.CancelCarrierAtPort, portId: 1));
        Accepted(manager.SetServiceStatus(2, inService: false));
        NotNow(manager.Do(CarrierActions.CancelCarrierAtPort, portId: 2));

        // Bound and not there yet is not something to unload.
        var bound = WithPorts(1);
        Accepted(bound.Do(CarrierActions.Bind, portId: 1));
        Refused(bound.Do(CarrierActions.CancelCarrierAtPort, portId: 1), ServiceErrorCodes.MissingCarrier, CarrierAcknowledgement.Rejected);
    }

    // ------------------------------------------------------------ re-create and release

    [Fact]
    public void A_finished_carrier_is_made_new_with_what_the_host_says_is_in_it()
    {
        var manager = WithPorts(1);
        var old = manager.Verify();

        Accepted(manager.BeginAccess(Name));
        Accepted(manager.EndAccess(Name));
        NotNow(manager.Do(CarrierActions.CarrierReCreate, properties: FourSlots()));
        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToUnload));

        List<string> said = [];
        manager.CarrierCreated += (_, _) => said.Add("+");
        manager.CarrierRemoved += (_, _) => said.Add("-");

        Accepted(manager.Do(CarrierActions.CarrierReCreate, properties: FourSlots("TEST")));

        var carrier = manager.Carrier();

        Assert.Equal(["-", "+"], said);
        Assert.NotSame(old, carrier);
        Assert.Equal(CarrierAccessStatus.NotAccessed, carrier.AccessStatus);
        Assert.Equal(CarrierIdStatus.IdNotRead, carrier.IdStatus);
        Assert.Equal("TEST", carrier.Usage);
        Assert.Equal(PortTransferState.TransferBlocked, manager.Port().TransferState);

        // It is read again, there, and the machine can judge both alone.
        Accepted(manager.ReadCarrierId(1, Name));
        Accepted(manager.ReadSlotMap(Name, Slots(1, 1, 0, 1)));
        Assert.True(carrier.IsVerified);
    }

    [Fact]
    public void A_carrier_made_new_with_nothing_said_about_it_is_nobody_yet()
    {
        var manager = WithPorts(1);

        manager.Verify();
        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToUnload));
        Accepted(manager.Do(CarrierActions.CarrierReCreate));

        Assert.Empty(manager.Carriers);
        Assert.True(manager.Port().IsOccupied);
        Assert.Null(manager.Port().AssociatedCarrierId);
        Accepted(manager.ReadCarrierId(1, Name));
        Assert.Equal(CarrierIdStatus.WaitingForHost, manager.Carrier().IdStatus);
    }

    [Fact]
    public void A_carrier_that_cannot_be_made_new_stays_as_it_is()
    {
        var manager = WithPorts(1);

        manager.Verify();
        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToUnload));

        var before = manager.Picture();

        Refused(
            manager.Do(CarrierActions.CarrierReCreate, properties: new CarrierProperties { Capacity = 0 }),
            ServiceErrorCodes.InvalidAttributeValue,
            CarrierAcknowledgement.InvalidData);
        Refused(manager.Do(CarrierActions.CarrierReCreate, "CAR-404"), ServiceErrorCodes.UnknownObjectInstance, CarrierAcknowledgement.InvalidData);
        Assert.Equal(before, manager.Picture());
    }

    [Fact]
    public void A_carrier_is_released_by_its_name_or_by_its_port()
    {
        var manager = WithPorts(1, 2, 3);

        manager.Land();
        manager.Land(carrierId: null, portId: 2);
        Accepted(manager.Do(CarrierActions.CarrierNotification, "CAR-003"));

        List<(string CarrierId, byte? PortId)> said = [];
        manager.ActionAccepted += (_, args) => said.Add((args.CarrierId, args.PortId));

        Accepted(manager.Do(CarrierActions.CarrierRelease));
        Accepted(manager.Do(CarrierActions.CarrierRelease, portId: 1));
        Accepted(manager.Do(CarrierActions.CarrierRelease, string.Empty, 1));
        Accepted(manager.Do(CarrierActions.CarrierRelease, string.Empty, 2));

        // Unclamping is the machine's to do: what it is told is which carrier, where.
        Assert.Equal([(Name, (byte?)1), (Name, (byte?)1), (Name, (byte?)1), (string.Empty, (byte?)2)], said);

        NotNow(manager.Do(CarrierActions.CarrierRelease, portId: 2));
        NotNow(manager.Do(CarrierActions.CarrierRelease, "CAR-003"));
        Refused(manager.Do(CarrierActions.CarrierRelease, "CAR-404"), ServiceErrorCodes.UnknownObjectInstance, CarrierAcknowledgement.InvalidData);
        Refused(manager.Do(CarrierActions.CarrierRelease, string.Empty, 3), ServiceErrorCodes.MissingCarrier, CarrierAcknowledgement.Rejected);
        Refused(manager.Do(CarrierActions.CarrierRelease, portId: 9), ServiceErrorCodes.LoadPortDoesNotExist, CarrierAcknowledgement.Rejected);
        Refused(manager.Do(CarrierActions.CarrierRelease, string.Empty), ServiceErrorCodes.InsufficientParameters, CarrierAcknowledgement.InvalidData);
    }

    [Fact]
    public void An_action_nobody_knows_is_an_invalid_command_and_is_not_raised()
    {
        var manager = WithPorts(1);
        var raised = 0;
        manager.ActionAccepted += (_, _) => raised++;

        Refused(manager.Do("Teleport"), ServiceErrorCodes.InvalidCommand, CarrierAcknowledgement.InvalidCommand);
        Refused(manager.Do("bind", portId: 1), ServiceErrorCodes.InvalidCommand, CarrierAcknowledgement.InvalidCommand);
        Refused(manager.DoAtPort("Teleport"), ServiceErrorCodes.InvalidCommand, CarrierAcknowledgement.InvalidCommand);
        Refused(manager.Do(CarrierActions.CancelBind), ServiceErrorCodes.UnknownObjectInstance, CarrierAcknowledgement.InvalidData);

        Assert.Equal(0, raised);
    }

    // --------------------------------------------------------- what the host says of one

    [Fact]
    public void What_a_host_says_has_to_agree_with_itself()
    {
        CarrierProperties[] wrong =
        [
            new() { Capacity = 0 },
            new() { Capacity = 4, SubstrateCount = 5 },
            new() { SubstrateCount = 26 },
            new() { Capacity = 4, SlotMap = Slots(1, 1, 1) },
            new() { SlotMap = Slots(1, 1, 1, 1) },
            new() { Capacity = 4, ContentMap = [new("LOT-1", "W1")] },
            new() { Capacity = 1, SlotMap = [(CarrierSlotState)6] },
        ];

        foreach (var properties in wrong)
        {
            var manager = WithPorts(1);

            Refused(
                manager.Do(CarrierActions.Bind, portId: 1, properties: properties),
                ServiceErrorCodes.InvalidAttributeValue,
                CarrierAcknowledgement.InvalidData);
            Refused(
                manager.Do(CarrierActions.CarrierNotification, properties: properties),
                ServiceErrorCodes.InvalidAttributeValue,
                CarrierAcknowledgement.InvalidData);

            Assert.Empty(manager.Carriers);
            Assert.Equal(PortReservationState.NotReserved, manager.Port().ReservationState);

            manager.Land();
            Refused(
                manager.Do(CarrierActions.ProceedWithCarrier, properties: properties),
                ServiceErrorCodes.InvalidAttributeValue,
                CarrierAcknowledgement.InvalidData);
            Assert.Equal(CarrierIdStatus.WaitingForHost, manager.Carrier().IdStatus);
            Assert.Equal(Carrier.DefaultCapacity, manager.Carrier().Capacity);
        }
    }

    [Fact]
    public void What_a_host_says_has_to_agree_with_what_it_said_before()
    {
        var manager = WithPorts(1);

        // Everything that is wrong is said, and not only the first of it.
        var both = manager.Do(
            CarrierActions.CarrierNotification,
            properties: new CarrierProperties { Capacity = 2, SubstrateCount = 3, SlotMap = Slots(1) });

        Assert.Equal(2, both.Errors.Count);

        Accepted(manager.Do(CarrierActions.CarrierNotification, properties: FourSlots()));
        manager.Land();
        Accepted(manager.ReadSlotMap(Name, Slots(1, 1, 1, 1)));

        Assert.False(manager.Do(CarrierActions.ProceedWithCarrier, properties: new() { Capacity = 25 }).IsAccepted);
        Assert.Equal(4, manager.Carrier().Capacity);
        Accepted(manager.Do(CarrierActions.ProceedWithCarrier, properties: new() { SubstrateCount = 4 }));
        Assert.Equal(4, manager.Carrier().SubstrateCount);
        Assert.Equal("PRODUCT", manager.Carrier().Usage);
    }

    [Fact]
    public void An_attribute_there_is_none_of_refuses_the_action_by_name()
    {
        var manager = WithPorts(1);

        using var value = SecsItem.A("x");

        var refusal = manager.Perform(new CarrierActionRequest
        {
            Action = CarrierActions.Bind,
            CarrierId = Name,
            PortId = 1,
            OtherAttributes = [new ObjectAttribute { Name = "Colour", Value = value }],
        });

        Refused(refusal, ServiceErrorCodes.UnknownAttributeName, CarrierAcknowledgement.InvalidData);
        Assert.Contains("Colour", refusal.Errors[0].Text, StringComparison.Ordinal);
        Assert.Empty(manager.Carriers);
    }

    // -------------------------------------------------------------------- at the port

    [Fact]
    public void A_port_is_reserved_without_saying_for_whom()
    {
        var manager = WithPorts(1);

        NotNow(manager.DoAtPort(PortActions.CancelReservationAtPort));
        Accepted(manager.DoAtPort(PortActions.ReserveAtPort));
        Assert.Equal(PortReservationState.Reserved, manager.Port().ReservationState);
        Assert.Equal(PortAssociationState.NotAssociated, manager.Port().AssociationState);
        Refused(manager.DoAtPort(PortActions.ReserveAtPort), ServiceErrorCodes.LoadPortInUse, CarrierAcknowledgement.Rejected);

        // Whoever comes, comes.
        manager.Land();
        Assert.Equal(PortReservationState.NotReserved, manager.Port().ReservationState);
        Refused(manager.DoAtPort(PortActions.ReserveAtPort), ServiceErrorCodes.LoadPortInUse, CarrierAcknowledgement.Rejected);
        NotNow(manager.DoAtPort(PortActions.CancelReservationAtPort));
    }

    [Fact]
    public void A_reservation_that_is_a_bind_is_not_cancelled_as_one()
    {
        var manager = WithPorts(1);

        Accepted(manager.Do(CarrierActions.Bind, portId: 1));
        NotNow(manager.DoAtPort(PortActions.CancelReservationAtPort));
        Assert.Equal(Name, manager.Port().AssociatedCarrierId);
    }

    [Fact]
    public void A_host_puts_a_port_out_of_service_and_back()
    {
        var manager = WithPorts(1);

        Accepted(manager.DoAtPort(PortActions.ChangeServiceStatus, inService: false));
        Assert.False(manager.Port().IsInService);
        NotNow(manager.DoAtPort(PortActions.ReserveAtPort));
        Accepted(manager.DoAtPort(PortActions.ChangeServiceStatus, inService: true));
        Assert.True(manager.Port().IsInService);

        Refused(manager.DoAtPort(PortActions.ChangeServiceStatus), ServiceErrorCodes.InsufficientParameters, CarrierAcknowledgement.InvalidData);
        Refused(manager.DoAtPort(PortActions.ReserveAtPort, portId: null), ServiceErrorCodes.InsufficientParameters, CarrierAcknowledgement.InvalidData);

        foreach (var action in (string[])[PortActions.ReserveAtPort, PortActions.CancelReservationAtPort, PortActions.ChangeServiceStatus])
        {
            Refused(manager.DoAtPort(action, 9, inService: true), ServiceErrorCodes.LoadPortDoesNotExist, CarrierAcknowledgement.Rejected);
        }
    }

    [Fact]
    public void A_parameter_there_is_none_of_refuses_the_port_action()
    {
        var manager = WithPorts(1);

        using var value = SecsItem.A("x");

        Refused(
            manager.Perform(new PortActionRequest
            {
                Action = PortActions.ReserveAtPort,
                PortId = 1,
                OtherParameters = [new ObjectAttribute { Name = "For", Value = value }],
            }),
            ServiceErrorCodes.ParametersImproperlySpecified,
            CarrierAcknowledgement.InvalidData);
        Assert.Equal(PortReservationState.NotReserved, manager.Port().ReservationState);
    }

    // ------------------------------------------------------------------- access mode

    [Fact]
    public void The_access_mode_changes_where_it_can_and_the_rest_say_why()
    {
        var manager = WithPorts(1, 2, 3, 4);

        Accepted(manager.DoAtPort(PortActions.ReserveAtPort, 2));
        manager.Land(portId: 3);
        Accepted(manager.SetServiceStatus(4, inService: false));

        var some = manager.ChangeAccess(PortAccessMode.Auto, [1, 2, 3, 4, 9]);

        Assert.Equal(CarrierAcknowledgement.PerformedWithErrors, some.Acknowledgement);
        Assert.False(some.IsAccepted);
        Assert.Equal([(byte?)2, 3, 9], some.Errors.Select(one => one.PortId));
        Assert.Equal(
            [ServiceErrorCodes.CommandNotValidForState, ServiceErrorCodes.CommandNotValidForState, ServiceErrorCodes.LoadPortDoesNotExist],
            some.Errors.Select(one => one.Error.Code!.Value));
        Assert.Equal(
            [PortAccessMode.Auto, PortAccessMode.Manual, PortAccessMode.Manual, PortAccessMode.Auto],
            manager.Ports.Select(port => port.AccessMode));

        Assert.Equal(CarrierAcknowledgement.CannotPerformNow, manager.ChangeAccess(PortAccessMode.Auto, [2, 9]).Acknowledgement);
        Assert.Equal(CarrierAcknowledgement.Rejected, manager.ChangeAccess(PortAccessMode.Auto, [9]).Acknowledgement);
    }

    [Fact]
    public void An_empty_list_of_ports_is_every_port()
    {
        var manager = WithPorts(1, 2);

        Assert.True(manager.ChangeAccess(PortAccessMode.Auto, []).IsAccepted);
        Assert.All(manager.Ports, port => Assert.Equal(PortAccessMode.Auto, port.AccessMode));

        var wrong = manager.ChangeAccess((PortAccessMode)2, []);

        Assert.Equal(CarrierAcknowledgement.InvalidData, wrong.Acknowledgement);
        Assert.Equal([(byte?)1, 2], wrong.Errors.Select(one => one.PortId));
        Assert.All(manager.Ports, port => Assert.Equal(PortAccessMode.Auto, port.AccessMode));
    }

    [Theory]
    [InlineData(ServiceErrorCodes.CommandNotValidForState, CarrierAcknowledgement.CannotPerformNow, "ServiceError")]
    public void A_result_says_both_what_it_came_to_and_why(uint code, CarrierAcknowledgement acknowledgement, string text)
    {
        var refused = new CarrierActionResult { Acknowledgement = acknowledgement, Errors = [new ServiceError(code, text)] };

        Assert.Contains(text, refused.ToString(), StringComparison.Ordinal);
        Assert.Contains(nameof(CarrierAcknowledgement.CannotPerformNow), refused.ToString(), StringComparison.Ordinal);
        Assert.Equal("Performed", new CarrierActionResult { Acknowledgement = CarrierAcknowledgement.Performed }.ToString());

        // Only the first and the fifth of the codes are a yes.
        Assert.Equal(
            [CarrierAcknowledgement.Performed, CarrierAcknowledgement.WillBePerformed],
            Enum.GetValues<CarrierAcknowledgement>().Where(one => new CarrierActionResult { Acknowledgement = one }.IsAccepted));
        Assert.Equal(
            [CarrierAcknowledgement.Performed, CarrierAcknowledgement.WillBePerformed],
            Enum.GetValues<CarrierAcknowledgement>().Where(one => new ChangeAccessResult { Acknowledgement = one }.IsAccepted));
    }
}
