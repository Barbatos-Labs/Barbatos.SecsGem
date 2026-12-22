// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;

namespace Barbatos.SecsGem.WaferMap.UnitTests;

/// <summary>
/// Every field of stream 12 is read as itself or the body is refused, where a number too wide for
/// its field used to arrive as the field's maximum and anything unreadable as nought.
/// </summary>
/// <remarks>
/// The README gave the clamp a reason of its own - "a bug a refused map will not help anybody find"
/// - and it reached further than the counts it was about: the same readers read the report that a
/// map was no good, where nought means <em>map correctly received</em>.
/// </remarks>
public sealed class WaferMapNumberTests
{
    private const ulong PastU4 = (ulong)uint.MaxValue + 1;

    // ------------------------------------------------------------------ setup data

    [Theory(Timeout = 15_000)]
    [InlineData(0, "a list")]
    [InlineData(0, "a number where text goes")]
    [InlineData(1, "300")]
    [InlineData(1, "a code IDTYP does not have")]
    [InlineData(2, "300")]
    [InlineData(2, "a word")]
    [InlineData(3, "70000")]
    [InlineData(4, "300")]
    [InlineData(5, "300")]
    [InlineData(6, "a point that is a word")]
    [InlineData(6, "a point short of an ordinate")]
    [InlineData(6, "a point past an int")]
    [InlineData(6, "a word")]
    [InlineData(7, "a number where text goes")]
    [InlineData(8, "70000")]
    [InlineData(9, "70000")]
    [InlineData(10, "70000")]
    [InlineData(10, "a word")]
    [InlineData(10, "a list")]
    [InlineData(10, "minus one")]
    [InlineData(11, "past U4")]
    [InlineData(12, "300")]
    [InlineData(12, "two characters")]
    [InlineData(13, "a number where text goes")]
    [InlineData(14, "300")]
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
                    SecsItem.U8(255ul),
                    SecsItem.U8(65_535ul),
                    SecsItem.U8(255ul),
                    SecsItem.U8(255ul),
                    SecsItem.L(SecsItem.I8(int.MinValue, int.MaxValue), SecsItem.U4(1u, 2u, 3u, 4u)),
                    SecsItem.A("um"),
                    SecsItem.U4(65_535u),
                    SecsItem.U4(65_535u),
                    SecsItem.U4(65_535u),
                    SecsItem.U8(uint.MaxValue),
                    SecsItem.U2(255),
                    SecsItem.A("PRD"),
                    SecsItem.A("255")),
            },
            TestContext.Current.CancellationToken);

        Assert.Equal((byte)WaferMapSetupAcknowledgement.Accepted, reply.Item!.FirstValueOrDefault<byte>());

        var setup = await store.LoadSetupAsync(
            new WaferMapSetupRequest { MaterialId = "W01" },
            TestContext.Current.CancellationToken);

        Assert.NotNull(setup);
        Assert.Equal(WaferMapIdType.WaferIdAndOrientation, setup.IdType);
        Assert.Equal(byte.MaxValue, setup.FirstLocation);
        Assert.Equal(ushort.MaxValue, setup.FlatRotation);
        Assert.Equal(byte.MaxValue, setup.OriginLocation);
        Assert.Equal(byte.MaxValue, setup.ReportPointSelection);
        Assert.Equal(ushort.MaxValue, setup.DieSizeX);
        Assert.Equal(ushort.MaxValue, setup.DieSizeY);
        Assert.Equal(ushort.MaxValue, setup.RowCount);
        Assert.Equal(uint.MaxValue, setup.ColumnCount);
        Assert.Equal((char)255, setup.NullBinCode);
        Assert.Equal((byte?)255, setup.ProcessAxis);

        // An item holding two points inside the list is two points; it used to be the first of them.
        Assert.Equal(
            [new WaferMapPosition(int.MinValue, int.MaxValue), new WaferMapPosition(1, 2), new WaferMapPosition(3, 4)],
            setup.ReferencePoints);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_field_with_nothing_in_it_keeps_its_default_and_is_not_a_refusal()
    {
        var store = new WaferMapInMemoryStore();
        await using var pair = WaferMapPair.Start(store);
        await pair.OpenAsync();

        using var reply = await pair.EquipmentLink.SendAsync(
            new SecsMessage(12, 1, replyExpected: true)
            {
                Item = SecsItem.L(
                    SecsItem.A("W01"),
                    SecsItem.U1(),
                    SecsItem.U1(),
                    SecsItem.U2(),
                    SecsItem.U1(),
                    SecsItem.U1(),
                    SecsItem.L(),
                    SecsItem.A(string.Empty),
                    SecsItem.U2(),
                    SecsItem.U2(),
                    SecsItem.U2(),
                    SecsItem.U4(),
                    SecsItem.A(string.Empty),
                    SecsItem.A(string.Empty),
                    SecsItem.U1()),
            },
            TestContext.Current.CancellationToken);

        Assert.Equal((byte)WaferMapSetupAcknowledgement.Accepted, reply.Item!.FirstValueOrDefault<byte>());

        var setup = await store.LoadSetupAsync(
            new WaferMapSetupRequest { MaterialId = "W01" },
            TestContext.Current.CancellationToken);

        // Absent and unreadable are two answers: a zero-length item says the sender gave none, and
        // the two fields that can say so do.
        Assert.NotNull(setup);
        Assert.Null(setup.FlatRotation);
        Assert.Null(setup.ProcessAxis);
        Assert.Equal(0, setup.RowCount);
        Assert.Equal(' ', setup.NullBinCode);
        Assert.Empty(setup.ReferencePoints);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(1, "a code IDTYP does not have")]
    [InlineData(2, "300")]
    [InlineData(3, "300")]
    [InlineData(4, "a word")]
    [InlineData(5, "a point that is a word")]
    [InlineData(6, "a number where text goes")]
    [InlineData(7, "70000")]
    [InlineData(8, "70000")]
    [InlineData(9, "70000")]
    [InlineData(10, "past U4")]
    [InlineData(11, "a number where text goes")]
    [InlineData(12, "bins no byte holds")]
    [InlineData(12, "a word")]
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
    [InlineData(1, "a code IDTYP does not have")]
    [InlineData(2, "a number where text goes")]
    [InlineData(3, "300")]
    [InlineData(4, "70000")]
    [InlineData(5, "300")]
    [InlineData(6, "300")]
    [InlineData(7, "bins no byte holds")]
    [InlineData(8, "300")]
    public async Task A_setup_request_this_host_cannot_read_never_reaches_the_store(int field, string shape)
    {
        var store = new RecordingStore();
        await using var pair = WaferMapPair.Start(store);
        await pair.OpenAsync();

        SecsItem[] items =
        [
            SecsItem.A("W01"), SecsItem.U1(1), SecsItem.A("1"), SecsItem.U1(0), SecsItem.U2(0),
            SecsItem.U1(0), SecsItem.U1(0), SecsItem.B(), SecsItem.A("."),
        ];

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
    [InlineData(0, "a number where text goes", WaferMapTransmitGrant.InvalidMaterial)]
    [InlineData(1, "a code IDTYP does not have", WaferMapTransmitGrant.InvalidMaterial)]
    [InlineData(2, "a number where text goes", WaferMapTransmitGrant.Other)]
    [InlineData(3, "a word", WaferMapTransmitGrant.Other)]
    [InlineData(3, "minus one", WaferMapTransmitGrant.Other)]
    public async Task An_inquire_is_refused_for_the_field_that_could_not_be_read(
        int field,
        string shape,
        WaferMapTransmitGrant expected)
    {
        await using var pair = WaferMapPair.Start();
        await pair.OpenAsync();

        SecsItem[] items = [SecsItem.A("W01"), SecsItem.U1(1), SecsItem.A("1"), SecsItem.U4(9u)];
        items[field] = Shape(shape);

        using var reply = await pair.EquipmentLink.SendAsync(
            new SecsMessage(12, 5, replyExpected: true) { Item = SecsItem.L(items) },
            TestContext.Current.CancellationToken);

        // GRNT1 3 is "invalid MID/IDTYP", which is not what is wrong with a size that is a word -
        // and that size used to be read as nought and granted.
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
                Item = SecsItem.L(SecsItem.A("W01"), SecsItem.U1(1), SecsItem.A("1"), SecsItem.U8(PastU4)),
            },
            TestContext.Current.CancellationToken);

        Assert.Equal((byte)WaferMapTransmitGrant.Granted, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(uint.MaxValue, Assert.Single(store.Inquiries).MapLocationCount);
    }

    // ------------------------------------------------------------------ map data

    [Theory(Timeout = 15_000)]
    [InlineData(7, "a descriptor past an int")]
    [InlineData(7, "a descriptor of four")]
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
            _ => SecsItem.I2([.. Enumerable.Repeat((short)1, ordinates)]),
        };

        var bins = shape == "bins no byte holds" ? SecsItem.U2(1, 300) : SecsItem.B(1, 2);
        var material = shape == "a material that is a number" ? SecsItem.U4(17u) : SecsItem.A("W01");
        var idType = SecsItem.U1((byte)(shape == "a code IDTYP does not have" ? 3 : 1));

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

        Assert.Equal((byte)WaferMapDataAcknowledgement.Rejected, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(0, store.Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task Pairs_left_bare_in_the_body_are_every_row_that_was_sent()
    {
        await using var pair = WaferMapPair.Start(answer: _ => Reply(
            14,
            SecsItem.L(
                SecsItem.A("W01"),
                SecsItem.U1(1),
                SecsItem.I8(6, 0, 1),
                SecsItem.U1(4, 5),
                SecsItem.U8(7ul, 0ul, 1ul),
                SecsItem.B(8, 9))));

        await pair.OpenAsync();

        var data = await pair.Equipment.RequestRowDataAsync(
            new WaferMapDataRequest { MaterialId = "W01" },
            TestContext.Current.CancellationToken);

        // Row 7 used to be left behind: the bare shape was read as one entry however many it held.
        Assert.NotNull(data);
        Assert.Equal([6, 7], data.Rows.Select(row => row.Row));
        Assert.Equal([8, 9], data.Rows[1].Bins.ToArray());
    }

    [Fact(Timeout = 15_000)]
    public async Task Bare_pairs_with_a_descriptor_left_over_are_not_a_map_one_row_short()
    {
        await using var pair = WaferMapPair.Start(answer: _ => Reply(
            14,
            SecsItem.L(
                SecsItem.A("W01"),
                SecsItem.U1(1),
                SecsItem.I2(6, 0, 1),
                SecsItem.B(4, 5),
                SecsItem.I2(7, 0, 1))));

        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(async () => await pair.Equipment.RequestRowDataAsync(
            new WaferMapDataRequest { MaterialId = "W01" },
            TestContext.Current.CancellationToken));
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
            SecsItem.L(SecsItem.U4(17u), SecsItem.U1(1), SecsItem.B(0)),
            SecsItem.L(SecsItem.A("W01"), SecsItem.U1(3), SecsItem.B(0)),
        })
        {
            using var reply = await pair.EquipmentLink.SendAsync(
                new SecsMessage(12, function, replyExpected: true) { Item = body },
                TestContext.Current.CancellationToken);

            Assert.True(reply.Item is { IsList: true, Count: 0 });
        }

        Assert.Empty(store.DataRequests);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(17, "two", null)]
    [InlineData(17, "a word", null)]
    [InlineData(17, "one", WaferMapBinSelection.NonNullOnly)]
    [InlineData(17, "nothing", WaferMapBinSelection.AllCoordinates)]
    [InlineData(17, "left out", WaferMapBinSelection.AllCoordinates)]
    [InlineData(13, "one", WaferMapBinSelection.AllCoordinates)]
    [InlineData(15, "a word", WaferMapBinSelection.AllCoordinates)]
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
    public async Task A_report_whose_numbers_cannot_be_read_is_not_a_confirmation(string shape)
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
                Item = SecsItem.L(SecsItem.B(3), SecsItem.U1()),
            };

            await link.PostAsync(good, TestContext.Current.CancellationToken);
        }

        await WaferMapPair.WaitUntilAsync(
            () => atHost.Any(report => report.Error == WaferMapError.NoCarrierAtLocation)
                && atEquipment.Any(report => report.Error == WaferMapError.NoCarrierAtLocation),
            "the readable reports to arrive");

        // MAPER nought is "map correctly received", and that is what the first used to be raised as.
        Assert.Equal(0, Assert.Single(atHost).Location);
        Assert.Equal(0, Assert.Single(atEquipment).Location);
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
        "a code IDTYP does not have" => SecsItem.U1(3),
        "a number where text goes" => SecsItem.U4(17u),
        "a list" => SecsItem.L(),
        "two characters" => SecsItem.A("FF"),
        "bins no byte holds" => SecsItem.U2(1, 300),
        "a point that is a word" => SecsItem.L(SecsItem.I4(1, 2), SecsItem.A("here")),
        "a point short of an ordinate" => SecsItem.L(SecsItem.I4(1, 2), SecsItem.I4(3)),
        "a point past an int" => SecsItem.L(SecsItem.I4(1, 2), SecsItem.I8(1, 1L << 40)),
        _ => SecsItem.A("lots"),
    };

    private static SecsItem SetupSend(int field, SecsItem value)
    {
        SecsItem[] items =
        [
            SecsItem.A("W01"), SecsItem.U1(1), SecsItem.U1(0), SecsItem.U2(0), SecsItem.U1(0),
            SecsItem.U1(0), SecsItem.L(), SecsItem.A("um"), SecsItem.U2(1), SecsItem.U2(1),
            SecsItem.U2(2), SecsItem.U4(2u), SecsItem.A("."), SecsItem.A("PRD"), SecsItem.U1(0),
        ];

        items[field] = value;

        return SecsItem.L(items);
    }

    private static SecsItem SetupData(int field, SecsItem value)
    {
        SecsItem[] items =
        [
            SecsItem.A("W01"), SecsItem.U1(1), SecsItem.U1(0), SecsItem.U1(0), SecsItem.U1(0),
            SecsItem.L(), SecsItem.A("um"), SecsItem.U2(1), SecsItem.U2(1), SecsItem.U2(2),
            SecsItem.U4(2u), SecsItem.A("PRD"), SecsItem.B(), SecsItem.A("."), SecsItem.U4(4u),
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

        public ValueTask<WaferMapSetupAcknowledgement> SaveSetupAsync(WaferMapSetup setup, CancellationToken cancellationToken)
            => ValueTask.FromResult(WaferMapSetupAcknowledgement.Accepted);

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
            => ValueTask.FromResult(WaferMapDataAcknowledgement.Accepted);

        public ValueTask<WaferMapDataAcknowledgement> SaveArrayDataAsync(WaferMapArrayData data, CancellationToken cancellationToken)
            => ValueTask.FromResult(WaferMapDataAcknowledgement.Accepted);

        public ValueTask<WaferMapDataAcknowledgement> SavePointDataAsync(WaferMapPointData data, CancellationToken cancellationToken)
            => ValueTask.FromResult(WaferMapDataAcknowledgement.Accepted);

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

    // --------------------------------------------------------- the numbers nobody gave

    [Theory(Timeout = 15_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_setup_with_no_rotation_no_axis_and_no_count_sends_none(bool known)
    {
        var setup = new WaferMapSetup
        {
            MaterialId = "W01",
            FlatRotation = known ? (ushort)0 : null,
            ProcessAxis = known ? (byte)0 : null,
            MapLocationCount = known ? 0u : null,
        };

        // S12F1 has the first two and S12F4 the third. A nought is a notch at the bottom, an axis
        // and a map with nothing in it - and the two readers have told them from "not given" since
        // chapter 105, while both writers still sent it for either.
        SecsItem? sent = null;

        await using var pair = WaferMapPair.Start(answer: transaction =>
        {
            sent = SecsItem.Decode(transaction.Message.Item!.ToByteArray());

            return new SecsMessage(12, 2, replyExpected: false) { Item = SecsItem.B(0) };
        });

        await pair.OpenAsync();
        await pair.Equipment.SendSetupAsync(setup, TestContext.Current.CancellationToken);

        Assert.Equal(known ? SecsItem.U2(0) : SecsItem.U2(), sent![3]);
        Assert.Equal(known ? SecsItem.U1(0) : SecsItem.U1(), sent[14]);

        var store = new WaferMapInMemoryStore();
        await store.SaveSetupAsync(setup, TestContext.Current.CancellationToken);

        await using var hosted = WaferMapPair.Start(store);
        await hosted.OpenAsync();

        var asked = await hosted.Equipment.RequestSetupAsync(
            new WaferMapSetupRequest { MaterialId = "W01" },
            TestContext.Current.CancellationToken);

        Assert.Equal(known ? 0u : null, asked!.MapLocationCount);
    }
}
