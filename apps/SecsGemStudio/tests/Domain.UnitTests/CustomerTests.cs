// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Globalization;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Tests;
using static Barbatos.SecsGemStudio.Tests.LotStart;

namespace Barbatos.SecsGemStudio.Domain.UnitTests;

/// <summary>One project, and what it is for whom.</summary>
public sealed class CustomerTests
{
    private static readonly NodeCatalog Catalog = StandardNodes.Catalog;
    private static readonly ProjectValidator Validator = new(Catalog, []);

    [Fact]
    public void ACustomerWithNothingOfTheirOwnHasTheProjectOfAll()
    {
        var project = ForTwo.For(new CustomerProfile { Id = new("new"), Name = "New" }, Catalog);

        Assert.Equal(LotStart.Project, project);
        Assert.Same(ForTwo.Scenarios, project.Scenarios);
    }

    [Fact]
    public void ANumberIsAnotherWhereverTheMachineIsMeant()
    {
        var project = ForTwo.For(Borealis, Catalog);
        var machine = project.FindEndpoint(Etcher)!.Definition;

        Assert.Equal(("ETCH-3000B", "1.4.2"), (machine.Model, machine.Revision));
        Assert.Equal([1001, 1002, 7001], machine.Variables.Select(variable => variable.Id));
        Assert.Equal([(30021, "LotStarted"), (102, "LotCompleted")], machine.Events.Select(@event => (@event.Id, @event.Name)));
        Assert.Equal([[7001], [7001, 1001]], machine.Events.Select(@event => @event.Variables.ToArray()));
        Assert.Equal(30021u, Assert.Single(machine.Alarms).SetEvent);
        Assert.Equal("PP-START", Assert.Single(machine.Commands).Name);

        Assert.Equal(new ListValue([new GroupValue([new("id", 10), new("variables", new ListValue([7001, 1001]))])]), Value("reports", "reports"));
        Assert.Equal(new ListValue([new GroupValue([new("event", 30021), new("reports", new ListValue([10]))])]), Value("events", "events"));
        Assert.Equal(new ListValue([30021]), Value("enable", "events"));
        Assert.Equal("PP-START", Value("send", "command"));
        Assert.Equal(30021, Value("started", "event"));
        Assert.Equal(30021, Value("report", "event"));

        // Other fields may have the same text or number in them, and are about something else.
        Assert.Equal(30, Value("started", "seconds"));
        Assert.True(project.Scenarios[0].FindNode(new("warm-up"))!.IsDisabled);
        Assert.Equal(TimeSpan.FromSeconds(120), project.Links[0].Timers.T3);
        Assert.Equal(LotStart.Project.Links[0].Timers with { T3 = TimeSpan.FromSeconds(120) }, project.Links[0].Timers);
        Assert.Empty(project.Customers);
        Assert.Empty(Validator.Validate(project));

        ParameterValue? Value(string node, string field) => project.Scenarios[0].FindNode(new(node))![field];
    }

    [Fact]
    public void EveryKindOfFieldThatNamesSomethingOfAMachineIsKnown()
    {
        var numbers = new Renumbering
        {
            Variables = [new(1, 11)],
            Constants = [new(1, 12)],
            Events = [new(1, 13)],
            Reports = [new(1, 14)],
            Alarms = [new(1, 15)],
            Commands = [new("1", "16")],
        };

        Assert.Equal(13, Of(ParameterKind.Event, 1));
        Assert.Equal(new ListValue([13, 2]), Of(ParameterKind.Events, new ListValue([1, 2])));
        Assert.Equal(15, Of(ParameterKind.Alarm, 1));
        Assert.Equal("16", Of(ParameterKind.Command, "1"));
        Assert.Equal(new ListValue([11]), Of(ParameterKind.Variables, new ListValue([1])));
        Assert.Equal(new ListValue([12]), Of(ParameterKind.Constants, new ListValue([1])));
        Assert.Equal(
            new ListValue([new GroupValue([new("id", 14), new("variables", new ListValue([11, 2]))])]),
            Of(ParameterKind.Reports, new ListValue([new GroupValue([new("id", 1), new("variables", new ListValue([1, 2]))])])));
        Assert.Equal(
            new ListValue([new GroupValue([new("event", 13), new("reports", new ListValue([14]))])]),
            Of(ParameterKind.EventReports, new ListValue([new GroupValue([new("event", 1), new("reports", new ListValue([1]))])])));

        // What does not fit into the field, or comes from a variable, stays as somebody wrote it.
        foreach (var odd in new ParameterValue[] { "1", 1.5m, -1, decimal.MaxValue, new VariableValue("1"), true, new GroupValue([new("id", 1)]) })
        {
            Assert.Equal(odd, Of(ParameterKind.Event, odd));
            Assert.Equal(odd, Of(ParameterKind.Reports, odd));
            Assert.Equal(odd, Of(ParameterKind.Alarm, odd));
        }

        // A kind that is new has to be thought about here.
        ParameterKind[] others =
        [
            ParameterKind.Text, ParameterKind.Value, ParameterKind.Number, ParameterKind.Count, ParameterKind.Flag, ParameterKind.Seconds,
            ParameterKind.Choice, ParameterKind.Texts, ParameterKind.Sml, ParameterKind.StreamFunction, ParameterKind.NamedValues,
            ParameterKind.Scenario, ParameterKind.MessageTemplate, ParameterKind.ScenarioVariable,
        ];
        Assert.All(others, kind => Assert.Equal(1, Of(kind, 1)));
        Assert.Equal(8, Enum.GetValues<ParameterKind>().Except(others).Count());

        ParameterValue Of(ParameterKind kind, ParameterValue value)
            => numbers.Apply(Step("n", "test", new Field("field", value)), new NodeType { Key = "test", Summary = "Test", Parameters = [new("field", kind)] })["field"]!;
    }

    [Fact]
    public void TwoNumbersCanChangePlaces()
    {
        var numbers = new Renumbering { Events = [new(102, 101), new(101, 102)] };
        var ours = LotStart.Project.FindEndpoint(Etcher)!.Definition;

        Assert.Equal([(102, "LotStarted"), (101, "LotCompleted")], numbers.Apply(ours).Events.Select(@event => (@event.Id, @event.Name)));
        Assert.Equal(ours, numbers.Back().Apply(numbers.Apply(ours)));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("1>2 2>1", "1>2 2>1")]
    [InlineData("1>3 2>3 3>2", null)]
    [InlineData("1>2 2>3", "1>2 2>3 3>1")]
    [InlineData("9>1", "9>1")]
    [InlineData("", "")]
    public async Task ANewThingMayHaveTheNumberOfOneThatIsGone(string known, string? learned)
    {
        // What is said about 1 and 2 is about nothing any more, and may even go in a circle. Now a 1 is added.
        var before = new Renumbering { Events = Read(known) };

        var after = await Task.Run(() => before.Learn(new EquipmentDefinition(), new EquipmentDefinition { Events = [new() { Id = 1, Name = "New" }] })).WaitAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(after);

        if (learned is not null)
        {
            Assert.Equal(Read(learned), after.Events);
        }

        static ValueList<Renamed<uint>> Read(string text)
            => [.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(pair => pair.Split('>')).Select(pair => new Renamed<uint>(uint.Parse(pair[0], CultureInfo.InvariantCulture), uint.Parse(pair[1], CultureInfo.InvariantCulture)))];
    }

    [Fact]
    public void ANumberOfOneMachineIsNoNumberOfAnother()
    {
        var second = LotStart.Project.FindEndpoint(Etcher)! with { Id = new("etch-02") };
        var project = LotStart.Project with
        {
            Endpoints = LotStart.Project.Endpoints.Add(second),
            Scenarios = [Draw("two", [Step("one", "host.wait-for-event", new Field("event", 101)) with { Endpoint = Etcher }, Step("other", "host.wait-for-event", new Field("event", 101)) with { Endpoint = second.Id }])],
        };

        Assert.Equal([30021, 101], project.For(Borealis, Catalog).Scenarios[0].Nodes.Select(node => node["event"]));
    }

    [Fact]
    public void WhatIsTheirOwnIsPutOverTheirNumbers()
    {
        var customer = Borealis.With(new NodeOverride { Scenario = LotStart.Scenario, Node = new("started"), Fields = [new("event", 101), new("seconds", null), new("as", "x")] });
        var node = ForTwo.For(customer, Catalog).Scenarios[0].FindNode(new("started"))!;

        // The number stands there as it is theirs, and is not changed a second time.
        Assert.Equal([new("event", 101), new("as", "x")], node.Parameters);
    }

    [Fact]
    public void AnEdgeAtAPortThatACustomerDoesNotHaveIsNotThere()
    {
        var scenario = Draw(
            "ways",
            [Step("start", "flow.start"), Step("fork", "flow.fork", new Field("branches", 3)), Step("one", "check.pass"), Step("three", "check.pass")],
            "start.next > fork.in",
            "fork.branch-1 > one.in",
            "fork.branch-3 > three.in");
        var project = LotStart.Project with { Scenarios = [scenario] };
        Assert.Empty(Validator.Validate(project));

        var seen = project.For(new CustomerProfile { Id = new("c"), Name = "C", Nodes = [new() { Scenario = scenario.Id, Node = new("fork"), Fields = [new("branches", 2)] }] }, Catalog);

        Assert.Equal([Join("start.next", "fork.in"), Join("fork.branch-1", "one.in")], seen.Scenarios[0].Edges);
    }

    [Fact]
    public void AFieldIsDifferentOnce()
        => Assert.Throws<ArgumentException>(() => new NodeOverride { Scenario = LotStart.Scenario, Node = new("send"), Fields = [new("a", 1), new("a", 2)] });

    [Fact]
    public void WhatIsDifferentAboutNothingIsSaid()
    {
        var customer = new CustomerProfile
        {
            Id = new("c"),
            Name = "C",
            Endpoints =
            [
                new() { Endpoint = new("gone"), Model = "X" },
                new()
                {
                    Endpoint = Etcher,
                    Numbers = new()
                    {
                        Variables = [new(1001, 1), new(9, 1)],
                        Constants = [new(3001, 1), new(9, 1)],
                        Events = [new(101, 1), new(9, 2)],
                        Reports = [new(1, 2), new(9, 1)],
                        Alarms = [new(7, 1), new(9, 1)],
                        Commands = [new("START", "GO"), new("STOP", "HALT")],
                    },
                },
            ],
            Links = [new() { Link = Cable, T3 = TimeSpan.FromSeconds(9) }, new() { Link = new("gone"), T3 = TimeSpan.FromSeconds(9) }],
            Nodes =
            [
                new() { Scenario = LotStart.Scenario, Node = new("send"), Fields = [new("command", "GO"), new("colour", "red")] },
                new() { Scenario = LotStart.Scenario, Node = new("gone"), IsDisabled = true },
                new() { Scenario = new("gone"), Node = new("send"), IsDisabled = true },
            ],
        };
        var found = Validator.Validate(LotStart.Project with { Customers = [customer] });

        Assert.All(found, issue => Assert.Equal((IssueKinds.LostOverride, customer.Id), (issue.Kind, issue.Where.Customer)));
        Assert.Equal(
            [
                "variable 9", "constant 9", "event 9", "report 9", "alarm 9", "command STOP", "endpoint gone", "link gone",
                "node gone/send", "node lot-start/gone", "field lot-start/send: colour",
            ],
            found.Select(issue => string.Join(' ', issue.Arguments.Where(argument => argument.Name != "customer").Select(argument => argument.Value))));
    }

    [Fact]
    public void AMachineThatIsTakenOutTakesWhatIsDifferentAboutItAlong()
    {
        var project = ForTwo.RemoveEndpoint(Etcher);

        Assert.Equal([Acme, Borealis with { Endpoints = [], Links = [] }], project.Customers);
    }
}
