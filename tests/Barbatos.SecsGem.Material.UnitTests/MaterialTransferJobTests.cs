// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;
using static Barbatos.SecsGem.Material.UnitTests.MaterialPair;

namespace Barbatos.SecsGem.Material.UnitTests;

/// <summary>Transfer jobs, S4F19 to S4F26, at both ends.</summary>
public sealed class MaterialTransferJobTests
{
    [Fact(Timeout = 15_000)]
    public async Task A_job_arrives_with_every_movement_as_it_was_given()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync();
        MaterialTransferJobRequest? given = null;
        pair.MachineJobs.AnswerCreate = job =>
        {
            given = job;

            return new MaterialTransferJobCreated { IsAccepted = true, JobId = 0, TransferIds = [31, 32] };
        };

        var created = await pair.HostJobs.CreateAsync(Movements.Job(2), token);

        Assert.True(created.IsAccepted);
        Assert.Equal((byte)0, created.JobId);
        Assert.Equal([31u, 32u], created.TransferIds);
        Assert.Empty(created.Errors);
        Assert.Equal("job 0", created.ToString());

        Assert.Equal((5u, "JOB-1"), (given!.DataId!.Value, given.JobName));
        Assert.Equal([1u, 2u], given.Transfers.Select(static one => one.Link));

        var one = given.Transfers[0];
        Assert.Equal((21u, "CAR-1", 22u), (one.Port, one.ObjectName, one.ObjectType));
        Assert.Equal((MaterialTransferRole.Secondary, "SOFT", "AGV-3", 23u), (one.Role, one.Recipe, one.PartnerName, one.PartnerPort));
        Assert.Equal((MaterialTransferDirection.Send, MaterialTransferType.Passive, 24u), (one.Direction, one.Type, one.Location));
        Assert.True(one.StartsAutomatically);
        Assert.Equal("#1 CAR-1 Send port 21 -> AGV-3 port 23", one.ToString());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_machine_refuses_until_somebody_says_otherwise()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync();

        var created = await pair.HostJobs.CreateAsync(Movements.Job(1), token);
        Assert.False(created.IsAccepted);
        Assert.Null(created.JobId);
        Assert.Equal(ServiceErrorCodes.UnsupportedOption, Assert.Single(created.Errors).Code);

        var commanded = await pair.HostJobs.SendCommandAsync(1, MaterialTransferCommands.Stop, cancellationToken: token);
        Assert.False(commanded.IsAccepted);
        Assert.Equal(ServiceErrorCodes.UnsupportedOption, Assert.Single(commanded.Errors).Code);

        Assert.Equal(MaterialGrant.Granted, await pair.HostJobs.InquireMultiBlockAsync(1, 1, token));
    }

    /// <summary>A direction or a role this end does not know is not one of the two it does.</summary>
    [Fact(Timeout = 15_000)]
    public async Task A_job_with_one_entry_nobody_can_read_is_refused_whole()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync();
        var asked = 0;
        pair.MachineJobs.AnswerCreate = _ =>
        {
            asked++;

            return new MaterialTransferJobCreated { IsAccepted = true, JobId = 1, TransferIds = [1] };
        };

        Func<SecsItem>[] unreadable =
        [
            static () => SecsItem.A("x"),
            static () => SecsItem.A("x"),
            static () => SecsItem.U4(1),
            static () => SecsItem.A("x"),
            static () => SecsItem.U1(3),
            static () => SecsItem.U4(1),
            static () => SecsItem.U4(1),
            static () => SecsItem.U4(),
            static () => SecsItem.U1(0),
            static () => SecsItem.U1(3),
            static () => SecsItem.L(),
            static () => SecsItem.U1(1),
        ];

        for (var place = -1; place < unreadable.Length; place++)
        {
            var entries = Entries();

            if (place >= 0)
            {
                entries[place] = unreadable[place]();
            }

            using var reply = await AskAsync(
                pair.HostLink,
                4,
                19,
                SecsItem.L(SecsItem.A("no number"), SecsItem.L(SecsItem.A("JOB"), SecsItem.L(SecsItem.L(entries)))),
                token);

            // The first is whole, which is what says that each of the others is refused for its one entry.
            Assert.Equal(place < 0, reply.Item!.Items[2].Items[0].FirstValueOrDefault<bool>());
            Assert.Equal(1, asked);
        }

        using var named = await AskAsync(pair.HostLink, 4, 19, SecsItem.L(SecsItem.U4(1), SecsItem.L(SecsItem.U4(1), SecsItem.L())), token);
        Assert.Equal(ServiceErrorCodes.SyntaxError, named.Item!.Items[2].Items[1].Items[0].Items[0].FirstValueOrDefault<uint>());
        Assert.Equal(1, asked);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_job_that_was_accepted_and_cannot_be_spoken_of_throws()
    {
        var token = TestContext.Current.CancellationToken;
        var reply = Created(SecsItem.B(), SecsItem.L(SecsItem.U4(1)), accepted: true);
        await using var pair = await OpenAsync(reply: () => reply);

        async Task Throws() => await Assert.ThrowsAsync<SecsException>(async () => await pair.HostJobs.CreateAsync(Movements.Job(1), token));

        await Throws();
        reply = Created(SecsItem.B(3), SecsItem.L(), accepted: true);
        await Throws();
        reply = Created(SecsItem.B(3), SecsItem.L(SecsItem.A("x")), accepted: true);
        await Throws();
        reply = SecsItem.L(SecsItem.B(3), SecsItem.L(SecsItem.U4(1)), SecsItem.L(SecsItem.B(0), SecsItem.L()));
        await Throws();

        // Refused, with whatever the machine put where the names go.
        reply = Created(SecsItem.B(), SecsItem.L(), accepted: false);
        var refused = await pair.HostJobs.CreateAsync(Movements.Job(1), token);
        Assert.False(refused.IsAccepted);
        Assert.Equal("refused: 15 busy", refused.ToString());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_command_goes_with_its_parameters()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync();
        List<string> commanded = [];
        pair.MachineJobs.AnswerCommand = (job, command, parameters) =>
        {
            foreach (var parameter in parameters)
            {
                using var value = parameter.CreateValue();
                commanded.Add($"{parameter.Name}={value.Format}");
            }

            commanded.Add($"{command} {job}");

            return new MaterialTransferResult { IsAccepted = true };
        };

        var done = await pair.HostJobs.SendCommandAsync(
            200,
            MaterialTransferCommands.StartHandoff,
            [new MaterialCommandParameter("SPEED", "SLOW"), new MaterialCommandParameter("PASSES", SecsItem.U2(3))],
            token);

        Assert.Equal("accepted", done.ToString());
        Assert.Equal(["SPEED=ASCII", "PASSES=U2", "STARTHANDOFF 200"], commanded);

        commanded.Clear();
        using var numbered = await AskAsync(pair.HostLink, 4, 21, Command(SecsItem.L(SecsItem.U4(9), SecsItem.U1(1))), token);
        Assert.Equal(["9=U1", "PAUSE 1"], commanded);

        commanded.Clear();

        foreach (var body in (SecsItem?[])
            [
                null,
                Command(SecsItem.L(SecsItem.F4(1), SecsItem.U1(1))),
                Command(SecsItem.L(SecsItem.A("LIST"), SecsItem.L())),
                Command(SecsItem.A("SPEED")),
                SecsItem.L(SecsItem.A("1"), SecsItem.A("PAUSE"), SecsItem.L()),
                SecsItem.L(SecsItem.B(1), SecsItem.U4(1), SecsItem.L()),
                SecsItem.L(SecsItem.B(1), SecsItem.A("PAUSE"), SecsItem.B()),
            ])
        {
            using var reply = await AskAsync(pair.HostLink, 4, 21, body, token);
            Assert.False(reply.Item!.Items[0].FirstValueOrDefault<bool>());
            Assert.Equal(ServiceErrorCodes.SyntaxError, reply.Item.Items[1].Items[0].Items[0].FirstValueOrDefault<uint>());
        }

        Assert.Empty(commanded);
        Assert.Throws<ArgumentException>(static () => new MaterialCommandParameter("LIST", SecsItem.L()));
    }

    /// <summary>The value was in the pool's memory, which went back when the message it came in did.</summary>
    [Fact(Timeout = 15_000)]
    public async Task A_parameter_outlives_the_message_it_came_in()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync();
        List<MaterialCommandParameter> kept = [];
        pair.MachineJobs.AnswerCommand = (_, _, parameters) =>
        {
            kept.AddRange(parameters);

            return new MaterialTransferResult { IsAccepted = true };
        };

        for (uint i = 1; i <= 4; i++)
        {
            await pair.HostJobs.SendCommandAsync(
                1,
                MaterialTransferCommands.StartHandoff,
                [new MaterialCommandParameter("PATH", SecsItem.U4([.. Enumerable.Repeat(i, 2048)]))],
                token);
        }

        Assert.Equal(4, kept.Count);

        for (var i = 0; i < kept.Count; i++)
        {
            using var value = kept[i].CreateValue();
            Assert.Equal(2048, value.Count);
            Assert.All(value.GetMemory<uint>().ToArray(), one => Assert.Equal((uint)i + 1, one));
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_command_whose_answer_cannot_be_read_was_not_done()
    {
        var token = TestContext.Current.CancellationToken;
        SecsItem? reply = SecsItem.L(SecsItem.U1(1), SecsItem.L());
        await using var pair = await OpenAsync(reply: () => reply);

        await Assert.ThrowsAsync<SecsException>(async () => await pair.HostJobs.SendCommandAsync(1, "STOP", cancellationToken: token));
        reply = null;
        await Assert.ThrowsAsync<SecsException>(async () => await pair.HostJobs.SendCommandAsync(1, "STOP", cancellationToken: token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_host_is_told_when_a_job_starts_and_when_it_is_over()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync();
        List<MaterialTransferJobAlertEventArgs> told = [];
        pair.HostJobs.JobAlerted += (_, e) => told.Add(e);

        await pair.MachineJobs.AlertAsync(3, "JOB-1", MaterialTransferJobMilestone.Started, cancellationToken: token);
        await pair.MachineJobs.AlertAsync(3, "JOB-1", MaterialTransferJobMilestone.Completed, [new ServiceError(17, "dropped it")], token);

        using (var later = await AskAsync(pair.MachineLink, 4, 23, Alert(SecsItem.U1(9)), token))
        {
            Assert.Null(later.Item);
        }

        // Confirmed, because S4F24 can say nothing else, and nobody is told.
        foreach (var body in (SecsItem?[])[null, Alert(SecsItem.A("over")), SecsItem.L(SecsItem.A("3"), SecsItem.A("J"), SecsItem.U1(1), Good())])
        {
            using var reply = await AskAsync(pair.MachineLink, 4, 23, body, token);
            Assert.Null(reply.Item);
        }

        Assert.Equal(
            [
                (MaterialTransferJobMilestone.Started, (byte)1, true),
                (MaterialTransferJobMilestone.Completed, (byte)2, false),
                (null, (byte)9, true),
            ],
            told.Select(static one => (one.Milestone, one.MilestoneCode, one.IsSuccessful)));
        Assert.Equal(((byte)3, "JOB-1"), (told[1].JobId, told[1].JobName));
        Assert.Equal("17 dropped it", Assert.Single(told[1].Errors).ToString());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_machine_grants_by_number_and_length()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await OpenAsync();
        (uint, uint) asked = default;
        pair.MachineJobs.AnswerMultiBlockInquiry = (dataId, length) =>
        {
            asked = (dataId, length);

            return MaterialGrant.Busy;
        };

        Assert.Equal(MaterialGrant.Busy, await pair.HostJobs.InquireMultiBlockAsync(5, 9000, token));
        Assert.Equal((5u, 9000u), asked);

        using (var tooLong = await AskAsync(pair.HostLink, 4, 25, SecsItem.L(SecsItem.U4(6), SecsItem.U8(1UL << 32)), token))
        {
            Assert.Equal((byte)MaterialGrant.NoSpace, tooLong.Item!.FirstValueOrDefault<byte>());
        }

        using var unread = await AskAsync(pair.HostLink, 4, 25, null, token);
        Assert.Equal((byte)MaterialGrant.DuplicateDataId, unread.Item!.FirstValueOrDefault<byte>());
        Assert.Equal((5u, 9000u), asked);
    }

    private static SecsItem[] Entries() =>
    [
        SecsItem.U1(1), SecsItem.U2(2), SecsItem.A("CAR"), SecsItem.U8(3), SecsItem.U1(1), SecsItem.A(string.Empty),
        SecsItem.A("AGV"), SecsItem.U4(4), SecsItem.U1(2), SecsItem.U1(1), SecsItem.U4(5), SecsItem.Boolean(false),
    ];

    private static SecsItem Good() => SecsItem.L(SecsItem.Boolean(true), SecsItem.L());

    private static SecsItem Alert(SecsItem milestone) => SecsItem.L(SecsItem.B(3), SecsItem.A("JOB-1"), milestone, Good());

    private static SecsItem Command(SecsItem parameter) => SecsItem.L(SecsItem.B(1), SecsItem.A("PAUSE"), SecsItem.L(parameter));

    private static SecsItem Created(SecsItem job, SecsItem transfers, bool accepted)
        => SecsItem.L(
            job,
            transfers,
            SecsItem.L(
                SecsItem.Boolean(accepted),
                accepted ? SecsItem.L() : SecsItem.L(SecsItem.L(SecsItem.U4(15), SecsItem.A("busy")))));
}
