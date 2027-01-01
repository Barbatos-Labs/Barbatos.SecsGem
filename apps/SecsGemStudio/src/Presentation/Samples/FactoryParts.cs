// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;
using static Barbatos.SecsGemStudio.Presentation.Samples.Drawing;

namespace Barbatos.SecsGemStudio.Presentation.Samples;

/// <summary>What the factories among the samples are made of.</summary>
/// <remarks>
/// All machines of them have the same two events and the same two commands, so that one scenario does for a whole
/// route. In a real factory every maker has numbers of its own, and a scenario for each kind of machine.
/// </remarks>
internal static class FactoryParts
{
    /// <summary>The scenario that every machine goes through before its first lot.</summary>
    public const string Ready = "make-ready";

    /// <summary>The scenario that most of them go through with each lot.</summary>
    public const string Process = "process";

    /// <summary>The event of a machine that has begun with a lot.</summary>
    public const uint LotStarted = 101;

    /// <summary>The event of a machine that is done with a lot.</summary>
    public const uint LotCompleted = 102;

    private const string MesId = "mes";
    private const uint LotId = 2001;
    private const uint Recipe = 2002;
    private const uint Good = 2003;
    private const uint Bad = 2004;
    private const double Column = 5.5;
    private const double Row = 5;

    /// <summary>Makes a factory.</summary>
    /// <param name="name">What it is called.</param>
    /// <param name="machines">Its machines.</param>
    /// <param name="scenarios">What is played with them, without the two that all factories have.</param>
    /// <param name="products">What it makes.</param>
    /// <param name="plan">How it is kept busy.</param>
    /// <param name="texts">The words for its names and comments.</param>
    public static SimulationProject Factory(string name, ValueList<Endpoint> machines, ValueList<Scenario> scenarios, ValueList<Product> products, ProductionPlan plan, IStudioTexts texts) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Endpoints = [new Endpoint { Id = new(MesId), Name = "MES", Role = EndpointRole.Host, Placement = new Placement(-5, 0) }, .. machines],
        Links = [.. machines.Select(machine => Cable(MesId, machine.Id.Value))],
        Scenarios = [DrawProcess(texts), .. scenarios, DrawReady(texts)],
        Products = products,
        Plan = plan,
    };

    /// <summary>Makes a machine.</summary>
    /// <param name="id">What names it. In capitals it is what is written on it.</param>
    /// <param name="kind">What it looks like.</param>
    /// <param name="model">What its maker calls it.</param>
    /// <param name="column">Its place in its row, from nought.</param>
    /// <param name="row">Its row: -1 behind, 0 in the middle, 1 in front.</param>
    /// <param name="values">What it measures, besides what all of them say of a lot.</param>
    /// <param name="alarms">What can happen to it.</param>
    /// <param name="events">What it reports, besides the two that all of them have.</param>
    public static Endpoint Machine(
        string id,
        EndpointArchetype kind,
        string model,
        double column,
        double row,
        ValueList<VariableDefinition>? values = null,
        ValueList<AlarmDefinition>? alarms = null,
        ValueList<EventDefinition>? events = null) => new()
        {
            Id = new(id),
            Name = id.ToUpperInvariant(),
            Role = EndpointRole.Equipment,
            Archetype = kind,
            Placement = new Placement(column * Column, row * Row),
            Definition = new()
            {
                Model = model,
                Revision = "1.0",
                Variables =
                [
                    .. values ?? [],
                    new() { Id = LotId, Name = "LotId", Kind = VariableKind.Data, Format = ItemFormat.Ascii },
                    new() { Id = Recipe, Name = "RecipeId", Kind = VariableKind.Data, Format = ItemFormat.Ascii },
                    new() { Id = Good, Name = "GoodUnits", Kind = VariableKind.Data, Format = ItemFormat.U4 },
                    new() { Id = Bad, Name = "BadUnits", Kind = VariableKind.Data, Format = ItemFormat.U4 },
                ],
                Events =
                [
                    new() { Id = LotStarted, Name = "LotStarted", Variables = [LotId, Recipe], IsEnabledByDefault = false },
                    new() { Id = LotCompleted, Name = "LotCompleted", Variables = [LotId, Recipe, Good, Bad], IsEnabledByDefault = false },
                    .. events ?? [],
                ],
                Alarms = alarms ?? [],
                Commands =
                [
                    new() { Name = "PP-SELECT", Parameters = [new() { Name = "PPID", Format = ItemFormat.Ascii }] },
                    new() { Name = "START", Parameters = [new() { Name = "LOTID", Format = ItemFormat.Ascii }] },
                    new() { Name = "STOP" },
                ],
            },
        };

    /// <summary>Makes something that a machine measures all the time.</summary>
    public static VariableDefinition Measured(uint id, string name, string units, decimal value)
        => new() { Id = id, Name = name, Units = units, Format = ItemFormat.F4, Value = value };

    /// <summary>Makes a step of a route.</summary>
    /// <param name="name">What people call it.</param>
    /// <param name="machines">Who can do it, with spaces between them.</param>
    /// <param name="recipe">What the machine is told to do.</param>
    /// <param name="seconds">How long it takes with a lot.</param>
    /// <param name="spread">How much less or more that can be.</param>
    /// <param name="scenario">What is played with each lot.</param>
    /// <param name="ready">What is played before the first.</param>
    public static Operation Stage(string name, string machines, string recipe, decimal seconds, decimal spread, string scenario = Process, string ready = Ready) => new()
    {
        Name = name,
        Machines = [.. machines.Split(' ').Select(machine => new Id<Endpoint>(machine))],
        Preparation = new Id<Scenario>(ready),
        Scenario = new Id<Scenario>(scenario),
        Recipe = recipe,
        Seconds = seconds,
        Spread = spread,
    };

    /// <summary>Gives what the host does with a lot: the recipe, the start, and what it waits for. It is the same for every machine.</summary>
    /// <param name="texts">The words.</param>
    /// <param name="limit">After how many seconds it does not wait any more.</param>
    public static ValueList<Node> AskingForALot(IStudioTexts texts, int limit) =>
    [
        Step(0, 0, "start", "flow.start"),
        Step(1, 0, "select", "host.send-command", comment: texts["factory.select"], fields: [("command", "PP-SELECT"), ("parameters", Values(("PPID", "{step.recipe}")))]),
        Step(2, 0, "begin", "host.send-command", comment: texts["factory.begin"], fields: [("command", "START"), ("parameters", Values(("LOTID", "{lot.id}")))]),
        Step(3, 0, "begun", "host.wait-for-event", fields: [("event", LotStarted), ("seconds", 60)]),
        Step(4, 0, "completed", "host.wait-for-event", comment: texts["factory.completed"], fields: [("event", LotCompleted), ("seconds", limit)]),
        Step(5, 0, "body", "data.body"),
        Step(6, 0, "reported-lot", "data.item-at", fields: ("path", "2.0.1.0")),
        Step(7, 0, "same-lot", "check.assert", comment: texts["factory.same-lot"], fields: [("operator", "="), ("right", "{lot.id}")]),
        Step(2, 1, "refused", "check.fail", fields: ("reason", texts["factory.refused"])),
        Step(4, 1, "too-late", "check.fail", fields: ("reason", texts["factory.too-late"])),
    ];

    /// <summary>Gives how these are joined.</summary>
    public static ValueList<Edge> AskingForALotJoined { get; } =
    [
        Join("start.next", "select.in"),
        Join("select.done", "begin.in"),
        Join("select.refused", "refused.in"),
        Join("begin.done", "begun.in"),
        Join("begin.refused", "refused.in"),
        Join("begun.received", "completed.in"),
        Join("begun.timeout", "too-late.in"),
        Join("completed.received", "same-lot.in"),
        Join("completed.timeout", "too-late.in"),
        Join("completed.message", "body.message"),
        Join("body.item", "reported-lot.item"),
        Join("reported-lot.value", "same-lot.left"),
    ];

    /// <summary>Gives the frame around them.</summary>
    public static NodeGroup AskingForALotFramed(IStudioTexts texts)
        => Frame("host", CanvasColour.Blue, texts["factory.host"], "start", "select", "begin", "begun", "completed", "body", "reported-lot", "same-lot", "refused", "too-late");

    /// <summary>Gives how a machine takes its recipe, and then a lot. What comes after "say-begun" is up to the machine.</summary>
    /// <param name="texts">The words.</param>
    /// <param name="row">The row to draw them in.</param>
    public static ValueList<Node> TakingALot(IStudioTexts texts, double row) =>
    [
        Step(0, row, "selected", "equipment.on-command", fields: [("command", "PP-SELECT"), ("hcack", 0)]),
        Step(1, row, "commanded", "equipment.on-command", comment: texts["factory.commanded"], fields: [("command", "START"), ("hcack", 4)]),
        Step(2, row, "say-begun", "equipment.trigger-event", fields: [("event", LotStarted), ("values", Values(("LotId", "{lot.id}"), ("RecipeId", "{step.recipe}")))]),
    ];

    /// <summary>Gives how a machine says that it is done with a lot.</summary>
    public static Node SayingCompleted(double column, double row) => Step(
        column,
        row,
        "say-completed",
        "equipment.trigger-event",
        fields:
        [
            ("event", LotCompleted),
            ("values", Values(("LotId", "{lot.id}"), ("RecipeId", "{step.recipe}"), ("GoodUnits", new VariableValue("step.good")), ("BadUnits", new VariableValue("step.bad")))),
        ]);

    /// <summary>Makes the list of names and values that a command and an event have.</summary>
    public static ListValue Values(params ReadOnlySpan<(string Name, ParameterValue Value)> values)
    {
        List<ParameterValue> items = [];

        foreach (var (name, value) in values)
        {
            items.Add(Group(("name", name), ("value", value)));
        }

        return new ListValue([.. items]);
    }

    private static Scenario DrawReady(IStudioTexts texts)
    {
        var reports = List(
            Group(("id", 10), ("variables", List(LotId, Recipe))),
            Group(("id", 20), ("variables", List(LotId, Recipe, Good, Bad))));
        var events = List(
            Group(("event", LotStarted), ("reports", List(10))),
            Group(("event", LotCompleted), ("reports", List(20))));

        return new Scenario
        {
            Id = new(Ready),
            Name = texts["factory.ready"],
            Nodes =
            [
                Step(0, 0, "start", "flow.start"),
                Step(1, 0, "connect", "link.connect"),
                Step(2, 0, "hello", "host.establish-communications"),
                Step(3, 0, "online", "host.request-online"),
                Step(0, 1, "forget", "host.define-reports", comment: texts["factory.forget"]),
                Step(1, 1, "reports", "host.define-reports", fields: ("reports", reports)),
                Step(2, 1, "link-events", "host.link-events", fields: ("events", events)),
                Step(3, 1, "enable", "host.enable-events", fields: ("events", List(LotStarted, LotCompleted))),
                Step(4, 1, "alarms", "host.enable-alarm", comment: texts["factory.alarms"]),
            ],
            Edges =
            [
                Join("start.next", "connect.in"),
                Join("connect.selected", "hello.in"),
                Join("hello.done", "online.in"),
                Join("online.done", "forget.in"),
                Join("forget.done", "reports.in"),
                Join("reports.done", "link-events.in"),
                Join("link-events.done", "enable.in"),
                Join("enable.done", "alarms.in"),
            ],
            Notes = [Paper(4.2, -0.1, "who", texts["factory.ready-note"])],
        };
    }

    private static Scenario DrawProcess(IStudioTexts texts) => new()
    {
        Id = new(Process),
        Name = texts["factory.process"],
        Nodes =
        [
            .. AskingForALot(texts, 900),
            .. TakingALot(texts, 2),
            Step(3, 2, "work", "flow.delay", comment: texts["factory.work"], fields: ("seconds", new VariableValue("step.seconds"))),
            SayingCompleted(4, 2),
        ],
        Edges =
        [
            .. AskingForALotJoined,
            Join("commanded.next", "say-begun.in"),
            Join("say-begun.next", "work.in"),
            Join("work.next", "say-completed.in"),
        ],
        Groups = [AskingForALotFramed(texts), Frame("machine", CanvasColour.Orange, texts["factory.machine"], "selected", "commanded", "say-begun", "work", "say-completed")],
        Notes = [Paper(5.3, 1.9, "who", texts["factory.process-note"])],
    };
}
