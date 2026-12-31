// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Presentation.Samples;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.Guides;

/// <summary>The guides, one for each sample.</summary>
/// <remarks>
/// What they say is in the files of the languages, under "guide", the guide and the step. A step that asks for
/// something to be done finds out by itself whether it was: nobody has to say so.
/// </remarks>
internal static class StudioGuides
{
    private const string LotScenario = LotStartSample.ScenarioId;
    private const string LineScenario = TwoMachinesSample.ScenarioId;

    /// <summary>Gets the first: run, read, change, draw, and see it as a customer.</summary>
    public static Guide LotStart { get; } = new(
        "lot-start",
        new GuideStep("look"),
        new GuideStep("run") { IsDone = facts => facts.Passed(LotScenario) },
        new GuideStep("read") { Page = StudioPage.Trace, IsDone = facts => facts.Line is FrameSent { Name: "S6F11" } },
        new GuideStep("single") { IsDone = facts => facts.IsPaused },
        new GuideStep("refuse")
        {
            Page = StudioPage.Scenario,
            Shows = Step(LotScenario, "commanded"),
            IsDone = facts => facts.Failed(LotScenario) && !TakesTheLot(facts),
        },
        new GuideStep("undo") { IsDone = facts => facts.Passed(LotScenario) && facts.IsOfNow && TakesTheLot(facts) },
        new GuideStep("draw")
        {
            Page = StudioPage.Scenario,
            Shows = Step(LotScenario, "say-started"),
            IsDone = facts => facts.HasPassed is not null && facts.Run!.Trace.Read().Any(happened => happened is AlarmChanged { IsSet: true }),
        },
        new GuideStep("customer") { IsDone = facts => facts.State.Customer is not null && facts.Passed(LotScenario) && facts.IsOfNow },
        new GuideStep("save") { IsDone = facts => facts.State is { IsDirty: false, Location: not null } });

    /// <summary>Gets the second: ways beside each other, an alarm, and a variable.</summary>
    public static Guide TwoMachines { get; } = new(
        "two-machines",
        new GuideStep("look") { Page = StudioPage.Scenario },
        new GuideStep("run") { IsDone = facts => facts.Passed(LineScenario) },
        new GuideStep("alarm") { Page = StudioPage.Trace, IsDone = facts => facts.Line is FrameSent { Name: "S5F1" } },
        new GuideStep("answer") { Page = StudioPage.Scenario, Shows = Step(LineScenario, "alarm") },
        new GuideStep("silent")
        {
            Page = StudioPage.Scenario,
            Shows = Step(LineScenario, "resume"),
            IsDone = facts => facts.Failed(LineScenario) && facts.Node(LineScenario, "resume") is not { IsDisabled: false },
        },
        new GuideStep("lot")
        {
            Page = StudioPage.Scenario,
            Shows = new SelectedScenario(new(LineScenario)),
            IsDone = facts => facts.Passed(LineScenario) && facts.IsOfNow && facts.State.Project.FindScenario(new(LineScenario))?.Variables is [{ Value: not TextValue { Text: TwoMachinesSample.FirstLot } }],
        },
        new GuideStep("next") { Page = StudioPage.Project });

    /// <summary>Gets the third: what a host does when it hears nothing, when nobody could read it, and when the cable was out.</summary>
    public static Guide Trouble { get; } = new(
        "trouble",
        new GuideStep("look") { Page = StudioPage.Project },
        new GuideStep("no-answer") { Shows = new SelectedScenario(new(TroubleSample.NoAnswer)), IsDone = facts => facts.Passed(TroubleSample.NoAnswer) },
        new GuideStep("fault") { Page = StudioPage.Trace, IsDone = facts => facts.Line is FaultHappened },
        new GuideStep("spoiled") { Shows = new SelectedScenario(new(TroubleSample.Spoiled)), IsDone = facts => facts.Passed(TroubleSample.Spoiled) },
        new GuideStep("cut") { Shows = new SelectedScenario(new(TroubleSample.Cut)), IsDone = facts => facts.Passed(TroubleSample.Cut) },
        new GuideStep("timer")
        {
            Shows = new SelectedLink(new(TroubleSample.LinkId)),
            IsDone = facts => facts.Passed(TroubleSample.NoAnswer) && facts.IsOfNow && facts.State.Project.Links is [{ Timers.T3.TotalSeconds: < TroubleSample.T3 }],
        },
        new GuideStep("own") { Page = StudioPage.Steps });

    private static SelectedNodes Step(string scenario, string node) => new(new(scenario), [new(node)]);

    /// <summary>Asks whether the machine answers START with an HCACK that is a yes: 0, or 4.</summary>
    private static bool TakesTheLot(GuideFacts facts) => facts.Node(LotScenario, "commanded")?["hcack"] is NumberValue { Number: 0 or 4 };
}
