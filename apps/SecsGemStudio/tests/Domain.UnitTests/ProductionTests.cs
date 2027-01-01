// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Tests;
using static Barbatos.SecsGemStudio.Tests.SmallFab;

namespace Barbatos.SecsGemStudio.Domain.UnitTests;

/// <summary>How lots are numbered, what a scenario can say of them, and who is about whom in a route.</summary>
public sealed class ProductionTests
{
    private static readonly DateTimeOffset Day = new(2027, 3, 9, 7, 5, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("L{date:yyMMdd}-{number:0000}", "L270309-0012")]
    [InlineData("{number}", "12")]
    [InlineData("{product}/{date}/{number:0}", "QFN-48/270309/12")]
    [InlineData("{date:d}-{date:HHmm}-{number:00}", "9-0705-12")]
    [InlineData("{lot.id}-{number:000}", "LOT-7-012")]
    public void ACodeIsMadeFromItsPattern(string pattern, string code)
    {
        Assert.True(CodePattern.IsValid(pattern, hasLot: true));
        Assert.Equal(code, CodePattern.Fill(pattern, 12, Day, new("qfn-48"), "LOT-7"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("LOT")]
    [InlineData("{number:00x}")]
    [InlineData("{number} {date:'a'}")]
    [InlineData("{number} {nobody}")]
    [InlineData("{number} {")]
    [InlineData("{number}\n")]
    [InlineData("{number} {lot.id}")]
    [InlineData("{number}-0123456789-0123456789-0123456789-0123456789-0123456789")]
    public void WhatIsNoPatternIsNotOne(string pattern) => Assert.False(CodePattern.IsValid(pattern));

    [Fact]
    public void ABlankIsFoundWhereverItStands()
    {
        var value = new ListValue([new GroupValue([new("name", "{lot.id} at {machine.name}"), new("value", new VariableValue("step.good"))]), 5, "{not.one} {lot.ID} {}", new VariableValue("lot")]);

        Assert.Equal(["lot.id", "machine.name", "step.good"], Blanks.In(value));
        Assert.Equal("7 at {machine.name}, {not.one}", Blanks.Fill("{lot.id} at {machine.name}, {not.one}", name => name == "lot.id" ? "7" : null));
        Assert.True(Blanks.TryRead("{unit.code}", out var name));
        Assert.Equal("unit.code", name);
        Assert.False(Blanks.TryRead("{unit.code} ", out _));

        Assert.All(Blanks.All, known => Assert.True(Blanks.IsKnown(known) && Blanks.IsMeant(known)));
        Assert.True(Blanks.IsMeant("lot.colour") && !Blanks.IsKnown("lot.colour"));
        Assert.Equal(["step.name", "step.number", "step.recipe", "machine.name", "machine.id"], Blanks.All.Where(known => !Blanks.NeedsLot(known)));
        Assert.Equal(["machine.name", "machine.id"], Blanks.All.Where(known => !Blanks.NeedsStep(known)));
    }

    [Fact]
    public void ARouteSaysWhichMachinesGoThroughAScenario()
    {
        // One inside the other belongs to the machines of the first.
        var project = Project with
        {
            Scenarios = [.. Project.Scenarios, LotStart.Draw("inner", [LotStart.Step("start", "flow.start")]), LotStart.Draw("apart", [LotStart.Step("start", "flow.start")])],
        };
        project = project.ReplaceScenario(project.FindScenario(Inspect)! is var inspect ? inspect with { Nodes = inspect.Nodes.Add(LotStart.Step("run", "flow.scenario", new Field("scenario", "inner"))) } : null!);

        Assert.Equal([Saw, FirstBonder, SecondBonder], project.MachinesOf(Process));
        Assert.Equal([Saw, Tester, FirstBonder, SecondBonder], project.MachinesOf(MakeReady));
        Assert.Equal([Tester], project.MachinesOf(new("inner")));
        Assert.Empty(project.MachinesOf(new("apart")));
        Assert.True(project.IsForLots(new("inner")) && project.IsForLots(Process));
        Assert.False(project.IsForLots(MakeReady) || project.IsForLots(new("apart")));
        Assert.Equal(["inner", "inspect", "make-ready", "process"], project.ScenariosOfLine().Select(scenario => scenario.Id.Value).Order());

        // A scenario leads outside if one of the machines does that go through it.
        var outside = project with { Links = project.Links.Map(link => link.Equipment.Endpoint == SecondBonder ? link with { Transport = new TcpTransport { Address = "10.0.0.7", Port = 5000 } } : link) };
        Assert.Equal([true, true, false, true], new[] { Process, MakeReady, Inspect, (Id<Scenario>?)null }.Select(outside.LeadsOutside));
        Assert.False(project.LeadsOutside(null));
    }

    [Fact]
    public void AMachineThatIsGoneIsInNoRoute()
    {
        var project = Project.RemoveEndpoint(SecondBonder);

        Assert.Equal([FirstBonder], project.FindProduct(Sensor)!.Route[1].Machines);
        Assert.Equal(Project.FindProduct(Driver), project.FindProduct(Driver));
    }
}
