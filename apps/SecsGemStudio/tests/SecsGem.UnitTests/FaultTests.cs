// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Simulation;
using Barbatos.SecsGemStudio.Tests;
using static Barbatos.SecsGemStudio.SecsGem.UnitTests.Floor;

namespace Barbatos.SecsGemStudio.SecsGem.UnitTests;

/// <summary>What goes wrong on purpose, and what the two ends make of it.</summary>
public sealed class FaultTests
{
    private readonly Floor _floor = new() { Link = Calm };

    [Fact(Timeout = 15_000)]
    public async Task AnAnswerThatDoesNotComeIsWaitedForUntilT3()
    {
        var run = _floor.Start(Asking("s", About("fault", "fault.no-reply", new Field("message", "S1F2")), "ask.timeout"));

        Assert.Equal(TimeSpan.FromSeconds(45), (await run.SeeWaitingAsync("ask", TestContext.Current.CancellationToken)).Until);
        await run.SettleAsync(TestContext.Current.CancellationToken);
        _floor.Time.Advance(TimeSpan.FromSeconds(45));

        FloorTraces.Passed((await run.Completion.WaitAsync(TestContext.Current.CancellationToken), run));
        Assert.Contains("> S1F1 W", run.Messages());
        Assert.DoesNotContain("< S1F2", run.Messages());
        Assert.Equal((FaultKind.Lost, EndpointRole.Equipment, "S1F2"), Struck(run));
    }

    /// <summary>Somebody plays the machine by hand, and the scenario cannot tell that from a step.</summary>
    [Fact(Timeout = 15_000)]
    public async Task AnEventByHandIsHeardAndACableByHandIsCut()
    {
        var run = _floor.Start(Connected(
            "s",
            [
                About("began", "host.wait-for-event", new Field("event", 101), new Field("seconds", 3000)), About("ask", "host.are-you-there"),
                LotStart.Step("rest", "flow.delay", new Field("seconds", 3000)),
            ],
            "connect.selected > began.in",
            "began.received > ask.in",
            "ask.timeout > rest.in",
            "rest.next > done.in"));

        await run.SeeWaitingAsync("began", TestContext.Current.CancellationToken);

        // The host has not turned this one on. The machine goes on all the same, and the trace says why nobody heard of it.
        Assert.Equal(new DeedResult("next"), await run.DoAsync(About("by-hand", "equipment.trigger-event", new Field("event", 102))).WaitAsync(TestContext.Current.CancellationToken));
        Assert.Equal(("SGS3013", new IssueLocation { Endpoint = LotStart.Etcher }), (run.Trace.Read().OfType<IssueNoted>().Single() is { Issue: var issue } ? (issue.Code, issue.Where) : default));

        Assert.Equal(new DeedResult("next"), await run.DoAsync(About("by-hand", "fault.no-reply", new Field("message", "S1F2"))).WaitAsync(TestContext.Current.CancellationToken));
        Assert.Equal(new DeedResult("next"), await run.DoAsync(About("by-hand", "equipment.trigger-event", new Field("event", 101))).WaitAsync(TestContext.Current.CancellationToken));

        // The answer that was kept back by hand is the one that the scenario waits for now.
        Assert.Equal((FaultKind.Lost, "S1F2"), await run.SeeAsync<FaultHappened>(_ => true, TestContext.Current.CancellationToken) is var fault ? (fault.Fault, fault.Name) : default);
        Assert.Equal("ask", (await run.SeeAsync<FrameSent>(frame => frame.Name == "S1F1", TestContext.Current.CancellationToken)).Node?.Node.Value);

        // Nobody has drawn the messages of it, so they come from no step.
        Assert.Null(run.Trace.Read().OfType<FrameSent>().Single(frame => frame.Name == "S6F11").Node);

        // A cable that is cut while somebody asks something ends the run, and nothing more could be done in it.
        await run.SeeWaitingAsync("ask", TestContext.Current.CancellationToken);
        _floor.Time.Advance(TimeSpan.FromSeconds(45));
        await run.SeeWaitingAsync("rest", TestContext.Current.CancellationToken);
        Assert.Equal(new DeedResult("next"), await run.DoAsync(About("by-hand", "fault.cut-cable")).WaitAsync(TestContext.Current.CancellationToken));
        await run.SeeAsync<LinkChanged>(change => change.State == LinkState.NotConnected && change.End == EndpointRole.Host && change.Sequence > 5, TestContext.Current.CancellationToken);
        Assert.Equal("SGS3008", (await run.DoAsync(About("by-hand", "host.are-you-there")).WaitAsync(TestContext.Current.CancellationToken)).Reason?.Code);
        run.Stop();
        await run.Completion.WaitAsync(TestContext.Current.CancellationToken);
    }

    [Fact(Timeout = 15_000)]
    public async Task WithoutANameItIsTheNextAnswerAsOftenAsItSays()
    {
        // The machine asks as well, S6F11, and that is no answer of its.
        var run = _floor.Start(Connected(
            "s",
            [
                About("fault", "fault.no-reply", new Field("times", 2)), About("event", "equipment.trigger-event", new Field("event", 101)),
                About("one", "host.are-you-there"), About("two", "host.are-you-there"), About("three", "host.are-you-there"),
            ],
            "connect.selected > fault.in",
            "fault.next > event.in",
            "event.next > one.in",
            "one.timeout > two.in",
            "two.timeout > three.in",
            "three.done > done.in"));

        await run.SeeWaitingAsync("one", TestContext.Current.CancellationToken);
        _floor.Time.Advance(TimeSpan.FromSeconds(45));
        await run.SeeWaitingAsync("two", TestContext.Current.CancellationToken);
        _floor.Time.Advance(TimeSpan.FromSeconds(45));

        FloorTraces.Passed((await run.Completion.WaitAsync(TestContext.Current.CancellationToken), run));
        Assert.Contains("< S6F11 W", run.Messages());
        Assert.Equal(["S1F2", "S1F2"], run.Trace.Read().OfType<FaultHappened>().Select(fault => fault.Name));
    }

    [Theory(Timeout = 15_000)]
    [InlineData(10, "ask.done")]
    [InlineData(50, "ask.timeout")]
    public async Task AnAnswerThatComesLateMayBeInTime(int seconds, string goesOn)
    {
        var run = _floor.Start(Connected(
            "s",
            [
                About("fault", "fault.late-reply", new Field("seconds", seconds)), About("ask", "host.are-you-there"),
                LotStart.Step("rest", "flow.delay", new Field("seconds", 20)), About("again", "host.are-you-there"),
            ],
            "connect.selected > fault.in",
            "fault.next > ask.in",
            $"{goesOn} > rest.in",
            "rest.next > again.in",
            "again.done > done.in"));

        await run.SeeWaitingAsync("ask", TestContext.Current.CancellationToken);
        await PassAsync(run, TimeSpan.FromSeconds(1));

        // Whoever does not wait for it any more is not disturbed by it: the next question is answered.
        FloorTraces.Passed((await run.Completion.WaitAsync(TestContext.Current.CancellationToken), run));
        var asked = run.Trace.Read().OfType<FrameSent>().First(frame => frame.Name == "S1F1" && frame.From == EndpointRole.Host);
        var answer = run.Trace.Read().OfType<FrameSent>().First(frame => frame.Name == "S1F2" && frame.From == EndpointRole.Equipment);
        Assert.Equal(TimeSpan.FromSeconds(seconds), answer.At - asked.At);
        Assert.Equal((FaultKind.Late, EndpointRole.Equipment, "S1F2"), Struck(run));
        Assert.True(run.Trace.Read().OfType<FaultHappened>().Single().Sequence < answer.Sequence);
    }

    [Fact(Timeout = 15_000)]
    public async Task AQuestionThatNobodyCanReadIsReported()
    {
        // S1F1 has no content, and gets some that is none.
        var run = await _floor.RunAsync(
            Asking("s", About("fault", "fault.corrupt", new Field("from", "host"), new Field("message", "S1F1")), "ask.refused"),
            TestContext.Current.CancellationToken);

        FloorTraces.Passed(run);
        Assert.Equal(["> S1F1 W", "< S9F7"], run.Run.Messages().TakeLast(2));
        Assert.Equal((FaultKind.Corrupt, EndpointRole.Host, "S1F1"), Struck(run.Run));

        // It is shown as the bytes that went over the link.
        var frame = run.Run.Trace.Read().OfType<FrameSent>().Last(frame => frame.Name == "S1F1");
        Assert.Contains("FF", _floor.Reader.ToSml(frame), StringComparison.Ordinal);
    }

    [Fact(Timeout = 15_000)]
    public async Task AnAnswerThatNobodyCanReadIsNoYes()
    {
        var run = await _floor.RunAsync(Asking("s", About("fault", "fault.corrupt", new Field("message", "S1F2")), "ask.refused"), TestContext.Current.CancellationToken);

        FloorTraces.Passed(run);
        Assert.Equal(["> S1F1 W", "< S1F2", "> S9F7"], run.Run.Messages().TakeLast(3));
        Assert.StartsWith("SGS3014: ", Assert.Single(run.Run.Issues()), StringComparison.Ordinal);
    }

    [Fact(Timeout = 15_000)]
    public async Task AnAnswerToAnyMessageThatNobodyCanReadIsNone()
    {
        var run = await _floor.RunAsync(
            Connected(
                "s",
                [About("fault", "fault.corrupt", new Field("message", "S1F2")), About("ask", "message.send", new Field("sml", "S1F1 W ."))],
                "connect.selected > fault.in",
                "fault.next > ask.in",
                "ask.next > done.in"),
            TestContext.Current.CancellationToken);

        FloorTraces.Passed(run);
        Assert.StartsWith("SGS3014: ", Assert.Single(run.Run.Issues()), StringComparison.Ordinal);
    }

    [Fact(Timeout = 15_000)]
    public async Task AMessageThatStopsHalfwayEndsTheConnectionAfterT8()
    {
        var run = _floor.Start(Connected(
            "s",
            [
                About("fault", "fault.stall", new Field("message", "S6F11")), LotStart.Step("fork", "flow.fork"),
                About("event", "equipment.trigger-event", new Field("event", 101)),
                LotStart.Step("later", "flow.delay", new Field("seconds", 3)), About("behind", "equipment.set-alarm", new Field("alarm", 7)),
                LotStart.Step("rest", "flow.delay", new Field("seconds", 30)), About("again", "link.connect"), About("ask", "host.are-you-there"),
            ],
            "connect.selected > fault.in",
            "fault.next > fork.in",
            "fork.branch-1 > event.in",
            "fork.branch-2 > later.in",
            "later.next > behind.in",
            "event.next > rest.in",
            "rest.next > again.in",
            "again.selected > ask.in",
            "ask.done > done.in"));

        await run.SeeWaitingAsync("later", TestContext.Current.CancellationToken);
        await PassAsync(run, TimeSpan.FromSeconds(1));

        // It never was a whole message, so it is not among those that were sent. The host hears nothing of what
        // comes behind it either, ends the connection, and both of them begin anew.
        FloorTraces.Passed((await run.Completion.WaitAsync(TestContext.Current.CancellationToken), run));
        Assert.DoesNotContain("< S6F11 W", run.Messages());
        var fault = run.Trace.Read().OfType<FaultHappened>().Single();
        Assert.Equal((FaultKind.Stalled, "S6F11"), (fault.Fault, fault.Name));
        Assert.Contains("< S5F1 W", run.Messages());
        var ended = run.Trace.Read().OfType<LinkChanged>().First(change => change is { State: LinkState.NotConnected, End: EndpointRole.Host } && change.Sequence > fault.Sequence);
        AssertAbout(5, ended.At - fault.At);
        Assert.Equal([1, 2], run.Trace.Read().OfType<FrameSent>().Select(frame => frame.Connection).Distinct());
    }

    [Fact(Timeout = 15_000)]
    public async Task ACableThatIsCutLosesWhatIsOnItsWay()
    {
        _floor.Link = link => Floor.Patient(link) with { Delay = TimeSpan.FromSeconds(10) };
        var run = _floor.Start(Connected(
            "s",
            [
                LotStart.Step("fork", "flow.fork"), About("ask", "message.send", new Field("sml", "S2F25 <B 0x07>.")),
                About("cut", "fault.cut-cable"), About("again", "link.connect"),
                About("arrived", "message.on", new Field("message", "S2F25")), LotStart.Step("no", "check.fail"),
            ],
            "connect.selected > ask.in",
            "ask.next > cut.in",
            "cut.next > again.in",
            "again.selected > done.in",
            "arrived.next > no.in"));

        await PassAsync(run, TimeSpan.FromSeconds(1));

        FloorTraces.Passed((await run.Completion.WaitAsync(TestContext.Current.CancellationToken), run));
        var cut = run.Trace.Read().OfType<FaultHappened>().Single();
        Assert.Equal((null, FaultKind.Cut, "cut", string.Empty), (cut.From, cut.Fault, cut.Node?.Node.Value, cut.Name));
        Assert.DoesNotContain(run.Trace.Read().OfType<FrameSent>(), frame => frame.Kind == FrameKind.Separate);

        // Both know at once, and not when the last message would have arrived.
        var ends = run.Trace.Read().OfType<LinkChanged>().Where(change => change.State == LinkState.NotConnected && change.Sequence > cut.Sequence).ToArray();
        Assert.Equal(2, ends.Length);
        Assert.All(ends, change => AssertAbout(0, change.At - cut.At));
        Assert.Equal([1, 2], run.Trace.Read().OfType<FrameSent>().Select(frame => frame.Connection).Distinct());
    }

    [Fact(Timeout = 15_000)]
    public async Task ACableThatNobodyMissesIsMissedByLinktest()
    {
        _floor.Link = link => Calm(link) with { Timers = link.Timers with { LinkTest = TimeSpan.FromSeconds(30) } };
        var run = _floor.Start(Connected(
            "s",
            [About("cut", "fault.cut-cable", new Field("noticed", false)), LotStart.Step("rest", "flow.delay", new Field("seconds", 60))],
            "connect.selected > cut.in",
            "cut.next > rest.in",
            "rest.next > done.in"));

        await run.SeeWaitingAsync("rest", TestContext.Current.CancellationToken);
        await PassAsync(run, TimeSpan.FromSeconds(1));

        // Each of them asks after thirty seconds, and gives up after T6.
        FloorTraces.Passed((await run.Completion.WaitAsync(TestContext.Current.CancellationToken), run));
        var cut = run.Trace.Read().OfType<FaultHappened>().Single();
        var ends = run.Trace.Read().OfType<LinkChanged>().Where(change => change.State == LinkState.NotConnected && change.Sequence > cut.Sequence).ToArray();
        Assert.Equal([EndpointRole.Host, EndpointRole.Equipment], ends.Select(change => change.End).Order());
        Assert.All(ends, change => AssertAbout(35, change.At - cut.At));
        Assert.DoesNotContain(run.Trace.Read().OfType<FrameSent>(), frame => frame.Kind == FrameKind.LinktestResponse && frame.Sequence > cut.Sequence);
    }

    [Fact(Timeout = 15_000)]
    public async Task ACableThatIsPutBackInTimeLosesNothing()
    {
        var run = _floor.Start(Connected(
            "s",
            [
                LotStart.Step("fork", "flow.fork"), About("cut", "fault.cut-cable", new Field("noticed", false)), About("ask", "host.are-you-there"),
                LotStart.Step("rest", "flow.delay", new Field("seconds", 20)), About("back", "link.connect"), LotStart.Step("ok", "check.log"),
            ],
            "connect.selected > cut.in",
            "cut.next > fork.in",
            "fork.branch-1 > ask.in",
            "fork.branch-2 > rest.in",
            "rest.next > back.in",
            "back.selected > ok.in",
            "ask.done > done.in"));

        // Both branches are where they wait before the clock moves, and the answer is there before it moves on.
        await run.SeeWaitingAsync("ask", TestContext.Current.CancellationToken);
        await run.SeeWaitingAsync("rest", TestContext.Current.CancellationToken);
        _floor.Time.Advance(TimeSpan.FromSeconds(20));
        await run.SeeAsync<FrameSent>(frame => frame.Name == "S1F2", TestContext.Current.CancellationToken);
        await PassAsync(run, TimeSpan.FromSeconds(5));

        // As TCP has it: what could not get through is sent again when it can.
        FloorTraces.Passed((await run.Completion.WaitAsync(TestContext.Current.CancellationToken), run));
        var answer = run.Trace.Read().OfType<FrameSent>().Last(frame => frame.Name == "S1F2");
        Assert.Equal(TimeSpan.FromSeconds(20), answer.At - run.Trace.Read().OfType<FaultHappened>().Single().At);
        Assert.Equal([1], run.Trace.Read().OfType<FrameSent>().Select(frame => frame.Connection).Distinct());
    }

    [Fact(Timeout = 15_000)]
    public async Task WhoeverHangsUpIsHeardThoughTheCableIsOut()
    {
        var run = _floor.Start(Connected(
            "s",
            [About("cut", "fault.cut-cable", new Field("noticed", false)), About("off", "link.disconnect")],
            "connect.selected > cut.in",
            "cut.next > off.in",
            "off.next > done.in"));

        FloorTraces.Passed((await run.Completion.WaitAsync(TestContext.Current.CancellationToken), run));
    }

    [Fact(Timeout = 15_000)]
    public async Task ACableCanBeCutBeforeItIsIn()
    {
        var run = await _floor.RunAsync(
            LotStart.Draw(
                "s",
                [LotStart.Step("start", "flow.start"), About("cut", "fault.cut-cable"), About("connect", "link.connect"), LotStart.Step("done", "check.pass")],
                "start.next > cut.in",
                "cut.next > connect.in",
                "connect.selected > done.in"),
            TestContext.Current.CancellationToken);

        FloorTraces.Passed(run);
    }

    /// <summary>A link on which nobody asks anything that a test did not begin.</summary>
    /// <summary>A slow computer may begin a timer a second or two late, on a clock that a test moves.</summary>
    private static void AssertAbout(int seconds, TimeSpan actual) => Assert.InRange(actual.TotalSeconds, seconds - 2, seconds + 4);

    private static Link Calm(Link link) => link with { Timers = link.Timers with { LinkTest = TimeSpan.Zero } };

    private static (FaultKind, EndpointRole?, string) Struck(ISimulationRun run)
        => run.Trace.Read().OfType<FaultHappened>().Select(fault => (fault.Fault, fault.From, fault.Name)).Single();

    private static Scenario Asking(string id, Node fault, string goesOn) => Connected(
        id,
        [fault, About("ask", "host.are-you-there")],
        "connect.selected > fault.in",
        "fault.next > ask.in",
        $"{goesOn} > done.in");

    private async Task PassAsync(ISimulationRun run, TimeSpan step)
    {
        while (true)
        {
            await run.SettleAsync(TestContext.Current.CancellationToken);

            if (run.Completion.IsCompleted)
            {
                return;
            }

            _floor.Time.Advance(step);
        }
    }
}
