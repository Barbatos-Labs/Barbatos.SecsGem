// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Presentation.Samples;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>The project that somebody sees first. It has to be right in every language.</summary>
public sealed class SampleTests
{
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
            Assert.Equal(["S1F13", "S1F17", "S2F33", "S2F35", "S2F37", "S2F41", "S6F12", "S6F12"], Said(fromHost: true).Where(name => name != "S1F14"));
            Assert.Equal(["S1F18", "S2F34", "S2F36", "S2F38", "S2F42", "S6F11", "S6F11"], Said(fromHost: false).Where(name => !name.StartsWith("S1F1", StringComparison.Ordinal) || name == "S1F18"));

            IEnumerable<string> Said(bool fromHost) => desk.Trace.Rows.Where(row => row.Kind == TraceKind.Message && row.IsFromHost == fromHost).Select(row => row.Name);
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
        await Desk.UntilAsync(() =>
        {
            desk.Time.Advance(TimeSpan.FromMilliseconds(10));
            desk.Floor.Advance(TimeSpan.FromMilliseconds(10));
            return desk.Floor.Packets.Count == desk.Floor.MostPackets;
        });

        desk.Run.StopCommand.Execute(null);
        await desk.FinishAsync();
        Assert.Equal(128, desk.Floor.MostPackets);
    });
}
