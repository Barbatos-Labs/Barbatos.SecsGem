// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Equipment;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Production;

namespace Barbatos.SecsGemStudio.Tests;

/// <summary>A MES with a saw, two bonders and a tester, and what they make. There is nothing wrong with it.</summary>
internal static class SmallFab
{
    public static readonly Id<Endpoint> Saw = new("saw-01");
    public static readonly Id<Endpoint> FirstBonder = new("bond-01");
    public static readonly Id<Endpoint> SecondBonder = new("bond-02");
    public static readonly Id<Endpoint> Tester = new("test-01");
    public static readonly Id<Scenario> MakeReady = new("make-ready");
    public static readonly Id<Scenario> Process = new("process");
    public static readonly Id<Scenario> Inspect = new("inspect");
    public static readonly Id<Product> Sensor = new("sensor");
    public static readonly Id<Product> Driver = new("driver");

    /// <summary>Gets it: two products, and a line that never stops.</summary>
    public static SimulationProject Project { get; } = new()
    {
        Id = new Guid("2f7a36a5-6a86-4d0f-8a1b-1f2f7d3f1c55"),
        Name = "Small fab",
        Endpoints = [new() { Id = LotStart.Mes, Name = "MES", Role = EndpointRole.Host }, Machine(Saw, "Saw 01"), Machine(FirstBonder, "Bonder 01"), Machine(SecondBonder, "Bonder 02"), Machine(Tester, "Tester 01")],
        Links = [Link(Saw), Link(FirstBonder), Link(SecondBonder), Link(Tester)],
        Scenarios = [Preparing(), Processing(), Inspecting()],
        Products =
        [
            new()
            {
                Id = Driver,
                Name = "Motor driver",
                LotSize = 4,
                Route = [Step("Saw", 40, Process, Saw), Step("Test", 30, Inspect, Tester)],
            },
            new()
            {
                Id = Sensor,
                Name = "Pressure sensor",
                LotSize = 6,
                Share = 3,
                Route =
                [
                    Step("Saw", 30, Process, Saw),
                    Step("Bond", 90, Process, FirstBonder, SecondBonder) with { Recipe = "BOND-7", Spread = 10, FailRate = 5, Materials = [new("Gold wire", "WIRE-{number:0000}", 20)] },
                    Step("Store", 20, null, Tester),
                    Step("Test", 40, Inspect, Tester),
                ],
            },
        ],
        Plan = new() { ReleaseSeconds = 60, MostLots = 8, HotRate = 10, MoveSeconds = 5, Seed = 7 },
    };

    /// <summary>Gives it with a number of lots after which it is done.</summary>
    public static SimulationProject For(int lots) => Project with { Plan = Project.Plan with { Lots = lots } };

    private static Operation Step(string name, decimal seconds, Id<Scenario>? scenario, params ValueList<Id<Endpoint>> machines) => new()
    {
        Name = name,
        Seconds = seconds,
        Machines = machines,
        Scenario = scenario,
        Preparation = scenario is null ? null : MakeReady,
    };

    private static Endpoint Machine(Id<Endpoint> id, string name) => new()
    {
        Id = id,
        Name = name,
        Role = EndpointRole.Equipment,
        Definition = new EquipmentDefinition
        {
            Model = "FAB",
            Revision = "1.0",
            Variables =
            [
                new() { Id = 2001, Name = "LotId", Kind = VariableKind.Data, Format = ItemFormat.Ascii },
                new() { Id = 2002, Name = "GoodUnits", Kind = VariableKind.Data, Format = ItemFormat.U4 },
            ],
            Events = [new() { Id = 101, Name = "LotStarted", Variables = [2001] }, new() { Id = 102, Name = "LotCompleted", Variables = [2001, 2002] }],
            Commands = [new() { Name = "START", Parameters = [new() { Name = "LOTID", Format = ItemFormat.Ascii }, new() { Name = "PPID", Format = ItemFormat.Ascii }] }],
        },
    };

    private static Link Link(Id<Endpoint> machine) => new()
    {
        Id = new($"mes-{machine}"),
        Host = new LinkEnd { Endpoint = LotStart.Mes, DeviceId = 1, Mode = ConnectionMode.Active },
        Equipment = new LinkEnd { Endpoint = machine, DeviceId = 1, Mode = ConnectionMode.Passive },
    };

    private static ListValue Values(params (string Name, ParameterValue Value)[] values)
        => new([.. values.Select(value => (ParameterValue)new GroupValue([new("name", value.Name), new("value", value.Value)]))]);

    /// <summary>What each machine is made ready with. None of its nodes says which machine it is.</summary>
    private static Scenario Preparing() => LotStart.Draw(
        MakeReady.Value,
        [
            LotStart.Step("start", "flow.start"),
            LotStart.Step("connect", "link.connect"),
            LotStart.Step("hello", "host.establish-communications"),
            LotStart.Step("reports", "host.define-reports", new Field("reports", new ListValue([new GroupValue([new("id", 10), new("variables", new ListValue([2001, 2002]))])]))),
            LotStart.Step("events", "host.link-events", new Field("events", new ListValue([new GroupValue([new("event", 102), new("reports", new ListValue([10]))])]))),
            LotStart.Step("enable", "host.enable-events", new Field("events", new ListValue([101, 102])), new Field("enabled", true)),
        ],
        "start.next > connect.in",
        "connect.selected > hello.in",
        "hello.done > reports.in",
        "reports.done > events.in",
        "events.done > enable.in");

    private static Scenario Processing() => LotStart.Draw(
        Process.Value,
        [
            LotStart.Step("start", "flow.start"),
            LotStart.Step("send", "host.send-command", new Field("command", "START"), new Field("parameters", Values(("LOTID", new VariableValue("lot.id")), ("PPID", new VariableValue("step.recipe"))))),
            LotStart.Step("begun", "host.wait-for-event", new Field("event", 101), new Field("seconds", 30)),
            LotStart.Step("completed", "host.wait-for-event", new Field("event", 102), new Field("seconds", 600)),
            LotStart.Step("late", "check.fail", new Field("reason", "The machine says nothing")),
            LotStart.Step("commanded", "equipment.on-command", new Field("command", "START"), new Field("hcack", 4)),
            LotStart.Step("say-begun", "equipment.trigger-event", new Field("event", 101)),
            LotStart.Step("work", "flow.delay", new Field("seconds", new VariableValue("step.seconds"))),
            LotStart.Step("say-completed", "equipment.trigger-event", new Field("event", 102), new Field("values", Values(("LotId", new VariableValue("lot.id")), ("GoodUnits", new VariableValue("step.good"))))),
        ],
        "start.next > send.in",
        "send.done > begun.in",
        "begun.received > completed.in",
        "begun.timeout > late.in",
        "completed.timeout > late.in",
        "commanded.next > say-begun.in",
        "say-begun.next > work.in",
        "work.next > say-completed.in");

    /// <summary>What the tester does with a lot: it looks at each unit, and takes out every tenth or so.</summary>
    private static Scenario Inspecting() => LotStart.Draw(
        Inspect.Value,
        [
            LotStart.Step("start", "flow.start"),
            LotStart.Step("units", "lot.units"),
            LotStart.Step("scan", "lot.scan", new Field("percent", 2)),
            LotStart.Step("measure", "flow.delay", new Field("seconds", 4)),
            LotStart.Step("bad", "flow.chance", new Field("percent", 10)),
            LotStart.Step("reject", "lot.reject", new Field("reason", "Leakage at {unit.code}")),
            LotStart.Step("unread", "lot.reject", new Field("reason", "No code")),
        ],
        "start.next > units.in",
        "units.body > scan.in",
        "scan.read > measure.in",
        "scan.unreadable > unread.in",
        "measure.next > bad.in",
        "bad.yes > reject.in");
}
