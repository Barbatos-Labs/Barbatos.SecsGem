// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Presentation.Arranging;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>Panels that are only written down. They do what somebody expects of the ones in the window.</summary>
internal sealed class PaperPanels : IPanels
{
    public event EventHandler<PageWantedEventArgs>? Closed;

    /// <summary>Gets or sets where they are.</summary>
    public Arrangement Where { get; set; } = StandardArrangements.Default;

    public PanelState StateOf(StudioPage page)
    {
        var tabs = Everywhere().Single(place => place.Tabs.Pages.Contains(page));
        return tabs.Tabs.Closed.Contains(page) ? PanelState.Closed : tabs.IsOutside ? PanelState.Floating : tabs.Tabs.IsTucked ? PanelState.Tucked : PanelState.Docked;
    }

    public bool CanTuck(StudioPage page) => ArrangementMending.TabsOf(Where.Inside).Any(tabs => tabs.Pages.Contains(page) && !tabs.IsMiddle && !tabs.Closed.Contains(page));

    public void Show(StudioPage page) => Change(page, tabs => tabs with { Closed = tabs.Closed.RemoveAll(closed => closed == page), Front = page });

    public void Close(StudioPage page) => Change(page, tabs => tabs.Closed.Contains(page) ? tabs : tabs with
    {
        Closed = tabs.Closed.Add(page),
        Front = tabs.Pages.Where(other => other != page && !tabs.Closed.Contains(other)).Select(other => (StudioPage?)other).FirstOrDefault(),
    });

    public void Float(StudioPage page)
    {
        Change(page, tabs => tabs with { Pages = tabs.Pages.RemoveAll(other => other == page), Front = tabs.Pages.FirstOrDefault(other => other != page) });
        Where = (Where with { Outside = Where.Outside.Add(new ArrangedWindow(new WindowPlace(10, 20, 600, 400), new ArrangedTabs { Pages = [page], Front = page })) }).Mend();
    }

    public void Dock(StudioPage page)
    {
        Where = (Where with { Outside = Where.Outside.RemoveAll(window => ArrangementMending.TabsOf(window.Inside).Any(tabs => tabs.Pages.Contains(page))) }).Mend();
        Change(page, tabs => tabs with { IsTucked = false });
    }

    public void Tuck(StudioPage page) => Change(page, tabs => tabs with { IsTucked = true });

    public Arrangement Read() => Where;

    public void Arrange(Arrangement arrangement) => Where = arrangement;

    /// <summary>Somebody presses the cross of a panel.</summary>
    public void PressCross(StudioPage page)
    {
        Close(page);
        Closed?.Invoke(this, new PageWantedEventArgs(page));
    }

    private IEnumerable<(ArrangedTabs Tabs, bool IsOutside)> Everywhere()
        => ArrangementMending.TabsOf(Where.Inside).Select(tabs => (tabs, false)).Concat(Where.Outside.SelectMany(window => ArrangementMending.TabsOf(window.Inside)).Select(tabs => (tabs, true)));

    private void Change(StudioPage page, Func<ArrangedTabs, ArrangedTabs> change)
    {
        Where = Where with
        {
            Inside = In(Where.Inside),
            Outside = Where.Outside.Map(window => window with { Inside = In(window.Inside) }),
        };

        ArrangedPart In(ArrangedPart part) => part switch
        {
            ArrangedTabs tabs when tabs.Pages.Contains(page) => change(tabs),
            ArrangedSplit split => split with { Parts = split.Parts.Map(In) },
            _ => part,
        };
    }
}
