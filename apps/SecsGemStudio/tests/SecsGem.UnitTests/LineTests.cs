// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Simulation;
using Barbatos.SecsGemStudio.Tests;

namespace Barbatos.SecsGemStudio.SecsGem.UnitTests;

/// <summary>A small factory at work, over the protocol itself, a thousand times as fast as the clock on the wall.</summary>
public sealed class LineTests
{
    private readonly Floor _floor = new(isOnRealTime: true);

    [Fact(Timeout = 120_000)]
    public async Task LotsGoThroughMachinesThatTalk()
    {
        const int Lots = 25;
        await using var run = _floor.Engine.Start(new RunRequest(SmallFab.For(Lots), null) { Speed = RunRequest.FastestSpeed });
        var result = await run.Completion.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal((RunOutcome.Completed, null), (result.Outcome, result.Reason));
        Assert.Equal((Lots, 0), (run.Line!.Count.Done, run.Line.Count.Held));
        var sent = run.Trace.Read().OfType<FrameSent>().Where(frame => frame.Kind == FrameKind.Data).ToArray();

        // Each machine is made ready once, and all that it says to that is its own.
        foreach (var link in SmallFab.Project.Links)
        {
            Assert.Equal(1, sent.Count(frame => frame.Link == link.Id && frame.Name == "S2F33"));
            Assert.All(sent.Where(frame => frame.Link == link.Id), frame => Assert.Equal(link.Equipment.Endpoint, frame.Stamp.Machine));
        }

        // One order for each visit to a machine with that scenario, and the lot of the visit is in it.
        var visits = run.Line.Lots.SelectMany(lot => lot.Visits, (lot, visit) => (Lot: lot, Visit: visit, Step: lot.Product.Route[visit.Step])).Where(at => at.Step.Scenario == SmallFab.Process).ToArray();
        var orders = sent.Where(frame => frame.Name == "S2F41").ToArray();
        Assert.Equal(visits.Select(at => (at.Lot.Id, at.Visit.Machine)).Order(), orders.Select(frame => (frame.Lot!, frame.Stamp.Machine!.Value)).Order());
        Assert.All(orders, frame => Assert.Contains($"'{frame.Lot}'", _floor.Reader.ToSml(frame), StringComparison.Ordinal));
        Assert.Contains(orders, frame => _floor.Reader.ToSml(frame).Contains("'BOND-7'", StringComparison.Ordinal));

        // What a machine says when it is done is about the lot that it was given, and about as many good ones as there are.
        var reports = sent.Where(frame => frame.Name == "S6F11" && Equals(_floor.Reader.SubjectOf(frame), (ParameterValue)102)).ToArray();
        Assert.Equal(visits.Length, reports.Length);
        Assert.All(reports, frame => Assert.Contains($"'{frame.Lot}'", _floor.Reader.ToSml(frame), StringComparison.Ordinal));

        // What the standard answers by itself has no node, and belongs to the lot all the same.
        Assert.All(sent.Where(frame => frame.Name is "S2F42" or "S6F12"), frame => Assert.NotNull(frame.Lot));
        Assert.Contains(sent, frame => frame.Node is null && frame.Lot is not null);

        // No answer was late because the clock went fast.
        Assert.DoesNotContain(sent, frame => frame.Name.StartsWith("S9", StringComparison.Ordinal));
    }

    [Fact(Timeout = 60_000)]
    public async Task ATesterLooksAtTheCodeOfEachUnit()
    {
        await using var run = _floor.Engine.Start(new RunRequest(SmallFab.For(30), null) { Speed = RunRequest.FastestSpeed });
        await run.Completion.WaitAsync(TestContext.Current.CancellationToken);

        var bad = run.Line!.Lots.SelectMany(lot => lot.Visits).SelectMany(visit => visit.Bad).Where(unit => unit.Reason.Length > 0).ToArray();
        Assert.Contains(bad, unit => unit.Reason == "No code");
        Assert.Contains(bad, unit => unit.Reason.StartsWith("Leakage at L", StringComparison.Ordinal));
        Assert.Equal(run.Line.Count.Good + run.Line.Count.Bad, run.Line.Lots.Sum(lot => lot.Size));
        Assert.Equal(run.Line.Count.Bad, run.Line.Lots.Sum(lot => run.Line.UnitsOf(lot.Id).Count(unit => unit.BadAt is not null)));
    }

    /// <summary>The cable of a machine comes out while it has a lot. That lot is held, the machine is connected again, and the next ones go through.</summary>
    [Fact(Timeout = 60_000)]
    public async Task ACableThatComesOutHoldsOneLotAndNotAllThatFollow()
    {
        const int Lots = 12;
        await using var run = _floor.Engine.Start(new RunRequest(SmallFab.For(Lots), null) { Speed = 20 });
        await run.SeeAsync<LotChanged>(changed => changed is { State: LotState.Running, Step: 0 }, TestContext.Current.CancellationToken);
        var cut = new Node { Id = new("by-hand"), Type = "fault.cut-cable", Endpoint = SmallFab.Saw };
        Assert.Equal(new DeedResult("next"), await run.DoAsync(cut).WaitAsync(TestContext.Current.CancellationToken));
        run.Speed = RunRequest.FastestSpeed;

        var held = await run.SeeAsync<LotChanged>(changed => changed.State == LotState.Held, TestContext.Current.CancellationToken);
        await run.SeeAsync<LotChanged>(changed => changed.State == LotState.Running && changed.Machine == SmallFab.Saw && changed.Sequence > held.Sequence, TestContext.Current.CancellationToken);
        Assert.True(run.Line!.Release(held.Lot!));
        var result = await run.Completion.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal((RunOutcome.Completed, null), (result.Outcome, result.Reason));
        Assert.Equal((Lots, 0), (run.Line.Count.Done, run.Line.Count.Held));
        Assert.Equal([held.Lot!], run.Trace.Read().OfType<LotChanged>().Where(changed => changed.State == LotState.Held).Select(changed => changed.Lot!));
        Assert.Equal(2, run.Trace.Read().OfType<FrameSent>().Count(frame => frame.Name == "S2F33" && frame.Stamp.Machine == SmallFab.Saw));
    }

    /// <summary>The cable of a machine that stands still comes out and is back at once. Nobody has missed anything, and it has forgotten its reports all the same.</summary>
    [Fact(Timeout = 60_000)]
    public async Task AMachineThatWasAwayForAMomentIsAskedForItsReportsAgain()
    {
        const int Lots = 3;

        // Ten minutes between two lots: half a minute of a clock on the wall for what is done by hand.
        var project = SmallFab.For(Lots);
        await using var run = _floor.Engine.Start(new RunRequest(project with { Plan = project.Plan with { ReleaseSeconds = 600 } }, null) { Speed = 20 });
        await run.SeeAsync<LotChanged>(changed => changed is { State: LotState.Running, Step: 1 }, TestContext.Current.CancellationToken);

        foreach (var (type, port) in new[] { ("fault.cut-cable", "next"), ("link.connect", "selected") })
        {
            Assert.Equal(new DeedResult(port), await run.DoAsync(new Node { Id = new("by-hand"), Type = type, Endpoint = SmallFab.Saw }).WaitAsync(TestContext.Current.CancellationToken));
        }

        run.Speed = RunRequest.FastestSpeed;
        await run.Completion.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal((Lots, 0), (run.Line!.Count.Done, run.Line.Count.Held));
        Assert.Equal(2, run.Trace.Read().OfType<FrameSent>().Count(frame => frame.Name == "S2F33" && frame.Stamp.Machine == SmallFab.Saw));
    }
}
