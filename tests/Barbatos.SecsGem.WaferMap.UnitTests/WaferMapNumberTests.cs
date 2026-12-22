// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;

namespace Barbatos.SecsGem.WaferMap.UnitTests;

/// <summary>Every field of stream 12 is read as itself, or the body is refused.</summary>
/// <remarks>
/// A number too wide for its field used to arrive as the field's largest and anything unreadable as
/// nought, and both of those are values that somebody could have sent.
/// </remarks>
public sealed class WaferMapNumberTests
{
    private const ulong PastU4 = (ulong)uint.MaxValue + 1;

    // ------------------------------------------------------------------ setup data

    [Theory(Timeout = 15_000)]
    [InlineData(0, "a list")]
    [InlineData(0, "a number where text goes")]
    [InlineData(1, "300")]
    [InlineData(1, "3")]
    [InlineData(2, "70000")]
    [InlineData(2, "a word")]
    [InlineData(3, "70000")]
    [InlineData(4, "5")]
    [InlineData(4, "two codes")]
    [InlineData(5, "300")]
    [InlineData(6, "a point that is a word")]
    [InlineData(6, "a point short of an ordinate")]
    [InlineData(6, "a point past an int")]
    [InlineData(6, "two points in one item")]
    [InlineData(6, "a word")]
    [InlineData(7, "a number where text goes")]
    [InlineData(8, "minus one")]
    [InlineData(8, "a fraction below nought")]
    [InlineData(9, "not a number")]
    [InlineData(9, "a word")]
    [InlineData(10, "past U4")]
    [InlineData(10, "a word")]
    [InlineData(10, "a list")]
    [InlineData(10, "minus one")]
    [InlineData(11, "past U4")]
    [InlineData(12, "300")]
    [InlineData(12, "two characters")]
    [InlineData(13, "past U4")]
    [InlineData(13, "a word")]
    [InlineData(14, "8")]
    public async Task A_setup_with_a_field_this_host_cannot_read_is_rejected_and_not_saved(int field, string shape)
    {
        var store = new WaferMapInMemoryStore();
        await using var pair = WaferMapPair.Start(store);
        await pair.OpenAsync();

        using var reply = await pair.EquipmentLink.SendAsync(
            new SecsMessage(12, 1, replyExpected: true) { Item = SetupSend(field, Shape(shape)) },
            TestContext.Current.CancellationToken);

        // SDACK 1. It used to be 0, with a setup saved whose number nobody had sent.
        Assert.Equal(2, reply.F);
        Assert.Equal((byte)WaferMapSetupAcknowledgement.Rejected, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(0, store.Count);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(7)]
    [InlineData(9)]
    [InlineData(11)]
    [InlineData(13)]
    [InlineData(17)]
    public async Task A_body_with_an_item_too_many_or_too_few_is_not_that_message(byte function)
    {
        var store = new RecordingStore();
        await using var pair = WaferMapPair.Start(store);
        await pair.OpenAsync();

        SecsItem[] whole = function switch
        {
            1 => [.. Send()],
            3 => [.. Request()],
            5 => [SecsItem.A("W01"), SecsItem.B(0), SecsItem.B(0), SecsItem.U4(1u)],
            7 or 11 => [SecsItem.A("W01"), SecsItem.B(0), SecsItem.L()],
            9 => [SecsItem.A("W01"), SecsItem.B(0), SecsItem.I4(0, 0), SecsItem.U1(1)],
            17 => [SecsItem.A("W01"), SecsItem.B(0), SecsItem.B(0)],
            _ => [SecsItem.A("W01"), SecsItem.B(0)],
        };

        foreach (var body in new[] { SecsItem.L(whole[..^1]), SecsItem.L([.. whole, SecsItem.B(0)]) })
        {
            using var reply = await pair.EquipmentLink.SendAsync(
                new SecsMessage(12, function, replyExpected: true) { Item = body },
                TestContext.Current.CancellationToken);

            Assert.True(reply.Item is { IsList: true, Count: 0 } || reply.Item!.FirstValueOrDefault<byte>() > 0);
        }

        Assert.Equal(0, store.Asked);

        using var good = await pair.EquipmentLink.SendAsync(
            new SecsMessage(12, function, replyExpected: true) { Item = SecsItem.L(whole) },
            TestContext.Current.CancellationToken);

        Assert.Equal(1, store.Asked);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_setup_at_the_largest_values_its_fields_hold_is_saved_as_itself()
    {
        var store = new WaferMapInMemoryStore();
        await using var pair = WaferMapPair.Start(store);
        await pair.OpenAsync();

        using var reply = await pair.EquipmentLink.SendAsync(
            new SecsMessage(12, 1, replyExpected: true)
            {
                Item = SecsItem.L(
                    SecsItem.A("W01"),
                    SecsItem.U8(2ul),
                    SecsItem.U8(65_535ul),
                    SecsItem.U8(65_535ul),
                    SecsItem.U8(4ul),
                    SecsItem.U8(255ul),
                    SecsItem.L(SecsItem.I8(int.MinValue, int.MaxValue), SecsItem.U4(1u, 2u)),
                    SecsItem.A("um"),
                    SecsItem.F8(0.125),
                    SecsItem.U8(PastU4),
                    SecsItem.U8(uint.MaxValue),
                    SecsItem.U8(uint.MaxValue),
                    SecsItem.U1(255),
                    SecsItem.U8(uint.MaxValue),
                    SecsItem.U2(7)),
            },
            TestContext.Current.CancellationToken);

        Assert.Equal((byte)WaferMapSetupAcknowledgement.Accepted, reply.Item!.FirstValueOrDefault<byte>());

        var setup = await store.LoadSetupAsync(
            new WaferMapSetupRequest { MaterialId = "W01" },
            TestContext.Current.CancellationToken);

        Assert.NotNull(setup);
        Assert.Equal(WaferMapIdType.FilmFrameId, setup.IdType);
        Assert.Equal((ushort?)65_535, setup.FlatNotchLocation);
        Assert.Equal((ushort?)65_535, setup.FilmFrameRotation);
        Assert.Equal(WaferMapOrigin.LowerRight, setup.Origin);
        Assert.Equal((byte?)255, setup.ReferencePointSelection);
        Assert.Equal((0.125, PastU4), (setup.DieSizeX, setup.DieSizeY));
        Assert.Equal((uint.MaxValue, uint.MaxValue, uint.MaxValue), (setup.RowCount, setup.ColumnCount, setup.ProcessDieCount));
        Assert.Equal((byte?)255, setup.NullBinCode);
        Assert.Equal(WaferMapProcessAxis.ColumnsFromRightDecreasing, setup.ProcessAxis);
        Assert.Equal([new WaferMapPosition(int.MinValue, int.MaxValue), new WaferMapPosition(1, 2)], setup.ReferencePoints);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_field_nobody_gave_is_null_at_both_ends_and_nought_is_nought(bool given)
    {
        byte? code = given ? (byte)0 : null;
        ushort? angle = given ? (ushort)0 : null;
        uint? count = given ? 0u : null;
        double? size = given ? 0d : null;

        var setup = new WaferMapSetup
        {
            MaterialId = "W01",
            FlatNotchLocation = angle,
            FilmFrameRotation = angle,
            Origin = (WaferMapOrigin?)code,
            ReferencePointSelection = code,
            DieSizeX = size,
            DieSizeY = size,
            RowCount = count,
            ColumnCount = count,
            NullBinCode = code,
            ProcessDieCount = count,
            ProcessAxis = (WaferMapProcessAxis?)code,
            MessageLength = count,
        };

        var store = new WaferMapInMemoryStore();
        await using var pair = WaferMapPair.Start(store);
        await pair.OpenAsync();
        await pair.Equipment.SendSetupAsync(setup, TestContext.Current.CancellationToken);

        var request = new WaferMapSetupRequest { MaterialId = "W01" };
        var sent = await store.LoadSetupAsync(request, TestContext.Current.CancellationToken);

        Assert.NotNull(sent);
        Assert.Equal((angle, angle), (sent.FlatNotchLocation, sent.FilmFrameRotation));
        Assert.Equal((code, code, code), ((byte?)sent.Origin, sent.ReferencePointSelection, (byte?)sent.ProcessAxis));
        Assert.Equal((size, size), (sent.DieSizeX, sent.DieSizeY));
        Assert.Equal((count, count, count), (sent.RowCount, sent.ColumnCount, sent.ProcessDieCount));
        Assert.Equal(code, sent.NullBinCode);

        await store.SaveSetupAsync(setup, TestContext.Current.CancellationToken);

        var asked = await pair.Equipment.RequestSetupAsync(request, TestContext.Current.CancellationToken);

        Assert.NotNull(asked);
        Assert.Equal((angle, code, code), (asked.FlatNotchLocation, (byte?)asked.Origin, asked.ReferencePointSelection));
        Assert.Equal((size, size), (asked.DieSizeX, asked.DieSizeY));
        Assert.Equal((count, count, count), (asked.RowCount, asked.ColumnCount, asked.ProcessDieCount));
        Assert.Equal((code, count), (asked.NullBinCode, asked.MessageLength));
        Assert.Empty(pair.Witness.Mismatches);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(-1d)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public async Task A_die_size_that_is_no_size_is_not_sent(double size)
    {
        await using var pair = WaferMapPair.Start();
        await pair.OpenAsync();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await pair.Equipment.SendSetupAsync(
            new WaferMapSetup { MaterialId = "W01", DieSizeY = size },
            TestContext.Current.CancellationToken));

        Assert.Empty(pair.Asked);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(1, "3")]
    [InlineData(2, "70000")]
    [InlineData(3, "5")]
    [InlineData(4, "a word")]
    [InlineData(5, "a point that is a word")]
    [InlineData(6, "a number where text goes")]
    [InlineData(7, "minus one")]
    [InlineData(8, "a fraction below nought")]
    [InlineData(9, "past U4")]
    [InlineData(10, "past U4")]
    [InlineData(11, "a word")]
    [InlineData(12, "bins no byte holds")]
    [InlineData(13, "two characters")]
    [InlineData(14, "past U4")]
    [InlineData(14, "a word")]
    public async Task Setup_data_with_a_field_this_equipment_cannot_read_is_no_setup(int field, string shape)
    {
        await using var pair = WaferMapPair.Start(answer: _ => Reply(4, SetupData(field, Shape(shape))));
        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(async () => await pair.Equipment.RequestSetupAsync(
            new WaferMapSetupRequest { MaterialId = "W01" },
            TestContext.Current.CancellationToken));
    }

    [Theory(Timeout = 15_000)]
    [InlineData(1, "3")]
    [InlineData(2, "3")]
    [InlineData(2, "a word")]
    [InlineData(3, "70000")]
    [InlineData(4, "70000")]
    [InlineData(5, "5")]
    [InlineData(6, "8")]
    [InlineData(7, "bins no byte holds")]
    [InlineData(8, "300")]
    public async Task A_setup_request_this_host_cannot_read_never_reaches_the_store(int field, string shape)
    {
        var store = new RecordingStore();
        await using var pair = WaferMapPair.Start(store);
        await pair.OpenAsync();

        var items = Request();
        items[field] = Shape(shape);

        using var reply = await pair.EquipmentLink.SendAsync(
            new SecsMessage(12, 3, replyExpected: true) { Item = SecsItem.L(items) },
            TestContext.Current.CancellationToken);

        // S12F4 has no code to refuse with, so the empty list is the answer - and the store, which
        // would have been asked for conventions nobody named, was not asked at all.
        Assert.True(reply.Item is { IsList: true, Count: 0 });
        Assert.Empty(store.SetupRequests);
    }

    // ------------------------------------------------------------------ the inquire

    [Theory(Timeout = 15_000)]
    [InlineData(0, "a number where text goes", WaferMapTransmitGrant.MaterialNotFound)]
    [InlineData(1, "3", WaferMapTransmitGrant.MaterialNotFound)]
    [InlineData(2, "3", WaferMapTransmitGrant.UnknownFormat)]
    [InlineData(2, "a word", WaferMapTransmitGrant.UnknownFormat)]
    [InlineData(3, "a word", WaferMapTransmitGrant.NoSpace)]
    [InlineData(3, "minus one", WaferMapTransmitGrant.NoSpace)]
    public async Task An_inquire_is_refused_for_the_field_that_could_not_be_read(
        int field,
        string shape,
        WaferMapTransmitGrant expected)
    {
        await using var pair = WaferMapPair.Start();
        await pair.OpenAsync();

        SecsItem[] items = [SecsItem.A("W01"), SecsItem.B(1), SecsItem.B(0), SecsItem.U4(9u)];
        items[field] = Shape(shape);

        using var reply = await pair.EquipmentLink.SendAsync(
            new SecsMessage(12, 5, replyExpected: true) { Item = SecsItem.L(items) },
            TestContext.Current.CancellationToken);

        Assert.Equal((byte)expected, reply.Item!.FirstValueOrDefault<byte>());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_size_past_U4_reaches_the_store_as_the_largest_because_it_is_only_ever_compared()
    {
        var store = new RecordingStore();
        await using var pair = WaferMapPair.Start(store);
        await pair.OpenAsync();

        using var reply = await pair.EquipmentLink.SendAsync(
            new SecsMessage(12, 5, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("W01"), SecsItem.B(1), SecsItem.B(2), SecsItem.U8(PastU4)),
            },
            TestContext.Current.CancellationToken);

        Assert.Equal((byte)WaferMapTransmitGrant.Granted, reply.Item!.FirstValueOrDefault<byte>());
        var inquiry = Assert.Single(store.Inquiries);

        Assert.Equal(uint.MaxValue, inquiry.MessageLength);
        Assert.Equal(WaferMapFormat.Coordinates, inquiry.MapFormat);
    }

    // ------------------------------------------------------------------ map data

    [Theory(Timeout = 15_000)]
    [InlineData(7, "a descriptor past an int")]
    [InlineData(7, "a descriptor of four")]
    [InlineData(7, "no direction")]
    [InlineData(7, "bins no byte holds")]
    [InlineData(7, "a third item in the entry")]
    [InlineData(7, "a material that is a number")]
    [InlineData(7, "a code IDTYP does not have")]
    [InlineData(9, "a descriptor past an int")]
    [InlineData(9, "a descriptor of four")]
    [InlineData(9, "bins no byte holds")]
    [InlineData(9, "a material that is a number")]
    [InlineData(9, "a code IDTYP does not have")]
    [InlineData(11, "a descriptor past an int")]
    [InlineData(11, "a descriptor of four")]
    [InlineData(11, "bins no byte holds")]
    [InlineData(11, "a third item in the entry")]
    [InlineData(11, "a material that is a number")]
    [InlineData(11, "a code IDTYP does not have")]
    public async Task A_map_with_a_part_this_host_cannot_read_is_rejected_and_not_saved(byte function, string shape)
    {
        var store = new WaferMapInMemoryStore();
        await using var pair = WaferMapPair.Start(store);
        await pair.OpenAsync();

        var ordinates = function == 7 ? 3 : 2;

        var descriptor = shape switch
        {
            "a descriptor past an int" => SecsItem.U4([.. Enumerable.Repeat(3_000_000_000u, ordinates)]),
            "a descriptor of four" => SecsItem.I2(1, 2, 1, 2),
            "no direction" => SecsItem.I2(1, 2, 0),
            _ => SecsItem.I2([.. Enumerable.Repeat((short)1, ordinates)]),
        };

        var bins = shape == "bins no byte holds" ? SecsItem.U2(1, 300) : SecsItem.B(1, 2);
        var material = shape == "a material that is a number" ? SecsItem.U4(17u) : SecsItem.A("W01");
        var idType = SecsItem.B((byte)(shape == "a code IDTYP does not have" ? 3 : 1));

        using var reply = await pair.EquipmentLink.SendAsync(
            new SecsMessage(12, function, replyExpected: true)
            {
                Item = function == 9
                    ? SecsItem.L(material, idType, descriptor, bins)
                    : SecsItem.L(material, idType, SecsItem.L(shape == "a third item in the entry"
                        ? SecsItem.L(descriptor, bins, SecsItem.B(3))
                        : SecsItem.L(descriptor, bins))),
            },
            TestContext.Current.CancellationToken);

        Assert.Equal((byte)WaferMapDataAcknowledgement.FormatError, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(0, store.Count);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(13)]
    [InlineData(15)]
    [InlineData(17)]
    public async Task A_map_request_whose_material_cannot_be_read_never_reaches_the_store(byte function)
    {
        var store = new RecordingStore();
        await using var pair = WaferMapPair.Start(store);
        await pair.OpenAsync();

        foreach (var body in new[]
        {
            Body(SecsItem.U4(17u), SecsItem.B(0)),
            Body(SecsItem.A("W01"), SecsItem.B(3)),
        })
        {
            using var reply = await pair.EquipmentLink.SendAsync(
                new SecsMessage(12, function, replyExpected: true) { Item = body },
                TestContext.Current.CancellationToken);

            Assert.True(reply.Item is { IsList: true, Count: 0 });
        }

        Assert.Empty(store.DataRequests);

        SecsItem Body(SecsItem material, SecsItem idType)
            => function == 17 ? SecsItem.L(material, idType, SecsItem.B(0)) : SecsItem.L(material, idType);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(17, "two", null)]
    [InlineData(17, "a word", null)]
    [InlineData(17, "one", WaferMapBinSelection.WithoutBins)]
    [InlineData(17, "nothing", WaferMapBinSelection.WithBins)]
    [InlineData(17, "left out", null)]
    [InlineData(13, "one", null)]
    [InlineData(15, "left out", WaferMapBinSelection.WithBins)]
    public async Task A_bin_selection_is_read_as_itself_and_only_where_the_message_carries_one(
        byte function,
        string sent,
        WaferMapBinSelection? expected)
    {
        var store = new RecordingStore();
        await using var pair = WaferMapPair.Start(store);
        await pair.OpenAsync();

        var material = SecsItem.A("W01");
        var idType = SecsItem.U1(1);

        using var reply = await pair.EquipmentLink.SendAsync(
            new SecsMessage(12, function, replyExpected: true)
            {
                Item = sent switch
                {
                    "left out" => SecsItem.L(material, idType),
                    "one" => SecsItem.L(material, idType, SecsItem.U1(1)),
                    "two" => SecsItem.L(material, idType, SecsItem.B(2)),
                    "nothing" => SecsItem.L(material, idType, SecsItem.B()),
                    _ => SecsItem.L(material, idType, SecsItem.A("dies")),
                },
            },
            TestContext.Current.CancellationToken);

        Assert.Equal((byte)(function + 1), reply.F);

        if (expected is null)
        {
            Assert.Empty(store.DataRequests);
        }
        else
        {
            Assert.Equal(expected, Assert.Single(store.DataRequests).BinSelection);
        }
    }

    // ------------------------------------------------------------------ the error report

    [Theory(Timeout = 15_000)]
    [InlineData("a word")]
    [InlineData("a list")]
    [InlineData("nothing")]
    [InlineData("minus one")]
    [InlineData("a location no byte holds")]
    [InlineData("two codes")]
    [InlineData("an item too many")]
    public async Task A_report_whose_numbers_cannot_be_read_is_not_raised(string shape)
    {
        await using var pair = WaferMapPair.Start();
        await pair.OpenAsync();

        ConcurrentQueue<WaferMapErrorEventArgs> atHost = new();
        ConcurrentQueue<WaferMapErrorEventArgs> atEquipment = new();
        pair.Host.ErrorReported += (_, args) => atHost.Enqueue(args);
        pair.Equipment.ErrorReported += (_, args) => atEquipment.Enqueue(args);

        foreach (var link in new[] { pair.EquipmentLink, pair.HostLink })
        {
            using var bad = new SecsMessage(12, 19, replyExpected: false)
            {
                Item = shape switch
                {
                    "nothing" => SecsItem.L(SecsItem.B(), SecsItem.U1(4)),
                    "an item too many" => SecsItem.L(SecsItem.B(1), SecsItem.U1(4), SecsItem.U1(4)),
                    "a location no byte holds" => SecsItem.L(SecsItem.B(2), SecsItem.U2(300)),
                    _ => SecsItem.L(Shape(shape), SecsItem.U1(4)),
                },
            };

            await link.PostAsync(bad, TestContext.Current.CancellationToken);
        }

        // Then one that can be read, with no location given, which is what makes this able to fail.
        foreach (var link in new[] { pair.EquipmentLink, pair.HostLink })
        {
            using var good = new SecsMessage(12, 19, replyExpected: false)
            {
                Item = SecsItem.L(SecsItem.B(0), SecsItem.U1()),
            };

            await link.PostAsync(good, TestContext.Current.CancellationToken);
        }

        await WaferMapPair.WaitUntilAsync(
            () => atHost.Any(report => report.Location is null) && atEquipment.Any(report => report.Location is null),
            "the readable reports to arrive");

        // MAPER nought is "not found", which is not what any of the bad ones said.
        Assert.Equal(WaferMapError.IdNotFound, Assert.Single(atHost).Error);
        Assert.Equal(WaferMapError.IdNotFound, Assert.Single(atEquipment).Error);
    }

    // ------------------------------------------------------------------ the pieces

    private static SecsMessage Reply(byte function, SecsItem body)
        => new(12, function, replyExpected: false) { Item = body };

    private static SecsItem Shape(string shape) => shape switch
    {
        "300" => SecsItem.U2(300),
        "70000" => SecsItem.U4(70_000u),
        "past U4" => SecsItem.U8(PastU4),
        "minus one" => SecsItem.I2(-1),
        "3" => SecsItem.B(3),
        "5" => SecsItem.B(5),
        "8" => SecsItem.B(8),
        "two codes" => SecsItem.B(1, 1),
        "a fraction below nought" => SecsItem.F4(-0.5f),
        "not a number" => SecsItem.F8(double.NaN),
        "two points in one item" => SecsItem.L(SecsItem.I4(1, 2, 3, 4)),
        "a number where text goes" => SecsItem.U4(17u),
        "a list" => SecsItem.L(),
        "two characters" => SecsItem.A("FF"),
        "bins no byte holds" => SecsItem.U2(1, 300),
        "a point that is a word" => SecsItem.L(SecsItem.I4(1, 2), SecsItem.A("here")),
        "a point short of an ordinate" => SecsItem.L(SecsItem.I4(1, 2), SecsItem.I4(3)),
        "a point past an int" => SecsItem.L(SecsItem.I4(1, 2), SecsItem.I8(1, 1L << 40)),
        _ => SecsItem.A("lots"),
    };

    private static SecsItem[] Send() =>
    [
        SecsItem.A("W01"), SecsItem.B(1), SecsItem.U2(0), SecsItem.U2(0), SecsItem.B(0),
        SecsItem.U1(0), SecsItem.L(), SecsItem.A("um"), SecsItem.U2(1), SecsItem.U2(1),
        SecsItem.U2(2), SecsItem.U4(2u), SecsItem.A("."), SecsItem.U4(4u), SecsItem.B(0),
    ];

    private static SecsItem[] Request() =>
    [
        SecsItem.A("W01"), SecsItem.B(1), SecsItem.B(0), SecsItem.U2(0), SecsItem.U2(0),
        SecsItem.B(0), SecsItem.B(0), SecsItem.U1(), SecsItem.A("."),
    ];

    private static SecsItem SetupSend(int field, SecsItem value)
    {
        var items = Send();

        items[field] = value;

        return SecsItem.L(items);
    }

    private static SecsItem SetupData(int field, SecsItem value)
    {
        SecsItem[] items =
        [
            SecsItem.A("W01"), SecsItem.B(1), SecsItem.U2(0), SecsItem.B(0), SecsItem.U1(0),
            SecsItem.L(), SecsItem.A("um"), SecsItem.U2(1), SecsItem.U2(1), SecsItem.U2(2),
            SecsItem.U4(2u), SecsItem.U4(4u), SecsItem.U1(), SecsItem.A("."), SecsItem.U4(4u),
        ];

        items[field] = value;

        return SecsItem.L(items);
    }

    /// <summary>A store that has nothing and remembers what it was asked.</summary>
    private sealed class RecordingStore : IWaferMapStore
    {
        public ConcurrentQueue<WaferMapSetupRequest> SetupRequests { get; } = new();

        public ConcurrentQueue<WaferMapTransmitInquiry> Inquiries { get; } = new();

        public ConcurrentQueue<WaferMapDataRequest> DataRequests { get; } = new();

        public int Saved;

        public int Asked => Saved + SetupRequests.Count + Inquiries.Count + DataRequests.Count;

        public ValueTask<WaferMapSetupAcknowledgement> SaveSetupAsync(WaferMapSetup setup, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Saved);
            return ValueTask.FromResult(WaferMapSetupAcknowledgement.Accepted);
        }

        public ValueTask<WaferMapSetup?> LoadSetupAsync(WaferMapSetupRequest request, CancellationToken cancellationToken)
        {
            SetupRequests.Enqueue(request);
            return ValueTask.FromResult<WaferMapSetup?>(null);
        }

        public ValueTask<WaferMapTransmitGrant> InquireTransmitAsync(WaferMapTransmitInquiry inquiry, CancellationToken cancellationToken)
        {
            Inquiries.Enqueue(inquiry);
            return ValueTask.FromResult(WaferMapTransmitGrant.Granted);
        }

        public ValueTask<WaferMapDataAcknowledgement> SaveRowDataAsync(WaferMapRowData data, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Saved);
            return ValueTask.FromResult(WaferMapDataAcknowledgement.Accepted);
        }

        public ValueTask<WaferMapDataAcknowledgement> SaveArrayDataAsync(WaferMapArrayData data, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Saved);
            return ValueTask.FromResult(WaferMapDataAcknowledgement.Accepted);
        }

        public ValueTask<WaferMapDataAcknowledgement> SavePointDataAsync(WaferMapPointData data, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Saved);
            return ValueTask.FromResult(WaferMapDataAcknowledgement.Accepted);
        }

        public ValueTask<WaferMapRowData?> LoadRowDataAsync(WaferMapDataRequest request, CancellationToken cancellationToken)
        {
            DataRequests.Enqueue(request);
            return ValueTask.FromResult<WaferMapRowData?>(null);
        }

        public ValueTask<WaferMapArrayData?> LoadArrayDataAsync(WaferMapDataRequest request, CancellationToken cancellationToken)
        {
            DataRequests.Enqueue(request);
            return ValueTask.FromResult<WaferMapArrayData?>(null);
        }

        public ValueTask<WaferMapPointData?> LoadPointDataAsync(WaferMapDataRequest request, CancellationToken cancellationToken)
        {
            DataRequests.Enqueue(request);
            return ValueTask.FromResult<WaferMapPointData?>(null);
        }
    }
}
