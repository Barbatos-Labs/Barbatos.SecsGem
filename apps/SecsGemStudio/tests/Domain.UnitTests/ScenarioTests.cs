// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Tests;
using static Barbatos.SecsGemStudio.Tests.LotStart;

namespace Barbatos.SecsGemStudio.Domain.UnitTests;

public sealed class ScenarioTests
{
    private static readonly Scenario Sample = LotStart.Project.Scenarios[0];

    [Theory]
    [InlineData("nobody.next", "send.in", "SGS0003")]
    [InlineData("start.next", "nobody.in", "SGS0003")]
    [InlineData("start.next", "start.next", "SGS0008")]
    [InlineData("start.nowhere", "send.in", "SGS0007")]
    [InlineData("send.refused", "late.nowhere", "SGS0007")]
    [InlineData("send.in", "late.in", "SGS0007")]
    [InlineData("send.refused", "late.machine", "SGS0007")]
    [InlineData("send.hcack", "late.in", "SGS0005")]
    [InlineData("start.next", "late.in", "SGS0006")]
    [InlineData("etcher.machine", "send.machine", "SGS0006")]
    [InlineData("send.refused", "late.in", null)]
    public void TwoPortsCanBeJoinedOrThereIsAReason(string from, string to, string? code)
        => Assert.Equal(code, Sample.WhyNotJoin(Join(from, to), StandardNodes.Catalog)?.Code);

    [Fact]
    public void AFlowMayGoBackAndAValueMayNot()
    {
        var scenario = new Scenario
        {
            Id = new("s"),
            Name = "S",
            Nodes =
            [
                Step("send", "host.read-status"),
                Step("one", "data.item-at"),
                Step("two", "data.item-at"),
                Step("wait", "flow.delay"),
            ],
            Edges = [Join("one.found", "two.item"), Join("send.done", "wait.in")],
        };

        Assert.Equal("SGS0009", scenario.WhyNotJoin(Join("two.found", "one.item"), StandardNodes.Catalog)?.Code);
        Assert.Null(scenario.WhyNotJoin(Join("wait.next", "send.in"), StandardNodes.Catalog));
        Assert.Null(scenario.WhyNotJoin(Join("send.values", "one.item"), StandardNodes.Catalog));
    }

    [Fact]
    public void ANodeTakesItsEdgesAndItsPlaceInAGroupWithIt()
    {
        var left = Sample.RemoveNodes(new HashSet<Id<Node>> { new("events") });

        Assert.Null(left.FindNode(new("events")));
        Assert.DoesNotContain(left.Edges, edge => edge.Touches(new("events")));
        Assert.Equal(Sample.Edges.Count - 3, left.Edges.Count);
        Assert.Equal([new("reports"), new("enable")], left.Groups[0].Nodes);
    }

    /// <summary>A group is where its nodes are, so one without any could neither be seen nor thrown away.</summary>
    [Fact]
    public void AGroupGoesWithTheLastOfItsNodes()
    {
        var kept = new NodeGroup { Id = new("empty"), Title = "Not filled yet" };
        var scenario = Sample with { Groups = Sample.Groups.Add(kept) };

        Assert.Equal([kept], scenario.RemoveNodes(Sample.Groups[0].Nodes.ToHashSet()).Groups);
        Assert.Equal(scenario.Groups, scenario.Ungrouped(Sample.Groups[0].Nodes.ToHashSet(), butOf: Sample.Groups[0].Id).Groups);
        Assert.Equal(scenario.Groups, scenario.Ungrouped(new HashSet<Id<Node>> { new("start") }).Groups);
    }

    [Fact]
    public void ANoteStaysWhenTheNodeItIsAboutGoes()
    {
        var scenario = LotStart.WithNotes.Scenarios[0];
        var left = scenario.RemoveNodes(new HashSet<Id<Node>> { new("send") });

        Assert.Equal([scenario.Notes[0] with { Node = null }, scenario.Notes[1]], left.Notes);
        Assert.Equal(scenario.Notes, scenario.RemoveNodes(new HashSet<Id<Node>> { new("events") }).Notes);
    }

    [Fact]
    public void ANoteHoldsWhatCanBeShownAndSaved()
    {
        var note = new Note { Id = new("n"), Text = "a\r\nb\rc\u2028d\te" };

        Assert.Equal("a\nb\nc\nd\te", note.Text);
        Assert.Equal((CanvasColour.Yellow, 220, 120), (note.Colour, note.Width, note.Height));
        Assert.Equal(Note.MostLetters, (note with { Text = new string('x', Note.MostLetters) }).Text.Length);

        Assert.ThrowsAny<ArgumentException>(() => note with { Text = new string('x', Note.MostLetters + 1) });
        Assert.ThrowsAny<ArgumentException>(() => note with { Text = "\u0007" });
        Assert.All([79.9, 2000.1, double.NaN, double.PositiveInfinity, -100], side =>
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => note with { Width = side });
            Assert.Throws<ArgumentOutOfRangeException>(() => note with { Height = side });
        });
    }

    [Fact]
    public void AnEdgeGoesWithThePortItWasAt()
    {
        var scenario = new Scenario
        {
            Id = new("s"),
            Name = "S",
            Nodes = [Step("fork", "flow.fork", new Field("branches", 3)), Step("a", "check.pass"), Step("b", "check.pass")],
            Edges = [Join("fork.branch-1", "a.in"), Join("fork.branch-3", "b.in")],
        };

        var changed = scenario.ReplaceNode(Step("fork", "flow.fork", new Field("branches", 2)), StandardNodes.Catalog);

        Assert.Equal([Join("fork.branch-1", "a.in")], changed.Edges);
    }

    [Fact]
    public void WhatThisStudioDoesNotKnowKeepsItsEdges()
    {
        var scenario = new Scenario
        {
            Id = new("s"),
            Name = "S",
            Nodes = [Step("new", "flow.from-the-future"), Step("a", "check.pass")],
            Edges = [Join("new.sideways", "a.in")],
        };

        Assert.Equal(scenario.Edges, scenario.ReplaceNode(Step("new", "flow.from-the-future", new Field("x", 1)), StandardNodes.Catalog).Edges);
    }

    [Fact]
    public void AMachineTakesItsLinksWithItAndTheNodesStay()
    {
        var left = LotStart.Project.RemoveEndpoint(Etcher);

        Assert.Null(left.FindEndpoint(Etcher));
        Assert.Empty(left.Links);
        Assert.Equal(Sample.Nodes.Count, left.Scenarios[0].Nodes.Count);
        Assert.Null(left.Scenarios[0].FindNode(new("etcher"))!.Endpoint);
    }

    [Fact]
    public void ScenariosAndMessagesAreInTheOrderOfTheirIdentifiers()
    {
        var project = LotStart.Project with
        {
            Scenarios = [new() { Id = new("b"), Name = "B" }, new() { Id = new("a-b"), Name = "AB" }, new() { Id = new("a"), Name = "A" }],
        };

        Assert.Equal(["a", "a-b", "b"], project.Scenarios.Select(scenario => scenario.Id.Value));
    }
}
