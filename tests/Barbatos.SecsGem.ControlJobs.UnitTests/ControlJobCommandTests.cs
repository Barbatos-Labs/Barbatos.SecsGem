// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ControlJobs.UnitTests;

/// <summary>S16F27, the message that commands a control job, and S16F28, which says why not.</summary>
public sealed class ControlJobCommandTests
{
    [Fact(Timeout = 15_000)]
    public async Task A_host_drives_a_job_with_the_eight_commands()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ControlJobPair.Start(manager =>
        {
            foreach (var id in new[] { "CJ-1", "CJ-2", "CJ-3" })
            {
                Assert.True(manager.Create(id, ["CAR-001"], ControlJobStartMethod.HostInitiated).IsAccepted);
            }
        });

        await pair.OpenAsync();

        async Task Do(string id, ControlJobCommand command, ControlJobState expected)
        {
            var result = await pair.Commands.CommandAsync(id, command, cancellationToken: token);

            Assert.True(result.IsAccepted, result.Reason);
            Assert.Null(result.Error);
            Assert.Equal(expected, pair.Job(id).State);
        }

        await Do("CJ-3", ControlJobCommand.HeadOfQueue, ControlJobState.Queued);
        Assert.Equal(["CJ-3", "CJ-1", "CJ-2"], pair.Manager.Queue);

        Assert.True(pair.Manager.Select("CJ-3").IsAccepted);
        await Do("CJ-3", ControlJobCommand.Deselect, ControlJobState.Queued);
        Assert.True(pair.Manager.Select("CJ-3").IsAccepted);
        Assert.True(pair.Manager.MaterialReady("CJ-3").IsAccepted);
        await Do("CJ-3", ControlJobCommand.Start, ControlJobState.Executing);
        await Do("CJ-3", ControlJobCommand.Pause, ControlJobState.Paused);
        await Do("CJ-3", ControlJobCommand.Resume, ControlJobState.Executing);
        await Do("CJ-3", ControlJobCommand.Stop, ControlJobState.Completed);
        Assert.Equal(ControlJobCompletion.Stopped, pair.Job("CJ-3").Completion);

        Assert.True(pair.Manager.Select("CJ-1").IsAccepted);
        Assert.True(pair.Manager.MaterialReady("CJ-1").IsAccepted);
        await Do("CJ-1", ControlJobCommand.Start, ControlJobState.Executing);
        await Do("CJ-1", ControlJobCommand.Abort, ControlJobState.Completed);
        Assert.Equal(ControlJobCompletion.Aborted, pair.Job("CJ-1").Completion);

        await Do("CJ-2", ControlJobCommand.Cancel, ControlJobState.Completed);
        Assert.Equal(ControlJobCompletion.Cancelled, pair.Job("CJ-2").Completion);
    }

    [Fact(Timeout = 15_000)]
    public async Task Everything_both_ends_send_fits_its_row()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ControlJobPair.Start(manager => manager.Create("CJ-1"));
        await pair.OpenAsync();

        using var one = SecsItem.U4(1);

        Assert.True((await pair.Commands.CommandAsync("CJ-1", ControlJobCommand.HeadOfQueue, cancellationToken: token)).IsAccepted);
        Assert.False((await pair.Commands.CommandAsync("CJ-1", ControlJobCommand.Pause, cancellationToken: token)).IsAccepted);
        Assert.False((await pair.Commands.CommandAsync("CJ-1", ControlJobCommand.Cancel, new("ACTION", one), token)).IsAccepted);

        Assert.Empty(pair.Witness.Mismatches);
        Assert.Empty(pair.Witness.NeverFilled);
        Assert.Empty(pair.Witness.EmptyInAnotherFormat);
        Assert.Equal([27, 28], pair.Witness.Seen.Select(seen => (int)seen.Function).Distinct().Order());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_refusal_says_which_kind_it_was_and_names_the_state()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ControlJobPair.Start(manager => manager.Create("CJ-1"));
        await pair.OpenAsync();

        var early = await pair.Commands.CommandAsync("CJ-1", ControlJobCommand.Start, cancellationToken: token);
        var missing = await pair.Commands.CommandAsync("CJ-404", ControlJobCommand.Start, cancellationToken: token);
        var unknown = await pair.Commands.CommandAsync("CJ-1", (ControlJobCommand)9, cancellationToken: token);
        var nought = await pair.Commands.CommandAsync("CJ-1", default, cancellationToken: token);

        Assert.Equal(ServiceErrorCodes.CommandNotValidForState, early.Error!.Code);
        Assert.Contains("Queued", early.Reason, StringComparison.Ordinal);
        Assert.Equal(ServiceErrorCodes.UnknownObjectInstance, missing.Error!.Code);
        Assert.Equal(ServiceErrorCodes.InvalidCommand, unknown.Error!.Code);
        Assert.Equal(ServiceErrorCodes.InvalidCommand, nought.Error!.Code);
        Assert.Equal(ControlJobState.Queued, pair.Job().State);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_parameter_is_taken_by_somebody_or_refused()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ControlJobPair.Start(manager => manager.Create("CJ-1"));
        await pair.OpenAsync();

        using var one = SecsItem.U1(1);
        var parameter = new ControlJobCommandParameter("ACTION", one);

        var refused = await pair.Commands.CommandAsync("CJ-1", ControlJobCommand.Cancel, parameter, token);

        Assert.Equal(ServiceErrorCodes.ParametersImproperlySpecified, refused.Error!.Code);
        Assert.Equal(ControlJobState.Queued, pair.Job().State);

        pair.Equipment.AcceptCommandParameter = (_, _, _) => new ServiceError(70, "not that one.");
        Assert.Equal(70u, (await pair.Commands.CommandAsync("CJ-1", ControlJobCommand.Cancel, parameter, token)).Error!.Code);
        Assert.Equal(ControlJobState.Queued, pair.Job().State);

        var asked = string.Empty;
        pair.Equipment.AcceptCommandParameter = (job, command, sent) =>
        {
            using var value = sent.CreateValue();
            asked = $"{job} {command} {sent.Name}={value.Format}:{value.FirstValueOrDefault<byte>()}";

            return null;
        };

        Assert.True((await pair.Commands.CommandAsync("CJ-1", ControlJobCommand.Cancel, parameter, token)).IsAccepted);
        Assert.Equal("CJ-1 Cancel ACTION=U1:1", asked);
        Assert.Equal(ControlJobState.Completed, pair.Job().State);

        Assert.Throws<ArgumentException>(() => new ControlJobCommandParameter(string.Empty, one));
        Assert.Throws<ArgumentException>(() => new ControlJobCommandParameter("ACTION", SecsItem.L()));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("an empty list for no parameter", null)]
    [InlineData("a parameter named by a number", null)]
    [InlineData("nothing", ServiceErrorCodes.SyntaxError)]
    [InlineData("two items", ServiceErrorCodes.SyntaxError)]
    [InlineData("a job named by a number", ServiceErrorCodes.SyntaxError)]
    [InlineData("a command in text", ServiceErrorCodes.SyntaxError)]
    [InlineData("two commands", ServiceErrorCodes.SyntaxError)]
    [InlineData("a command too large", ServiceErrorCodes.SyntaxError)]
    [InlineData("a bare parameter", ServiceErrorCodes.SyntaxError)]
    [InlineData("a parameter without a value", ServiceErrorCodes.SyntaxError)]
    [InlineData("a value without a name", ServiceErrorCodes.SyntaxError)]
    [InlineData("a value that is a list", ServiceErrorCodes.SyntaxError)]
    [InlineData("a list of parameters", ServiceErrorCodes.SyntaxError)]
    public async Task A_command_is_read_whole_or_refused(string shape, uint? expected)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ControlJobPair.Start(manager => manager.Create("CJ-1"));
        await pair.OpenAsync();

        List<string> names = [];
        pair.Equipment.AcceptCommandParameter = (_, _, parameter) =>
        {
            names.Add(parameter.Name);
            return null;
        };

        SecsItem Command(SecsItem? id = null, SecsItem? command = null, SecsItem? pair = null)
            => SecsItem.L(id ?? SecsItem.A("CJ-1"), command ?? SecsItem.U1(4), pair ?? SecsItem.L());

        using var primary = new SecsMessage(16, 27, replyExpected: true)
        {
            Item = shape switch
            {
                "nothing" => null,
                "two items" => SecsItem.L(SecsItem.A("CJ-1"), SecsItem.U1(4)),
                "a job named by a number" => Command(id: SecsItem.U4(1)),
                "a command in text" => Command(command: SecsItem.A("CANCEL")),
                "two commands" => Command(command: SecsItem.U1([4, 4])),
                "a command too large" => Command(command: SecsItem.U2(260)),
                "a bare parameter" => Command(pair: SecsItem.A("ACTION")),
                "a parameter without a value" => Command(pair: SecsItem.L(SecsItem.A("ACTION"))),
                "a value without a name" => Command(pair: SecsItem.L(SecsItem.A(string.Empty), SecsItem.U1(1))),
                "a value that is a list" => Command(pair: SecsItem.L(SecsItem.A("ACTION"), SecsItem.L())),
                "a list of parameters" => Command(pair: SecsItem.L(SecsItem.L(SecsItem.A("ACTION"), SecsItem.U1(1)))),
                "a parameter named by a number" => Command(pair: SecsItem.L(SecsItem.U2(7), SecsItem.U1(1))),
                _ => Command(),
            },
        };

        using var reply = await pair.HostLink.SendAsync(primary, token);

        Assert.Equal(expected is null, reply.Item!.Items[0].FirstValueOrDefault<bool>());
        Assert.Equal(expected is null ? 0 : 1, reply.Item.Items[1].Items[0].Count);
        Assert.Equal(expected is null, pair.Job().IsFinished);
        Assert.Equal(shape == "a parameter named by a number" ? ["7"] : [], names);

        if (expected is { } code)
        {
            Assert.Equal(code, reply.Item.Items[1].Items[0].FirstValueOrDefault<uint>());
        }
    }

    [Theory(Timeout = 15_000)]
    [InlineData("nothing")]
    [InlineData("bare")]
    [InlineData("a number for ACKA")]
    [InlineData("a bare error")]
    [InlineData("a list of errors")]
    public async Task An_answer_that_cannot_be_read_throws(string shape)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ControlJobPair.Start(answer: () => shape switch
        {
            "nothing" => null,
            "bare" => SecsItem.Boolean(true),
            "a number for ACKA" => SecsItem.L(SecsItem.U1(0), SecsItem.L()),
            "a bare error" => SecsItem.L(SecsItem.Boolean(true), SecsItem.U4(0)),
            _ => SecsItem.L(SecsItem.Boolean(false), SecsItem.L(SecsItem.L(SecsItem.U4(3), SecsItem.A("x")))),
        });

        await pair.OpenAsync();

        await Assert.ThrowsAsync<SecsException>(
            async () => await pair.Commands.CommandAsync("CJ-1", ControlJobCommand.Start, cancellationToken: token));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("yes and nothing", true, null, null)]
    [InlineData("yes and code nought", true, null, null)]
    [InlineData("no and nothing", false, null, null)]
    [InlineData("no and an empty pair", false, null, null)]
    [InlineData("no and only words", false, null, "busy")]
    [InlineData("no and code nought", false, 0u, "")]
    public async Task What_an_answer_leaves_out_stays_out(string shape, bool isAccepted, uint? code, string? text)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ControlJobPair.Start(answer: () => SecsItem.L(SecsItem.Boolean(isAccepted), shape switch
        {
            "yes and nothing" or "no and nothing" => SecsItem.L(),
            "no and an empty pair" => SecsItem.L(SecsItem.U4(), SecsItem.A(string.Empty)),
            "no and only words" => SecsItem.L(SecsItem.A(string.Empty), SecsItem.A("busy")),
            _ => SecsItem.L(SecsItem.U1(0), SecsItem.A(string.Empty)),
        }));

        await pair.OpenAsync();

        var result = await pair.Commands.CommandAsync("CJ-1", ControlJobCommand.Start, cancellationToken: token);

        Assert.Equal(isAccepted, result.IsAccepted);
        Assert.Equal((code, text), (result.Error?.Code, result.Error?.Text));
        Assert.Equal(text ?? string.Empty, result.Reason);
    }

    [Fact]
    public void Only_a_queued_job_can_be_moved_to_the_head_and_nothing_is_raised()
    {
        var manager = new ControlJobManager();
        Assert.True(manager.Create("CJ-1").IsAccepted);
        Assert.True(manager.Create("CJ-2").IsAccepted);

        var raised = 0;
        manager.JobStateChanged += (_, _) => raised++;

        Assert.True(manager.MoveToHead("CJ-2").IsAccepted);
        Assert.True(manager.MoveToHead("CJ-2").IsAccepted);
        Assert.Equal(["CJ-2", "CJ-1"], manager.Queue);
        Assert.Equal(0, raised);

        Assert.True(manager.Select("CJ-2").IsAccepted);
        Assert.Equal(ServiceErrorCodes.CommandNotValidForState, manager.MoveToHead("CJ-2").Error!.Code);
        Assert.Equal(["CJ-1"], manager.Queue);
        Assert.Equal(ServiceErrorCodes.UnknownObjectInstance, manager.MoveToHead("CJ-404").Error!.Code);
        Assert.Equal(ServiceErrorCodes.Busy, manager.Select("CJ-1").Error!.Code);
    }

    [Fact(Timeout = 15_000)]
    public async Task Null_arguments_are_rejected()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ControlJobPair.Start();

        Assert.Throws<ArgumentNullException>(() => new ControlJobEquipment(null!));
        Assert.Throws<ArgumentNullException>(() => new ControlJobHost(null!));
        Assert.Throws<ArgumentNullException>(() => pair.Manager.Command(null!, ControlJobCommand.Start));
        Assert.Throws<ArgumentNullException>(() => pair.Manager.MoveToHead(null!));
        await Assert.ThrowsAsync<ArgumentNullException>(
            async () => await pair.Commands.CommandAsync(null!, ControlJobCommand.Start, cancellationToken: token));
    }
}
