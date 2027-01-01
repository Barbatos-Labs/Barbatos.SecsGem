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

/// <summary>A part of a wafer fab: layer after layer, the lots come back to the same machines.</summary>
/// <remarks>
/// A real chip has dozens of layers and hundreds of steps. What is the same is the loop of film, pattern, measurement
/// and etch or implant, and that everybody waits for the scanner.
/// </remarks>
internal static class WafersSample
{
    /// <summary>The scenario of the machine that measures.</summary>
    internal const string Measuring = "measure";

    /// <summary>The event that has the width with it.</summary>
    internal const uint MeasurementDone = 103;

    private const string MeasuringReady = "measure-ready";
    private const uint Width = 2005;
    private const decimal WidestLine = 48;

    /// <summary>Makes it.</summary>
    /// <param name="texts">The words for its names and comments.</param>
    public static SimulationProject Make(IStudioTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return Factory(texts["wafers.name"], Machines, [DrawMeasuring(texts), DrawMeasuringReady(texts)], [Logic(texts), Sensor(texts)], new() { ReleaseSeconds = 600, MostLots = 14, HotRate = 12, MoveSeconds = 20, Seed = 244 }, texts);
    }

    private static ValueList<Endpoint> Machines { get; } =
    [
        Machine("film-01", EndpointArchetype.Deposition, "CVD-4", 0, -1, [Measured(1001, "ChamberPressure", "Torr", 4.5m), Measured(1002, "WaferTemperature", "degC", 400)]),
        Machine("film-02", EndpointArchetype.Deposition, "CVD-4", 1, -1, [Measured(1001, "ChamberPressure", "Torr", 4.6m), Measured(1002, "WaferTemperature", "degC", 401)]),
        Machine("wet-01", EndpointArchetype.WetBench, "WB-3", 2, -1, [Measured(1001, "BathTemperature", "degC", 65)]),
        Machine("litho-01", EndpointArchetype.Lithography, "SC-193", 0, 0, [Measured(1001, "Dose", "mJ/cm2", 24.5m), Measured(1002, "Focus", "nm", 12)]),
        Machine(
            "cdsem-01",
            EndpointArchetype.Metrology,
            "CD-9",
            1,
            0,
            [Measured(1001, "BeamCurrent", "pA", 8), new() { Id = Width, Name = "LineWidth", Units = "nm", Kind = VariableKind.Data, Format = ItemFormat.F4 }],
            events: [new() { Id = MeasurementDone, Name = "MeasurementDone", Variables = [2001, Width], IsEnabledByDefault = false }]),
        Machine("etch-01", EndpointArchetype.Etch, "ET-2", 0, 1, [Measured(1001, "ChamberPressure", "mTorr", 12.5m), Measured(1002, "SourcePower", "W", 900)]),
        Machine("etch-02", EndpointArchetype.Etch, "ET-2", 1, 1, [Measured(1001, "ChamberPressure", "mTorr", 12.4m), Measured(1002, "SourcePower", "W", 905)]),
        Machine("implant-01", EndpointArchetype.Implanter, "IM-80", 2, 1, [Measured(1001, "BeamEnergy", "keV", 80), Measured(1002, "DoseRate", "uA", 250)]),
    ];

    /// <summary>Two layers: the gate, and the source and drain that are implanted beside it.</summary>
    private static Product Logic(IStudioTexts texts) => new()
    {
        Id = new("logic"),
        Name = "Logic 65 nm",
        LotCode = "W{date:yyMMdd}-{number:000}",
        UnitCode = "{lot.id}.{number:00}",
        LotSize = 25,
        Share = 3,
        Route =
        [
            Film(texts, 1, "POLY-120"),
            Litho(texts, 1, "GATE-65"),
            Measure(texts, 1, "CD-GATE"),
            Etch(texts, 1, "POLY-65"),
            Clean(texts, 1, "STRIP-A"),
            Film(texts, 2, "OXIDE-20"),
            Litho(texts, 2, "SD-65"),
            Measure(texts, 2, "CD-SD"),
            Implant(texts, 2, "AS-80KEV"),
            Clean(texts, 2, "STRIP-B"),
        ],
    };

    /// <summary>One that only comes for a layer of wires.</summary>
    private static Product Sensor(IStudioTexts texts) => new()
    {
        Id = new("sensor"),
        Name = "Image sensor",
        LotCode = "S{date:yyMMdd}-{number:000}",
        UnitCode = "{lot.id}.{number:00}",
        LotSize = 25,
        Route = [Film(texts, 1, "METAL-300"), Litho(texts, 1, "M1-110"), Measure(texts, 1, "CD-M1"), Etch(texts, 1, "METAL-110"), Clean(texts, 1, "STRIP-C")],
    };

    private static Operation Film(IStudioTexts texts, int layer, string recipe) => Stage(Named(texts, layer, "film"), "film-01 film-02", recipe, 420, 30);

    private static Operation Litho(IStudioTexts texts, int layer, string recipe)
        => Stage(Named(texts, layer, "litho"), "litho-01", recipe, 320, 40) with { Materials = [new("Resist", "RESIST-{number:000}", 500)] };

    private static Operation Measure(IStudioTexts texts, int layer, string recipe) => Stage(Named(texts, layer, "measure"), "cdsem-01", recipe, 150, 15, Measuring, MeasuringReady);

    private static Operation Etch(IStudioTexts texts, int layer, string recipe) => Stage(Named(texts, layer, "etch"), "etch-01 etch-02", recipe, 500, 40) with { FailRate = 0.3m };

    private static Operation Implant(IStudioTexts texts, int layer, string recipe) => Stage(Named(texts, layer, "implant"), "implant-01", recipe, 280, 20) with { FailRate = 0.2m };

    private static Operation Clean(IStudioTexts texts, int layer, string recipe) => Stage(Named(texts, layer, "clean"), "wet-01", recipe, 160, 10) with { Materials = [new("Acid", "ACID-{number:000}", 400)] };

    private static string Named(IStudioTexts texts, int layer, string what) => texts.Fill("wafers.layer", ("layer", $"{layer}"), ("step", texts[$"wafers.{what}"]));

    /// <summary>A lot at the machine that measures. The host looks at the number, and holds the lot if it is too wide.</summary>
    private static Scenario DrawMeasuring(IStudioTexts texts) => new()
    {
        Id = new(Measuring),
        Name = texts["wafers.measuring"],
        Nodes =
        [
            Step(0, 0, "start", "flow.start"),
            Step(1, 0, "select", "host.send-command", fields: [("command", "PP-SELECT"), ("parameters", Values(("PPID", "{step.recipe}")))]),
            Step(2, 0, "begin", "host.send-command", fields: [("command", "START"), ("parameters", Values(("LOTID", "{lot.id}")))]),
            Step(3, 0, "measured", "host.wait-for-event", comment: texts["wafers.measured"], fields: [("event", MeasurementDone), ("seconds", 900)]),
            Step(4, 0, "body", "data.body"),
            Step(5, 0, "width", "data.item-at", comment: texts["wafers.width"], fields: ("path", "2.0.1.1")),
            Step(6, 0, "narrow", "check.assert", comment: texts["wafers.narrow"], fields: [("operator", "<="), ("right", WidestLine)]),
            Step(7, 0, "completed", "host.wait-for-event", fields: [("event", LotCompleted), ("seconds", 60)]),
            Step(2, 1, "refused", "check.fail", fields: ("reason", texts["factory.refused"])),
            Step(3, 1, "too-late", "check.fail", fields: ("reason", texts["factory.too-late"])),

            .. TakingALot(texts, 2),
            Step(3, 2, "work", "flow.delay", fields: ("seconds", new VariableValue("step.seconds"))),
            Step(4, 2, "drifts", "flow.chance", comment: texts["wafers.drifts"], fields: ("percent", 4)),
            Step(5, 2, "say-good", "equipment.trigger-event", fields: [("event", MeasurementDone), ("values", Values(("LotId", "{lot.id}"), ("LineWidth", 45.2m)))]),
            SayingCompleted(6, 2),
            Step(5, 2.6, "say-wide", "equipment.trigger-event", fields: [("event", MeasurementDone), ("values", Values(("LotId", "{lot.id}"), ("LineWidth", 52.7m)))]),
        ],
        Edges =
        [
            Join("start.next", "select.in"),
            Join("select.done", "begin.in"),
            Join("select.refused", "refused.in"),
            Join("begin.done", "measured.in"),
            Join("begin.refused", "refused.in"),
            Join("measured.received", "narrow.in"),
            Join("measured.timeout", "too-late.in"),
            Join("measured.message", "body.message"),
            Join("body.item", "width.item"),
            Join("width.value", "narrow.left"),
            Join("narrow.next", "completed.in"),
            Join("completed.timeout", "too-late.in"),
            Join("commanded.next", "say-begun.in"),
            Join("say-begun.next", "work.in"),
            Join("work.next", "drifts.in"),
            Join("drifts.no", "say-good.in"),
            Join("drifts.yes", "say-wide.in"),
            Join("say-good.next", "say-completed.in"),
            Join("say-wide.next", "say-completed.in"),
        ],
        Groups =
        [
            Frame("host", CanvasColour.Blue, texts["factory.host"], "start", "select", "begin", "measured", "body", "width", "narrow", "completed", "refused", "too-late"),
            Frame("machine", CanvasColour.Orange, texts["factory.machine"], "selected", "commanded", "say-begun", "work", "drifts", "say-good", "say-wide", "say-completed"),
        ],
    };

    /// <summary>What the machine that measures needs more than the others: a report with the width.</summary>
    private static Scenario DrawMeasuringReady(IStudioTexts texts) => new()
    {
        Id = new(MeasuringReady),
        Name = texts["wafers.measure-ready"],
        Nodes =
        [
            Step(0, 0, "start", "flow.start"),
            Step(1, 0, "ready", "flow.scenario", comment: texts["wafers.as-others"], fields: ("scenario", Ready)),
            Step(2, 0, "reports", "host.define-reports", fields: ("reports", List(Group(("id", 30), ("variables", List(2001, Width)))))),
            Step(3, 0, "link-events", "host.link-events", fields: ("events", List(Group(("event", MeasurementDone), ("reports", List(30)))))),
            Step(4, 0, "enable", "host.enable-events", fields: ("events", List(MeasurementDone))),
        ],
        Edges = [Join("start.next", "ready.in"), Join("ready.next", "reports.in"), Join("reports.done", "link-events.in"), Join("link-events.done", "enable.in")],
    };
}
