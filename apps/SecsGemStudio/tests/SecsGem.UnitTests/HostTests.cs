// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Simulation;
using Barbatos.SecsGemStudio.Tests;
using static Barbatos.SecsGemStudio.SecsGem.UnitTests.Floor;

namespace Barbatos.SecsGemStudio.SecsGem.UnitTests;

/// <summary>What a host asks and hears, and what a machine does.</summary>
public sealed class HostTests
{
    private readonly Floor _floor = new();

    [Theory(Timeout = 15_000)]
    [InlineData("host.establish-communications", "> S1F13 W", "< S1F14")]
    [InlineData("host.are-you-there", "> S1F1 W", "< S1F2")]
    [InlineData("host.request-online", "> S1F17 W", "< S1F18")]
    [InlineData("host.request-offline", "> S1F15 W", "< S1F16")]
    [InlineData("host.define-reports", "> S2F33 W", "< S2F34")]
    [InlineData("host.enable-events", "> S2F37 W", "< S2F38")]
    [InlineData("host.enable-alarm", "> S5F3 W", "< S5F4")]
    [InlineData("host.read-status", "> S1F3 W", "< S1F4")]
    [InlineData("host.read-constants", "> S2F13 W", "< S2F14")]
    public async Task AHostAsksAndTheMachineAnswers(string type, string question, string answer)
    {
        var run = await _floor.RunAsync(Connected("s", [About("ask", type)], "connect.selected > ask.in", "ask.done > done.in"), TestContext.Current.CancellationToken);

        FloorTraces.Passed(run);
        Assert.Equal([question, answer], run.Run.Messages()[2..]);
    }

    [Fact(Timeout = 15_000)]
    public async Task WhatAHostReadsIsThere()
    {
        var run = await _floor.RunAsync(Connected(
            "s",
            [
                About("status", "host.read-status", Many("variables", 1002, 1001)),
                LotStart.Step("first", "data.item-at", new Field("path", "0")),
                LotStart.Step("second", "data.item-at", new Field("path", "1")),
                About("constants", "host.read-constants", Many("constants", 3001)),
                LotStart.Step("limit", "data.item-at", new Field("path", "0")),
                Log("a"),
                Log("b"),
                Log("c"),
            ],
            "connect.selected > status.in",
            "status.values > first.item",
            "status.values > second.item",
            "status.done > a.in",
            "first.value > a.value",
            "a.next > b.in",
            "second.value > b.value",
            "b.next > constants.in",
            "constants.values > limit.item",
            "constants.done > c.in",
            "limit.value > c.value",
            "c.next > done.in"), TestContext.Current.CancellationToken);

        FloorTraces.Passed(run);
        Assert.Equal(["5", "12.5", "100"], run.Run.Lines());
    }

    [Fact(Timeout = 15_000)]
    public async Task AnEventBringsTheReportThatTheHostDefined()
    {
        var run = await _floor.RunAsync(Connected(
            "s",
            [
                About("reports", "host.define-reports", Many("reports", Group(new Field("id", 20), Many("variables", 1001, 2001)))),
                About("events", "host.link-events", Many("events", Group(new Field("event", 102), Many("reports", 20)))),
                About("enable", "host.enable-events", Many("events", 102)),
                About("happen", "equipment.trigger-event", new Field("event", 102), Many("values", Group(new Field("name", "ChamberPressure"), new Field("value", 3.25m)), Group(new Field("name", "LotId"), new Field("value", 77)))),
                About("wait", "host.wait-for-event", new Field("event", 102)),
                LotStart.Step("body", "data.body"),
                LotStart.Step("pressure", "data.item-at", new Field("path", "2.0.1.0")),
                LotStart.Step("lot", "data.item-at", new Field("path", "2.0.1.1")),
                Log("a"),
                Log("b"),
            ],
            "connect.selected > reports.in",
            "reports.done > events.in",
            "events.done > enable.in",
            "enable.done > happen.in",
            "happen.next > wait.in",
            "wait.message > body.message",
            "body.item > pressure.item",
            "body.item > lot.item",
            "wait.received > a.in",
            "pressure.value > a.value",
            "a.next > b.in",
            "lot.value > b.value",
            "b.next > done.in"), TestContext.Current.CancellationToken);

        // It came before anybody waited for it, and counts all the same. The number is a text there.
        FloorTraces.Passed(run);
        Assert.Equal(["3.25", "77"], run.Run.Lines());
        Assert.Empty(run.Run.Issues());
    }

    [Fact(Timeout = 15_000)]
    public async Task EachWaitTakesAnEventOfItsOwn()
    {
        var run = _floor.Start(Connected(
            "s",
            [
                About("happen", "equipment.trigger-event", new Field("event", 101)),
                About("first", "host.wait-for-event", new Field("event", 101)),
                About("second", "host.wait-for-event", new Field("event", 101), new Field("seconds", 5)),
                LotStart.Step("late", "check.fail", new Field("reason", "once")),
            ],
            "connect.selected > happen.in",
            "happen.next > first.in",
            "first.received > second.in",
            "second.received > done.in",
            "second.timeout > late.in"));

        await run.SeeWaitingAsync("second", TestContext.Current.CancellationToken);
        _floor.Time.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal("SGS3003: once", (await run.Completion.WaitAsync(TestContext.Current.CancellationToken)).Reason?.ToString());
    }

    [Fact(Timeout = 15_000)]
    public async Task AnEventFromBeforeTheLastThingAskedIsNotTheOneWaitedFor()
    {
        var run = _floor.Start(Connected(
            "s",
            [
                About("happen", "equipment.trigger-event", new Field("event", 101)),
                About("ask", "host.are-you-there"),
                About("wait", "host.wait-for-event", new Field("event", 101), new Field("seconds", 5)),
                Log("late", "late"),
            ],
            "connect.selected > happen.in",
            "happen.next > ask.in",
            "ask.done > wait.in",
            "wait.received > done.in",
            "wait.timeout > late.in"));

        await run.SeeWaitingAsync("wait", TestContext.Current.CancellationToken);
        _floor.Time.Advance(TimeSpan.FromSeconds(5));
        await run.Completion.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["late"], run.Lines());
    }

    [Fact(Timeout = 15_000)]
    public async Task WhoHearsOfAnEventGoesOnWhenItHasBeenAnswered()
    {
        var run = _floor.Start(Connected(
            "s",
            [
                About("happen", "equipment.trigger-event", new Field("event", 101)),
                About("slow", "message.on", new Field("from", "equipment"), new Field("message", "S6F11")),
                LotStart.Step("rest", "flow.delay", new Field("seconds", 5)),
                LotStart.Step("answer", "message.reply", new Field("sml", "S6F12 <B 0> .")),
                About("on", "host.on-event", new Field("event", 101)),
                About("ask", "host.are-you-there"),
            ],
            "connect.selected > happen.in",
            "slow.next > rest.in",
            "rest.next > answer.in",
            "slow.message > answer.message",
            "on.next > ask.in",
            "ask.done > done.in"));

        await run.SeeWaitingAsync("rest", TestContext.Current.CancellationToken);
        await run.SettleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["< S6F11 W"], run.Messages()[2..]);
        _floor.Time.Advance(TimeSpan.FromSeconds(5));

        FloorTraces.Passed((await run.Completion.WaitAsync(TestContext.Current.CancellationToken), run));
        Assert.Equal(["< S6F11 W", "> S6F12", "> S1F1 W", "< S1F2"], run.Messages()[2..]);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(0, "done", "0")]
    [InlineData(4, "done", "4")]
    [InlineData(2, "refused", "2")]
    [InlineData(64, "refused", "64")]
    public async Task ACommandIsAnsweredWithWhatTheNodeSays(int hcack, string port, string seen)
    {
        var run = await _floor.RunAsync(Connected(
            "s",
            [About("send", "host.send-command", new Field("command", "START")), About("on", "equipment.on-command", new Field("command", "START"), new Field("hcack", hcack)), Log("a")],
            "connect.selected > send.in",
            $"send.{port} > a.in",
            "send.hcack > a.value",
            "a.next > done.in"), TestContext.Current.CancellationToken);

        FloorTraces.Passed(run);
        Assert.Equal([seen], run.Run.Lines());
    }

    [Theory(Timeout = 15_000)]
    [InlineData("STOP", "1")] // There is no such command.
    [InlineData("START", "0")] // Nobody listens, and the machine takes it.
    public async Task ACommandThatNoNodeIsAbout(string command, string hcack)
    {
        var run = await _floor.RunAsync(Connected(
            "s",
            [About("send", "host.send-command", new Field("command", command)), Log("a"), Log("b")],
            "connect.selected > send.in",
            "send.refused > a.in",
            "send.done > b.in",
            "send.hcack > a.value",
            "send.hcack > b.value"), TestContext.Current.CancellationToken);

        Assert.Equal([hcack], run.Run.Lines());
    }

    [Fact(Timeout = 15_000)]
    public async Task ACommandCarriesItsParameters()
    {
        _floor.Machine = definition => definition with
        {
            Commands = [new() { Name = "START", Parameters = [new() { Name = "SLOT", Format = ItemFormat.U1 }] }],
        };

        var run = await _floor.RunAsync(Connected(
            "s",
            [
                About("send", "host.send-command", new Field("command", "START"), Many("parameters", Group(new Field("name", "SLOT"), new Field("value", "7")), Group(new Field("name", "FREE"), new Field("value", -1)))),
            ],
            "connect.selected > send.in",
            "send.done > done.in"), TestContext.Current.CancellationToken);

        FloorTraces.Passed(run);
        var sml = _floor.Reader.ToSml(run.Run.Trace.Read().OfType<FrameSent>().Single(frame => frame.Name == "S2F41"));
        Assert.Contains("<U1 [1] 0x07>", sml, StringComparison.Ordinal);
        Assert.Contains("<I4 [1] -1>", sml, StringComparison.Ordinal);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(ItemFormat.Ascii, "7", "7")]
    [InlineData(ItemFormat.U1, "255", "255")]
    [InlineData(ItemFormat.U1, "256", null)]
    [InlineData(ItemFormat.U1, "-1", null)]
    [InlineData(ItemFormat.U1, "1.5", null)]
    [InlineData(ItemFormat.U8, "18446744073709551615", "18446744073709551615")]
    [InlineData(ItemFormat.I8, "-9223372036854775808", "-9223372036854775808")]
    [InlineData(ItemFormat.F4, "12.1", "12.1")]
    [InlineData(ItemFormat.F8, "0.1", "0.1")]
    [InlineData(ItemFormat.Binary, "64", "64")]
    [InlineData(ItemFormat.Boolean, "true", "true")]
    [InlineData(ItemFormat.Boolean, "maybe", null)]
    [InlineData(ItemFormat.U4, "lot", null)]
    public async Task AValueGoesIntoAnItemAndComesBack(ItemFormat format, string text, string? back)
    {
        // A variable of a scenario is often a text whatever it is for, and a number does the same.
        ParameterValue[] values = decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? [text, number] : [text];

        _floor.Machine = definition => definition with { Commands = [new() { Name = "START", Parameters = [new() { Name = "P", Format = format }] }] };

        foreach (var value in values)
        {
            var run = await _floor.RunAsync(
                Connected(
                    "s",
                    [
                        About("send", "host.send-command", new Field("command", "START"), Many("parameters", Group(new Field("name", "P"), new Field("value", value)))),
                        About("sent", "check.expect-message", new Field("message", "S2F41")),
                        LotStart.Step("body", "data.body"),
                        LotStart.Step("parameter", "data.item-at", new Field("path", "1.0.1")),
                        Log("a"),
                    ],
                    "connect.selected > send.in",
                    "send.done > sent.in",
                    "sent.message > body.message",
                    "body.item > parameter.item",
                    "sent.received > a.in",
                    "parameter.value > a.value"),
                TestContext.Current.CancellationToken);

            Assert.Equal(back is null ? "SGS3007" : null, run.Result.Reason?.Code);
            Assert.Equal(back is null ? [] : [back], run.Run.Lines());
        }
    }

    [Fact(Timeout = 15_000)]
    public async Task AValueThatDoesNotFitEndsTheRunWhereItWas()
    {
        _floor.Machine = definition => definition with
        {
            Commands = [new() { Name = "START", Parameters = [new() { Name = "SLOT", Format = ItemFormat.U1 }] }],
        };

        var run = await _floor.RunAsync(Connected(
            "s",
            [About("send", "host.send-command", new Field("command", "START"), Many("parameters", Group(new Field("name", "SLOT"), new Field("value", "300"))))],
            "connect.selected > send.in",
            "send.done > done.in"), TestContext.Current.CancellationToken);

        Assert.Equal(("SGS3007", "send"), (run.Result.Reason?.Code, run.Result.Reason?.Where.Node?.Value));
        Assert.DoesNotContain("> S2F41 W", run.Run.Messages());
    }

    [Fact(Timeout = 15_000)]
    public async Task AMachineThatDoesNotAnswerIsWaitedForAsLongAsT3()
    {
        // It holds the command until the node behind the message has answered, and that one takes its time.
        var run = _floor.Start(Connected(
            "s",
            [
                About("send", "host.send-command", new Field("command", "START")),
                About("on", "message.on", new Field("message", "S2F41")),
                LotStart.Step("sleep", "flow.delay", new Field("seconds", 60)),
                LotStart.Step("answer", "message.reply", new Field("sml", "S2F42 <L <B 0> <L>> .")),
                Log("a"),
            ],
            "connect.selected > send.in",
            "send.timeout > a.in",
            "a.next > done.in",
            "on.next > sleep.in",
            "sleep.next > answer.in",
            "on.message > answer.message"));

        await run.SeeWaitingAsync("sleep", TestContext.Current.CancellationToken);
        await run.SeeWaitingAsync("send", TestContext.Current.CancellationToken);
        _floor.Time.Advance(TimeSpan.FromSeconds(45));

        FloorTraces.Passed((await run.Completion.WaitAsync(TestContext.Current.CancellationToken), run));
        Assert.Contains("> S9F9", run.Messages());
    }

    [Fact(Timeout = 15_000)]
    public async Task AHostHearsOfAlarmsAndOfTraceData()
    {
        var run = _floor.Start(Connected(
            "s",
            [
                About("trace", "host.start-trace", new Field("trace", 5), new Field("seconds", 1), new Field("samples", 2), Many("variables", 1001)),
                About("alarm", "equipment.set-alarm", new Field("alarm", 7)),
                LotStart.Step("rest", "flow.delay", new Field("seconds", 1)),
                About("clear", "equipment.clear-alarm", new Field("alarm", 7)),
                LotStart.Step("rest-again", "flow.delay", new Field("seconds", 1)),
                About("on-alarm", "host.on-alarm"),
                About("on-other", "host.on-alarm", new Field("alarm", 8)),
                About("on-data", "host.on-trace-data", new Field("trace", 5)),
                Log("alarm-heard", "alarm"),
                Log("other-heard", "other"),
                Log("data-heard", "data"),
            ],
            "connect.selected > trace.in",
            "trace.done > alarm.in",
            "alarm.next > rest.in",
            "rest.next > clear.in",
            "clear.next > rest-again.in",
            "on-alarm.next > alarm-heard.in",
            "on-other.next > other-heard.in",
            "on-data.next > data-heard.in"));

        await run.SeeWaitingAsync("rest", TestContext.Current.CancellationToken);
        _floor.Time.Advance(TimeSpan.FromSeconds(1));
        await run.SeeWaitingAsync("rest-again", TestContext.Current.CancellationToken);
        await run.SeeAsync<LogWritten>(line => line.Text == "data", TestContext.Current.CancellationToken);
        _floor.Time.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(RunOutcome.Completed, (await run.Completion.WaitAsync(TestContext.Current.CancellationToken)).Outcome);
        Assert.Equal(["alarm", "alarm", "data"], run.Lines().Order().Take(3));
        Assert.DoesNotContain("other", run.Lines());
        Assert.Equal([true, false], run.Trace.Read().OfType<AlarmChanged>().Select(change => change.IsSet));
    }

    [Fact(Timeout = 15_000)]
    public async Task WhatNobodyIsToldOfIsSaid()
    {
        var run = await _floor.RunAsync(LotStart.Draw(
            "s",
            [
                LotStart.Step("start", "flow.start"),
                About("early", "equipment.trigger-event", new Field("event", 101)),
                About("connect", "link.connect"),
                About("off", "equipment.trigger-event", new Field("event", 102)),
                About("offline", "host.request-offline"),
                About("alone", "equipment.set-alarm", new Field("alarm", 7)),
                LotStart.Step("done", "check.pass"),
            ],
            "start.next > early.in",
            "early.next > connect.in",
            "connect.selected > off.in",
            "off.next > offline.in",
            "offline.done > alone.in",
            "alone.next > done.in"), TestContext.Current.CancellationToken);

        FloorTraces.Passed(run);
        Assert.Equal(
            [
                "SGS3013: The event 101 is not reported to the host: the machine is not communicating.",
                "SGS3013: The event 102 is not reported to the host: the host has turned it off.",
                "SGS3013: The alarm 7 is not reported to the host: the machine is off-line.",
            ],
            run.Run.Issues());
    }

    [Theory(Timeout = 15_000)]
    [InlineData("equipment.trigger-event", "event")]
    [InlineData("equipment.set-alarm", "alarm")]
    public async Task AMachineDoesNotDoWhatItDoesNotHave(string type, string what)
    {
        var run = await _floor.RunAsync(Connected("s", [About("do", type, new Field(what, 999))], "connect.selected > do.in", "do.next > done.in"), TestContext.Current.CancellationToken);

        Assert.Equal($"SGS2001: Máy khắc 01 has no {what} 999.", run.Result.Reason?.ToString());
    }
}
