// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;
using static Barbatos.SecsGemStudio.Presentation.Samples.Drawing;
using static Barbatos.SecsGemStudio.Presentation.Samples.FactoryParts;

namespace Barbatos.SecsGemStudio.Presentation.Samples;

/// <summary>A line that makes chips out of finished wafers: it grinds, saws, bonds, molds, marks, and tests.</summary>
/// <remarks>
/// The steps are those of conventional packaging in their usual order. A real lot has thousands of chips and goes
/// through more steps, such as curing, plating and inspection in between.
/// </remarks>
internal static class PackagingSample
{
    /// <summary>The scenario of the wire bonders.</summary>
    internal const string Bonding = "wire-bond";

    /// <summary>The scenario of the tester.</summary>
    internal const string Testing = "final-test";

    /// <summary>After how many seconds the next lot comes in. The slowest machine needs almost as long.</summary>
    internal const int ReleaseSeconds = 330;

    private const string Marking = "mark";
    private const ulong WireBroken = 3001;

    /// <summary>Makes it.</summary>
    /// <param name="texts">The words for its names and comments.</param>
    public static SimulationProject Make(IStudioTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return Factory(texts["packaging.name"], Machines(texts), [DrawBonding(texts), DrawMarking(texts), DrawTesting(texts)], Products(texts), new() { ReleaseSeconds = ReleaseSeconds, MostLots = 12, HotRate = 5, MoveSeconds = 15, Seed = 6 }, texts);
    }

    private static ValueList<Endpoint> Machines(IStudioTexts texts)
    {
        return
        [
            Machine("grind-01", EndpointArchetype.Saw, "BG-300", 0, -1, [Measured(1001, "WheelSpeed", "rpm", 4200), Measured(1002, "WaferThickness", "um", 150)]),
            Machine("saw-01", EndpointArchetype.Saw, "DS-300", 1, -1, [Measured(1001, "BladeSpeed", "rpm", 40000), Measured(1002, "WaterFlow", "L/min", 1.5m)]),
            Machine("die-01", EndpointArchetype.Bonder, "DB-20", 2, -1, [Measured(1001, "BondForce", "N", 2.5m), Measured(1002, "StageTemperature", "degC", 150)]),
            WireBonder("wire-01", 0),
            WireBonder("wire-02", 1),
            WireBonder("wire-03", 2),
            Machine("mold-01", EndpointArchetype.Press, "MP-170", 0, 1, [Measured(1001, "MoldTemperature", "degC", 175), Measured(1002, "ClampForce", "kN", 900)]),
            Machine("mark-01", EndpointArchetype.Marker, "LM-5", 1, 1, [Measured(1001, "LaserPower", "W", 8)]),
            Machine("ball-01", EndpointArchetype.Oven, "BM-9", 2, 1, [Measured(1001, "ReflowPeak", "degC", 245)]),
            Machine("cut-01", EndpointArchetype.Saw, "SG-12", 3, 1, [Measured(1001, "BladeSpeed", "rpm", 30000)]),
            Machine("test-01", EndpointArchetype.Tester, "FT-64", 4, 1, [Measured(1001, "ChamberTemperature", "degC", 85)]),
        ];

        Endpoint WireBonder(string id, double column) => Machine(
            id,
            EndpointArchetype.Bonder,
            "WB-8",
            column,
            0,
            [Measured(1001, "BondForce", "cN", 22), Measured(1002, "UltrasonicPower", "mW", 120)],
            [new() { Id = WireBroken, Text = texts["packaging.wire-broken"] }]);
    }

    private static ValueList<Product> Products(IStudioTexts texts)
    {
        // The second one has no balls: its contacts are flat, and so it goes past that machine.
        return
        [
            new()
            {
                Id = new("dram"),
                Name = "DRAM 8 Gb, BGA-78",
                LotCode = "D{date:yyMMdd}-{number:000}",
                LotSize = 24,
                Share = 2,
                Route =
                [
                    .. ToTheMark("BGA78", 150),
                    Stage(texts["packaging.ball"], "ball-01", "BM-SAC305", 200, 15) with { Materials = [new("SAC305 balls", "BALL-{number:000}", 600)] },
                    .. ToTheEnd("BGA78"),
                ],
            },
            new()
            {
                Id = new("flash"),
                Name = "NOR flash 128 Mb, WSON-8",
                LotCode = "F{date:yyMMdd}-{number:000}",
                LotSize = 24,
                Route = [.. ToTheMark("WSON8", 200), .. ToTheEnd("WSON8")],
            },
        ];

        ValueList<Operation> ToTheMark(string package, int thickness) =>
        [
            Stage(texts["packaging.grind"], "grind-01", $"BG-{thickness}UM", 180, 15),
            Stage(texts["packaging.saw"], "saw-01", $"DS-{package}", 240, 20) with { FailRate = 0.4m },
            Stage(texts["packaging.die"], "die-01", $"DB-{package}", 290, 20) with { Materials = [new("Die attach film", "FILM-{number:000}", 240)] },
            Stage(texts["packaging.wire"], "wire-01 wire-02 wire-03", $"WB-{package}", 840, 60, Bonding) with { FailRate = 0.6m, Materials = [new("Gold wire 20 um", "GOLD-{number:000}", 120)] },
            Stage(texts["packaging.mold"], "mold-01", $"MP-{package}", 270, 15) with { Materials = [new("Mold compound", "EMC-{number:000}", 360)] },
            Stage(texts["packaging.mark"], "mark-01", $"LM-{package}", 150, 10, Marking),
        ];

        ValueList<Operation> ToTheEnd(string package) =>
        [
            Stage(texts["packaging.cut"], "cut-01", $"SG-{package}", 180, 15) with { FailRate = 0.2m },
            Stage(texts["packaging.test"], "test-01", $"FT-{package}", 200, 0, Testing),
        ];
    }

    /// <summary>A lot at a wire bonder. Now and then its wire breaks, and somebody has to thread it again.</summary>
    private static Scenario DrawBonding(IStudioTexts texts) => new()
    {
        Id = new(Bonding),
        Name = texts["packaging.wire"],
        Nodes =
        [
            .. AskingForALot(texts, 1800),
            Step(0, 3.5, "alarmed", "host.on-alarm", comment: texts["packaging.alarmed"], fields: ("alarm", WireBroken)),
            Step(1, 3.5, "say-alarmed", "check.log", fields: ("text", texts["packaging.alarmed-log"])),
            .. TakingALot(texts, 2),
            Step(3, 2, "breaks", "flow.chance", comment: texts["packaging.breaks"], fields: ("percent", 15)),
            Step(6, 2, "work", "flow.delay", fields: ("seconds", new VariableValue("step.seconds"))),
            SayingCompleted(7, 2),
            Step(4, 2.6, "break", "equipment.set-alarm", fields: ("alarm", WireBroken)),
            Step(5, 2.6, "thread", "flow.delay", comment: texts["packaging.thread"], fields: ("seconds", 60)),
            Step(6, 2.6, "threaded", "equipment.clear-alarm", fields: ("alarm", WireBroken)),
        ],
        Edges =
        [
            .. AskingForALotJoined,
            Join("alarmed.next", "say-alarmed.in"),
            Join("commanded.next", "say-begun.in"),
            Join("say-begun.next", "breaks.in"),
            Join("breaks.no", "work.in"),
            Join("breaks.yes", "break.in"),
            Join("break.next", "thread.in"),
            Join("thread.next", "threaded.in"),
            Join("threaded.next", "work.in"),
            Join("work.next", "say-completed.in"),
        ],
        Groups =
        [
            AskingForALotFramed(texts),
            Frame("machine", CanvasColour.Orange, texts["factory.machine"], "selected", "commanded", "say-begun", "breaks", "break", "thread", "threaded", "work", "say-completed"),
            Frame("alarm", CanvasColour.Pink, texts["sample.group-alarm"], "alarmed", "say-alarmed"),
        ],
    };

    /// <summary>A lot at the laser. It writes on each chip, and its camera reads what it has written.</summary>
    private static Scenario DrawMarking(IStudioTexts texts) => new()
    {
        Id = new(Marking),
        Name = texts["packaging.mark"],
        Nodes =
        [
            .. AskingForALot(texts, 900),
            .. TakingALot(texts, 2),
            Step(3, 2, "chips", "lot.units", comment: texts["packaging.each-chip"]),
            Step(4, 2, "burn", "flow.delay", fields: ("seconds", 6)),
            Step(5, 2, "read-back", "lot.scan", comment: texts["packaging.read-back"], fields: ("percent", 0.5m)),
            Step(6, 2, "unread", "lot.reject", fields: ("reason", texts["packaging.unread"])),
            SayingCompleted(4, 2.7),
        ],
        Edges =
        [
            .. AskingForALotJoined,
            Join("commanded.next", "say-begun.in"),
            Join("say-begun.next", "chips.in"),
            Join("chips.body", "burn.in"),
            Join("burn.next", "read-back.in"),
            Join("read-back.unreadable", "unread.in"),
            Join("chips.done", "say-completed.in"),
        ],
        Groups = [AskingForALotFramed(texts), Frame("machine", CanvasColour.Orange, texts["factory.machine"], "selected", "commanded", "say-begun", "chips", "burn", "read-back", "unread", "say-completed")],
    };

    /// <summary>A lot at the tester. Each chip goes into a bin: the first is for the good ones, and the others say what is wrong.</summary>
    private static Scenario DrawTesting(IStudioTexts texts) => new()
    {
        Id = new(Testing),
        Name = texts["packaging.test"],
        Nodes =
        [
            .. AskingForALot(texts, 900),
            .. TakingALot(texts, 2),
            Step(3, 2, "chips", "lot.units", comment: texts["packaging.each-chip"]),
            Step(4, 2, "scan", "lot.scan", comment: texts["packaging.scan"], fields: ("percent", 0.2m)),
            Step(5, 2, "measure", "flow.delay", fields: ("seconds", 8)),
            Step(6, 2, "leaks", "flow.chance", fields: ("percent", 2)),
            Step(7, 2, "is-slow", "flow.chance", fields: ("percent", 1.5m)),
            Step(5, 2.7, "unread", "lot.reject", fields: ("reason", texts["packaging.unread"])),
            Step(7, 2.7, "leaking", "lot.reject", comment: texts["packaging.bins"], fields: ("reason", texts["packaging.leaking"])),
            Step(8, 2.7, "slow", "lot.reject", fields: ("reason", texts["packaging.slow"])),
            SayingCompleted(4, 2.7),
        ],
        Edges =
        [
            .. AskingForALotJoined,
            Join("commanded.next", "say-begun.in"),
            Join("say-begun.next", "chips.in"),
            Join("chips.body", "scan.in"),
            Join("scan.read", "measure.in"),
            Join("scan.unreadable", "unread.in"),
            Join("measure.next", "leaks.in"),
            Join("leaks.yes", "leaking.in"),
            Join("leaks.no", "is-slow.in"),
            Join("is-slow.yes", "slow.in"),
            Join("chips.done", "say-completed.in"),
        ],
        Groups = [AskingForALotFramed(texts), Frame("machine", CanvasColour.Orange, texts["factory.machine"], "selected", "commanded", "say-begun", "chips", "scan", "measure", "leaks", "is-slow", "unread", "leaking", "slow", "say-completed")],
    };
}
