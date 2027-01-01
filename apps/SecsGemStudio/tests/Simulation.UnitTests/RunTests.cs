// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Tests;
using static Barbatos.SecsGemStudio.Simulation.UnitTests.Bench;
using static Barbatos.SecsGemStudio.Tests.LotStart;

namespace Barbatos.SecsGemStudio.Simulation.UnitTests;

/// <summary>How a run ends, stands still, and goes on.</summary>
public sealed class RunTests
{
    private readonly Bench _bench = new();

    [Fact(Timeout = 15_000)]
    public async Task ARunThatPassesSaysSoAndNothingComesAfter()
    {
        var scene = Scene("s", [Step("start", "flow.start"), Step("pass", "check.pass")], "start.next > pass.in");

        var (result, run) = await _bench.RunAsync(scene).WaitAsync(TestContext.Current.CancellationToken);
        var last = Assert.IsType<RunEnded>(run.Trace.Read()[^1]);

        Assert.Equal(new RunResult(RunOutcome.Passed), result);
        Assert.Equal(result, last.Result);
        Assert.Equal(RunState.Ended, run.State);
        Assert.True(_bench.IsDisposed);
        Assert.Equal(Enumerable.Range(1, (int)run.Trace.Count).Select(number => (long)number), run.Trace.Read().Select(happened => happened.Sequence));
    }

    [Fact(Timeout = 15_000)]
    public async Task WhatComesAfterTheEndIsNotKept()
    {
        ITraceSink? sink = null;
        _bench.OnAsk = context =>
        {
            sink = context.Trace;
            return "done";
        };

        var (_, run) = await _bench.RunAsync(Scene("s", [Step("start", "flow.start"), Ask("ask")], "start.next > ask.in")).WaitAsync(TestContext.Current.CancellationToken);
        var count = run.Trace.Count;
        sink!.Add(stamp => new LogWritten(stamp, "late"));

        Assert.Equal(count, run.Trace.Count);
        Assert.IsType<RunEnded>(run.Trace.Read()[^1]);
    }

    [Fact(Timeout = 15_000)]
    public async Task TheFirstThatEndsARunSaysHow()
    {
        ISimulationRun? run = null;
        var isThere = new TaskCompletionSource();
        _bench.OnAsk = _ =>
        {
            isThere.Task.Wait(TestContext.Current.CancellationToken);
            run!.Stop();
            throw new InvalidOperationException("It broke because it was stopped.");
        };

        run = _bench.Start(Scene("s", [Step("start", "flow.start"), Ask("ask")], "start.next > ask.in"));
        isThere.SetResult();

        Assert.Equal(new RunResult(RunOutcome.Stopped), await run.Completion.WaitAsync(TestContext.Current.CancellationToken));
    }

    [Fact(Timeout = 15_000)]
    public async Task AFailureSaysWhyAndWhere()
    {
        var scene = Scene("s", [Step("start", "flow.start"), Step("fail", "check.fail", new Field("reason", "Áp suất cao"))], "start.next > fail.in");

        var (result, _) = await _bench.RunAsync(scene).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(RunOutcome.Failed, result.Outcome);
        Assert.Equal("SGS3003: Áp suất cao", result.Reason?.ToString());
        Assert.Equal(new IssueLocation { Scenario = scene.Id, Node = new("fail") }, result.Reason?.Where);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("4", "=", "4.0", true)]
    [InlineData("4", "!=", "4", false)]
    [InlineData("10", ">", "9", true)]
    [InlineData("10", "<", "9", false)]
    [InlineData("LOT-10", "<", "LOT-9", true)]
    [InlineData("lot", "=", "LOT", false)]
    [InlineData("9", "<=", "9", true)]
    [InlineData("8.5", ">=", "9", false)]
    public async Task AnAssertComparesNumbersAsNumbersAndTheRestAsTexts(string left, string comparison, string right, bool holds)
    {
        var scene = Scene(
            "s",
            [
                Step("start", "flow.start"),
                Step("left", "data.variable", new Field("variable", "v")),
                Step("assert", "check.assert", new Field("operator", comparison), new Field("right", right)),
            ],
            "start.next > assert.in",
            "left.value > assert.left");

        var (result, _) = await _bench.RunAsync(scene with { Variables = [new("v", left)] }).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(holds ? null : $"SGS3004: It should be '{left}' {comparison} '{right}', and it is not.", result.Reason?.ToString());
    }

    [Theory(Timeout = 15_000)]
    [InlineData("refused", "SGS3005")]
    [InlineData("done", null)]
    public async Task AWayThatNobodyThoughtOfFailsOnlyIfItIsTrouble(string port, string? expected)
    {
        _bench.OnAsk = _ => port;

        var (result, _) = await _bench.RunAsync(Scene("s", [Step("start", "flow.start"), Ask("ask")], "start.next > ask.in")).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Reason?.Code);
        Assert.Equal(expected is null ? null : "refused", result.Reason?.Where.Member);
    }

    /// <summary>Somebody has a machine do something while a scenario waits. It is no step, and nothing that goes wrong with it is the run's.</summary>
    [Fact(Timeout = 15_000)]
    public async Task ADeedIsDoneBesideTheScenario()
    {
        var scene = Scene("s", [Step("start", "flow.start"), Event("wait", "host.wait-for-event", 7), Step("pass", "check.pass")], "start.next > wait.in", "wait.received > pass.in");
        var run = _bench.Start(scene with { Variables = [new("lot", "LOT-7")] });
        await run.SeeWaitingAsync("wait", TestContext.Current.CancellationToken);

        ParameterValue? lot = null;
        _bench.OnAsk = context =>
        {
            lot = context.Variable("lot");
            context.SetVariable("lot", "LOT-8");
            return "refused";
        };

        // A scenario would fail where nothing is joined to 'refused'. Here it is only told.
        Assert.Equal(new DeedResult("refused"), await run.DoAsync(Ask("by-hand")).WaitAsync(TestContext.Current.CancellationToken));
        Assert.Equal((ParameterValue)"LOT-7", lot);
        await run.DoAsync(Ask("by-hand")).WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal((ParameterValue)"LOT-8", lot);
        Assert.Equal(["host.are-you-there", "host.are-you-there"], run.Trace.Read().OfType<DoneByHand>().Select(done => done.Deed.Type));
        Assert.All(run.Trace.Read().OfType<DoneByHand>(), done => Assert.Null(done.Node));
        Assert.DoesNotContain(run.Trace.Read(), happened => happened.Node?.Node.Value == "by-hand");

        _bench.OnAsk = context => throw new NodeFailedException(IssueKinds.NoValue.At(context.Where, ("port", "message")));
        var failed = await run.DoAsync(Ask("by-hand")).WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(("SGS3006", new IssueLocation { Endpoint = LotStart.Etcher }), (failed.Reason?.Code, failed.Reason?.Where));
        _bench.OnAsk = _ => throw new InvalidOperationException("It broke.");
        Assert.Equal("SGS3009: It broke.", (await run.DoAsync(Ask("by-hand")).WaitAsync(TestContext.Current.CancellationToken)).Reason?.ToString());

        // What waits, listens or leads somewhere means nothing alone.
        await Assert.ThrowsAsync<ArgumentException>(() => run.DoAsync(Event("by-hand", "host.wait-for-event", 7)));
        await Assert.ThrowsAsync<ArgumentException>(() => run.DoAsync(Event("by-hand", "host.on-event", 7)));
        await Assert.ThrowsAsync<ArgumentException>(() => run.DoAsync(Log("by-hand")));

        _bench.Happen(7);
        Assert.Equal(new RunResult(RunOutcome.Passed), await run.Completion.WaitAsync(TestContext.Current.CancellationToken));
        Assert.Equal("SGS3016", (await run.DoAsync(Ask("by-hand"))).Reason?.Code);
    }

    /// <summary>One that is still going when the run ends is over before what it works with is put away.</summary>
    [Fact(Timeout = 15_000)]
    public async Task ADeedEndsWithTheRun()
    {
        var scene = Scene("s", [Step("start", "flow.start"), Event("wait", "host.wait-for-event", 7)], "start.next > wait.in");
        var run = _bench.Start(scene);
        await run.SeeWaitingAsync("wait", TestContext.Current.CancellationToken);
        var (isThere, mayGo) = (new TaskCompletionSource(), new TaskCompletionSource());
        var wasDisposed = false;
        _bench.OnAsk = _ =>
        {
            isThere.SetResult();
            mayGo.Task.Wait(TestContext.Current.CancellationToken);
            wasDisposed = _bench.IsDisposed;
            throw new OperationCanceledException();
        };

        var doing = run.DoAsync(Ask("by-hand"));
        await isThere.Task.WaitAsync(TestContext.Current.CancellationToken);
        run.Stop();
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.False(run.Completion.IsCompleted);
        mayGo.SetResult();

        // It was done. What came of it nobody knows, and that is nothing that went wrong.
        Assert.Equal(new DeedResult(null), await doing.WaitAsync(TestContext.Current.CancellationToken));
        Assert.Equal(new RunResult(RunOutcome.Stopped), await run.Completion.WaitAsync(TestContext.Current.CancellationToken));
        Assert.False(wasDisposed);
        Assert.True(_bench.IsDisposed);
    }

    [Fact(Timeout = 15_000)]
    public async Task WhatNobodySawComingEndsTheRunAndNotTheProgram()
    {
        _bench.OnAsk = _ => throw new InvalidOperationException("It broke.");

        var (result, _) = await _bench.RunAsync(Scene("s", [Step("start", "flow.start"), Ask("ask")], "start.next > ask.in")).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal("SGS3009: It broke.", result.Reason?.ToString());
        Assert.Equal("ask", result.Reason?.Where.Node?.Value);
    }

    [Fact(Timeout = 15_000)]
    public async Task AValueThatIsNotThereYetIsSaid()
    {
        var scene = Scene(
            "s",
            [Step("start", "flow.start"), Ask("ask"), Step("branch", "flow.branch")],
            "start.next > branch.in",
            "branch.true > ask.in",
            "ask.hcack > branch.condition");

        var (result, _) = await _bench.RunAsync(scene).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(("SGS3006", "condition"), (result.Reason?.Code, result.Reason?.Where.Member));
    }

    [Fact(Timeout = 15_000)]
    public async Task AVariableThatBecameWhatTheFieldDoesNotTakeIsSaid()
    {
        var scene = Scene("s", [Step("start", "flow.start"), Step("delay", "flow.delay", new Field("seconds", new VariableValue("v")))], "start.next > delay.in");

        var (result, _) = await _bench.RunAsync(scene with { Variables = [new("v", "soon")] }).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(("SGS3007", "seconds"), (result.Reason?.Code, result.Reason?.Where.Member));
    }

    [Fact(Timeout = 15_000)]
    public async Task ACircleWithoutAWaitIsFound()
    {
        var scene = Scene("s", [Step("start", "flow.start"), Step("a", "flow.join"), Step("b", "flow.join") with { IsDisabled = true }], "start.next > a.in", "a.next > b.in", "b.next > a.in");

        var (result, _) = await _bench.RunAsync(scene).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal("SGS3011", result.Reason?.Code);
    }

    [Fact(Timeout = 15_000)]
    public async Task AScenarioThatRunsItselfIsFound()
    {
        var scene = Scene("s", [Step("start", "flow.start"), Step("call", "flow.scenario", new Field("scenario", "s"))], "start.next > call.in");

        var (result, _) = await _bench.RunAsync(scene).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal("SGS2010", result.Reason?.Code);
    }

    [Fact(Timeout = 15_000)]
    public async Task ADelayIsOnTheClockOfTheRun()
    {
        var scene = Scene("s", [Step("start", "flow.start"), Step("delay", "flow.delay", new Field("seconds", 30)), Log("end")], "start.next > delay.in", "delay.next > end.in");
        await using var run = _bench.Start(scene, request => request with { Speed = 20 });

        var waiting = await run.SeeWaitingAsync("delay", TestContext.Current.CancellationToken);
        Assert.Equal(TimeSpan.FromSeconds(30), waiting.Until);

        _bench.Time.Advance(TimeSpan.FromSeconds(1.4));
        Assert.Equal(TimeSpan.FromSeconds(28), run.Elapsed);
        Assert.False(run.Completion.IsCompleted);

        _bench.Time.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Equal(RunOutcome.Completed, (await run.Completion).Outcome);
        Assert.Equal(TimeSpan.FromSeconds(30), run.Trace.Read().OfType<LogWritten>().Single().At);
    }

    [Fact(Timeout = 15_000)]
    public async Task AStepIsOneNodeAndTheClockGoesUntilTheNext()
    {
        var scene = Scene(
            "s",
            [Step("start", "flow.start"), Log("one"), Step("delay", "flow.delay", new Field("seconds", 5)), Log("two")],
            "start.next > one.in",
            "one.next > delay.in",
            "delay.next > two.in");
        await using var run = _bench.Start(scene, request => request with { IsPaused = true });
        await run.StandAsync(["start"], TestContext.Current.CancellationToken);
        Assert.Equal(RunState.Paused, run.State);

        run.Step();
        Assert.DoesNotContain("start", run.StandsAt.Select(node => node.Node.Value));
        await run.StandAsync(["one"], TestContext.Current.CancellationToken);
        run.Step();
        await run.StandAsync(["delay"], TestContext.Current.CancellationToken);
        Assert.Equal(["start", "one"], run.Nodes());
        Assert.Equal(RunState.Paused, run.State);

        run.Step();
        await run.SeeWaitingAsync("delay", TestContext.Current.CancellationToken);
        Assert.Empty(run.StandsAt);
        _bench.Time.Advance(TimeSpan.FromSeconds(5));
        await run.StandAsync(["two"], TestContext.Current.CancellationToken);

        // The next node stands there now, and the clock with it.
        _bench.Time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(TimeSpan.FromSeconds(5), run.Elapsed);
        Assert.Equal(["start", "one", "delay"], run.Nodes());
        run.Resume();
        Assert.Empty(run.StandsAt);
        Assert.Equal(RunOutcome.Completed, (await run.Completion).Outcome);
        Assert.Equal(["one", "two"], run.Lines());
    }

    [Fact(Timeout = 15_000)]
    public async Task ARunStandsStillBeforeABreakpointEachTime()
    {
        var scene = Scene(
            "s",
            [Step("start", "flow.start"), Step("loop", "flow.loop", new Field("count", 3)), Step("delay", "flow.delay", new Field("seconds", 5)), Log("one"), Log("two")],
            "start.next > loop.in",
            "loop.body > delay.in",
            "delay.next > one.in",
            "loop.done > two.in");
        var (one, two) = (new NodeRef(scene.Id, new("one")), new NodeRef(scene.Id, new("two")));
        await using var run = _bench.Start(scene, request => request with { Breakpoints = [one] });
        await run.SeeWaitingAsync("delay", TestContext.Current.CancellationToken);
        Assert.Equal((RunState.Running, 0), (run.State, run.StandsAt.Count));

        _bench.Time.Advance(TimeSpan.FromSeconds(5));
        await run.StandAsync(["one"], TestContext.Current.CancellationToken);
        Assert.Equal(RunState.Paused, run.State);
        Assert.Empty(run.Lines());
        _bench.Time.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(TimeSpan.FromSeconds(5), run.Elapsed);

        // Whoever has seen it there wants it to go on now, and to stand there again the next time.
        run.Resume();
        Assert.Equal(RunState.Running, run.State);
        await run.SeeAsync<NodeWaiting>(waiting => waiting.At == TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(["one"], run.Lines());
        _bench.Time.Advance(TimeSpan.FromSeconds(5));
        await run.StandAsync(["one"], TestContext.Current.CancellationToken);

        // They can be others while it goes on.
        run.Breakpoints = [two];
        run.Resume();
        await run.SeeAsync<NodeWaiting>(waiting => waiting.At == TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        _bench.Time.Advance(TimeSpan.FromSeconds(5));
        await run.StandAsync(["two"], TestContext.Current.CancellationToken);
        Assert.Equal(["one", "one", "one"], run.Lines());

        run.Stop();
        Assert.Equal(new RunResult(RunOutcome.Stopped), await run.Completion.WaitAsync(TestContext.Current.CancellationToken));
        Assert.Empty(run.StandsAt);
        Assert.Throws<ArgumentNullException>(() => run.Breakpoints = null!);
    }

    [Fact(Timeout = 15_000)]
    public async Task ARunGoesToANodeOnce()
    {
        var scene = Scene(
            "s",
            [Step("start", "flow.start"), Step("loop", "flow.loop", new Field("count", 3)), Log("one"), Log("two"), Log("three")],
            "start.next > loop.in",
            "loop.body > one.in",
            "one.next > two.in",
            "loop.done > three.in");
        NodeRef one = new(scene.Id, new("one")), two = new(scene.Id, new("two")), three = new(scene.Id, new("three"));
        await using var run = _bench.Start(scene, request => request with { Until = two });

        await run.StandAsync(["two"], TestContext.Current.CancellationToken);
        Assert.Equal(["one"], run.Lines());

        // It comes by there two times more, and nobody has asked for that.
        run.Resume(three);
        await run.StandAsync(["three"], TestContext.Current.CancellationToken);
        Assert.Equal(["one", "two", "one", "two", "one", "two"], run.Lines());
        run.Resume();
        Assert.Equal(RunOutcome.Completed, (await run.Completion.WaitAsync(TestContext.Current.CancellationToken)).Outcome);

        // What comes before it is what there is to look at now.
        await using var again = _bench.Start(scene, request => request with { Until = two, Breakpoints = [one] });
        await again.StandAsync(["one"], TestContext.Current.CancellationToken);
        again.Breakpoints = [];
        again.Resume();
        Assert.Equal(RunOutcome.Completed, (await again.Completion.WaitAsync(TestContext.Current.CancellationToken)).Outcome);
    }

    /// <summary>A step is that of the way that came first, and the clock is there for it until it is done. The other way stands all the time.</summary>
    [Fact(Timeout = 15_000)]
    public async Task OfTwoWaysOneIsAStepFurther()
    {
        var scene = Scene(
            "s",
            [
                Step("start", "flow.start"), Step("fork", "flow.fork"), Step("first", "flow.delay", new Field("seconds", 1)), Step("delay", "flow.delay", new Field("seconds", 5)),
                Event("wait", "host.wait-for-event", 7), Log("other"), Log("after"),
            ],
            "start.next > fork.in",
            "fork.branch-1 > first.in",
            "first.next > delay.in",
            "fork.branch-2 > wait.in",
            "wait.received > other.in",
            "other.next > after.in");
        await using var run = _bench.Start(scene, request => request with { Until = new NodeRef(request.Scenario!.Value, new("delay")) });
        await run.SeeWaitingAsync("first", TestContext.Current.CancellationToken);
        await run.SeeWaitingAsync("wait", TestContext.Current.CancellationToken);
        _bench.Time.Advance(TimeSpan.FromSeconds(1));
        await run.StandAsync(["delay"], TestContext.Current.CancellationToken);
        _bench.Happen(7);
        await run.StandAsync(["delay", "other"], TestContext.Current.CancellationToken);

        run.Step();
        await run.SeeWaitingAsync("delay", TestContext.Current.CancellationToken);
        await run.SettleAsync(TestContext.Current.CancellationToken);
        Assert.Empty(run.StandsAt);
        _bench.Time.Advance(TimeSpan.FromSeconds(4));
        Assert.Equal(TimeSpan.FromSeconds(5), run.Elapsed);
        _bench.Time.Advance(TimeSpan.FromSeconds(1));

        // Nothing comes after the delay, so it is the other's turn.
        await run.StandAsync(["other"], TestContext.Current.CancellationToken);
        _bench.Time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(TimeSpan.FromSeconds(6), run.Elapsed);
        Assert.Empty(run.Lines());

        run.Step();
        await run.StandAsync(["after"], TestContext.Current.CancellationToken);
        Assert.Equal(["other"], run.Lines());
        run.Resume();
        Assert.Equal(RunOutcome.Completed, (await run.Completion.WaitAsync(TestContext.Current.CancellationToken)).Outcome);
    }

    [Fact(Timeout = 15_000)]
    public async Task AListeningNodeStandsStillWhenItHasHeard()
    {
        var scene = Scene("s", [Event("on", "host.on-event", 7), Log("heard")], "on.next > heard.in");
        await using var run = _bench.Start(scene, request => request with { Breakpoints = [new NodeRef(request.Scenario!.Value, new("on"))] });

        while (_bench.Listening.IsEmpty)
        {
            await Task.Yield();
        }

        Assert.Equal(RunState.Running, run.State);
        var heard = _bench.Listening[7].Begin(null);
        await run.StandAsync(["on"], TestContext.Current.CancellationToken);
        Assert.Empty(run.Nodes());

        run.Step();
        await run.StandAsync(["heard"], TestContext.Current.CancellationToken);
        run.Resume();
        await heard.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["heard"], run.Lines());

        // One that stands there when the run ends has nothing to say to that.
        heard = _bench.Listening[7].Begin(null);
        await run.StandAsync(["on"], TestContext.Current.CancellationToken);
        run.Stop();
        await heard.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(new RunResult(RunOutcome.Stopped), await run.Completion.WaitAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>A scenario that is over takes with it what stood in it, and the step goes to somebody else.</summary>
    [Fact(Timeout = 15_000)]
    public async Task WhatIsGoneHasNoTurn()
    {
        // With many of them some are still on their way out when the step after that is wanted.
        const int Many = 8;
        var gone = Enumerable.Range(2, Many - 1).Select(number => Log($"gone-{number}")).ToList();
        var inner = Scene(
            "inner",
            [Step("start", "flow.start"), Step("fork", "flow.fork", new Field("branches", Many)), Step("pass", "check.pass"), .. gone],
            ["start.next > fork.in", "fork.branch-1 > pass.in", .. gone.Select((log, index) => $"fork.branch-{index + 2} > {log.Id}.in")]);

        // The other way is somewhere on this line when the first of them has the run stand still.
        var line = Enumerable.Range(1, 10).Select(number => Log($"on-{number}")).Append(Log("stays")).ToList();
        var outer = Scene(
            "outer",
            [Step("start", "flow.start"), Step("fork", "flow.fork"), Step("inner", "flow.scenario", new Field("scenario", "inner")), .. line],
            ["start.next > fork.in", "fork.branch-1 > inner.in", "fork.branch-2 > on-1.in", .. line.Zip(line.Skip(1), (from, to) => $"{from.Id}.next > {to.Id}.in")]);

        for (var time = 0; time < 200; time++)
        {
            await using var run = _bench.Start(outer, request => request with { Breakpoints = [.. inner.Nodes.Skip(2).Select(node => new NodeRef(inner.Id, node.Id))] }, inner);
            await run.StandAsync(standing => standing.Count(node => node == "pass" || node.StartsWith("gone", StringComparison.Ordinal)) == Many, TestContext.Current.CancellationToken);
            run.StateChanged += (_, _) =>
            {
                if (run.StandsAt.Count > 0)
                {
                    run.Step();
                }
            };
            run.Step();
            await run.SeeAsync<LogWritten>(line => line.Text == "stays", TestContext.Current.CancellationToken);
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task ARunThatStandsStillCanBeStopped()
    {
        var run = _bench.Start(Scene("s", [Step("start", "flow.start"), Log("one")], "start.next > one.in"), request => request with { IsPaused = true });

        run.Stop();

        Assert.Equal(new RunResult(RunOutcome.Stopped), await run.Completion.WaitAsync(TestContext.Current.CancellationToken));
        Assert.Empty(run.Lines());
        run.Resume();
        Assert.Equal(RunState.Ended, run.State);
        await run.DisposeAsync();
    }

    [Fact(Timeout = 15_000)]
    public async Task AScenarioThatOnlyListensGoesOnUntilItIsStopped()
    {
        await using var run = _bench.Start(Scene("s", [Event("on", "host.on-event", 7), Log("heard")], "on.next > heard.in"));

        while (_bench.Listening.IsEmpty)
        {
            await Task.Yield();
        }

        await _bench.Listening[7].Begin(null).WaitAsync(TestContext.Current.CancellationToken);
        await _bench.Listening[7].Begin(null).WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["on", "heard", "on", "heard"], run.Nodes());
        Assert.Equal(RunState.Running, run.State);

        run.Stop();

        Assert.Equal(RunOutcome.Stopped, (await run.Completion).Outcome);
        Assert.Empty(_bench.Listening);
    }

    [Fact(Timeout = 15_000)]
    public async Task AScenarioWithNothingToBeginIsOver()
    {
        var (result, _) = await _bench.RunAsync(Scene("s", [Log("alone")])).WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new RunResult(RunOutcome.Completed), result);
    }

    /// <summary>What a trigger began belongs to the scenario, also when the main way was faster.</summary>
    [Fact(Timeout = 15_000)]
    public async Task ARunWaitsForWhatItsTriggersBegan()
    {
        var ready = new TaskCompletionSource();
        var scene = Scene(
            "s",
            [Step("start", "flow.start"), Ask("ask"), Event("on", "host.on-event", 7), Log("heard")],
            "start.next > ask.in",
            "on.next > heard.in");
        _bench.OnAsk = context =>
        {
            _ = _bench.Listening[7].Begin(ready.Task);
            return "done";
        };

        await using var run = _bench.Start(scene);
        await run.SeeAsync<NodeFinished>(done => done.Node?.Node.Value == "ask", TestContext.Current.CancellationToken);
        Assert.Empty(run.Lines());

        ready.SetResult();

        Assert.Equal(RunOutcome.Completed, (await run.Completion).Outcome);
        Assert.Equal(["heard"], run.Lines());
    }

    [Fact(Timeout = 15_000)]
    public async Task ARunThatLeavesStudioStandsStillWithoutItsClock()
    {
        var scene = Scene("s", [Step("start", "flow.start"), Ask("one"), Log("two")], "start.next > one.in", "one.done > two.in");

        await using var run = _bench.Start(scene, request => request with
        {
            IsPaused = true,
            MayLeaveStudio = true,
            Project = request.Project with { Links = request.Project.Links.Map(link => link with { Transport = new TcpTransport { Address = "127.0.0.1", Port = 5000 } }) },
        });

        // Somebody out there has begun to wait for T3, and does so whether anybody looks at this window or not.
        _bench.Time.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal((RunState.Paused, TimeSpan.FromSeconds(5)), (run.State, run.Elapsed));
        Assert.Empty(run.Nodes());

        run.Step();
        await run.SeeAsync<NodeFinished>(finished => finished.Node?.Node.Value == "start", TestContext.Current.CancellationToken);
        await run.SettleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["start"], run.Nodes());
        _bench.Time.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(TimeSpan.FromSeconds(10), run.Elapsed);

        // A second is a second there.
        Assert.Throws<InvalidOperationException>(() => run.Speed = 2);
        run.Speed = 1;

        run.Resume();
        Assert.Equal(RunOutcome.Completed, (await run.Completion.WaitAsync(TestContext.Current.CancellationToken)).Outcome);
        Assert.Equal(["start", "one", "two"], run.Nodes());
    }

    [Fact]
    public void AScenarioThatIsNotThereIsNotStarted()
    {
        var request = new RunRequest(LotStart.Project, new("nowhere"));

        Assert.Equal("SGS2013", Assert.Single(_bench.WhyNot(request)).Code);
        Assert.Throws<ArgumentException>(() => _bench.Start(Scene("s", []), _ => request));
    }
}
