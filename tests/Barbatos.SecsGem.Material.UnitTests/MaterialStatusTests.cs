// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using static Barbatos.SecsGem.Material.UnitTests.MaterialPair;

namespace Barbatos.SecsGem.Material.UnitTests;

/// <summary>Stream 3 up to S3F16, at both ends.</summary>
public sealed class MaterialStatusTests
{
    [Fact(Timeout = 15_000)]
    public async Task A_host_is_told_what_is_held_where_and_how_long_it_needs()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync();

        pair.Source.Format = MaterialFormat.Cassettes;
        Assert.True(pair.Source.Load(12, "LOT-2", 25));
        Assert.True(pair.Source.Load(0, "LOT-1", 0, timeToCompletion: 90_000));
        Assert.False(pair.Source.Load(12, "LOT-3"));

        var status = await pair.Host.RequestStatusAsync(token);

        Assert.Equal(MaterialFormat.Cassettes, status.Format);
        Assert.Empty(status.Units);
        Assert.Equal(
            [((byte)0, (byte?)0, "LOT-1"), ((byte)12, (byte?)25, "LOT-2")],
            status.Material.Select(static one => (one.Location, one.Quantity, one.MaterialId)));

        var completion = await pair.Host.RequestTimeToCompletionAsync(token);

        Assert.Equal(MaterialFormat.Cassettes, completion.Format);

        var remaining = Assert.Single(completion.Material);
        Assert.Equal((90_000u, (byte?)0, "LOT-1"), (remaining.TimeToCompletion!.Value, remaining.Quantity, remaining.MaterialId));
    }

    [Fact(Timeout = 15_000)]
    public async Task Units_the_table_does_not_have_are_said_in_words()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync();
        pair.Source.Units = "trays";

        var status = await pair.Host.RequestStatusAsync(token);
        var completion = await pair.Host.RequestTimeToCompletionAsync(token);

        Assert.Equal((null, "trays"), (status.Format, status.Units));
        Assert.Equal((null, "trays"), (completion.Format, completion.Units));
        Assert.Empty(status.Material);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_code_that_is_reserved_is_other_and_nought_says_nothing()
    {
        var token = TestContext.Current.CancellationToken;
        byte code = 63;
        await using var pair = await OpenAsync(reply: () => SecsItem.L(SecsItem.B(code), SecsItem.L()));

        Assert.Equal(MaterialFormat.Other, (await pair.Host.RequestStatusAsync(token)).Format);

        code = 0;
        Assert.Null((await pair.Host.RequestStatusAsync(token)).Format);
    }

    [Fact(Timeout = 15_000)]
    public async Task What_could_not_be_counted_is_null_and_what_could_not_be_named_refuses_the_listing()
    {
        var token = TestContext.Current.CancellationToken;
        var entry = () => SecsItem.L(SecsItem.B(4), SecsItem.L(), SecsItem.A("LOT-1"));
        await using var pair = await OpenAsync(reply: () => SecsItem.L(SecsItem.B(1), SecsItem.L(entry())));

        Assert.Null(Assert.Single((await pair.Host.RequestStatusAsync(token)).Material).Quantity);

        entry = static () => SecsItem.L(SecsItem.A("soon"), SecsItem.B(), SecsItem.A("LOT-1"));
        var remaining = Assert.Single((await pair.Host.RequestTimeToCompletionAsync(token)).Material);
        Assert.Null(remaining.TimeToCompletion);
        Assert.Null(remaining.Quantity);

        // The place, then the name.
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.RequestStatusAsync(token));
        entry = static () => SecsItem.L(SecsItem.B(4), SecsItem.B(1), SecsItem.U4(7));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.RequestStatusAsync(token));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.RequestTimeToCompletionAsync(token));
        entry = static () => SecsItem.L(SecsItem.B(4), SecsItem.B(1));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.RequestStatusAsync(token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_listing_that_is_something_else_is_not_an_empty_machine()
    {
        var token = TestContext.Current.CancellationToken;
        SecsItem?[] replies =
        [
            null,
            SecsItem.L(),
            SecsItem.B(1),
            SecsItem.L(SecsItem.B(1), SecsItem.B()),
            SecsItem.L(SecsItem.L(), SecsItem.L()),
        ];
        var next = 0;
        await using var pair = await OpenAsync(reply: () => replies[next++]);

        for (var i = 0; i < replies.Length; i++)
        {
            await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.RequestStatusAsync(token));
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_names_what_is_at_a_port()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync();

        Assert.Equal(MaterialIdAcknowledgement.InvalidPort, await pair.Host.SendMaterialIdAsync(1, "LOT-1", token));

        pair.Source.AddPort(1, 11);
        Assert.Equal(MaterialIdAcknowledgement.MaterialNotPresent, await pair.Host.SendMaterialIdAsync(1, "LOT-1", token));

        pair.Source.Load(11, string.Empty, 25);
        Assert.Equal(MaterialIdAcknowledgement.Accepted, await pair.Host.SendMaterialIdAsync(1, "LOT-1", token));
        Assert.Equal(("LOT-1", (byte?)25), (pair.Source.Find(11)!.MaterialId, pair.Source.Find(11)!.Quantity));

        // Empty says that there is none.
        Assert.Equal(MaterialIdAcknowledgement.Accepted, await pair.Host.SendMaterialIdAsync(1, string.Empty, token));
        Assert.Empty(pair.Source.Find(11)!.MaterialId);

        Assert.True(pair.Source.Unload(11));
        Assert.False(pair.Source.Unload(11));
        Assert.Equal(0, pair.Source.Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_name_that_could_not_be_read_does_not_take_away_the_one_there_was()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync();
        pair.Source.AddPort(1, 11);
        pair.Source.Load(11, "LOT-1");

        foreach (var body in (SecsItem?[])[null, SecsItem.L(SecsItem.U1(1), SecsItem.U4(9)), SecsItem.L(SecsItem.U2(257), SecsItem.A("X"))])
        {
            using var reply = await AskAsync(pair.HostLink, 3, 13, body, token);
            Assert.Equal((byte)MaterialIdAcknowledgement.InvalidPort, reply.Item!.FirstValueOrDefault<byte>());
        }

        Assert.Equal("LOT-1", pair.Source.Find(11)!.MaterialId);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_long_message_is_asked_about_by_its_number_and_its_length()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new AskedSource();
        await using var pair = await OpenAsync(source);

        Assert.Equal(MaterialGrant.Busy, await pair.Host.InquireMultiBlockAsync(5, 9000, token));
        Assert.Equal((5u, 9000u), source.Asked);

        using (var tooLong = await AskAsync(pair.HostLink, 3, 15, SecsItem.L(SecsItem.U4(6), SecsItem.U8(1UL << 32)), token))
        {
            Assert.Equal((byte)MaterialGrant.NoSpace, tooLong.Item!.FirstValueOrDefault<byte>());
        }

        using (var unread = await AskAsync(pair.HostLink, 3, 15, SecsItem.L(SecsItem.A("six"), SecsItem.U4(1)), token))
        {
            Assert.Equal((byte)MaterialGrant.DuplicateDataId, unread.Item!.FirstValueOrDefault<byte>());
        }

        Assert.Equal((5u, 9000u), source.Asked);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_machine_reports_what_turned_up_and_what_went_missing()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync();
        List<string> told = [];
        pair.Host.MaterialFound += (_, e) => told.Add($"found {e.Material.Quantity} {e.Material.Format}{e.Material.Units}");
        pair.Host.MaterialLost += (_, e) =>
        {
            told.Add($"lost {e.Material.Quantity} {e.Material.Format}{e.Material.Units} {e.Material.MaterialId}");
            e.Acknowledgement = MaterialAcknowledgement.Denied;
        };
        pair.Host.MaterialEquated += (_, e) => told.Add($"{e.MaterialId} is {e.EquivalentMaterialId}");

        Assert.Equal(MaterialAcknowledgement.Accepted, await pair.Equipment.ReportFoundAsync(new MaterialCount { Format = MaterialFormat.Wafers, Quantity = 2 }, token));
        Assert.Equal(MaterialAcknowledgement.Denied, await pair.Equipment.ReportLostAsync(new MaterialCount { Units = "trays", Quantity = 1, MaterialId = "T-1" }, token));
        Assert.Equal(MaterialAcknowledgement.Accepted, await pair.Equipment.EquateAsync("LOT-1", "LOT-1A", token));

        Assert.Equal(["found 2 Wafers", "lost 1 trays T-1", "LOT-1 is LOT-1A"], told);

        await Assert.ThrowsAsync<ArgumentException>(async () => await pair.Equipment.ReportFoundAsync(new MaterialCount { MaterialId = "T-1" }, token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_report_the_host_cannot_read_is_refused_and_raises_nothing()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync();
        List<string> told = [];
        pair.Host.MaterialFound += (_, e) => told.Add($"found {e.Material.Quantity?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "some"}");
        pair.Host.MaterialLost += (_, _) => told.Add("lost");
        pair.Host.MaterialEquated += (_, _) => told.Add("equated");

        foreach (var (function, body) in ((byte, SecsItem?)[])
            [
                (5, null),
                (5, SecsItem.L(SecsItem.B(1), SecsItem.A("two"))),
                (5, SecsItem.L(SecsItem.F4(1), SecsItem.B(1))),
                (7, SecsItem.L(SecsItem.B(1), SecsItem.B(1), SecsItem.U4(7))),
                (7, SecsItem.L(SecsItem.B(1), SecsItem.B(1))),
                (9, SecsItem.L(SecsItem.A("LOT-1"), SecsItem.L())),
                (9, SecsItem.A("LOT-1")),
            ])
        {
            using var reply = await AskAsync(pair.MachineLink, 3, function, body, token);
            Assert.Equal((byte)MaterialAcknowledgement.Denied, reply.Item!.FirstValueOrDefault<byte>());
        }

        Assert.Empty(told);

        using var ungiven = await AskAsync(pair.MachineLink, 3, 5, SecsItem.L(SecsItem.B(1), SecsItem.B()), token);
        Assert.Equal(["found some"], told);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_machine_asks_what_is_at_its_port()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync();

        Assert.Equal(MaterialIdRequestAcknowledgement.Rejected, (await pair.Equipment.RequestMaterialIdAsync(1, token)).Acknowledgement);

        pair.Host.AnswerMaterialIdRequest = static port => new MaterialIdAnswer
        {
            Acknowledgement = port switch
            {
                1 => MaterialIdRequestAcknowledgement.Accepted,
                2 => MaterialIdRequestAcknowledgement.WillBeSent,
                _ => MaterialIdRequestAcknowledgement.Rejected,
            },
            MaterialId = "LOT-1",
        };

        Assert.Equal("LOT-1", (await pair.Equipment.RequestMaterialIdAsync(1, token)).MaterialId);

        // A name beside an answer that is not a yes would mean nothing, so it is not sent.
        var later = await pair.Equipment.RequestMaterialIdAsync(2, token);
        Assert.Equal((MaterialIdRequestAcknowledgement.WillBeSent, string.Empty), (later.Acknowledgement, later.MaterialId));

        using (var sent = await AskAsync(pair.MachineLink, 3, 11, SecsItem.U1(2), token))
        {
            Assert.Equal(0, sent.Item!.Items[2].Count);
        }

        using var unread = await AskAsync(pair.MachineLink, 3, 11, SecsItem.U2(257), token);
        Assert.Equal((byte)MaterialIdRequestAcknowledgement.Rejected, unread.Item!.Items[1].FirstValueOrDefault<byte>());
        Assert.Equal(0, unread.Item.Items[0].Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_answer_about_another_port_or_without_a_name_is_not_one()
    {
        var token = TestContext.Current.CancellationToken;
        var reply = static () => SecsItem.L(SecsItem.U1(2), SecsItem.B(0), SecsItem.A("LOT-1"));
        await using var pair = await OpenAsync(reply: () => reply());

        await Assert.ThrowsAsync<SecsException>(async () => await pair.Equipment.RequestMaterialIdAsync(1, token));
        reply = static () => SecsItem.L(SecsItem.U1(1), SecsItem.B(0), SecsItem.U4(7));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Equipment.RequestMaterialIdAsync(1, token));
        reply = static () => SecsItem.L(SecsItem.U1(1), SecsItem.A("yes"), SecsItem.A("LOT-1"));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Equipment.RequestMaterialIdAsync(1, token));

        // What stands in the name's place of a refusal is nobody's name, whatever it is.
        reply = static () => SecsItem.L(SecsItem.B(1), SecsItem.B(200), SecsItem.U4(7));
        var refused = await pair.Equipment.RequestMaterialIdAsync(1, token);
        Assert.Equal((MaterialIdRequestAcknowledgement.Other, string.Empty), (refused.Acknowledgement, refused.MaterialId));

        reply = static () => SecsItem.L(SecsItem.B(1), SecsItem.B(1), SecsItem.A("LOT-1"));
        Assert.Empty((await pair.Equipment.RequestMaterialIdAsync(1, token)).MaterialId);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_code_past_the_table_is_the_last_one_and_no_code_is_not_a_yes()
    {
        var token = TestContext.Current.CancellationToken;
        var reply = static () => SecsItem.B(63);
        await using var pair = await OpenAsync(reply: () => reply());

        Assert.Equal(MaterialAcknowledgement.Denied, await pair.Equipment.EquateAsync("A", "B", token));
        Assert.Equal(MaterialIdAcknowledgement.Other, await pair.Host.SendMaterialIdAsync(1, "A", token));
        Assert.Equal(MaterialGrant.Other, await pair.Host.InquireMultiBlockAsync(1, 1, token));
        Assert.Equal(MaterialGrant.Other, await pair.HostJobs.InquireMultiBlockAsync(1, 1, token));
        Assert.Equal(MaterialSendAcknowledgement.Other, await pair.HostHandoff.OfferAsync(1, "A", token));
        Assert.Equal(MaterialReceiveAcknowledgement.Other, await pair.HostHandoff.RequestMaterialAsync(1, "A", token));

        reply = static () => SecsItem.B();
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Equipment.EquateAsync("A", "B", token));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.SendMaterialIdAsync(1, "A", token));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.HostHandoff.OfferAsync(1, "A", token));
    }

    private sealed class AskedSource : IMaterialSource
    {
        public (uint DataId, uint Length) Asked { get; private set; }

        public ValueTask<MaterialStatus> GetStatusAsync(CancellationToken cancellationToken) => new(new MaterialStatus());

        public ValueTask<MaterialCompletion> GetTimeToCompletionAsync(CancellationToken cancellationToken) => new(new MaterialCompletion());

        public ValueTask<MaterialIdAcknowledgement> AcceptMaterialIdAsync(byte portId, string materialId, CancellationToken cancellationToken)
            => new(MaterialIdAcknowledgement.Accepted);

        public ValueTask<MaterialGrant> InquireMultiBlockAsync(uint dataId, uint length, CancellationToken cancellationToken)
        {
            Asked = (dataId, length);

            return new(MaterialGrant.Busy);
        }
    }
}
