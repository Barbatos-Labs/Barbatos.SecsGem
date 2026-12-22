// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text.Json;
using static Barbatos.SecsGem.Carriers.UnitTests.Machine;

namespace Barbatos.SecsGem.Carriers.UnitTests;

/// <summary>What is left of a machine's carriers when its process comes back.</summary>
/// <remarks>
/// What a host said comes back. What the machine sensed does not: a machine that has just started has
/// read no label and looked at no slot, and somebody may have taken the carrier away in the dark.
/// </remarks>
public sealed class CarrierStateTests
{
    private static CarrierManager Fresh()
    {
        var manager = new CarrierManager();

        foreach (var portId in (byte[])[1, 2, 3])
        {
            manager.AddPort(portId);
        }

        manager.AddStorageLocation("BUFFER-1");

        return manager;
    }

    /// <summary>The snapshot goes through text, as it would to a disk.</summary>
    private static CarrierManagerSnapshot Written(CarrierManager manager)
        => JsonSerializer.Deserialize<CarrierManagerSnapshot>(JsonSerializer.Serialize(manager.Capture()))!;

    [Fact]
    public void A_snapshot_says_everything_the_manager_does()
    {
        var manager = WithPorts(1, 2);

        manager.AddStorageLocation("BUFFER-1");
        manager.Verify();
        Accepted(manager.StoreCarrier("BUFFER-1", Name));
        Accepted(manager.Do(CarrierActions.CarrierOut, portId: 2));
        Accepted(manager.Do(CarrierActions.Bind, "CAR-002", 2, FourSlots()));

        var snapshot = Written(manager);
        var stored = snapshot.Carriers.Single(one => one.CarrierId == Name);
        var bound = snapshot.Carriers.Single(one => one.CarrierId == "CAR-002");
        var port = snapshot.Ports.Single(one => one.PortId == 2);

        Assert.Equal("BUFFER-1", stored.LocationId);
        Assert.Equal(CarrierIdStatus.IdVerificationOk, stored.IdStatus);
        Assert.Equal(CarrierSlotMapStatus.SlotMapVerificationOk, stored.SlotMapStatus);
        Assert.Equal(Slots(1, 1, 0, 1), stored.SlotMap);
        Assert.Equal("LOT-2", bound.ContentMap[3].LotId);
        Assert.Equal("W4", bound.ContentMap[3].SubstrateId);
        Assert.Equal(4, bound.Capacity);
        Assert.Equal(3, bound.SubstrateCount);
        Assert.Equal("PRODUCT", bound.Usage);
        Assert.Equal("CAR-002", port.AssociatedCarrierId);
        Assert.Equal(PortReservationState.Reserved, port.ReservationState);
        Assert.Equal(PortAssociationState.Associated, port.AssociationState);
        Assert.Equal(PortTransferState.ReadyToLoad, port.TransferState);
        Assert.False(port.IsOccupied);
        Assert.Equal((byte)2, Assert.Single(snapshot.CarrierOutQueue).PortId);
    }

    [Fact]
    public void What_the_host_said_of_a_carrier_that_is_coming_comes_back()
    {
        var before = WithPorts(1, 2, 3);

        before.AddStorageLocation("BUFFER-1");
        Assert.True(before.ChangeAccess(PortAccessMode.Auto, [2]).IsAccepted);
        Accepted(before.Do(CarrierActions.Bind, portId: 1, properties: FourSlots()));
        Accepted(before.Do(CarrierActions.CarrierNotification, "CAR-002"));
        Accepted(before.DoAtPort(PortActions.ReserveAtPort, 2));
        Accepted(before.SetServiceStatus(3, inService: false));

        var manager = Fresh();
        var raised = 0;
        manager.CarrierCreated += (_, _) => raised++;
        manager.PortStateChanged += (_, _) => raised++;

        var report = manager.Restore(Written(before));

        Assert.True(report.IsAccepted);
        Assert.Equal(0, raised);
        Assert.Equal(5, report.Count);
        Assert.Equal(Name, manager.Port().AssociatedCarrierId);
        Assert.Equal(PortReservationState.Reserved, manager.Port().ReservationState);
        Assert.Equal(PortReservationState.Reserved, manager.Port(2).ReservationState);
        Assert.Equal(PortAccessMode.Auto, manager.Port(2).AccessMode);
        Assert.False(manager.Port(3).IsInService);

        // In service, and nothing sensed yet.
        Assert.Equal(PortTransferState.TransferBlocked, manager.Port().TransferState);
        Assert.Contains("port 1", report.Adjusted.Keys);
        Assert.DoesNotContain("port 3", report.Adjusted.Keys);
        Assert.DoesNotContain("CAR-002", report.Adjusted.Keys);

        // The bind still does what it was for.
        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToLoad));
        manager.Land();
        Accepted(manager.ReadSlotMap(Name, Slots(1, 1, 0, 1)));
        Assert.True(manager.Carrier().IsVerified);
        Assert.Equal("LOT-2", manager.Carrier().ContentMap[3].LotId);
    }

    [Fact]
    public void What_the_machine_sensed_is_sensed_again()
    {
        var before = WithPorts(1, 2, 3);

        before.Verify();
        before.Land(carrierId: null, portId: 2);

        var manager = Fresh();
        var report = manager.Restore(Written(before));
        var carrier = manager.Carrier();

        Assert.Equal(CarrierIdStatus.IdNotRead, carrier.IdStatus);
        Assert.Equal(CarrierSlotMapStatus.SlotMapNotRead, carrier.SlotMapStatus);
        Assert.Equal(string.Empty, carrier.LocationId);
        Assert.Null(carrier.PortId);

        // The map was the machine's, so it is not there to verify the next one against.
        Assert.Empty(carrier.SlotMap);
        Assert.Equal(0, carrier.SubstrateCount);
        Assert.False(manager.Port().IsOccupied);
        Assert.Null(manager.Port().AssociatedCarrierId);
        Assert.False(manager.Port(2).IsOccupied);
        Assert.Contains(Name, report.Adjusted.Keys);
        Assert.Contains("port 1", report.Adjusted.Keys);
        Assert.Contains("port 2", report.Adjusted.Keys);
        Assert.DoesNotContain("", report.Restored);

        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToLoad));
        manager.Land();
        Assert.Equal(CarrierIdStatus.IdVerificationOk, carrier.IdStatus);
        Accepted(manager.ReadSlotMap(Name, Slots(1, 1, 0, 1)));
        Assert.Equal(CarrierSlotMapReason.VerificationNeeded, carrier.SlotMapReason);
    }

    [Theory]
    [InlineData(CarrierAccessStatus.NotAccessed, CarrierAccessStatus.NotAccessed)]
    [InlineData(CarrierAccessStatus.InAccess, CarrierAccessStatus.CarrierStopped)]
    [InlineData(CarrierAccessStatus.CarrierComplete, CarrierAccessStatus.CarrierComplete)]
    [InlineData(CarrierAccessStatus.CarrierStopped, CarrierAccessStatus.CarrierStopped)]
    public void A_carrier_being_worked_on_when_the_power_went_was_stopped(
        CarrierAccessStatus was,
        CarrierAccessStatus isNow)
    {
        var before = WithPorts(1);

        before.Verify();

        if (was is not CarrierAccessStatus.NotAccessed)
        {
            Accepted(before.BeginAccess(Name));
        }

        if (was is CarrierAccessStatus.CarrierComplete or CarrierAccessStatus.CarrierStopped)
        {
            Accepted(before.EndAccess(Name, stopped: was is CarrierAccessStatus.CarrierStopped));
        }

        var manager = Fresh();
        var report = manager.Restore(Written(before));

        Assert.Equal(isNow, manager.Carrier().AccessStatus);
        Assert.Equal(was != isNow, report.Adjusted[Name].Contains("power", StringComparison.Ordinal));
    }

    [Fact]
    public void What_was_asked_out_of_the_buffer_is_still_wanted()
    {
        var before = WithPorts(1, 2);

        before.AddStorageLocation("BUFFER-1");
        before.Verify();
        Accepted(before.StoreCarrier("BUFFER-1", Name));
        Accepted(before.Do(CarrierActions.CarrierOut, portId: 2));

        var manager = Fresh();
        Assert.True(manager.Restore(Written(before)).IsAccepted);

        Assert.Equal(Name, Assert.Single(manager.CarrierOutQueue).CarrierId);
        Assert.False(manager.FindStorageLocation("BUFFER-1")!.IsOccupied);

        // The machine looks at its shelves and puts it back where it is.
        Accepted(manager.StoreCarrier("BUFFER-1", Name));
        Accepted(manager.SetTransferState(2, PortTransferState.ReadyToLoad));
        Accepted(manager.FetchCarrier("BUFFER-1", 2));
        Assert.Empty(manager.CarrierOutQueue);
    }

    [Fact]
    public void A_snapshot_does_not_invent_ports_carriers_or_wishes()
    {
        var manager = Fresh();

        var report = manager.Restore(new CarrierManagerSnapshot
        {
            Ports =
            [
                new LoadPortSnapshot { PortId = 9, TransferState = PortTransferState.ReadyToLoad },
                new LoadPortSnapshot
                {
                    PortId = 1,
                    TransferState = PortTransferState.TransferBlocked,
                    AssociationState = PortAssociationState.Associated,
                    AssociatedCarrierId = "CAR-404",
                },
            ],
            Carriers = [new CarrierSnapshot { CarrierId = string.Empty }, new CarrierSnapshot { CarrierId = Name, Capacity = 4 }],
            CarrierOutQueue = [new CarrierOutSnapshot { CarrierId = "CAR-404" }],
        });

        Assert.True(report.IsAccepted);
        Assert.Equal([Name, "port 1"], report.Restored);
        Assert.Contains("port 9", report.Adjusted.Keys);
        Assert.Null(manager.FindPort(9));
        Assert.Null(manager.Port().AssociatedCarrierId);
        Assert.Equal(PortAssociationState.NotAssociated, manager.Port().AssociationState);
        Assert.Empty(manager.CarrierOutQueue);
    }

    [Fact]
    public void A_snapshot_is_read_into_an_empty_manager()
    {
        var manager = WithPorts(1);

        Accepted(manager.Do(CarrierActions.CarrierNotification));

        var before = manager.Picture();
        var report = manager.Restore(new CarrierManagerSnapshot { Carriers = [new CarrierSnapshot { CarrierId = "CAR-002" }] });

        Assert.False(report.IsAccepted);
        Assert.NotEmpty(report.Reason);
        Assert.Equal(0, report.Count);
        Assert.Equal(before, manager.Picture());
    }
}
