// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;

namespace Barbatos.SecsGem.WaferMap.UnitTests;

/// <summary>
/// What arrives from a machine that is not this library.
/// </summary>
/// <remarks>
/// <para>
/// Two real ends can only exercise what this library itself writes, so every tolerance in the codec
/// and every refusal in the two ends would be untested by the round-trip tests alone. Here one end
/// is written by hand: either the host answers with a body a test composed, or a raw primary is
/// pushed down the equipment's own connection at the real host.
/// </para>
/// <para>
/// These are the shapes that decide whether this package works against somebody else's prober. A
/// nesting this library does not write, a count in a format it does not choose, an acknowledgement
/// code that is reserved - each one is a day of somebody staring at a hex dump if it is got
/// wrong.
/// </para>
/// </remarks>
public class WaferMapWireTests
{
    private static SecsMessage Reply(byte function, SecsItem body)
        => new(12, function, replyExpected: false) { Item = body };

    // -------------------------------------------- what the equipment tolerates

    [Fact]
    public async Task A_reply_with_no_acknowledgement_code_is_a_link_failure_and_never_an_acceptance()
    {
        // The failure this guards against: a reader that takes the first byte of an empty body,
        // gets nought, and reports a map the host never took as accepted.
        await using var pair = WaferMapPair.Start(answer: _ => Reply(2, SecsItem.L()));
        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(async () =>
            await pair.Equipment.SendSetupAsync(
                new WaferMapSetup { MaterialId = "W01" },
                WaferMapPair.Token));
    }

    [Fact]
    public async Task Map_data_answered_with_no_code_is_a_link_failure_too()
    {
        await using var pair = WaferMapPair.Start(answer: _ => Reply(8, SecsItem.L()));
        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(async () =>
            await pair.Equipment.SendRowDataAsync(
                new WaferMapRowData { MaterialId = "W01" },
                WaferMapPair.Token));
    }

    [Fact]
    public async Task A_transmit_inquire_answered_with_no_code_is_a_link_failure()
    {
        await using var pair = WaferMapPair.Start(answer: _ => Reply(6, SecsItem.L()));
        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(async () =>
            await pair.Equipment.InquireTransmitAsync(
                new WaferMapTransmitInquiry { MaterialId = "W01" },
                WaferMapPair.Token));
    }

    [Fact]
    public async Task An_acknowledgement_wrapped_in_a_list_of_one_is_still_read()
    {
        // S12F2 is a single item and most hosts send one, but an L,1 wrapper is common enough in
        // the field that refusing it would report a good acknowledgement as a protocol failure.
        await using var pair = WaferMapPair.Start(answer: _ => Reply(2, SecsItem.L(SecsItem.B(0))));
        await pair.OpenAsync();

        var acknowledgement = await pair.Equipment.SendSetupAsync(
            new WaferMapSetup { MaterialId = "W01" },
            WaferMapPair.Token);

        Assert.Equal(WaferMapSetupAcknowledgement.Accepted, acknowledgement);
    }

    [Fact]
    public async Task A_vendor_specific_rejection_code_is_still_a_rejection()
    {
        // SDACK 1 to 63 are all errors and none has a name. Code 5 is as valid a
        // refusal as code 1, and reading it as anything but a refusal would be the worst way round.
        await using var pair = WaferMapPair.Start(answer: _ => Reply(2, SecsItem.B(5)));
        await pair.OpenAsync();

        var acknowledgement = await pair.Equipment.SendSetupAsync(
            new WaferMapSetup { MaterialId = "W01" },
            WaferMapPair.Token);

        Assert.Equal(WaferMapSetupAcknowledgement.Rejected, acknowledgement);
    }

    [Fact]
    public async Task Counts_and_codes_sent_in_other_numeric_formats_are_still_read()
    {
        await using var pair = WaferMapPair.Start(answer: _ => Reply(
            4,
            SecsItem.L(
                SecsItem.A("W01"),

                // Not one of these is in the format its item lists, and every one is a number.
                SecsItem.U2(2),
                SecsItem.U4(180u),
                SecsItem.U1(2),
                SecsItem.B(3),
                SecsItem.L(SecsItem.U1(1, 2)),
                SecsItem.A("mm"),
                SecsItem.I2(10),
                SecsItem.F4(20.5f),
                SecsItem.U8(41ul),
                SecsItem.B(37),
                SecsItem.I4(9),
                SecsItem.B(1, 2),
                SecsItem.B(46),
                SecsItem.U2(1_517))));

        await pair.OpenAsync();

        var setup = await pair.Equipment.RequestSetupAsync(
            new WaferMapSetupRequest { MaterialId = "W01" },
            WaferMapPair.Token);

        Assert.NotNull(setup);
        Assert.Equal(WaferMapIdType.FilmFrameId, setup.IdType);
        Assert.Equal((ushort?)180, setup.FlatNotchLocation);
        Assert.Equal(WaferMapOrigin.UpperLeft, setup.Origin);
        Assert.Equal((byte?)3, setup.ReferencePointSelection);
        Assert.Equal([new WaferMapPosition(1, 2)], setup.ReferencePoints);
        Assert.Equal((10d, 20.5), (setup.DieSizeX, setup.DieSizeY));
        Assert.Equal((41u, 37u, 9u), (setup.RowCount, setup.ColumnCount, setup.ProcessDieCount));
        Assert.Equal([1, 2], setup.BinCodeEquivalents.ToArray());
        Assert.Equal((byte?)46, setup.NullBinCode);
        Assert.Equal(1_517u, setup.MessageLength);
    }

    [Fact]
    public async Task A_reply_that_is_not_map_data_at_all_is_a_link_failure()
    {
        await using var pair = WaferMapPair.Start(answer: _ => Reply(4, SecsItem.A("no map for you")));
        await pair.OpenAsync();

        // Not a zero-length list, which means "I have none" - a text item where a list belongs is
        // a machine this end cannot talk to, and saying so beats inventing an empty map.
        await Assert.ThrowsAsync<SecsException>(async () =>
            await pair.Equipment.RequestSetupAsync(
                new WaferMapSetupRequest { MaterialId = "W01" },
                WaferMapPair.Token));
    }

    [Fact]
    public async Task A_coordinate_that_is_not_a_number_is_a_link_failure()
    {
        await using var pair = WaferMapPair.Start(answer: _ => Reply(
            16,
            SecsItem.L(
                SecsItem.A("W01"),
                SecsItem.U1(1),
                SecsItem.A("1,2"),
                SecsItem.B(1, 2))));

        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(async () =>
            await pair.Equipment.RequestArrayDataAsync(
                new WaferMapDataRequest { MaterialId = "W01" },
                WaferMapPair.Token));
    }

    // ------------------------------------------------ what the host refuses

    [Fact]
    public async Task A_setup_the_host_cannot_read_is_refused_inside_the_transaction()
    {
        await using var pair = WaferMapPair.Start();
        await pair.OpenAsync();

        using var primary = new SecsMessage(12, 1, replyExpected: true)
        {
            Item = SecsItem.A("this is not a setup"),
        };

        using var reply = await pair.EquipmentLink.SendAsync(primary, WaferMapPair.Token);

        // The equipment learns in the transaction it is already waiting on, rather than waiting out
        // its T3 for a message the host decided not to send.
        Assert.Equal(12, reply.S);
        Assert.Equal(2, reply.F);
        Assert.NotNull(reply.Item);
        Assert.Equal((byte)WaferMapSetupAcknowledgement.Rejected, reply.Item.FirstValueOrDefault<byte>());
    }

    [Fact]
    public async Task Map_data_the_host_cannot_read_is_refused_in_every_one_of_the_three_formats()
    {
        await using var pair = WaferMapPair.Start();
        await pair.OpenAsync();

        foreach (var (function, reply) in new (byte Primary, byte Reply)[] { (7, 8), (9, 10), (11, 12) })
        {
            using var primary = new SecsMessage(12, function, replyExpected: true)
            {
                Item = SecsItem.A("this is not a map"),
            };

            using var answer = await pair.EquipmentLink.SendAsync(primary, WaferMapPair.Token);

            Assert.Equal(reply, answer.F);
            Assert.NotNull(answer.Item);
            Assert.Equal(
                (byte)WaferMapDataAcknowledgement.FormatError,
                answer.Item.FirstValueOrDefault<byte>());
        }
    }

    [Fact]
    public async Task A_transmit_inquire_the_host_cannot_read_is_refused_as_a_material_not_found()
    {
        await using var pair = WaferMapPair.Start();
        await pair.OpenAsync();

        using var primary = new SecsMessage(12, 5, replyExpected: true) { Item = SecsItem.B(1, 2, 3) };
        using var reply = await pair.EquipmentLink.SendAsync(primary, WaferMapPair.Token);

        Assert.Equal(6, reply.F);
        Assert.NotNull(reply.Item);
        Assert.Equal((byte)WaferMapTransmitGrant.MaterialNotFound, reply.Item.FirstValueOrDefault<byte>());
    }

    [Fact]
    public async Task A_request_the_host_cannot_read_is_answered_with_no_map_because_there_is_no_code()
    {
        await using var pair = WaferMapPair.Start();
        await pair.OpenAsync();

        using var primary = new SecsMessage(12, 13, replyExpected: true) { Item = SecsItem.A("nonsense") };
        using var reply = await pair.EquipmentLink.SendAsync(primary, WaferMapPair.Token);

        // S12F14 carries map data and nothing else - there is no acknowledgement code in it to
        // carry a refusal - so a zero-length list is what says that there is none.
        Assert.Equal(14, reply.F);
        Assert.NotNull(reply.Item);
        Assert.True(reply.Item.IsList);
        Assert.Empty(reply.Item.Items.ToArray());
    }

    // ------------------------------------------------- the codes that are reserved

    [Theory(Timeout = 15_000)]
    [InlineData(0, WaferMapDataAcknowledgement.Accepted)]
    [InlineData(1, WaferMapDataAcknowledgement.FormatError)]
    [InlineData(2, WaferMapDataAcknowledgement.NoIdMatch)]
    [InlineData(3, WaferMapDataAcknowledgement.Discarded)]
    [InlineData(4, WaferMapDataAcknowledgement.Other)]
    [InlineData(63, WaferMapDataAcknowledgement.Other)]
    [InlineData(255, WaferMapDataAcknowledgement.Other)]
    public async Task Map_data_is_answered_with_the_code_that_came(byte code, WaferMapDataAcknowledgement expected)
    {
        await using var pair = WaferMapPair.Start(answer: primary => Reply((byte)(primary.F + 1), SecsItem.B(code)));
        await pair.OpenAsync();

        var token = TestContext.Current.CancellationToken;

        Assert.Equal(expected, await pair.Equipment.SendRowDataAsync(new WaferMapRowData { MaterialId = "W01" }, token));
        Assert.Equal(expected, await pair.Equipment.SendArrayDataAsync(new WaferMapArrayData { MaterialId = "W01" }, token));
        Assert.Equal(expected, await pair.Equipment.SendPointDataAsync(new WaferMapPointData { MaterialId = "W01" }, token));
    }

    [Theory(Timeout = 15_000)]
    [InlineData(0, WaferMapTransmitGrant.Granted)]
    [InlineData(2, WaferMapTransmitGrant.NoSpace)]
    [InlineData(6, WaferMapTransmitGrant.UnknownFormat)]
    [InlineData(7, WaferMapTransmitGrant.Other)]
    [InlineData(255, WaferMapTransmitGrant.Other)]
    public async Task A_grant_is_the_code_that_came_and_a_reserved_one_is_no_grant(byte code, WaferMapTransmitGrant expected)
    {
        await using var pair = WaferMapPair.Start(answer: _ => Reply(6, SecsItem.B(code)));
        await pair.OpenAsync();

        Assert.Equal(
            expected,
            await pair.Equipment.InquireTransmitAsync(
                new WaferMapTransmitInquiry { MaterialId = "W01" },
                TestContext.Current.CancellationToken));
    }

    [Theory(Timeout = 15_000)]
    [InlineData(0, WaferMapError.IdNotFound)]
    [InlineData(2, WaferMapError.FormatError)]
    [InlineData(3, WaferMapError.Other)]
    [InlineData(255, WaferMapError.Other)]
    public async Task A_reserved_error_is_still_an_error_at_both_ends(byte code, WaferMapError expected)
    {
        await using var pair = WaferMapPair.Start();
        await pair.OpenAsync();

        ConcurrentQueue<WaferMapErrorEventArgs> seen = new();
        pair.Host.ErrorReported += (_, args) => seen.Enqueue(args);
        pair.Equipment.ErrorReported += (_, args) => seen.Enqueue(args);

        foreach (var link in new[] { pair.EquipmentLink, pair.HostLink })
        {
            using var report = new SecsMessage(12, 19, replyExpected: false)
            {
                Item = SecsItem.L(SecsItem.B(code), SecsItem.U1(7)),
            };

            await link.PostAsync(report, TestContext.Current.CancellationToken);
        }

        await WaferMapPair.WaitUntilAsync(() => seen.Count == 2, "both ends to raise the report");

        Assert.All(seen, args => Assert.Equal((expected, (byte?)7), (args.Error, args.Location)));
    }

    // ------------------------------------------------------- bins that are characters

    [Fact(Timeout = 15_000)]
    public async Task Bins_sent_as_characters_come_back_as_the_characters_they_were()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = WaferMapPair.Start();
        await pair.OpenAsync();

        // A space at each end, which is how most maps in characters say that there is no die.
        var bins = " 1A "u8.ToArray();

        await pair.Equipment.SendArrayDataAsync(
            new WaferMapArrayData { MaterialId = "W01", Bins = bins, BinFormat = WaferMapBinFormat.Text },
            token);

        var held = await pair.Equipment.RequestArrayDataAsync(new WaferMapDataRequest { MaterialId = "W01" }, token);

        Assert.NotNull(held);
        Assert.Equal(bins, held.Bins.ToArray());
        Assert.Equal(WaferMapBinFormat.Text, held.BinFormat);
        Assert.Empty(pair.Witness.Mismatches);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_bin_with_no_character_is_not_sent_as_one()
    {
        await using var pair = WaferMapPair.Start();
        await pair.OpenAsync();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await pair.Equipment.SendArrayDataAsync(
            new WaferMapArrayData { MaterialId = "W01", Bins = new byte[] { 1, 128 }, BinFormat = WaferMapBinFormat.Text },
            TestContext.Current.CancellationToken));

        Assert.Empty(pair.Asked);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_map_with_some_bins_as_numbers_is_kept_as_numbers()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = WaferMapPair.Start();
        await pair.OpenAsync();

        using var primary = new SecsMessage(12, 7, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.A("W01"),
                SecsItem.B(0),
                SecsItem.L(
                    SecsItem.L(SecsItem.I4(0, 0, 5), SecsItem.A("12")),
                    SecsItem.L(SecsItem.I4(3, 1, -5), SecsItem.U1(200, 1)))),
        };

        using var reply = await pair.EquipmentLink.SendAsync(primary, token);

        Assert.Equal((byte)WaferMapDataAcknowledgement.Accepted, reply.Item!.FirstValueOrDefault<byte>());

        var held = await pair.Store.LoadRowDataAsync(new WaferMapDataRequest { MaterialId = "W01" }, token);

        // 200 has no character to go back as, and the direction is the sign and nothing else.
        Assert.NotNull(held);
        Assert.Equal(WaferMapBinFormat.Number, held.BinFormat);
        Assert.Equal([false, true], held.Rows.Select(row => row.IsDecreasing));
        Assert.Equal([(byte)'1', (byte)'2'], held.Rows[0].Bins.ToArray());
        Assert.Equal([200, 1], held.Rows[1].Bins.ToArray());
    }
}
