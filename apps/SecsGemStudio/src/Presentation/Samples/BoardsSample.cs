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

/// <summary>A line that puts parts on boards: paste, parts, oven, and a look at every board.</summary>
/// <remarks>
/// On such a line boards go one behind the other from machine to machine. Here a lot goes as one, as everywhere in
/// Studio. Many of these machines speak other protocols; those that are sold to chip makers speak SECS/GEM.
/// </remarks>
internal static class BoardsSample
{
    /// <summary>The scenario of the camera at the end.</summary>
    internal const string Looking = "look";

    private const string LookingAtPaste = "look-at-paste";

    /// <summary>Makes it.</summary>
    /// <param name="texts">The words for its names and comments.</param>
    public static SimulationProject Make(IStudioTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return Factory(
            texts["boards.name"],
            Machines,
            [
                DrawLooking(texts, Looking, texts["boards.look"], 12, 3, texts["boards.missing"]),
                DrawLooking(texts, LookingAtPaste, texts["boards.look-at-paste"], 10, 1, texts["boards.little-paste"]),
            ],
            [
                Board(texts, "drive", "Motor drive board", "SP-DRIVE", 2, new Material("MCU 32-bit", "MCU-{number:000}", 100), new Material("Power stage", "PWR-{number:000}", 80)),
                Board(texts, "gateway", "Sensor gateway board", "SP-GATE", 1, new Material("Radio module", "RF-{number:000}", 60)),
            ],
            new() { ReleaseSeconds = 360, MostLots = 10, HotRate = 5, MoveSeconds = 10, Seed = 2 },
            texts);
    }

    // The line turns round behind the second placer, so that both of its ends are where the people are.
    private static ValueList<Endpoint> Machines { get; } =
    [
        Machine("print-01", EndpointArchetype.Printer, "SP-10", 0, -0.5, [Measured(1001, "SqueegeePressure", "N", 60), Measured(1002, "SqueegeeSpeed", "mm/s", 40)]),
        Machine("spi-01", EndpointArchetype.Metrology, "PI-3D", 1, -0.5, [Measured(1001, "MeanPasteVolume", "%", 98.5m)]),
        Machine("place-01", EndpointArchetype.Placer, "PP-40", 2, -0.5, [Measured(1001, "PlacementRate", "parts/h", 38000)]),
        Machine("place-02", EndpointArchetype.Placer, "PP-12", 3, -0.5, [Measured(1001, "PlacementRate", "parts/h", 11000)]),
        Machine("reflow-01", EndpointArchetype.Oven, "RF-10Z", 3, 0.5, [Measured(1001, "PeakTemperature", "degC", 244), Measured(1002, "ConveyorSpeed", "cm/min", 80)]),
        Machine("aoi-01", EndpointArchetype.Metrology, "AO-5", 2, 0.5, [Measured(1001, "LightLevel", "%", 72)]),
        Machine("function-01", EndpointArchetype.Tester, "FC-8", 1, 0.5, [Measured(1001, "SupplyVoltage", "V", 24)]),
    ];

    private static Product Board(IStudioTexts texts, string id, string name, string recipe, int share, params ValueList<Material> large) => new()
    {
        Id = new(id),
        Name = name,
        LotCode = "B{date:yyMMdd}-{number:000}",
        LotSize = 20,
        Share = share,
        Route =
        [
            Stage(texts["boards.print"], "print-01", recipe, 280, 20) with { Materials = [new("SAC305 paste", "PASTE-{number:000}", 200)] },
            Stage(texts["boards.look-at-paste"], "spi-01", recipe, 230, 0, LookingAtPaste),
            Stage(texts["boards.small-parts"], "place-01", recipe, 320, 20) with { Materials = [new("Resistor 10k 0402", "R10K-{number:000}", 250), new("Capacitor 100 nF 0402", "C100N-{number:000}", 180)] },
            Stage(texts["boards.large-parts"], "place-02", recipe, 300, 20) with { Materials = large },
            Stage(texts["boards.reflow"], "reflow-01", recipe, 330, 5) with { FailRate = 0.3m },
            Stage(texts["boards.look"], "aoi-01", recipe, 260, 0, Looking),
            Stage(texts["boards.function"], "function-01", recipe, 300, 20) with { FailRate = 0.8m },
        ],
    };

    /// <summary>A lot before a camera: each board is known by its number, looked at, and taken out if it is bad.</summary>
    private static Scenario DrawLooking(IStudioTexts texts, string id, string name, int seconds, int percent, string reason) => new()
    {
        Id = new(id),
        Name = name,
        Nodes =
        [
            .. AskingForALot(texts, 900),
            .. TakingALot(texts, 2),
            Step(3, 2, "boards", "lot.units", comment: texts["boards.each"]),
            Step(4, 2, "scan", "lot.scan", comment: texts["boards.scan"], fields: [("percent", 0.5m), ("symbol", "qr")]),
            Step(5, 2, "inspect", "flow.delay", fields: ("seconds", seconds)),
            Step(6, 2, "is-bad", "flow.chance", fields: ("percent", percent)),
            Step(7, 2, "reject", "lot.reject", fields: ("reason", reason)),
            Step(5, 2.7, "unread", "lot.reject", fields: ("reason", texts["boards.unread"])),
            SayingCompleted(4, 2.7),
        ],
        Edges =
        [
            .. AskingForALotJoined,
            Join("commanded.next", "say-begun.in"),
            Join("say-begun.next", "boards.in"),
            Join("boards.body", "scan.in"),
            Join("scan.read", "inspect.in"),
            Join("scan.unreadable", "unread.in"),
            Join("inspect.next", "is-bad.in"),
            Join("is-bad.yes", "reject.in"),
            Join("boards.done", "say-completed.in"),
        ],
        Groups = [AskingForALotFramed(texts), Frame("machine", CanvasColour.Orange, texts["factory.machine"], "selected", "commanded", "say-begun", "boards", "scan", "inspect", "is-bad", "reject", "unread", "say-completed")],
    };
}
