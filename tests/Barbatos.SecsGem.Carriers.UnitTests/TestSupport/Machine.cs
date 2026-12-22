// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.Carriers.UnitTests;

/// <summary>A carrier manager's day, in one word each.</summary>
internal static class Machine
{
    internal const string Name = "CAR-001";

    /// <summary>A manager with ports that are in service and ready to load.</summary>
    internal static CarrierManager WithPorts(params byte[] portIds)
    {
        var manager = new CarrierManager();

        foreach (var portId in portIds)
        {
            manager.AddPort(portId);
            Assert.True(manager.SetServiceStatus(portId, inService: true).IsAccepted);
            Assert.True(manager.SetTransferState(portId, PortTransferState.ReadyToLoad).IsAccepted);
        }

        return manager;
    }

    /// <summary>A slot map written as noughts and ones, a two being "not empty".</summary>
    internal static CarrierSlotState[] Slots(params int[] slots) => [.. slots.Select(static slot => slot switch
    {
        0 => CarrierSlotState.Empty,
        1 => CarrierSlotState.CorrectlyOccupied,
        _ => CarrierSlotState.NotEmpty,
    })];

    /// <summary>Four slots, the third of them empty, as a host would describe them.</summary>
    internal static CarrierProperties FourSlots(string usage = "PRODUCT") => new()
    {
        Capacity = 4,
        SlotMap = Slots(2, 2, 0, 2),
        ContentMap = [new("LOT-1", "W1"), new("LOT-1", "W2"), new(string.Empty, string.Empty), new("LOT-2", "W4")],
        Usage = usage,
    };

    internal static CarrierActionResult Do(
        this CarrierManager manager,
        string action,
        string carrierId = Name,
        byte? portId = null,
        CarrierProperties? properties = null)
        => manager.Perform(new CarrierActionRequest
        {
            Action = action,
            CarrierId = carrierId,
            PortId = portId,
            Properties = properties,
        });

    internal static CarrierActionResult DoAtPort(
        this CarrierManager manager,
        string action,
        byte? portId = 1,
        bool? inService = null)
        => manager.Perform(new PortActionRequest { Action = action, PortId = portId, InService = inService });

    /// <summary>A carrier nobody announced, on the port and read. It waits for the host.</summary>
    internal static void Land(this CarrierManager manager, string? carrierId = Name, byte portId = 1)
    {
        Accepted(manager.PlaceCarrier(portId));
        Accepted(manager.ReadCarrierId(portId, carrierId));
    }

    /// <summary>A carrier on the port whose label and slots are both agreed.</summary>
    internal static Carrier Verify(this CarrierManager manager, string carrierId = Name, byte portId = 1)
    {
        manager.Land(carrierId, portId);
        Accepted(manager.Do(CarrierActions.ProceedWithCarrier, carrierId));
        Accepted(manager.ReadSlotMap(carrierId, Slots(1, 1, 0, 1)));
        Accepted(manager.Do(CarrierActions.ProceedWithCarrier, carrierId));

        var carrier = manager.Carrier(carrierId);
        Assert.True(carrier.IsVerified);

        return carrier;
    }

    internal static Carrier Carrier(this CarrierManager manager, string carrierId = Name)
    {
        var carrier = manager.FindCarrier(carrierId);
        Assert.NotNull(carrier);

        return carrier;
    }

    internal static LoadPort Port(this CarrierManager manager, byte portId = 1)
    {
        var port = manager.FindPort(portId);
        Assert.NotNull(port);

        return port;
    }

    internal static void Accepted(CarrierActionResult result) => Assert.True(result.IsAccepted, result.ToString());

    /// <summary>A refusal that says what is wrong with it in one entry.</summary>
    internal static void Refused(CarrierActionResult result, uint code, CarrierAcknowledgement acknowledgement)
    {
        Assert.False(result.IsAccepted, result.ToString());
        Assert.Equal(acknowledgement, result.Acknowledgement);

        var error = Assert.Single(result.Errors);
        Assert.Equal(code, error.Code);
        Assert.NotEmpty(error.Text);
    }

    internal static void NotNow(CarrierActionResult result)
        => Refused(result, ServiceErrorCodes.CommandNotValidForState, CarrierAcknowledgement.CannotPerformNow);

    /// <summary>Everything a manager holds, for asserting that a refusal changed none of it.</summary>
    internal static string Picture(this CarrierManager manager)
        => System.Text.Json.JsonSerializer.Serialize(manager.Capture());
}
