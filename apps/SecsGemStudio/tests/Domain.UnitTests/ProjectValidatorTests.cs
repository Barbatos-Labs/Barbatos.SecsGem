// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Tests;
using static Barbatos.SecsGemStudio.Tests.LotStart;

namespace Barbatos.SecsGemStudio.Domain.UnitTests;

public sealed class ProjectValidatorTests
{
    private static readonly ProjectValidator Validator = new(StandardNodes.Catalog);

    /// <summary>What is done to a project that has nothing wrong, and all that is found then.</summary>
    private static readonly (string Name, SimulationProject Project, string[] Codes)[] Cases =
    [
        ("a machine with two links", LotStart.Project with { Links = LotStart.Project.Links.Add(LotStart.Project.Links[0] with { Id = new("second") }) }, ["SGS1001"]),
        ("two device ids", With((Link link) => link with { Host = link.Host with { DeviceId = 2 } }), ["SGS1002"]),
        ("both connect", With((Link link) => link with { Equipment = link.Equipment with { Mode = ConnectionMode.Active } }), ["SGS1003"]),
        ("a link to nobody", With((Link link) => link with { Host = link.Host with { Endpoint = new("gone") } }), ["SGS1004"]),
        ("the machine at both ends", With((Link link) => link with { Host = link.Host with { Endpoint = Etcher } }), ["SGS1004"]),
        ("T3 of nothing", WithTimers(timers => timers with { T3 = TimeSpan.Zero }), ["SGS1005", "SGS1005", "SGS1005"]),
        ("T5 of nothing", WithTimers(timers => timers with { T5 = TimeSpan.Zero }), ["SGS1005"]),
        ("T6 as long as T3", WithTimers(timers => timers with { T6 = timers.T3 }), ["SGS1005"]),
        ("T7 below nothing", WithTimers(timers => timers with { T7 = TimeSpan.FromSeconds(-1) }), ["SGS1005"]),
        ("T8 as long as T3", WithTimers(timers => timers with { T8 = timers.T3 }), ["SGS1005"]),
        ("a Linktest as often as T6", WithTimers(timers => timers with { LinkTest = timers.T6 }), ["SGS1005"]),
        ("no Linktest", WithTimers(timers => timers with { LinkTest = TimeSpan.Zero }), []),
        ("an address with a name", With((Link link) => link with { Delay = default, Transport = new TcpTransport { Address = "tool", Port = 5000 } }), ["SGS1006"]),
        ("a port of nothing", With((Link link) => link with { Delay = default, Transport = new TcpTransport { Address = "::1", Port = 0 } }), ["SGS1006"]),
        ("a good address", With((Link link) => link with { Delay = default, Transport = new TcpTransport { Address = "10.0.0.7", Port = 5000 } }), []),
        ("a real machine on a cable in memory", WithDrive(Etcher), ["SGS1007", "SGS2015", "SGS2015"]),
        ("two real systems", WithDrive(Etcher, Mes), ["SGS1008"]),
        ("a device id with sixteen bits", With((Link link) => link with { Host = link.Host with { DeviceId = 0x8000 }, Equipment = link.Equipment with { DeviceId = 0x8000 } }), ["SGS1009"]),
        ("a delay below nothing", With((Link link) => link with { Delay = TimeSpan.FromSeconds(-1) }), ["SGS1010"]),
        ("a slow network", With((Link link) => link with { Transport = new TcpTransport { Address = "10.0.0.7", Port = 5000 } }), ["SGS1010"]),

        ("an event the machine does not have", Set("started", "event", 999), ["SGS2001"]),
        ("an event to enable that it does not have", Set("enable", "events", new ListValue([101, 999])), ["SGS2001"]),
        ("an event to link that it does not have", Set("events", "events", new ListValue([new GroupValue([new("event", 999), new("reports", new ListValue([10]))])])), ["SGS2001"]),
        ("a variable in a report that it does not have", Set("reports", "reports", new ListValue([new GroupValue([new("id", 10), new("variables", new ListValue([999]))])])), ["SGS2001"]),
        ("a command it does not have", Set("commanded", "command", "STOP"), ["SGS2001"]),
        ("a status variable it does not have", Add("host.read-status", new Field("variables", new ListValue([999]))), ["SGS2001"]),
        ("a constant it does not have", Add("host.read-constants", new Field("constants", new ListValue([999]))), ["SGS2001"]),
        ("an alarm it does not have", Add("equipment.set-alarm", new Field("alarm", 999)), ["SGS2001"]),
        ("a wait with no way out", With((Scenario scenario) => scenario with { Edges = scenario.Edges.RemoveAll(edge => edge == Join("started.timeout", "late.in")), Nodes = scenario.Nodes.RemoveAll(node => node.Id == new Id<Node>("late")) }), ["SGS2003"]),
        ("a question whose answer may not come", Add("host.start-trace", new("trace", 1), new("seconds", 1), new("samples", 5), new("variables", new ListValue([1001]))), []),
        ("a type from the future", With((Scenario scenario) => scenario with { Nodes = scenario.Nodes.Add(Step("new", "flow.from-the-future")) }), ["SGS2004"]),
        ("a version from the future", With((Scenario scenario) => scenario with { Nodes = scenario.Nodes.Map(node => node.Type == "check.pass" ? node with { TypeVersion = 2 } : node) }), ["SGS2004"]),
        ("no machine", With((Scenario scenario) => scenario with { Edges = scenario.Edges.RemoveAll(edge => edge == Join("etcher.machine", "send.machine")) }), ["SGS2005"]),
        ("a host where a machine should be", With((Scenario scenario) => scenario with { Edges = scenario.Edges.RemoveAll(edge => edge == Join("etcher.machine", "send.machine")), Nodes = scenario.Nodes.Map(node => node.Id == new Id<Node>("send") ? node with { Endpoint = Mes } : node) }), ["SGS2005"]),
        ("a machine on the node itself", With((Scenario scenario) => scenario with { Edges = scenario.Edges.RemoveAll(edge => edge == Join("etcher.machine", "send.machine")), Nodes = scenario.Nodes.Map(node => node.Id == new Id<Node>("send") ? node with { Endpoint = Etcher } : node) }), []),
        ("a field that is empty", With((Scenario scenario) => scenario with { Nodes = scenario.Nodes.Map(node => node.Id == new Id<Node>("warm-up") ? node with { Parameters = [] } : node) }), ["SGS2006"]),
        ("a message with nothing in it", Add("message.send"), ["SGS2006"]),
        ("a time of nothing", Set("warm-up", "seconds", 0), ["SGS2007"]),
        ("a text for a number", Set("started", "event", "LotStarted"), ["SGS2007"]),
        ("a code of two bytes", Set("commanded", "hcack", 256), ["SGS2007"]),
        ("a field nobody knows", Set("send", "colour", "red"), ["SGS2007"]),
        ("a way to a port that is not there", With((Scenario scenario) => scenario with { Edges = scenario.Edges.Add(Join("send.refused", "late.out")) }), ["SGS2008"]),
        ("two ways out of one port", With((Scenario scenario) => scenario with { Edges = scenario.Edges.Add(Join("start.next", "late.in")) }), ["SGS2008", "SGS2008"]),
        ("one edge twice", With((Scenario scenario) => scenario with { Edges = scenario.Edges.Add(Join("start.next", "connect.in")) }), ["SGS2008", "SGS2008"]),
        ("a step nothing leads to", With((Scenario scenario) => scenario with { Nodes = scenario.Nodes.Add(Step("alone", "check.pass")) }), ["SGS2009"]),
        ("the same, switched off", With((Scenario scenario) => scenario with { Nodes = scenario.Nodes.Add(Step("alone", "check.pass") with { IsDisabled = true }) }), []),
        ("a scenario that runs itself", Add("flow.scenario", new Field("scenario", "lot-start")), ["SGS2010"]),
        ("a value nobody keeps", With((Scenario scenario) => scenario with { Variables = [] }), ["SGS2011", "SGS2011"]),
        ("a condition of nothing", Add("flow.branch"), ["SGS2012"]),
        ("a scenario that is not there", Add("flow.scenario", new Field("scenario", "gone")), ["SGS2013"]),
        ("a template that is not there", Add("message.send", new Field("template", "gone")), ["SGS2013"]),
        ("a template that is there", Add("message.send", new Field("template", "s1f1")), []),
        ("an alarm of a real machine", With((Link link) => link with { Delay = default, Transport = new TcpTransport { Address = "10.0.0.7", Port = 5000 } }) with { Endpoints = WithDrive(Etcher).Endpoints }, ["SGS2015", "SGS2015"]),

        ("a variable twice", With((EquipmentDefinition machine) => machine with { Variables = machine.Variables.Add(machine.Variables[0]) }), ["SGS4001"]),
        ("a command twice", With((EquipmentDefinition machine) => machine with { Commands = machine.Commands.Add(machine.Commands[0]) }), ["SGS4001"]),
        ("an event with a variable it does not have", With((EquipmentDefinition machine) => machine with { Events = machine.Events.Map(@event => @event with { Variables = @event.Variables.Add(9) }) }), ["SGS4002", "SGS4002"]),
        ("an alarm with an event it does not have", With((EquipmentDefinition machine) => machine with { Alarms = machine.Alarms.Map(alarm => alarm with { ClearEvent = 9 }) }), ["SGS4002"]),
        ("a value of another format", With((EquipmentDefinition machine) => machine with { Variables = machine.Variables.Map(variable => variable.Id == 1002 ? variable with { Value = 256 } : variable) }), ["SGS4003"]),
        ("a constant of another format", With((EquipmentDefinition machine) => machine with { Constants = machine.Constants.Map(constant => constant with { Value = "much" }) }), ["SGS4003"]),
        ("a number for an event that is gone", LotStart.Project with { Customers = [LotStart.Borealis with { Endpoints = [new() { Endpoint = Etcher, Numbers = new() { Events = [new(9, 90)] } }] }] }, ["SGS5001"]),
        ("two customers", LotStart.ForTwo, []),
        ("a line", SmallFab.Project, []),
        ("a step for nobody", InRoute(step => step with { Machines = [] }), ["SGS6001"]),
        ("a step for a machine that is gone", InRoute(step => step with { Machines = [new("gone")] }), ["SGS2013"]),
        ("a step for a host", InRoute(step => step with { Machines = [Mes] }), ["SGS2013"]),
        ("a step with scenarios that are gone", InRoute(step => step with { Scenario = new("gone"), Preparation = new("too") }), ["SGS2013", "SGS2013"]),
        ("a step of no time", InRoute(step => step with { Seconds = 0, Spread = -1, FailRate = 101 }), ["SGS6004", "SGS6004", "SGS6004"]),
        ("wire without a number", InRoute(step => step with { Materials = [new("Wire", "WIRE", 0)] }), ["SGS6003", "SGS6004"]),
        ("a product without a route", OfDriver(product => product with { Route = [] }), ["SGS6002"]),
        ("lots with the same number", OfDriver(product => product with { LotCode = "LOT", UnitCode = "{lot.id}", LotSize = 0, Share = -1 }), ["SGS6003", "SGS6003", "SGS6004", "SGS6004"]),
        ("a plan of nothing", SmallFab.Project with { Plan = new() { ReleaseSeconds = 0, MostLots = 0, Lots = 0, HotRate = -1, MoveSeconds = -1 } }, ["SGS6004", "SGS6004", "SGS6004", "SGS6004", "SGS6004"]),
        ("a plan of nothing for nothing", LotStart.Project with { Plan = new() { MostLots = 0 } }, []),
        ("a lot that is not there", Add("check.log", new Field("text", "Lot {lot.id} on {machine.name}")), ["SGS6005"]),
        ("a unit that is not there", Add("lot.reject"), ["SGS6005"]),
        ("a step that is not there", Add("check.log", new Field("text", new VariableValue("step.name"))), ["SGS6005"]),
        ("something that no lot has", InScenario(SmallFab.Process, LotStart.Step("odd", "check.log", new Field("text", "{lot.colour}"))), ["SGS6006"]),
        ("a step for one of the machines that a route brings", InScenario(SmallFab.Process, LotStart.Step("odd", "host.are-you-there") with { Endpoint = SmallFab.Saw }), ["SGS6007"]),
        ("a step for somebody whom no route brings", WithOven(InScenario(SmallFab.Process, LotStart.Step("odd", "host.are-you-there") with { Endpoint = new("oven") })), []),
        ("something of the scenario that a lot has too", With((Scenario scenario) => scenario with { Variables = scenario.Variables.Add(new("lot.id", "mine")), Nodes = scenario.Nodes.Map(node => node.Id == new Id<Node>("send") ? node with { Comment = "x" } : node) }), []),
        ("a lot before the first one", InScenario(SmallFab.MakeReady, LotStart.Step("odd", "check.log", new Field("text", "{lot.id} {step.name} {step.recipe} {machine.id}"))), ["SGS6005"]),
        ("an event that one of its machines does not have", SmallFab.Project with
        {
            Endpoints = SmallFab.Project.Endpoints.Map(endpoint => endpoint.Id == SmallFab.SecondBonder
                ? endpoint with { Definition = endpoint.Definition with { Events = endpoint.Definition.Events.RemoveAll(@event => @event.Id == 101), Commands = [] } }
                : endpoint),
        }, ["SGS2001", "SGS2001", "SGS2001", "SGS2001", "SGS2001"]),
        ("the alarm that is all alarms", With((EquipmentDefinition machine) => machine with { Alarms = machine.Alarms.Add(new() { Id = 0, Text = "All" }) }), ["SGS4004"]),
    ];

    public static TheoryData<string> Names => [.. Cases.Select(@case => @case.Name)];

    [Fact]
    public void ThereIsNothingWrongWithTheSample()
        => Assert.Empty(Validator.Validate(LotStart.Project));

    [Theory]
    [MemberData(nameof(Names))]
    public void ItSaysWhatIsWrongAndNothingElse(string name)
    {
        var (_, project, codes) = Cases.Single(@case => @case.Name == name);
        var found = Validator.Validate(project);

        Assert.Equal(codes, found.Select(issue => issue.Code));

        foreach (var issue in found)
        {
            Assert.DoesNotContain(issue.Kind.ArgumentNames, name => issue.Message.Contains($"{{{name}}}", StringComparison.Ordinal));
            Assert.Equal(issue.Kind.ArgumentNames.Order(), issue.Arguments.Select(argument => argument.Name).Order());
            Assert.NotEqual(IssueLocation.Project, issue.Where);
        }
    }

    [Fact]
    public void ThereIsACaseForEachThingThatCanBeWrong()
    {
        // Not for what keeps an edit from being made or a run from going on, and not for what it takes a
        // message to see: those are where that is.
        var kinds = IssueKinds.All.Except([IssueKinds.DiffersFromCatalogue, IssueKinds.BadSml]).Select(kind => kind.Code).Where(code => code[3] is not ('0' or '3')).Order();
        Assert.Equal(kinds, Cases.SelectMany(@case => @case.Codes).Distinct().Order());
    }

    [Fact]
    public void ItSaysWhereInARoute()
    {
        var issue = Assert.Single(Validator.Validate(InRoute(step => step with { Seconds = 0 })));
        Assert.Equal(new IssueLocation { Product = SmallFab.Driver, Step = 0, Member = "seconds" }, issue.Where);
        Assert.True(issue.Where.IsOfLine);

        issue = Assert.Single(Validator.Validate(SmallFab.Project with { Plan = new() { MostLots = 0 } }));
        Assert.Equal(new IssueLocation { Member = "plan.mostLots" }, issue.Where);
        Assert.True(issue.Where.IsOfLine);
    }

    [Fact]
    public void WhatOthersFindIsAddedToIt()
    {
        var issue = IssueKinds.BadSml.At(IssueLocation.Project, ("error", "?"));

        Assert.Equal([issue], new ProjectValidator(StandardNodes.Catalog, [new Finding(issue)]).Validate(LotStart.Project));
    }

    [Fact]
    public void ItSaysWhere()
    {
        var issue = Assert.Single(Validator.Validate(Set("started", "event", 999)));

        Assert.Equal(new IssueLocation { Scenario = LotStart.Scenario, Node = new("started"), Member = "event" }, issue.Where);
        Assert.Equal("Máy khắc 01 has no event 999.", issue.Message);
    }

    [Fact]
    public void ARealMachineThatNobodyDescribedMayHaveAnything()
    {
        var project = WithDrive(Etcher) with { Links = [LotStart.Project.Links[0] with { Delay = default, Transport = new TcpTransport { Address = "10.0.0.7", Port = 5000 } }] };
        project = project with { Endpoints = project.Endpoints.Map(endpoint => endpoint with { Definition = EquipmentDefinition.Empty }) };

        // Only that it is told what to do is wrong: it is not Studio's to tell.
        Assert.All(Validator.Validate(project), issue => Assert.Equal("SGS2015", issue.Code));
    }

    [Theory]
    [InlineData("equipment.trigger-event", null, false, true)]
    [InlineData("host.are-you-there", null, true, false)]
    [InlineData("host.wait-for-event", null, true, false)]
    [InlineData("message.send", "host", true, false)]
    [InlineData("message.send", "equipment", false, true)]
    [InlineData("message.send", null, true, false)]
    [InlineData("message.on", "host", false, true)]
    [InlineData("message.on", "equipment", true, false)]
    [InlineData("check.expect-message", "host", true, true)]
    [InlineData("check.expect-message", "equipment", true, true)]
    [InlineData("fault.no-reply", null, false, true)]
    [InlineData("link.linktest", "equipment", false, true)]
    [InlineData("link.connect", null, true, true)]
    [InlineData("fault.cut-cable", null, true, true)]
    public void OnlyWhoIsInStudioCanBeToldWhatToDo(string type, string? from, bool isMachineOutside, bool isHostOutside)
    {
        // The last two say whether the step goes with the machine outside, and with the host outside.
        var node = Step("it", type, from is null ? [] : [new Field("from", from)]) with { Endpoint = Etcher };

        Assert.Equal((isMachineOutside, isHostOutside), (Goes(Etcher), Goes(Mes)));
        Assert.True(Goes(null));

        bool Goes(Id<Endpoint>? outside)
        {
            var project = (outside is { } id ? WithDrive(id) : LotStart.Project).ReplaceScenario(LotStart.Project.Scenarios[0] with { Nodes = [node], Edges = [] });
            return !Validator.Validate(project).Any(issue => issue.Kind == IssueKinds.NotOurs);
        }
    }

    [Fact]
    public void ScenariosThatRunEachOtherAreFoundFromEachOfThem()
    {
        var project = LotStart.Project with { Scenarios = [Runs("a", "b"), Runs("b", "c"), Runs("c", "b"), Runs("d", "a")] };
        var found = Validator.Validate(project).Where(issue => issue.Code == "SGS2010").ToArray();

        Assert.Equal(["b", "c"], found.Select(issue => issue.Where.Scenario!.Value.Value));
        Assert.Equal("The scenario runs itself: b > c > b.", found[0].Message);

        static Scenario Runs(string id, string other) => new()
        {
            Id = new(id),
            Name = id,
            Nodes = [Step("start", "flow.start"), Step("run", "flow.scenario", new Field("scenario", other))],
            Edges = [Join("start.next", "run.in")],
        };
    }

    [Fact]
    public void AProjectWithNothingInItHasNothingWrong()
        => Assert.Empty(Validator.Validate(new SimulationProject { Id = Guid.Empty, Name = "Empty" }));

    private static SimulationProject WithTimers(Func<LinkTimers, LinkTimers> change)
        => With((Link link) => link with { Timers = change(link.Timers) });

    private static SimulationProject WithDrive(params Id<Endpoint>[] external) => LotStart.Project with
    {
        Endpoints = LotStart.Project.Endpoints.Map(endpoint => external.Contains(endpoint.Id) ? endpoint with { Drive = EndpointDrive.External } : endpoint),
    };

    private static SimulationProject OfDriver(Func<Product, Product> change)
        => SmallFab.Project with { Products = SmallFab.Project.Products.Map(product => product.Id == SmallFab.Driver ? change(product) : product) };

    /// <summary>Changes the first step of a route.</summary>
    private static SimulationProject InRoute(Func<Operation, Operation> change) => OfDriver(product => product with { Route = [change(product.Route[0]), .. product.Route.Skip(1)] });

    /// <summary>Puts one more step where a scenario of a route ends.</summary>
    private static SimulationProject InScenario(Id<Scenario> id, Node node) => SmallFab.Project.ReplaceScenario(SmallFab.Project.FindScenario(id)! is var scenario ? scenario with
    {
        Nodes = scenario.Nodes.Add(node),
        Edges = scenario.Edges.Add(Join(id == SmallFab.Process ? "completed.received" : "enable.done", $"{node.Id}.in")),
    } : null!);

    /// <summary>Puts one more machine beside the line, which no lot comes to.</summary>
    private static SimulationProject WithOven(SimulationProject project) => project with
    {
        Endpoints = project.Endpoints.Add(project.FindEndpoint(SmallFab.Saw)! with { Id = new("oven"), Name = "Oven" }),
        Links = project.Links.Add(project.Links[0] with { Id = new("mes-oven"), Equipment = project.Links[0].Equipment with { Endpoint = new("oven") } }),
    };

    /// <summary>Writes something into a field of a node.</summary>
    private static SimulationProject Set(string node, string parameter, ParameterValue value) => With((Scenario scenario) => scenario with
    {
        Nodes = scenario.Nodes.Map(existing => existing.Id != new Id<Node>(node) ? existing : existing with
        {
            Parameters = existing.Parameters.RemoveAll(field => field.Name == parameter).Add(new Field(parameter, value)),
        }),
    });

    /// <summary>Puts one more step where the host's command is refused, about the same machine.</summary>
    private static SimulationProject Add(string type, params ValueList<Field> parameters) => With((Scenario scenario) =>
    {
        var node = Step("added", type, parameters);
        var needsMachine = StandardNodes.Catalog.Find(type)!.NeedsEndpoint;

        return scenario with
        {
            Nodes = scenario.Nodes.Add(needsMachine ? node with { Endpoint = Etcher } : node),
            Edges = scenario.Edges.Add(Join("send.refused", "added.in")),
        };
    });

    private sealed class Finding(Issue issue) : IProjectCheck
    {
        public IEnumerable<Issue> Check(SimulationProject project) => [issue];
    }
}
