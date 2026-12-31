// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Presentation;
using Barbatos.SecsGemStudio.Presentation.Arranging;

namespace Barbatos.SecsGemStudio.App.Services;

/// <content>Moves the panels as somebody would, and sees whether all of them are where they should be.</content>
internal sealed partial class SelfCheck
{
    /// <summary>Goes through every arrangement, and through what somebody does with one panel.</summary>
    /// <returns>What is not as it should be. There is nothing in it if all is well.</returns>
    private async Task<IReadOnlyList<string>> ArrangeAsync(MainWindow window, string folder)
    {
        List<string> wrong = [];
        var docked = window.Panels;

        foreach (var standard in StandardArrangements.All)
        {
            panels.Arrange(standard.Where);
            await SettleAsync();

            foreach (var tabs in ArrangementMending.TabsOf(standard.Where.Mend().Inside))
            {
                foreach (var page in tabs.Pages)
                {
                    Expect(page, tabs.Closed.Contains(page) ? PanelState.Closed : tabs.IsTucked ? PanelState.Tucked : PanelState.Docked, standard.Key);
                }
            }

            if (standard.Key == "view.watching")
            {
                Picture(window, folder, $"{Manual}/layout");
            }

            await ComesBackAsync(standard.Key);
            Picture(window, folder, $"12-{standard.Key.Split('.')[^1]}");
        }

        // One in a window of its own, closed there and opened again, and with that window left for the next time.
        panels.Arrange(StandardArrangements.Default);
        await SettleAsync();
        panels.Float(StudioPage.Trace);
        await SettleAsync();
        Expect(StudioPage.Trace, PanelState.Floating, "torn off");

        if (docked.Windows.SingleOrDefault() is { IsVisible: true } own)
        {
            PictureOfPanel(own, folder, "12-panel-window");
        }
        else
        {
            wrong.Add($"A panel was torn off, and there are {docked.Windows.Count()} windows for it.");
        }

        panels.Close(StudioPage.Trace);
        await SettleAsync();
        Expect(StudioPage.Trace, PanelState.Closed, "closed in its window");
        panels.Toggle(StudioPage.Trace);
        await SettleAsync();
        Expect(StudioPage.Trace, PanelState.Floating, "opened again");
        await ComesBackAsync("torn off");

        // A project that is opened beside such a window is drawn like any other.
        await shell.OpenSampleCommand.ExecuteAsync(shell.Samples[0]);
        await SettleAsync();
        LinesArePlaced("a sample beside a panel's window");
        panels.Dock(StudioPage.Trace);
        await SettleAsync();
        Expect(StudioPage.Trace, PanelState.Docked, "put back");

        panels.Tuck(StudioPage.Project);
        await SettleAsync();
        Expect(StudioPage.Steps, PanelState.Tucked, "at the edge");
        Picture(window, folder, "12-tucked");
        panels.Dock(StudioPage.Project);
        panels.Arrange(StandardArrangements.Default);
        await SettleAsync();
        return wrong;

        void Expect(StudioPage page, PanelState state, string when)
        {
            if (page == StudioPage.Guide)
            {
                // It is there while there is a guide, whatever an arrangement says.
                state = guide.IsOpen ? state == PanelState.Closed ? PanelState.Docked : state : PanelState.Closed;
            }

            if (docked.StateOf(page) != state)
            {
                wrong.Add($"{when}: {page} is {docked.StateOf(page)} and not {state}.");
            }
        }

        // As when Studio is closed and opened again. How large they are is up to the window.
        async Task ComesBackAsync(string when)
        {
            var before = docked.Read();
            panels.Arrange(ArrangementText.Read(ArrangementText.Write(before))!);
            await SettleAsync();
            var after = docked.Read();

            if (Bare(before) != Bare(after))
            {
                wrong.Add($"{when}: it was {ArrangementText.Write(before)} and came back as {ArrangementText.Write(after)}.");
            }

            LinesArePlaced(when);
        }

        void LinesArePlaced(string when)
        {
            if (graph.Nodes.Count(node => node.Inputs.Concat(node.Outputs).Any(port => port.IsConnected && port.Anchor == default)) is > 0 and var lost)
            {
                wrong.Add($"{when}: {lost} steps do not know where their lines end.");
            }
        }
    }

    /// <summary>Keeps a picture of a panel's window. What is in it is another window inside that one, and is drawn by itself.</summary>
    private static void PictureOfPanel(Window own, string folder, string name)
    {
        var frame = (FrameworkElement)VisualTreeHelper.GetChild(own, 0);
        var host = (HwndHost)own.Content;
        var inside = (FrameworkElement)HwndSource.FromHwnd(host.Handle).RootVisual;
        var all = new DrawingVisual();

        using (var context = all.RenderOpen())
        {
            context.DrawImage(Drawn(frame), new Rect(frame.RenderSize));
            context.DrawImage(Drawn(inside), new Rect(host.TranslatePoint(default, frame), inside.RenderSize));
        }

        Keep(Drawn(all, frame.RenderSize), folder, name);
    }

    private static Arrangement Bare(Arrangement arrangement) => new()
    {
        Inside = Bare(arrangement.Inside),
        Outside = arrangement.Outside.Map(window => new ArrangedWindow(new WindowPlace(0, 0, 0, 0), Bare(window.Inside))),
    };

    private static ArrangedPart Bare(ArrangedPart part) => part switch
    {
        ArrangedSplit split => split with { Size = 1, IsFixed = false, Parts = split.Parts.Map(Bare) },
        _ => part with { Size = 1, IsFixed = false },
    };
}
