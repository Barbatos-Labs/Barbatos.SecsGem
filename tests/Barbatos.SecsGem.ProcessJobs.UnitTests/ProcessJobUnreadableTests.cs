// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;

namespace Barbatos.SecsGem.ProcessJobs.UnitTests;

/// <summary>Bodies this library would not write, in front of each end.</summary>
/// <remarks>
/// A job that is missing one of its slots is another job, so an equipment takes a request whole or
/// refuses it - and says that it could not read it, rather than that it did what was asked.
/// </remarks>
public sealed class ProcessJobUnreadableTests
{
    private static SecsItem Job(
        SecsItem? id = null,
        SecsItem? format = null,
        SecsItem? material = null,
        SecsItem? recipe = null,
        SecsItem? start = null,
        SecsItem? pause = null)
        => SecsItem.L(
            id ?? SecsItem.A("PJ-9"),
            format ?? SecsItem.B(13),
            material ?? SecsItem.L(SecsItem.L(SecsItem.A("CAR-1"), SecsItem.L(SecsItem.U1(1)))),
            recipe ?? Recipe(),
            start ?? SecsItem.Boolean(true),
            pause ?? SecsItem.L());

    private static SecsItem Recipe(SecsItem? method = null, SecsItem? id = null, SecsItem? variables = null)
        => SecsItem.L(method ?? SecsItem.U4(2), id ?? SecsItem.A("RECIPE-7"), variables ?? SecsItem.L());

    private static SecsItem? BrokenJob(string shape) => shape switch
    {
        "whole" => Job(),
        "slots in one array" => Job(material: SecsItem.L(SecsItem.L(SecsItem.A("CAR-1"), SecsItem.U1([1, 2])))),
        "material format in one byte unsigned" => Job(format: SecsItem.U1(13)),
        "no name" => Job(id: SecsItem.U4(1)),
        "material format in text" => Job(format: SecsItem.A("EA")),
        "material format reserved" => Job(format: SecsItem.B(15), material: SecsItem.L()),
        "material format nought" => Job(format: SecsItem.B(0), material: SecsItem.L()),
        "carriers without slots" => Job(material: SecsItem.L(SecsItem.A("CAR-1"))),
        "substrates with slots" => Job(format: SecsItem.B(14)),
        "a slot that is text" => Job(material: SecsItem.L(SecsItem.L(SecsItem.A("CAR-1"), SecsItem.L(SecsItem.U1(1), SecsItem.A("2"))))),
        "a slot too large" => Job(material: SecsItem.L(SecsItem.L(SecsItem.A("CAR-1"), SecsItem.L(SecsItem.U2(257))))),
        "a carrier with no name" => Job(material: SecsItem.L(SecsItem.L(SecsItem.U1(1), SecsItem.L()))),
        "bare material" => Job(format: SecsItem.B(14), material: SecsItem.A("W01")),
        "a recipe method nobody has" => Job(recipe: Recipe(method: SecsItem.U4(3))),
        "a recipe that is a number" => Job(recipe: Recipe(id: SecsItem.U4(7))),
        "a variable without a value" => Job(recipe: Recipe(variables: SecsItem.L(SecsItem.L(SecsItem.A("TEMP"))))),
        "a variable that is a list" => Job(recipe: Recipe(variables: SecsItem.L(SecsItem.L(SecsItem.A("TEMP"), SecsItem.L())))),
        "a start method that is a number" => Job(start: SecsItem.U1(1)),
        "two start methods" => Job(start: SecsItem.Boolean([true, false])),
        "a material format past a byte" => Job(format: SecsItem.U4(256 + 13)),
        "a pause event below nought" => Job(pause: SecsItem.L(SecsItem.I4(-7))),
        "a pause event that is two" => Job(pause: SecsItem.L(SecsItem.U4([7, 8]))),
        "a bare pause event" => Job(pause: SecsItem.U4(7)),
        "a pause event that is text" => Job(pause: SecsItem.L(SecsItem.U4(7), SecsItem.A("X"))),
        "one item short" => SecsItem.L(SecsItem.A("PJ-9"), SecsItem.B(14), SecsItem.L(), Recipe(), SecsItem.Boolean(true)),
        _ => null,
    };

    [Theory(Timeout = 15_000)]
    [InlineData("whole", true)]
    [InlineData("slots in one array", true)]
    [InlineData("material format in one byte unsigned", true)]
    [InlineData("no name", false)]
    [InlineData("material format in text", false)]
    [InlineData("material format reserved", false)]
    [InlineData("material format nought", false)]
    [InlineData("carriers without slots", false)]
    [InlineData("substrates with slots", false)]
    [InlineData("a slot that is text", false)]
    [InlineData("a slot too large", false)]
    [InlineData("a carrier with no name", false)]
    [InlineData("bare material", false)]
    [InlineData("a recipe method nobody has", false)]
    [InlineData("a recipe that is a number", false)]
    [InlineData("a variable without a value", false)]
    [InlineData("a variable that is a list", false)]
    [InlineData("a start method that is a number", false)]
    [InlineData("two start methods", false)]
    [InlineData("a material format past a byte", false)]
    [InlineData("a pause event below nought", false)]
    [InlineData("a pause event that is two", false)]
    [InlineData("a bare pause event", false)]
    [InlineData("a pause event that is text", false)]
    [InlineData("one item short", false)]
    [InlineData("nothing", false)]
    public async Task A_create_is_read_whole_or_refused(string shape, bool isRead)
    {
        await using var pair = ProcessJobPair.Start();
        await pair.OpenAsync();

        // S16F11 with it, and S16F15 with it behind one that is whole - which is not created either.
        var broken = BrokenJob(shape);
        SecsItem alone = broken is { IsList: true }
            ? SecsItem.L([SecsItem.U4(1), .. BrokenJob(shape)!.Items.ToArray()])
            : SecsItem.L();

        using var one = await AskAsync(pair, TestContext.Current.CancellationToken, 11, alone);

        Assert.Equal(isRead, one.Item!.Items[1].Items[0].FirstValueOrDefault<bool>());

        if (!isRead)
        {
            // The job it was about is named in the refusal, where the name was one of the things read.
            Assert.Equal(broken is { Count: > 0 } && shape != "no name" ? "PJ-9" : string.Empty, one.Item.Items[0].GetString());
            AssertSyntaxError(one.Item.Items[1]);
            Assert.Empty(pair.Manager.Jobs);
        }
        else
        {
            Assert.Equal(shape == "slots in one array" ? 2 : 1, pair.Job("PJ-9").Material.Carriers[0].Slots.Count);
            Assert.True(pair.Manager.Dequeue("PJ-9").IsAccepted);
        }

        using var many = await AskAsync(
            pair,
            TestContext.Current.CancellationToken,
            15,
            SecsItem.L(SecsItem.U4(1), SecsItem.L(Job(id: SecsItem.A("PJ-8")), broken ?? SecsItem.A("x"))));

        Assert.Equal(isRead ? 2 : 0, many.Item!.Items[0].Count);
        Assert.Equal(isRead ? 2 : 0, pair.Manager.Jobs.Count);

        if (!isRead)
        {
            AssertSyntaxError(many.Item.Items[1]);
        }
    }

    [Theory(Timeout = 15_000)]
    [InlineData(1, "bare")]
    [InlineData(1, "a DATAID that is text")]
    [InlineData(3, "bare")]
    [InlineData(3, "slots")]
    [InlineData(5, "bare")]
    [InlineData(5, "no command")]
    [InlineData(5, "a parameter without a value")]
    [InlineData(17, "bare")]
    [InlineData(17, "a number among names")]
    [InlineData(23, "bare")]
    [InlineData(23, "a variable that is a list")]
    [InlineData(25, "bare")]
    [InlineData(25, "a number among names")]
    [InlineData(25, "a start method that is a number")]
    [InlineData(29, "bare")]
    [InlineData(29, "nought")]
    [InlineData(29, "four")]
    public async Task A_request_that_cannot_be_read_changes_nothing_and_says_so(byte function, string shape)
    {
        await using var pair = ProcessJobPair.Start(manager => manager.Create("PJ-1", "RECIPE-7", null, true, ("TEMP", "250")));
        await pair.OpenAsync();

        var names = SecsItem.L(SecsItem.A("PJ-1"), SecsItem.U4(2));
        var body = (function, shape) switch
        {
            (1, "a DATAID that is text") => SecsItem.L(SecsItem.A("x"), SecsItem.U4(1)),
            (3, "slots") => SecsItem.L(
                SecsItem.U4(1),
                SecsItem.B(13),
                SecsItem.L(SecsItem.L(SecsItem.A("CAR-1"), SecsItem.L())),
                Recipe(),
                SecsItem.Boolean(true)),
            (5, "no command") => SecsItem.L(SecsItem.U4(1), SecsItem.A("PJ-1"), SecsItem.U1(1), SecsItem.L()),
            (5, "a parameter without a value") => SecsItem.L(
                SecsItem.U4(1),
                SecsItem.A("PJ-1"),
                SecsItem.A("CANCEL"),
                SecsItem.L(SecsItem.L(SecsItem.A("X")))),
            (17, "a number among names") => names,
            (23, "a variable that is a list") => SecsItem.L(
                SecsItem.A("PJ-1"),
                SecsItem.L(SecsItem.L(SecsItem.A("TEMP"), SecsItem.A("1")), SecsItem.L(SecsItem.A("X"), SecsItem.L()))),
            (25, "a number among names") => SecsItem.L(names, SecsItem.Boolean(false)),
            (25, "a start method that is a number") => SecsItem.L(SecsItem.L(SecsItem.A("PJ-1")), SecsItem.U1(0)),
            (29, "nought") => SecsItem.U1(0),
            (29, "four") => SecsItem.U1(4),
            _ => SecsItem.A("PJ-1"),
        };

        using var reply = await AskAsync(pair, TestContext.Current.CancellationToken, function, body);

        switch (function)
        {
            case 1:
                Assert.Equal((byte)ProcessJobGrant.DuplicateDataId, reply.Item!.FirstValueOrDefault<byte>());
                break;

            case 29:
                Assert.Equal(SecsFormat.Boolean, reply.Item!.Format);
                Assert.False(reply.Item.FirstValueOrDefault<bool>());
                break;

            case 23:
                AssertSyntaxError(reply.Item!);
                break;

            default:
                AssertSyntaxError(reply.Item!.Items[1]);
                break;
        }

        var job = pair.Job();

        Assert.Equal(ProcessJobState.Queued, job.State);
        Assert.True(job.StartsAutomatically);
        Assert.Equal(["TEMP=250"], job.Variables());
        Assert.Equal(ProcessJobMaterialOrder.ArrivalSequence, pair.Manager.MaterialOrder);
        Assert.Single(pair.Manager.Jobs);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_length_no_number_here_holds_is_no_space_and_not_a_smaller_length()
    {
        await using var pair = ProcessJobPair.Start();
        await pair.OpenAsync();

        pair.Equipment.AnswerMultiBlockInquiry = (_, _) => ProcessJobGrant.Granted;

        using var reply = await AskAsync(pair, TestContext.Current.CancellationToken, 1, SecsItem.L(SecsItem.U4(1), SecsItem.U8(1ul << 33)));

        Assert.Equal((byte)ProcessJobGrant.NoSpace, reply.Item!.FirstValueOrDefault<byte>());
    }

    [Fact(Timeout = 15_000)]
    public async Task A_parameter_named_by_a_number_is_named_by_its_digits()
    {
        await using var pair = ProcessJobPair.Start(manager => manager.Create("PJ-1", "RECIPE-7"));
        await pair.OpenAsync();

        var asked = string.Empty;
        pair.Equipment.AcceptCommandParameters = (_, _, parameters) =>
        {
            asked = parameters[0].Name;
            return null;
        };

        using var reply = await AskAsync(
            pair,
            TestContext.Current.CancellationToken,
            5,
            SecsItem.L(
                SecsItem.U4(1),
                SecsItem.A("PJ-1"),
                SecsItem.A("CANCEL"),
                SecsItem.L(SecsItem.L(SecsItem.U2(12), SecsItem.Boolean(true)))));

        Assert.True(reply.Item!.Items[1].Items[0].FirstValueOrDefault<bool>());
        Assert.Equal("12", asked);
    }

    /// <summary>A reply the host cannot read is not an acceptance, a refusal or an empty list.</summary>
    [Theory(Timeout = 15_000)]
    [InlineData("nothing")]
    [InlineData("bare")]
    [InlineData("a number for ACKA")]
    [InlineData("an error that is no pair")]
    [InlineData("a job with no name")]
    public async Task A_reply_that_cannot_be_read_throws(string shape)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ProcessJobPair.Start(answer: transaction =>
        {
            SecsItem Result(SecsItem? ok = null, SecsItem? errors = null)
                => SecsItem.L(ok ?? SecsItem.Boolean(true), errors ?? SecsItem.L());

            var isPlain = transaction.F is 23;
            var isMany = transaction.F is 15 or 17 or 25;
            var name = SecsItem.A("PJ-1");

            SecsItem Around(SecsItem result, SecsItem? job = null)
                => isPlain ? result : SecsItem.L(isMany ? SecsItem.L(job ?? name) : job ?? name, result);

            return new SecsMessage(16, (byte)(transaction.F + 1), replyExpected: false)
            {
                Item = (shape, transaction.F) switch
                {
                    ("nothing", _) => null,
                    ("bare", _) => SecsItem.A("yes"),
                    (_, 19) => SecsItem.L(SecsItem.L(SecsItem.U1(1), SecsItem.U1(0))),
                    (_, 1 or 21 or 29) => SecsItem.L(),
                    ("a number for ACKA", _) => Around(Result(ok: SecsItem.U1(0))),
                    ("an error that is no pair", _) => Around(Result(errors: SecsItem.L(SecsItem.U4(3)))),
                    _ => isPlain ? SecsItem.L() : Around(Result(), SecsItem.U4(1)),
                },
            };
        });

        await pair.OpenAsync();

        var definition = new ProcessJobDefinition { ProcessJobId = "PJ-1", RecipeId = "RECIPE-7" };

        Func<Task>[] asks =
        [
            async () => await pair.Host.InquireAsync(1, 1, token),
            async () => await pair.Host.CreateAsync(definition, token),
            async () => await pair.Host.CreateUnnamedAsync(new ProcessJobDefinition { RecipeId = "R" }, token),
            async () => await pair.Host.CreateAllAsync([definition], token),
            async () => await pair.Host.CommandAsync("PJ-1", "START", cancellationToken: token),
            async () => await pair.Host.DequeueAsync(["PJ-1"], token),
            async () => await pair.Host.ListAsync(token),
            async () => await pair.Host.GetSpaceAsync(token),
            async () => await pair.Host.SetRecipeVariablesAsync("PJ-1", [], token),
            async () => await pair.Host.SetStartMethodAsync(["PJ-1"], true, token),
            async () => await pair.Host.SetMaterialOrderAsync(ProcessJobMaterialOrder.ArrivalSequence, token),
        ];

        foreach (var ask in asks)
        {
            await Assert.ThrowsAsync<SecsException>(ask);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task A_code_with_no_name_is_a_code_and_not_the_nearest_one()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = ProcessJobPair.Start(answer: transaction => new SecsMessage(16, (byte)(transaction.F + 1), false)
        {
            Item = transaction.F switch
            {
                1 => SecsItem.B(63),
                3 => SecsItem.L(SecsItem.A(string.Empty), SecsItem.L(SecsItem.Boolean(true), SecsItem.L())),
                19 => SecsItem.L(
                    SecsItem.L(SecsItem.A("PJ-1"), SecsItem.U1(5)),
                    SecsItem.L(SecsItem.A("PJ-2"), SecsItem.A("x"))),
                _ => SecsItem.L(
                    SecsItem.A("PJ-1"),
                    SecsItem.L(
                        SecsItem.Boolean(false),
                        SecsItem.L(SecsItem.L(SecsItem.A("x"), SecsItem.A("why")), SecsItem.L(SecsItem.U1(3), SecsItem.U1(1))))),
            },
        });

        await pair.OpenAsync();

        Assert.Equal(ProcessJobGrant.Other, await pair.Host.InquireAsync(1, 1, token));

        var jobs = await pair.Host.ListAsync(token);

        Assert.Equal([(null, (byte?)5), (null, null)], jobs.Select(job => (job.State, job.StateCode)));

        var refused = await pair.Host.CommandAsync("PJ-1", "START", cancellationToken: token);

        // The list of errors is as long as it was, whatever could be read of each.
        Assert.Equal([(null, "why"), (3u, string.Empty)], refused.Errors.Select(error => (error.Code, error.Text)));
        Assert.Equal("no code why", refused.Errors[0].ToString());

        // An accepted job with no name is one the host could never ask about again.
        await Assert.ThrowsAsync<SecsException>(
            async () => await pair.Host.CreateUnnamedAsync(new ProcessJobDefinition { RecipeId = "R" }, token));
    }

    [Theory(Timeout = 15_000)]
    [InlineData(7, "bare")]
    [InlineData(7, "a number for ACKA")]
    [InlineData(7, "no job")]
    [InlineData(9, "bare")]
    [InlineData(9, "no job")]
    [InlineData(9, "a variable that is no pair")]
    public async Task A_report_that_cannot_be_read_is_confirmed_and_raised_to_nobody(byte function, string shape)
    {
        await using var pair = ProcessJobPair.Start();
        await pair.OpenAsync();

        var raised = 0;
        pair.Host.Alerted += (_, _) => raised++;
        pair.Host.EventNotified += (_, _) => raised++;

        var time = SecsItem.A("2026122223595812");
        var job = shape == "no job" ? SecsItem.U4(1) : SecsItem.A("PJ-1");
        var body = (function, shape) switch
        {
            (_, "bare") => SecsItem.A("PJ-1"),
            (7, "a number for ACKA") => SecsItem.L(time, job, SecsItem.U4(1), SecsItem.L(SecsItem.U1(0), SecsItem.L())),
            (7, _) => SecsItem.L(time, job, SecsItem.U4(1), SecsItem.L(SecsItem.Boolean(true), SecsItem.L())),
            (_, "no job") => SecsItem.L(SecsItem.U4(1), time, job, SecsItem.L()),
            _ => SecsItem.L(SecsItem.U4(1), time, job, SecsItem.L(SecsItem.U4(1))),
        };

        using var primary = new SecsMessage(16, function, replyExpected: true) { Item = body };
        using var reply = await pair.EquipmentLink.SendAsync(primary, TestContext.Current.CancellationToken);

        Assert.Equal(function + 1, reply.F);
        Assert.Null(reply.Item);
        Assert.Equal(0, raised);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("2026122223595812", 120)]
    [InlineData("20261222235958", 0)]
    [InlineData("261222235958", 0)]
    [InlineData("2026-12-22T23:59:58.12Z", 120)]
    [InlineData("2026-12-23T06:59:58.12+07:00", 120)]
    [InlineData("yesterday", null)]
    public async Task What_a_report_says_beside_the_job_may_be_unreadable_and_is_then_said_so(string time, int? milliseconds)
    {
        await using var pair = ProcessJobPair.Start();
        await pair.OpenAsync();

        ProcessJobEventEventArgs? seen = null;
        ProcessJobAlertEventArgs? alert = null;
        pair.Host.EventNotified += (_, happened) => seen = happened;
        pair.Host.Alerted += (_, reached) => alert = reached;

        using var primary = new SecsMessage(16, 9, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.U4(300),
                SecsItem.A(time),
                SecsItem.A("PJ-1"),
                SecsItem.L(SecsItem.L(SecsItem.A("X"), SecsItem.U1(4)), SecsItem.L(SecsItem.U1(1), SecsItem.U1(5)))),
        };

        using var second = new SecsMessage(16, 7, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.A(time),
                SecsItem.A("PJ-1"),
                SecsItem.U4(6),
                SecsItem.L(SecsItem.Boolean(true), SecsItem.L())),
        };

        using var one = await pair.EquipmentLink.SendAsync(primary, TestContext.Current.CancellationToken);
        using var two = await pair.EquipmentLink.SendAsync(second, TestContext.Current.CancellationToken);

        DateTime? expected = milliseconds is { } fraction
            ? new DateTime(2026, 12, 22, 23, 59, 58, fraction, DateTimeKind.Utc)
            : null;

        Assert.Equal(expected, seen!.At);
        Assert.Equal((null, 300u), (seen.Event, seen.EventCode));
        Assert.Equal([null, 1u], seen.Variables.Select(variable => variable.VariableId));
        Assert.Equal((expected, null, 6u), (alert!.At, alert.Milestone, alert.MilestoneCode));
    }

    /// <summary>A code past a byte is not the one it would narrow to.</summary>
    [Theory(Timeout = 15_000)]
    [InlineData(2u, ProcessJobEvent.StateChange, ProcessJobMilestone.Processing)]
    [InlineData(3u, null, ProcessJobMilestone.ProcessingComplete)]
    [InlineData(6u, null, null)]
    [InlineData(258u, null, null)]
    public async Task A_report_with_a_code_nobody_named_keeps_the_code(uint code, ProcessJobEvent? named, ProcessJobMilestone? reached)
    {
        await using var pair = ProcessJobPair.Start();
        await pair.OpenAsync();

        ProcessJobEventEventArgs? seen = null;
        ProcessJobAlertEventArgs? alert = null;
        pair.Host.EventNotified += (_, happened) => seen = happened;
        pair.Host.Alerted += (_, args) => alert = args;

        using var happened = new SecsMessage(16, 9, replyExpected: true)
        {
            Item = SecsItem.L(SecsItem.U4(code), SecsItem.A(string.Empty), SecsItem.A("PJ-1"), SecsItem.L()),
        };

        using var alerted = new SecsMessage(16, 7, replyExpected: true)
        {
            Item = SecsItem.L(
                SecsItem.A(string.Empty),
                SecsItem.A("PJ-1"),
                SecsItem.U4(code),
                SecsItem.L(SecsItem.Boolean(true), SecsItem.L())),
        };

        using var one = await pair.EquipmentLink.SendAsync(happened, TestContext.Current.CancellationToken);
        using var two = await pair.EquipmentLink.SendAsync(alerted, TestContext.Current.CancellationToken);

        Assert.Equal((named, code), (seen!.Event, seen.EventCode));
        Assert.Equal((reached, code), (alert!.Milestone, alert.MilestoneCode));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_error_with_no_code_arrives_with_none_and_not_with_no_error()
    {
        await using var pair = ProcessJobPair.Start(manager => manager.CheckDefinition = _ => new ServiceError(null, "not today."));
        await pair.OpenAsync();

        var refused = await pair.Host.CreateAsync(
            new ProcessJobDefinition { ProcessJobId = "PJ-1", RecipeId = "RECIPE-7" },
            TestContext.Current.CancellationToken);

        Assert.False(refused.IsAccepted);
        Assert.Null(Assert.Single(refused.Errors).Code);
        Assert.Empty(pair.Witness.Mismatches);
    }

    private static async Task<SecsMessage> AskAsync(ProcessJobPair pair, CancellationToken token, byte function, SecsItem body)
    {
        using var primary = new SecsMessage(16, function, replyExpected: true) { Item = body };

        return await pair.HostLink.SendAsync(primary, token);
    }

    private static void AssertSyntaxError(SecsItem result)
    {
        Assert.False(result.Items[0].FirstValueOrDefault<bool>());
        Assert.Equal(
            ServiceErrorCodes.SyntaxError,
            result.Items[1].Items[0].Items[0].FirstValueOrDefault<uint>());
    }
}
