// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.Carriers.UnitTests;

/// <summary>
/// A port, a location and a carrier identifier are read as themselves or the body is refused. Each
/// has an absent value that means something - no port, no such carrier, no carrier in particular -
/// and one that could not be read used to be given it.
/// </summary>
public sealed class CarrierNumberTests
{
    // ------------------------------------------------------------------ the equipment

    [Theory(Timeout = 15_000)]
    [InlineData("a port no byte holds")]
    [InlineData("a port that is a word")]
    [InlineData("a port that is a list")]
    [InlineData("a carrier that is a number")]
    [InlineData("a carrier that is a list")]
    public async Task An_action_this_equipment_cannot_read_is_invalid_data_and_nothing_is_done(string shape)
    {
        await using var pair = CarrierPair.Start(configure: WithPort255);
        await pair.OpenAsync();
        var token = TestContext.Current.CancellationToken;

        using var reserve = await pair.HostLink.SendAsync(
            new SecsMessage(3, 17, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A(CarrierActions.ReserveAtPort), Carrier(shape), Port(shape)),
            },
            token);

        var answer = CarrierReplyProbe.ReadAction(reserve);

        // The reason is this end's and not the manager's: "a reservation needs a port" would be
        // telling a host that named one that it had not.
        Assert.Equal(CarrierAcknowledgement.InvalidData, answer.Acknowledgement);
        Assert.Contains("did not carry", answer.ErrorText, StringComparison.Ordinal);

        // And the older way to ask, which has only a yes and a no.
        using var older = await pair.HostLink.SendAsync(
            new SecsMessage(3, 29, replyExpected: true) { Item = SecsItem.L(Carrier(shape), Port(shape)) },
            token);

        Assert.Equal((byte)CarrierRequestAcknowledgement.Denied, older.Item!.FirstValueOrDefault<byte>());

        // Port 255 used to be reserved for a port 300, and port 1 for nobody in particular.
        Assert.Equal(PortReservationState.NotReserved, pair.Manager.FindPort(1)?.ReservationState);
        Assert.Equal(PortReservationState.NotReserved, pair.Manager.FindPort(255)?.ReservationState);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_action_that_needs_no_port_is_not_done_past_one_that_cannot_be_read()
    {
        await using var pair = CarrierPair.Start();
        await pair.OpenAsync();

        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(3, 17, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A(CarrierActions.CarrierNotification), SecsItem.A("CAR-001"), SecsItem.A("dock")),
            },
            TestContext.Current.CancellationToken);

        // Read as no port at all, it was performed - on whatever the host had meant to qualify.
        Assert.Equal(CarrierAcknowledgement.InvalidData, CarrierReplyProbe.ReadAction(reply).Acknowledgement);
        Assert.Null(pair.Manager.FindCarrier("CAR-001"));
    }

    [Fact(Timeout = 15_000)]
    public async Task The_largest_port_is_that_port_and_an_empty_carrier_is_nobody_in_particular()
    {
        await using var pair = CarrierPair.Start(configure: WithPort255);
        await pair.OpenAsync();

        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(3, 17, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A(CarrierActions.ReserveAtPort), SecsItem.A(string.Empty), SecsItem.U4(255u)),
            },
            TestContext.Current.CancellationToken);

        Assert.True(CarrierReplyProbe.ReadAction(reply).IsAccepted);
        Assert.Equal(PortReservationState.Reserved, pair.Manager.FindPort(255)?.ReservationState);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_question_about_a_port_no_byte_holds_is_not_answered_for_port_255()
    {
        await using var pair = CarrierPair.Start(configure: WithPort255);
        await pair.OpenAsync();
        var token = TestContext.Current.CancellationToken;

        pair.Manager.SetTransferState(255, PortTransferState.ReadyToLoad);
        pair.Manager.PlaceCarrier(255, "CAR-255");
        pair.Manager.ReadCarrierId("CAR-255", verified: true);

        using var status = await pair.HostLink.SendAsync(
            new SecsMessage(3, 21, replyExpected: true) { Item = SecsItem.U2(300) },
            token);

        using var label = await pair.HostLink.SendAsync(
            new SecsMessage(3, 25, replyExpected: true) { Item = SecsItem.U2(300) },
            token);

        Assert.True(status.Item is { IsList: true, Count: 0 });
        Assert.Equal((byte)CarrierRequestAcknowledgement.Denied, label.Item!.Items[0].FirstValueOrDefault<byte>());
    }

    // ------------------------------------------------------------------ the host

    [Theory(Timeout = 15_000)]
    [InlineData("a port no byte holds")]
    [InlineData("a port that is a word")]
    [InlineData("a port that is a list")]
    [InlineData("a carrier that is a number")]
    [InlineData("a carrier that is a list")]
    public async Task A_status_this_host_cannot_read_is_not_a_carrier_on_no_port_nor_an_empty_port(string shape)
    {
        await using var pair = CarrierPair.Start(answer: transaction => transaction.F switch
        {
            19 => Reply(20, SecsItem.L(Carrier(shape), Port(shape), SecsItem.A("InAccess"))),
            21 => Reply(22, SecsItem.L(Port(shape), SecsItem.A("ReadyToUnload"), Carrier(shape))),
            _ => null,
        });

        await pair.OpenAsync();
        var token = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.ReadCarrierStatusAsync("CAR-001", token));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.ReadPortStatusAsync(1, token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_port_left_out_of_a_port_status_is_not_port_nought()
    {
        await using var pair = CarrierPair.Start(answer: _ => Reply(
            22,
            SecsItem.L(SecsItem.U1(), SecsItem.A("ReadyToUnload"), SecsItem.A("CAR-001"))));

        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(async () =>
            await pair.Host.ReadPortStatusAsync(1, TestContext.Current.CancellationToken));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a word")]
    [InlineData("past U4")]
    [InlineData("nothing")]
    public async Task A_location_this_host_cannot_read_is_not_a_carrier_the_machine_does_not_have(string shape)
    {
        SecsItem Location() => shape switch
        {
            "a word" => SecsItem.A("shelf"),
            "past U4" => SecsItem.U8((ulong)uint.MaxValue + 1),
            _ => SecsItem.U4(),
        };

        await using var pair = CarrierPair.Start(answer: transaction => transaction.F switch
        {
            23 => Reply(24, SecsItem.L(SecsItem.A("CAR-001"), Location())),
            31 => Reply(32, SecsItem.L(SecsItem.L(Location(), SecsItem.A("ReadyToLoad"), SecsItem.A("CAR-001")))),
            _ => null,
        });

        await pair.OpenAsync();
        var token = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.FindCarrierAsync("CAR-001", token));

        // Shelf nought, it used to be.
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.ReadStorageStatusAsync(token));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a short entry")]
    [InlineData("an entry that is not one")]
    [InlineData("a flat run with a field left over")]
    [InlineData("a carrier that is a number")]
    public async Task Storage_with_an_entry_this_host_cannot_read_is_not_one_shelf_short(string shape)
    {
        SecsItem[] whole = [SecsItem.U4(1u), SecsItem.A("ReadyToLoad"), SecsItem.A("CAR-001")];

        await using var pair = CarrierPair.Start(answer: _ => Reply(32, shape switch
        {
            "a short entry" => SecsItem.L(SecsItem.L(whole), SecsItem.L(SecsItem.U4(2u), SecsItem.A("ReadyToLoad"))),
            "an entry that is not one" => SecsItem.L(SecsItem.L(whole), SecsItem.U4(2u)),
            "a carrier that is a number" => SecsItem.L(
                SecsItem.L(whole),
                SecsItem.L(SecsItem.U4(2u), SecsItem.A("ReadyToLoad"), SecsItem.U4(17u))),
            _ => SecsItem.L([.. whole, SecsItem.U4(2u)]),
        }));

        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(async () =>
            await pair.Host.ReadStorageStatusAsync(TestContext.Current.CancellationToken));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a word")]
    [InlineData("a list")]
    [InlineData("a wider number")]
    [InlineData("a carrier that is a number")]
    public async Task A_slot_map_this_host_cannot_read_is_not_a_map_of_no_slots(string shape)
    {
        await using var pair = CarrierPair.Start(answer: _ => Reply(28, SecsItem.L(
            Carrier(shape),
            shape switch
            {
                "a word" => SecsItem.A("1101"),
                "a list" => SecsItem.L(SecsItem.U1(1), SecsItem.U1(0)),
                "a wider number" => SecsItem.U2(1, 0),
                _ => SecsItem.B(1, 0),
            })));

        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(async () =>
            await pair.Host.ReadSlotMapAsync("CAR-001", TestContext.Current.CancellationToken));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_slot_map_sent_as_U1_is_the_map_and_one_with_no_slots_is_still_a_map()
    {
        var slots = SecsItem.U1(1, 1, 0);

        await using var pair = CarrierPair.Start(answer: _ => Reply(28, SecsItem.L(SecsItem.A("CAR-001"), slots)));
        await pair.OpenAsync();
        var token = TestContext.Current.CancellationToken;

        Assert.Equal([1, 1, 0], (await pair.Host.ReadSlotMapAsync("CAR-001", token))!.Value.ToArray());

        slots = SecsItem.B();

        var empty = await pair.Host.ReadSlotMapAsync("CAR-001", token);

        Assert.True(empty.HasValue);
        Assert.Equal(0, empty.Value.Length);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_slot_map_sent_without_its_carrier_is_still_a_map()
    {
        var token = TestContext.Current.CancellationToken;
        SecsItem slots = SecsItem.B(1, 1, 0);

        await using var pair = CarrierPair.Start(answer: _ => Reply(28, SecsItem.L(SecsItem.A(string.Empty), slots)));
        await pair.OpenAsync();

        Assert.Equal([1, 1, 0], (await pair.Host.ReadSlotMapAsync("CAR-001", token))!.Value.ToArray());

        // Both empty is the machine with nothing to say.
        slots = SecsItem.B();
        Assert.Null(await pair.Host.ReadSlotMapAsync("CAR-001", token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_label_this_host_cannot_read_is_not_a_machine_that_will_not_say()
    {
        await using var pair = CarrierPair.Start(answer: _ => Reply(26, SecsItem.L(SecsItem.B(0), SecsItem.U4(17u))));
        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(async () =>
            await pair.Host.ReadCarrierIdAsync(1, TestContext.Current.CancellationToken));
    }

    // ------------------------------------------------------------------ the pieces

    private static void WithPort255(CarrierManager manager)
    {
        manager.AddPort(255);
        manager.SetServiceStatus(255, inService: true);
    }

    private static SecsMessage Reply(byte function, SecsItem body)
        => new(3, function, replyExpected: false) { Item = body };

    private static SecsItem Port(string shape) => shape switch
    {
        "a port no byte holds" => SecsItem.U2(300),
        "a port that is a word" => SecsItem.A("dock"),
        "a port that is a list" => SecsItem.L(),
        _ => SecsItem.U1(1),
    };

    private static SecsItem Carrier(string shape) => shape switch
    {
        "a carrier that is a number" => SecsItem.U4(17u),
        "a carrier that is a list" => SecsItem.L(),
        _ => SecsItem.A("CAR-001"),
    };

    // ------------------------------------------------------------ the code that is reported

    [Theory(Timeout = 15_000)]
    [InlineData("one past the largest", null)]
    [InlineData("a word", null)]
    [InlineData("nothing in it", null)]
    [InlineData("the largest", uint.MaxValue)]
    [InlineData("nought", 0u)]
    public async Task The_code_of_a_refused_action_is_itself_or_not_given_nested_or_flat(string shape, uint? expected)
    {
        SecsItem Number() => shape switch
        {
            "one past the largest" => SecsItem.U8((ulong)uint.MaxValue + 1),
            "a word" => SecsItem.A("four"),
            "nothing in it" => SecsItem.U4(),
            "the largest" => SecsItem.U8(uint.MaxValue),
            _ => SecsItem.U1(0),
        };

        var nested = false;

        await using var pair = CarrierPair.Start(answer: _ => new SecsMessage(3, 18, replyExpected: false)
        {
            Item = nested
                ? SecsItem.L(SecsItem.U1(2), SecsItem.L(SecsItem.L(Number(), SecsItem.A("why"))))
                : SecsItem.L(SecsItem.U1(2), Number(), SecsItem.A("why")),
        });

        await pair.OpenAsync();

        foreach (var shaped in (bool[])[false, true])
        {
            nested = shaped;

            var result = await pair.Host.ProceedWithCarrierAsync("CAR-001", TestContext.Current.CancellationToken);

            // Zero is documented as an acceptance, and it is what a code this end could not read
            // used to be - beside a CAACK that refused.
            Assert.False(result.IsAccepted);
            Assert.Equal(expected, result.ErrorCode);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task An_error_list_gives_its_first_code_that_is_not_nought()
    {
        await using var pair = CarrierPair.Start(answer: _ => new SecsMessage(3, 18, replyExpected: false)
        {
            Item = SecsItem.L(
                SecsItem.U1(2),
                SecsItem.L(
                    SecsItem.L(SecsItem.A("?"), SecsItem.A("unreadable")),
                    SecsItem.L(SecsItem.U4(0u), SecsItem.A("none")),
                    SecsItem.L(SecsItem.U4(9u), SecsItem.A("nine")),
                    SecsItem.L(SecsItem.U4(10u), SecsItem.A("ten")))),
        });

        await pair.OpenAsync();

        Assert.Equal(9u, (await pair.Host.ProceedWithCarrierAsync("CAR-001", TestContext.Current.CancellationToken)).ErrorCode);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_acceptance_carries_nought()
    {
        await using var pair = CarrierPair.Start();
        await pair.OpenAsync();

        using var primary = new SecsMessage(3, 17, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.A(CarrierActions.CarrierNotification), SecsItem.A("CAR-001"), SecsItem.U1()),
        };

        using var reply = await pair.HostLink.SendAsync(primary, TestContext.Current.CancellationToken);

        Assert.Equal((byte)CarrierAcknowledgement.Accepted, reply.Item![0].FirstValueOrDefault<byte>());
        Assert.Equal(SecsItem.U4(0u), reply.Item[1]);
    }
}
