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

    [Theory(Timeout = 15_000)]
    [InlineData("one past the largest", null, null)]
    [InlineData("a word", null, null)]
    [InlineData("nothing in it", null, null)]
    [InlineData("the largest", 255, uint.MaxValue)]
    [InlineData("nought", 0, 0u)]
    public async Task A_quantity_and_a_time_to_completion_are_themselves_or_not_given(string shape, int? quantity, uint? time)
    {
        // Handed to the caller and neither matched nor ordered here, so one that cannot be read
        // costs the entry that number and nothing else. They used to be 255 and 4294967295, or
        // nought - a location with nothing at it, and material that is done.
        SecsItem Number(ulong largest) => shape switch
        {
            "one past the largest" => SecsItem.U8(largest + 1),
            "a word" => SecsItem.A("many"),
            "nothing in it" => SecsItem.U4(),
            "the largest" => SecsItem.U8(largest),
            _ => SecsItem.U1(0),
        };

        await using var pair = MaterialPair.Start(equipmentAnswer: transaction => new SecsMessage(3, (byte)(transaction.F + 1), replyExpected: false)
        {
            Item = SecsItem.L(SecsItem.L(
                SecsItem.A("LOT-A"),
                SecsItem.U4(1u),
                Number(transaction.F == 1 ? byte.MaxValue : uint.MaxValue))),
        });

        await pair.OpenAsync();

        var status = await pair.Host.RequestStatusAsync(TestContext.Current.CancellationToken);
        var completion = await pair.Host.RequestTimeToCompletionAsync(TestContext.Current.CancellationToken);

        var held = Assert.Single(status);
        Assert.Equal(("LOT-A", 1u), (held.MaterialId, held.Location));
        Assert.Equal((byte?)quantity, held.Quantity);

        var due = Assert.Single(completion);
        Assert.Equal(("LOT-A", 1u), (due.MaterialId, due.Location));
        Assert.Equal(time, due.TimeToCompletion);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_source_that_does_not_know_a_number_sends_none(bool known)
    {
        await using var pair = MaterialPair.Start(asked: new UnsureSource(known));
        await pair.OpenAsync();
        var token = TestContext.Current.CancellationToken;

        using var status = await pair.HostLink.SendAsync(new SecsMessage(3, 1, replyExpected: true), token);
        using var completion = await pair.HostLink.SendAsync(new SecsMessage(3, 3, replyExpected: true), token);

        // A zero-length item of the row's own format, which is how every row here says "none".
        Assert.Equal(known ? SecsItem.B(7) : SecsItem.B(), status.Item![0][2]);
        Assert.Equal(known ? SecsItem.U4(90u) : SecsItem.U4(), completion.Item![0][2]);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("one past the largest", null)]
    [InlineData("a word", null)]
    [InlineData("nothing in it", null)]
    [InlineData("the largest", uint.MaxValue)]
    [InlineData("nought", 0u)]
    public async Task The_code_of_a_transfer_job_is_itself_or_not_given_on_every_row_that_has_one(string shape, uint? expected)
    {
        SecsItem Code() => shape switch
        {
            "one past the largest" => SecsItem.U8(JustTooWide),
            "a word" => SecsItem.A("E-7"),
            "nothing in it" => SecsItem.U4(),
            "the largest" => SecsItem.U8(uint.MaxValue),
            _ => SecsItem.U1(0),
        };

        await using var pair = MaterialPair.Start(equipmentAnswer: transaction => new SecsMessage(4, (byte)(transaction.F + 1), replyExpected: false)
        {
            Item = SecsItem.L(SecsItem.A("OK"), Code(), SecsItem.A("why")),
        });

        await pair.OpenAsync();
        var token = TestContext.Current.CancellationToken;

        // S4F22, a reply, and S4F23, an alert: the reason travels beside a text that still arrives.
        var commanded = await pair.HostJobs.SendCommandAsync("TJ-1", "PAUSE", [], token);
        Assert.Equal(expected, commanded.ErrorCode);
        Assert.Equal("why", commanded.ErrorText);

        MaterialTransferJobAlertEventArgs? alerted = null;
        pair.HostJobs.JobAlerted += (_, args) => alerted = args;

        using (await pair.EquipmentLink.SendAsync(
            new SecsMessage(4, 23, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("TJ-1"), SecsItem.A("JOB-7"), SecsItem.U1(1), Code(), SecsItem.A("why")),
            },
            token))
        {
        }

        Assert.NotNull(alerted);
        Assert.Equal(expected, alerted.ErrorCode);
        Assert.Equal("why", alerted.ErrorText);

        // S4F33, the one handoff step with a code. The step is raised whatever the code is.
        MaterialHandoffLinkEventArgs? verified = null;
        pair.Sender.HandoffLinkReported += (_, args) => verified = args;

        using var step = new SecsMessage(4, 33, replyExpected: false)
        {
            Item = SecsItem.L(SecsItem.A("LINK-1"), SecsItem.B(1), Code(), SecsItem.A("why")),
        };

        await pair.EquipmentLink.PostAsync(step, token);

        await MaterialPair.WaitUntilAsync(() => verified is not null, "the verification to be raised");

        Assert.Equal(expected, verified!.ErrorCode);
        Assert.Equal(MaterialHandoffAcknowledgement.Refused, verified.Acknowledgement);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_machine_with_no_code_to_give_sends_none_and_the_host_reads_none()
    {
        await using var pair = MaterialPair.Start();
        await pair.OpenAsync();

        pair.MachineJobs.AnswerCommand = (_, _, _) => new MaterialTransferJobResult("NO", null, "the arm is parked");

        var result = await pair.HostJobs.SendCommandAsync("TJ-1", "PAUSE", [], TestContext.Current.CancellationToken);

        Assert.Null(result.ErrorCode);
        Assert.Contains("ERRCODE=none", result.ToString(), StringComparison.Ordinal);
        Assert.Contains("ERRCODE=7", new MaterialTransferJobResult("NO", 7, "x").ToString(), StringComparison.Ordinal);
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

    /// <summary>A source that knows where its lot is, and may not know how many or how long.</summary>
    private sealed class UnsureSource(bool known) : IMaterialSource
    {
        public ValueTask<IReadOnlyList<MaterialStatus>> GetStatusAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<MaterialStatus>>(
                [new MaterialStatus { MaterialId = "LOT-A", Location = 1, Quantity = known ? (byte)7 : null }]);

        public ValueTask<IReadOnlyList<MaterialCompletion>> GetTimeToCompletionAsync(CancellationToken cancellationToken)
            => ValueTask.FromResult<IReadOnlyList<MaterialCompletion>>(
                [new MaterialCompletion { MaterialId = "LOT-A", Location = 1, TimeToCompletion = known ? 90u : null }]);

        public ValueTask<MaterialLocation?> FindAsync(string materialId, CancellationToken cancellationToken)
            => ValueTask.FromResult<MaterialLocation?>(null);

        public ValueTask<MaterialAcknowledgement> TransferAsync(MaterialTransfer transfer, CancellationToken cancellationToken)
            => ValueTask.FromResult(MaterialAcknowledgement.Denied);

        public ValueTask<MaterialGrant> InquireMultiBlockAsync(uint dataId, CancellationToken cancellationToken)
            => ValueTask.FromResult(MaterialGrant.Accepted);
    }
}
