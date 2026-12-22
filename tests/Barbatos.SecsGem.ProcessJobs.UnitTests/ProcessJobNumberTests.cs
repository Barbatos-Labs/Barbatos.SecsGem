// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;

namespace Barbatos.SecsGem.ProcessJobs.UnitTests;

/// <summary>
/// Stream 16's replies are read whole and its codes as themselves: an answer the host cannot read
/// used to come back as nought, and nought is accepted, performed, queued and not waiting.
/// </summary>
public sealed class ProcessJobNumberTests
{
    // ------------------------------------------------------------------ acknowledgements

    [Theory(Timeout = 15_000)]
    [InlineData("a word")]
    [InlineData("a code no byte holds")]
    [InlineData("a negative number")]
    [InlineData("nothing")]
    [InlineData("a list")]
    public async Task A_code_this_host_cannot_read_is_never_an_acceptance(string shape)
    {
        var code = Shape(shape);

        await using var pair = ProcessJobPair.Start(answer: transaction => transaction.F switch
        {
            21 => Reply(22, code),
            1 or 3 or 9 or 15 or 25 => Reply((byte)(transaction.F + 1), SecsItem.L(SecsItem.A("PJ-1"), code)),
            _ => null,
        });

        await pair.OpenAsync();
        var token = TestContext.Current.CancellationToken;

        // Every one of these used to be nought: the job created, the command performed, the queue
        // reordered, on the word of a machine that had said something else.
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.CreateAsync("PJ-1", "RECIPE-7", cancellationToken: token));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.CommandAsync("PJ-1", ProcessJobCommands.Stop, token));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.DeselectAsync("PJ-1", token));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.AddMaterialAsync("PJ-1", ["W01"], token));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.BindMaterialAsync("PJ-1", ["W01"], token));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.ReorderAsync(["PJ-1"], token));
    }

    [Theory(Timeout = 15_000)]
    [InlineData(6, ProcessJobQueueAcknowledgement.NoSuchObject)]
    [InlineData(7, ProcessJobQueueAcknowledgement.Other)]
    [InlineData(63, ProcessJobQueueAcknowledgement.Other)]
    public async Task A_reserved_HCACK_is_Other_and_not_a_refusal_the_machine_did_not_make(
        byte code,
        ProcessJobQueueAcknowledgement expected)
    {
        await using var pair = ProcessJobPair.Start(answer: _ => Reply(22, SecsItem.B(code)));
        await pair.OpenAsync();

        Assert.Equal(expected, await pair.Host.ReorderAsync(["PJ-1"], TestContext.Current.CancellationToken));
    }

    // ------------------------------------------------------------------ one code per entry

    [Fact(Timeout = 15_000)]
    public async Task Every_parameter_keeps_its_place_whatever_its_entry_says()
    {
        await using var pair = ProcessJobPair.Start(answer: _ => Reply(18, SecsItem.L(
            SecsItem.A("PJ-1"),
            SecsItem.L(
                SecsItem.L(SecsItem.U4(17u), SecsItem.B(2)),
                SecsItem.L(SecsItem.A("PRESSURE"), SecsItem.A("fine")),
                SecsItem.L(SecsItem.A("FLOW"), SecsItem.B(4)),
                SecsItem.L(SecsItem.A("POWER"), SecsItem.B(9)),
                SecsItem.L(SecsItem.A("TIME"), SecsItem.B(0))))));

        await pair.OpenAsync();

        var results = await pair.Host.ChangeParametersAsync(
            "PJ-1",
            [new ProcessJobParameter { Name = "TEMP" }],
            TestContext.Current.CancellationToken);

        // The codes are in the order the parameters were sent, so the entry with no name in it is
        // the first of five. It used to be left out, and PRESSURE's refusal read as TEMP's.
        Assert.Equal(
            [
                (string.Empty, ProcessJobParameterAcknowledgement.IllegalValue),
                ("PRESSURE", ProcessJobParameterAcknowledgement.Other),
                ("FLOW", ProcessJobParameterAcknowledgement.CannotChangeNow),
                ("POWER", ProcessJobParameterAcknowledgement.Other),
                ("TIME", ProcessJobParameterAcknowledgement.Accepted),
            ],
            results.Select(result => (result.Name, result.Acknowledgement)));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_command_answer_that_cannot_be_read_is_Other_in_its_place()
    {
        await using var pair = ProcessJobPair.Start(answer: _ => Reply(24, SecsItem.L(
            SecsItem.L(SecsItem.A("PJ-1"), SecsItem.B(0)),
            SecsItem.L(SecsItem.A("PJ-2"), SecsItem.A("stopped")))));

        await pair.OpenAsync();

        var results = await pair.Host.CommandAsync(
            ["PJ-1", "PJ-2"],
            ProcessJobCommands.Stop,
            TestContext.Current.CancellationToken);

        Assert.Equal(
            [("PJ-1", ProcessJobCommandAcknowledgement.Performed), ("PJ-2", ProcessJobCommandAcknowledgement.Other)],
            results.Select(result => (result.ProcessJobId, result.Acknowledgement)));
    }

    // ------------------------------------------------------------------ lists, whole or not at all

    [Theory(Timeout = 15_000)]
    [InlineData("a short entry")]
    [InlineData("an entry that is not one")]
    [InlineData("a flat run with a field left over")]
    [InlineData("a word")]
    public async Task A_reply_list_with_an_entry_this_host_cannot_read_is_no_answer(string shape)
    {
        // Three fields to an entry at S16F8 and two everywhere else.
        SecsItem Body(int width)
        {
            SecsItem[] whole = width == 3
                ? [SecsItem.A("PJ-1"), SecsItem.A("RECIPE-7"), SecsItem.U1(3)]
                : [SecsItem.A("PJ-1"), SecsItem.U1(0)];

            return shape switch
            {
                "a short entry" => SecsItem.L(SecsItem.L(whole), SecsItem.L(SecsItem.A("PJ-2"))),
                "an entry that is not one" => SecsItem.L(SecsItem.L(whole), SecsItem.A("PJ-2")),
                "a flat run with a field left over" => SecsItem.L([.. whole, SecsItem.A("PJ-2")]),
                _ => SecsItem.A("none"),
            };
        }

        await using var pair = ProcessJobPair.Start(answer: transaction => transaction.F switch
        {
            7 => Reply(8, Body(3)),
            17 => Reply(18, SecsItem.L(SecsItem.A("PJ-1"), Body(2))),
            23 => Reply(24, Body(2)),
            27 => Reply(28, SecsItem.L(SecsItem.A("PJ-1"), Body(2))),
            _ => null,
        });

        await pair.OpenAsync();
        var token = TestContext.Current.CancellationToken;

        // Each used to come back one entry short, and a job missing from a list of the jobs a
        // machine has is a job a host believes it does not have.
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.ListAsync(token));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.ChangeParametersAsync("PJ-1", [], token));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.CommandAsync(["PJ-1"], ProcessJobCommands.Stop, token));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.GetParametersAsync("PJ-1", cancellationToken: token));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a name that is a number")]
    [InlineData("a value that is a list")]
    public async Task A_parameter_report_with_an_entry_this_host_cannot_read_is_no_answer(string shape)
    {
        await using var pair = ProcessJobPair.Start(answer: _ => Reply(28, SecsItem.L(
            SecsItem.A("PJ-1"),
            SecsItem.L(
                SecsItem.L(SecsItem.A("TEMP"), SecsItem.A("300")),
                shape == "a name that is a number"
                    ? SecsItem.L(SecsItem.U4(17u), SecsItem.A("4"))
                    : SecsItem.L(SecsItem.A("FLOW"), SecsItem.L(SecsItem.U4(1u)))))));

        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.GetParametersAsync(
            "PJ-1",
            cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_job_list_with_a_job_that_has_no_name_is_no_answer()
    {
        await using var pair = ProcessJobPair.Start(answer: _ => Reply(8, SecsItem.L(
            SecsItem.L(SecsItem.A("PJ-1"), SecsItem.A("RECIPE-7"), SecsItem.U1(3)),
            SecsItem.L(SecsItem.U4(17u), SecsItem.A("RECIPE-7"), SecsItem.U1(3)))));

        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.ListAsync(TestContext.Current.CancellationToken));
    }

    // ------------------------------------------------------------------ states and places

    [Theory(Timeout = 15_000)]
    [InlineData("a list")]
    [InlineData("nothing")]
    [InlineData("a negative number")]
    [InlineData("a code no byte holds")]
    [InlineData("a word")]
    public async Task A_state_this_host_cannot_read_is_no_state_and_not_Queued(string shape)
    {
        await using var pair = ProcessJobPair.Start(answer: _ => Reply(6, SecsItem.L(
            SecsItem.A("PJ-1"),
            SecsItem.A("RECIPE-7"),
            Shape(shape))));

        await pair.OpenAsync();

        var status = await pair.Host.GetStatusAsync("PJ-1", TestContext.Current.CancellationToken);

        Assert.NotNull(status);
        Assert.Null(status.State);
        Assert.Equal((byte)0, status.StateCode);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("5", null, 5)]
    [InlineData("77", null, 77)]
    [InlineData("Queued, Processing", null, 0)]
    [InlineData("pausing", ProcessJobState.Pausing, 6)]
    public async Task A_number_in_a_text_item_is_a_code_and_not_a_name(string sent, ProcessJobState? state, byte code)
    {
        await using var pair = ProcessJobPair.Start(answer: _ => Reply(6, SecsItem.L(
            SecsItem.A("PJ-1"),
            SecsItem.A("RECIPE-7"),
            SecsItem.A(sent))));

        await pair.OpenAsync();

        var status = await pair.Host.GetStatusAsync("PJ-1", TestContext.Current.CancellationToken);

        // Enum.TryParse takes "77" for a name and hands back a state no member of the enum is.
        Assert.NotNull(status);
        Assert.Equal(state, status.State);
        Assert.Equal(code, status.StateCode);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a word", null)]
    [InlineData("a negative number", null)]
    [InlineData("nothing", null)]
    [InlineData("past U2", null)]
    [InlineData("the largest U2", ushort.MaxValue)]
    public async Task A_queue_position_is_the_one_that_was_sent_or_no_answer(string shape, ushort? expected)
    {
        await using var pair = ProcessJobPair.Start(answer: _ => Reply(20, SecsItem.L(
            SecsItem.A("PJ-1"),
            Shape(shape),
            SecsItem.U1(0))));

        await pair.OpenAsync();
        var token = TestContext.Current.CancellationToken;

        if (expected is null)
        {
            // Nought is "not waiting" and 65535 is a place in a queue; both used to be the answer.
            await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.GetQueuePositionAsync("PJ-1", token));
            return;
        }

        Assert.Equal(expected, (await pair.Host.GetQueuePositionAsync("PJ-1", token))?.Position);
    }

    [Fact(Timeout = 15_000)]
    public async Task Only_the_empty_list_says_there_is_no_such_job()
    {
        var body = SecsItem.L();

        await using var pair = ProcessJobPair.Start(answer: transaction => Reply((byte)(transaction.F + 1), body));
        await pair.OpenAsync();
        var token = TestContext.Current.CancellationToken;

        Assert.Null(await pair.Host.GetStatusAsync("PJ-1", token));

        body = SecsItem.L();
        Assert.Null(await pair.Host.GetQueuePositionAsync("PJ-1", token));

        // Two items of the three each reply has, which used to be the same null.
        body = SecsItem.L(SecsItem.A("PJ-1"), SecsItem.U1(1));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.GetStatusAsync("PJ-1", token));

        body = SecsItem.L(SecsItem.A("PJ-1"), SecsItem.U1(1));
        await Assert.ThrowsAsync<SecsException>(async () => await pair.Host.GetQueuePositionAsync("PJ-1", token));
    }

    // ------------------------------------------------------------------ the host's events

    [Theory(Timeout = 15_000)]
    [InlineData("a short entry")]
    [InlineData("a job with no name")]
    [InlineData("a flat run with a field left over")]
    public async Task A_queue_report_this_host_cannot_read_whole_is_refused_and_raised_to_nobody(string shape)
    {
        await using var pair = ProcessJobPair.Start();
        await pair.OpenAsync();

        ConcurrentQueue<IReadOnlyList<ProcessJobQueueEntry>> raised = new();
        pair.Host.QueueReported += (_, args) => raised.Enqueue(args.Jobs);

        using var reply = await pair.EquipmentLink.SendAsync(
            new SecsMessage(16, 29, replyExpected: true)
            {
                Item = shape switch
                {
                    "a short entry" => SecsItem.L(
                        SecsItem.L(SecsItem.A("PJ-1"), SecsItem.U1(3)),
                        SecsItem.L(SecsItem.A("PJ-2"))),
                    "a job with no name" => SecsItem.L(
                        SecsItem.L(SecsItem.A("PJ-1"), SecsItem.U1(3)),
                        SecsItem.L(SecsItem.U4(17u), SecsItem.U1(0))),
                    _ => SecsItem.L(SecsItem.A("PJ-1"), SecsItem.U1(3), SecsItem.A("PJ-2")),
                },
            },
            TestContext.Current.CancellationToken);

        // PJACK 1. It used to be 0, with a handler told the queue had one job in it.
        Assert.Equal((byte)ProcessJobAcknowledgement.Rejected, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Empty(raised);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_state_report_whose_state_cannot_be_read_is_raised_saying_so()
    {
        await using var pair = ProcessJobPair.Start();
        await pair.OpenAsync();

        ConcurrentQueue<ProcessJobStateReport> raised = new();
        pair.Host.JobStateReported += (_, args) => raised.Enqueue(args.Report);

        using var reply = await pair.EquipmentLink.SendAsync(
            new SecsMessage(16, 11, replyExpected: true)
            {
                Item = SecsItem.L(SecsItem.A("PJ-1"), SecsItem.L(), SecsItem.A("20261116190206")),
            },
            TestContext.Current.CancellationToken);

        // Raised, because its arguments can say what was not read - and they do, where they used
        // to say the job had gone back to the queue.
        var report = Assert.Single(raised);
        Assert.Equal("PJ-1", report.ProcessJobId);
        Assert.Null(report.State);
        Assert.Equal((byte)0, report.StateCode);
    }

    // ------------------------------------------------------------------ the pieces

    private static SecsMessage Reply(byte function, SecsItem body)
        => new(16, function, replyExpected: false) { Item = body };

    private static SecsItem Shape(string shape) => shape switch
    {
        "a code no byte holds" => SecsItem.U2(300),
        "a negative number" => SecsItem.I2(-1),
        "nothing" => SecsItem.U1(),
        "a list" => SecsItem.L(),
        "past U2" => SecsItem.U4(70_000u),
        "the largest U2" => SecsItem.U4(65_535u),
        _ => SecsItem.A("sometime"),
    };
}
