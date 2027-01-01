// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Customers;
using Barbatos.SecsGemStudio.Domain.Graph;
using static Barbatos.SecsGemStudio.Presentation.Samples.Drawing;

namespace Barbatos.SecsGemStudio.Presentation.Samples;

/// <summary>A lot that is started on an etcher, for somebody who opens Studio for the first time.</summary>
/// <remarks>
/// It is drawn once and says what it says in the language of whoever opens it. From then on it is a project like
/// any other, and its words are the project's.
/// </remarks>
public static class LotStartSample
{
    private const string MesId = "mes";
    private const string EtcherId = "etch-01";
    /// <summary>What its scenario is called.</summary>
    internal const string ScenarioId = "lot-start";

    private const uint ProcessStart = 101;
    private const uint ProcessEnd = 102;
    private const uint LotId = 2001;
    private const uint Pressure = 1001;
    private const uint DoorOpen = 9000;

    /// <summary>Makes it.</summary>
    /// <param name="texts">The words for its names and comments.</param>
    public static SimulationProject Make(IStudioTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);

        return new SimulationProject
        {
            Id = Guid.NewGuid(),
            Name = texts["sample.name"],
            Endpoints =
            [
                new Endpoint { Id = new(MesId), Name = "MES", Role = EndpointRole.Host, Placement = new Placement(-6, 0) },
                new Endpoint
                {
                    Id = new(EtcherId),
                    Name = "ETCH-01",
                    Role = EndpointRole.Equipment,
                    Archetype = EndpointArchetype.Etch,
                    Placement = new Placement(3, 0),
                    Definition = Etcher(),
                },
            ],
            Links = [Cable(MesId, EtcherId)],
            Scenarios = [Draw(texts)],
            Customers = [WithAnOperator(texts), WithNumbersOfTheirOwn(texts)],
        };
    }

    /// <summary>One who wants to know who starts the lot.</summary>
    private static CustomerProfile WithAnOperator(IStudioTexts texts) => new()
    {
        Id = new("customer-a"),
        Name = texts["sample.customer-a"],
        Nodes =
        [
            new()
            {
                Scenario = new(ScenarioId),
                Node = new("send"),
                Fields =
                [
                    new("parameters", List(
                        Group(("name", "LOTID"), ("value", new VariableValue("lot"))),
                        Group(("name", "OPERATOR"), ("value", "OP-7")))),
                ],
            },
        ],
    };

    /// <summary>One whose machine has other numbers, another name for START, and no time to warm up.</summary>
    private static CustomerProfile WithNumbersOfTheirOwn(IStudioTexts texts) => new()
    {
        Id = new("customer-b"),
        Name = texts["sample.customer-b"],
        Endpoints =
        [
            new()
            {
                Endpoint = new(EtcherId),
                Model = "ETCH-3000B",
                Numbers = new() { Events = [new(ProcessStart, 30021)], Variables = [new(LotId, 7001)], Commands = [new("START", "PP-START")] },
            },
        ],
        Links = [new() { Link = new($"{MesId}-{EtcherId}"), T3 = TimeSpan.FromSeconds(120) }],
        Nodes = [new() { Scenario = new(ScenarioId), Node = new("warm-up"), IsDisabled = true }],
    };

    private static EquipmentDefinition Etcher() => new()
    {
        Model = "ETCH-3000",
        Revision = "1.4.2",
        Variables =
        [
            new() { Id = Pressure, Name = "ChamberPressure", Units = "mTorr", Format = ItemFormat.F4, Value = 12.5m },
            new() { Id = LotId, Name = "LotId", Kind = VariableKind.Data, Format = ItemFormat.Ascii },
        ],
        Constants = [new() { Id = 3001, Name = "MaxPressure", Units = "mTorr", Format = ItemFormat.U4, Value = 100, Minimum = 1, Maximum = 500 }],
        Events =
        [
            new() { Id = ProcessStart, Name = "ProcessStart", Variables = [LotId], IsEnabledByDefault = false },
            new() { Id = ProcessEnd, Name = "ProcessEnd", Variables = [LotId], IsEnabledByDefault = false },
        ],
        Alarms = [new() { Id = DoorOpen, Text = "Chamber door open" }],
        Commands = [new() { Name = "START", Parameters = [new() { Name = "LOTID", Format = ItemFormat.Ascii }] }, new() { Name = "STOP" }],
    };

    private static Scenario Draw(IStudioTexts texts)
    {
        var report = List(Group(("id", 10), ("variables", List(LotId, Pressure))));
        var lot = List(Group(("name", "LOTID"), ("value", new VariableValue("lot"))));
        var value = List(Group(("name", "LotId"), ("value", new VariableValue("lot"))));

        return new Scenario
        {
            Id = new(ScenarioId),
            Name = "Lot Start",
            Variables = [new ScenarioVariable("lot", "LOT-001"), new ScenarioVariable("lot.number", 1)],
            Nodes = On(
                EtcherId,
                Step(0, 0, "start", "flow.start"),
                Step(1, 0, "connect", "link.connect", comment: texts["sample.connect"]),
                Step(2, 0, "hello", "host.establish-communications"),
                Step(3, 0, "online", "host.request-online"),
                Step(4, 0, "report", "host.define-reports", comment: texts["sample.report"], fields: ("reports", report)),
                Step(5, 0, "link-events", "host.link-events", fields: ("events", List(Group(("event", ProcessEnd), ("reports", List(10)))))),
                Step(6, 0, "enable", "host.enable-events", fields: ("events", List(ProcessStart, ProcessEnd))),

                Step(0, 1, "lots", "flow.loop", comment: texts["sample.lots"], fields: ("count", 3)),
                Step(1, 1, "count", "flow.set-variable", fields: ("variable", "lot.number")),
                Step(2, 1, "name", "flow.set-variable", comment: texts["sample.number"], fields: [("variable", "lot"), ("value", "LOT-00{lot.number}")]),
                Step(3, 1, "send", "host.send-command", comment: texts["sample.send"], fields: [("command", "START"), ("parameters", lot)]),
                Step(4, 1, "ended", "host.wait-for-event", comment: texts["sample.wait"], fields: [("event", ProcessEnd), ("seconds", 60)]),
                Step(5.1, 1, "body", "data.body"),
                Step(6, 1, "reported-lot", "data.item-at", comment: texts["sample.path"], fields: ("path", "2.0.1.0")),
                Step(7, 1, "same-lot", "check.assert", fields: [("operator", "="), ("right", new VariableValue("lot"))]),
                Step(1, 1.75, "passed", "check.pass"),

                Step(4, 1.75, "say-refused", "check.log", fields: ("text", texts["sample.refused-log"])),
                Step(5, 1.75, "refused", "check.fail", fields: ("reason", texts["sample.refused"])),
                Step(6, 1.75, "too-late", "check.fail", fields: ("reason", texts["sample.too-late"])),

                Step(0, 2.6, "commanded", "equipment.on-command", comment: texts["sample.commanded"], fields: [("command", "START"), ("hcack", 4)]),
                Step(1, 2.6, "warm-up", "flow.delay", fields: ("seconds", 1)),
                Step(2, 2.6, "say-started", "equipment.trigger-event", fields: [("event", ProcessStart), ("values", value)]),
                Step(3, 2.6, "etch", "flow.delay", fields: ("seconds", 3)),
                Step(4, 2.6, "say-ended", "equipment.trigger-event", fields: [("event", ProcessEnd), ("values", value)]),

                Step(0, 3.6, "alarm", "host.on-alarm", comment: texts["sample.alarm"], fields: ("alarm", DoorOpen)),
                Step(1, 3.6, "stop", "host.send-command", fields: ("command", "STOP"))),
            Edges =
            [
                Join("start.next", "connect.in"),
                Join("connect.selected", "hello.in"),
                Join("hello.done", "online.in"),
                Join("online.done", "report.in"),
                Join("report.done", "link-events.in"),
                Join("link-events.done", "enable.in"),
                Join("enable.done", "lots.in"),
                Join("lots.body", "count.in"),
                Join("lots.index", "count.value"),
                Join("lots.done", "passed.in"),
                Join("count.next", "name.in"),
                Join("name.next", "send.in"),
                Join("send.done", "ended.in"),
                Join("send.refused", "say-refused.in"),
                Join("send.hcack", "say-refused.value"),
                Join("say-refused.next", "refused.in"),
                Join("ended.received", "same-lot.in"),
                Join("ended.timeout", "too-late.in"),
                Join("ended.message", "body.message"),
                Join("body.item", "reported-lot.item"),
                Join("reported-lot.value", "same-lot.left"),
                Join("commanded.next", "warm-up.in"),
                Join("warm-up.next", "say-started.in"),
                Join("say-started.next", "etch.in"),
                Join("etch.next", "say-ended.in"),
                Join("alarm.next", "stop.in"),
            ],
            Groups =
            [
                Frame("prepare", CanvasColour.Blue, texts["sample.group-prepare"], "start", "connect", "hello", "online", "report", "link-events", "enable"),
                Frame("lot", CanvasColour.Blue, texts["sample.group-lot"], "lots", "count", "name", "send", "ended", "body", "reported-lot", "same-lot", "passed", "say-refused", "refused", "too-late"),
                Frame("machine", CanvasColour.Orange, texts["sample.group-machine"], "commanded", "warm-up", "say-started", "etch", "say-ended"),
                Frame("alarm", CanvasColour.Pink, texts["sample.group-alarm"], "alarm", "stop"),
            ],
            Notes = [Paper(5.1, 2.6, "try", texts["sample.try"])],
        };
    }
}
