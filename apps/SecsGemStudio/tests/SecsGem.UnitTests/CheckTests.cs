// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Serialization.Json;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Simulation;
using Barbatos.SecsGemStudio.Tests;
using Microsoft.Extensions.DependencyInjection;
using static Barbatos.SecsGemStudio.SecsGem.UnitTests.Floor;

namespace Barbatos.SecsGemStudio.SecsGem.UnitTests;

/// <summary>What can be said of a message without sending it, and what is shown of one that was.</summary>
public sealed class CheckTests
{
    private readonly Floor _floor = new();

    [Theory]
    [InlineData("S1F1 W .", null)]
    [InlineData("S1F1 W <A 'x'> .", "SGS2002")]
    [InlineData("S1F1 W <A 'x", "SGS2014")]
    [InlineData("", "SGS2014")]
    [InlineData("S99F1 W <A 'nobody knows it'> .", null)]
    public void ATemplateIsRead(string sml, string? code)
    {
        var project = LotStart.Project with { Messages = [new MessageTemplate { Id = LotStart.Message, Sml = sml }] };

        var found = Check(project).SingleOrDefault();

        Assert.Equal((code, code is null ? null : "messages/s1f1"), (found?.Code, found?.Where.Member));
    }

    [Theory]
    [InlineData("message.send", 1)]
    [InlineData("message.reply", 1)]
    [InlineData("check.log", 0)]
    public void AMessageInANodeIsRead(string type, int count)
    {
        var project = _floor.Project(LotStart.Draw("s", [LotStart.Step("a", type, new Field("sml", "S1F1 W <"))]));

        var found = Check(project).ToArray();

        Assert.Equal(count, found.Length);
        Assert.All(found, issue => Assert.Equal(("s", "a", "sml"), (issue.Where.Scenario?.Value, issue.Where.Node?.Value, issue.Where.Member)));
    }

    [Fact]
    public void WhatItFindsIsAmongWhatIsWrongWithAProject()
    {
        using var services = new ServiceCollection().AddSimulation().AddStudioSecsGem().AddSingleton<ProjectValidator>().BuildServiceProvider();
        var project = LotStart.Project with { Messages = [new MessageTemplate { Id = LotStart.Message, Sml = "?" }] };

        Assert.Equal([IssueKinds.BadSml], services.GetRequiredService<ProjectValidator>().Validate(project).Select(issue => issue.Kind));
    }

    [Fact(Timeout = 15_000)]
    public async Task AFrameIsShownAsSmlAndByItsName()
    {
        var run = await _floor.RunAsync(Connected("s", [About("ask", "host.are-you-there")], "connect.selected > ask.in", "ask.done > done.in"), TestContext.Current.CancellationToken);
        var frames = run.Run.Trace.Read().OfType<FrameSent>().ToArray();

        var answer = frames.Single(frame => frame.Name == "S1F2");
        Assert.Equal("On Line Data", _floor.Reader.NameOf(answer));
        Assert.Contains("'ETCH-3000'", _floor.Reader.ToSml(answer), StringComparison.Ordinal);

        Assert.Null(_floor.Reader.NameOf(frames[0]));
        Assert.Null(_floor.Reader.SubjectOf(frames[0]));
        Assert.Null(_floor.Reader.SubjectOf(answer));
        Assert.Empty(_floor.Reader.ToSml(frames[0]));

        // Cut in the middle of a text: it says so, and shows the bytes.
        var broken = _floor.Reader.ToSml(answer with { Bytes = answer.Bytes[..^4] });
        Assert.Contains(Convert.ToHexString(answer.Bytes.Span[..16]), broken, StringComparison.Ordinal);

        // JSON is as the library writes it, so it reads it too. It has no way to say what cannot be read.
        using var again = JsonFormatReader.Parse(_floor.Reader.ToJson(answer)).Single();
        Assert.Equal((1, 2, false, "ETCH-3000"), (again.S, again.F, again.ReplyExpected, again.Item![0].GetString()));
        Assert.Empty(_floor.Reader.ToJson(frames[0]));
        Assert.Empty(_floor.Reader.ToJson(answer with { Bytes = answer.Bytes[..^4] }));
    }

    private static IEnumerable<Issue> Check(SimulationProject project)
    {
        using var services = new ServiceCollection().AddStudioSecsGem().BuildServiceProvider();
        return services.GetRequiredService<IProjectCheck>().Check(project).ToArray();
    }
}
