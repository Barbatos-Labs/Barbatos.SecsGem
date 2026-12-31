// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;
using AvalonDock;
using AvalonDock.Controls;
using AvalonDock.Layout;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Presentation.Arranging;

namespace Barbatos.SecsGemStudio.Presentation.Docking;

/// <summary>The panels of the window: beside one another, behind one another, at an edge, or in windows of their own.</summary>
/// <remarks>
/// AvalonDock moves and draws them. It keeps a tree of its own that changes with each drag, and here it is made out of
/// an <see cref="Arrangement"/> and read back into one, so that nobody else has to know it. A panel is the same object
/// for as long as the window is there: only what holds it is new.
/// </remarks>
[ContentProperty(nameof(Panels))]
public sealed class DockedPanels : Decorator, IPanels
{
    private const double SmallestWidth = 150;
    private const double SmallestHeight = 80;
    private const double UsualWidth = 320;
    private const double UsualHeight = 260;

    private readonly DockingManager _manager;
    private readonly Dictionary<StudioPage, LayoutAnchorable> _all = [];
    private readonly HashSet<Window> _met = [];
    private bool _isByUs;

    /// <summary>Makes it.</summary>
    public DockedPanels()
    {
        _manager = new DockingManager
        {
            Theme = new StudioTheme(),
            AllowMixedOrientation = true,
            AllowAnchorRightClickContextMenu = false,
            IgnoreTabControlKeyBindings = true,
            ShowNavigator = false,
            ShowSystemMenu = false,
            GridSplitterWidth = 4,
            GridSplitterHeight = 4,
        };
        _manager.AnchorableHidden += OnHidden;
        _manager.LayoutFloatingWindowControlCreated += (_, _) => MeetWindows();
        _manager.LayoutFloatingWindowControlClosed += (_, e) => _met.Remove(e.LayoutFloatingWindowControl);
        _manager.Loaded += (_, _) => MeetWindows();
        Child = _manager;
    }

    /// <inheritdoc/>
    public event EventHandler<PageWantedEventArgs>? Closed;

    /// <summary>Occurs when a panel has got a window of its own, before that is seen.</summary>
    public event EventHandler<WindowOpenedEventArgs>? WindowOpened;

    /// <summary>Gets the panels. All of them are here before the first arrangement.</summary>
    public Collection<DockedPanel> Panels { get; } = [];

    /// <summary>Gets the windows that panels have for themselves.</summary>
    public IEnumerable<Window> Windows => _manager.FloatingWindows;

    /// <inheritdoc/>
    public PanelState StateOf(StudioPage page) => !_all.TryGetValue(page, out var panel) || panel.IsHidden ? PanelState.Closed
        : panel.IsAutoHidden ? PanelState.Tucked
        : IsOutside(panel) ? PanelState.Floating
        : PanelState.Docked;

    /// <inheritdoc/>
    public bool CanTuck(StudioPage page) => _all.TryGetValue(page, out var panel) && panel.Parent is LayoutAnchorablePane && !IsOutside(panel);

    /// <inheritdoc/>
    public void Show(StudioPage page)
    {
        var panel = _all[page];

        if (panel.IsHidden)
        {
            // Its place may have gone to the edge in the meantime, and it goes where the others are.
            if (PlaceBefore(panel) is LayoutAnchorablePane pane && TuckedOf(pane).FirstOrDefault() is { } tucked)
            {
                ((ILayoutPreviousContainer)panel).PreviousContainer = tucked;
            }

            panel.Show();
        }
        else if (panel.IsAutoHidden)
        {
            panel.IsActive = true;
        }
        else
        {
            // The keyboard stays where it is: most often it is a guide or a menu that points here.
            panel.IsSelected = true;
        }

        if (WindowOf(panel) is { IsVisible: true } window)
        {
            window.Activate();
        }
    }

    /// <inheritdoc/>
    public void Close(StudioPage page)
    {
        if (_all.TryGetValue(page, out var panel) && !panel.IsHidden)
        {
            ByUs(panel.Hide);
        }
    }

    /// <inheritdoc/>
    public void Float(StudioPage page)
    {
        var panel = _all[page];

        if (panel.IsAutoHidden)
        {
            panel.ToggleSingleAutoHide();
            UpdateLayout();
        }

        if (panel.IsHidden || IsOutside(panel))
        {
            return;
        }

        // Where it was and a little smaller, so that it is seen to be in front of it, and never over the edge of this window.
        if (PaneOf(page) is { } pane && PresentationSource.FromVisual(pane) is { CompositionTarget: { } target })
        {
            var (at, first) = (OnScreen(pane, new Point(36, 36)), OnScreen(this, default));
            var (width, height) = (Math.Max(pane.ActualWidth - 72, 460), Math.Max(pane.ActualHeight - 72, 320));
            (panel.FloatingWidth, panel.FloatingHeight) = (width, height);
            panel.FloatingLeft = Math.Max(first.X, Math.Min(at.X, first.X + ActualWidth - width));
            panel.FloatingTop = Math.Max(first.Y, Math.Min(at.Y, first.Y + ActualHeight - height));

            Point OnScreen(Visual visual, Point point) => target.TransformFromDevice.Transform(visual.PointToScreen(point));
        }

        panel.Float();
    }

    /// <inheritdoc/>
    public void Dock(StudioPage page)
    {
        var panel = _all[page];

        if (panel.IsAutoHidden)
        {
            panel.ToggleAutoHide();
        }
        else if (IsOutside(panel))
        {
            if (PlaceBefore(panel) is { } before && before.Root == _manager.Layout && !IsOutside(before))
            {
                panel.Dock();
            }
            else
            {
                // It was in that window when Studio began, and nobody knows where it was before: it goes where such a panel belongs.
                var where = Read();
                Arrange((where with { Outside = where.Outside.Map(window => window with { Inside = Without(window.Inside, page) }) }).Mend());
                Show(page);
            }
        }
    }

    /// <inheritdoc/>
    public void Tuck(StudioPage page)
    {
        if (CanTuck(page) && _all[page].Parent is LayoutAnchorablePane pane)
        {
            var seen = PaneOf(page);
            Tuck(pane, seen?.ActualWidth ?? 0, seen?.ActualHeight ?? 0);
        }
    }

    /// <summary>Leaves only the name of a panel if all of it is seen, and puts it back otherwise.</summary>
    public void TurnTuck(StudioPage page)
    {
        if (StateOf(page) == PanelState.Docked)
        {
            Tuck(page);
        }
        else
        {
            Dock(page);
        }
    }

    /// <summary>Gets what a panel is in with the others that are in the same place, heads and all, or null if it is not in this window.</summary>
    public FrameworkElement? PaneOf(StudioPage page)
    {
        return _all.TryGetValue(page, out var panel) && panel.Parent is { } parent ? In(_manager) : null;

        FrameworkElement? In(DependencyObject element)
        {
            if (element is LayoutAnchorablePaneControl or LayoutDocumentPaneControl && ((ILayoutControl)element).Model == parent)
            {
                return (FrameworkElement)element;
            }

            return Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(element)).Select(index => In(VisualTreeHelper.GetChild(element, index))).FirstOrDefault(found => found is not null);
        }
    }

    /// <inheritdoc/>
    public Arrangement Read()
    {
        var hidden = _all.Where(one => one.Value.IsHidden).ToList();

        return new Arrangement
        {
            Inside = Part(_manager.Layout.RootPanel, isInRows: false) ?? new ArrangedTabs { Pages = [], IsMiddle = true },
            Outside = _manager.Layout.FloatingWindows.OfType<LayoutAnchorableFloatingWindow>().Select(OfWindow).OfType<ArrangedWindow>().ToValueList(),
        };

        ArrangedWindow? OfWindow(LayoutAnchorableFloatingWindow model)
            => model.RootPanel is { } root && Part(root, isInRows: false) is { } inside ? new ArrangedWindow(PlaceOf(model), inside) : null;

        ArrangedPart? Part(ILayoutElement element, bool isInRows)
        {
            var part = element switch
            {
                LayoutAnchorablePane pane => Tabs(pane, pane.SelectedContentIndex),
                LayoutDocumentPane pane => Tabs(pane, pane.SelectedContentIndex) with { IsMiddle = true },
                ILayoutOrientableGroup group => Split(group),
                _ => null,
            };

            return part is null || LengthOf(element, isInRows) is not { } length ? part : part with { Size = length.Value, IsFixed = length.IsAbsolute };
        }

        ArrangedPart? Split(ILayoutOrientableGroup group)
        {
            var isRows = group.Orientation == Orientation.Vertical;
            var parts = group.Children.Select(child => Part(child, isRows)).OfType<ArrangedPart>().ToValueList();
            return parts.Count switch
            {
                0 => null,
                1 => parts[0],
                _ => new ArrangedSplit { Parts = parts, IsRows = isRows },
            };
        }

        ArrangedTabs Tabs(ILayoutGroup pane, int front)
        {
            // At the edge there is something else that holds them, and that knows which place they came from.
            var tucked = TuckedOf(pane).ToList();
            var open = pane.Children.Concat(tucked.SelectMany(group => group.Children)).OfType<LayoutAnchorable>().Select(PageOf).ToList();
            var pages = open.ToList();
            var closed = hidden.Where(one => PlaceBefore(one.Value) is { } before && (before == pane || tucked.Contains(before))).OrderBy(one => one.Value.PreviousContainerIndex).ToList();

            foreach (var (page, panel) in closed)
            {
                pages.Insert(Math.Clamp(panel.PreviousContainerIndex, 0, pages.Count), page);
            }

            return new ArrangedTabs
            {
                Pages = pages.ToValueList(),
                Closed = pages.Where(page => !open.Contains(page)).ToValueList(),
                Front = pane.Children.ElementAtOrDefault(front) is LayoutAnchorable shown ? PageOf(shown) : open.Count > 0 ? open[0] : null,
                IsTucked = pane.ChildrenCount == 0 && open.Count > 0,
            };
        }
    }

    /// <inheritdoc/>
    public void Arrange(Arrangement arrangement)
    {
        ArgumentNullException.ThrowIfNull(arrangement);
        _all.Clear();

        foreach (var panel in Panels)
        {
            var held = new LayoutAnchorable
            {
                ContentId = panel.Page.ToString(),
                Content = panel,
                CanClose = false,
                CanHide = true,
                AutoHideWidth = UsualWidth,
                AutoHideHeight = UsualHeight,
                AutoHideMinWidth = SmallestWidth,
                AutoHideMinHeight = SmallestHeight,
            };
            BindingOperations.SetBinding(held, LayoutContent.TitleProperty, new Binding(nameof(DockedPanel.Title)) { Source = panel });
            _all.Add(panel.Page, held);
        }

        List<(ArrangedTabs Where, ILayoutContentSelector Pane)> panes = [];
        var inside = Inside(arrangement.Inside, isInRows: false);
        var root = new LayoutRoot { RootPanel = inside as LayoutPanel ?? new LayoutPanel((ILayoutPanelElement)inside) };

        foreach (var window in arrangement.Outside)
        {
            var outside = Outside(window.Inside, isInRows: false);
            var group = outside as LayoutAnchorablePaneGroup ?? new LayoutAnchorablePaneGroup((LayoutAnchorablePane)outside);
            var place = window.Place;
            (group.FloatingLeft, group.FloatingTop, group.FloatingWidth, group.FloatingHeight, group.IsMaximized) = (place.Left, place.Top, place.Width, place.Height, place.IsMaximized);
            root.FloatingWindows.Add(new LayoutAnchorableFloatingWindow { RootPanel = group });
        }

        // They have been in their places before they are closed or go to the edge. So they know where to go back to.
        foreach (var (where, pane) in panes)
        {
            foreach (var page in where.Closed)
            {
                _all[page].Hide();
            }

            if (where.IsTucked && pane is LayoutAnchorablePane side)
            {
                Tuck(side, side.DockWidth.IsAbsolute ? side.DockWidth.Value : 0, side.DockHeight.IsAbsolute ? side.DockHeight.Value : 0);
            }
            else if (where.Front is { } front)
            {
                pane.SelectedContentIndex = pane.IndexOf(_all[front]);
            }
        }

        _met.Clear();
        ByUs(() => _manager.Layout = root);
        MeetWindows();

        ILayoutElement Inside(ArrangedPart part, bool isInRows) => part switch
        {
            ArrangedSplit split when ArrangementMending.TabsOf(split).All(tabs => tabs.IsMiddle) => Sized(Splitting(new LayoutDocumentPaneGroup(), split, Inside), part, isInRows),
            ArrangedSplit split => Sized(Splitting(new LayoutPanel(), split, Inside), part, isInRows),
            ArrangedTabs { IsMiddle: true } tabs => Sized(
                new LayoutDocumentPaneGroup(Holding(new LayoutDocumentPane { DockMinWidth = SmallestWidth, DockMinHeight = SmallestHeight }, tabs)), part, isInRows),
            _ => Side((ArrangedTabs)part, isInRows),
        };

        ILayoutElement Outside(ArrangedPart part, bool isInRows)
            => part is ArrangedSplit split ? Sized(Splitting(new LayoutAnchorablePaneGroup(), split, Outside), part, isInRows) : Side((ArrangedTabs)part, isInRows);

        ILayoutElement Side(ArrangedTabs tabs, bool isInRows)
            => Sized(Holding(new LayoutAnchorablePane { DockMinWidth = SmallestWidth, DockMinHeight = SmallestHeight }, tabs), tabs, isInRows);

        TPane Holding<TPane>(TPane pane, ArrangedTabs tabs)
            where TPane : ILayoutGroup, ILayoutContentSelector
        {
            foreach (var page in tabs.Pages)
            {
                pane.InsertChildAt(pane.ChildrenCount, _all[page]);
            }

            panes.Add((tabs, pane));
            return pane;
        }
    }

    private static TGroup Splitting<TGroup>(TGroup group, ArrangedSplit split, Func<ArrangedPart, bool, ILayoutElement> make)
        where TGroup : ILayoutOrientableGroup
    {
        group.Orientation = split.IsRows ? Orientation.Vertical : Orientation.Horizontal;

        foreach (var part in split.Parts)
        {
            group.InsertChildAt(group.ChildrenCount, make(part, split.IsRows));
        }

        return group;
    }

    private static LayoutPositionableGroup<TChild> Sized<TChild>(LayoutPositionableGroup<TChild> group, ArrangedPart part, bool isInRows)
        where TChild : class, ILayoutElement
    {
        var length = new GridLength(part.Size, part.IsFixed ? GridUnitType.Pixel : GridUnitType.Star);

        if (isInRows)
        {
            group.DockHeight = length;
        }
        else
        {
            group.DockWidth = length;
        }

        return group;
    }

    /// <summary>Gets how much of what it is in something takes, or null for what has no size of its own.</summary>
    private static GridLength? LengthOf(ILayoutElement element, bool isInRows)
    {
        return element switch
        {
            LayoutPanel panel => Of(panel),
            LayoutDocumentPaneGroup group => Of(group),
            LayoutDocumentPane pane => Of(pane),
            LayoutAnchorablePaneGroup group => Of(group),
            LayoutAnchorablePane pane => Of(pane),
            _ => null,
        };

        GridLength Of<TChild>(LayoutPositionableGroup<TChild> group)
            where TChild : class, ILayoutElement
            => isInRows ? group.DockHeight : group.DockWidth;
    }

    private static StudioPage PageOf(LayoutAnchorable panel) => ((DockedPanel)panel.Content).Page;

    private static bool IsOutside(ILayoutElement element) => element.FindParent<LayoutFloatingWindow>() is not null;

    /// <summary>Gets where a panel was before it was closed, or before it had a window of its own.</summary>
    private static ILayoutContainer? PlaceBefore(ILayoutPreviousContainer panel) => panel.PreviousContainer;

    private static ArrangedPart Without(ArrangedPart part, StudioPage page) => part switch
    {
        ArrangedTabs tabs => tabs with { Pages = tabs.Pages.RemoveAll(other => other == page) },
        ArrangedSplit split => split with { Parts = split.Parts.Map(inner => Without(inner, page)) },
        _ => part,
    };

    /// <summary>Leaves only the names of what is in a place. When one of them is opened, it is as large as the place was.</summary>
    private static void Tuck(LayoutAnchorablePane pane, double width, double height)
    {
        if (pane.Children.FirstOrDefault() is not { } first)
        {
            return;
        }

        foreach (var panel in pane.Children)
        {
            (panel.AutoHideWidth, panel.AutoHideHeight) = (width > 0 ? width : UsualWidth, height > 0 ? height : UsualHeight);
        }

        var side = EdgeOf(pane);
        first.ToggleAutoHide();

        // AvalonDock asks only the group that it is in. What is at the top of a column on the left would go to the top of the window.
        if (side is { } edge && first.Parent is LayoutAnchorGroup group && group.Root is LayoutRoot root && Edge(root, edge) is var there && group.Parent != there)
        {
            (group.Parent as LayoutAnchorSide)?.Children.Remove(group);
            there.Children.Add(group);
        }

        static LayoutAnchorSide Edge(LayoutRoot root, AnchorSide side) => side switch
        {
            AnchorSide.Left => root.LeftSide,
            AnchorSide.Right => root.RightSide,
            AnchorSide.Top => root.TopSide,
            _ => root.BottomSide,
        };
    }

    /// <summary>Gets on which side of the work a place is, or null if there is no work to say so.</summary>
    private static AnchorSide? EdgeOf(LayoutAnchorablePane pane)
    {
        for (ILayoutElement? part = (pane.Root as LayoutRoot)?.RootPanel; part is ILayoutOrientableGroup group;)
        {
            var parts = group.Children.ToList();
            var (own, work) = (parts.FindIndex(child => child == pane || child.Descendents().Contains(pane)), parts.FindIndex(child => child.Descendents().OfType<LayoutDocumentPane>().Any()));

            if (own < 0 || work < 0)
            {
                return null;
            }

            if (own != work)
            {
                return group.Orientation == Orientation.Vertical ? (own < work ? AnchorSide.Top : AnchorSide.Bottom) : own < work ? AnchorSide.Left : AnchorSide.Right;
            }

            part = parts[own];
        }

        return null;
    }

    /// <summary>Gets what holds the names of those at the edge that were in a place.</summary>
    private IEnumerable<LayoutAnchorGroup> TuckedOf(ILayoutContainer pane)
        => _manager.Layout.Descendents().OfType<LayoutAnchorGroup>().Where(group => PlaceBefore(group) == pane);

    private Window? WindowOf(ILayoutElement panel)
        => panel.FindParent<LayoutFloatingWindow>() is { } model ? _manager.FloatingWindows.FirstOrDefault(window => window.Model == model) : null;

    private WindowPlace PlaceOf(LayoutAnchorableFloatingWindow model)
    {
        // Before it was seen for the first time it is where it is to come up.
        if (_manager.FloatingWindows.FirstOrDefault(window => window.Model == model) is not { IsLoaded: true } window)
        {
            var group = model.RootPanel;
            return new WindowPlace(group.FloatingLeft, group.FloatingTop, group.FloatingWidth, group.FloatingHeight, group.IsMaximized);
        }

        return window.WindowState == WindowState.Normal
            ? new WindowPlace(window.Left, window.Top, window.ActualWidth, window.ActualHeight)
            : new WindowPlace(window.RestoreBounds.Left, window.RestoreBounds.Top, window.RestoreBounds.Width, window.RestoreBounds.Height, window.WindowState == WindowState.Maximized);
    }

    /// <summary>Tells of windows that nobody has been told of yet. Some come with an arrangement, and there is no event for those.</summary>
    private void MeetWindows()
    {
        foreach (var window in _manager.FloatingWindows.Where(_met.Add).ToList())
        {
            WindowOpened?.Invoke(this, new WindowOpenedEventArgs(window));
        }
    }

    private void ByUs(Action act)
    {
        var before = _isByUs;
        _isByUs = true;

        try
        {
            act();
        }
        finally
        {
            _isByUs = before;
        }
    }

    private void OnHidden(object? sender, AnchorableHiddenEventArgs e)
    {
        if (!_isByUs)
        {
            Closed?.Invoke(this, new PageWantedEventArgs(PageOf(e.Anchorable)));
        }
    }
}
