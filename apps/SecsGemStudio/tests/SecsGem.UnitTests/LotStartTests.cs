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

/// <summary>The sample from end to end, over the protocol itself.</summary>
public sealed class LotStartTests
{
    private readonly Floor _floor = new();

    [Fact(Timeout = 15_000)]
    public async Task ALotIsStarted()
    {
        var run = _floor.Start(LotStart.Project.Scenarios[0]);

        await run.SeeWaitingAsync("warm-up", TestContext.Current.CancellationToken);
        _floor.Time.Advance(TimeSpan.FromSeconds(1.5));
        FloorTraces.Passed((await run.Completion.WaitAsync(TestContext.Current.CancellationToken), run));

        Assert.Equal(
            [
                "< S1F13 W", "> S1F14", "> S1F13 W", "< S1F14", "> S2F33 W", "< S2F34", "> S2F35 W", "< S2F36", "> S2F37 W", "< S2F38",
                "> S2F41 W", "< S2F42", "< S6F11 W", "> S6F12",
            ],
            run.Messages());

        var report = run.Trace.Read().OfType<FrameSent>().Single(frame => frame.Name == "S6F11");
        Assert.Equal("report", report.Node?.Node.Value);
        Assert.Contains("LOT-001", _floor.Reader.ToSml(report), StringComparison.Ordinal);

        // Whoever takes a message along wants the step for it to be about the same.
        Assert.Equal((ParameterValue)101, _floor.Reader.SubjectOf(report));
        Assert.Equal((ParameterValue)"START", _floor.Reader.SubjectOf(run.Trace.Read().OfType<FrameSent>().Single(frame => frame.Name == "S2F41")));
        Assert.Null(_floor.Reader.SubjectOf(report with { Bytes = report.Bytes[..^4] }));
        Assert.Equal(TimeSpan.FromSeconds(1.5), report.At);
    }

    [Fact(Timeout = 15_000)]
    public async Task TheMachineRefusesTheCommand()
    {
        var run = _floor.Start(Changed("commanded", "hcack", 2));
        var result = await run.Completion.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal((RunOutcome.Failed, "SGS3005", "refused"), (result.Outcome, result.Reason?.Code, result.Reason?.Where.Member));
        Assert.Equal("send", result.Reason?.Where.Node?.Value);
    }

    [Fact(Timeout = 15_000)]
    public async Task TheEventDoesNotCome()
    {
        var run = _floor.Start(Changed("warm-up", "seconds", 31));

        await run.SeeWaitingAsync("warm-up", TestContext.Current.CancellationToken);
        await run.SeeWaitingAsync("started", TestContext.Current.CancellationToken);
        _floor.Time.Advance(TimeSpan.FromSeconds(30));
        var result = await run.Completion.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal("SGS3003: Không có sự kiện trong 30 giây", result.Reason?.ToString());
    }

    [Fact(Timeout = 15_000)]
    public async Task AnAlarmIsSetInstead()
    {
        // The alarm goes off while it warms up, and the host has the lot stopped.
        var scenario = LotStart.Project.Scenarios[0];

        var run = _floor.Start(scenario with
        {
            Nodes =
            [
                .. scenario.Nodes.Select(node => node.Id.Value == "report" ? About("report", "equipment.set-alarm", new Field("alarm", 7)) : node),
                About("alarm", "host.on-alarm", new Field("alarm", 7)),
                LotStart.Step("stopped", "check.fail", new Field("reason", "Báo động")),
            ],
            Edges = [.. scenario.Edges.Where(edge => edge.To.Node.Value != "started"), LotStart.Join("alarm.next", "stopped.in")],
        });

        await run.SeeWaitingAsync("warm-up", TestContext.Current.CancellationToken);
        _floor.Time.Advance(TimeSpan.FromSeconds(1.5));
        var result = await run.Completion.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal("SGS3003: Báo động", result.Reason?.ToString());
        Assert.Contains("< S5F1 W", run.Messages());
        Assert.Equal((ParameterValue)7, _floor.Reader.SubjectOf(run.Trace.Read().OfType<FrameSent>().Single(frame => frame.Name == "S5F1")));
        Assert.Equal((7ul, true), run.Trace.Read().OfType<AlarmChanged>().Select(change => (change.Alarm, change.IsSet)).Single());
    }

    private static Scenario Changed(string node, string field, ParameterValue value)
    {
        var scenario = LotStart.Project.Scenarios[0];

        return scenario with
        {
            Nodes = scenario.Nodes.Map(step => step.Id.Value != node ? step : step with
            {
                Parameters = step.Parameters.Map(parameter => parameter.Name == field ? new Field(field, value) : parameter),
            }),
        };
    }
}
