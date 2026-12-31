// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;

namespace Barbatos.SecsGemStudio.Tests;

/// <summary>A MES, an etcher, and a lot that is started. There is nothing wrong with it.</summary>
internal static class LotStart
{
    public static readonly Id<Endpoint> Mes = new("mes");
    public static readonly Id<Endpoint> Etcher = new("etch-01");
    public static readonly Id<Link> Cable = new("mes-etch-01");
    public static readonly Id<Scenario> Scenario = new("lot-start");
    public static readonly Id<MessageTemplate> Message = new("s1f1");

    public static SimulationProject Project { get; } = new()
    {
        Id = new Guid("6f0c1f4e-7f0f-4a53-9b0c-2f2b2f7c9d11"),
        Name = "Nhà máy 12 – mẫu",
        Endpoints = [Host(), Machine()],
        Links = [Link()],
        Scenarios = [Scene()],
        Messages = [new MessageTemplate { Id = Message, Sml = "AreYouThere: S1F1 W .\n" }],
    };

    /// <summary>Gets one who sends another parameter with the command, and otherwise has it as everybody.</summary>
    public static CustomerProfile Acme { get; } = new()
    {
        Id = new("acme"),
        Name = "Acme Fab 3",
        Nodes =
        [
            new()
            {
                Scenario = Scenario,
                Node = new("send"),
                Fields =
                [
                    new("parameters", new ListValue(
                    [
                        new GroupValue([new("name", "LOTID"), new("value", new VariableValue("lot"))]),
                        new GroupValue([new("name", "OPERATOR"), new("value", "OP-7")]),
                    ])),
                ],
            },
        ],
    };

    /// <summary>Gets one with other numbers, another name for the command and a longer T3.</summary>
    public static CustomerProfile Borealis { get; } = new()
    {
        Id = new("borealis"),
        Name = "Borealis",
        Endpoints =
        [
            new()
            {
                Endpoint = Etcher,
                Model = "ETCH-3000B",
                Numbers = new()
                {
                    Events = [new(101, 30021)],
                    Variables = [new(2001, 7001)],
                    Commands = [new("START", "PP-START")],
                },
            },
        ],
        Links = [new() { Link = Cable, T3 = TimeSpan.FromSeconds(120) }],
        Nodes = [new() { Scenario = Scenario, Node = new("warm-up"), IsDisabled = true }],
    };

    /// <summary>Gets the sample with both customers.</summary>
    public static SimulationProject ForTwo { get; } = Project with { Customers = [Acme, Borealis] };

    /// <summary>Gets the sample with what schema 2 can say and schema 1 could not.</summary>
    public static SimulationProject WithNotes { get; } = With((Scenario scenario) => scenario with
    {
        Groups = scenario.Groups.Map(group => group with { Colour = CanvasColour.Blue, IsCollapsed = true }),
        Notes =
        [
            new() { Id = new("note-1"), Text = "HCACK 0 và 4\r\n- đều là đã nhận", Colour = CanvasColour.Pink, Node = new("send"), Position = new(1200, -140) },
            new() { Id = new("note-2"), Position = new(-0.5, -300), Width = 80, Height = 2000 },
        ],
    });

    /// <summary>Gives the sample with its only scenario changed.</summary>
    public static SimulationProject With(Func<Scenario, Scenario> change)
        => Project.ReplaceScenario(change(Project.Scenarios[0]));

    /// <summary>Gives the sample with its only link changed.</summary>
    public static SimulationProject With(Func<Link, Link> change)
        => Project with { Links = Project.Links.Map(change) };

    /// <summary>Gives the sample with what the machine has changed.</summary>
    public static SimulationProject With(Func<EquipmentDefinition, EquipmentDefinition> change)
        => Project with
        {
            Endpoints = Project.Endpoints.Map(endpoint => endpoint.Id == Etcher ? endpoint with { Definition = change(endpoint.Definition) } : endpoint),
        };

    public static Edge Join(string from, string to)
    {
        return new Edge(Port(from), Port(to));

        static PortRef Port(string text)
        {
            var parts = text.Split('.', 2);
            return new PortRef(new Id<Node>(parts[0]), parts[1]);
        }
    }

    /// <summary>Makes a scenario of nodes and of edges such as "start.next > connect.in".</summary>
    public static Scenario Draw(string id, ValueList<Node> nodes, params string[] edges) => new()
    {
        Id = new Id<Scenario>(id),
        Name = id,
        Nodes = nodes,
        Edges = [.. edges.Select(edge => edge.Split(" > ")).Select(ends => Join(ends[0], ends[1]))],
    };

    public static Node Step(string id, string type, params ValueList<Field> parameters)
        => new() { Id = new Id<Node>(id), Type = type, Parameters = parameters };

    private static Endpoint Host() => new()
    {
        Id = Mes,
        Name = "MES",
        Role = EndpointRole.Host,
        Placement = new Placement(-6, 0),
    };

    private static Endpoint Machine() => new()
    {
        Id = Etcher,
        Name = "Máy khắc 01",
        Role = EndpointRole.Equipment,
        Archetype = EndpointArchetype.Etch,
        Placement = new Placement(4.5, -1.25, 90),
        Definition = new EquipmentDefinition
        {
            Model = "ETCH-3000",
            Revision = "1.4.2",
            Variables =
            [
                new() { Id = 1001, Name = "ChamberPressure", Units = "mTorr", Format = ItemFormat.F4, Value = 12.5m },
                new() { Id = 1002, Name = "ControlState", Format = ItemFormat.U1, Value = 5 },
                new() { Id = 2001, Name = "LotId", Kind = VariableKind.Data, Format = ItemFormat.Ascii },
            ],
            Constants = [new() { Id = 3001, Name = "MaxPressure", Units = "mTorr", Format = ItemFormat.U4, Value = 100, Minimum = 1, Maximum = 500 }],
            Events =
            [
                new() { Id = 101, Name = "LotStarted", Variables = [2001] },
                new() { Id = 102, Name = "LotCompleted", Variables = [2001, 1001], IsEnabledByDefault = false },
            ],
            Reports = [new() { Id = 1, Variables = [1001, 1002] }],
            Alarms = [new() { Id = 7, Text = "Pressure high", SetEvent = 101 }],
            Commands = [new() { Name = "START", Parameters = [new() { Name = "LOTID", Format = ItemFormat.Ascii }] }],
        },
    };

    private static Link Link() => new()
    {
        Id = Cable,
        Host = new LinkEnd { Endpoint = Mes, DeviceId = 1, Mode = ConnectionMode.Active },
        Equipment = new LinkEnd { Endpoint = Etcher, DeviceId = 1, Mode = ConnectionMode.Passive },
        Delay = TimeSpan.FromMilliseconds(2.5),
    };

    private static Scenario Scene() => new()
    {
        Id = Scenario,
        Name = "Bắt đầu lô",
        Variables = [new("lot", "LOT-001")],
        Nodes =
        [
            At(0, 0, Step("start", "flow.start")),
            At(0, 200, Step("etcher", "data.endpoint") with { Endpoint = Etcher }),
            At(200, 0, Step("connect", "link.connect")),
            At(400, 0, Step("hello", "host.establish-communications")),
            At(600, 0, Step("reports", "host.define-reports", new Field("reports", new ListValue(
                [new GroupValue([new("id", 10), new("variables", new ListValue([2001, 1001]))])])))),
            At(800, 0, Step("events", "host.link-events", new Field("events", new ListValue(
                [new GroupValue([new("event", 101), new("reports", new ListValue([10]))])])))),
            At(1000, 0, Step("enable", "host.enable-events", new Field("events", new ListValue([101])), new Field("enabled", true))),
            At(1200, 0, Step(
                "send",
                "host.send-command",
                new Field("command", "START"),
                new Field("parameters", new ListValue([new GroupValue([new("name", "LOTID"), new("value", new VariableValue("lot"))])])))),
            At(1400, 0, Step("started", "host.wait-for-event", new Field("event", 101), new Field("seconds", 30))),
            At(1600, 0, Step("passed", "check.pass")),
            At(1600, 200, Step("late", "check.fail", new Field("reason", "Không có sự kiện trong 30 giây"))),
            At(200, 400, Step("commanded", "equipment.on-command", new Field("command", "START"), new Field("hcack", 4))),
            At(400, 400, Step("warm-up", "flow.delay", new Field("seconds", 1.5m)) with { Comment = "Máy thật mất chừng này" }),
            At(600, 400, Step(
                "report",
                "equipment.trigger-event",
                new Field("event", 101),
                new Field("values", new ListValue([new GroupValue([new("name", "LotId"), new("value", new VariableValue("lot"))])])))),
        ],
        Edges =
        [
            Join("start.next", "connect.in"),
            Join("connect.selected", "hello.in"),
            Join("hello.done", "reports.in"),
            Join("reports.done", "events.in"),
            Join("events.done", "enable.in"),
            Join("enable.done", "send.in"),
            Join("send.done", "started.in"),
            Join("started.received", "passed.in"),
            Join("started.timeout", "late.in"),
            Join("commanded.next", "warm-up.in"),
            Join("warm-up.next", "report.in"),
            Join("etcher.machine", "connect.machine"),
            Join("etcher.machine", "hello.machine"),
            Join("etcher.machine", "reports.machine"),
            Join("etcher.machine", "events.machine"),
            Join("etcher.machine", "enable.machine"),
            Join("etcher.machine", "send.machine"),
            Join("etcher.machine", "started.machine"),
            Join("etcher.machine", "commanded.machine"),
            Join("etcher.machine", "report.machine"),
        ],
        Groups = [new() { Id = new("setup"), Title = "Chuẩn bị", Nodes = [new("reports"), new("events"), new("enable")] }],
    };

    private static Node At(double x, double y, Node node) => node with { Position = new CanvasPoint(x, y) };
}
