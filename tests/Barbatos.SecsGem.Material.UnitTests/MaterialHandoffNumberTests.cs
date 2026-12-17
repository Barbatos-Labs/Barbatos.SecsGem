// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Material.UnitTests;

/// <summary>
/// Stream 4's port, step index and <c>DATAID</c> are matched, and its acknowledgements are the
/// point of the rows that carry them - so each is read as itself or the row refuses, and nothing is
/// raised that the other end did not report.
/// </summary>
public sealed class MaterialHandoffNumberTests
{
    private const ulong JustTooWide = (ulong)uint.MaxValue + 1;
    private const string Link = "LINK-1";

    // ------------------------------------------------------------------ the interlock's port

    [Theory(Timeout = 15_000)]
    [InlineData(1, (byte)MaterialSendAcknowledgement.InvalidPort)]
    [InlineData(17, (byte)MaterialReceiveAcknowledgement.Denied)]
    public async Task An_offer_or_a_request_on_a_port_no_byte_holds_is_refused_without_asking(byte function, byte code)
    {
        await using var pair = MaterialPair.Start();
        await pair.OpenAsync();

        var asked = 0;
        var raised = 0;
        pair.Receiver.AnswerOffer = (_, _) => { asked++; return MaterialSendAcknowledgement.WillAccept; };
        pair.Receiver.AnswerRequest = (_, _) => { asked++; return MaterialReceiveAcknowledgement.Granted; };
        pair.Receiver.HandoffReported += (_, _) => raised++;

        using var reply = await pair.HostLink.SendAsync(
            new SecsMessage(4, function, replyExpected: true) { Item = SecsItem.L(SecsItem.U2(256), SecsItem.A("LOT-A")) },
            TestContext.Current.CancellationToken).AsTask().WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // Clamped, it was port 255 - another port's interlock, granted by the default. And an
        // unreadable offer used to get no answer at all, leaving the sender on its T3.
        Assert.Equal(code, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(0, asked);
        Assert.Equal(0, raised);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_unanswered_step_on_a_port_no_byte_holds_is_raised_to_nobody()
    {
        var log = new RecordingLogger<MaterialHandoff>();
        await using var pair = MaterialPair.Start(receiverLogger: log);
        await pair.OpenAsync();

        List<byte> ports = [];
        pair.Receiver.HandoffReported += (_, args) => ports.Add(args.PortId);

        using var wide = new SecsMessage(4, 3, replyExpected: false) { Item = SecsItem.L(SecsItem.U2(256), SecsItem.A("LOT-A")) };
        using var edge = new SecsMessage(4, 3, replyExpected: false) { Item = SecsItem.L(SecsItem.U2(255), SecsItem.A("LOT-A")) };

        await pair.HostLink.PostAsync(wide, TestContext.Current.CancellationToken);
        await pair.HostLink.PostAsync(edge, TestContext.Current.CancellationToken);
        await MaterialPair.WaitUntilAsync(() => ports.Count == 1, "the readable step");
        await MaterialPair.WaitUntilAsync(() => log.From(LogLevel.Warning).Count > 0, "the unreadable one to be logged");

        // Only the one at 255, which is the largest port a byte holds - read as itself.
        Assert.Equal(255, Assert.Single(ports));
        Assert.Contains(
            log.From(LogLevel.Warning),
            message => message.Contains("S4F3", StringComparison.Ordinal)
                && message.Contains("nothing was raised", StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------ the link notices

    [Theory(Timeout = 15_000)]
    [InlineData(29, "an index no U4 holds")]
    [InlineData(29, "an index that is a word")]
    [InlineData(29, "a parameter that is not a pair")]
    [InlineData(29, "a parameter value that is a number")]
    [InlineData(29, "parameters that are not a list")]
    [InlineData(31, "an index no U4 holds")]
    [InlineData(31, "no acknowledgement")]
    [InlineData(31, "an acknowledgement that is a list")]
    [InlineData(33, "no acknowledgement")]
    [InlineData(37, "no acknowledgement")]
    [InlineData(41, "an acknowledgement that is a list")]
    public async Task A_link_notice_this_end_cannot_read_is_raised_to_nobody(byte function, string shape)
    {
        var log = new RecordingLogger<MaterialHandoff>();
        await using var pair = MaterialPair.Start(receiverLogger: log);
        await pair.OpenAsync();

        List<MaterialHandoffLinkEventArgs> seen = [];
        pair.Receiver.HandoffLinkReported += (_, args) => seen.Add(args);

        using var broken = new SecsMessage(4, function, replyExpected: false) { Item = Notice(function, shape) };
        using var marker = new SecsMessage(4, 35, replyExpected: false) { Item = SecsItem.L(SecsItem.A("MARKER")) };

        await pair.HostLink.PostAsync(broken, TestContext.Current.CancellationToken);
        await pair.HostLink.PostAsync(marker, TestContext.Current.CancellationToken);
        await MaterialPair.WaitUntilAsync(() => seen.Count > 0, "the marker after it");
        await MaterialPair.WaitUntilAsync(() => log.From(LogLevel.Warning).Count > 0, "the broken one to be logged");

        // Only the marker. The broken one used to be raised as step nought or 4294967295, with a
        // parameter dropped, or - on the four acknowledgement rows - as Accepted.
        Assert.Equal("MARKER", Assert.Single(seen).Link);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_command_complete_at_the_largest_index_a_U4_holds_is_raised_as_itself()
    {
        await using var pair = MaterialPair.Start();
        await pair.OpenAsync();

        MaterialHandoffLinkEventArgs? seen = null;
        pair.Receiver.HandoffLinkReported += (_, args) => seen = args;

        using var notice = new SecsMessage(4, 31, replyExpected: false)
        {
            Item = SecsItem.L(SecsItem.A(Link), SecsItem.U8(uint.MaxValue), SecsItem.B(1)),
        };

        await pair.HostLink.PostAsync(notice, TestContext.Current.CancellationToken);
        await MaterialPair.WaitUntilAsync(() => seen is not null, "the notice");

        Assert.Equal(uint.MaxValue, seen!.Index);
        Assert.Equal(MaterialHandoffAcknowledgement.Refused, seen.Acknowledgement);
    }

    // ------------------------------------------------------------------ the transfer jobs

    [Theory(Timeout = 15_000)]
    [InlineData("a DATAID no U4 holds")]
    [InlineData("a DATAID that is a word")]
    public async Task A_job_whose_DATAID_this_end_cannot_read_is_refused_without_asking(string shape)
    {
        await using var pair = MaterialPair.Start();
        await pair.OpenAsync();

        var asked = 0;
        pair.MachineJobs.AnswerCreate = _ =>
        {
            asked++;
            return ("TJ-1", new MaterialTransferJobResult("OK", 0, string.Empty));
        };

        using var reply = await Send(
            pair,
            new SecsMessage(4, 19, replyExpected: true)
            {
                Item = SecsItem.L(
                    shape == "a DATAID no U4 holds" ? SecsItem.U8(JustTooWide) : SecsItem.A("seven"),
                    SecsItem.A("JOB"),
                    SecsItem.A(Link),
                    SecsItem.A("CAR-001"),
                    SecsItem.A("Carrier"),
                    SecsItem.A("LP1"),
                    SecsItem.A("SOURCE"),
                    SecsItem.A("AGV3"),
                    SecsItem.A("ARM"),
                    SecsItem.A("BAY-4")),
            },
            TestContext.Current.CancellationToken);

        // Clamped, the job was tied to DATAID 4294967295; read as nought, to nought.
        Assert.Equal(0, asked);
        Assert.Equal(SecsItem.U4(1u), reply.Item![2]);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("an entry that is not a pair")]
    [InlineData("a name that is a number")]
    [InlineData("a value that is a list")]
    [InlineData("parameters that are not a list")]
    public async Task A_job_command_with_a_parameter_this_end_cannot_read_is_refused_without_asking(string shape)
    {
        await using var pair = MaterialPair.Start();
        await pair.OpenAsync();

        var asked = 0;
        pair.MachineJobs.AnswerCommand = (_, _, _) =>
        {
            asked++;
            return new MaterialTransferJobResult("OK", 0, string.Empty);
        };

        using var reply = await Send(
            pair,
            new SecsMessage(4, 21, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("TJ-1"), SecsItem.A("PAUSE"), Parameters(shape)),
            },
            TestContext.Current.CancellationToken);

        // Chapter 99's rule, which this reader was missed by: the command used to run with the
        // parameters that happened to be readable.
        Assert.Equal(0, asked);
        Assert.Equal(SecsItem.U4(1u), reply.Item![1]);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_job_command_with_readable_parameters_still_reaches_the_handler_with_all_of_them()
    {
        await using var pair = MaterialPair.Start();
        await pair.OpenAsync();

        IReadOnlyList<(string Name, string Value)>? heard = null;
        pair.MachineJobs.AnswerCommand = (_, _, parameters) =>
        {
            heard = parameters;
            return new MaterialTransferJobResult("OK", 0, string.Empty);
        };

        using var reply = await Send(
            pair,
            new SecsMessage(4, 21, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("TJ-1"), SecsItem.A("PAUSE"), Parameters("two good pairs")),
            },
            TestContext.Current.CancellationToken);

        Assert.Equal(SecsItem.U4(0u), reply.Item![1]);
        Assert.Equal([("SPEED", "2"), ("SPEED", "3")], heard);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a DATAID no U4 holds", (byte)MaterialGrant.DuplicateOrInvalid)]
    [InlineData("a DATAID that is a word", (byte)MaterialGrant.DuplicateOrInvalid)]
    [InlineData("a length no U4 holds", (byte)MaterialGrant.NoSpace)]
    [InlineData("a length that is a word", (byte)MaterialGrant.DuplicateOrInvalid)]
    public async Task A_multi_block_inquire_this_end_cannot_read_as_itself_is_refused_without_asking(string shape, byte grant)
    {
        await using var pair = MaterialPair.Start();
        await pair.OpenAsync();

        var asked = 0;
        pair.MachineJobs.AnswerMultiBlockInquiry = (_, _) =>
        {
            asked++;
            return MaterialGrant.Accepted;
        };

        using var reply = await Send(
            pair,
            new SecsMessage(4, 25, replyExpected: true)
            {
                Item = SecsItem.L(
                    shape switch
                    {
                        "a DATAID no U4 holds" => SecsItem.U8(JustTooWide),
                        "a DATAID that is a word" => SecsItem.A("seven"),
                        _ => SecsItem.U4(7u),
                    },
                    shape switch
                    {
                        "a length no U4 holds" => SecsItem.U8(JustTooWide),
                        "a length that is a word" => SecsItem.A("big"),
                        _ => SecsItem.U4(100u),
                    }),
            },
            TestContext.Current.CancellationToken);

        // A wide length is only ordered, and more than any room - NoSpace. A wide DATAID is
        // matched. Neither asks: clamped, each was 4294967295 and the default granted it.
        Assert.Equal(0, asked);
        Assert.Equal(grant, reply.Item!.FirstValueOrDefault<byte>());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_multi_block_inquire_at_the_largest_numbers_a_U4_holds_is_asked_as_itself()
    {
        await using var pair = MaterialPair.Start();
        await pair.OpenAsync();

        (uint DataId, uint Length)? asked = null;
        pair.MachineJobs.AnswerMultiBlockInquiry = (dataId, length) =>
        {
            asked = (dataId, length);
            return MaterialGrant.Accepted;
        };

        using var reply = await Send(
            pair,
            new SecsMessage(4, 25, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.U8(uint.MaxValue), SecsItem.U8(uint.MaxValue)),
            },
            TestContext.Current.CancellationToken);

        Assert.Equal((uint.MaxValue, uint.MaxValue), asked);
        Assert.Equal((byte)MaterialGrant.Accepted, reply.Item!.FirstValueOrDefault<byte>());
    }

    // ------------------------------------------------------------------ the pieces

    private static async Task<SecsMessage> Send(MaterialPair pair, SecsMessage primary, CancellationToken token)
    {
        using (primary)
        {
            // Bounded on the real clock, for the reason MaterialPair.SentAsync gives.
            return await pair.HostLink.SendAsync(primary, token).AsTask().WaitAsync(TimeSpan.FromSeconds(5), token);
        }
    }

    private static SecsItem Parameters(string shape) => shape switch
    {
        "an entry that is not a pair" => SecsItem.L(SecsItem.L(SecsItem.A("SPEED"), SecsItem.A("2")), SecsItem.L(SecsItem.A("SPEED"))),
        "a name that is a number" => SecsItem.L(SecsItem.L(SecsItem.U4(7u), SecsItem.A("2"))),
        "a value that is a list" => SecsItem.L(SecsItem.L(SecsItem.A("SPEED"), SecsItem.L())),
        "parameters that are not a list" => SecsItem.A("SPEED=2"),
        _ => SecsItem.L(SecsItem.L(SecsItem.A("SPEED"), SecsItem.A("2")), SecsItem.L(SecsItem.A("SPEED"), SecsItem.A("3"))),
    };

    private static SecsItem Notice(byte function, string shape) => function switch
    {
        29 => SecsItem.L(
            SecsItem.A(Link),
            shape switch
            {
                "an index no U4 holds" => SecsItem.U8(JustTooWide),
                "an index that is a word" => SecsItem.A("first"),
                _ => SecsItem.U4(1u),
            },
            SecsItem.A("CLAMP"),
            shape switch
            {
                "a parameter that is not a pair" => SecsItem.L(SecsItem.L(SecsItem.A("FORCE"))),
                "a parameter value that is a number" => SecsItem.L(SecsItem.L(SecsItem.A("FORCE"), SecsItem.U4(3u))),
                "parameters that are not a list" => SecsItem.A("FORCE=3"),
                _ => SecsItem.L(),
            }),
        31 => shape switch
        {
            "an index no U4 holds" => SecsItem.L(SecsItem.A(Link), SecsItem.U8(JustTooWide), SecsItem.B(0)),
            "no acknowledgement" => SecsItem.L(SecsItem.A(Link), SecsItem.U4(1u)),
            _ => SecsItem.L(SecsItem.A(Link), SecsItem.U4(1u), SecsItem.L()),
        },
        33 => SecsItem.L(SecsItem.A(Link)),
        _ => shape == "no acknowledgement"
            ? SecsItem.L(SecsItem.A(Link))
            : SecsItem.L(SecsItem.A(Link), SecsItem.L()),
    };
}
