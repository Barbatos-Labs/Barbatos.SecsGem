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
        Assert.Equal(Enumerable.Range(1, run.Trace.Count).Select(number => (long)number), run.Trace.Read().Select(happened => happened.Sequence));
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
        var changes = 0;
        await using var run = _bench.Start(scene, request => request with { IsPaused = true });
        run.StateChanged += (_, _) => changes++;
        Assert.Equal(RunState.Paused, run.State);

        run.Step();
        await run.SeeAsync<NodeFinished>(done => done.Node?.Node.Value == "start", TestContext.Current.CancellationToken);
        run.Step();
        await run.SeeAsync<NodeFinished>(done => done.Node?.Node.Value == "one", TestContext.Current.CancellationToken);
        Assert.Equal(["start", "one"], run.Nodes());
        Assert.Equal(RunState.Paused, run.State);

        run.Step();
        await run.SeeWaitingAsync("delay", TestContext.Current.CancellationToken);
        _bench.Time.Advance(TimeSpan.FromSeconds(5));
        await run.SeeAsync<NodeFinished>(done => done.Node?.Node.Value == "delay", TestContext.Current.CancellationToken);

        // The next node stands at the gate now, and the clock with it.
        while (run.Elapsed is var before && Advanced(TimeSpan.FromSeconds(1)) > before)
        {
            await Task.Yield();
        }

        Assert.Equal(["start", "one", "delay"], run.Nodes());
        run.Resume();
        Assert.Equal(RunOutcome.Completed, (await run.Completion).Outcome);
        Assert.Equal(["one", "two"], run.Lines());
        Assert.Equal(5, changes);

        TimeSpan Advanced(TimeSpan by)
        {
            _bench.Time.Advance(by);
            return run.Elapsed;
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
