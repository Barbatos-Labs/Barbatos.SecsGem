// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;
using static Barbatos.SecsGem.Carriers.UnitTests.Machine;

namespace Barbatos.SecsGem.Carriers.UnitTests;

/// <summary>The host's methods against the equipment, over a link.</summary>
public sealed class CarrierPairTests
{
    private static void Ready(CarrierManager manager)
    {
        manager.SetTransferState(1, PortTransferState.ReadyToLoad);
        manager.AddPort(2);
        manager.SetServiceStatus(2, inService: true);
        manager.SetTransferState(2, PortTransferState.ReadyToLoad);
        manager.AddStorageLocation("BUFFER-1");
    }

    [Fact(Timeout = 15_000)]
    public async Task What_the_host_says_of_a_carrier_arrives_as_it_was_said()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = CarrierPair.Start(configure: Ready);
        await pair.OpenAsync();

        Accepted(await pair.Host.BindAsync(Name, 1, FourSlots(), token));

        var carrier = pair.Manager.Carrier();

        Assert.Equal(4, carrier.Capacity);
        Assert.Equal(3, carrier.SubstrateCount);
        Assert.Equal(Slots(2, 2, 0, 2), carrier.SlotMap);
        Assert.Equal(["LOT-1/W1", "LOT-1/W2", "/", "LOT-2/W4"], carrier.ContentMap.Select(one => $"{one.LotId}/{one.SubstrateId}"));
        Assert.Equal("PRODUCT", carrier.Usage);
        Assert.Equal(Name, pair.Manager.Port().AssociatedCarrierId);

        Accepted(await pair.Host.NotifyAsync("CAR-002", new CarrierProperties { SubstrateCount = 7 }, token));
        Assert.Equal(7, pair.Manager.Carrier("CAR-002").SubstrateCount);
        Assert.Equal(Carrier.DefaultCapacity, pair.Manager.Carrier("CAR-002").Capacity);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_carrier_goes_all_the_way_through()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = CarrierPair.Start(configure: Ready);
        await pair.OpenAsync();

        var manager = pair.Manager;

        manager.Land(carrierId: null);
        Accepted(await pair.Host.ProceedWithCarrierAsync(Name, 1, FourSlots(), token));
        Accepted(manager.ReadSlotMap(Name, Slots(1, 1, 0, 1)));
        Assert.True(manager.Carrier().IsVerified);
        Accepted(manager.StoreCarrier("BUFFER-1", Name));
        Assert.Equal(CarrierAcknowledgement.WillBePerformed, (await pair.Host.CarrierOutAsync(Name, 2, token)).Acknowledgement);
        Assert.Equal((byte)2, Assert.Single(manager.CarrierOutQueue).PortId);
        Accepted(await pair.Host.CancelAllCarrierOutAsync(token));
        Assert.Empty(manager.CarrierOutQueue);

        manager.Land("CAR-002", 2);
        Assert.Equal(CarrierAcknowledgement.WillBePerformed, (await pair.Host.CancelCarrierAsync("CAR-002", cancellationToken: token)).Acknowledgement);
        Assert.Equal(CarrierIdStatus.IdVerificationFailed, manager.Carrier("CAR-002").IdStatus);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_does_what_it_does_to_a_port()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = CarrierPair.Start(configure: Ready);
        await pair.OpenAsync();

        var port = pair.Manager.Port();

        Accepted(await pair.Host.ReserveAtPortAsync(1, token));
        Assert.Equal(PortReservationState.Reserved, port.ReservationState);
        Accepted(await pair.Host.CancelReservationAtPortAsync(1, token));
        Assert.Equal(PortReservationState.NotReserved, port.ReservationState);
        Accepted(await pair.Host.ChangeServiceStatusAsync(1, false, token));
        Assert.False(port.IsInService);
        Accepted(await pair.Host.ChangeServiceStatusAsync(1, true, token));
        Assert.True(port.IsInService);

        var changed = await pair.Host.ChangeAccessAsync(PortAccessMode.Auto, [2, 1, 9], token);

        Assert.Equal(CarrierAcknowledgement.PerformedWithErrors, changed.Acknowledgement);
        Assert.Equal([(byte?)1, 9], changed.Errors.Select(one => one.PortId));
        Assert.Equal(ServiceErrorCodes.LoadPortDoesNotExist, changed.Errors[1].Error.Code);
        Assert.Contains("9", changed.Errors[1].ToString(), StringComparison.Ordinal);
        Assert.Equal(PortAccessMode.Auto, pair.Manager.Port(2).AccessMode);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_refusal_arrives_with_every_reason()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = CarrierPair.Start(configure: Ready);
        await pair.OpenAsync();

        var refusal = await pair.Host.NotifyAsync(
            Name,
            new CarrierProperties { Capacity = 2, SubstrateCount = 3, SlotMap = Slots(1) },
            token);

        Assert.Equal(CarrierAcknowledgement.InvalidData, refusal.Acknowledgement);
        Assert.Equal(2, refusal.Errors.Count);
        Assert.All(refusal.Errors, one => Assert.Equal(ServiceErrorCodes.InvalidAttributeValue, one.Code));

        var unknown = await pair.Host.PerformAsync(
            new CarrierActionRequest
            {
                Action = CarrierActions.CarrierNotification,
                CarrierId = Name,
                Properties = new CarrierProperties { Capacity = 2 },
                OtherAttributes = [new ObjectAttribute { Name = "Colour", Value = SecsItem.A("red") }],
            },
            token);

        Assert.Equal(ServiceErrorCodes.UnknownAttributeName, Assert.Single(unknown.Errors).Code);
        Assert.Empty(pair.Manager.Carriers);

        var parameter = await pair.Host.PerformAsync(
            new PortActionRequest
            {
                Action = PortActions.ReserveAtPort,
                PortId = 1,
                OtherParameters = [new ObjectAttribute { Name = "For", Value = SecsItem.A("me") }],
            },
            token);

        Assert.Contains("'For'", Assert.Single(parameter.Errors).Text, StringComparison.Ordinal);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_tag_is_the_applications_to_read_and_to_write()
    {
        var token = TestContext.Current.CancellationToken;
        var tags = new RecordingTags { Data = "LOT-1  " };
        await using var pair = CarrierPair.Start(tags: tags);
        await pair.OpenAsync();

        var read = await pair.Host.ReadTagAsync(
            new CarrierTagRequest { LocationId = "LP1", CarrierSpecification = Name, DataSegment = "LOT", DataLength = 8 },
            token);

        // What is on a tag is what is on it, blanks and all.
        Assert.Equal("LOT-1  ", read.Data);
        Assert.True(read.Result.IsAccepted);
        Assert.Equal(("LP1", Name, "LOT", (uint?)8), (tags.Asked[0].LocationId, tags.Asked[0].CarrierSpecification, tags.Asked[0].DataSegment, tags.Asked[0].DataLength));

        Accepted(await pair.Host.WriteTagAsync(new CarrierTagRequest { LocationId = "LP1" }, " NEW ", token));
        Assert.Equal(" NEW ", tags.Data);

        // A length nobody gave is not a length of nought.
        Assert.Null(tags.Asked[1].DataLength);
        await pair.Host.ReadTagAsync(new CarrierTagRequest { DataLength = 0 }, token);
        Assert.Equal(0u, tags.Asked[2].DataLength);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_machine_that_reads_no_tags_says_that_it_does_not()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = CarrierPair.Start();
        await pair.OpenAsync();

        var read = await pair.Host.ReadTagAsync(new CarrierTagRequest { LocationId = "LP1" }, token);

        Refused(read.Result, ServiceErrorCodes.UnsupportedOption, CarrierAcknowledgement.InvalidCommand);
        Assert.Equal(string.Empty, read.Data);
        Refused(
            await pair.Host.WriteTagAsync(new CarrierTagRequest { LocationId = "LP1" }, "x", token),
            ServiceErrorCodes.UnsupportedOption,
            CarrierAcknowledgement.InvalidCommand);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_host_takes_no_null()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = CarrierPair.Start();

        await Assert.ThrowsAsync<ArgumentNullException>(async () => await pair.Host.PerformAsync((CarrierActionRequest)null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await pair.Host.PerformAsync((PortActionRequest)null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await pair.Host.BindAsync(null!, 1, cancellationToken: token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await pair.Host.ChangeAccessAsync(PortAccessMode.Auto, null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await pair.Host.ReadTagAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await pair.Host.WriteTagAsync(null!, "x", token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await pair.Host.WriteTagAsync(new CarrierTagRequest(), null!, token));
    }
}
