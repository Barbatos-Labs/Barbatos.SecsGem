// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Presentation.Arranging;
using Barbatos.SecsGemStudio.Presentation.Finding;
using Barbatos.SecsGemStudio.Presentation.Menus;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>Where the panels of the window are, how that is kept, and what becomes of it when it is broken.</summary>
public sealed class ArrangingTests
{
    private static IEnumerable<Arrangement> Standards => [StandardArrangements.Default, .. StandardArrangements.All.Select(standard => standard.Where)];

    [Fact]
    public void WhatComesWithStudioHasEveryPanelOnce()
    {
        Assert.Equal(3, StandardArrangements.All.Count);
        Assert.All(Standards, arrangement =>
        {
            IsWhole(arrangement);
            Assert.Same(arrangement, arrangement.Mend());
        });
        Assert.Equal(4, Standards.Distinct().Count());
        Assert.Equal(Enum.GetValues<StudioPage>().Order(), StudioPageNames.All.Order());
    }

    [Fact]
    public void WhatIsKeptIsReadAgain()
    {
        var moved = StandardArrangements.Default with
        {
            Window = new WindowPlace(-1920, 12.5, 1440, 860, IsMaximized: true),
            Inside = Without(StandardArrangements.Default.Inside, StudioPage.Trace),
            Outside = [new ArrangedWindow(new WindowPlace(100, 200, 640, 480), new ArrangedTabs { Pages = [StudioPage.Trace], Front = StudioPage.Trace })],
        };

        Assert.All([.. Standards, moved], arrangement => Assert.Equal(arrangement, ArrangementText.Read(ArrangementText.Write(arrangement))));
        IsWhole(moved);

        List<OwnArrangement> own = [new("Hai màn hình", moved), new("\"2\"", StandardArrangements.All[1].Where)];
        Assert.Equal(own, ArrangementText.ReadOwn(ArrangementText.WriteOwn(own)));
    }

    /// <summary>Somebody has written in it, the disk was full, or a later Studio has kept it.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"version":1}""")]
    [InlineData("""{"version":1,"where":null}""")]
    [InlineData("""{"version":1,"where":{"inside":null}}""")]
    [InlineData("""{"version":1,"where":{"inside":{"kind":"wheel"}}}""")]
    [InlineData("""{"version":1,"where":{"inside":{"kind":"split","parts":[null]}}}""")]
    [InlineData("""{"version":1,"where":{"inside":{"kind":"tabs","pages":["lamp"]}}}""")]
    [InlineData("""{"version":1,"where":{"inside":{"kind":"tabs","pages":null}}}""")]
    [InlineData("""{"version":2,"where":{"inside":{"kind":"tabs","pages":["trace"]}}}""")]
    public void WhatCannotBeReadIsNoArrangement(string? text)
    {
        Assert.Null(ArrangementText.Read(text));
        Assert.Empty(ArrangementText.ReadOwn(text));
    }

    [Fact]
    public void SomethingVeryDeepIsNoArrangement()
        => Assert.Null(ArrangementText.Read("""{"version":1,"where":{"inside":""" + string.Concat(Enumerable.Repeat("""{"kind":"split","parts":[""", 5000)) + string.Concat(Enumerable.Repeat("]}", 5000)) + "}}"));

    /// <summary>The member that says what it is does not have to be the first.</summary>
    [Fact]
    public void WhatAnotherProgramHasSortedIsRead()
    {
        var read = ArrangementText.Read("""{"where":{"inside":{"front":"trace","pages":["scenario","trace"],"isMiddle":true,"kind":"tabs"}},"version":1}""");
        Assert.Equal(StudioPage.Trace, Assert.IsType<ArrangedTabs>(read?.Inside).Front);
        IsWhole(read!);
    }

    [Fact]
    public void APanelThatIsMissingComesBesideItsNeighbour()
    {
        // As a Studio that had no messages and no agents would have kept it, with the trace closed.
        var mended = new Arrangement
        {
            Inside = new ArrangedSplit
            {
                Parts =
                [
                    new ArrangedTabs { Pages = [StudioPage.Steps, StudioPage.Project], Front = StudioPage.Project },
                    new ArrangedTabs { Pages = [StudioPage.Scenario, StudioPage.Machine, StudioPage.Customers], Front = StudioPage.Machine, IsMiddle = true },
                    new ArrangedTabs { Pages = [StudioPage.Trace, StudioPage.Issues, StudioPage.Floor, StudioPage.Details], Closed = [StudioPage.Trace], Front = StudioPage.Details },
                ],
            },
        }.Mend();

        IsWhole(mended);
        Assert.Equal([StudioPage.Steps, StudioPage.Project, StudioPage.Messages], At(mended, StudioPage.Messages).Pages);
        Assert.Equal(StudioPage.Project, At(mended, StudioPage.Messages).Front);
        Assert.Equal(At(mended, StudioPage.Trace), At(mended, StudioPage.Agents));
        Assert.Equal([StudioPage.Trace], At(mended, StudioPage.Trace).Closed);

        // The guide has no neighbour in the arrangement of Studio, so it is where the work is.
        Assert.True(At(mended, StudioPage.Guide).IsMiddle);
        Assert.Equal(StudioPage.Machine, At(mended, StudioPage.Guide).Front);
    }

    [Fact]
    public void WhatIsClosedAndHasNoPlaceStaysClosed()
    {
        var mended = (StandardArrangements.Default with { Inside = Without(StandardArrangements.Default.Inside, StudioPage.Issues) }).Mend(StudioPage.Issues);
        IsWhole(mended);
        Assert.Equal([StudioPage.Issues], At(mended, StudioPage.Issues).Closed);
        Assert.Equal(StudioPage.Trace, At(mended, StudioPage.Issues).Front);
    }

    /// <summary>A window with nothing to see in it would be one that nobody can find or close.</summary>
    [Fact]
    public void AWindowInWhichAllIsClosedIsNone()
    {
        var mended = new Arrangement
        {
            Inside = Without(StandardArrangements.Default.Inside, StudioPage.Issues),
            Outside = [new ArrangedWindow(new WindowPlace(0, 0, 600, 400), new ArrangedTabs { Pages = [StudioPage.Issues], Closed = [StudioPage.Issues] })],
        }.Mend();

        IsWhole(mended);
        Assert.Empty(mended.Outside);
        Assert.Equal([StudioPage.Issues], At(mended, StudioPage.Issues).Closed);
    }

    /// <summary>Whatever stands in the file, the window has each panel once, a place for the work, and something that takes the room that is left.</summary>
    [Fact]
    public void WhateverItWasItIsWholeAfterwards()
    {
        var random = new Random(20261);

        for (var time = 0; time < 2000; time++)
        {
            var broken = new Arrangement
            {
                Inside = Part(4),
                Outside = Enumerable.Range(0, random.Next(3)).Select(_ => new ArrangedWindow(new WindowPlace(Number(), Number(), Number(), Number()), Part(2))).ToValueList(),
                Window = random.Next(2) == 0 ? null : new WindowPlace(Number(), Number(), Number(), Number()),
            };

            var mended = broken.Mend();
            IsWhole(mended);
            Assert.Same(mended, mended.Mend());
            Assert.Equal(mended, ArrangementText.Read(ArrangementText.Write(mended)));
        }

        ArrangedPart Part(int depth) => random.Next(depth == 0 ? 1 : 2) == 0
            ? new ArrangedTabs { Pages = Pages(), Closed = Pages(), Front = random.Next(3) == 0 ? null : (StudioPage)random.Next(-1, 14), IsMiddle = random.Next(4) == 0, IsTucked = random.Next(3) == 0, Size = Number(), IsFixed = random.Next(2) == 0 }
            : new ArrangedSplit { Parts = Enumerable.Range(0, random.Next(4)).Select(_ => Part(depth - 1)).ToValueList(), IsRows = random.Next(2) == 0, Size = Number(), IsFixed = random.Next(2) == 0 };

        ValueList<StudioPage> Pages() => Enumerable.Range(0, random.Next(5)).Select(_ => (StudioPage)random.Next(-1, 14)).ToValueList();

        double Number() => random.Next(8) switch
        {
            0 => double.NaN,
            1 => double.PositiveInfinity,
            2 => 0,
            3 => -5,
            4 => 1e30,
            _ => random.NextDouble() * 900,
        };
    }

    [Fact(Timeout = 15_000)]
    public Task ThePanelsAreWhereTheyWere()
    {
        string? kept = null;
        return Desk.SampleAsync(desk =>
        {
            var (panels, paper) = Begin(desk);
            Assert.Equal(StandardArrangements.Default, Opened(paper.Where));

            paper.Float(StudioPage.Trace);
            paper.Close(StudioPage.Customers);
            paper.Tuck(StudioPage.Project);
            var where = paper.Where;
            panels.End(new WindowPlace(30, 40, 1200, 700));

            // The next time.
            kept = desk.Settings.Arrangement;
            var again = new PaperPanels();
            Assert.Equal(new WindowPlace(30, 40, 1200, 700), panels.Begin(again));
            Assert.Equal(where, again.Where with { Window = null });
            Assert.Equal((PanelState.Floating, PanelState.Closed, PanelState.Tucked), (panels.StateOf(StudioPage.Trace), panels.StateOf(StudioPage.Customers), panels.StateOf(StudioPage.Steps)));

            // And after somebody has written in it.
            desk.Settings.Arrangement = kept![..^20];
            Assert.Null(panels.Begin(again));
            Assert.Equal(StandardArrangements.Default, Opened(again.Where));
        });
    }

    /// <summary>What a guide, a menu or the finder points to is seen, also if somebody has closed it.</summary>
    [Fact(Timeout = 15_000)]
    public Task APanelThatIsWantedIsOpened() => Desk.SampleAsync(desk =>
    {
        var (panels, paper) = Begin(desk);
        paper.Close(StudioPage.Trace);
        desk.Get<StudioPages>().Show(StudioPage.Trace);
        Assert.Equal((PanelState.Docked, StudioPage.Trace), (panels.StateOf(StudioPage.Trace), At(paper.Where, StudioPage.Trace).Front));

        desk.Get<StudioPages>().Show(StudioPage.Agents);
        Assert.Equal(StudioPage.Agents, At(paper.Where, StudioPage.Trace).Front);
    });

    [Fact(Timeout = 15_000)]
    public Task ThePanelOfTheGuideIsThereWhileThereIsOne() => Desk.EmptyAsync(async desk =>
    {
        var (panels, paper) = Begin(desk);
        Assert.Equal(PanelState.Closed, panels.StateOf(StudioPage.Guide));
        Assert.False(panels.CanToggle(StudioPage.Guide));

        await desk.Shell.OpenSampleCommand.ExecuteAsync(null);
        Assert.Equal(PanelState.Docked, panels.StateOf(StudioPage.Guide));

        // The cross of the panel puts the guide away, and it can be had again in each of the three ways.
        paper.PressCross(StudioPage.Guide);
        Assert.Equal((false, true), (desk.Guide.IsOpen, desk.Guide.CanReturn));
        panels.Toggle(StudioPage.Guide);
        Assert.Equal((true, PanelState.Docked), (desk.Guide.IsOpen, panels.StateOf(StudioPage.Guide)));
        panels.Toggle(StudioPage.Guide);
        Assert.Equal((false, PanelState.Closed), (desk.Guide.IsOpen, panels.StateOf(StudioPage.Guide)));
        desk.Guide.ReturnCommand.Execute(null);
        Assert.Equal(PanelState.Docked, panels.StateOf(StudioPage.Guide));

        // Another arrangement has it where that one has it, and only while there is one.
        panels.Arrange(StandardArrangements.All[2].Where);
        Assert.Equal((PanelState.Docked, StudioPage.Guide), (panels.StateOf(StudioPage.Guide), At(paper.Where, StudioPage.Guide).Front));
        await desk.Shell.NewCommand.ExecuteAsync(null);
        Assert.Equal(PanelState.Closed, panels.StateOf(StudioPage.Guide));
        panels.ResetCommand.Execute(null);
        Assert.Equal(PanelState.Closed, panels.StateOf(StudioPage.Guide));
        desk.Get<StudioPages>().Show(StudioPage.Guide);
        Assert.Equal(PanelState.Closed, panels.StateOf(StudioPage.Guide));
    });

    [Fact(Timeout = 15_000)]
    public Task AnArrangementIsKeptUnderAName() => Desk.SampleAsync(desk =>
    {
        var (panels, paper) = Begin(desk);
        paper.Float(StudioPage.Trace);
        var where = paper.Where;

        // Nobody has said what it is called, and then nothing is kept.
        panels.KeepCommand.Execute(null);
        Assert.Equal(("My layout 1", 0, null), (desk.Dialogs.Asked[^1], panels.Own.Count, desk.Settings.OwnArrangements));

        desk.Dialogs.ArrangementName = " Two screens ";
        panels.KeepCommand.Execute(null);
        Assert.Equal([new OwnArrangement("Two screens", where)], panels.Own);

        panels.ResetCommand.Execute(null);
        MenuTests.Do(desk.Menu<ViewMenu>(null), "Two screens");
        Assert.Equal(where, paper.Where);

        // One name is one arrangement.
        paper.Dock(StudioPage.Trace);
        panels.KeepCommand.Execute(null);
        Assert.Equal(PanelState.Docked, StateIn(Assert.Single(panels.Own).Where, StudioPage.Trace));
        desk.Dialogs.ArrangementName = "My layout 2";
        panels.KeepCommand.Execute(null);
        desk.Dialogs.ArrangementName = null;
        panels.KeepCommand.Execute(null);
        Assert.Equal("My layout 3", desk.Dialogs.Asked[^1]);

        Assert.Equal(panels.Own, ArrangementText.ReadOwn(desk.Settings.OwnArrangements));
        MenuTests.Do(desk.Menu<ViewMenu>(null), "Forget a layout", "Two screens");
        Assert.Equal(["My layout 2"], panels.Own.Select(own => own.Name));

        // The second one would be the second again, and that name is taken.
        panels.KeepCommand.Execute(null);
        Assert.Equal("My layout 3", desk.Dialogs.Asked[^1]);
        MenuTests.Do(desk.Menu<ViewMenu>(null), "Forget a layout", "My layout 2");
        Assert.Null(desk.Settings.OwnArrangements);
    });

    [Fact(Timeout = 15_000)]
    public Task TheMenuOpensAndClosesEachPanel() => Desk.SampleAsync(desk =>
    {
        var (panels, paper) = Begin(desk);
        var menu = desk.Menu<ViewMenu>(null);
        Assert.Equal(
            ["Project", "Steps", "Messages", "Floor", "Scenario", "Machine", "Production", "Customers", "Details", "Trace", "Lots", "Issues", "AI agent"],
            menu.Take(StudioPageNames.All.Count).Where(entry => entry is { IsChecked: true, IsEnabled: true }).Select(entry => entry.Title));
        Assert.Equal(["Draw scenarios", "Watch production", "Find a fault"], menu.Where(entry => entry.Detail == "layout").Select(entry => entry.Title));

        foreach (var page in StudioPageNames.All.Where(page => page != StudioPage.Guide))
        {
            MenuTests.Do(desk.Menu<ViewMenu>(null), desk.Texts[StudioPageNames.Key(page)]);
            Assert.Equal(PanelState.Closed, panels.StateOf(page));
        }

        Assert.DoesNotContain(desk.Menu<ViewMenu>(null), entry => entry.IsChecked);
        MenuTests.Do(desk.Menu<ViewMenu>(null), "Trace");
        Assert.Equal(PanelState.Docked, panels.StateOf(StudioPage.Trace));

        MenuTests.Do(desk.Menu<ViewMenu>(null), "Watch production");
        Assert.Equal(StandardArrangements.All[1].Where, Opened(paper.Where));
        MenuTests.Do(desk.Menu<ViewMenu>(null), "Back to the default layout");
        Assert.Equal(StandardArrangements.Default, Opened(paper.Where));
    });

    [Fact(Timeout = 15_000)]
    public Task TheNameOfAPanelHasAMenu() => Desk.SampleAsync(desk =>
    {
        var (panels, _) = Begin(desk);
        MenuTests.Do(desk.Menu<ViewMenu>(StudioPage.Trace), "Give it a window of its own");
        Assert.Equal(PanelState.Floating, panels.StateOf(StudioPage.Trace));
        Assert.DoesNotContain("Leave only its name", MenuTests.Titles(desk.Menu<ViewMenu>(StudioPage.Trace)));
        MenuTests.Do(desk.Menu<ViewMenu>(StudioPage.Trace), "Put it back into the window");
        Assert.Equal(PanelState.Docked, panels.StateOf(StudioPage.Trace));

        MenuTests.Do(desk.Menu<ViewMenu>(StudioPage.Details), "Leave only its name");
        Assert.Equal(PanelState.Tucked, panels.StateOf(StudioPage.Details));
        MenuTests.Do(desk.Menu<ViewMenu>(StudioPage.Details), "Keep it open");
        Assert.Equal(PanelState.Docked, panels.StateOf(StudioPage.Details));

        // The drawing is where the work is, and takes what the others leave. There is no edge that it could go to.
        Assert.DoesNotContain("Leave only its name", MenuTests.Titles(desk.Menu<ViewMenu>(StudioPage.Scenario)));

        MenuTests.Do(desk.Menu<ViewMenu>(StudioPage.Details), "Close");
        Assert.Equal(PanelState.Closed, panels.StateOf(StudioPage.Details));
        MenuTests.Do(desk.Menu<ViewMenu>(StudioPage.Trace), "Panels", "Details");
        Assert.Equal(PanelState.Docked, panels.StateOf(StudioPage.Details));
    });

    /// <summary>Without a project the window shows a page to begin with, and no panels.</summary>
    [Fact(Timeout = 15_000)]
    public Task WithoutAProjectThereAreNoPanels() => Desk.EmptyAsync(async desk =>
    {
        // One with a window of its own would stand there alone beside the page to begin with.
        desk.Settings.Arrangement = ArrangementText.Write(StandardArrangements.All[0].Where with { Window = new WindowPlace(1, 2, 1000, 700) });
        var (panels, paper) = (desk.Get<PanelsViewModel>(), new PaperPanels());
        var untouched = paper.Where;
        Assert.Equal(new WindowPlace(1, 2, 1000, 700), panels.Begin(paper));
        List<string?> told = [];
        panels.PropertyChanged += (_, e) => told.Add(e.PropertyName);
        Assert.False(panels.IsUsed);
        Assert.Same(untouched, paper.Where);
        Assert.DoesNotContain(desk.Menu<ViewMenu>(null), entry => entry.IsEnabled || entry.IsChecked);
        Assert.DoesNotContain(Finds(desk), found => found.What is "page" or "layout" || found.Title == "Back to the default layout");

        // Whoever only looks at that page and leaves has lost nothing of what was kept.
        panels.End(new WindowPlace(3, 4, 1000, 700));
        Assert.Equal(StandardArrangements.All[0].Where with { Window = new WindowPlace(3, 4, 1000, 700) }, ArrangementText.Read(desk.Settings.Arrangement));

        await desk.Shell.NewCommand.ExecuteAsync(null);
        Assert.Equal(StandardArrangements.All[0].Where, Opened(paper.Where) with { Window = null });
        Assert.True(panels.IsUsed);
        Assert.Contains(nameof(PanelsViewModel.IsUsed), told);
        Assert.Contains(desk.Menu<ViewMenu>(null), entry => entry is { Title: "Floor", IsEnabled: true });
    });

    [Fact(Timeout = 15_000)]
    public Task TheFinderKnowsThePanelsAndTheArrangements() => Desk.SampleAsync(desk =>
    {
        var (panels, paper) = Begin(desk);
        paper.Close(StudioPage.Floor);
        Finds(desk).Single(found => found is { What: "page", Title: "Floor" }).Do();
        Assert.Equal(PanelState.Docked, panels.StateOf(StudioPage.Floor));
        Assert.DoesNotContain(Finds(desk), found => found is { What: "page", Title: "Guide" });

        desk.Dialogs.ArrangementName = "Two screens";
        Finds(desk).Single(found => found.Title == "Keep this layout…").Do();
        Finds(desk).Single(found => found is { What: "layout", Title: "Find a fault" }).Do();
        Assert.Equal(StandardArrangements.All[2].Where, Opened(paper.Where));
        Finds(desk).Single(found => found is { What: "layout", Title: "Two screens" }).Do();
        Assert.Equal(panels.Own[0].Where, paper.Where);
        Finds(desk).Single(found => found.Title == "Back to the default layout").Do();
        Assert.Equal(StandardArrangements.Default, Opened(paper.Where));
    });

    private static List<Found> Finds(Desk desk) => [.. desk.Get<IEnumerable<IFindSource>>().SelectMany(source => source.All())];

    private static (PanelsViewModel Panels, PaperPanels Paper) Begin(Desk desk)
    {
        var (panels, paper) = (desk.Get<PanelsViewModel>(), new PaperPanels());
        Assert.Null(panels.Begin(paper));
        return (panels, paper);
    }

    /// <summary>The same with the panel of the guide open. It is closed for as long as there is no guide.</summary>
    private static Arrangement Opened(Arrangement arrangement)
    {
        var closed = At(arrangement, StudioPage.Guide);
        return arrangement with { Inside = In(arrangement.Inside) };

        ArrangedPart In(ArrangedPart part) => part switch
        {
            ArrangedTabs tabs when tabs == closed => tabs with { Closed = tabs.Closed.RemoveAll(page => page == StudioPage.Guide), Front = tabs.Front ?? StudioPage.Guide },
            ArrangedSplit split => split with { Parts = split.Parts.Map(In) },
            _ => part,
        };
    }

    private static PanelState StateIn(Arrangement arrangement, StudioPage page) => new PaperPanels { Where = arrangement }.StateOf(page);

    private static ArrangedTabs At(Arrangement arrangement, StudioPage page) => Everywhere(arrangement).Single(tabs => tabs.Pages.Contains(page));

    private static IEnumerable<ArrangedTabs> Everywhere(Arrangement arrangement)
        => ArrangementMending.TabsOf(arrangement.Inside).Concat(arrangement.Outside.SelectMany(window => ArrangementMending.TabsOf(window.Inside)));

    private static ArrangedPart Without(ArrangedPart part, StudioPage page) => part switch
    {
        ArrangedTabs tabs => tabs with { Pages = tabs.Pages.RemoveAll(other => other == page), Front = tabs.Front == page ? tabs.Pages.First(other => other != page) : tabs.Front },
        ArrangedSplit split => split with { Parts = split.Parts.Map(inner => Without(inner, page)) },
        _ => part,
    };

    private static void IsWhole(Arrangement arrangement)
    {
        var tabs = Everywhere(arrangement).ToList();
        Assert.Equal(StudioPageNames.All.Order(), tabs.SelectMany(place => place.Pages).Order());
        Assert.Contains(ArrangementMending.TabsOf(arrangement.Inside), place => place.IsMiddle);
        Assert.All(tabs, place =>
        {
            Assert.Subset(place.Pages.ToHashSet(), place.Closed.ToHashSet());
            Assert.Equal(place.Closed.Count == place.Pages.Count, place.Front is null);
            Assert.True(place.Front is not { } front || place.Pages.Contains(front) && !place.Closed.Contains(front));
            Assert.False(place.IsMiddle && place.IsTucked);
        });
        Assert.All(arrangement.Outside, window => Assert.Contains(ArrangementMending.TabsOf(window.Inside), place => place.Front is not null));
        Assert.All(arrangement.Outside.SelectMany(window => ArrangementMending.TabsOf(window.Inside)), place => Assert.False(place.IsMiddle || place.IsTucked));
        Look(arrangement.Inside);
        Assert.All(arrangement.Outside, window => Look(window.Inside));

        static bool HasWork(ArrangedPart part) => ArrangementMending.TabsOf(part).Any(tabs => tabs.IsMiddle);

        static void Look(ArrangedPart part)
        {
            Assert.True(double.IsFinite(part.Size) && part.Size > 0 && (!part.IsFixed || part.Size >= 60));

            if (part is ArrangedSplit split)
            {
                Assert.True(split.Parts.Count > 1);
                Assert.All(split.Parts, inner => Assert.Equal(split.Parts.Any(HasWork) && !HasWork(inner), inner.IsFixed));
                Assert.All(split.Parts, Look);
            }
        }
    }
}
