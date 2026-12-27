// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Tests;
using static Barbatos.SecsGemStudio.Simulation.UnitTests.Bench;
using static Barbatos.SecsGemStudio.Tests.LotStart;

namespace Barbatos.SecsGemStudio.Simulation.UnitTests;

/// <summary>Which nodes a run goes through, and in what order.</summary>
public sealed class WayTests
{
    private readonly Bench _bench = new();

    [Theory(Timeout = 15_000)]
    [InlineData("START", "one")]
    [InlineData("STOP", "two")]
    [InlineData("ABORT", "two")]
    [InlineData("PAUSE", "three")]
    [InlineData("5", "number")]
    [InlineData("5.0", "number")]
    public async Task ASwitchTakesTheCaseWithTheValueInIt(string value, string expected)
    {
        var scene = Scene(
            "s",
            [
                Step("start", "flow.start"),
                Step("what", "data.variable", new Field("variable", "v")),
                Step("switch", "flow.switch", new Field("cases", new ListValue(["START", "STOP, ABORT", "5"]))),
                Log("one"),
                Log("two"),
                Log("three"),
                Log("number"),
            ],
            "start.next > switch.in",
            "what.value > switch.value",
            "switch.case:START > one.in",
            "switch.case:STOP, ABORT > two.in",
            "switch.case:5 > number.in",
            "switch.otherwise > three.in");

        var (result, run) = await _bench.RunAsync(scene with { Variables = [new("v", value)] }).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new RunResult(RunOutcome.Completed), result);
        Assert.Equal([expected], run.Lines());
    }

    [Theory(Timeout = 15_000)]
    [InlineData("true", "yes")]
    [InlineData("0", "no")]
    [InlineData("1", "yes")]
    [InlineData("False", "no")]
    public async Task ABranchGoesByWhatIsTrue(string value, string expected)
    {
        var scene = Scene(
            "s",
            [Step("start", "flow.start"), Step("what", "data.variable", new Field("variable", "v")), Step("branch", "flow.branch"), Log("yes"), Log("no")],
            "start.next > branch.in",
            "what.value > branch.condition",
            "branch.true > yes.in",
            "branch.false > no.in");

        var (_, run) = await _bench.RunAsync(scene with { Variables = [new("v", value)] }).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal([expected], run.Lines());
    }

    [Fact(Timeout = 15_000)]
    public async Task ALoopGoesThroughItsBodyAndThenOn()
    {
        var scene = Scene(
            "s",
            [
                Step("start", "flow.start"),
                Step("outer", "flow.loop", new Field("count", 2)),
                Step("inner", "flow.loop", new Field("count", 3)),
                Log("line", "in"),
                Log("after"),
                Log("end"),
            ],
            "start.next > outer.in",
            "outer.body > inner.in",
            "inner.body > line.in",
            "inner.index > line.value",
            "inner.done > after.in",
            "outer.index > after.value",
            "outer.done > end.in");

        var (result, run) = await _bench.RunAsync(scene).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(RunOutcome.Completed, result.Outcome);
        Assert.Equal(["in 1", "in 2", "in 3", "after 1", "in 1", "in 2", "in 3", "after 2", "end"], run.Lines());
    }

    [Fact(Timeout = 15_000)]
    public async Task ABodyThatIsDrawnBackToItsLoopEndsThere()
    {
        var scene = Scene(
            "s",
            [Step("start", "flow.start"), Step("loop", "flow.loop", new Field("count", 3)), Log("line"), Log("end")],
            "start.next > loop.in",
            "loop.body > line.in",
            "line.next > loop.in",
            "loop.done > end.in");

        var (_, run) = await _bench.RunAsync(scene).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["line", "line", "line", "end"], run.Lines());
    }

    [Fact(Timeout = 15_000)]
    public async Task ALoopOfNoneGoesStraightOn()
    {
        var scene = Scene(
            "s",
            [Step("start", "flow.start"), Step("loop", "flow.loop", new Field("count", 0)), Log("line"), Log("end")],
            "start.next > loop.in",
            "loop.body > line.in",
            "loop.done > end.in");

        var (_, run) = await _bench.RunAsync(scene).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["end"], run.Lines());
    }

    [Fact(Timeout = 15_000)]
    public async Task AJoinWaitsForEveryWayThatCanStillCome()
    {
        var scene = Scene(
            "s",
            [
                Step("start", "flow.start"),
                Step("fork", "flow.fork", new Field("branches", 3)),
                Event("slow", "host.wait-for-event", 1),
                Log("fast"),
                Log("elsewhere"),
                Step("join", "flow.join"),
                Log("end"),
            ],
            "start.next > fork.in",
            "fork.branch-1 > slow.in",
            "fork.branch-2 > fast.in",
            "fork.branch-3 > elsewhere.in",
            "slow.received > join.in",
            "fast.next > join.in",
            "join.next > end.in");

        await using var run = _bench.Start(scene);
        await run.SeeWaitingAsync("slow", TestContext.Current.CancellationToken);
        await run.SeeAsync<LogWritten>(line => line.Text == "fast", TestContext.Current.CancellationToken);
        await run.SeeAsync<LogWritten>(line => line.Text == "elsewhere", TestContext.Current.CancellationToken);
        Assert.DoesNotContain("join", run.Nodes());

        _bench.Happen(1);

        Assert.Equal(RunOutcome.Completed, (await run.Completion).Outcome);
        Assert.Equal("end", run.Lines()[^1]);
        Assert.Single(run.Nodes(), node => node == "end");
    }

    [Fact(Timeout = 15_000)]
    public async Task AJoinInsideTheBodyOfALoopIsThereForEachTime()
    {
        var scene = Scene(
            "s",
            [
                Step("start", "flow.start"),
                Step("loop", "flow.loop", new Field("count", 3)),
                Step("fork", "flow.fork"),
                Log("a"),
                Log("b"),
                Step("join", "flow.join"),
                Log("both"),
                Log("end"),
            ],
            "start.next > loop.in",
            "loop.body > fork.in",
            "fork.branch-1 > a.in",
            "fork.branch-2 > b.in",
            "a.next > join.in",
            "b.next > join.in",
            "join.next > both.in",
            "loop.done > end.in");

        var (_, run) = await _bench.RunAsync(scene).WaitAsync(TestContext.Current.CancellationToken);
        var lines = run.Lines();

        Assert.Equal(10, lines.Length);
        Assert.Equal(["both", "both", "both", "end"], [lines[2], lines[5], lines[8], lines[9]]);
    }

    /// <summary>Drawn like this neither can be first, and a run that stands there for ever helps nobody.</summary>
    [Fact(Timeout = 15_000)]
    public async Task AJoinWaitsForAnotherThatStillWaits()
    {
        // Somebody stands at the last join first, and at the end nobody is under way any more: both only wait.
        var scene = Scene(
            "s",
            [
                Step("start", "flow.start"),
                Step("fork", "flow.fork", new Field("branches", 3)),
                Step("last", "flow.join"),
                Step("rest", "flow.delay", new Field("seconds", 1)),
                Step("first", "flow.join"),
                Log("between"),
                Log("end"),
            ],
            "start.next > fork.in",
            "fork.branch-1 > last.in",
            "fork.branch-2 > rest.in",
            "fork.branch-3 > first.in",
            "rest.next > first.in",
            "first.next > between.in",
            "between.next > last.in",
            "last.next > end.in");

        var run = _bench.Start(scene);
        await run.SeeWaitingAsync("rest", TestContext.Current.CancellationToken);
        _bench.Time.Advance(TimeSpan.FromSeconds(1));
        await run.Completion.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["between", "end"], run.Lines());
    }

    [Fact(Timeout = 15_000)]
    public async Task WhatAnotherWayPutOutIsSeen()
    {
        _bench.OnAsk = context =>
        {
            context.Output("reply", new NumberValue(7));
            return "done";
        };

        var scene = Scene(
            "s",
            [Step("start", "flow.start"), Step("fork", "flow.fork"), Ask("ask"), Step("rest", "flow.delay", new Field("seconds", 1)), Log("line")],
            "start.next > fork.in",
            "fork.branch-1 > ask.in",
            "fork.branch-2 > rest.in",
            "rest.next > line.in",
            "ask.reply > line.value");

        var run = _bench.Start(scene);
        await run.SeeWaitingAsync("rest", TestContext.Current.CancellationToken);
        await run.SeeAsync<NodeFinished>(finished => finished.Node?.Node.Value == "ask", TestContext.Current.CancellationToken);
        _bench.Time.Advance(TimeSpan.FromSeconds(1));
        await run.Completion.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["line 7"], run.Lines());
    }

    [Fact(Timeout = 15_000)]
    public async Task TwoJoinsThatLeadToEachOtherDoNotWaitForEver()
    {
        var scene = Scene(
            "s",
            [
                Step("start", "flow.start"),
                Step("fork", "flow.fork"),
                Step("one", "flow.join"),
                Step("other", "flow.join"),
                Step("turns", "flow.set-variable", new Field("variable", "n"), new Field("value", 1)),
                Ask("ask"),
            ],
            "start.next > fork.in",
            "fork.branch-1 > one.in",
            "fork.branch-2 > other.in",
            "one.next > ask.in",
            "ask.done > other.in",
            "other.next > turns.in",
            "turns.next > one.in");
        var asked = 0;
        _bench.OnAsk = _ => ++asked < 3 ? "done" : "refused";

        var (result, _) = await _bench.RunAsync(scene with { Variables = [new("n", 0)] }).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal("SGS3005", result.Reason?.Code);
        Assert.Equal(3, asked);
    }

    [Fact(Timeout = 15_000)]
    public async Task AWayThatComesRoundToAJoinGoesThroughItEachTime()
    {
        var scene = Scene(
            "s",
            [Step("start", "flow.start"), Step("join", "flow.join"), Ask("ask"), Log("end")],
            "start.next > join.in",
            "join.next > ask.in",
            "ask.done > join.in",
            "ask.refused > end.in");
        var asked = 0;
        _bench.OnAsk = _ => ++asked < 5000 ? "done" : "refused";

        var (result, run) = await _bench.RunAsync(scene).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(RunOutcome.Completed, result.Outcome);
        Assert.Equal(["end"], run.Lines());
    }

    [Theory(Timeout = 15_000)]
    [InlineData("check.log", "next")]
    [InlineData("check.fail", null)]
    [InlineData("flow.fork", "branch-1")]
    [InlineData("flow.join", "next")]
    [InlineData("flow.loop", "done")]
    [InlineData("flow.switch", "otherwise")]
    [InlineData("flow.branch", "true")]
    [InlineData("flow.scenario", "next")]
    [InlineData("check.assert", "next")]
    [InlineData("host.are-you-there", "done")]
    [InlineData("host.wait-for-event", "received")]
    [InlineData("link.connect", "selected")]
    [InlineData("link.deselect", "next")]
    [InlineData("link.linktest", "answered")]
    [InlineData("equipment.set-alarm", "next")]
    public async Task ANodeThatIsTurnedOffIsAsIfItWereNotThere(string type, string? port)
    {
        var node = Step("off", type) with { IsDisabled = true };
        var ports = StandardNodes.Catalog.Find(type)!.PortsOf(node).Where(other => other is { Kind: PortKind.Flow, Direction: PortDirection.Output }).ToArray();
        var scene = Scene(
            "s",
            [Step("start", "flow.start"), node, .. ports.Select((_, index) => Log($"after-{index}"))],
            ["start.next > off.in", .. ports.Select((other, index) => $"off.{other.Name} > after-{index}.in")]);

        var (result, run) = await _bench.RunAsync(scene).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(RunOutcome.Completed, result.Outcome);
        Assert.Equal(port is null ? [] : [$"after-{Array.FindIndex(ports, other => other.Name == port)}"], run.Lines());
        Assert.DoesNotContain("off", run.Nodes());
    }

    [Fact(Timeout = 15_000)]
    public async Task WhatAnotherScenarioCallsTheSameIsTheSame()
    {
        var inner = Scene(
            "inner",
            [
                Step("start", "flow.start"),
                Step("lot", "data.variable", new Field("variable", "lot")),
                Log("line", "inner"),
                Step("set", "flow.set-variable", new Field("variable", "lot"), new Field("value", "LOT-2")),
                Step("own", "flow.set-variable", new Field("variable", "own"), new Field("value", 1)),
                Step("pass", "check.pass"),
            ],
            "start.next > line.in",
            "lot.value > line.value",
            "line.next > set.in",
            "set.next > own.in",
            "own.next > pass.in") with { Variables = [new("lot", "none"), new("own", 0)] };

        var outer = Scene(
            "outer",
            [
                Step("start", "flow.start"),
                Step("call", "flow.scenario", new Field("scenario", "inner")),
                Step("lot", "data.variable", new Field("variable", "lot")),
                Log("line", "outer"),
            ],
            "start.next > call.in",
            "call.next > line.in",
            "lot.value > line.value") with { Variables = [new("lot", "LOT-1")] };

        var (result, run) = await _bench.RunAsync(outer, inner).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new RunResult(RunOutcome.Completed), result);
        Assert.Equal(["inner LOT-1", "outer LOT-2"], run.Lines());
    }

    [Fact(Timeout = 15_000)]
    public async Task AScenarioThatPassesEndsWhatElseGoesOnInIt()
    {
        var inner = Scene(
            "inner",
            [Step("start", "flow.start"), Step("fork", "flow.fork"), Event("never", "host.wait-for-event", 9), Step("pass", "check.pass")],
            "start.next > fork.in",
            "fork.branch-1 > never.in",
            "fork.branch-2 > pass.in");
        var outer = Scene(
            "outer",
            [Step("start", "flow.start"), Step("call", "flow.scenario", new Field("scenario", "inner")), Log("on")],
            "start.next > call.in",
            "call.next > on.in");

        var (result, run) = await _bench.RunAsync(outer, inner).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new RunResult(RunOutcome.Completed), result);
        Assert.Equal(["on"], run.Lines());
    }

    /// <summary>What a wait looks back to is where the way last had to do with a machine.</summary>
    [Fact(Timeout = 15_000)]
    public async Task AWaitLooksBackToTheLastStepThatAsked()
    {
        var scene = Scene(
            "s",
            [
                Step("start", "flow.start"),
                Ask("first"),
                Step("fork", "flow.fork", new Field("branches", 3)),
                Ask("second"),
                Log("quiet"),
                Ask("third"),
                Step("join", "flow.join"),
                Log("line"),
                Event("wait", "host.wait-for-event", 1),
                Event("again", "host.wait-for-event", 1),
            ],
            "start.next > first.in",
            "first.done > fork.in",
            "fork.branch-1 > second.in",
            "fork.branch-2 > quiet.in",
            "fork.branch-3 > third.in",
            "second.done > join.in",
            "quiet.next > join.in",
            "third.done > join.in",
            "join.next > line.in",
            "line.next > wait.in",
            "wait.received > again.in");
        _bench.Happen(1);

        var (_, run) = await _bench.RunAsync(scene).WaitAsync(TestContext.Current.CancellationToken);
        var began = run.Trace.Read().OfType<NodeStarted>().ToDictionary(started => started.Node!.Value.Node.Value, started => started.Sequence);
        var expected = Math.Min(began["second"], began["third"]);

        Assert.Equal([("wait", expected, false), ("again", expected, true)], _bench.Waits);
    }

    [Fact(Timeout = 15_000)]
    public async Task EachWayHasWhatItsOwnNodesPutOut()
    {
        var scene = Scene(
            "s",
            [
                Event("on", "host.on-event", 7),
                Event("wait", "host.wait-for-event", 1),
                Log("line"),
            ],
            "on.next > wait.in",
            "wait.received > line.in",
            "on.message > line.value");

        await using var run = _bench.Start(scene);

        while (_bench.Listening.IsEmpty)
        {
            await Task.Yield();
        }

        var first = _bench.Listening[7].Begin(null, ("message", "first"));
        var second = _bench.Listening[7].Begin(null, ("message", "second"));
        _bench.Happen(1);
        await Task.WhenAll(first, second).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["line first", "line second"], run.Lines().Order());
        Assert.Equal(RunState.Running, run.State);
    }
}
