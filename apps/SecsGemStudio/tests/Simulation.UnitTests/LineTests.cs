// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Tests;

namespace Barbatos.SecsGemStudio.Simulation.UnitTests;

/// <summary>Lots that go through a line, each through the machines of its route.</summary>
/// <remarks>
/// Its clock goes a thousand times as fast as the one on the wall. None of them asks how long something took there, but
/// only in which order it was and how long by the clock of the run.
/// </remarks>
public sealed class LineTests
{
    private static readonly Id<Endpoint> A = new("a");
    private static readonly Id<Endpoint> B = new("b");
    private static readonly Id<Endpoint> C = new("c");
    private static readonly Id<Scenario> Ready = new("ready");
    private static readonly Id<Scenario> Work = new("work");

    private readonly Bench _bench = new(isOnRealTime: true);

    [Fact(Timeout = 60_000)]
    public async Task EveryLotGoesItsRouteAndNoMachineHasTwo()
    {
        var run = await RunAsync(TestContext.Current.CancellationToken, Factory(
            new() { Lots = 30, ReleaseSeconds = 7, MoveSeconds = 2 },
            [Make("long", Step("first", 10, [A]), Step("second", 21, [B, C]) with { Spread = 9 }, Step("third", 5, [A])), Make("short", Step("only", 8, [C]))]));

        var lots = run.Line!.Lots;
        Assert.Equal((30, 30L), (lots.Count, run.Line.Count.Done));
        Assert.Equal(["long", "short"], lots.Select(lot => lot.Product.Id.Value).Distinct().Order());

        var late = 0;

        Assert.All(lots, lot =>
        {
            Assert.Equal(LotState.Done, lot.State);
            Assert.Equal(Enumerable.Range(0, lot.Product.Route.Count), lot.Visits.Select(visit => visit.Step));
            Assert.All(lot.Visits, visit => Assert.Contains(visit.Machine, lot.Product.Route[visit.Step].Machines));

            var before = lot.ReleasedAt;

            foreach (var visit in lot.Visits)
            {
                var step = lot.Product.Route[visit.Step];
                Assert.True(visit.From - before >= TimeSpan.FromSeconds(2), $"{lot.Id} was on its way for {visit.From - before}");
                Assert.True(visit.To!.Value - visit.From >= TimeSpan.FromSeconds((double)(step.Seconds - step.Spread)), $"{lot.Id} was done after {visit.To - visit.From}");
                late += visit.To.Value - visit.From > TimeSpan.FromSeconds((double)(step.Seconds + step.Spread) + 1) ? 1 : 0;
                before = visit.To.Value;
            }
        });

        // A second of the line is a thousandth on the wall, and a computer that has much to do misses one now and then.
        Assert.InRange(late, 0, lots.Sum(lot => lot.Visits.Count) / 4);

        foreach (var atOne in lots.SelectMany(lot => lot.Visits).GroupBy(visit => visit.Machine))
        {
            var inOrder = atOne.OrderBy(visit => visit.From).ToArray();
            Assert.All(inOrder.Zip(inOrder.Skip(1)), pair => Assert.True(pair.First.To <= pair.Second.From, $"{atOne.Key} had two at {pair.Second.From}"));
        }

        // Two can do the second step, and neither of them is left out.
        Assert.Equal([B, C], lots.SelectMany(lot => lot.Visits).Where(visit => visit.Step == 1).Select(visit => visit.Machine).Distinct().Order());
        Assert.Equal(lots.Sum(lot => lot.Visits.Count), run.Line.Machines.Sum(machine => machine.Lots));
    }

    [Fact(Timeout = 60_000)]
    public async Task TheSameSeedMakesTheSameLotsAndAnotherOneMakesOthers()
    {
        var factory = Factory(
            new() { Lots = 40, ReleaseSeconds = 3, HotRate = 20, Seed = 7 },
            [Make("one", Step("first", 10, [A]) with { Spread = 5, FailRate = 10 }), Make("other", Step("first", 10, [B]) with { Spread = 5, FailRate = 10 })]);

        var first = Told(await RunAsync(TestContext.Current.CancellationToken, factory));
        var again = Told(await RunAsync(TestContext.Current.CancellationToken, factory));
        var other = Told(await RunAsync(TestContext.Current.CancellationToken, factory with { Plan = factory.Plan with { Seed = 8 } }));

        Assert.Equal(first, again);
        Assert.NotEqual(first, other);

        // What chance makes of it is what was asked for, more or less.
        Assert.InRange(first.Sum(lot => lot.Bad.Count), 40 * 25 * 0.06, 40 * 25 * 0.14);
        Assert.InRange(first.Count(lot => lot.IsHot), 2, 16);

        static List<(string Id, string Product, bool IsHot, ValueList<BadUnit> Bad)> Told(ISimulationRun run)
            => [.. run.Line!.Lots.Select(lot => (lot.Id, lot.Product.Id.Value, lot.IsHot, lot.Visits[0].Bad))];
    }

    /// <summary>Three machines can do it, and which of them gets a lot is up to which was free a moment earlier. What comes of the lot is not.</summary>
    [Fact(Timeout = 60_000)]
    public async Task ChanceIsAboutTheLotAndNotAboutTheMachineThatItGets()
    {
        var chance = Bench.Scene(Work.Value, [LotStart.Step("start", "flow.start"), LotStart.Step("breaks", "flow.chance", new Field("percent", 40)), LotStart.Step("broken", "check.fail", new Field("reason", "broken"))], "start.next > breaks.in", "breaks.yes > broken.in");
        var held = new List<string>();

        foreach (var machine in new[] { A, B, C })
        {
            var run = await RunAsync(TestContext.Current.CancellationToken, Factory(new() { Lots = 30, MostLots = 30, ReleaseSeconds = 1 }, [Make("one", Step("only", 1, [machine]) with { Scenario = Work })], chance));
            held.Add(string.Join(' ', run.Line!.Lots.Where(lot => lot.State == LotState.Held).Select(lot => lot.Id)));
        }

        Assert.InRange(held[0].Split(' ').Length, 6, 18);
        Assert.Single(held.Distinct());
    }

    [Fact(Timeout = 60_000)]
    public async Task AHotLotGoesBeforeAllOthersThatWait()
    {
        var run = await RunAsync(TestContext.Current.CancellationToken, Factory(new() { Lots = 40, MostLots = 40, ReleaseSeconds = 2, MoveSeconds = 0, HotRate = 30 }, [Make("one", Step("only", 10, [A]))]));
        var lots = run.Line!.Lots;
        var (hot, others) = (lots.Where(lot => lot.IsHot).ToArray(), lots.Where(lot => !lot.IsHot).ToArray());
        Assert.NotEmpty(hot);

        foreach (var lot in others)
        {
            var from = lot.Visits[0].From;
            Assert.DoesNotContain(hot, waiting => waiting.ReleasedAt < from - TimeSpan.FromSeconds(1) && waiting.Visits[0].From > from);
        }

        // Among those that are alike, the one that came first.
        Assert.Equal(others.Select(lot => lot.Id), others.OrderBy(lot => lot.Visits[0].From).Select(lot => lot.Id));
    }

    [Fact(Timeout = 60_000)]
    public async Task ThereAreNeverMoreLotsInTheLineThanThePlanWants()
    {
        var run = await RunAsync(TestContext.Current.CancellationToken, Factory(new() { Lots = 20, MostLots = 3, ReleaseSeconds = 1 }, [Make("one", Step("only", 10, [A]))]));
        var (most, now) = (0, new HashSet<string>());

        foreach (var changed in run.Trace.Read().OfType<LotChanged>())
        {
            _ = changed.State == LotState.Done ? now.Remove(changed.Lot!) : now.Add(changed.Lot!);
            most = Math.Max(most, now.Count);
        }

        Assert.Equal((3, 0), (most, now.Count));
    }

    [Fact(Timeout = 60_000)]
    public async Task ALotThatFailsIsHeldAndTheOthersGoOn()
    {
        _bench.OnAsk = context => context.Filled("{lot.id}") is "one-2" ? "timeout" : "done";
        var run = await RunAsync(TestContext.Current.CancellationToken, Factory(new() { Lots = 6, ReleaseSeconds = 1 }, [Make("one", Step("only", 3, [A]) with { Scenario = Work }, Step("last", 1, [B]))], AskingFor(Work)));

        var result = await run.Completion;
        Assert.Equal((RunOutcome.Failed, IssueKinds.LotsLeft), (result.Outcome, result.Reason!.Kind));
        Assert.Equal("one-2", result.Reason.Arguments.Find(argument => argument.Name == "lot").Value);

        var line = run.Line!;
        Assert.Equal((5L, 1), (line.Count.Done, line.Count.Held));
        var held = line.Find("one-2")!;
        Assert.Equal((LotState.Held, 0, (Id<Endpoint>?)A), (held.State, held.Step, held.Machine));
        Assert.Equal((IssueKinds.LeadsNowhere, new Id<Node>("ask")), (held.Trouble!.Kind, held.Trouble.Where.Node));
        Assert.Equal(held.Trouble, Assert.Single(held.Visits).Trouble);
        Assert.Contains(run.Trace.Read().OfType<LotChanged>(), changed => changed is { Lot: "one-2", State: LotState.Held, Reason: not null });

        // It is over, and nobody is there any more who would take it.
        Assert.False(line.Release("one-2"));
    }

    [Fact(Timeout = 60_000)]
    public async Task ALotThatIsReleasedGoesThroughTheSameStepAgain()
    {
        var asked = 0;
        _bench.OnAsk = context => context.Filled("{lot.id}") is "one-2" && Interlocked.Increment(ref asked) == 1 ? "timeout" : "done";
        await using var run = Start(Factory(new() { ReleaseSeconds = 1 }, [Make("one", Step("only", 3, [A]) with { Scenario = Work })], AskingFor(Work)));

        await run.SeeAsync<LotChanged>(changed => changed is { Lot: "one-2", State: LotState.Held }, TestContext.Current.CancellationToken);
        Assert.False(run.Line!.Release("one-1"));
        Assert.True(run.Line.Release("one-2"));
        Assert.False(run.Line.Release("one-2"));
        await run.SeeAsync<LotChanged>(changed => changed is { Lot: "one-2", State: LotState.Done }, TestContext.Current.CancellationToken);

        var lot = run.Line.Find("one-2")!;
        Assert.Equal([0, 0], lot.Visits.Select(visit => visit.Step));
        Assert.Equal([true, false], lot.Visits.Select(visit => visit.Trouble is not null));
        Assert.Null(lot.Trouble);

        // A plan without an end has none until somebody makes one.
        run.Stop();
        Assert.Equal(RunOutcome.Stopped, (await run.Completion).Outcome);
    }

    [Fact(Timeout = 60_000)]
    public async Task AMachineThatCannotBeMadeReadyTakesNoLots()
    {
        var made = new ConcurrentBag<string>();
        _bench.OnAsk = context =>
        {
            made.Add(context.Filled("{machine.id} {step.name}"));
            return context.Filled("{machine.id}") == "a" ? "timeout" : "done";
        };

        var step = Step("only", 3, [A, B]) with { Preparation = Ready };
        var run = await RunAsync(TestContext.Current.CancellationToken, Factory(new() { Lots = 8, ReleaseSeconds = 1 }, [Make("one", step, step with { Name = "again" })], AskingFor(Ready)));

        Assert.Equal(RunOutcome.Completed, (await run.Completion).Outcome);
        Assert.Equal([(A, MachineWork.Down, 0), (B, MachineWork.Idle, 16)], run.Line!.Machines.Select(machine => (machine.Machine, machine.Work, machine.Lots)));
        Assert.Equal(IssueKinds.LeadsNowhere, run.Line.Machines[0].Trouble!.Kind);
        Assert.Equal([IssueKinds.LeadsNowhere, IssueKinds.MachineDown], run.Trace.Read().OfType<IssueNoted>().Select(noted => noted.Issue.Kind));

        // Each of them once, however many steps want it.
        Assert.Equal(["a only", "b only"], made.Order());

        // And if there is no other, nothing can come of it.
        _bench.OnAsk = _ => "timeout";
        var result = await (await RunAsync(TestContext.Current.CancellationToken, Factory(new() { Lots = 3 }, [Make("one", step)], AskingFor(Ready)))).Completion;
        Assert.Equal((RunOutcome.Failed, IssueKinds.LotsLeft), (result.Outcome, result.Reason!.Kind));
        Assert.Equal(IssueKinds.LeadsNowhere.Code, result.Reason.Arguments.Find(argument => argument.Name == "code").Value);
    }

    /// <summary>A machine whose link is gone would take one lot after the other and hold them all.</summary>
    [Fact(Timeout = 60_000)]
    public async Task AMachineIsMadeReadyAgainOnlyIfItsLinkIsGone()
    {
        var (ready, lots) = (0, 0);
        _bench.OnAsk = context =>
        {
            if (context.Where.Scenario == Ready)
            {
                ready++;
            }
            else if (++lots == 3)
            {
                _bench.Connection = null;
            }

            // With the first lot something is wrong, and not with the machine.
            return _bench.Connection is null || lots == 1 ? "timeout" : "done";
        };

        await using var run = Start(Factory(
            new() { ReleaseSeconds = 1 },
            [Make("one", Step("only", 3, [A]) with { Preparation = Ready, Scenario = Work }), Make("two", Step("else", 1, [B]))],
            AskingFor(Ready),
            AskingFor(Work)));

        // It cannot be made ready either, so it takes no more.
        var down = await run.SeeAsync<IssueNoted>(noted => noted.Issue.Kind == IssueKinds.MachineDown, TestContext.Current.CancellationToken);
        await run.SeeAsync<LotChanged>(changed => changed.State == LotState.Done && changed.At > down.At + TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
        Assert.Equal((2, 2), (ready, run.Line!.Count.Held));

        // That it is made ready is about no lot, although it was one that found out.
        Assert.All(run.Trace.Read().Where(happened => happened.Node?.Scenario == Ready || happened is IssueNoted), happened => Assert.Null(happened.Lot));
        Assert.Equal((MachineWork.Down, IssueKinds.LeadsNowhere), (run.Line.Machines[0].Work, run.Line.Machines[0].Trouble?.Kind));

        // Somebody has seen to it, and lets the lot go on.
        _bench.Connection = 2;
        var held = run.Line.Lots.Last(lot => lot.State == LotState.Held);
        Assert.True(run.Line.Release(held.Id));
        await run.SeeAsync<LotChanged>(changed => changed.Lot == held.Id && changed.State == LotState.Done, TestContext.Current.CancellationToken);
        Assert.Equal((3, 1, null), (ready, run.Line.Count.Held, run.Line.Machines[0].Trouble));
    }

    /// <summary>A link that comes back by itself is there when anybody asks, and the machine has forgotten everything all the same.</summary>
    [Theory(Timeout = 60_000)]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task AMachineThatIsConnectedAgainIsMadeReadyBeforeItsNextLot(bool isAtWork, int held)
    {
        var (readyOn, lots) = (new List<int?>(), 0);
        _bench.OnAsk = context =>
        {
            if (context.Where.Scenario == Ready)
            {
                readyOn.Add(_bench.Connection);
                return "done";
            }

            if (++lots == 3 && isAtWork)
            {
                _bench.Connection = 2;
            }

            return readyOn[^1] == _bench.Connection ? "done" : "timeout";
        };

        // A minute between two lots, so that the machine stands still while nobody wants anything of it.
        await using var run = Start(Factory(
            new() { Lots = 8, ReleaseSeconds = 60 },
            [Make("one", Step("only", 3, [A]) with { Preparation = Ready, Scenario = Work })],
            AskingFor(Ready),
            AskingFor(Work)));

        if (!isAtWork)
        {
            await run.SeeAsync<LotChanged>(changed => changed.State == LotState.Done, TestContext.Current.CancellationToken);
            _bench.Connection = 2;
        }

        await run.Completion.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal((held, 8L - held), (run.Line!.Count.Held, run.Line.Count.Done));
        Assert.Equal([1, 2], readyOn);
    }

    [Fact(Timeout = 60_000)]
    public async Task AScenarioKnowsItsLotItsStepAndItsMachine()
    {
        var scene = Bench.Scene(
            "work",
            [
                LotStart.Step("start", "flow.start"),
                Bench.Log("told", "{lot.id}|{lot.product}|{lot.size}|{lot.hot}|{step.name}|{step.number}|{step.recipe}|{step.seconds}|{step.good}|{step.bad}|{step.material}|{machine.name}|{machine.id}|{other.thing}|{}"),
                LotStart.Step("log", "check.log", new Field("text", new VariableValue("lot.id"))),
                LotStart.Step("wait", "flow.delay", new Field("seconds", new VariableValue("step.seconds"))),
            ],
            "start.next > told.in",
            "told.next > log.in",
            "log.next > wait.in");

        var step = Step("Die bond", 12, [B]) with { Scenario = Work, Recipe = "DB-7", Materials = [new("Paste", "P{number}", 100)] };
        var run = await RunAsync(TestContext.Current.CancellationToken, Factory(new() { Lots = 1 }, [Make("one", Step("before", 1, [A]), step)], scene));

        Assert.Equal(["one-1|one|25|false|Die bond|2|DB-7|12|25|0|P1|Machine b|b|{other.thing}|{}", "one-1"], run.Lines());
        var visit = run.Line!.Lots[0].Visits[1];
        Assert.InRange((visit.To!.Value - visit.From).TotalSeconds, 12, 13);

        // And the trace says it of each of them.
        Assert.All(run.Trace.Read().Where(happened => happened.Node is not null), happened => Assert.Equal(("one-1", (Id<Endpoint>?)B), (happened.Lot, happened.Stamp.Machine)));
    }

    [Fact(Timeout = 60_000)]
    public async Task AVariableOfTheScenarioGoesBeforeWhatALotHas()
    {
        var scene = Bench.Scene("work", [LotStart.Step("start", "flow.start"), Bench.Log("told", "{lot.id} {lot.product}")], "start.next > told.in") with { Variables = [new("lot.id", "mine")] };
        var run = await RunAsync(TestContext.Current.CancellationToken, Factory(new() { Lots = 1 }, [Make("one", Step("only", 1, [A]) with { Scenario = Work })], scene));

        Assert.Equal(["mine one"], run.Lines());
    }

    [Fact(Timeout = 60_000)]
    public async Task AUnitThatIsTakenOutDoesNotComeToTheNextMachine()
    {
        var scene = Bench.Scene(
            "work",
            [
                LotStart.Step("start", "flow.start"),
                LotStart.Step("units", "lot.units"),
                LotStart.Step("which", "flow.switch", new Field("cases", new ListValue(["3"]))),
                LotStart.Step("number", "data.variable", new Field("variable", "unit.number")),
                LotStart.Step("reject", "lot.reject", new Field("reason", "Scratch on {unit.code}")),
                Bench.Log("seen", "{step.name} {unit.number}"),
            ],
            "start.next > units.in",
            "units.body > seen.in",
            "seen.next > which.in",
            "number.value > which.value",
            "which.case:3 > reject.in");

        var run = await RunAsync(TestContext.Current.CancellationToken, Factory(new() { Lots = 1 }, [Make("one", Step("first", 1, [A]) with { Scenario = Work }, Step("second", 1, [B]) with { Scenario = Work }) with { LotSize = 4 }], scene));

        Assert.Equal(["first 1", "first 2", "first 3", "first 4", "second 1", "second 2", "second 4"], run.Lines());
        var lot = Assert.Single(run.Line!.Lots);
        Assert.Equal(3, lot.Good);
        Assert.Equal([new BadUnit(3, "Scratch on one-1/3")], lot.Visits[0].Bad);
        Assert.Empty(lot.Visits[1].Bad);
        Assert.Equal(
            [new(1, "one-1/1"), new(2, "one-1/2"), new(3, "one-1/3", 0, "Scratch on one-1/3"), new(4, "one-1/4")],
            run.Line.UnitsOf("one-1"));
        Assert.Equal((3L, 1L), (run.Line.Count.Good, run.Line.Count.Bad));
    }

    [Fact(Timeout = 60_000)]
    public async Task AReelIsUsedUpBeforeTheNextOneIsTaken()
    {
        var step = Step("only", 2, [A, B]) with { Materials = [new("Wire", "W{number:00}", 30), new("Paste", "P{number}", 1000)] };
        var run = await RunAsync(TestContext.Current.CancellationToken, Factory(new() { Lots = 10, ReleaseSeconds = 1 }, [Make("one", step) with { LotSize = 20 }]));

        foreach (var atOne in run.Line!.Lots.SelectMany(lot => lot.Visits).GroupBy(visit => visit.Machine))
        {
            var visits = atOne.OrderBy(visit => visit.From).Select(visit => visit.Materials.Where(code => code[0] == 'W').ToArray()).ToArray();

            // 20 of 30, then the last 10 and 10 of the next, then the 20 that are left of that, and so on.
            Assert.Equal(Enumerable.Range(0, visits.Length).Select(index => index % 3 == 1 ? 2 : 1), visits.Select(codes => codes.Length));
            Assert.All(Enumerable.Range(1, visits.Length - 1), index => Assert.Equal(index % 3 == 0, visits[index][0] != visits[index - 1][^1]));
        }

        // No two machines have the same one.
        var owners = run.Line.Lots.SelectMany(lot => lot.Visits).SelectMany(visit => visit.Materials, (visit, code) => (code, visit.Machine)).Distinct().ToLookup(pair => pair.code);
        Assert.All(owners, owner => Assert.Single(owner));
    }

    [Fact(Timeout = 60_000)]
    public async Task AScenarioOfARouteCanBeTriedByItself()
    {
        var token = TestContext.Current.CancellationToken;
        _bench.OnAsk = _ => "done";
        var work = Bench.Scene("work", [LotStart.Step("start", "flow.start"), Bench.Log("told", "{lot.id} {step.name} {machine.id}"), LotStart.Step("pass", "check.pass")], "start.next > told.in", "told.next > pass.in");
        var ready = Bench.Scene("ready", [LotStart.Step("start", "flow.start"), Bench.Log("told", "{step.name} {machine.id}")], "start.next > told.in");
        var factory = Factory(new(), [Make("one", Step("first", 9, [B]), Step("second", 9, [C, A]) with { Scenario = Work, Preparation = Ready })], work, ready);

        var run = _bench.Start(new RunRequest(factory, Work) { Speed = 1000 });
        Assert.Equal(RunOutcome.Passed, (await run.Completion.WaitAsync(token)).Outcome);
        Assert.Equal(["second c", "one-1 second c"], run.Lines());
        Assert.Null(run.Line);

        run = _bench.Start(new RunRequest(factory, Ready) { Speed = 1000 });
        Assert.Equal(RunOutcome.Completed, (await run.Completion.WaitAsync(token)).Outcome);
        Assert.Equal(["second c"], run.Lines());
    }

    [Fact(Timeout = 60_000)]
    public async Task WithoutALotThereIsNothingToFillIn()
    {
        foreach (var node in new[] { Bench.Log("odd", "{lot.id}"), LotStart.Step("odd", "lot.reject"), LotStart.Step("odd", "lot.units") })
        {
            var scene = Bench.Scene("alone", [LotStart.Step("start", "flow.start"), node], "start.next > odd.in");
            var result = await _bench.Start(new RunRequest(Bench.Project(scene), scene.Id) { Speed = 1000 }).Completion.WaitAsync(TestContext.Current.CancellationToken);

            Assert.Equal((RunOutcome.Failed, IssueKinds.NoLot, new Id<Node>("odd")), (result.Outcome, result.Reason!.Kind, result.Reason.Where.Node));
        }
    }

    /// <summary>The line has settled at the beginning which ones it will be. Whoever looks is not told of it before it is so.</summary>
    [Fact(Timeout = 60_000)]
    public async Task AUnitIsNotBadBeforeItsStepIsOver()
    {
        ISimulationRun? run = null;
        List<(string Told, int Good, int Bad)> seen = [];
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _bench.OnAsk = context =>
        {
            started.Task.Wait(TestContext.Current.CancellationToken);
            seen.Add((context.Filled("{step.bad}"), run!.Line!.Find("one-1")!.Good, run.Line.UnitsOf("one-1").Count(unit => unit.BadAt is not null)));
            return "done";
        };

        await using var made = run = Start(Factory(new() { Lots = 1 }, [Make("one", Step("first", 1, [A]) with { Scenario = Work, FailRate = 100 }, Step("second", 1, [B]) with { Scenario = Work }) with { LotSize = 4 }], AskingFor(Work)));
        started.SetResult();
        await run.Completion.WaitAsync(TestContext.Current.CancellationToken);

        // The machine knows it, so that it can report how many there are.
        Assert.Equal([("4", 4, 0), ("0", 0, 4)], seen);
    }

    [Fact(Timeout = 60_000)]
    public async Task ALineThatStandsStillDoesNothing()
    {
        await using var run = Start(Factory(new() { ReleaseSeconds = 1 }, [Make("one", Step("only", 3, [A]))]));
        await run.SeeAsync<LotChanged>(changed => changed.State == LotState.Done, TestContext.Current.CancellationToken);

        run.Pause();
        await run.SettleAsync(TestContext.Current.CancellationToken);
        var (at, count) = (run.Elapsed, run.Trace.Count);
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.Equal((at, count), (run.Elapsed, run.Trace.Count));

        var done = run.Line!.Count.Done;
        run.Resume();
        await run.SeeAsync<LotChanged>(changed => changed.State == LotState.Done && changed.At > at, TestContext.Current.CancellationToken);
        Assert.True(run.Line.Count.Done > done);
    }

    [Fact(Timeout = 60_000)]
    public async Task ALotThatLeftLongAgoIsForgotten()
    {
        var run = await RunAsync(TestContext.Current.CancellationToken, Factory(
            new() { Lots = ILine.MostKept + 30, MostLots = 50, ReleaseSeconds = 0.1m, MoveSeconds = 0 },
            [Make("one", Step("only", 0.1m, [A, B, C])) with { LotSize = 1 }]));

        Assert.Equal(ILine.MostKept + 30, run.Line!.Count.Done);
        Assert.Equal(ILine.MostKept, run.Line.Lots.Count);
        Assert.Null(run.Line.Find("one-1"));
        Assert.Empty(run.Line.UnitsOf("one-1"));
        Assert.NotNull(run.Line.Find($"one-{ILine.MostKept + 30}"));
    }

    [Fact]
    public void AProjectThatMakesNothingHasNoLine()
    {
        Assert.Equal([IssueKinds.NothingToMake], _bench.WhyNot(new RunRequest(Factory(new(), []), null)).Select(issue => issue.Kind));
        Assert.Equal([IssueKinds.NothingToMake], _bench.WhyNot(new RunRequest(Factory(new(), [Make("one")]), null)).Select(issue => issue.Kind));
        Assert.Empty(_bench.WhyNot(new RunRequest(Factory(new(), [Make("one", Step("only", 1, [A]))]), null)));
    }

    private static SimulationProject Factory(ProductionPlan plan, ValueList<Product> products, params Scenario[] scenarios) => LotStart.Project with
    {
        Endpoints = [.. LotStart.Project.Endpoints, .. new[] { A, B, C }.Select(id => new Endpoint { Id = id, Name = $"Machine {id}", Role = EndpointRole.Equipment })],
        Scenarios = [.. scenarios],
        Products = products,
        Plan = plan,
    };

    private static Product Make(string id, params ValueList<Operation> route) => new()
    {
        Id = new(id),
        Name = id,
        LotCode = $"{id}-{{number}}",
        UnitCode = "{lot.id}/{number}",
        Route = route,
    };

    private static Operation Step(string name, decimal seconds, ValueList<Id<Endpoint>> machines) => new() { Name = name, Seconds = seconds, Machines = machines };

    /// <summary>Has the host ask the machine whether it is there. What the test says to that is how it goes on.</summary>
    private static Scenario AskingFor(Id<Scenario> id)
        => Bench.Scene(id.Value, [LotStart.Step("start", "flow.start"), LotStart.Step("ask", "host.are-you-there"), LotStart.Step("wait", "flow.delay", new Field("seconds", 1))], "start.next > ask.in", "ask.done > wait.in");

    private ISimulationRun Start(SimulationProject factory) => _bench.Start(new RunRequest(factory, null) { Speed = RunRequest.FastestSpeed });

    private async Task<ISimulationRun> RunAsync(CancellationToken cancellationToken, SimulationProject factory)
    {
        var run = Start(factory);
        await run.Completion.WaitAsync(cancellationToken);
        return run;
    }
}
