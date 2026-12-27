// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Buffers;
using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.ProcessDefinitions.UnitTests;

/// <summary>What crosses the wire, held against the catalogue and against what was meant.</summary>
public sealed class PdeWireTests
{
    private const string Uid = "ABCD0123-62CC-404B-BBBF-BF3E3BBB1374";
    private const string Other = "12345678-1234-1234-1234-123456789ABC";
    private const string Tcid = "FF478F2D-E398-449A-93D4-62B072789FED";

    public static TheoryData<byte> Functions => [1, 3, 5, 7, 9, 11, 13, 15, 17, 19];

    [Fact(Timeout = 15_000)]
    public async Task Everything_goes_there_and_back_as_the_catalogue_has_it()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await PdePair.OpenAsync();

        foreach (var (asking, answering) in new[] { (pair.Host, pair.MachineSide), (pair.Machine, pair.HostSide) })
        {
            answering.Listing = new PdeListing
            {
                Text = "Two of them.",
                Elements =
                [
                    new PdeDescription(Uid, [new PdeAttributeValue(PdeAttribute.Name, "etch"), new PdeAttributeValue(PdeAttribute.Executable, PdeValue.From(true))]),
                    new PdeDescription(Other, []),
                ],
            };

            var listing = await asking.ListAsync(
                new PdeQuery
                {
                    Conditions = [new PdeCondition(PdeAttribute.Name, PdeComparison.Contains, "etch"), new PdeCondition(PdeAttribute.Executable, PdeComparison.EqualTo, PdeValue.From(true))],
                    Attributes = [PdeAttribute.Name, PdeAttribute.Checksum],
                },
                token);
            Assert.Equal("list Name,Checksum where Name Contains etch and Executable EqualTo <BOOLEAN [1]>", Last(answering));
            Assert.Equal((true, "Two of them.", Uid, Other), (listing.IsSuccessful, listing.Text, listing.Elements[0].Uid, listing.Elements[1].Uid));
            Assert.Equal("etch", listing.Elements[0].Find(PdeAttribute.Name)?.Text);
            using (var flag = listing.Elements[0].Find(PdeAttribute.Executable)!.CreateItem())
            {
                Assert.True(flag.FirstValueOrDefault<bool>());
            }

            Assert.Empty(listing.Elements[1].Attributes);

            answering.Container = new PdeContainer { ContainerId = Tcid, Outcomes = [new(Uid, PdeGetStatus.Given, "Here."), new(Other, PdeGetStatus.Locked, "Not now.")] };

            foreach (var isHeader in new[] { true, false })
            {
                var given = isHeader ? await asking.GetHeadersAsync([Uid, Other], token) : await asking.GetAsync([Uid, Other], token);
                Assert.Equal($"{(isHeader ? "headers of" : "get")} {Uid},{Other}", Last(answering));
                Assert.Equal((Tcid, false), (given.ContainerId, given.IsComplete));
                Assert.Equal([new(Uid, PdeGetStatus.Given, "Here."), new(Other, PdeGetStatus.Locked, "Not now.")], given.Outcomes);
            }

            answering.Permission = new PdePermission(PdePermissionStatus.InsufficientStorage, "The disk is full.");
            Assert.Equal(answering.Permission, await asking.RequestToSendAsync(Tcid, 5_000_000_000, token));
            Assert.Equal($"allow {Tcid} of 5000000000", Last(answering));

            answering.Report = new PdeContainerReport { Result = 1, Elements = [new(Uid, PdeSendStatus.FailedVerification, PdeVerifyStatus.SyntaxError, "Line 4.")] };
            pair.Reports.Clear();
            await asking.SendAsync(Tcid, token);
            await PdePair.WaitUntilAsync(() => !pair.Reports.IsEmpty, "the report");
            Assert.Equal($"take {Tcid}", Last(answering));
            var report = Assert.Single(pair.Reports);
            Assert.Equal((Tcid, (byte?)1), (report.ContainerId, report.Result));
            Assert.Equal([new PdeReceived(Uid, PdeSendStatus.FailedVerification, PdeVerifyStatus.SyntaxError, "Line 4.")], report.Elements);

            Assert.Equal(PdeGrant.Granted, await asking.InquireAsync(16 * 1024 * 1024, token));
            Assert.Equal(PdeGrant.NoSpace, await asking.InquireAsync((16 * 1024 * 1024) + 1, token));
        }

        var machine = pair.MachineSide;

        machine.Deletions = [new(Uid, PdeDeleteStatus.Deleted, "Gone."), new(Other, PdeDeleteStatus.NotFound)];
        Assert.Equal(machine.Deletions, await pair.Host.DeleteAsync([Uid, Other], token));
        Assert.Equal($"delete {Uid},{Other}", Last(machine));

        machine.Resolution = new PdeResolution
        {
            Map = [new PdeReference(Other, Uid)],
            Outcomes = [new(Uid, PdeResolveStatus.Resolved, "Found."), new(Other, PdeResolveStatus.ResolutionDenied)],
        };
        var resolution = await pair.Host.ResolveAsync(Uid, [new PdeReference("G", "M")], token);
        Assert.Equal($"resolve {Uid} with G=M", Last(machine));
        Assert.Equal(machine.Resolution.Map, resolution.Map);
        Assert.Equal(machine.Resolution.Outcomes, resolution.Outcomes);
        await pair.Host.ResolveAsync(Uid, cancellationToken: token);
        Assert.Equal($"resolve {Uid} with ", Last(machine));

        foreach (var isSuccessful in new[] { true, false })
        {
            machine.Verification = new PdeVerificationResult { IsSuccessful = isSuccessful, Outcomes = [new(Uid, isSuccessful ? PdeVerifyStatus.Verified : PdeVerifyStatus.ContentError, "Seen.")] };
            var request = new PdeVerifyRequest
            {
                Target = Uid,
                InputMap = [new PdeReference("G", "M")],
                Verification = isSuccessful ? PdeVerification.Checksum : PdeVerification.Complete,
                Depth = isSuccessful ? PdeVerificationDepth.WithReferences : PdeVerificationDepth.TargetOnly,
            };
            var verified = await pair.Host.VerifyAsync(request, token);
            Assert.Equal($"verify {request.Verification} {request.Depth} {Uid} with G=M", Last(machine));
            Assert.Equal((isSuccessful, machine.Verification.Outcomes[0]), (verified.IsSuccessful, Assert.Single(verified.Outcomes)));
        }

        // Whether it is all right is the machine's word, and not what the codes add up to.
        machine.Verification = new PdeVerificationResult { IsSuccessful = true, Outcomes = [new(Uid, PdeVerifyStatus.ChecksumError)] };
        Assert.True((await pair.Host.VerifyAsync(new PdeVerifyRequest { Target = Uid }, token)).IsSuccessful);

        Assert.Empty(pair.Witness.Mismatches);
        Assert.Empty(pair.Witness.NeverFilled);
        Assert.Empty(pair.Witness.EmptyInAnotherFormat);
        Assert.Equal(Enumerable.Range(1, 20), pair.Witness.Seen.Select(static one => (int)one.Function).Distinct().Order());
        Assert.Empty(pair.HostLog.From(LogLevel.Warning).Concat(pair.MachineLog.From(LogLevel.Warning)));
    }

    // ------------------------------------------------------------------ containers

    [Fact(Timeout = 15_000)]
    public async Task A_container_is_read_after_the_answer_and_other_questions_are_answered_meanwhile()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await PdePair.OpenAsync();
        var arrival = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        pair.MachineSide.Arrival = arrival.Task;
        pair.MachineSide.Report = new PdeContainerReport { ContainerId = "another", Elements = [new(Uid)] };

        await pair.Host.SendAsync(Tcid, token);
        Assert.Equal(PdeGrant.Granted, await pair.Host.InquireAsync(1, token));
        Assert.Empty(pair.Reports);

        arrival.SetResult();
        await PdePair.WaitUntilAsync(() => !pair.Reports.IsEmpty, "the report");

        // Under the name it was sent by, whatever the application calls it.
        var report = Assert.Single(pair.Reports);
        Assert.Equal((Tcid, null, true), (report.ContainerId, report.Result, report.IsSuccessful));
        Assert.Equal(new PdeReceived(Uid, PdeSendStatus.Taken, PdeVerifyStatus.NotVerified), Assert.Single(report.Elements));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_library_that_keeps_the_thread_does_not_keep_the_link()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await PdePair.OpenAsync();
        using var hold = new ManualResetEventSlim();
        pair.MachineSide.Hold = hold;

        await pair.Host.SendAsync(Tcid, token);

        try
        {
            Assert.Equal(PdeGrant.Granted, await pair.Host.InquireAsync(1, token));
            Assert.Empty(pair.Reports);
        }
        finally
        {
            hold.Set();
        }

        await PdePair.WaitUntilAsync(() => !pair.Reports.IsEmpty, "the report");
    }

    [Fact(Timeout = 15_000)]
    public async Task A_container_that_could_not_be_taken_is_reported()
    {
        await using var pair = await PdePair.OpenAsync();
        pair.MachineSide.Failure = new IOException("no disk");

        await pair.Host.SendAsync(Tcid, TestContext.Current.CancellationToken);
        await PdePair.WaitUntilAsync(() => !pair.Reports.IsEmpty, "the report");

        var report = Assert.Single(pair.Reports);
        Assert.Equal((Tcid, false), (report.ContainerId, report.IsSuccessful));
        Assert.Equal(new PdeReceived(string.Empty, PdeSendStatus.OtherError, PdeVerifyStatus.NotVerified, "It failed."), Assert.Single(report.Elements));
        Assert.Single(pair.MachineLog.From(LogLevel.Error));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_link_that_is_lost_ends_the_reading()
    {
        var pair = await PdePair.OpenAsync();
        pair.MachineSide.Arrival = new TaskCompletionSource().Task;

        await pair.Host.SendAsync(Tcid, TestContext.Current.CancellationToken);
        await pair.DisposeAsync();

        await PdePair.WaitUntilAsync(() => pair.MachineLog.From(LogLevel.Warning).Any(static line => line.Contains("could not be reported", StringComparison.Ordinal)), "the log");
        Assert.Empty(pair.MachineLog.From(LogLevel.Error));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_report_is_read_in_either_of_its_two_forms()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await PdePair.OpenAsync();

        SecsItem Entry(string uid) => L(A(uid), U1(0), U1(11), A("ok"));

        // Three entries make a list as long as the other form.
        (Func<SecsItem?> Body, string? Container, byte? Result, int Count)[] readable =
        [
            (() => L(A(Tcid), U1(3), L(Entry("a"))), Tcid, 3, 1),
            (() => L(A(Tcid), SecsItem.B(3), L(Entry("a"), Entry("b"))), Tcid, 3, 2),
            (() => L(A(Tcid), U1(), L(Entry("a"))), Tcid, null, 1),
            (() => L(A(""), U1(0), L()), null, 0, 0),
            (() => L(Entry("a"), Entry("b"), Entry("c")), null, null, 3),
            (() => L(Entry("a")), null, null, 1),
            (() => L(), null, null, 0),
        ];

        foreach (var (body, container, result, count) in readable)
        {
            pair.Reports.Clear();
            using var reply = await pair.SendAsync(13, body(), token);
            Assert.Equal((14, null), (reply.F, reply.Item));
            var report = Assert.Single(pair.Reports);
            Assert.Equal((container, result, count), (report.ContainerId, report.Result, report.Elements.Count));
        }

        pair.Reports.Clear();

        Func<SecsItem?>[] unreadable =
        [
            static () => null,
            static () => A(Tcid),
            () => L(U1(1), U1(3), L(Entry("a"))),
            () => L(A(Tcid), A("ok"), L(Entry("a"))),
            () => L(A(Tcid), L(), L(Entry("a"))),
            () => L(A(Tcid), SecsItem.U1(1, 2), L(Entry("a"))),
            static () => L(A(Tcid), U1(3), A("a")),
            static () => L(A(Tcid), U1(3)),
            () => L(A(Tcid), U1(3), L(Entry("a"), L(A("b"), U1(0), U1(11)))),
            () => L(Entry("a"), L(U1(1), U1(0), U1(11), A("ok"))),
            static () => L(L(A("a"), A("0"), U1(11), A("ok"))),
            static () => L(L(A("a"), U1(0), A("11"), A("ok"))),
            static () => L(L(A("a"), U1(0), U1(11), U1(1))),
        ];

        foreach (var body in unreadable)
        {
            using var reply = await pair.SendAsync(13, body(), token);
            Assert.Equal((14, null), (reply.F, reply.Item));
        }

        Assert.Empty(pair.Reports);
        Assert.Equal(unreadable.Length, pair.MachineLog.From(LogLevel.Warning).Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_handler_that_throws_does_not_take_the_answer_with_it()
    {
        await using var pair = await PdePair.OpenAsync();
        pair.Machine.Reported += static (_, _) => throw new InvalidOperationException("no");

        await pair.Host.ReportAsync(new PdeContainerReport { Elements = [new(Uid)] }, TestContext.Current.CancellationToken);

        Assert.Single(pair.Reports);
        Assert.Single(pair.MachineLog.From(LogLevel.Error));
    }

    // ------------------------------------------------------------------ what an application says

    [Fact(Timeout = 15_000)]
    public async Task The_answer_has_what_was_asked_about_in_the_order_it_was_asked()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await PdePair.OpenAsync();

        pair.MachineSide.Deletions = [new("b", PdeDeleteStatus.Locked, new string('x', 81)), new("X", PdeDeleteStatus.Deleted), new("A", PdeDeleteStatus.Deleted)];

        Assert.Equal(
            [
                new("a", PdeDeleteStatus.Deleted),
                new("c", PdeDeleteStatus.OtherError, "Nothing was said about it."),
                new("b", PdeDeleteStatus.Locked, new string('x', 80)),
                new("a", PdeDeleteStatus.Deleted),
            ],
            await pair.Host.DeleteAsync(["a", "c", "b", "a"], token));

        // Nothing is in it, so there is nothing to read.
        pair.MachineSide.Container = new PdeContainer { ContainerId = Tcid, Outcomes = [new("a", PdeGetStatus.NotFound)] };
        var none = await pair.Host.GetAsync(["a", "b"], token);
        Assert.Null(none.ContainerId);
        Assert.Equal([new("a", PdeGetStatus.NotFound), new("b", PdeGetStatus.OtherError, "Nothing was said about it.")], none.Outcomes);

        // Something is, and nobody says where.
        foreach (var name in new[] { null, "" })
        {
            pair.MachineSide.Container = new PdeContainer { ContainerId = name, Outcomes = [new("a", PdeGetStatus.Given)] };
            var lost = await pair.Host.GetAsync(["a"], token);
            Assert.Null(lost.ContainerId);
            Assert.Equal([new("a", PdeGetStatus.OtherError, "It failed.")], lost.Outcomes);
        }

        Assert.Equal(2, pair.MachineLog.From(LogLevel.Error).Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_application_that_throws_is_answered_for()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await PdePair.OpenAsync();
        pair.MachineSide.Failure = new InvalidOperationException("no");

        var listing = await pair.Host.ListAsync(new PdeQuery(), token);
        Assert.Equal((PdeListStatus.OtherError, "It failed."), (listing.Status, listing.Text));
        Assert.Equal([new("a", PdeDeleteStatus.OtherError, "It failed."), new("b", PdeDeleteStatus.OtherError, "It failed.")], await pair.Host.DeleteAsync(["a", "b"], token));
        Assert.Equal([new("a", PdeGetStatus.OtherError, "It failed.")], (await pair.Host.GetAsync(["a"], token)).Outcomes);
        Assert.Equal([new("a", PdeGetStatus.OtherError, "It failed.")], (await pair.Host.GetHeadersAsync(["a"], token)).Outcomes);
        Assert.Equal(new PdePermission(PdePermissionStatus.OtherDenial, "It failed."), await pair.Host.RequestToSendAsync(Tcid, 1, token));

        var resolution = await pair.Host.ResolveAsync("a", cancellationToken: token);
        Assert.Empty(resolution.Map);
        Assert.Equal([new("a", PdeResolveStatus.OtherError, "It failed.")], resolution.Outcomes);

        var verified = await pair.Host.VerifyAsync(new PdeVerifyRequest { Target = "a" }, token);
        Assert.False(verified.IsSuccessful);
        Assert.Equal([new("a", PdeVerifyStatus.OtherError, "It failed.")], verified.Outcomes);
        Assert.Equal("verify Complete WithReferences a with ", Last(pair.MachineSide));

        Assert.Equal(7, pair.MachineLog.From(LogLevel.Error).Count);
    }

    // ------------------------------------------------------------------ what cannot be read

    [Fact(Timeout = 15_000)]
    public async Task A_question_that_cannot_be_read_is_refused_with_the_code_for_it()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await PdePair.OpenAsync();

        static SecsItem Filter(SecsItem attribute, SecsItem comparison) => L(L(L(U1(1), U1(0), A("x")), L(attribute, comparison, A("x"))), L());

        const string Refused = "It could not be read.";
        const string Uids = "A UID could not be read, and nothing was done.";

        (byte Function, Func<SecsItem?> Body, Func<SecsItem?> Answer)[] cases =
        [
            (1, static () => null, static () => L(U1(255), A(Refused), L())),
            (1, static () => L(L()), static () => L(U1(255), A(Refused), L())),
            (1, static () => L(U1(1), L()), static () => L(U1(1), A(Refused), L())),
            (1, static () => L(L(L(U1(1), U1(0))), L()), static () => L(U1(1), A(Refused), L())),
            (1, static () => Filter(U1(0), U1(0)), static () => L(U1(1), A(Refused), L())),
            (1, static () => Filter(U1(7), U1(0)), static () => L(U1(1), A(Refused), L())),
            (1, static () => Filter(U1(13), U1(0)), static () => L(U1(1), A(Refused), L())),
            (1, static () => Filter(A("name"), U1(0)), static () => L(U1(1), A(Refused), L())),
            (1, static () => Filter(U1(1), U1(8)), static () => L(U1(1), A(Refused), L())),
            (1, static () => Filter(U1(1), U1()), static () => L(U1(1), A(Refused), L())),
            (1, static () => L(L(), U1(1)), static () => L(U1(2), A(Refused), L())),
            (1, static () => L(L(), L(U1(1), U1(14))), static () => L(U1(2), A(Refused), L())),
            (1, static () => L(L(), L(U1(0))), static () => L(U1(2), A(Refused), L())),
            (1, static () => L(L(), L(A("name"))), static () => L(U1(2), A(Refused), L())),

            (3, static () => null, static () => L(L(A(""), U1(255), A(Refused)))),
            (3, static () => A(Uid), static () => L(L(A(""), U1(255), A(Refused)))),
            (3, static () => L(), static () => L()),
            (3, static () => L(A("a"), U1(1), A("")), static () => L(L(A("a"), U1(255), A(Uids)), L(A(""), U1(255), A(Uids)), L(A(""), U1(255), A(Uids)))),
            (5, static () => L(), static () => L(A(""), L())),
            (5, static () => L(A("a"), U1(1)), static () => L(A(""), L(L(A("a"), U1(255), A(Uids)), L(A(""), U1(255), A(Uids))))),
            (7, static () => L(), static () => L(A(""), L())),
            (7, static () => A(Uid), static () => L(A(""), L(L(A(""), U1(255), A(Refused))))),

            (9, static () => null, static () => L(A(""), U1(255), A(Refused))),
            (9, static () => L(A("t")), static () => L(A(""), U1(255), A(Refused))),
            (9, static () => L(A("t"), A("1")), static () => L(A("t"), U1(255), A(Refused))),
            (9, static () => L(A("t"), SecsItem.U8()), static () => L(A("t"), U1(255), A(Refused))),
            (9, static () => L(A("t"), SecsItem.I4(-1)), static () => L(A("t"), U1(255), A(Refused))),
            (9, static () => L(A("t"), SecsItem.F8(1)), static () => L(A("t"), U1(255), A(Refused))),
            (9, static () => L(A(""), SecsItem.U8(1)), static () => L(A(""), U1(255), A(Refused))),
            (9, static () => L(U1(1), SecsItem.U8(1)), static () => L(A(""), U1(255), A(Refused))),

            (15, static () => null, static () => L(L(), L(L(A(""), U1(255), A(Refused))))),
            (15, static () => L(A(""), L()), static () => L(L(), L(L(A(""), U1(255), A(Refused))))),
            (15, static () => L(A("t"), L(L(A("r")))), static () => L(L(), L(L(A("t"), U1(1), A(Refused))))),
            (15, static () => L(A("t"), L(L(A("r"), A("s")), L(A("r"), U1(1)))), static () => L(L(), L(L(A("t"), U1(1), A(Refused))))),
            (15, static () => L(A("t"), L(L(A(""), A("s")))), static () => L(L(), L(L(A("t"), U1(1), A(Refused))))),
            (15, static () => L(A("t"), A("r")), static () => L(L(), L(L(A("t"), U1(1), A(Refused))))),

            (17, static () => null, static () => L(F(false), L(L(A(""), U1(255), A(Refused))))),
            (17, static () => L(A("t"), L(), U1(0)), static () => L(F(false), L(L(A(""), U1(255), A(Refused))))),
            (17, static () => L(U1(1), L(), U1(0), U1(0)), static () => L(F(false), L(L(A(""), U1(255), A(Refused))))),
            (17, static () => L(A("t"), U1(0), U1(0), U1(0)), static () => L(F(false), L(L(A("t"), U1(1), A(Refused))))),
            (17, static () => L(A("t"), L(), U1(2), U1(0)), static () => L(F(false), L(L(A("t"), U1(255), A(Refused))))),
            (17, static () => L(A("t"), L(), U1(0), U1(2)), static () => L(F(false), L(L(A("t"), U1(255), A(Refused))))),
            (17, static () => L(A("t"), L(), U1(0), U1()), static () => L(F(false), L(L(A("t"), U1(255), A(Refused))))),

            (11, static () => null, static () => null),
            (11, static () => A(""), static () => null),
            (11, static () => L(A("t")), static () => null),

            (19, static () => null, static () => SecsItem.B(1)),
            (19, static () => A("1"), static () => SecsItem.B(1)),
            (19, static () => SecsItem.I4(-1), static () => SecsItem.B(1)),
        ];

        for (var at = 0; at < cases.Length; at++)
        {
            var (function, body, answer) = cases[at];
            using var reply = await pair.SendAsync(function, body(), token);
            using var expected = answer();

            Assert.True(function + 1 == reply.F && Same(expected, reply.Item), $"case {at}, S19F{function}: {Print(reply.Item)}");
        }

        Assert.Empty(pair.MachineSide.Seen);
        Assert.Equal(cases.Length, pair.MachineLog.From(LogLevel.Warning).Count);

        // Any whole number is a length, in any format.
        using var small = await pair.SendAsync(19, SecsItem.U1(1), token);
        Assert.Equal(0, small.Item!.FirstValueOrDefault<byte>());
        using var sized = await pair.SendAsync(9, L(A("t"), SecsItem.U4(9)), token);
        Assert.Equal("allow t of 9", Last(pair.MachineSide));
    }

    [Fact(Timeout = 15_000)]
    public async Task An_answer_that_cannot_be_read_or_is_not_the_answer_throws()
    {
        var token = TestContext.Current.CancellationToken;
        SecsItem? answer = null;
        await using var pair = await PdePair.OpenWithAnswerAsync(() => answer);
        var host = pair.Host;

        await ThrowsAsync(
            async () => await host.ListAsync(new PdeQuery(), token),
            "S19F2 could not be read.",
            static () => null,
            static () => L(U1(0), A("")),
            static () => L(A("0"), A(""), L()),
            static () => L(U1(0), U1(1), L()),
            static () => L(U1(0), A(""), A("")),
            static () => L(U1(0), A(""), L(L(A("a"), L()), L(U1(1), L()))),
            static () => L(U1(0), A(""), L(L(A(""), L()))),
            static () => L(U1(0), A(""), L(L(A("a")))),
            static () => L(U1(0), A(""), L(L(A("a"), L(L(U1(1)))))),
            static () => L(U1(0), A(""), L(L(A("a"), L(L(A("name"), A("x")))))));

        await ThrowsAsync(
            async () => await host.DeleteAsync(["a"], token),
            "S19F4 could not be read.",
            static () => null,
            static () => A("a"),
            static () => L(L(A("a"), U1(0))),
            static () => L(L(U1(1), U1(0), A(""))),
            static () => L(L(A("a"), U1(0), A("")), L(A("b"), U1(), A(""))),
            static () => L(L(A("a"), U1(0), U1(1))));

        await ThrowsAsync(
            async () => await host.DeleteAsync(["a", "b"], token),
            "S19F4 does not say what became of 'b'.",
            static () => L(L(A("a"), U1(0), A(""))),
            static () => L(L(A("a"), U1(0), A("")), L(A("c"), U1(0), A(""))));

        foreach (var function in new[] { 6, 8 })
        {
            var ask = async () => { _ = function == 6 ? await host.GetHeadersAsync(["a"], token) : await host.GetAsync(["a"], token); };

            await ThrowsAsync(
                ask,
                $"S19F{function} could not be read.",
                static () => null,
                static () => L(A("t")),
                static () => L(U1(1), L(L(A("a"), U1(1), A("")))),
                static () => L(A("t"), L(L(A("a"), U1(1)))));
            await ThrowsAsync(ask, $"S19F{function} does not say what became of 'a'.", static () => L(A("t"), L()));
            await ThrowsAsync(
                ask,
                $"S19F{function} says that elements are in a container, and not what it is called.",
                static () => L(A(""), L(L(A("a"), U1(0), A("")))));
        }

        await ThrowsAsync(
            async () => await host.RequestToSendAsync("t", 1, token),
            "S19F10 could not be read.",
            static () => null,
            static () => L(A("t"), U1(0)),
            static () => L(U1(1), U1(0), A("")),
            static () => L(A("t"), A("0"), A("")),
            static () => L(A("t"), U1(0), U1(1)));
        await ThrowsAsync(async () => await host.RequestToSendAsync("t", 1, token), "S19F10 is about container 'u', and the question was about 't'.", static () => L(A("u"), U1(3), A("")));
        await ThrowsAsync(async () => await host.RequestToSendAsync("t", 1, token), "S19F10 is about container '', and the question was about 't'.", static () => L(A(""), U1(0), A("")));

        await ThrowsAsync(
            async () => await host.ResolveAsync("t", null, token),
            "S19F16 could not be read.",
            static () => null,
            static () => L(L()),
            static () => L(A("r"), L()),
            static () => L(L(L(A("r"), A(""))), L()),
            static () => L(L(), L(L(A("r"), U1(0)))));

        await ThrowsAsync(
            async () => await host.VerifyAsync(new PdeVerifyRequest { Target = "t" }, token),
            "S19F18 could not be read.",
            static () => null,
            static () => L(F(true)),
            static () => L(U1(1), L()),
            static () => L(SecsItem.Boolean(true, true), L()),
            static () => L(F(true), A("a")));

        await ThrowsAsync(async () => await host.InquireAsync(1, token), "S19F20 could not be read.", static () => null, static () => A("0"), static () => SecsItem.B(0, 0));

        // These are answers. A name may be written the other way round and be padded, and one that refused need
        // not repeat it. A code without a name is as it came, but for the one with a reserved range.
        answer = L(A("T "), U1(0), A(""));
        Assert.True((await host.RequestToSendAsync("t", 1, token)).IsGranted);
        answer = L(A(""), U1(77), A("?"));
        Assert.Equal(new PdePermission((PdePermissionStatus)77, "?"), await host.RequestToSendAsync("t", 1, token));
        answer = L(L(A("b"), U1(0), A("")), L(A("A "), U1(9), A("")));
        Assert.Equal([new("b", PdeDeleteStatus.Deleted), new("A ", (PdeDeleteStatus)9)], await host.DeleteAsync(["a"], token));
        answer = L(A("t"), L(L(A("a"), U1(1), A(""))));
        Assert.Equal("t", (await host.GetAsync(["a"], token)).ContainerId);

        foreach (var (code, grant) in new[] { (1, PdeGrant.Busy), (3, PdeGrant.DuplicateDataId), (4, PdeGrant.Other), (63, PdeGrant.Other), (255, PdeGrant.Other) })
        {
            answer = SecsItem.B((byte)code);
            Assert.Equal(grant, await host.InquireAsync(1, token));
        }

        async Task ThrowsAsync(Func<Task> ask, string message, params Func<SecsItem?>[] answers)
        {
            foreach (var one in answers)
            {
                answer = one();
                Assert.Equal(message, (await Assert.ThrowsAsync<SecsException>(ask)).Message);
            }
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task What_cannot_be_asked_is_not()
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await PdePair.OpenAsync();
        var host = pair.Host;

        foreach (var ask in new Func<IReadOnlyList<string>, Task>[]
        {
            async uids => await host.DeleteAsync(uids, token),
            async uids => await host.GetAsync(uids, token),
            async uids => await host.GetHeadersAsync(uids, token),
        })
        {
            await Assert.ThrowsAsync<ArgumentNullException>("uids", () => ask(null!));
            await Assert.ThrowsAsync<ArgumentException>("uids", () => ask([]));
            await Assert.ThrowsAsync<ArgumentException>("uids", () => ask(["a", ""]));
        }

        await Assert.ThrowsAsync<ArgumentNullException>("query", async () => await host.ListAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>("report", async () => await host.ReportAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentNullException>("request", async () => await host.VerifyAsync(null!, token));
        await Assert.ThrowsAsync<ArgumentException>("request", async () => await host.VerifyAsync(new PdeVerifyRequest { Target = "" }, token));
        await Assert.ThrowsAsync<ArgumentException>("target", async () => await host.ResolveAsync("", cancellationToken: token));
        await Assert.ThrowsAsync<ArgumentException>("containerId", async () => await host.SendAsync("", token));
        await Assert.ThrowsAsync<ArgumentException>("containerId", async () => await host.RequestToSendAsync("", 1, token));
        await Assert.ThrowsAsync<ArgumentNullException>("transaction", async () => await host.HandleAsync(null!, token));
        Assert.Empty(pair.Witness.Seen);
    }

    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Functions))]
    public async Task A_primary_that_wants_no_reply_gets_none(byte function)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pair = await PdePair.OpenAsync();
        pair.MachineSide.Container = new PdeContainer { Outcomes = [] };

        using (var primary = new SecsMessage(19, function, replyExpected: false) { Item = L(A("a")) })
        {
            await pair.HostLink.PostAsync(primary, token);
        }

        Assert.Equal(PdeGrant.Granted, await pair.Host.InquireAsync(1, token));
        Assert.Equal([function, (byte)19, (byte)20], pair.Witness.Seen.Select(static one => one.Function));
        Assert.Empty(pair.Thrown);
    }

    private static string Last(Application application) => application.Seen.Last();

    private static bool Same(SecsItem? one, SecsItem? other)
        => one is null ? other is null : other is not null && one.ToByteArray().AsSpan().SequenceEqual(other.ToByteArray());

    private static string Print(SecsItem? item)
        => item is null ? "nothing" : item.IsList ? $"[{string.Join(' ', item.Items.ToArray().Select(Print))}]" : item.ToString()!;

    private static SecsItem L(params SecsItem[] items) => SecsItem.L(items);

    private static SecsItem A(string text) => SecsItem.A(text);

    private static SecsItem U1(params byte[] values) => SecsItem.U1(values);

    private static SecsItem F(bool value) => SecsItem.Boolean(value);
}
