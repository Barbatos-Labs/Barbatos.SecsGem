// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.WaferMap.UnitTests;

/// <summary>
/// A map of n entries is n: an element that is not a descriptor and its bins refuses the map,
/// where it used to be skipped and the map accepted a row or a point short.
/// </summary>
public class WaferMapEntryCountTests
{
    [Theory(Timeout = 15_000)]
    [InlineData("a list of one")]
    [InlineData("a descriptor and bins side by side")]
    public async Task Row_data_with_an_entry_it_cannot_read_is_not_a_map_one_row_short(string shape)
    {
        await using var pair = WaferMapPair.Start(answer: _ => Reply(
            14,
            SecsItem.L(
                SecsItem.A("W01"),
                SecsItem.U1(1),
                shape == "a list of one"
                    ? SecsItem.L(SecsItem.L(SecsItem.I2(6, 0, 1), SecsItem.B(4, 5, 6)), SecsItem.L(SecsItem.I2(7, 0, 1)))
                    : SecsItem.L(SecsItem.L(SecsItem.I2(6, 0, 1), SecsItem.B(4, 5, 6)), SecsItem.I2(7, 0, 1), SecsItem.B(4)))));

        await pair.OpenAsync();

        // The refusal the equipment already gives a row whose descriptor it cannot read. It used
        // to hand the application a map of row 6 alone, row 7 having been sent.
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Equipment.RequestRowDataAsync(
            new WaferMapDataRequest { MaterialId = "W01" },
            TestContext.Current.CancellationToken));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_row_outside_the_list_is_not_a_map_of_one_row()
    {
        await using var pair = WaferMapPair.Start(answer: _ => Reply(
            14,
            SecsItem.L(SecsItem.A("W01"), SecsItem.U1(1), SecsItem.I2(6, 0, 1), SecsItem.B(1))));

        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(async () => await pair.Equipment.RequestRowDataAsync(
            new WaferMapDataRequest { MaterialId = "W01" },
            TestContext.Current.CancellationToken));
    }

    [Fact(Timeout = 15_000)]
    public async Task Point_data_with_a_coordinate_left_without_its_bins_is_not_a_map_one_point_short()
    {
        await using var pair = WaferMapPair.Start(answer: _ => Reply(
            18,
            SecsItem.L(
                SecsItem.A("W01"),
                SecsItem.U1(1),
                SecsItem.L(SecsItem.I2(1, 2), SecsItem.B(7), SecsItem.I2(3, 4)))));

        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(async () => await pair.Equipment.RequestPointDataAsync(
            new WaferMapDataRequest { MaterialId = "W01" },
            TestContext.Current.CancellationToken));
    }

    [Theory(Timeout = 15_000)]
    [InlineData(7)]
    [InlineData(11)]
    public async Task A_map_the_equipment_sends_one_entry_short_is_rejected_and_nothing_is_saved(byte function)
    {
        var store = new WaferMapInMemoryStore();
        await using var pair = WaferMapPair.Start(store);
        await pair.OpenAsync();

        using var primary = new SecsMessage(12, function, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.A("W01"),
                SecsItem.U1(1),
                function == 7
                    ? SecsItem.L(SecsItem.L(SecsItem.I2(6, 0, 1), SecsItem.B(4, 5, 6)), SecsItem.L(SecsItem.I2(7, 0, 1)))
                    : SecsItem.L(SecsItem.I2(1, 2), SecsItem.B(7), SecsItem.I2(3, 4))),
        };

        using var reply = await pair.EquipmentLink.SendAsync(primary, TestContext.Current.CancellationToken);

        // The other end of the same reader: the host used to save the map without its last row or
        // point and answer Accepted, so the equipment believed the whole map had arrived.
        Assert.Equal((byte)(function + 1), reply.F);
        Assert.Equal((byte)WaferMapDataAcknowledgement.FormatError, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(0, store.Count);
    }

    private static SecsMessage Reply(byte function, SecsItem body)
        => new(12, function, replyExpected: false) { Item = body };
}
