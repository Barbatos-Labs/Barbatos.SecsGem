// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Carriers;

namespace Barbatos.SecsGem.MaterialFlow.UnitTests.TestSupport;

/// <summary>A carrier arriving, the way it does on a machine whose host answers at once.</summary>
internal static class CarrierArrival
{
    /// <summary>A slot map written as noughts and ones.</summary>
    internal static CarrierSlotState[] Slots(params int[] slots)
        => [.. slots.Select(static slot => slot == 0 ? CarrierSlotState.Empty : CarrierSlotState.CorrectlyOccupied)];

    /// <summary>Places a carrier, reads its label and its slots, and has both agreed.</summary>
    internal static void Arrive(
        this CarrierManager carriers,
        byte portId,
        string carrierId,
        IReadOnlyList<CarrierSlotState> slotMap,
        CarrierProperties? properties = null)
    {
        carriers.ArriveUnread(portId, carrierId, properties);

        Assert.True(carriers.ReadSlotMap(carrierId, slotMap).IsAccepted);
        Assert.True(carriers.Proceed(carrierId).IsAccepted);
    }

    /// <summary>Places a carrier and has its label agreed. Its slots have not been looked at.</summary>
    internal static void ArriveUnread(
        this CarrierManager carriers,
        byte portId,
        string carrierId,
        CarrierProperties? properties = null)
    {
        Assert.True(carriers.PlaceCarrier(portId).IsAccepted);
        Assert.True(carriers.ReadCarrierId(portId, carrierId).IsAccepted);
        Assert.True(carriers.Proceed(carrierId, properties).IsAccepted);
    }

    internal static CarrierActionResult Proceed(
        this CarrierManager carriers,
        string carrierId,
        CarrierProperties? properties = null)
        => carriers.Perform(new CarrierActionRequest
        {
            Action = CarrierActions.ProceedWithCarrier,
            CarrierId = carrierId,
            Properties = properties,
        });
}
