// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text.RegularExpressions;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Presentation.Guides;
using Barbatos.SecsGemStudio.Presentation.Inspector;
using Barbatos.SecsGemStudio.Presentation.Running;
using Barbatos.SecsGemStudio.Presentation.Samples;
using Barbatos.SecsGemStudio.Simulation;
using Barbatos.SecsGemStudio.Tests;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>Does what the guides say, word for word, because nobody is there to help whoever gets stuck in one.</summary>
public sealed partial class GuideTests
{
    public static TheoryData<string> Cultures => [.. PresentationServiceCollectionExtensions.Cultures];

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Cultures))]
    public Task TheFirstCanBeFollowedToItsEnd(string culture) => Desk.EmptyAsync(
        async desk =>
        {
            var follow = await Follower.OpenAsync(desk, "lot-start");
            using var folder = new TemporaryFolder();

            follow.Reads("look");
            await follow.DoesAsync("run", () => follow.RunAsync());
            await follow.DoesAsync("read", () => follow.Clicks(row => row.Name == "S6F11"));
            await follow.DoesAsync("single", async () =>
            {
                desk.Run.StepCommand.Execute(null);
                await Desk.UntilAsync(() => desk.Run.IsPaused);
            });

            // As somebody does who has seen enough of it.
            desk.Run.PauseCommand.Execute(null);
            await desk.FinishAsync();

            // One that fails for another reason, or passes, is not the refusal that was asked for.
            desk.Guide.ShowCommand.Execute(null);
            follow.Field<TextParameterViewModel>("hcack").Text = "2";
            Assert.False(desk.Guide.IsDone);
            desk.Shell.UndoCommand.Execute(null);

            await follow.DoesAsync("refuse", async () =>
            {
                follow.Field<TextParameterViewModel>("hcack").Text = "2";
                await follow.RunAsync();
            });
            await follow.DoesAsync("undo", async () =>
            {
                desk.Shell.UndoCommand.Execute(null);
                await follow.RunAsync();
            });
            await follow.DoesAsync("draw", async () =>
            {
                var from = desk.Graph.Nodes.Single(node => node.IsSelected);
                Assert.Equal("say-started", from.Id.Value);
                var next = from.Outputs.Single();
                var behind = desk.Graph.Edges.Single(edge => edge.Source == next).Target;
                Assert.Equal("flow.delay", behind.Node.Model.Type);

                desk.Graph.EndLineCommand.Execute((next, (object?)null));
                var wanted = desk.Graph.QuickSearch.Items.Single(item => item.Type.Key == "equipment.set-alarm").Type;
                var alarm = desk.Graph.Answer(wanted, new CanvasPoint(500, 1100))!;
                Assert.Equal("9000", $"{follow.Field<SuggestParameterViewModel>("alarm").Options.Single().Value}");
                follow.Field<SuggestParameterViewModel>("alarm").Selected = follow.Field<SuggestParameterViewModel>("alarm").Options.Single();
                desk.Graph.EndLineCommand.Execute(((object)alarm.Outputs.Single(), (object)behind));

                Assert.Empty(desk.Project.State!.Issues);
                await follow.RunAsync();
                Assert.True(desk.Run.HasPassed);

                // What the guide says will be seen.
                Assert.Contains(desk.Trace.Rows, row => row.Name == "S5F1" && row.IsFromHost == false);
                Assert.Contains(desk.Trace.Rows.Where(row => row.Name == "S2F41"), row => { desk.Trace.Selected = row; return desk.Trace.Detail.Contains("STOP", StringComparison.Ordinal); });
            });
            await follow.DoesAsync("customer", async () =>
            {
                desk.Customers.Shown = desk.Customers.Choices.Single(choice => choice.Name == desk.Texts["sample.customer-b"]);
                await follow.RunAsync();
                desk.Trace.Selected = desk.Trace.Rows.First(row => row.Name == "S2F41");
                Assert.Contains("PP-START", desk.Trace.Detail, StringComparison.Ordinal);
                Assert.Contains(desk.Project.Project!.Endpoints.SelectMany(endpoint => endpoint.Definition.Events), happened => happened is { Id: 30021, Name: "ProcessStart" });
            });
            await follow.DoesAsync("save", () =>
            {
                desk.Dialogs.Save = folder.Path;
                return desk.Shell.SaveCommand.ExecuteAsync(null);
            });

            follow.IsOver();
        },
        culture);

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Cultures))]
    public Task TheSecondCanBeFollowedToItsEnd(string culture) => Desk.EmptyAsync(
        async desk =>
        {
            var follow = await Follower.OpenAsync(desk, "two-machines");

            follow.Reads("look");
            await follow.DoesAsync("run", () => follow.RunAsync());
            Assert.Equal(2, desk.Trace.Rows.Count(row => row.Name == "S5F1"));
            await follow.DoesAsync("alarm", () => follow.Clicks(row => row.Name == "S5F1"));
            follow.Reads("answer");
            await follow.DoesAsync("silent", async () =>
            {
                Assert.IsType<NodePage>(desk.Inspector.Page).IsDisabled = true;
                desk.Run.Speed = desk.Run.Speeds.Single(choice => choice.Text == "20×");
                await follow.RunAsync();
                Assert.Contains("60", desk.Trace.Rows[^1].Text, StringComparison.Ordinal);
            });
            await follow.DoesAsync("lot", async () =>
            {
                desk.Shell.UndoCommand.Execute(null);
                var lot = Assert.IsType<ScenarioPage>(desk.Inspector.Page).Variables.Single();
                Assert.Equal("LOT-001", lot.Value);
                lot.Value = "LOT-777";
                await follow.RunAsync();
                Assert.Equal(2, desk.Trace.Rows.Where(row => row.Name == "S2F41").Count(row => { desk.Trace.Selected = row; return desk.Trace.Detail.Contains("LOT-777", StringComparison.Ordinal); }));
            });
            follow.Reads("next");

            follow.IsOver();
        },
        culture);

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Cultures))]
    public Task TheThirdCanBeFollowedToItsEnd(string culture) => Desk.EmptyAsync(
        async desk =>
        {
            var follow = await Follower.OpenAsync(desk, "trouble");
            Assert.Equal(4, desk.Tree.Scenarios.Count);
            Assert.StartsWith("1. ", desk.Tree.Scenarios[0].Name, StringComparison.Ordinal);
            Assert.Equal(desk.Tree.Scenarios[0].Name, desk.Scenario.Name);

            follow.Reads("look");
            await follow.DoesAsync("no-answer", () => follow.RunAsync());
            await follow.DoesAsync("fault", () => follow.Clicks(row => row.Text == desk.Texts["trace.fault.Lost"]));
            await follow.DoesAsync("spoiled", () => follow.RunAsync());
            Assert.Contains(desk.Trace.Rows, row => row.Name == "S9F7");
            await follow.DoesAsync("cut", () => follow.RunAsync());
            await follow.DoesAsync("timer", async () =>
            {
                var timer = Assert.IsType<LinkPage>(desk.Inspector.Page).Timers.Single(field => field.Name == "T3");
                Assert.Equal("10", timer.Text);
                timer.Text = "6";
                desk.Selection.Select(new SelectedScenario(desk.Project.Project!.Scenarios[0].Id));
                await follow.RunAsync();
            });
            follow.Reads("own");

            follow.IsOver();
        },
        culture);

    /// <summary>What was run before does not count for what is asked for now.</summary>
    [Fact(Timeout = 30_000)]
    public Task ARunOfSomethingElseIsNotWhatWasAskedFor() => Desk.EmptyAsync(async desk =>
    {
        var follow = await Follower.OpenAsync(desk, "trouble");
        desk.Selection.Select(new SelectedScenario(new("2-spoiled")));
        await follow.RunAsync();
        follow.Reads("look");
        Assert.Equal("The answer never comes", desk.Guide.Heading);
        Assert.False(desk.Guide.IsDone);

        // With a timer changed since, what ran is no longer what is there.
        desk.Selection.Select(new SelectedScenario(new("1-no-answer")));
        await follow.RunAsync();
        Assert.True(desk.Guide.IsDone, desk.Run.Status);

        while (!desk.Guide.Heading.Equals("Change a timer", StringComparison.Ordinal))
        {
            desk.Guide.NextCommand.Execute(null);
        }

        desk.Guide.ShowCommand.Execute(null);
        Assert.IsType<LinkPage>(desk.Inspector.Page).Timers.Single(field => field.Name == "T3").Text = "6";
        Assert.False(desk.Guide.IsDone);
    });

    /// <summary>Whoever goes back sees what was done, though the project is another one by now.</summary>
    [Fact(Timeout = 30_000)]
    public Task WhatWasDoneStaysDone() => Desk.EmptyAsync(async desk =>
    {
        var follow = await Follower.OpenAsync(desk, "lot-start");
        desk.Guide.NextCommand.Execute(null);
        await follow.RunAsync();
        Assert.True(desk.Guide.IsDone, string.Join('\n', desk.Trace.Rows.Select(row => $"{row.Time} {row.From} {row.Name} {row.Text}")));

        desk.Run.StartCommand.Execute(null);
        await Desk.UntilAsync(() => desk.Run.IsRunning);
        Assert.True(desk.Guide.IsDone);

        desk.Guide.NextCommand.Execute(null);
        Assert.False(desk.Guide.IsDone);
        desk.Guide.BackCommand.Execute(null);
        Assert.True(desk.Guide.IsDone);
        desk.Guide.BackCommand.Execute(null);
        Assert.False(desk.Guide.BackCommand.CanExecute(null));
        await desk.FinishAsync();
    });

    /// <summary>It is about one project, and has nothing to say about another.</summary>
    [Fact(Timeout = 15_000)]
    public Task ItGoesWithItsProject() => Desk.EmptyAsync(async desk =>
    {
        Assert.False(desk.Guide.IsOpen);
        Assert.False(desk.Guide.CanReturn);
        await Follower.OpenAsync(desk, "lot-start");

        desk.Guide.CloseCommand.Execute(null);
        Assert.False(desk.Guide.IsOpen);
        Assert.True(desk.Guide.CanReturn);
        desk.Guide.ReturnCommand.Execute(null);
        Assert.True(desk.Guide.IsOpen);

        await desk.Shell.NewCommand.ExecuteAsync(null);
        await Desk.UntilAsync(() => !desk.Guide.IsOpen);
        Assert.False(desk.Guide.CanReturn);

        // The next one begins at its beginning with nothing done, and is seen though the last was put away.
        var follow = await Follower.OpenAsync(desk, "lot-start");
        desk.Guide.NextCommand.Execute(null);
        await follow.RunAsync();
        Assert.True(desk.Guide.IsDone);
        desk.Guide.CloseCommand.Execute(null);

        await Follower.OpenAsync(desk, "trouble");
        Assert.Equal("Four scenarios", desk.Guide.Heading);
        Assert.Equal("1 of 7", desk.Guide.Place);
        desk.Guide.NextCommand.Execute(null);
        Assert.False(desk.Guide.IsDone);
    });

    [Fact(Timeout = 15_000)]
    public Task ItSpeaksTheLanguageOfTheWindow() => Desk.EmptyAsync(async desk =>
    {
        await Follower.OpenAsync(desk, "lot-start");
        Assert.Equal("What you see", desk.Guide.Heading);
        var told = 0;
        desk.Get<HelpViewModel>().PropertyChanged += (_, e) => told += e.PropertyName == nameof(HelpViewModel.Version) ? 1 : 0;
        desk.Shell.Language = desk.Shell.Languages.Single(choice => choice.Name == "Tiếng Việt");
        Assert.Equal("Cửa sổ có những gì?", desk.Guide.Heading);
        Assert.Equal(("Phiên bản 1.2.3", 1), (desk.Get<HelpViewModel>().Version, told));
    });

    /// <summary>Everything that has a guide says what it is about, and what is bold is a word that the window really has.</summary>
    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Cultures))]
    public Task ItsWordsAreThoseOfTheWindow(string culture) => Desk.EmptyAsync(
        desk =>
        {
            var words = TextTests.Read(culture).Where(text => !text.Key.StartsWith("guide.", StringComparison.Ordinal) || text.Key == "guide.show").Select(text => text.Value).ToHashSet(StringComparer.Ordinal);
            var used = 0;

            foreach (var sample in StudioSamples.All)
            {
                Has(sample.Title);
                Has(sample.About);

                foreach (var step in sample.Guide.Steps)
                {
                    Has($"guide.{sample.Key}.{step.Key}.title");
                    var text = Has($"guide.{sample.Key}.{step.Key}.text");

                    foreach (Match bold in Bold().Matches(text))
                    {
                        Assert.Contains(bold.Groups[1].Value, words);
                        used++;
                    }

                    // Whoever is told to press it has to have it.
                    Assert.Equal(step.Page is not null || step.Shows is not null, text.Contains($"**{desk.Texts["guide.show"]}**", StringComparison.Ordinal) || !Needs(sample, step));
                }
            }

            Assert.True(used > 40, $"{used}");
            return Task.CompletedTask;

            string Has(string key)
            {
                Assert.True(desk.Texts.Find(key) is not null, key);
                return desk.Texts[key];
            }

            // A page that is only named in the text can be shown too, and does not have to be.
            static bool Needs(StudioSample sample, GuideStep step) => step.Shows is not null || step.Page is null;
        },
        culture);

    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex Bold();

    /// <summary>Somebody who goes through a guide.</summary>
    private sealed class Follower(Desk desk, Guide guide)
    {
        private int _at;

        public static async Task<Follower> OpenAsync(Desk desk, string sample)
        {
            var one = desk.Shell.Samples.Single(one => one.Key == sample);
            desk.Dialogs.Answer = SaveAnswer.Discard;
            await desk.Shell.OpenSampleCommand.ExecuteAsync(one);
            await Desk.UntilAsync(() => desk.Guide.IsOpen && desk.Guide.Title == desk.Texts[one.Title]);
            return new Follower(desk, one.Guide);
        }

        /// <summary>Is at a step that has nothing to do, and goes on.</summary>
        public void Reads(string step)
        {
            Is(step);
            Assert.False(desk.Guide.HasTask);
            Goes();
        }

        /// <summary>Has not done it, does it, and is told so.</summary>
        public async Task DoesAsync(string step, Func<Task> act)
        {
            Is(step);
            Assert.True(desk.Guide.HasTask);

            // Also for whoever has pressed it already.
            desk.Guide.ShowCommand.Execute(null);
            Assert.False(desk.Guide.IsDone, $"{step} is done before anybody has done it");
            await act();

            // What a line has done is asked for every tenth of a second, and nobody notices that it takes so long.
            var until = desk.Time.GetUtcNow() + TimeSpan.FromSeconds(5);

            if (!desk.Guide.IsDone && desk.Run.IsRunning)
            {
                await desk.PassAsync(() => desk.Guide.IsDone || desk.Time.GetUtcNow() > until);
            }

            Assert.True(desk.Guide.IsDone, $"{step} was done and is not seen: {desk.Run.Status} {desk.Notice.Text}");
            Goes();
        }

        public async Task RunAsync()
        {
            desk.Run.StartCommand.Execute(null);
            Assert.True(desk.Run.IsRunning, desk.Notice.Text);
            await desk.FinishAsync();
        }

        public Task Clicks(Func<TraceRow, bool> what)
        {
            desk.Trace.Selected = desk.Trace.Rows.First(what);
            return Task.CompletedTask;
        }

        public T Field<T>(string name)
            where T : ParameterViewModel
            => Assert.IsType<T>(Assert.IsType<NodePage>(desk.Inspector.Page).Parameters.Single(parameter => parameter.Definition.Name == name));

        public void IsOver()
        {
            Assert.Equal(guide.Steps.Count, _at);
            Assert.False(desk.Guide.IsOpen);
        }

        private void Is(string step)
        {
            Assert.Equal(step, guide.Steps[_at].Key);
            Assert.Equal(desk.Texts[$"guide.{guide.Key}.{step}.title"], desk.Guide.Heading);
            Assert.Equal((_at == 0, _at == guide.Steps.Count - 1), (desk.Guide.IsFirst, desk.Guide.IsLast));
        }

        private void Goes()
        {
            desk.Guide.NextCommand.Execute(null);
            _at++;
        }
    }
}
