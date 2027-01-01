// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text.RegularExpressions;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Presentation.Samples;
using Barbatos.SecsGemStudio.Presentation.Texts;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>The project that somebody sees first. It has to be right in every language.</summary>
public sealed partial class SampleTests
{
    [GeneratedRegex("LOT-[0-9]+")]
    private static partial Regex Lot();

    public static TheoryData<string> Cultures => [.. PresentationServiceCollectionExtensions.Cultures];

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Cultures))]
    public Task ItRunsAndPasses(string culture) => Desk.EmptyAsync(
        async desk =>
        {
            await desk.Shell.OpenSampleCommand.ExecuteAsync(null);
            await Desk.UntilAsync(() => desk.Project.State is not null);
            Assert.Empty(desk.Project.State!.Issues);

            desk.Run.StartCommand.Execute(null);
            Assert.True(desk.Run.IsRunning, desk.Notice.Text);
            await desk.FinishAsync();

            Assert.True(desk.Run.HasPassed, string.Join('\n', desk.Trace.Rows.Select(row => $"{row.Time} {row.From} {row.Name} {row.Text}")));
            Assert.Equal(desk.Texts["run.Passed"], desk.Run.Status);
            Assert.DoesNotContain(desk.Trace.Rows, row => row.Kind == TraceKind.Issue);
            string[] ofALot = ["S2F41", "S6F12", "S6F12"];
            string[] byTheMachine = ["S2F42", "S6F11", "S6F11"];
            Assert.Equal(["S1F13", "S1F17", "S2F33", "S2F35", "S2F37", .. ofALot, .. ofALot, .. ofALot], Said(fromHost: true).Where(name => name != "S1F14"));
            Assert.Equal(
                ["S1F18", "S2F34", "S2F36", "S2F38", .. byTheMachine, .. byTheMachine, .. byTheMachine],
                Said(fromHost: false).Where(name => !name.StartsWith("S1F1", StringComparison.Ordinal) || name == "S1F18"));

            // Each start is for the next lot, and the link is prepared once for all of them.
            Assert.Equal(["LOT-001", "LOT-002", "LOT-003"], desk.Trace.Rows.Where(row => row.Name == "S2F41").ToList().Select(LotOf));

            IEnumerable<string> Said(bool fromHost) => desk.Trace.Rows.Where(row => row.Kind == TraceKind.Message && row.IsFromHost == fromHost).Select(row => row.Name);

            string LotOf(TraceRow row)
            {
                desk.Trace.Selected = row;
                return Lot().Match(desk.Trace.Detail).Value;
            }
        },
        culture);

    /// <summary>A lot through two machines. The alarm is what the second one waits with, so without the answer to it nothing ends.</summary>
    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Cultures))]
    public Task TheLotGoesThroughBothMachines(string culture) => Desk.EmptyAsync(
        async desk =>
        {
            desk.Session.New(TwoMachinesSample.Make(desk.Texts));
            await PassAsync(desk, "line");

            string[] said = [.. desk.Trace.Rows.Where(row => row.Name is "S2F41" or "S6F11" or "S5F1" or "S1F3").Select(row => $"{row.Name} {row.From}")];
            Assert.Equal(["S2F41 MES", "S6F11 DEPO-01", "S2F41 MES", "S5F1 ETCH-01", "S5F1 ETCH-01", "S2F41 MES", "S6F11 ETCH-01", "S1F3 MES"], said);
        },
        culture);

    /// <summary>Its comment says so, and whoever tries it has to see that.</summary>
    [Fact(Timeout = 30_000)]
    public Task TheLotDoesNotEndWithoutTheAnswerToTheAlarm() => Desk.EmptyAsync(async desk =>
    {
        desk.Session.New(TwoMachinesSample.Make(desk.Texts));
        desk.Project.Apply("edit.disable", new ChangeNode(desk.Scenario.Id, desk.Scenario.Nodes.Single(node => node.Id.Value == "resume") with { IsDisabled = true }));

        desk.Run.StartCommand.Execute(null);
        await desk.FinishAsync();

        Assert.False(desk.Run.HasPassed);
        Assert.EndsWith("was not done within 60 seconds", desk.Trace.Rows[^1].Text, StringComparison.Ordinal);
    });

    /// <summary>Each of them passes, because the host does what is right for that trouble.</summary>
    [Theory(Timeout = 30_000)]
    [InlineData("1-no-answer", "en-US", "S1F13 S1F17 S2F41 S1F3")]
    [InlineData("1-no-answer", "vi-VN", "S1F13 S1F17 S2F41 S1F3")]
    [InlineData("2-spoiled", "en-US", "S1F13 S1F17 S2F41 S2F41")]
    [InlineData("2-spoiled", "vi-VN", "S1F13 S1F17 S2F41 S2F41")]
    [InlineData("3-cut", "en-US", "S1F13 S1F17 S2F41 S1F13 S1F3")]
    [InlineData("3-cut", "vi-VN", "S1F13 S1F17 S2F41 S1F13 S1F3")]
    public Task TheHostDoesWhatIsRightForEachTrouble(string scenario, string culture, string asked) => Desk.EmptyAsync(
        async desk =>
        {
            desk.Session.New(TroubleSample.Make(desk.Texts));
            desk.Selection.Select(new SelectedScenario(new(scenario)));
            await PassAsync(desk, scenario);

            var said = desk.Trace.Rows.Where(row => row.Kind == TraceKind.Message && row.IsFromHost == true && row.Name is "S1F13" or "S1F17" or "S2F41" or "S1F3");
            Assert.Equal(asked, string.Join(' ', said.Where(row => row.IsFromHost == true).Select(row => row.Name)));
            Assert.Single(desk.Trace.Rows, row => row.Kind == TraceKind.Fault);
        },
        culture);

    [Fact(Timeout = 15_000)]
    public Task ItSaysNothingInAnotherLanguage() => Desk.EmptyAsync(
        desk =>
        {
            var texts = desk.Texts;
            var vietnamese = LotStartSample.Make(texts);
            texts.Culture = new("en-US");
            var english = LotStartSample.Make(texts);

            // The same drawing with other words: steps, lines and values that are none.
            Assert.Equal(english.Scenarios[0].Edges, vietnamese.Scenarios[0].Edges);
            Assert.Equal(english.Scenarios[0].Nodes.Select(node => (node.Id, node.Type, node.Position)), vietnamese.Scenarios[0].Nodes.Select(node => (node.Id, node.Type, node.Position)));
            Assert.Contains($"“{texts.TitleOf(english.Scenarios[0].FindNode(new("commanded"))!)}”", english.Scenarios[0].Notes.Single().Text, StringComparison.Ordinal);
            texts.Culture = new("vi-VN");
            Assert.Contains($"“{texts.TitleOf(vietnamese.Scenarios[0].FindNode(new("commanded"))!)}”", vietnamese.Scenarios[0].Notes.Single().Text, StringComparison.Ordinal);
            Assert.All(
                english.Scenarios[0].Nodes.Zip(vietnamese.Scenarios[0].Nodes).Where(pair => pair.First.Comment.Length > 0),
                pair => Assert.NotEqual(pair.First.Comment, pair.Second.Comment));
            return Task.CompletedTask;
        },
        "vi-VN");

    /// <summary>The ways that somebody will try next: the machine that refuses, and the alarm.</summary>
    [Fact(Timeout = 30_000)]
    public Task ItFailsWhenTheMachineRefuses() => Desk.SampleAsync(async desk =>
    {
        // A note on the canvas says how: which step, and what to write there.
        Assert.Contains($"“{desk.Node("commanded").Title}”", desk.Scenario.Notes.Single().Text, StringComparison.Ordinal);

        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [new("commanded")]));
        var page = Assert.IsType<Inspector.NodePage>(desk.Inspector.Page);
        Assert.IsType<Inspector.TextParameterViewModel>(page.Parameters.Single(parameter => parameter.Definition.Name == "hcack")).Text = "2";

        desk.Run.StartCommand.Execute(null);
        await desk.FinishAsync();

        Assert.False(desk.Run.HasPassed);
        Assert.Contains(desk.Trace.Rows, row => row.Kind == TraceKind.Log && row.Text.Contains('2', StringComparison.Ordinal));
        Assert.EndsWith("The machine refused START", desk.Trace.Rows[^1].Text, StringComparison.Ordinal);
    });

    /// <summary>What Studio measures a computer with: all machines answer, and there are as many messages as can be shown.</summary>
    [Fact(Timeout = 30_000)]
    public Task TheLargeOneFillsTheFloor() => Desk.EmptyAsync(async desk =>
    {
        desk.Session.New(LargeFactorySample.Make(50));
        Assert.DoesNotContain(desk.Project.State!.Issues, issue => issue.Severity == IssueSeverity.Error);

        desk.Run.StartCommand.Execute(null);
        Assert.True(desk.Run.IsRunning, desk.Notice.Text);
        await desk.PassAsync(() =>
        {
            desk.Floor.Advance(TimeSpan.FromMilliseconds(10));
            return desk.Floor.Packets.Count == desk.Floor.MostPackets;
        });

        desk.Run.StopCommand.Execute(null);
        await desk.FinishAsync();
        Assert.Equal(128, desk.Floor.MostPackets);
    });

    private static async Task PassAsync(Desk desk, string scenario)
    {
        await Desk.UntilAsync(() => desk.Project.State is not null && desk.Graph.Scenario?.Id.Value == scenario);
        Assert.Empty(desk.Project.State!.Issues);

        desk.Run.StartCommand.Execute(null);
        Assert.True(desk.Run.IsRunning, desk.Notice.Text);
        await desk.FinishAsync();

        Assert.True(desk.Run.HasPassed, string.Join('\n', desk.Trace.Rows.Select(row => $"{row.Time} {row.From} {row.Name} {row.Text}")));
    }
}
