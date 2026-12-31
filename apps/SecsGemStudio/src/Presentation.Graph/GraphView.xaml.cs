// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Barbatos.SecsGemStudio.Domain.Graph;
using Nodify;
using Nodify.Events;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>The canvas.</summary>
public partial class GraphView : UserControl
{
    private const double ReadableZoom = 0.8;

    private Point _place;
    private bool _isToShowAll;

    // Where the canvas is when it shows all. Somebody who moves it wants it to stay where they have put it.
    private (Point Location, double Zoom)? _all;

    static GraphView()
    {
        // Otherwise a click beside the steps selects the first of them, and moves the picture there.
        NodifyEditor.AutoFocusFirstElement = false;
        NodifyEditor.AutoPanOnNodeFocus = false;
    }

    /// <summary>Makes it.</summary>
    public GraphView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Take(DataContext);
    }

    private ScenarioGraphViewModel? Graph => DataContext as ScenarioGraphViewModel;

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is ScenarioGraphViewModel old)
        {
            old.ShowPlace -= OnShowPlace;
            old.SearchWanted -= OnSearchWanted;
        }

        Take(e.NewValue);
    }

    private void Take(object? context)
    {
        if (context is ScenarioGraphViewModel graph)
        {
            graph.ShowPlace -= OnShowPlace;
            graph.ShowPlace += OnShowPlace;
            graph.SearchWanted -= OnSearchWanted;
            graph.SearchWanted += OnSearchWanted;
            Show(null);
        }
    }

    private void OnShowPlace(object? sender, ShowPlaceEventArgs e) => Show(e.Node);

    /// <summary>Shows a step or all of them, after the layout: what has just been added has no size before that.</summary>
    private void Show(NodeViewModel? node) => Dispatcher.InvokeAsync(
        () =>
        {
            if (node is null)
            {
                ShowAll();
                return;
            }

            var place = PlaceOf(node);
            var seen = new Rect(Editor.ViewportLocation, Editor.ViewportSize);

            if (Editor.ViewportZoom < ReadableZoom || !seen.Contains(place))
            {
                // Somebody who is taken to a step is to be able to read it.
                Editor.ViewportZoom = Math.Max(Editor.ViewportZoom, ReadableZoom);
                Editor.BringIntoView(new Point(place.X + (place.Width / 2), place.Y + (place.Height / 2)));
            }
        },
        DispatcherPriority.ContextIdle);

    private static Rect PlaceOf(NodeViewModel node) => new(node.Location.X, node.Location.Y, node.Extent.X, node.Extent.Y);

    /// <remarks>
    /// By the places of the steps, because the editor learns how far they go only when it has drawn them. A canvas on
    /// a page that is not shown yet has no size: it does this when it gets one.
    /// </remarks>
    private void ShowAll()
    {
        _isToShowAll = Editor.ActualWidth == 0;

        if (!_isToShowAll && Graph is { Nodes.Count: > 0 } graph)
        {
            var all = graph.Nodes.Select(PlaceOf).Aggregate(Rect.Union);
            all.Inflate(60, 60);
            Editor.FitToScreen(all);
            _all = (Editor.ViewportLocation, Editor.ViewportZoom);
            ShowMap();
        }
    }

    /// <summary>Whoever has not moved the canvas sees all of it in whatever room it has.</summary>
    private void OnEditorSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_isToShowAll || _all == (Editor.ViewportLocation, Editor.ViewportZoom))
        {
            Show(null);
        }
    }

    private void OnViewportUpdated(object sender, RoutedEventArgs e) => ShowMap();

    /// <summary>Shows the small picture of the whole for as long as a step is out of sight, and where it would not cover what is.</summary>
    private void ShowMap()
    {
        var seen = new Rect(Editor.ViewportLocation, Editor.ViewportSize);
        var isHidden = Graph is not { Nodes.Count: > 0 } graph || Editor.ActualWidth < 560 || Editor.ActualHeight < 320 || graph.Nodes.All(node => seen.Contains(PlaceOf(node)));
        MapPlace.Visibility = isHidden ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnMapZoom(object sender, ZoomEventArgs e) => Editor.ZoomAtPosition(e.Zoom, e.Location);

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.None || e.OriginalSource is TextBoxBase || Graph is not { HasScenario: true } graph)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Space:
                graph.WaitingPort = null;
                graph.QuickSearch.Begin(null);
                OpenSearch();
                e.Handled = true;
                break;

            case Key.F:
                Show(null);
                e.Handled = true;
                break;
        }
    }

    private void OnSearchWanted(object? sender, EventArgs e) => OpenSearch();

    private void OpenSearch()
    {
        _place = Editor.MouseLocation;
        Search.IsOpen = true;

        // The popup is a window of its own, which has the keyboard only after it is there.
        Dispatcher.InvokeAsync(() => Keyboard.Focus(SearchBox), DispatcherPriority.Input);
    }

    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Down:
            case Key.Up:
                Found.SelectedIndex = Math.Clamp(Found.SelectedIndex + (e.Key == Key.Down ? 1 : -1), 0, Math.Max(0, Found.Items.Count - 1));
                Found.ScrollIntoView(Found.SelectedItem);
                e.Handled = true;
                break;

            case Key.Enter:
                Choose();
                e.Handled = true;
                break;

            case Key.Escape:
                Search.IsOpen = false;
                e.Handled = true;
                break;
        }
    }

    private void OnFoundClick(object sender, MouseButtonEventArgs e) => Choose();

    private void Choose()
    {
        if (Found.SelectedItem is PaletteItem item && Graph is { } graph)
        {
            Search.IsOpen = false;
            graph.Add(item.Type, Snapped(_place), graph.WaitingPort);
            Editor.Focus();
        }
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(typeof(PaletteItem)) && Graph is { HasScenario: true } ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(typeof(PaletteItem)) is PaletteItem item)
        {
            Graph?.Add(item.Type, Snapped(Editor.GetLocationInsideEditor(e)));
            Editor.Focus();
        }
    }

    private CanvasPoint Snapped(Point place) => new(Editor.SnapToGrid(place.X), Editor.SnapToGrid(place.Y));
}
