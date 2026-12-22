// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Material.UnitTests;

/// <summary>A name that is there and is not text is refused, not read as material without one.</summary>
/// <remarks>
/// An empty <c>MID</c> is what a machine writes for a wafer it has not identified, so a <c>MID</c>
/// sent as a number used to be moved, reported lost or handed over as that wafer.
/// </remarks>
public sealed class MaterialNameFieldTests
{
    private const string Link = "LINK-1";

    private static SecsItem Shape(string shape) => shape switch
    {
        "a number" => SecsItem.U4(7),
        "a list" => SecsItem.L(SecsItem.A("LOT-A")),
        _ => SecsItem.A("LOT-A"),
    };

    // ------------------------------------------------------------------ stream 3

    [Theory(Timeout = 15_000)]
    [InlineData("a number")]
    [InlineData("a list")]
    public async Task A_transfer_of_material_this_end_cannot_name_moves_nothing(string shape)
    {
        var token = TestContext.Current.CancellationToken;
        var source = new MaterialInMemorySource();
        source.Load(string.Empty, 1);

        await using var pair = MaterialPair.Start(source);
        await pair.OpenAsync();

        async Task<byte> MoveAsync(SecsItem material)
        {
            using var primary = new SecsMessage(3, 11, replyExpected: true) { Item = SecsItem.L(material, SecsItem.U4(9u)) };
            using var reply = await pair.HostLink.SendAsync(primary, token);

            return reply.Item!.FirstValueOrDefault<byte>();
        }

        Assert.Equal((byte)MaterialAcknowledgement.Denied, await MoveAsync(Shape(shape)));
        Assert.Equal(1u, (await source.FindAsync(string.Empty, token))!.Location);

        // The one nobody has identified, asked for as itself.
        Assert.Equal((byte)MaterialAcknowledgement.Accepted, await MoveAsync(SecsItem.A(string.Empty)));
        Assert.Equal(9u, (await source.FindAsync(string.Empty, token))!.Location);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(5)]
    [InlineData(7)]
    [InlineData(13)]
    [InlineData(35)]
    public async Task A_report_about_material_this_host_cannot_name_is_refused_and_raised_to_nobody(byte function)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = MaterialPair.Start();
        await pair.OpenAsync();

        List<string> raised = [];
        pair.Host.MaterialFound += (_, args) => raised.Add(args.Material.MaterialId);
        pair.Host.MaterialLost += (_, args) => raised.Add(args.Material.MaterialId);
        pair.Host.MaterialStatusChanged += (_, args) => raised.Add(args.Change.MaterialId);
        pair.Host.MaterialMoved += (_, args) => raised.Add(args.Movement.MaterialId);

        async Task<byte> ReportAsync(SecsItem material)
        {
            using var primary = new SecsMessage(3, function, replyExpected: true)
            {
                Item = SecsItem.L(material, SecsItem.U4(1u), function == 35 ? SecsItem.U4(2u) : SecsItem.B(2)),
            };

            using var reply = await pair.EquipmentLink.SendAsync(primary, token);

            return reply.Item!.FirstValueOrDefault<byte>();
        }

        Assert.Equal((byte)MaterialAcknowledgement.Denied, await ReportAsync(Shape("a number")));
        Assert.Equal((byte)MaterialAcknowledgement.Denied, await ReportAsync(Shape("a list")));
        Assert.Empty(raised);

        Assert.Equal((byte)MaterialAcknowledgement.Accepted, await ReportAsync(SecsItem.L()));
        Assert.Equal((byte)MaterialAcknowledgement.Accepted, await ReportAsync(SecsItem.A("LOT-A")));
        Assert.Equal([string.Empty, "LOT-A"], raised);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(10)]
    public async Task A_reply_naming_material_this_host_cannot_read_is_no_answer(byte function)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = MaterialPair.Start(equipmentAnswer: _ => new SecsMessage(3, function, replyExpected: false)
        {
            Item = function == 10
                ? SecsItem.L(SecsItem.U4(7), SecsItem.U4(1u))
                : SecsItem.L(
                    SecsItem.L(SecsItem.A("LOT-A"), SecsItem.U4(1u), SecsItem.U1(1)),
                    SecsItem.L(SecsItem.U4(7), SecsItem.U4(2u), SecsItem.U1(1))),
        });

        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(async () =>
        {
            switch (function)
            {
                case 2:
                    await pair.Host.RequestStatusAsync(token);
                    break;
                case 4:
                    await pair.Host.RequestTimeToCompletionAsync(token);
                    break;
                default:
                    await pair.Host.FindMaterialAsync("LOT-A", token);
                    break;
            }
        });
    }

    // ------------------------------------------------------------------ stream 4

    [Theory(Timeout = 15_000)]
    [InlineData(1, (byte)MaterialSendAcknowledgement.InvalidPort)]
    [InlineData(17, (byte)MaterialReceiveAcknowledgement.Denied)]
    public async Task An_offer_of_material_this_end_cannot_name_is_refused_without_asking(byte function, byte code)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = MaterialPair.Start();
        await pair.OpenAsync();

        List<string> asked = [];
        pair.Receiver.AnswerOffer = (_, material) => { asked.Add(material); return MaterialSendAcknowledgement.WillAccept; };
        pair.Receiver.AnswerRequest = (_, material) => { asked.Add(material); return MaterialReceiveAcknowledgement.Granted; };

        async Task<byte> OfferAsync(SecsItem body)
        {
            using var primary = new SecsMessage(4, function, replyExpected: true) { Item = body };
            using var reply = await pair.HostLink.SendAsync(primary, token);

            return reply.Item!.FirstValueOrDefault<byte>();
        }

        Assert.Equal(code, await OfferAsync(SecsItem.L(SecsItem.U1(1), Shape("a number"))));
        Assert.Equal(code, await OfferAsync(SecsItem.L(SecsItem.U1(1), Shape("a list"))));
        Assert.Empty(asked);

        // A port and no material, whichever way it is written, still says which interlock.
        Assert.Equal(0, await OfferAsync(SecsItem.L(SecsItem.U1(1), SecsItem.A(string.Empty))));
        Assert.Equal(0, await OfferAsync(SecsItem.L(SecsItem.U1(1))));
        Assert.Equal(0, await OfferAsync(SecsItem.L(SecsItem.U1(1), SecsItem.A("LOT-A"))));
        Assert.Equal([string.Empty, string.Empty, "LOT-A"], asked);
    }

    /// <summary>S4F19's ten fields, or S4F27's nine, with one of them replaced.</summary>
    private static SecsItem Descriptor(bool job, int broken, SecsItem with)
    {
        SecsItem[] fields = job
            ? [SecsItem.U4(1u), SecsItem.A("JOB"), SecsItem.A(Link), .. Ends()]
            : [SecsItem.A("EQ"), SecsItem.A(Link), .. Ends()];

        if (broken >= 0)
        {
            fields[broken] = with;
        }

        return SecsItem.L(fields);

        static SecsItem[] Ends() =>
        [
            SecsItem.A("CAR-001"), SecsItem.A("Carrier"), SecsItem.A("LP1"), SecsItem.A("SOURCE"),
            SecsItem.A("AGV3"), SecsItem.A("ARM"), SecsItem.A("BAY-4"),
        ];
    }

    [Fact(Timeout = 15_000)]
    public async Task A_job_with_any_field_this_end_cannot_read_is_refused_without_asking()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = MaterialPair.Start();
        await pair.OpenAsync();

        List<MaterialTransferJobRequest> asked = [];
        pair.MachineJobs.AnswerCreate = job =>
        {
            asked.Add(job);
            return ("TJ-1", new MaterialTransferJobResult("OK", 0, string.Empty));
        };

        async Task<string> CreateAsync(int broken, SecsItem with)
        {
            using var primary = new SecsMessage(4, 19, replyExpected: true) { Item = Descriptor(job: true, broken, with) };
            using var reply = await pair.HostLink.SendAsync(primary, token);

            return reply.Item![0].Count == 0 ? string.Empty : reply.Item[0].GetString();
        }

        for (var field = 1; field < 10; field++)
        {
            Assert.Equal(string.Empty, await CreateAsync(field, SecsItem.U4(7)));
        }

        Assert.Empty(asked);

        // Left empty, every field but the link is the sender's own nothing.
        foreach (var field in (int[])[1, 3, 4, 5, 6, 7, 8, 9])
        {
            Assert.Equal("TJ-1", await CreateAsync(field, SecsItem.A(string.Empty)));
        }

        Assert.Equal("TJ-1", await CreateAsync(-1, SecsItem.L()));

        var link = asked[^1].Link;

        Assert.Equal(
            ("JOB", Link, "CAR-001", "Carrier", "LP1", MaterialHandoffRole.Source, "AGV3", "ARM", "BAY-4"),
            (asked[^1].JobName, link.Link, link.ObjectName, link.ObjectType, link.Port, link.Role, link.PartnerName, link.PartnerPort, link.Location));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_link_with_any_field_this_end_cannot_read_is_raised_to_nobody()
    {
        var token = TestContext.Current.CancellationToken;
        var log = new RecordingLogger<MaterialHandoff>();
        await using var pair = MaterialPair.Start(receiverLogger: log);
        await pair.OpenAsync();

        List<MaterialHandoffLink> raised = [];
        pair.Receiver.HandoffLinkAnnounced += (_, args) => raised.Add(args.Link);

        async Task PostAsync(int broken, SecsItem with)
        {
            using var primary = new SecsMessage(4, 27, replyExpected: false) { Item = Descriptor(job: false, broken, with) };
            await pair.HostLink.PostAsync(primary, token);
        }

        for (var field = 0; field < 9; field++)
        {
            await PostAsync(field, SecsItem.U4(7));
        }

        await PostAsync(-1, SecsItem.L());
        await MaterialPair.WaitUntilAsync(() => raised.Count > 0, "the readable link after them");
        await MaterialPair.WaitUntilAsync(() => log.From(LogLevel.Warning).Count >= 9, "the nine to be logged");

        var link = Assert.Single(raised);

        Assert.Equal(
            ("EQ", Link, "CAR-001", "Carrier", "LP1", MaterialHandoffRole.Source, "AGV3", "ARM", "BAY-4"),
            (link.EquipmentName, link.Link, link.ObjectName, link.ObjectType, link.Port, link.Role, link.PartnerName, link.PartnerPort, link.Location));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_command_this_end_cannot_read_is_put_to_nobody()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = MaterialPair.Start();
        await pair.OpenAsync();

        List<string> asked = [];
        pair.MachineJobs.AnswerCommand = (_, command, _) =>
        {
            asked.Add(command);
            return new MaterialTransferJobResult("OK", 0, string.Empty);
        };

        List<string> steps = [];
        pair.Receiver.HandoffLinkReported += (_, args) => steps.Add(args.CommandName);

        foreach (var name in new[] { SecsItem.U4(7), SecsItem.L(SecsItem.A("PAUSE")), SecsItem.A("PAUSE") })
        {
            using var job = new SecsMessage(4, 21, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("TJ-1"), SecsItem.Decode(name.ToByteArray()), SecsItem.L()),
            };

            using var step = new SecsMessage(4, 29, replyExpected: false)
            {
                Item = SecsItem.L(SecsItem.A(Link), SecsItem.U4(1u), SecsItem.Decode(name.ToByteArray()), SecsItem.L()),
            };

            using var reply = await pair.HostLink.SendAsync(job, token);
            await pair.HostLink.PostAsync(step, token);
        }

        await MaterialPair.WaitUntilAsync(() => steps.Count > 0, "the readable step after them");

        Assert.Equal(["PAUSE"], asked);
        Assert.Equal(["PAUSE"], steps);
    }
}
