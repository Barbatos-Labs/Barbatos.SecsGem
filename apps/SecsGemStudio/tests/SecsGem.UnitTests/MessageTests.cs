// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Simulation;
using Barbatos.SecsGemStudio.Tests;
using static Barbatos.SecsGemStudio.SecsGem.UnitTests.Floor;

namespace Barbatos.SecsGemStudio.SecsGem.UnitTests;

/// <summary>Messages that somebody writes, and nodes that answer in place of the standard.</summary>
public sealed class MessageTests
{
    private static readonly Field S1F1 = new("template", "s1f1");
    private readonly Floor _floor = new();

    [Fact(Timeout = 15_000)]
    public async Task AMessageIsSentAsItIsWritten()
    {
        var run = await _floor.RunAsync(Connected(
            "s",
            [About("send", "message.send", S1F1), LotStart.Step("body", "data.body"), LotStart.Step("model", "data.item-at", new Field("path", "0")), Log("a")],
            "connect.selected > send.in",
            "send.reply > body.message",
            "body.item > model.item",
            "send.next > a.in",
            "model.value > a.value",
            "a.next > done.in"), TestContext.Current.CancellationToken);

        FloorTraces.Passed(run);
        Assert.Equal(["ETCH-3000"], run.Run.Lines());
    }

    [Fact(Timeout = 15_000)]
    public async Task AMachineSendsToo()
    {
        var run = await _floor.RunAsync(Connected(
            "s",
            [About("send", "message.send", new Field("from", "equipment"), new Field("sml", "S6F11 W <L <U4 1> <U4 555> <L>> .")), About("wait", "host.wait-for-event", new Field("event", 555))],
            "connect.selected > send.in",
            "send.next > wait.in",
            "wait.received > done.in"), TestContext.Current.CancellationToken);

        FloorTraces.Passed(run);
        Assert.Equal(["< S6F11 W", "> S6F12"], run.Run.Messages()[2..]);
    }

    [Fact(Timeout = 15_000)]
    public async Task ANoIsAnAnswerToo()
    {
        var run = await _floor.RunAsync(Connected(
            "s",
            [About("send", "message.send", new Field("sml", "S99F1 W .")), Log("a")],
            "connect.selected > send.in",
            "send.next > a.in",
            "send.reply > a.value",
            "a.next > done.in"), TestContext.Current.CancellationToken);

        FloorTraces.Passed(run);
        Assert.Equal(["S9F3"], run.Run.Lines());
        var frames = run.Run.Trace.Read().OfType<FrameSent>().ToArray();
        Assert.Equal(frames.Single(frame => frame.Name == "S99F1").Sequence, frames.Single(frame => frame.Name == "S9F3").Answers);
    }

    [Fact(Timeout = 15_000)]
    public async Task ANodeAnswersInPlaceOfTheStandard()
    {
        var run = await _floor.RunAsync(Connected(
            "s",
            [
                About("ask", "host.are-you-there"),
                About("on", "message.on", new Field("message", "S1F1")),
                LotStart.Step("answer", "message.reply", new Field("sml", "S1F2 <L <A \"OTHER\"> <A \"9\">> .")),
                LotStart.Step("body", "data.body"),
                LotStart.Step("model", "data.item-at", new Field("path", "0")),
                Log("a"),
            ],
            "connect.selected > ask.in",
            "ask.reply > body.message",
            "body.item > model.item",
            "ask.done > a.in",
            "model.value > a.value",
            "a.next > done.in",
            "on.next > answer.in",
            "on.message > answer.message"), TestContext.Current.CancellationToken);

        FloorTraces.Passed(run);
        Assert.Equal(["OTHER"], run.Run.Lines());
        Assert.Equal(["> S1F1 W", "< S1F2"], run.Run.Messages()[2..]);
    }

    [Fact(Timeout = 15_000)]
    public async Task WhatANodeHasAnsweredTheStandardLeavesAlone()
    {
        var run = await _floor.RunAsync(Connected(
            "s",
            [
                About("send", "host.send-command", new Field("command", "START")),
                About("on", "message.on", new Field("message", "S2F41")),
                LotStart.Step("answer", "message.reply", new Field("sml", "S2F42 <L <B 0x02> <L>> .")),
                About("command", "equipment.on-command", new Field("command", "START")),
                Log("obeyed", "obeyed"),
            ],
            "connect.selected > send.in",
            "send.refused > done.in",
            "command.next > obeyed.in",
            "on.next > answer.in",
            "on.message > answer.message"), TestContext.Current.CancellationToken);

        FloorTraces.Passed(run);
        Assert.Empty(run.Run.Lines());
        Assert.DoesNotContain("command", run.Run.Nodes());
    }

    [Fact(Timeout = 15_000)]
    public async Task AMessageThatTheStandardDoesNotKnowCanBeAnswered()
    {
        var run = await _floor.RunAsync(Connected(
            "s",
            [
                About("send", "message.send", new Field("sml", "S99F1 W <A \"hi\"> .")),
                About("on", "message.on", new Field("message", "S99F1")),
                LotStart.Step("answer", "message.reply", new Field("sml", "S99F2 .")),
                Log("a"),
            ],
            "connect.selected > send.in",
            "send.reply > a.value",
            "send.next > a.in",
            "a.next > done.in",
            "on.next > answer.in",
            "on.message > answer.message"), TestContext.Current.CancellationToken);

        FloorTraces.Passed(run);
        Assert.Equal(["S99F2"], run.Run.Lines());
    }

    [Fact(Timeout = 15_000)]
    public async Task ANodeThatDoesNotAnswerLeavesItToTheStandard()
    {
        // It could have, so the standard waits until it is over.
        var run = await _floor.RunAsync(Connected(
            "s",
            [
                About("ask", "host.are-you-there"),
                About("on", "message.on", new Field("message", "S1F1")),
                LotStart.Step("choose", "flow.branch"),
                LotStart.Step("no", "data.variable", new Field("variable", "no")),
                LotStart.Step("answer", "message.reply", new Field("sml", "S1F0 .")),
            ],
            "connect.selected > ask.in",
            "ask.done > done.in",
            "on.next > choose.in",
            "no.value > choose.condition",
            "choose.true > answer.in",
            "on.message > answer.message") with { Variables = [new("no", false)] }, TestContext.Current.CancellationToken);

        FloorTraces.Passed(run);
        Assert.Equal(["> S1F1 W", "< S1F2"], run.Run.Messages()[2..]);
    }

    [Fact(Timeout = 15_000)]
    public async Task AnAnswerGoesOnce()
    {
        // It only listens and answers later, when the standard has done so.
        var run = await _floor.RunAsync(Connected(
            "s",
            [
                About("ask", "host.are-you-there"),
                About("event", "equipment.trigger-event", new Field("event", 101)),
                About("wait", "host.wait-for-event", new Field("event", 101)),
                LotStart.Step("answer", "message.reply", new Field("sml", "S6F12 <B 0> .")),
            ],
            "connect.selected > event.in",
            "event.next > wait.in",
            "wait.received > answer.in",
            "wait.message > answer.message",
            "answer.next > done.in"), TestContext.Current.CancellationToken);

        Assert.Equal("SGS3012: S6F11 cannot be answered: it is not one that has just arrived.", run.Result.Reason?.ToString());
    }

    [Fact(Timeout = 15_000)]
    public async Task ATriggerThatOnlyHearsComesAfterTheAnswer()
    {
        var run = await _floor.RunAsync(Connected(
            "s",
            [
                About("event", "equipment.trigger-event", new Field("event", 101)),
                About("on", "host.on-event", new Field("event", 101)),
                LotStart.Step("answer", "message.reply", new Field("sml", "S6F12 <B 0> .")),
                LotStart.Step("rest", "flow.delay", new Field("seconds", 1)),
            ],
            "connect.selected > event.in",
            "event.next > rest.in",
            "on.next > answer.in",
            "on.message > answer.message"), TestContext.Current.CancellationToken);

        Assert.Equal("SGS3012: S6F11 cannot be answered: it has been answered already.", run.Result.Reason?.ToString());
    }

    [Fact(Timeout = 15_000)]
    public async Task AMessageIsExpectedWhoeverSendsIt()
    {
        var run = await _floor.RunAsync(LotStart.Draw(
            "s",
            [
                LotStart.Step("start", "flow.start"),
                About("connect", "link.connect"),
                About("hello", "check.expect-message", new Field("from", "equipment"), new Field("message", "S1F13")),
                About("answer", "check.expect-message", new Field("message", "S1F14")),
                LotStart.Step("done", "check.pass"),
            ],
            "start.next > connect.in",
            "connect.selected > hello.in",
            "hello.received > answer.in",
            "answer.received > done.in"), TestContext.Current.CancellationToken);

        FloorTraces.Passed(run);
    }

    [Fact(Timeout = 15_000)]
    public async Task AMessageThatDoesNotComeIsNotWaitedForForEver()
    {
        var run = _floor.Start(Connected(
            "s",
            [About("other", "check.expect-message", new Field("from", "equipment"), new Field("message", "S1F14"), new Field("seconds", 2)), Log("a", "late")],
            "connect.selected > other.in",
            "other.received > done.in",
            "other.timeout > a.in"));

        await run.SeeWaitingAsync("other", TestContext.Current.CancellationToken);
        _floor.Time.Advance(TimeSpan.FromSeconds(2));
        await run.Completion.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["late"], run.Lines());
    }

    [Fact(Timeout = 15_000)]
    public async Task WhatIsNotSmlIsNotSent()
    {
        var run = await _floor.RunAsync(Connected("s", [About("send", "message.send", new Field("sml", "S1F1 W <A"))], "connect.selected > send.in", "send.next > done.in"), TestContext.Current.CancellationToken);

        Assert.Equal(("SGS2014", "send", "sml"), (run.Result.Reason?.Code, run.Result.Reason?.Where.Node?.Value, run.Result.Reason?.Where.Member));
    }
}
