// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using static Barbatos.SecsGemStudio.Presentation.Samples.Drawing;

namespace Barbatos.SecsGemStudio.Presentation.Samples;

/// <summary>A lot that goes through two machines, with an alarm on the second.</summary>
/// <remarks>It has what the first sample does not: two links at once, a way that an alarm begins, and a status that the host asks for.</remarks>
public static class TwoMachinesSample
{
    /// <summary>What its scenario is called.</summary>
    internal const string ScenarioId = "line";

    /// <summary>The lot that goes through until somebody takes another.</summary>
    internal const string FirstLot = "LOT-001";

    private const string MesId = "mes";
    private const string CoaterId = "depo-01";
    private const string EtcherId = "etch-01";
    private const uint ProcessStart = 101;
    private const uint ProcessEnd = 102;
    private const uint Wafers = 1002;
    private const uint PressureHigh = 7001;

    /// <summary>Makes it.</summary>
    /// <param name="texts">The words for its names and comments.</param>
    public static SimulationProject Make(IStudioTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);

        return new SimulationProject
        {
            Id = Guid.NewGuid(),
            Name = texts["sample.line.name"],
            Endpoints =
            [
                new Endpoint { Id = new(MesId), Name = "MES", Role = EndpointRole.Host, Placement = new Placement(-6, 0) },
                Machine(CoaterId, "DEPO-01", EndpointArchetype.Deposition, -3),
                Machine(EtcherId, "ETCH-01", EndpointArchetype.Etch, 3),
            ],
            Links = [Cable(MesId, CoaterId), Cable(MesId, EtcherId)],
            Scenarios = [Draw(texts)],
        };
    }

    private static Endpoint Machine(string id, string name, EndpointArchetype archetype, double z) => new()
    {
        Id = new(id),
        Name = name,
        Role = EndpointRole.Equipment,
        Archetype = archetype,
        Placement = new Placement(3, z),
        Definition = new()
        {
            Model = name.Replace("-01", "-3000", StringComparison.Ordinal),
            Revision = "1.0",
            Variables = [new() { Id = Wafers, Name = "WafersDone", Format = ItemFormat.U4, Value = 0 }],
            Events = [new() { Id = ProcessStart, Name = "ProcessStart" }, new() { Id = ProcessEnd, Name = "ProcessEnd" }],
            Alarms = [new() { Id = PressureHigh, Text = "Chamber pressure high" }],
            Commands = [new() { Name = "START", Parameters = [new() { Name = "LOTID", Format = ItemFormat.Ascii }] }, new() { Name = "RESUME" }],
        },
    };

    private static Scenario Draw(IStudioTexts texts)
    {
        var lot = List(Group(("name", "LOTID"), ("value", new VariableValue("lot"))));

        return new Scenario
        {
            Id = new(ScenarioId),
            Name = texts["sample.line.scenario"],
            Variables = [new ScenarioVariable("lot", FirstLot)],
            Nodes =
            [
                Step(0, 0, "start", "flow.start"),
                Step(1, 0, "both", "flow.fork", comment: texts["sample.line.both"]),
                Step(5, 0.4, "ready", "flow.join", comment: texts["sample.line.ready"]),
                .. On(
                    CoaterId,
                    Step(2, 0, "connect-1", "link.connect"),
                    Step(3, 0, "hello-1", "host.establish-communications"),
                    Step(4, 0, "online-1", "host.request-online"),
                    Step(6.6, 0, "send-1", "host.send-command", comment: texts["sample.line.first"], fields: [("command", "START"), ("parameters", lot)]),
                    Step(7.6, 0, "ended-1", "host.wait-for-event", fields: [("event", ProcessEnd), ("seconds", 60)]),
                    Step(6.6, 2, "does-1", "equipment.on-command", fields: [("command", "START"), ("hcack", 4)]),
                    Step(7.6, 2, "coat", "flow.delay", fields: ("seconds", 2)),
                    Step(8.6, 2, "say-ended-1", "equipment.trigger-event", fields: ("event", ProcessEnd))),
                .. On(
                    EtcherId,
                    Step(2, 0.8, "connect-2", "link.connect"),
                    Step(3, 0.8, "hello-2", "host.establish-communications"),
                    Step(4, 0.8, "online-2", "host.request-online"),
                    Step(8.6, 0, "send-2", "host.send-command", comment: texts["sample.line.second"], fields: [("command", "START"), ("parameters", lot)]),
                    Step(9.6, 0, "ended-2", "host.wait-for-event", fields: [("event", ProcessEnd), ("seconds", 60)]),
                    Step(10.6, 0, "ask", "host.read-status", comment: texts["sample.line.ask"], fields: ("variables", List(Wafers))),
                    Step(11.6, 0.55, "count", "data.item-at", fields: ("path", "0")),
                    Step(12.5, 0, "all-done", "check.assert", fields: [("operator", "="), ("right", 25)]),
                    Step(13.4, 0, "passed", "check.pass"),
                    Step(9.6, 0.75, "failed", "check.fail", fields: ("reason", texts["sample.line.failed"])),

                    Step(0, 2, "alarm", "host.on-alarm", comment: texts["sample.line.alarm"], fields: ("alarm", PressureHigh)),
                    Step(1, 2.25, "body", "data.body"),
                    Step(2, 2.25, "code", "data.item-at", comment: texts["sample.line.code"], fields: ("path", "0")),
                    Step(3, 2, "set-or-cleared", "flow.switch", fields: ("cases", List("0"))),
                    Step(4, 2, "resume", "host.send-command", comment: texts["sample.line.resume"], fields: ("command", "RESUME")),
                    Step(4, 2.75, "note", "check.log", fields: ("text", texts["sample.line.note"])),

                    Step(6.6, 2.6, "does-2", "equipment.on-command", fields: [("command", "START"), ("hcack", 4)]),
                    Step(7.6, 2.6, "etch", "flow.delay", fields: ("seconds", 1)),
                    Step(8.6, 2.6, "set", "equipment.set-alarm", comment: texts["sample.line.set"], fields: ("alarm", PressureHigh)),
                    Step(9.6, 2.6, "wait", "flow.delay", fields: ("seconds", 2)),
                    Step(10.6, 2.6, "clear", "equipment.clear-alarm", fields: ("alarm", PressureHigh)),
                    Step(6.6, 3.3, "goes-on", "equipment.on-command", comment: texts["sample.line.goes-on"], fields: ("command", "RESUME")),
                    Step(7.6, 3.3, "rest", "flow.delay", fields: ("seconds", 1)),
                    Step(8.6, 3.3, "say-ended-2", "equipment.trigger-event", fields: [("event", ProcessEnd), ("values", List(Group(("name", "WafersDone"), ("value", 25))))])),
            ],
            Edges =
            [
                Join("start.next", "both.in"),
                Join("both.branch-1", "connect-1.in"),
                Join("connect-1.selected", "hello-1.in"),
                Join("hello-1.done", "online-1.in"),
                Join("online-1.done", "ready.in"),
                Join("both.branch-2", "connect-2.in"),
                Join("connect-2.selected", "hello-2.in"),
                Join("hello-2.done", "online-2.in"),
                Join("online-2.done", "ready.in"),
                Join("ready.next", "send-1.in"),
                Join("send-1.done", "ended-1.in"),
                Join("ended-1.received", "send-2.in"),
                Join("send-2.done", "ended-2.in"),
                Join("ended-2.received", "ask.in"),
                Join("ask.done", "all-done.in"),
                Join("ask.values", "count.item"),
                Join("count.value", "all-done.left"),
                Join("all-done.next", "passed.in"),
                Join("send-1.refused", "failed.in"),
                Join("ended-1.timeout", "failed.in"),
                Join("send-2.refused", "failed.in"),
                Join("ended-2.timeout", "failed.in"),

                Join("alarm.next", "set-or-cleared.in"),
                Join("alarm.message", "body.message"),
                Join("body.item", "code.item"),
                Join("code.value", "set-or-cleared.value"),
                Join("set-or-cleared.case:0", "resume.in"),
                Join("set-or-cleared.otherwise", "note.in"),

                Join("does-1.next", "coat.in"),
                Join("coat.next", "say-ended-1.in"),
                Join("does-2.next", "etch.in"),
                Join("etch.next", "set.in"),
                Join("set.next", "wait.in"),
                Join("wait.next", "clear.in"),
                Join("goes-on.next", "rest.in"),
                Join("rest.next", "say-ended-2.in"),
            ],
            Groups =
            [
                Frame("prepare", CanvasColour.Blue, texts["sample.line.group-prepare"], "both", "connect-1", "hello-1", "online-1", "connect-2", "hello-2", "online-2", "ready"),
                Frame("lot", CanvasColour.Blue, texts["sample.line.group-lot"], "send-1", "ended-1", "send-2", "ended-2", "ask", "count", "all-done", "passed", "failed"),
                Frame("alarm", CanvasColour.Pink, texts["sample.line.group-alarm"], "alarm", "body", "code", "set-or-cleared", "resume", "note"),
                Frame("machines", CanvasColour.Orange, texts["sample.line.group-machines"], "does-1", "coat", "say-ended-1", "does-2", "etch", "set", "wait", "clear", "goes-on", "rest", "say-ended-2"),
            ],
        };
    }
}
