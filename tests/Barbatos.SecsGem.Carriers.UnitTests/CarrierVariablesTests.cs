// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using static Barbatos.SecsGem.Carriers.UnitTests.Machine;

namespace Barbatos.SecsGem.Carriers.UnitTests;

/// <summary>What a host reads when it asks a machine for the variables E87 names.</summary>
public sealed class CarrierVariablesTests
{
    private const string Second = "CAR-002";

    // Declared out of order, because a machine may do that and a host still reads port 1 first.
    private static CarrierManager WithBuffer()
    {
        var manager = WithPorts(3, 1, 2);

        manager.AddStorageLocation("BUFFER-2");
        manager.AddStorageLocation("BUFFER-1");

        return manager;
    }

    [Fact]
    public void The_matrix_has_each_place_and_what_is_in_it()
    {
        var manager = WithBuffer();
        var variables = new CarrierVariables(manager);

        Assert.Equal(Matrix(string.Empty, string.Empty, string.Empty, string.Empty, string.Empty), variables.CarrierLocationMatrix());

        manager.Verify();
        Accepted(manager.StoreCarrier("BUFFER-2", Name));
        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToLoad));
        manager.Verify(Second, 2);

        Assert.Equal(Matrix(string.Empty, Second, string.Empty, string.Empty, Name), variables.CarrierLocationMatrix());
    }

    [Fact]
    public void A_carrier_that_is_not_there_or_has_no_name_is_in_no_place()
    {
        var manager = WithBuffer();
        var variables = new CarrierVariables(manager);

        // One is announced, one is bound to a port, and one stands there with a label nobody could read.
        Accepted(manager.Do(CarrierActions.CarrierNotification));
        Accepted(manager.Do(CarrierActions.Bind, Second, 2));
        manager.Land(carrierId: null, portId: 3);
        Assert.Equal(Second, manager.FindPort(2)!.AssociatedCarrierId);
        Assert.True(manager.FindPort(3)!.IsOccupied);

        Assert.Equal(Matrix(string.Empty, string.Empty, string.Empty, string.Empty, string.Empty), variables.CarrierLocationMatrix());
    }

    [Fact]
    public void A_list_of_ports_is_in_the_order_of_their_numbers()
    {
        var manager = WithBuffer();
        var variables = new CarrierVariables(manager);

        // Each port differs in something, and each list has it at the port's own place.
        manager.Verify(portId: 1);
        Accepted(manager.Do(CarrierActions.Bind, Second, 2));
        Assert.Equal(PortReservationState.Reserved, manager.FindPort(2)!.ReservationState);
        Assert.True(manager.ChangeAccess(PortAccessMode.Auto, [3]).IsAccepted);
        Accepted(manager.SetServiceStatus(3, inService: false));

        Assert.Equal(Numbers(1, 2, 3), variables.PortList());
        Assert.Equal(Numbers(0, 0, 1), variables.PortAccessModeList());
        Assert.Equal(Numbers(1, 1, 0), variables.PortAssociationStateList());
        Assert.Equal(Numbers(0, 1, 0), variables.LoadPortReservationStateList());
        Assert.Equal(Numbers(1, 2, 0), variables.PortTransferStateList());
        Assert.Equal(SecsItem.L(Numbers(1, 1), Numbers(1, 2), Numbers(0, 0)), variables.PortStateInfoList());
    }

    [Fact]
    public void The_order_inside_a_port_state_is_the_machines_to_say()
    {
        var manager = WithBuffer();

        Accepted(manager.Do(CarrierActions.Bind, Second, 2));
        var port = manager.FindPort(2)!;

        Assert.Equal(Numbers(1, 2), new CarrierVariables(manager).PortStateInfo(port));

        var other = new CarrierVariables(manager) { TransferStateFirst = true };
        Assert.Equal(Numbers(2, 1), other.PortStateInfo(port));
        Assert.Equal(SecsItem.L(Numbers(2, 0), Numbers(2, 1), Numbers(2, 0)), other.PortStateInfoList());
    }

    [Fact]
    public void What_is_wanted_out_is_a_list_of_pairs_the_first_one_first()
    {
        var manager = WithBuffer();
        var variables = new CarrierVariables(manager);

        manager.Verify(Second, 1);
        Accepted(manager.StoreCarrier("BUFFER-1", Second));
        manager.Verify(Name, 2);
        Accepted(manager.StoreCarrier("BUFFER-2", Name));
        Assert.Equal(SecsItem.L(), variables.CarrierOutQueue());

        manager.Do(CarrierActions.CarrierOut, Second, 3);
        manager.Do(CarrierActions.CarrierOut);

        Assert.Equal(
            SecsItem.L(SecsItem.L(SecsItem.A(Second), SecsItem.U1(3)), SecsItem.L(SecsItem.A(Name), SecsItem.U1())),
            variables.CarrierOutQueue());
    }

    [Fact]
    public void A_machine_with_nothing_has_empty_lists()
    {
        var variables = new CarrierVariables(new CarrierManager());

        Assert.All(
            [
                variables.CarrierLocationMatrix(), variables.PortList(), variables.PortAccessModeList(),
                variables.PortAssociationStateList(), variables.LoadPortReservationStateList(),
                variables.PortTransferStateList(), variables.PortStateInfoList(), variables.CarrierOutQueue(),
            ],
            static empty => Assert.Equal(SecsItem.L(), empty));
        Assert.Throws<ArgumentNullException>(static () => new CarrierVariables(null!));
        Assert.Throws<ArgumentNullException>(() => variables.PortStateInfo(null!));
    }

    [Fact]
    public void A_handler_can_read_them()
    {
        var manager = WithBuffer();
        var variables = new CarrierVariables(manager);
        List<SecsItem> told = [];

        manager.PortStateChanged += (_, args) => told.Add(variables.PortStateInfo(args.Port));
        Accepted(manager.SetServiceStatus(2, inService: false));

        Assert.Equal(Numbers(0, 0), Assert.Single(told));
    }

    private static SecsItem Matrix(params string[] carriers)
        => SecsItem.L([.. new[] { "LP1", "LP2", "LP3", "BUFFER-1", "BUFFER-2" }.Zip(
            carriers,
            static (place, carrier) => SecsItem.L(SecsItem.A(place), SecsItem.A(carrier)))]);

    private static SecsItem Numbers(params byte[] values) => SecsItem.L([.. values.Select(static one => SecsItem.U1(one))]);
}
