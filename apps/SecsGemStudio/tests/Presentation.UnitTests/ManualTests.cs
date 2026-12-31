// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text.RegularExpressions;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Domain.Validation;
using Barbatos.SecsGemStudio.Manual;
using Barbatos.SecsGemStudio.Presentation.Agents;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Guides;
using Barbatos.SecsGemStudio.Presentation.Inspector;
using Barbatos.SecsGemStudio.Presentation.Messages;
using Barbatos.SecsGemStudio.Presentation.Projects;
using Barbatos.SecsGemStudio.Presentation.Samples;
using Barbatos.SecsGemStudio.Tests;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>What the manual says, held against the window that it speaks of.</summary>
public sealed partial class ManualTests
{
    public static TheoryData<string> Cultures => [.. PresentationServiceCollectionExtensions.Cultures];

    /// <summary>What one of them has, the other has at the same place: headings, tables, steps, links, and every number and message.</summary>
    [Fact(Timeout = 15_000)]
    public void BothLanguagesSayTheSame()
    {
        Assert.Equal(["en-US", "vi-VN"], Directory.EnumerateDirectories(Docs).Select(Path.GetFileName).Order(StringComparer.Ordinal));

        foreach (var culture in PresentationServiceCollectionExtensions.Cultures)
        {
            Assert.Equal(ManualPages.Order.Order(StringComparer.Ordinal), Directory.EnumerateFiles(Path.Combine(Docs, culture), "*.md").Select(Path.GetFileNameWithoutExtension).Order(StringComparer.Ordinal));
        }

        foreach (var page in ManualPages.Order)
        {
            var (english, vietnamese) = (Text("en-US", page), Text("vi-VN", page));
            Assert.Equal($"{page}\n{Shape(english)}", $"{page}\n{Shape(vietnamese)}");
            Assert.Equal($"{page}: {Facts(english)}", $"{page}: {Facts(vietnamese)}");
        }

        static string Shape(string text) => string.Join('\n', text.Split('\n').Select(line => Begin().Match(line) switch
        {
            { Success: false } => null,
            { Value: "|" } => $"| {line.Count(letter => letter == '|')}",
            var begin => begin.Value,
        }).Where(line => line is not null));

        static string Facts(string text) => string.Join(' ', Fact().Matches(text).Select(match => match.Value).Distinct().Order(StringComparer.Ordinal));
    }

    /// <summary>Whoever is told to press something finds it under that name.</summary>
    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Cultures))]
    public void WhatIsBoldIsOnTheWindow(string culture)
    {
        var texts = TextTests.Read(culture);
        var words = texts.Where(text => !text.Key.StartsWith("guide.", StringComparison.Ordinal)).Select(text => text.Value).Concat(StudioSamples.All.Select(sample => texts[sample.Title])).ToHashSet(StringComparer.Ordinal);

        // A button of the window that has a sign and not a word.
        words.Add("?");

        // What ends like a sentence is one that is not to be missed, and nothing to press.
        var used = ManualPages.Order
            .SelectMany(page => Bold().Matches(Text(culture, page)).Select(match => (Page: page, Word: Space().Replace(match.Groups[1].Value, " "))))
            .Where(use => !use.Word.EndsWith('.'))
            .ToList();

        Assert.True(used.Count > 100, $"{used.Count}");
        Assert.Empty(used.Where(use => !words.Contains(use.Word)).Select(use => $"{use.Page}: {use.Word}").Distinct());
    }

    /// <summary>A page that leads nowhere is worse than none, and one that needs a network is empty in a factory.</summary>
    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Cultures))]
    public void EveryLinkLeadsSomewhere(string culture)
    {
        using var folder = new TemporaryFolder();
        ManualPages.Make(Path.Combine(Docs, culture), folder.Path);
        var (files, followed) = (folder.Files.ToHashSet(StringComparer.Ordinal), 0);

        foreach (var file in files.Where(file => file.EndsWith(".html", StringComparison.Ordinal)))
        {
            var page = File.ReadAllText(folder[file]);
            Assert.DoesNotContain("<script", page, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("**", page, StringComparison.Ordinal);

            foreach (Match link in Reference().Matches(page))
            {
                // A place in the page itself, a page, or a place in a page.
                var parts = System.Net.WebUtility.HtmlDecode(link.Groups[1].Value).Split('#');
                var target = parts[0].Length == 0 ? file : Path.GetRelativePath(folder.Path, Path.GetFullPath(Path.Combine(folder.Path, Path.GetDirectoryName(file)!, parts[0]))).Replace('\\', '/');
                Assert.True(files.Contains(target), $"{file} leads to {target}, which is not there.");

                if (parts.Length > 1)
                {
                    Assert.True(File.ReadAllText(folder[target]).Contains($" id=\"{Uri.UnescapeDataString(parts[1])}\"", StringComparison.Ordinal), $"{file} leads to {link.Groups[1].Value}, and nothing has that name.");
                }

                followed++;
            }
        }

        Assert.True(followed > 400, $"{followed}");
    }

    /// <summary>A picture opens in its full size, and says what is on it to whoever does not see it. None is there that no page shows.</summary>
    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Cultures))]
    public void EveryPictureIsShownAndSaysWhatItShows(string culture)
    {
        using var folder = new TemporaryFolder();
        ManualPages.Make(Path.Combine(Docs, culture), folder.Path);
        var pages = folder.Files.Where(file => file.EndsWith(".html", StringComparison.Ordinal)).Select(file => File.ReadAllText(folder[file])).ToList();
        var shown = pages.SelectMany(page => Picture().Matches(page)).Select(match => match.Groups[1].Value).ToList();

        Assert.Equal(Directory.EnumerateFiles(Path.Combine(Docs, culture), "*.png").Select(Path.GetFileName).Order(StringComparer.Ordinal), shown.Order(StringComparer.Ordinal));
        Assert.Equal(pages.Sum(page => page.Split("<img").Length - 1), shown.Count);
        Assert.NotEmpty(shown);
    }

    /// <summary>Every code that Studio can show is explained, none that it cannot show is, and pressing it leads to its page.</summary>
    [Theory(Timeout = 15_000)]
    [MemberData(nameof(Cultures))]
    public void EveryCodeIsExplained(string culture)
    {
        var parts = CodeHeading().Split(Text(culture, ManualPages.Codes));
        var explained = Enumerable.Range(0, parts.Length / 2).ToDictionary(index => parts[(index * 2) + 1], index => parts[(index * 2) + 2].Trim(), StringComparer.Ordinal);
        Assert.Equal(IssueKinds.All.Select(kind => kind.Code).Order(StringComparer.Ordinal), explained.Keys.Order(StringComparer.Ordinal));

        using var folder = new TemporaryFolder();
        ManualPages.Make(Path.Combine(Docs, culture), folder.Path);

        Assert.All(IssueKinds.All, kind =>
        {
            Assert.NotEmpty(explained[kind.Code]);
            Assert.Equal(kind.Severity == IssueSeverity.Warning, explained[kind.Code].StartsWith('*') && !explained[kind.Code].StartsWith("**", StringComparison.Ordinal));
            Assert.True(File.Exists(folder[$"codes/{kind.Code}.html"]), kind.Code);
        });
    }

    /// <summary>What the pages say that will be seen is what is there.</summary>
    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Cultures))]
    public Task WhatItSaysWillBeSeenIs(string culture) => Desk.EmptyAsync(
        async desk =>
        {
            Assert.Contains($" {desk.Get<MessagesViewModel>().Rows.Count} ", Text(culture, "window"), StringComparison.Ordinal);

            // The messages of the first lot, in their order.
            await desk.Shell.OpenSampleCommand.ExecuteAsync(null);
            desk.Run.StartCommand.Execute(null);
            await desk.FinishAsync();
            Assert.True(desk.Run.HasPassed);
            Assert.Equal(
                desk.Trace.Rows.Select(row => row.Name).Where(name => MessageName().IsMatch(name)).Distinct(),
                Text(culture, "first-lot").Split('\n').Where(line => line.StartsWith("| S", StringComparison.Ordinal)).SelectMany(line => MessageName().Matches(line.Split('|')[1])).Select(match => match.Value));

            // The keys that the window listens to, and those of the canvas.
            var listens = new[] { Path.Combine("App", "MainWindow.xaml.cs"), Path.Combine("Presentation.Graph", "GraphView.xaml") }
                .SelectMany(file => PressedKey().Matches(File.ReadAllText(Path.Combine(TextTests.Folder(), "src", file))))
                .Select(match => match.Groups[1].Value);
            var written = WrittenKey().Matches(Text(culture, "window")).Select(match => match.Value);
            Assert.Equal(listens.Distinct().Order(StringComparer.Ordinal), written.Distinct().Order(StringComparer.Ordinal));

            // The command for an agent, but for the folder.
            Assert.Contains(
                SomeFolder().Replace(desk.Get<AgentsViewModel>().Command, string.Empty),
                Text(culture, "agent").Split('\n').Select(line => SomeFolder().Replace(line, string.Empty)));
        },
        culture);

    /// <summary>F1 and a code open the manual in the language of the window.</summary>
    [Fact(Timeout = 15_000)]
    public Task ItOpensInTheLanguageOfTheWindow() => Desk.EmptyAsync(async desk =>
    {
        desk.Get<HelpViewModel>().ShowManualCommand.Execute(null);
        await desk.Shell.NewCommand.ExecuteAsync(null);
        desk.Shell.Language = desk.Shell.Languages.Single(choice => choice.Name == "Tiếng Việt");
        desk.Graph.AddNext(desk.Type("host.wait-for-event"));

        await Desk.UntilAsync(() => desk.Issues.Rows.Count > 0);
        var row = desk.Issues.Rows[0];
        desk.Issues.ExplainCommand.Execute(row);
        Assert.Equal([("en-US", "index"), ("vi-VN", $"codes/{row.Code}")], desk.Help.Pages);
        Assert.Null(desk.Notice.Text);

        desk.Help.HasBrowser = false;
        desk.Get<HelpViewModel>().ShowManualCommand.Execute(null);
        Assert.Contains("SecsGemStudio.exe", desk.Notice.Text, StringComparison.Ordinal);
    });

    /// <summary>Does what the page "Draw your own" says, from an empty project to a scenario that passes, and to the one that does not.</summary>
    [Fact(Timeout = 30_000)]
    public Task WhatIsDrawnInItRuns() => Desk.EmptyAsync(async desk =>
    {
        await desk.Shell.NewCommand.ExecuteAsync(null);
        desk.Tree.AddMachineCommand.Execute(null);

        // The host.
        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [new("start")]));
        Add("link.connect");
        Add("host.establish-communications");
        Add("host.enable-events");
        Add("host.send-command");
        Field<SuggestParameterViewModel>("command").Selected = Field<SuggestParameterViewModel>("command").Options.Single(option => option.Text.Contains("START", StringComparison.Ordinal));
        var wait = Add("host.wait-for-event");
        Field<SuggestParameterViewModel>("event").Selected = Field<SuggestParameterViewModel>("event").Options.Single(option => option.Text.Contains("102", StringComparison.Ordinal));
        Add("check.pass");

        // The machine.
        desk.Selection.Select(null);
        Add("equipment.on-command");
        Field<SuggestParameterViewModel>("command").Selected = Field<SuggestParameterViewModel>("command").Options.Single(option => option.Text.Contains("START", StringComparison.Ordinal));
        Add("flow.delay");
        Field<TextParameterViewModel>("seconds").Text = "3";
        var happened = Add("equipment.trigger-event");
        Field<SuggestParameterViewModel>("event").Selected = Field<SuggestParameterViewModel>("event").Options.Single(option => option.Text.Contains("102", StringComparison.Ordinal));

        await RunAsync();
        Assert.True(desk.Run.HasPassed, desk.Run.Status);

        // What Studio says of it is what the page says that it does.
        Assert.Equal(IssueKinds.NoTimeout.Code, Assert.Single(desk.Project.State!.Issues).Code);
        desk.Graph.EndLineCommand.Execute((wait.Outputs.Single(port => port.Definition.Name == "timeout"), (object?)null));
        desk.Graph.Add(desk.Graph.QuickSearch.Items.Single(item => item.Type.Key == "check.fail").Type, new CanvasPoint(900, 300), desk.Graph.WaitingPort);
        Field<TextParameterViewModel>("reason").Text = "ProcessEnd never came";
        Assert.Empty(desk.Project.State!.Issues);

        // The machine keeps quiet.
        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [happened.Id]));
        Assert.IsType<NodePage>(desk.Inspector.Page).IsDisabled = true;
        await RunAsync();
        Assert.False(desk.Run.HasPassed);
        Assert.Contains("ProcessEnd never came", desk.Trace.Rows[^1].Text, StringComparison.Ordinal);

        async Task RunAsync()
        {
            desk.Run.StartCommand.Execute(null);
            Assert.True(desk.Run.IsRunning, desk.Notice.Text);
            await desk.FinishAsync();
        }

        NodeViewModel Add(string type)
        {
            var before = desk.Graph.Nodes.Count;
            desk.Graph.AddNext(desk.Type(type));
            Assert.Equal(before + 1, desk.Graph.Nodes.Count);
            return desk.Graph.Nodes.Single(node => node.IsSelected);
        }

        T Field<T>(string name)
            where T : ParameterViewModel
            => Assert.IsType<T>(Assert.IsType<NodePage>(desk.Inspector.Page).Parameters.Single(parameter => parameter.Definition.Name == name));
    });

    private static string Docs => Path.Combine(TextTests.Folder(), "docs");

    private static string Text(string culture, string page) => File.ReadAllText(Path.Combine(Docs, culture, $"{page}.md")).ReplaceLineEndings("\n");

    /// <summary>What a line begins with if it is more than a line of a paragraph.</summary>
    [GeneratedRegex(@"^(#+ |\| ?|- |\d+\. |> |```\w*|!\[)")]
    private static partial Regex Begin();

    /// <summary>A number, a message or a name with a number in it, and the page or the picture that a link leads to.</summary>
    [GeneratedRegex(@"[A-Z]*\d+(?:[.,:]?\d+)*[A-Z]?\d*|(?<=\]\()[^)#]+")]
    private static partial Regex Fact();

    [GeneratedRegex(@"\*\*(.+?)\*\*", RegexOptions.Singleline)]
    private static partial Regex Bold();

    // Which folder it is differs from one computer to another, and what it is asked for does not.
    [GeneratedRegex(@"(?<="")[^""]*?[\\/](?=SecsGemStudio\.Bridge)")]
    private static partial Regex SomeFolder();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();

    [GeneratedRegex(@"(?:href|src|url)=""?([^"">]+)")]
    private static partial Regex Reference();

    [GeneratedRegex(@"<a href=""([^""]+)""><img src=""\1"" alt=""[^""]+"" /></a>")]
    private static partial Regex Picture();

    [GeneratedRegex(@"^### (\w+)$", RegexOptions.Multiline)]
    private static partial Regex CodeHeading();

    [GeneratedRegex(@"^S\d+F\d+$|(?<=\W)S\d+F\d+(?=\W)")]
    private static partial Regex MessageName();

    [GeneratedRegex(@"\bKey(?:\.|="")(F\d+)\b")]
    private static partial Regex PressedKey();

    [GeneratedRegex(@"\bF\d+\b")]
    private static partial Regex WrittenKey();
}
