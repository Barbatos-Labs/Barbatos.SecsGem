// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Tests;

namespace Barbatos.SecsGemStudio.Simulation.UnitTests;

/// <summary>A run that goes on for days, and a memory that does not.</summary>
public sealed class TraceTests
{
    [Fact(Timeout = 60_000)]
    public async Task ALongRunForgetsWhatWasFirst()
    {
        const int Rounds = 45_000;
        var bench = new Bench(isOnRealTime: true);

        // It waits now and then: a way that never does would be stopped for it.
        var scene = Bench.Scene(
            "long",
            [LotStart.Step("start", "flow.start"), LotStart.Step("loop", "flow.loop", new Field("count", Rounds / 100)), LotStart.Step("rest", "flow.delay", new Field("seconds", 1)), LotStart.Step("inner", "flow.loop", new Field("count", 100)), Bench.Log("say")],
            "start.next > loop.in",
            "loop.body > rest.in",
            "rest.next > inner.in",
            "inner.body > say.in");

        var run = bench.Start(scene, request => request with { Speed = RunRequest.FastestSpeed });
        await run.Completion.WaitAsync(TestContext.Current.CancellationToken);

        // Three for each round: it began, it said something, and it was done.
        var trace = run.Trace;
        Assert.True(trace.Count > Rounds * 3, $"{trace.Count}");
        Assert.InRange(trace.Count - trace.First + 1, ITraceLog.MostKept, ITraceLog.MostKept * 9 / 8);

        var kept = trace.Read();
        Assert.Equal((trace.First, trace.Count), (kept[0].Sequence, kept[^1].Sequence));
        Assert.Equal(trace.Count - trace.First + 1, kept.Count);
        Assert.IsType<RunEnded>(kept[^1]);

        // Whoever asks for what is gone gets what comes first now, and whoever was there a moment ago misses nothing.
        Assert.Equal(trace.First, trace.Read(after: 5, most: 1).Single().Sequence);
        Assert.Equal([trace.Count - 1, trace.Count], trace.Read(after: trace.Count - 2).Select(happened => happened.Sequence));
        Assert.Empty(trace.Read(after: trace.Count));
    }
}
