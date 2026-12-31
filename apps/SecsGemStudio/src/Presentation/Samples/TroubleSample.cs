// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using static Barbatos.SecsGemStudio.Presentation.Samples.Drawing;

namespace Barbatos.SecsGemStudio.Presentation.Samples;

/// <summary>A lot that is started while the link fails, in three ways that need three different answers.</summary>
/// <remarks>
/// Whoever hears nothing asks before they say it again, because the machine may be at work. Whoever is told that
/// nobody could read it says it again. And after a cable was out the host asks, because an event may have come to
/// nobody. Each scenario passes when the host does the right one. The scenarios of a project are in the order of
/// their identifiers, which is why these begin with a number.
/// </remarks>
public static class TroubleSample
{
    /// <summary>The scenario that the others begin with.</summary>
    internal const string Prepare = "prepare";

    /// <summary>An answer that never comes.</summary>
    internal const string NoAnswer = "1-no-answer";

    /// <summary>A message that nobody can read.</summary>
    internal const string Spoiled = "2-spoiled";

    /// <summary>A cable that is cut while the machine is at work.</summary>
    internal const string Cut = "3-cut";

    /// <summary>What its link is called.</summary>
    internal const string LinkId = $"{MesId}-{EtcherId}";

    /// <summary>How long the host waits for an answer, in seconds.</summary>
    internal const int T3 = 10;

    private const string MesId = "mes";
    private const string EtcherId = "etch-01";
    private const uint ProcessStart = 101;
    private const uint ProcessEnd = 102;
    private const uint State = 1003;
    private const int Idle = 1;
    private const int Working = 2;

    /// <summary>Makes it.</summary>
    /// <param name="texts">The words for its names and comments.</param>
    public static SimulationProject Make(IStudioTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);

        return new SimulationProject
        {
            Id = Guid.NewGuid(),
            Name = texts["sample.trouble.name"],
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
                    Definition = new()
                    {
                        Model = "ETCH-3000",
                        Revision = "1.4.2",
                        Variables = [new() { Id = State, Name = "ProcessState", Format = ItemFormat.U1, Value = Idle }],
                        Events = [new() { Id = ProcessStart, Name = "ProcessStart" }, new() { Id = ProcessEnd, Name = "ProcessEnd" }],
                        Commands = [new() { Name = "START" }],
                    },
                },
            ],

            // Ten seconds of T3 are long enough to see that somebody waits, and short enough to wait for it.
            Links = [Cable(MesId, EtcherId) with { Timers = new() { T3 = TimeSpan.FromSeconds(T3), T5 = TimeSpan.FromSeconds(2) } }],
            Scenarios =
            [
                Whole(
                    NoAnswer,
                    texts["sample.trouble.no-answer"],
                    texts,
                    [
                        Step(2, 0, "fault", "fault.no-reply", comment: texts["sample.trouble.no-answer-fault"], fields: ("message", "S2F42")),
                        Step(3, 0, "send", "host.send-command", comment: texts["sample.trouble.no-answer-send"], fields: ("command", "START")),
                        Step(4, 0, "ask", "host.read-status", comment: texts["sample.trouble.no-answer-ask"], fields: ("variables", List(State))),
                        Step(4.9, 0.55, "state", "data.item-at", fields: ("path", "0")),
                        Step(5.8, 0, "is-working", "check.assert", fields: [("operator", "="), ("right", Working)]),
                        Step(6.7, 0, "passed", "check.pass"),
                    ],
                    "prepared.next > fault.in",
                    "fault.next > send.in",
                    "send.timeout > ask.in",
                    "ask.done > is-working.in",
                    "ask.values > state.item",
                    "state.value > is-working.left",
                    "is-working.next > passed.in"),
                Whole(
                    Spoiled,
                    texts["sample.trouble.spoiled"],
                    texts,
                    [
                        Step(2, 0, "fault", "fault.corrupt", comment: texts["sample.trouble.spoiled-fault"], fields: [("from", "host"), ("message", "S2F41")]),
                        Step(3, 0, "send", "host.send-command", comment: texts["sample.trouble.spoiled-send"], fields: ("command", "START")),
                        Step(4, 0, "again", "host.send-command", comment: texts["sample.trouble.spoiled-again"], fields: ("command", "START")),
                        Step(5, 0, "ended", "host.wait-for-event", fields: [("event", ProcessEnd), ("seconds", 60)]),
                        Step(6, 0, "passed", "check.pass"),
                        Step(6, 0.75, "failed", "check.fail", fields: ("reason", texts["sample.too-late"])),
                    ],
                    "prepared.next > fault.in",
                    "fault.next > send.in",
                    "send.refused > again.in",
                    "again.done > ended.in",
                    "ended.received > passed.in",
                    "ended.timeout > failed.in"),
                Whole(
                    Cut,
                    texts["sample.trouble.cut"],
                    texts,
                    [
                        Step(2, 0, "send", "host.send-command", fields: ("command", "START")),
                        Step(3, 0, "fault", "fault.cut-cable", comment: texts["sample.trouble.cut-fault"]),
                        Step(4, 0, "out", "flow.delay", fields: ("seconds", 15)),
                        Step(5, 0, "back", "link.connect", comment: texts["sample.trouble.cut-back"]),
                        Step(6, 0, "hello-again", "host.establish-communications"),
                        Step(7, 0, "ask", "host.read-status", comment: texts["sample.trouble.cut-ask"], fields: ("variables", List(State))),
                        Step(7.9, 0.55, "state", "data.item-at", fields: ("path", "0")),
                        Step(8.8, 0, "is-idle", "check.assert", fields: [("operator", "="), ("right", Idle)]),
                        Step(9.7, 0, "passed", "check.pass"),
                    ],
                    "prepared.next > send.in",
                    "send.done > fault.in",
                    "fault.next > out.in",
                    "out.next > back.in",
                    "back.selected > hello-again.in",
                    "hello-again.done > ask.in",
                    "ask.done > is-idle.in",
                    "ask.values > state.item",
                    "state.value > is-idle.left",
                    "is-idle.next > passed.in"),
                new Scenario
                {
                    Id = new(Prepare),
                    Name = texts["sample.trouble.prepare"],
                    Nodes = On(
                        EtcherId,
                        Step(0, 0, "start", "flow.start", comment: texts["sample.trouble.prepare-start"]),
                        Step(1, 0, "connect", "link.connect"),
                        Step(2, 0, "hello", "host.establish-communications"),
                        Step(3, 0, "online", "host.request-online")),
                    Edges = [Join("start.next", "connect.in"), Join("connect.selected", "hello.in"), Join("hello.done", "online.in")],
                },
            ],
        };
    }

    /// <summary>Draws one of the three: what they begin with, what is their own, and what the machine does in all of them.</summary>
    private static Scenario Whole(string id, string name, IStudioTexts texts, ReadOnlySpan<Node> own, params ReadOnlySpan<string> edges)
    {
        List<Edge> joined = [Join("start.next", "prepared.in"), Join("commanded.next", "say-started.in"), Join("say-started.next", "etch.in"), Join("etch.next", "say-ended.in")];

        foreach (var edge in edges)
        {
            var ends = edge.Split(" > ");
            joined.Add(Join(ends[0], ends[1]));
        }

        return new Scenario
        {
            Id = new(id),
            Name = name,
            Nodes = On(
                EtcherId,
                [
                    Step(0, 0, "start", "flow.start"),
                    Step(1, 0, "prepared", "flow.scenario", comment: texts["sample.trouble.prepared"], fields: ("scenario", Prepare)),
                    .. own,
                    Step(0, 1.35, "commanded", "equipment.on-command", fields: ("command", "START")),
                    Step(1, 1.35, "say-started", "equipment.trigger-event", fields: [("event", ProcessStart), ("values", In(Working))]),
                    Step(2, 1.35, "etch", "flow.delay", fields: ("seconds", id == NoAnswer ? 30 : 5)),
                    Step(3, 1.35, "say-ended", "equipment.trigger-event", fields: [("event", ProcessEnd), ("values", In(Idle))]),
                ]),
            Edges = [.. joined],
            Groups = [Frame("machine", CanvasColour.Orange, texts["sample.group-machine"], "commanded", "say-started", "etch", "say-ended")],
        };

        static ListValue In(int state) => List(Group(("name", "ProcessState"), ("value", state)));
    }
}
