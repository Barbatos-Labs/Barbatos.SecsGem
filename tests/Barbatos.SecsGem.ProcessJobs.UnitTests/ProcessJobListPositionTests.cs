// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ProcessJobs.UnitTests;

/// <summary>
/// Stream 16's lists of n are n: a material identifier, a parameter, a parameter name or a job
/// this end cannot read is refused or answered in its place, where it used to be dropped - which
/// unbound every material, answered every parameter, or let a command reach fewer jobs than named.
/// </summary>
public sealed class ProcessJobListPositionTests
{
    private const string Recipe = "RECIPE-7";

    [Theory(Timeout = 15_000)]
    [InlineData("a number")]
    [InlineData("a blank identifier")]
    [InlineData("an empty entry")]
    public async Task A_bind_naming_material_it_cannot_read_unbinds_nothing(string shape)
    {
        await using var pair = ProcessJobPair.Start(manager => Seed(manager));
        await pair.OpenAsync();

        using var reply = await Send(
            TestContext.Current.CancellationToken,
            pair, 25, SecsItem.L(SecsItem.A("PJ-1"), SecsItem.L(Unreadable(shape))));

        // PJACK 1, and the job keeps its material. S16F25 binds the list it is given in place of
        // the one the job had, so this used to answer Accepted with the job's material gone.
        Assert.Equal((byte)ProcessJobAcknowledgement.Rejected, reply.Item![1].FirstValueOrDefault<byte>());
        Assert.Equal(["W01", "W02"], pair.Job().Material);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_addition_naming_material_it_cannot_read_adds_none_of_it()
    {
        await using var pair = ProcessJobPair.Start(manager => Seed(manager));
        await pair.OpenAsync();

        using var reply = await Send(
            TestContext.Current.CancellationToken,
            pair, 15, SecsItem.L(SecsItem.A("PJ-1"), SecsItem.L(SecsItem.A("W03"), SecsItem.U4(4u))));

        // It used to add W03 and say Accepted, the host having sent two.
        Assert.Equal((byte)ProcessJobAcknowledgement.Rejected, reply.Item![1].FirstValueOrDefault<byte>());
        Assert.Equal(["W01", "W02"], pair.Job().Material);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_create_naming_material_it_cannot_read_creates_no_job()
    {
        await using var pair = ProcessJobPair.Start();
        await pair.OpenAsync();

        using var reply = await Send(
            TestContext.Current.CancellationToken,
            pair,
            1,
            SecsItem.L(SecsItem.A("PJ-1"), SecsItem.A(Recipe), SecsItem.L(SecsItem.A("W01"), SecsItem.A(string.Empty))));

        Assert.Equal((byte)ProcessJobAcknowledgement.Rejected, reply.Item![1].FirstValueOrDefault<byte>());
        Assert.Empty(pair.Manager.Jobs);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a number")]
    [InlineData("an empty entry")]
    public async Task A_parameter_request_naming_something_it_cannot_read_is_not_a_request_for_every_one(string shape)
    {
        await using var pair = ProcessJobPair.Start(manager => Seed(manager));
        await pair.OpenAsync();

        using var reply = await Send(
            TestContext.Current.CancellationToken,
            pair, 27, SecsItem.L(SecsItem.A("PJ-1"), SecsItem.L(Unreadable(shape))));

        // The empty name list asks for every parameter, and this used to be read as it.
        Assert.Equal(0, reply.Item![1].Count);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(25)]
    [InlineData(27)]
    public async Task A_bare_number_where_a_list_belongs_is_not_the_empty_list(byte function)
    {
        await using var pair = ProcessJobPair.Start(manager => Seed(manager));
        await pair.OpenAsync();

        using var reply = await Send(
            TestContext.Current.CancellationToken,
            pair, function, SecsItem.L(SecsItem.A("PJ-1"), SecsItem.U4(4u)));

        // A bare value is read as a list of one, and a bare number is a list of one element this
        // end cannot read - never the list of none, which unbinds everything at S16F25 and asks for
        // every parameter at S16F27. The list branch is driven above; this is the other one.
        if (function == 25)
        {
            Assert.Equal((byte)ProcessJobAcknowledgement.Rejected, reply.Item![1].FirstValueOrDefault<byte>());
            Assert.Equal(["W01", "W02"], pair.Job().Material);
        }
        else
        {
            Assert.Equal(0, reply.Item![1].Count);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_blank_parameter_name_is_a_name_no_parameter_has()
    {
        await using var pair = ProcessJobPair.Start(manager => Seed(manager));
        await pair.OpenAsync();

        using var reply = await Send(
            TestContext.Current.CancellationToken,
            pair, 27, SecsItem.L(SecsItem.A("PJ-1"), SecsItem.L(SecsItem.A("  "))));

        Assert.Equal(0, reply.Item![1].Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_parameter_change_answers_every_entry_it_was_sent_and_changes_only_what_it_read()
    {
        await using var pair = ProcessJobPair.Start(manager => Seed(manager));
        await pair.OpenAsync();

        using var reply = await Send(
            TestContext.Current.CancellationToken,
            pair,
            17,
            SecsItem.L(
                SecsItem.A("PJ-1"),
                SecsItem.L(
                    SecsItem.L(SecsItem.A("TEMP"), SecsItem.A("300")),
                    SecsItem.L(SecsItem.A("PRESSURE")),
                    SecsItem.L(SecsItem.U4(9u), SecsItem.A("1")),
                    SecsItem.L(SecsItem.A("TEMP"), SecsItem.L()),
                    SecsItem.L(SecsItem.A(string.Empty), SecsItem.A("1")))));

        // Five entries, five codes. The three it could not read used to be neither changed nor
        // answered, and the blank name was dropped too - a host that sent five saw one.
        var codes = reply.Item![1];

        Assert.Equal(5, codes.Count);
        Assert.Equal((byte)ProcessJobParameterAcknowledgement.Accepted, codes[0][1].FirstValueOrDefault<byte>());
        Assert.Equal(("PRESSURE", (byte)ProcessJobParameterAcknowledgement.IllegalFormat), Entry(codes[1]));
        Assert.Equal(("9", (byte)ProcessJobParameterAcknowledgement.NameDoesNotExist), Entry(codes[2]));
        Assert.Equal(("TEMP", (byte)ProcessJobParameterAcknowledgement.IllegalFormat), Entry(codes[3]));
        Assert.Equal((string.Empty, (byte)ProcessJobParameterAcknowledgement.NameDoesNotExist), Entry(codes[4]));

        // The list value did not overwrite the change before it with the empty string.
        Assert.Equal("300", pair.Job().Parameters["TEMP"]);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_flat_parameter_change_one_short_answers_the_name_left_without_a_value()
    {
        await using var pair = ProcessJobPair.Start(manager => Seed(manager));
        await pair.OpenAsync();

        using var reply = await Send(
            TestContext.Current.CancellationToken,
            pair,
            17,
            SecsItem.L(SecsItem.A("PJ-1"), SecsItem.L(SecsItem.A("TEMP"), SecsItem.A("300"), SecsItem.A("PRESSURE"))));

        var codes = reply.Item![1];

        Assert.Equal(2, codes.Count);
        Assert.Equal(("PRESSURE", (byte)ProcessJobParameterAcknowledgement.IllegalFormat), Entry(codes[1]));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("a number")]
    [InlineData("a blank identifier")]
    public async Task A_reorder_naming_a_job_it_cannot_read_is_not_a_reorder_of_the_rest(string shape)
    {
        await using var pair = ProcessJobPair.Start(manager =>
        {
            Seed(manager);
            Seed(manager, "PJ-2");
        });

        await pair.OpenAsync();

        using var reply = await Send(
            TestContext.Current.CancellationToken,
            pair, 21, SecsItem.L(SecsItem.A("PJ-2"), SecsItem.A("PJ-1"), Unreadable(shape)));

        // Two jobs in the queue and three entries sent: that is the wrong length, and it used to be
        // the right one once the third had been dropped.
        Assert.Equal((byte)ProcessJobQueueAcknowledgement.ParameterInvalid, reply.Item!.FirstValueOrDefault<byte>());
        Assert.Equal(["PJ-1", "PJ-2"], pair.Manager.Queue);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_multi_command_naming_a_job_it_cannot_read_reaches_no_job()
    {
        await using var pair = ProcessJobPair.Start(manager =>
        {
            Seed(manager);
            Assert.True(manager.BeginSetup("PJ-1").IsAccepted);
            Assert.True(manager.SetupComplete("PJ-1").IsAccepted);
        });

        await pair.OpenAsync();

        using var reply = await Send(
            TestContext.Current.CancellationToken,
            pair,
            23,
            SecsItem.L(SecsItem.L(SecsItem.A("PJ-1"), SecsItem.U4(2u)), SecsItem.A(ProcessJobCommands.Stop)));

        // One CMDA per job named, so the answer cannot be one entry short: it is none, and PJ-1 is
        // not stopped. It used to be stopped, with a reply of one entry for the two named.
        Assert.Equal(0, reply.Item!.Count);
        Assert.NotEqual(ProcessJobState.Stopping, pair.Job().State);

        using var blank = await Send(
            TestContext.Current.CancellationToken,
            pair,
            23,
            SecsItem.L(SecsItem.L(SecsItem.A("PJ-1"), SecsItem.A(string.Empty)), SecsItem.A(ProcessJobCommands.Stop)));

        // A blank name is a job nobody has, answered in its place.
        Assert.Equal(2, blank.Item!.Count);
        Assert.Equal(ProcessJobState.Stopping, pair.Job().State);
    }

    private static void Seed(ProcessJobManager manager, string processJobId = "PJ-1")
        => Assert.True(manager.Create(processJobId, Recipe, ["W01", "W02"], parameters:
            new Dictionary<string, string>(StringComparer.Ordinal) { ["TEMP"] = "250" }).IsAccepted);

    private static SecsItem Unreadable(string shape) => shape switch
    {
        "a number" => SecsItem.U4(4u),
        "a blank identifier" => SecsItem.A("   "),
        "an empty entry" => SecsItem.L(),
        _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, null),
    };

    private static (string Name, byte Code) Entry(SecsItem entry)
        => (entry[0].GetString(), entry[1].FirstValueOrDefault<byte>());

    private static async Task<SecsMessage> Send(
        CancellationToken cancellationToken,
        ProcessJobPair pair,
        byte function,
        SecsItem body)
    {
        using var primary = new SecsMessage(16, function, replyExpected: true) { Name = "HandWritten", Item = body };

        return await pair.HostLink.SendAsync(primary, cancellationToken);
    }
}
