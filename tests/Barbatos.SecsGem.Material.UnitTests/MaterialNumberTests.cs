// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Material.UnitTests;

/// <summary>
/// Stream 3's locations, its status and its <c>DATAID</c> are matched numbers: each is read as
/// itself or the row refuses, where one no <c>U4</c> holds used to be clamped onto 4294967295 -
/// material somewhere it never was - and one that was text or a list read as location nought.
/// </summary>
/// <remarks>
/// <c>MaterialCodec</c>'s clamp was the sentence every other codec in this repository copied:
/// "dropping the message would hide which material the bug is about". The clamp did not hide the
/// material; it moved it.
/// </remarks>
public sealed class MaterialNumberTests
{
    private const ulong JustTooWide = (ulong)uint.MaxValue + 1;

    // ------------------------------------------------------------------ the equipment

    [Theory(Timeout = 15_000)]
    [InlineData("a destination no U4 holds")]
    [InlineData("a destination that is a word")]
    [InlineData("a destination that is a list")]
    public async Task A_transfer_to_a_destination_this_end_cannot_read_is_refused_and_nothing_moves(string shape)
    {
        var source = new MaterialInMemorySource();
        source.Load("LOT-A", 1);

        await using var pair = MaterialPair.Start(source);
        await pair.OpenAsync();

        using var reply = await pair.HostLink.SendAsync(
            Transfer(shape switch
            {
                "a destination no U4 holds" => SecsItem.U8(JustTooWide),
                "a destination that is a word" => SecsItem.A("dock"),
                _ => SecsItem.L(),
            }),
            TestContext.Current.CancellationToken);

        // ACKC3 1, and the lot is where it was. Clamped, it was moved to 4294967295; read as
        // nought, onto location nought.
        Assert.Equal((byte)MaterialAcknowledgement.Denied, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(1u, (await source.FindAsync("LOT-A", TestContext.Current.CancellationToken))!.Location);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_transfer_to_the_largest_destination_a_U4_holds_moves_the_material_there()
    {
        var source = new MaterialInMemorySource();
        source.Load("LOT-A", 1);

        await using var pair = MaterialPair.Start(source);
        await pair.OpenAsync();

        using var reply = await pair.HostLink.SendAsync(Transfer(SecsItem.U8(uint.MaxValue)), TestContext.Current.CancellationToken);

        Assert.Equal((byte)MaterialAcknowledgement.Accepted, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(uint.MaxValue, (await source.FindAsync("LOT-A", TestContext.Current.CancellationToken))!.Location);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(JustTooWide, (byte)MaterialGrant.DuplicateOrInvalid)]
    [InlineData((ulong)uint.MaxValue, (byte)MaterialGrant.Accepted)]
    public async Task A_multi_block_inquire_reads_its_DATAID_as_itself(ulong dataId, byte grant)
    {
        await using var pair = MaterialPair.Start();
        await pair.OpenAsync();

        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(3, 15, replyExpected: true) { Item = SecsItem.U8(dataId) },
            TestContext.Current.CancellationToken);

        // The source grants everything; a DATAID no U4 holds used to reach it as 4294967295 and
        // be granted under another message's number.
        Assert.Equal(grant, reply.Item!.FirstValueOrDefault<byte>());
    }

    // ------------------------------------------------------------------ the host's events

    [Theory(Timeout = 15_000)]
    [InlineData(5, "a location no U4 holds")]
    [InlineData(5, "a location that is a word")]
    [InlineData(7, "a location no U4 holds")]
    [InlineData(13, "a location no U4 holds")]
    [InlineData(13, "a status no byte holds")]
    [InlineData(13, "a status that is a list")]
    [InlineData(35, "a location no U4 holds")]
    [InlineData(35, "a destination no U4 holds")]
    public async Task A_report_this_host_cannot_read_is_refused_and_raised_to_nobody(byte function, string shape)
    {
        await using var pair = MaterialPair.Start();
        await pair.OpenAsync();

        var raised = Watch(pair.Host);

        using var reply = await pair.EquipmentLink.SendAsync(Report(function, shape), TestContext.Current.CancellationToken);

        Assert.Equal((byte)MaterialAcknowledgement.Denied, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Empty(raised);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(5)]
    [InlineData(7)]
    [InlineData(13)]
    [InlineData(35)]
    public async Task A_report_at_the_largest_numbers_its_fields_hold_is_raised_as_itself(byte function)
    {
        await using var pair = MaterialPair.Start();
        await pair.OpenAsync();

        var raised = Watch(pair.Host);

        using var reply = await pair.EquipmentLink.SendAsync(Report(function, "the boundary"), TestContext.Current.CancellationToken);

        Assert.Equal((byte)MaterialAcknowledgement.Accepted, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(uint.MaxValue, Assert.Single(raised));
    }

    // ------------------------------------------------------------------ the host's replies

    [Theory(Timeout = 15_000)]
    [InlineData(2, "a location no U4 holds")]
    [InlineData(2, "a location that is a word")]
    [InlineData(2, "a flat run with a field left over")]
    [InlineData(4, "a location no U4 holds")]
    [InlineData(4, "an entry short of its fields")]
    [InlineData(10, "a location no U4 holds")]
    public async Task A_reply_with_a_location_or_an_entry_this_host_cannot_read_is_no_answer(byte function, string shape)
    {
        var location = shape switch
        {
            "a location no U4 holds" => SecsItem.U8(JustTooWide),
            "a location that is a word" => SecsItem.A("dock"),
            _ => SecsItem.U4(1u),
        };

        await using var pair = MaterialPair.Start(equipmentAnswer: _ => new SecsMessage(3, function, replyExpected: false)
        {
            Item = function == 10
                ? SecsItem.L(SecsItem.A("LOT-A"), location)
                : shape switch
                {
                    "a flat run with a field left over" => SecsItem.L(
                        SecsItem.A("LOT-A"), SecsItem.U4(1u), SecsItem.B(1), SecsItem.A("LOT-B")),
                    "an entry short of its fields" => SecsItem.L(
                        SecsItem.L(SecsItem.A("LOT-A"), SecsItem.U4(1u), SecsItem.U4(30u)),
                        SecsItem.L(SecsItem.A("LOT-B"), SecsItem.U4(2u))),
                    _ => SecsItem.L(
                        SecsItem.L(SecsItem.A("LOT-A"), SecsItem.U4(1u), SecsItem.B(1)),
                        SecsItem.L(SecsItem.A("LOT-B"), location, SecsItem.B(1))),
                },
        });

        await pair.OpenAsync();

        // A list of n is n, or no answer: each used to come back one lot short, or with LOT-B at
        // 4294967295 or at nought - a machine holding its material somewhere it is not.
        await Assert.ThrowsAsync<SecsException>(() => Ask(pair, function, TestContext.Current.CancellationToken));
    }

    [Theory(Timeout = 15_000)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(10)]
    public async Task A_reply_at_the_largest_location_a_U4_holds_is_read_as_itself(byte function)
    {
        await using var pair = MaterialPair.Start(equipmentAnswer: _ => new SecsMessage(3, function, replyExpected: false)
        {
            Item = function == 10
                ? SecsItem.L(SecsItem.A("LOT-A"), SecsItem.U8(uint.MaxValue))
                : SecsItem.L(SecsItem.L(SecsItem.A("LOT-A"), SecsItem.U8(uint.MaxValue), SecsItem.U1(1))),
        });

        await pair.OpenAsync();

        Assert.Equal(uint.MaxValue, await Ask(pair, function, TestContext.Current.CancellationToken));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_quantity_and_a_time_to_completion_are_still_clamped_because_they_are_only_reported()
    {
        // The two numbers left as they were, on purpose: QUA and TTC are handed to the caller and
        // neither matched nor ordered here, and their properties cannot say "unreadable". Putting
        // that right is a change to a public type, for the chapter that decides every reported
        // number at once - this pins where they stand until then.
        await using var pair = MaterialPair.Start(equipmentAnswer: transaction => new SecsMessage(3, (byte)(transaction.F + 1), replyExpected: false)
        {
            Item = transaction.F == 1
                ? SecsItem.L(SecsItem.L(SecsItem.A("LOT-A"), SecsItem.U4(1u), SecsItem.U2(300)))
                : SecsItem.L(SecsItem.L(SecsItem.A("LOT-A"), SecsItem.U4(1u), SecsItem.U8(JustTooWide))),
        });

        await pair.OpenAsync();

        var status = await pair.Host.RequestStatusAsync(TestContext.Current.CancellationToken);
        var completion = await pair.Host.RequestTimeToCompletionAsync(TestContext.Current.CancellationToken);

        Assert.Equal(byte.MaxValue, Assert.Single(status).Quantity);
        Assert.Equal(uint.MaxValue, Assert.Single(completion).TimeToCompletion);
    }

    // ------------------------------------------------------------------ the pieces

    private static SecsMessage Transfer(SecsItem destination) => new(3, 11, replyExpected: true)
    {
        Name = "MaterialTransferRequest",
        Item = SecsItem.L(SecsItem.A("LOT-A"), destination),
    };

    private static SecsMessage Report(byte function, string shape)
    {
        var wide = SecsItem.U8(JustTooWide);
        var boundary = SecsItem.U8(uint.MaxValue);
        var location = shape switch
        {
            "a location no U4 holds" => wide,
            "a location that is a word" => SecsItem.A("dock"),
            "the boundary" => boundary,
            _ => SecsItem.U4(1u),
        };

        return new SecsMessage(3, function, replyExpected: true)
        {
            Item = function switch
            {
                5 or 7 => SecsItem.L(SecsItem.A("LOT-A"), location),
                13 => SecsItem.L(
                    SecsItem.A("LOT-A"),
                    location,
                    shape switch
                    {
                        "a status no byte holds" => SecsItem.U2(256),
                        "a status that is a list" => SecsItem.L(),
                        _ => SecsItem.B(2),
                    }),
                _ => SecsItem.L(
                    SecsItem.A("LOT-A"),
                    shape == "the boundary" ? SecsItem.U4(1u) : location,
                    shape switch
                    {
                        "a destination no U4 holds" => wide,
                        "the boundary" => boundary,
                        _ => SecsItem.U4(2u),
                    }),
            },
        };
    }

    /// <summary>Records the number each of the host's four events carried that the boundary test reads.</summary>
    private static List<uint> Watch(MaterialHost host)
    {
        List<uint> raised = [];

        host.MaterialFound += (_, args) => raised.Add(args.Material.Location);
        host.MaterialLost += (_, args) => raised.Add(args.Material.Location);
        host.MaterialStatusChanged += (_, args) => raised.Add(args.Change.Location);
        host.MaterialMoved += (_, args) => raised.Add(args.Movement.Destination);

        return raised;
    }

    private static async Task<uint> Ask(MaterialPair pair, byte function, CancellationToken token)
    {
        switch (function)
        {
            case 2:
                return (await pair.Host.RequestStatusAsync(token))[^1].Location;
            case 4:
                return (await pair.Host.RequestTimeToCompletionAsync(token))[^1].Location;
            default:
                return (await pair.Host.FindMaterialAsync("LOT-A", token))!.Location;
        }
    }
}
