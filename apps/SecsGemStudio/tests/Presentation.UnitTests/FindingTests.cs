// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text.RegularExpressions;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Presentation.Finding;
using Barbatos.SecsGemStudio.Presentation.Machines;
using Barbatos.SecsGemStudio.Presentation.Samples;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>One field for everything, the sheet with the keys, and what keys and the manual say of each other.</summary>
public sealed partial class FindingTests
{
    [Fact(Timeout = 15_000)]
    public Task TheBestIsFirst() => Desk.SampleAsync(desk =>
    {
        // What is called so, what begins so, what has it as a word, what has it anywhere, and what only says it beside its name.
        var finder = Open(desk);
        finder.Search = "Start";
        Assert.Equal(["step: Start", "command of a machine: START", "new step: Start", "new step: Start trace", "scenario: Lot Start", "event: ProcessStart"], finder.Items.Take(6).Select(found => $"{found.What}: {found.Title}"));
        Assert.Equal(finder.Items[0], finder.Selected);
        Assert.Contains(finder.Items.Skip(6), found => found is { What: "step", Title: "Send remote command" });

        finder.Search = "lot start";
        Assert.StartsWith("Lot Start", finder.Selected!.Title, StringComparison.OrdinalIgnoreCase);
        Assert.Null(finder.Rest);

        // By a number, a message and a kind, in whatever order.
        finder.Search = "102 event";
        Assert.Equal(("event", "ProcessEnd"), (finder.Selected.What, finder.Selected.Title));
        finder.Search = "s6f11";
        Assert.Equal("message", finder.Selected.What);
        Assert.StartsWith("S6F11 ", finder.Selected.Title, StringComparison.Ordinal);
        Assert.Contains(finder.Items, found => found is { What: "step", Title: "Wait for event" });
        Assert.Contains(finder.Items, found => found is { What: "new step", Title: "Wait for event" });

        finder.Search = "nothing is called this";
        Assert.Equal((0, null, "Nothing has these words."), (finder.Items.Count, finder.Selected, finder.Rest));

        // Nobody reads a thousand rows.
        finder.Search = "s";
        Assert.Equal(100, finder.Items.Count);
        Assert.Matches(@"^\d+ more\.", finder.Rest);
    });

    [Fact(Timeout = 15_000)]
    public Task NobodyHasToTypeTheMarks() => Desk.SampleAsync(
        desk =>
        {
            var finder = Open(desk);
            finder.Search = "gui lenh";
            Assert.Equal("Gửi lệnh từ xa", finder.Selected!.Title);
            return Task.CompletedTask;
        },
        "vi-VN");

    [Fact(Timeout = 15_000)]
    public Task EnterGoesThere() => Desk.SampleAsync(desk =>
    {
        List<StudioPage> pages = [];
        desk.Get<StudioPages>().Wanted += (_, e) => pages.Add(e.Page);
        var machine = desk.Session.Current!.Project.Endpoints.Single(endpoint => endpoint.Role == EndpointRole.Equipment).Id;

        // An event of the machine, on the page of it and in its row.
        Take(desk, "processend ceid");
        Assert.Equal((new SelectedEndpoint(machine), StudioPage.Machine), (desk.Selection.Current, Assert.Single(pages)));
        Assert.Equal((2, "102"), (desk.Machine.Page, Assert.IsType<EventRow>(desk.Machine.Events.Selected).Id));
        Take(desk, "rcmd stop");
        Assert.Equal((5, "STOP"), (desk.Machine.Page, Assert.IsType<CommandRow>(desk.Machine.Commands.Selected).Name));

        pages.Clear();
        Take(desk, "S2F41");
        Assert.Equal(("S2F41", StudioPage.Messages), (desk.Messages.Selected!.Key, Assert.Single(pages)));

        // A step, whichever scenario is shown.
        var scenario = desk.Scenario.Id;
        desk.Tree.AddScenarioCommand.Execute(null);
        Assert.NotEqual(scenario, desk.Scenario.Id);
        pages.Clear();
        Take(desk, "step remote command lot");
        Assert.Equal((new SelectedNodes(scenario, [new("send")]), StudioPage.Scenario), (desk.Selection.Current, Assert.Single(pages)));
        Assert.Equal(scenario, desk.Scenario.Id);

        // A kind of step goes behind the one that is selected.
        var before = desk.Graph.Nodes.Count;
        desk.Selection.Select(null);
        Take(desk, "new step write a line");
        Assert.Equal((before + 1, "check.log"), (desk.Graph.Nodes.Count, Assert.Single(desk.Graph.Nodes, node => node.IsSelected).Model.Type));

        // What the project keeps, a scenario, a link and somebody whose values are other ones.
        desk.Messages.Keep("S1F1", "S1F1 W.");
        desk.Messages.SelectedKept = null;
        Take(desk, "kept s1f1");
        Assert.Equal(desk.Session.Current!.Project.Messages[0].Id.Value, desk.Messages.SelectedKept);
        Take(desk, "scenario 2");
        Assert.NotEqual(scenario, desk.Scenario.Id);
        Take(desk, "link mes");
        Assert.IsType<SelectedLink>(desk.Selection.Current);
        Take(desk, "show as customer b");
        Assert.Equal("Customer B", desk.Project.Customer?.Name);
        Take(desk, "host mes");
        Assert.Equal("MES", desk.Session.Current!.Project.FindEndpoint(Assert.IsType<SelectedEndpoint>(desk.Selection.Current).Endpoint)!.Name);
        return Task.CompletedTask;
    });

    [Fact(Timeout = 15_000)]
    public Task ACommandIsThereWhenItCanBeDone() => Desk.SampleAsync(async desk =>
    {
        var finder = Open(desk);
        Assert.All(finder.Items.Take(3), found => Assert.Equal("do", found.What));
        Assert.Equal(("Run the scenario that is shown", "F5"), (finder.Items.First(found => found.Keys.StartsWith('F')).Title, finder.Items.First(found => found.Keys.StartsWith('F')).Keys));
        Assert.DoesNotContain(finder.Items, found => found.Title is "End the run" or "Delete what is selected" or "Remove all breakpoints");
        finder.CloseCommand.Execute(null);

        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [new("hello")]));
        Take(desk, "a breakpoint at");
        Assert.True(desk.Node("hello").HasBreakpoint);
        Take(desk, "remove all breakpoints");
        Assert.False(desk.Graph.HasBreakpoints);
        Take(desk, "delete what is");
        Assert.DoesNotContain(desk.Graph.Nodes, node => node.Id.Value == "hello");
        Take(desk, "undo");
        desk.Selection.Select(new SelectedNodes(desk.Scenario.Id, [new("hello")]));
        Assert.True(desk.Node("hello").IsSelected);

        // What somebody has done last is at hand again.
        finder.OpenCommand.Execute(null);
        Assert.StartsWith("Delete", finder.Items[0].Title, StringComparison.Ordinal);
        Assert.StartsWith("A breakpoint", finder.Items[1].Title, StringComparison.Ordinal);
        Take(desk, "run the scenario");
        Assert.True(desk.Run.IsRunning);
        Take(desk, "end the run");
        await desk.FinishAsync();

        // A language is there to be chosen, and not the one that there is.
        Assert.Equal(["Tiếng Việt"], Languages());
        Take(desk, "tieng viet");
        Assert.Equal("vi-VN", desk.Texts.Culture.Name);
        Assert.Equal(["English"], Languages());

        IEnumerable<string> Languages()
        {
            Open(desk);
            return finder.Items.Select(found => found.Title).Where(title => desk.Shell.Languages.Any(language => language.Name == title));
        }
    });

    [Fact(Timeout = 15_000)]
    public Task WithoutAProjectThereIsWhatBeginsOne() => Desk.EmptyAsync(desk =>
    {
        var finder = Open(desk);
        Assert.Contains(finder.Items, found => found.Title == "Open a project");
        Assert.Contains(finder.Items, found => found is { What: "sample", Title: "Sample: Lot Start" } or { What: "sample" });
        Assert.DoesNotContain(finder.Items, found => found.What is "page" or "new step" or "step" || found.Title is "Add a machine" or "Show the whole scenario");
        finder.OpenDrawingCommand.Execute(null);
        Assert.Empty(finder.Items);
        return Task.CompletedTask;
    });

    [Fact(Timeout = 15_000)]
    public Task TheDrawingIsLookedThroughByWhatItHolds() => Desk.SampleAsync(desk =>
    {
        var finder = desk.Get<FinderViewModel>();
        finder.OpenDrawingCommand.Execute(null);
        Assert.Equal((true, "Find in this drawing"), (finder.IsOfDrawing, finder.Title));
        Assert.All(finder.Items, found => Assert.Contains(found.What, new[] { "step", "note", "frame" }));
        Assert.Equal(desk.Scenario.Nodes.Count + desk.Scenario.Groups.Count + desk.Scenario.Notes.Count, finder.Items.Count);

        // As somebody reads it: one frame below the other, and in each of them from left to right. What is by itself has its place too.
        Assert.Equal(desk.Graph.Groups.OrderBy(frame => frame.Area.Y).Select(frame => frame.Title), finder.Items.Where(found => found.What == "frame").Select(found => found.Title));
        Assert.Equal(("frame", "step", "Start"), (finder.Items[0].What, finder.Items[1].What, finder.Items[1].Title));
        var read = finder.Items.Select(found => found.Target).OfType<Simulation.NodeRef>().Select(there => desk.Node(there.Node.Value)).ToList();
        Assert.All(read.Zip(read.Skip(1)).Where(pair => pair.First.Frame == pair.Second.Frame), pair => Assert.True(pair.First.Location.X <= pair.Second.Location.X));
        Assert.Equal(desk.Graph.Groups.Count, read.Select(node => node.Frame).Distinct().Count());
        Assert.Equal(desk.Graph.Groups.Count, 1 + read.Zip(read.Skip(1)).Count(pair => pair.First.Frame != pair.Second.Frame));

        // Farther to the left is not earlier.
        desk.Graph.Select(desk.Graph.Groups.MaxBy(frame => frame.Area.Y)!);
        desk.Graph.Nudge(-900, 0);
        desk.Graph.EndNudge();
        var order = finder.Items.Select(found => found.Title).ToList();
        finder.OpenDrawingCommand.Execute(null);
        Assert.Equal(order, finder.Items.Select(found => found.Title));

        // By a value that no name has.
        finder.Search = "ProcessEnd";
        Assert.DoesNotContain(finder.Items, found => found.Detail.Contains(desk.Scenario.Name, StringComparison.Ordinal));
        var there = finder.Items.Select(found => Assert.IsType<Simulation.NodeRef>(found.Target).Node).ToList();
        Assert.True(there.Count > 1);
        finder.ChooseCommand.Execute(null);
        Assert.False(finder.IsOpen);
        Assert.Equal(there[0], Selected());

        // From one to the next, round the end and back again.
        finder.NextCommand.Execute(null);
        Assert.Equal(there[1], Selected());

        for (var at = 2; at <= there.Count; at++)
        {
            finder.NextCommand.Execute(null);
        }

        Assert.Equal(there[0], Selected());
        finder.BeforeCommand.Execute(null);
        Assert.Equal(there[^1], Selected());

        // What was looked for is still there the next time, and is nothing to look for everywhere.
        Open(desk);
        finder.OpenDrawingCommand.Execute(null);
        Assert.Equal("ProcessEnd", finder.Search);

        // A note, and a frame.
        finder.Search = desk.Graph.Groups[0].Title;
        finder.ChooseCommand.Execute(finder.Items.First(found => found.What == "frame"));
        Assert.Equal(desk.Graph.Groups[0], desk.Graph.SelectedFrame);
        desk.Graph.AddNote(new CanvasPoint(0, 900));
        var note = desk.Graph.Notes.Single(note => note.IsWriting);
        finder.OpenDrawingCommand.Execute(null);
        finder.Search = string.Empty;
        Assert.DoesNotContain(finder.Items, found => found.Title.Length == 0);
        finder.CloseCommand.Execute(null);
        note.Draft = "Ask Lan about\nthe recipe";
        note.EndWriting(isKept: true);
        desk.Selection.Select(null);
        finder.OpenDrawingCommand.Execute(null);
        finder.Search = "recipe";
        Assert.Equal("Ask Lan about", finder.Selected!.Title);
        finder.ChooseCommand.Execute(null);
        Assert.True(note.IsSelected);
        return Task.CompletedTask;

        Id<Node> Selected() => Assert.Single(desk.Graph.Nodes, node => node.IsSelected).Id;
    });

    [Fact(Timeout = 15_000)]
    public Task WithNothingLookedForTheNextOneIsAQuestion() => Desk.SampleAsync(desk =>
    {
        var finder = desk.Get<FinderViewModel>();
        finder.NextCommand.Execute(null);
        Assert.Equal((true, true), (finder.IsOpen, finder.IsOfDrawing));

        // From everything one gets to the drawing too.
        finder.CloseCommand.Execute(null);
        Take(desk, "something in the drawing");
        Assert.Equal((true, true), (finder.IsOpen, finder.IsOfDrawing));
        return Task.CompletedTask;
    });

    [Fact(Timeout = 15_000)]
    public Task AStepIsFoundInTheTrace() => Desk.SampleAsync(async desk =>
    {
        Assert.DoesNotContain("Find it in the trace", MenuTests.Titles(desk.On(desk.Node("send"))));
        desk.Run.StartCommand.Execute(null);
        await desk.FinishAsync();
        List<StudioPage> pages = [];
        desk.Get<StudioPages>().Wanted += (_, e) => pages.Add(e.Page);

        MenuTests.Do(desk.On(desk.Node("send")), "Find it in the trace");
        Assert.Equal(["S2F41", "S2F41", "S2F41"], desk.Trace.Rows.Select(row => row.Name));
        Assert.Equal((StudioPage.Trace, false), (Assert.Single(pages), desk.Trace.ShowsSteps));

        // One that sends nothing has only begun and ended.
        MenuTests.Do(desk.On(desk.Node("etch")), "Find it in the trace");
        Assert.True(desk.Trace.ShowsSteps);
        Assert.NotEmpty(desk.Trace.Rows);
        Assert.All(desk.Trace.Rows, row => Assert.Equal(desk.Node("etch").Title, row.Step));
    });

    [Theory(Timeout = 15_000)]
    [InlineData("en-US")]
    [InlineData("vi-VN")]
    public Task TheSheetHasEveryKey(string culture) => Desk.EmptyAsync(
        desk =>
        {
            var sheet = desk.Get<KeysViewModel>();
            sheet.ToggleCommand.Execute(null);
            Assert.True(sheet.IsOpen);
            Assert.Equal(StudioKeys.All.Sum(group => group.Keys.Count), sheet.Sections.Sum(section => section.Lines.Count));

            var known = TextTests.Read(culture);
            Assert.All(StudioKeys.All, group => Assert.Contains($"keys.group.{group.Name}", known));
            Assert.All(StudioKeys.All.SelectMany(group => group.Keys), key => Assert.Contains($"keys.{key.Name}", known));
            Assert.All(StudioKeys.Mouse, name => Assert.Contains($"keys.mouse.{name}.how", known));
            Assert.All(StudioKeys.Mouse, name => Assert.Contains($"keys.mouse.{name}.what", known));
            Assert.Equal(StudioKeys.Mouse.Count, sheet.Mouse!.Lines.Count);

            sheet.ToggleCommand.Execute(null);
            Assert.False(sheet.IsOpen);
            return Task.CompletedTask;
        },
        culture);

    /// <summary>The sheet says what the window does, and the window does what the sheet says.</summary>
    [Fact]
    public void EveryKeyDoesSomething()
    {
        var sources = Path.Combine(TextTests.Folder(), "src");
        var window = File.ReadAllText(Path.Combine(sources, "App", "MainWindow.xaml.cs"));
        var drawing = Path.Combine(sources, "Presentation.Graph", "GraphView.xaml");

        var taken = PressedKeys().Matches(window).Select(match => Written(match.Groups[1].Value.Replace("ModifierKeys.", string.Empty, StringComparison.Ordinal).Split(" | "), match.Groups[2].Value))
            .Concat(new[] { Path.Combine(sources, "App", "MainWindow.xaml"), drawing }.SelectMany(file => BoundKeys().Matches(File.ReadAllText(file))).Select(match => Written(match.Groups[2].Value.Split('+'), match.Groups[1].Value)))
            .Except(["Escape"])
            .Order(StringComparer.Ordinal)
            .ToList();

        // Those are taken by the drawing itself, by Windows, or as a letter.
        string[] elsewhere = ["Space", "N", "F", "← ↑ ↓ →", "Ctrl+← ↑ ↓ →", "?", "Shift+F10"];
        var shown = Keys("run").Concat(Keys("drawing")).Concat(Keys("window")).ToList();
        Assert.Empty(elsewhere.Except(shown));
        Assert.Equal(shown.Except(elsewhere).Order(StringComparer.Ordinal), taken);

        var code = File.ReadAllText($"{drawing}.cs");
        Assert.All(["Space", "N", "F"], key => Assert.Contains($"case Key.{key}:", code, StringComparison.Ordinal));
        Assert.All(["Left", "Right", "Up", "Down"], key => Assert.Contains($"Key.{key} =>", code, StringComparison.Ordinal));

        var floor = File.ReadAllText(Path.Combine(sources, "Presentation.TopDown", "SceneView.cs"));
        Assert.Equal(["Home", "F", "← ↑ ↓ →", "+", "−"], Keys("floor"));
        Assert.All(["Home", "F", "Left", "Right", "Up", "Down", "Add or Key.OemPlus", "Subtract or Key.OemMinus"], key => Assert.Contains($"case Key.{key}:", floor, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("vi-VN")]
    public void TheManualHasEveryKey(string culture)
    {
        var page = File.ReadAllText(Path.Combine(TextTests.Folder(), "docs", culture, "window.md"));
        var rows = string.Join('\n', page.Split('\n').Where(line => line.StartsWith("| ", StringComparison.Ordinal)).Select(line => $",{line.Split('|')[1]}"));

        Assert.All(StudioKeys.All.SelectMany(group => Keys(group.Name)), key => Assert.Matches($@"[ ,]{Regex.Escape(key)}[ ,]", rows));
    }

    private static IEnumerable<string> Keys(string group) => StudioKeys.All.Single(all => all.Name == group).Keys.SelectMany(key => key.Keys.Split(", "));

    private static string Written(string[] modifiers, string key)
        => string.Concat(new[] { "Control", "Shift" }.Where(modifiers.Contains).Select(modifier => modifier == "Control" ? "Ctrl+" : "Shift+")) + key;

    private static FinderViewModel Open(Desk desk)
    {
        var finder = desk.Get<FinderViewModel>();
        finder.OpenCommand.Execute(null);
        Assert.Equal((true, string.Empty), (finder.IsOpen, finder.Search));
        return finder;
    }

    /// <summary>Types some words, and presses Enter.</summary>
    private static Found Take(Desk desk, string words)
    {
        var finder = Open(desk);
        finder.Search = words;
        var taken = finder.Selected;
        Assert.True(taken is not null, words);
        finder.ChooseCommand.Execute(null);
        return taken;
    }

    [GeneratedRegex(@"\((ModifierKeys\.\w+(?: \| ModifierKeys\.\w+)*), Key\.(\w+)\)")]
    private static partial Regex PressedKeys();

    [GeneratedRegex(@"<KeyBinding Key=""(\w+)""(?: Modifiers=""([\w+]+)"")?")]
    private static partial Regex BoundKeys();
}
