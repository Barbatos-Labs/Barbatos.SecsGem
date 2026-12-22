// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGem.Catalog;
using Barbatos.SecsGem.Objects;
using static Barbatos.SecsGem.Carriers.UnitTests.Machine;

namespace Barbatos.SecsGem.Carriers.UnitTests;

/// <summary>Everything both ends send, held against the catalogue: the body, the formats and the codes.</summary>
public sealed class CarrierAgainstTheCatalogueTests
{
    [Fact(Timeout = 15_000)]
    public async Task Everything_both_ends_send_fits_its_row()
    {
        var token = TestContext.Current.CancellationToken;
        var tags = new RecordingTags();
        await using var pair = CarrierPair.Start(
            configure: manager =>
            {
                manager.AddPort(2);
                manager.SetServiceStatus(2, inService: true);
                manager.SetTransferState(1, PortTransferState.ReadyToLoad);
                manager.SetTransferState(2, PortTransferState.ReadyToLoad);
                manager.AddStorageLocation("BUFFER-1");
            },
            tags: tags);
        await pair.OpenAsync();

        var host = pair.Host;
        var tag = new CarrierTagRequest { LocationId = "LP1", CarrierSpecification = Name, DataSegment = "LOT", DataLength = 8 };

        Accepted(await host.BindAsync(Name, 1, FourSlots(), token));
        Accepted(await host.NotifyAsync("CAR-002", cancellationToken: token));
        await host.PerformAsync(
            new CarrierActionRequest
            {
                Action = CarrierActions.CarrierNotification,
                CarrierId = "CAR-003",
                OtherAttributes =
                [
                    new ObjectAttribute { Name = "Colour", Value = SecsItem.A("red") },
                    new ObjectAttribute { Name = "Holes", Value = SecsItem.L(SecsItem.U1(1), SecsItem.U1(2)) },
                ],
            },
            token);
        await host.ProceedWithCarrierAsync(Name, 1, FourSlots(), token);
        await host.CancelCarrierAsync("CAR-404", cancellationToken: token);
        await host.CarrierOutAsync("CAR-404", 2, token);
        await host.CancelAllCarrierOutAsync(token);
        await host.ReserveAtPortAsync(2, token);
        await host.ReserveAtPortAsync(2, token);
        await host.CancelReservationAtPortAsync(2, token);
        await host.ChangeServiceStatusAsync(2, false, token);
        await host.ChangeServiceStatusAsync(2, true, token);
        await host.PerformAsync(new PortActionRequest { Action = PortActions.ReserveAtPort }, token);
        await host.ChangeAccessAsync(PortAccessMode.Auto, [], token);
        await host.ChangeAccessAsync(PortAccessMode.Auto, [2, 9], token);
        await host.ReadTagAsync(tag, token);
        await host.ReadTagAsync(new CarrierTagRequest(), token);
        tags.Answer = new CarrierActionResult
        {
            Acknowledgement = CarrierAcknowledgement.CannotPerformNow,
            Errors = [new ServiceError(null, "no tag"), new ServiceError(ServiceErrorCodes.Busy, string.Empty)],
        };
        await host.ReadTagAsync(tag, token);
        await host.WriteTagAsync(tag, "LOT-1", token);

        // A request nobody could read is answered in the same layout. An empty list fits any row of a
        // list, so what the witness holds here is the replies.
        foreach (var function in (byte[])[17, 25, 27, 29, 31])
        {
            using var reply = await pair.AskAsync(token, function, SecsItem.L());
        }

        Assert.Empty(pair.Witness.Mismatches);
        Assert.Empty(pair.Witness.NeverFilled);
        Assert.Empty(pair.Witness.EmptyInAnotherFormat);
        Assert.Equal(
            Enumerable.Range(17, 16).Where(function => function is < 21 or > 24),
            pair.Witness.Seen.Select(one => (int)one.Function).Distinct().Order());
    }

    /// <summary>What is not served is what the README says is not: port groups, pods and reticles.</summary>
    [Fact]
    public void The_messages_of_the_carriers_are_all_here_but_the_two_pairs_of_port_groups()
    {
        Assert.True(SecsCatalog.TryGetStream(3, out var stream));

        var left = stream!.Messages
            .Where(row => row.IsPrimary && row.Function > 16 && !CarrierEquipment.HandledMessages.Contains((row.Stream, row.Function)))
            .Select(row => (int)row.Function);

        Assert.Equal([21, 23, 33, 35], left);
    }

    [Theory]
    [InlineData("CAACK", typeof(CarrierAcknowledgement))]
    [InlineData("ACCESSMODE", typeof(PortAccessMode))]
    public void Every_code_is_one_its_item_prints_and_none_is_missing(string name, Type codes)
    {
        Assert.True(SecsCatalog.TryGetDataItem(name, out var item));
        Assert.True(item!.AreCodesConfirmed);

        var printed = item.Codes.Select(code => code.Value.Split('-')[0]);
        var mine = Enum.GetValues(codes).Cast<object>()
            .Select(code => Convert.ToInt32(code, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));

        // The first reserved code is the last member, which every later one is read as.
        Assert.Equal(printed, mine);
    }

    [Theory]
    [InlineData("CAACK", (int)CarrierAcknowledgement.Performed, "Performed")]
    [InlineData("CAACK", (int)CarrierAcknowledgement.InvalidCommand, "command")]
    [InlineData("CAACK", (int)CarrierAcknowledgement.CannotPerformNow, "now")]
    [InlineData("CAACK", (int)CarrierAcknowledgement.InvalidData, "data")]
    [InlineData("CAACK", (int)CarrierAcknowledgement.WillBePerformed, "Will be")]
    [InlineData("CAACK", (int)CarrierAcknowledgement.Rejected, "Rejected")]
    [InlineData("CAACK", (int)CarrierAcknowledgement.PerformedWithErrors, "with errors")]
    [InlineData("ACCESSMODE", (int)PortAccessMode.Manual, "Manual")]
    [InlineData("ACCESSMODE", (int)PortAccessMode.Auto, "Auto")]
    [InlineData("ERRCODE", (int)ServiceErrorCodes.UnknownObjectInstance, "instance")]
    [InlineData("ERRCODE", (int)ServiceErrorCodes.UnknownAttributeName, "attribute name")]
    [InlineData("ERRCODE", (int)ServiceErrorCodes.InvalidAttributeValue, "attribute value")]
    [InlineData("ERRCODE", (int)ServiceErrorCodes.LoadPortDoesNotExist, "port")]
    [InlineData("ERRCODE", (int)ServiceErrorCodes.LoadPortInUse, "in use")]
    [InlineData("ERRCODE", (int)ServiceErrorCodes.MissingCarrier, "issing carrier")]
    [InlineData("ERRCODE", (int)ServiceErrorCodes.InvalidParameter, "nvalid parameter")]
    [InlineData("ERRCODE", (int)ServiceErrorCodes.InvalidCommand, "nvalid command")]
    public void Every_code_this_package_acts_on_means_what_its_item_says(string name, int code, string word)
    {
        Assert.True(SecsCatalog.TryGetDataItem(name, out var item));

        var text = code.ToString(CultureInfo.InvariantCulture);
        var printed = Assert.Single(item!.Codes, one => one.Value == text);

        Assert.Contains(word, printed.Meaning, StringComparison.OrdinalIgnoreCase);
    }
}
