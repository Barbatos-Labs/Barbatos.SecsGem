// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;
using static Barbatos.SecsGem.Carriers.UnitTests.Machine;

namespace Barbatos.SecsGem.Carriers.UnitTests;

/// <summary>A machine with a buffer of its own: carriers go in, wait, and are asked for.</summary>
public sealed class CarrierStorageTests
{
    private static CarrierManager WithBuffer()
    {
        var manager = WithPorts(1, 2);

        manager.AddStorageLocation("BUFFER-1");
        manager.AddStorageLocation("BUFFER-2");

        return manager;
    }

    [Fact]
    public void A_carrier_goes_from_the_port_into_the_buffer_and_back()
    {
        var manager = WithBuffer();
        var carrier = manager.Verify();

        Accepted(manager.StoreCarrier("BUFFER-1", Name));

        Assert.Null(carrier.PortId);
        Assert.Equal("BUFFER-1", carrier.LocationId);
        Assert.True(carrier.IsVerified);
        Assert.Equal(Name, manager.FindStorageLocation("BUFFER-1")!.CarrierId);
        Assert.False(manager.Port().IsOccupied);
        Assert.Equal(PortAssociationState.NotAssociated, manager.Port().AssociationState);
        Assert.Equal(PortTransferState.TransferBlocked, manager.Port().TransferState);

        // From one shelf to the next.
        Accepted(manager.StoreCarrier("BUFFER-2", Name));
        Assert.False(manager.FindStorageLocation("BUFFER-1")!.IsOccupied);
        Assert.Equal("BUFFER-2", carrier.LocationId);

        // And the port it left takes the next one meanwhile.
        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToLoad));
        manager.Land("CAR-002");

        Accepted(manager.FetchCarrier("BUFFER-2", 2));
        Assert.Equal((byte)2, carrier.PortId);
        Assert.Equal("LP2", carrier.LocationId);
        Assert.False(manager.FindStorageLocation("BUFFER-2")!.IsOccupied);
        Assert.Equal(Name, manager.Port(2).AssociatedCarrierId);
        Assert.True(manager.Port(2).IsOccupied);
        Assert.Equal(PortTransferState.TransferBlocked, manager.Port(2).TransferState);
    }

    [Fact]
    public void A_move_that_cannot_be_changes_nothing()
    {
        var manager = WithBuffer();

        manager.Verify();
        manager.Verify("CAR-002", 2);
        Accepted(manager.StoreCarrier("BUFFER-1", Name));

        var before = manager.Picture();

        NotNow(manager.StoreCarrier("BUFFER-1", "CAR-002"));
        Refused(manager.StoreCarrier("BUFFER-9", Name), ServiceErrorCodes.UnknownObjectInstance, CarrierAcknowledgement.InvalidData);
        Refused(manager.StoreCarrier("BUFFER-2", "CAR-404"), ServiceErrorCodes.UnknownObjectInstance, CarrierAcknowledgement.InvalidData);
        Refused(manager.FetchCarrier("BUFFER-9", 1), ServiceErrorCodes.UnknownObjectInstance, CarrierAcknowledgement.InvalidData);
        Refused(manager.FetchCarrier("BUFFER-1", 9), ServiceErrorCodes.LoadPortDoesNotExist, CarrierAcknowledgement.Rejected);
        Refused(manager.FetchCarrier("BUFFER-2", 1), ServiceErrorCodes.MissingCarrier, CarrierAcknowledgement.Rejected);

        // Not ready to load, and with another on it.
        Refused(manager.FetchCarrier("BUFFER-1", 1), ServiceErrorCodes.LoadPortInUse, CarrierAcknowledgement.Rejected);
        Refused(manager.FetchCarrier("BUFFER-1", 2), ServiceErrorCodes.LoadPortInUse, CarrierAcknowledgement.Rejected);
        Assert.Equal(before, manager.Picture());

        // A port that is bound waits for another carrier.
        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToLoad));
        Accepted(manager.Do(CarrierActions.Bind, "CAR-003", 1));
        Refused(manager.FetchCarrier("BUFFER-1", 1), ServiceErrorCodes.LoadPortInUse, CarrierAcknowledgement.Rejected);
        NotNow(manager.StoreCarrier("BUFFER-2", "CAR-003"));
    }

    [Fact]
    public void A_carrier_that_is_asked_for_waits_until_the_machine_fetches_it()
    {
        var manager = WithBuffer();

        manager.Verify();
        NotNow(manager.Do(CarrierActions.CarrierOut));
        Accepted(manager.StoreCarrier("BUFFER-1", Name));

        var result = manager.Do(CarrierActions.CarrierOut, portId: 2);

        Assert.Equal(CarrierAcknowledgement.WillBePerformed, result.Acknowledgement);

        var wanted = Assert.Single(manager.CarrierOutQueue);

        Assert.Equal(Name, wanted.CarrierId);
        Assert.Equal((byte)2, wanted.PortId);
        NotNow(manager.Do(CarrierActions.CarrierOut));
        Assert.Single(manager.CarrierOutQueue);

        Accepted(manager.FetchCarrier("BUFFER-1", 2));
        Assert.Empty(manager.CarrierOutQueue);
    }

    [Fact]
    public void What_a_host_asks_out_has_to_be_in_and_idle_and_the_port_in_service()
    {
        var manager = WithBuffer();

        Refused(manager.Do(CarrierActions.CarrierOut), ServiceErrorCodes.UnknownObjectInstance, CarrierAcknowledgement.InvalidData);
        Refused(manager.Do(CarrierActions.CarrierOut, string.Empty), ServiceErrorCodes.InsufficientParameters, CarrierAcknowledgement.InvalidData);
        Accepted(manager.Do(CarrierActions.CarrierNotification, "CAR-002"));
        NotNow(manager.Do(CarrierActions.CarrierOut, "CAR-002"));

        manager.Verify();
        Accepted(manager.StoreCarrier("BUFFER-1", Name));
        Refused(manager.Do(CarrierActions.CarrierOut, portId: 9), ServiceErrorCodes.LoadPortDoesNotExist, CarrierAcknowledgement.Rejected);
        Accepted(manager.SetServiceStatus(2, inService: false));
        NotNow(manager.Do(CarrierActions.CarrierOut, portId: 2));
        Accepted(manager.BeginAccess(Name));
        NotNow(manager.Do(CarrierActions.CarrierOut));
        Assert.Empty(manager.CarrierOutQueue);
        Accepted(manager.EndAccess(Name));
        Accepted(manager.Do(CarrierActions.CarrierOut));
        Assert.Null(Assert.Single(manager.CarrierOutQueue).PortId);
    }

    [Fact]
    public void What_was_asked_for_is_taken_back_one_at_a_time_or_all_at_once()
    {
        var manager = WithBuffer();

        manager.Verify();
        manager.Verify("CAR-002", 2);
        Accepted(manager.StoreCarrier("BUFFER-1", Name));
        Accepted(manager.StoreCarrier("BUFFER-2", "CAR-002"));
        NotNow(manager.Do(CarrierActions.CancelCarrierOut));

        List<(string Action, string CarrierId, byte? PortId)> said = [];
        manager.ActionAccepted += (_, args) => said.Add((args.Action, args.CarrierId, args.PortId));

        Accepted(manager.Do(CarrierActions.CarrierOut, portId: 1));
        Accepted(manager.Do(CarrierActions.CarrierOut, "CAR-002"));
        Accepted(manager.Do(CarrierActions.CancelCarrierOut));
        Assert.Equal("CAR-002", Assert.Single(manager.CarrierOutQueue).CarrierId);
        Accepted(manager.Do(CarrierActions.CarrierOut, portId: 1));
        Accepted(manager.CancelAllCarrierOut());
        Assert.Empty(manager.CarrierOutQueue);

        // Each of them is said by name, so a machine that is moving one knows which to stop.
        Assert.Equal(
        [
            (CarrierActions.CarrierOut, Name, (byte?)1),
            (CarrierActions.CarrierOut, "CAR-002", null),
            (CarrierActions.CancelCarrierOut, Name, (byte?)1),
            (CarrierActions.CarrierOut, Name, (byte?)1),
            (CarrierActions.CancelCarrierOut, "CAR-002", null),
            (CarrierActions.CancelCarrierOut, Name, (byte?)1),
        ],
        said);

        // None waiting is none to cancel, which is done.
        Accepted(manager.CancelAllCarrierOut());
        Refused(manager.Do(CarrierActions.CancelCarrierOut, "CAR-404"), ServiceErrorCodes.UnknownObjectInstance, CarrierAcknowledgement.InvalidData);
    }

    [Fact]
    public void A_carrier_about_to_be_unloaded_goes_back_in()
    {
        var manager = WithBuffer();

        manager.Verify();
        NotNow(manager.Do(CarrierActions.CarrierIn));
        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToUnload));

        Assert.Equal(CarrierAcknowledgement.WillBePerformed, manager.Do(CarrierActions.CarrierIn).Acknowledgement);

        // The machine does it when it does it.
        Assert.Equal((byte)1, manager.Carrier().PortId);
        Accepted(manager.StoreCarrier("BUFFER-1", Name));
        NotNow(manager.Do(CarrierActions.CarrierIn));
        Refused(manager.Do(CarrierActions.CarrierIn, "CAR-404"), ServiceErrorCodes.UnknownObjectInstance, CarrierAcknowledgement.InvalidData);
    }

    [Fact]
    public void A_machine_with_no_buffer_refuses_all_of_it()
    {
        var manager = WithPorts(1);

        manager.Verify();
        Accepted(manager.SetTransferState(1, PortTransferState.ReadyToUnload));

        NotNow(manager.Do(CarrierActions.CarrierIn));
        NotNow(manager.Do(CarrierActions.CarrierOut));
        NotNow(manager.Do(CarrierActions.CancelCarrierOut));
        NotNow(manager.CancelAllCarrierOut());
        Assert.Contains("buffer", manager.CancelAllCarrierOut().Errors[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_place_says_what_is_in_it()
    {
        var manager = WithBuffer();
        var place = manager.FindStorageLocation("BUFFER-1")!;

        Assert.Equal("BUFFER-1", place.ToString());
        manager.Verify();
        Accepted(manager.StoreCarrier("BUFFER-1", Name));
        Assert.Equal("BUFFER-1 (CAR-001)", place.ToString());
        Assert.Equal(["BUFFER-1", "BUFFER-2"], manager.StorageLocations.Select(one => one.LocationId));
    }
}
