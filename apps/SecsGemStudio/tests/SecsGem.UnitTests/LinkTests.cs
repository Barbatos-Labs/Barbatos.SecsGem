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

/// <summary>The cable, and the nodes that are about it.</summary>
public sealed class LinkTests
{
    private readonly Floor _floor = new();

    [Theory(Timeout = 15_000)]
    [InlineData(ConnectionMode.Active, ConnectionMode.Passive)]
    [InlineData(ConnectionMode.Passive, ConnectionMode.Active)]
    public async Task EitherEndCanBeTheOneThatConnects(ConnectionMode host, ConnectionMode equipment)
    {
        _floor.Link = link => link with { Host = link.Host with { Mode = host }, Equipment = link.Equipment with { Mode = equipment } };

        var run = await _floor.RunAsync(Connected("s", [], "connect.selected > done.in"), TestContext.Current.CancellationToken);

        FloorTraces.Passed(run);
        var select = run.Run.Trace.Read().OfType<FrameSent>().First();
        Assert.Equal((FrameKind.SelectRequest, host == ConnectionMode.Active ? EndpointRole.Host : EndpointRole.Equipment), (select.Kind, select.From));
        Assert.Equal(
            [LinkState.Connected, LinkState.Selected],
            run.Run.Trace.Read().OfType<LinkChanged>().Where(change => change.End == EndpointRole.Equipment).Select(change => change.State).Take(2));
        Assert.Contains(run.Run.Trace.Read().OfType<MachineChanged>(), change => change.State == MachineState.OnlineRemote);
    }

    [Fact(Timeout = 15_000)]
    public async Task NothingGoesOverALinkThatNobodyHasPluggedIn()
    {
        var run = _floor.Start(LotStart.Draw(
            "s",
            [LotStart.Step("start", "flow.start"), LotStart.Step("rest", "flow.delay", new Field("seconds", 60)), About("connect", "link.connect"), LotStart.Step("done", "check.pass")],
            "start.next > rest.in",
            "rest.next > connect.in",
            "connect.selected > done.in"));

        await run.SeeWaitingAsync("rest", TestContext.Current.CancellationToken);
        await run.SettleAsync(TestContext.Current.CancellationToken);
        Assert.Empty(run.Trace.Read().OfType<FrameSent>());
        _floor.Time.Advance(TimeSpan.FromSeconds(60));

        FloorTraces.Passed((await run.Completion.WaitAsync(TestContext.Current.CancellationToken), run));
    }

    /// <summary>An answer that is on its way is no answer yet. A fast clock that took it for one went past T6, and all links of a line were gone.</summary>
    [Fact(Timeout = 15_000)]
    public async Task AFastClockIsCarefulUntilWhoeverAskedHasTheAnswer()
    {
        var pace = new Pace();
        var floor = new Floor(pace: pace) { Link = link => link with { Delay = TimeSpan.FromSeconds(1), Timers = link.Timers with { LinkTest = TimeSpan.Zero } } };
        var run = floor.Start(Connected("s", [About("ask", "host.are-you-there")], "connect.selected > ask.in", "ask.done > done.in"));
        await SeeAsync("S1F1");
        Assert.NotEqual(0, pace.Open);

        // It is sent now, and a second later it is there.
        await SeeAsync("S1F2");
        Assert.NotEqual(0, pace.Open);
        floor.Time.Advance(TimeSpan.FromSeconds(1));

        FloorTraces.Passed((await run.Completion.WaitAsync(TestContext.Current.CancellationToken), run));
        Assert.Equal(0, pace.Open);

        async Task SeeAsync(string name)
        {
            while (!run.Trace.Read().OfType<FrameSent>().Any(frame => frame.Name == name))
            {
                await run.SettleAsync(TestContext.Current.CancellationToken);

                if (!run.Trace.Read().OfType<FrameSent>().Any(frame => frame.Name == name))
                {
                    floor.Time.Advance(TimeSpan.FromSeconds(1));
                }
            }
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task TwoPassiveEndsNeverMeet()
    {
        _floor.Link = link => link with { Host = link.Host with { Mode = ConnectionMode.Passive } };
        var run = _floor.Start(Connected("s", [Log("no")], "connect.selected > done.in", "connect.failed > no.in"));

        var waiting = await run.SeeWaitingAsync("connect", TestContext.Current.CancellationToken);
        Assert.Equal(TimeSpan.FromSeconds(25), waiting.Until);
        _floor.Time.Advance(TimeSpan.FromSeconds(25));

        Assert.Equal(RunOutcome.Completed, (await run.Completion.WaitAsync(TestContext.Current.CancellationToken)).Outcome);
        Assert.Equal("no", Assert.Single(run.Nodes().Skip(2)));
    }

    [Fact(Timeout = 15_000)]
    public async Task AFrameTakesAsLongAsTheLinkSays()
    {
        _floor.Link = link => Floor.Patient(link) with { Delay = TimeSpan.FromSeconds(1) };
        var run = _floor.Start(Connected("s", [About("ask", "host.are-you-there")], "connect.selected > ask.in", "ask.done > done.in"));

        await PassAsync(run, TimeSpan.FromSeconds(1));

        FloorTraces.Passed((await run.Completion.WaitAsync(TestContext.Current.CancellationToken), run));

        // Select, S1F13 and S1F1, and the answer to each. It is sent when the question has arrived, at the
        // earliest.
        var frames = run.Trace.Read().OfType<FrameSent>().ToDictionary(frame => frame.Sequence);
        var answers = frames.Values.Where(frame => frame.Answers is not null).ToArray();
        Assert.Equal((6, 3), (frames.Count, answers.Length));
        Assert.All(answers, answer => Assert.True(answer.At - frames[answer.Answers!.Value].At >= TimeSpan.FromSeconds(1), answer.ToString()));
    }

    [Fact(Timeout = 15_000)]
    public async Task ALinkIsAskedWhetherItIsThere()
    {
        var run = await _floor.RunAsync(Connected(
            "s",
            [About("host", "link.linktest"), About("machine", "link.linktest", new Field("from", "equipment"))],
            "connect.selected > host.in",
            "host.answered > machine.in",
            "machine.answered > done.in"), TestContext.Current.CancellationToken);

        FloorTraces.Passed(run);
        Assert.Equal(
            [(FrameKind.LinktestRequest, EndpointRole.Host), (FrameKind.LinktestResponse, EndpointRole.Equipment), (FrameKind.LinktestRequest, EndpointRole.Equipment), (FrameKind.LinktestResponse, EndpointRole.Host)],
            run.Run.Trace.Read().OfType<FrameSent>().Where(frame => frame.Kind is FrameKind.LinktestRequest or FrameKind.LinktestResponse).Select(frame => (frame.Kind, frame.From)));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("host", true)]
    [InlineData("equipment", true)]
    [InlineData("host", false)]
    public async Task ALinkIsEndedAndComesBack(string from, bool separate)
    {
        _floor.Link = Floor.Patient;
        var run = _floor.Start(Connected(
            "s",
            [
                About("off", "link.disconnect", new Field("from", from), new Field("separate", separate)),
                About("again", "link.connect"),
                About("ask", "host.are-you-there"),
            ],
            "connect.selected > off.in",
            "off.next > again.in",
            "again.selected > ask.in",
            "ask.done > done.in"));

        await run.SeeWaitingAsync("again", TestContext.Current.CancellationToken);
        await run.SeeAsync<LinkChanged>(change => change is { State: LinkState.NotConnected, End: EndpointRole.Host }, TestContext.Current.CancellationToken);
        await run.SeeAsync<LinkChanged>(change => change is { State: LinkState.NotConnected, End: EndpointRole.Equipment }, TestContext.Current.CancellationToken);

        // T5, for both of them. The one that listens waits as long as the other.
        await PassAsync(run, TimeSpan.FromSeconds(5));
        FloorTraces.Passed((await run.Completion.WaitAsync(TestContext.Current.CancellationToken), run));

        var frames = run.Trace.Read().OfType<FrameSent>().ToArray();
        Assert.Equal(separate ? 1 : 0, frames.Count(frame => frame.Kind == FrameKind.Separate));
        Assert.All(frames.Where(frame => frame.Kind == FrameKind.Separate), frame => Assert.Equal(from == "host" ? EndpointRole.Host : EndpointRole.Equipment, frame.From));
        Assert.Equal([1, 2], frames.Select(frame => frame.Connection).Distinct());
    }

    [Fact(Timeout = 15_000)]
    public async Task ALinkThatWasTakenOutStaysOut()
    {
        var run = _floor.Start(Connected(
            "s",
            [About("off", "link.disconnect"), LotStart.Step("rest", "flow.delay", new Field("seconds", 60))],
            "connect.selected > off.in",
            "off.next > rest.in",
            "rest.next > done.in"));

        await run.SeeWaitingAsync("rest", TestContext.Current.CancellationToken);

        // T5 is ten seconds, and both ends try again after it.
        await PassAsync(run, TimeSpan.FromSeconds(10));

        FloorTraces.Passed((await run.Completion.WaitAsync(TestContext.Current.CancellationToken), run));
        Assert.Equal([1], run.Trace.Read().OfType<FrameSent>().Select(frame => frame.Connection).Distinct());
    }

    [Fact(Timeout = 15_000)]
    public async Task ASessionIsEndedAndTheConnectionStays()
    {
        var run = await _floor.RunAsync(Connected(
            "s",
            [About("off", "link.deselect"), About("ask", "host.are-you-there")],
            "connect.selected > off.in",
            "off.next > ask.in",
            "ask.done > done.in"), TestContext.Current.CancellationToken);

        Assert.Equal(("SGS3008", "ask"), (run.Result.Reason?.Code, run.Result.Reason?.Where.Node?.Value));
        Assert.Equal(LinkState.Connected, run.Run.Trace.Read().OfType<LinkChanged>().Last(change => change.End == EndpointRole.Host).State);
    }

    [Fact(Timeout = 15_000)]
    public async Task NothingIsSentBeforeALinkIsUp()
    {
        var run = await _floor.RunAsync(LotStart.Draw("s", [LotStart.Step("start", "flow.start"), About("ask", "host.are-you-there")], "start.next > ask.in"), TestContext.Current.CancellationToken);

        Assert.Equal("SGS3008: The link to Máy khắc 01 is not up: it has not been connected, or no longer is.", run.Result.Reason?.ToString());
    }

    [Fact(Timeout = 15_000)]
    public async Task AnAnswerNamesWhatItAnswersAndAFrameTheNodeThatSentIt()
    {
        var run = await _floor.RunAsync(Connected("s", [About("ask", "host.are-you-there")], "connect.selected > ask.in", "ask.done > done.in"), TestContext.Current.CancellationToken);

        var frames = run.Run.Trace.Read().OfType<FrameSent>().ToArray();
        var question = frames.Single(frame => frame.Name == "S1F1");
        var answer = frames.Single(frame => frame.Name == "S1F2");
        Assert.Equal((question.Sequence, "ask"), (answer.Answers, question.Node?.Node.Value));

        // Neither the select nor the machine's own S1F13 is a node's doing, though one of them led to both.
        Assert.All(frames.Where(frame => frame != question), frame => Assert.Null(frame.Node));
        Assert.Equal(frames[0].Sequence, frames[1].Answers);
    }

    [Fact(Timeout = 15_000)]
    public async Task ARunThatIsStoppedLeavesNothingBehind()
    {
        var run = _floor.Start(Connected("s", [About("wait", "host.wait-for-event", new Field("event", 101))], "connect.selected > wait.in", "wait.received > done.in"));
        await run.SeeWaitingAsync("wait", TestContext.Current.CancellationToken);

        run.Stop();
        Assert.Equal(RunOutcome.Stopped, (await run.Completion.WaitAsync(TestContext.Current.CancellationToken)).Outcome);
        var count = run.Trace.Count;

        _floor.Time.Advance(TimeSpan.FromMinutes(5));
        await run.DisposeAsync();
        Assert.Equal(count, run.Trace.Count);
    }

    /// <summary>Lets time pass bit by bit until the run is over, for what begins while it passes.</summary>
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

    /// <summary>Counts what a fast clock has to wait for.</summary>
    private sealed class Pace : IRunPace
    {
        private int _open;

        public int Open => Volatile.Read(ref _open);

        public IDisposable Careful(TimeSpan atMost)
        {
            Interlocked.Increment(ref _open);
            return new Care(this);
        }

        private sealed class Care(Pace pace) : IDisposable
        {
            private int _isOver;

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _isOver, 1) == 0)
                {
                    Interlocked.Decrement(ref pace._open);
                }
            }
        }
    }
}
