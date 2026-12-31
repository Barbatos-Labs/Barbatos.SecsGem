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

    // The frame that is in somebody's hand, and where on the canvas they took it.
    private (GroupViewModel Frame, Point From)? _grip;

    // Where the canvas is when it shows all. Somebody who moves it wants it to stay where they have put it.
    private (Point Location, double Zoom)? _all;

    static GraphView()
    {
        // Otherwise a click beside the steps selects the first of them, and moves the picture there.
        NodifyEditor.AutoFocusFirstElement = false;
        NodifyEditor.AutoPanOnNodeFocus = false;

        // It would only draw what is dragged somewhere else and say at the end where that was. The frame around it and the notes about it are to go along.
        NodifyEditor.EnableDraggingContainersOptimizations = false;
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

    private void OnShowPlace(object? sender, ShowPlaceEventArgs e) => Show(e.Item);

    /// <summary>Shows a step, a note or everything, after the layout: what has just been added has no size before that.</summary>
    private void Show(CanvasItemViewModel? item) => Dispatcher.InvokeAsync(
        () =>
        {
            if (item is null || Graph is not { } graph)
            {
                ShowAll();
                return;
            }

            var place = Of(graph.PlaceOf(item));
            var seen = new Rect(Editor.ViewportLocation, Editor.ViewportSize);

            if (Editor.ViewportZoom < ReadableZoom || !seen.Contains(place))
            {
                // Somebody who is taken to a step is to be able to read it.
                Editor.ViewportZoom = Math.Max(Editor.ViewportZoom, ReadableZoom);
                Editor.BringIntoView(new Point(place.X + (place.Width / 2), place.Y + (place.Height / 2)));
            }
        },
        DispatcherPriority.ContextIdle);

    private static Rect Of(CanvasArea area) => new(area.X, area.Y, area.Width, area.Height);

    /// <remarks>
    /// By the places of the steps, because the editor learns how far they go only when it has drawn them. A canvas on
    /// a page that is not shown yet has no size: it does this when it gets one.
    /// </remarks>
    private void ShowAll()
    {
        _isToShowAll = Editor.ActualWidth == 0;

        if (!_isToShowAll && Graph is { Nodes.Count: > 0 } graph)
        {
            var all = graph.Places.Select(Of).Aggregate(Rect.Union);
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
        var isHidden = Graph is not { Nodes.Count: > 0 } graph || Editor.ActualWidth < 560 || Editor.ActualHeight < 320 || graph.Places.All(place => seen.Contains(Of(place)));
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

            case Key.N:
                // On a step it is about that step. What the mouse is not over has no place under it.
                var place = Editor.IsMouseOver ? Editor.MouseLocation : Middle;
                graph.AddNote(Snapped(place), graph.StepAt(new CanvasPoint(place.X, place.Y)));
                e.Handled = true;
                break;
        }
    }

    private Point Middle => new(Editor.ViewportLocation.X + (Editor.ViewportSize.Width / 2), Editor.ViewportLocation.Y + (Editor.ViewportSize.Height / 2));

    private void OnNoteClick(object sender, RoutedEventArgs e)
    {
        if (Graph is { } graph)
        {
            var selected = graph.Nodes.Where(node => node.IsSelected).Take(2).ToList();
            graph.AddNote(Snapped(Middle), selected is [var step] ? step : null);
        }
    }

    private void OnNoteMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2 && sender is FrameworkElement { DataContext: NoteViewModel note })
        {
            Graph?.WriteOn(note);
            e.Handled = true;
        }
    }

    private void OnNoteCornerDrag(object sender, DragDeltaEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: NoteViewModel note })
        {
            // From how high it is seen, which is more than it was made if there is much on it.
            note.Resize(note.Width + e.HorizontalChange, note.Extent.Y + e.VerticalChange);
        }
    }

    private void OnNoteCornerDragged(object sender, DragCompletedEventArgs e) => ((sender as FrameworkElement)?.DataContext as NoteViewModel)?.EndResize();

    /// <summary>The keys of the canvas work where the mouse is, unless somebody is writing somewhere else.</summary>
    private void OnEditorMouseEnter(object sender, MouseEventArgs e)
    {
        if (Keyboard.FocusedElement is not (TextBoxBase or ComboBox or ComboBoxItem) && !Editor.IsKeyboardFocusWithin)
        {
            Editor.Focus();
        }
    }

    /// <summary>A click beside everything selects nothing. The editor says that of what it selects itself, and a frame is not among that.</summary>
    private void OnEditorMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!Around.Of(e.OriginalSource).Any(around => around is ItemContainer or DecoratorContainer or BaseConnection))
        {
            Graph?.LeaveFrame();
        }
    }

    private void OnFold(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is GroupViewModel frame)
        {
            frame.IsCollapsed = !frame.IsCollapsed;
        }
    }

    private void OnFrameNameMouseDown(object sender, MouseButtonEventArgs e) => Take(sender, e, frame => frame.BeginWriting());

    private void OnFrameCardMouseDown(object sender, MouseButtonEventArgs e) => Take(sender, e, frame => frame.IsCollapsed = false);

    private void OnFrameMouseDown(object sender, MouseButtonEventArgs e) => Take(sender, e, null);

    private void Take(object sender, MouseButtonEventArgs e, Action<GroupViewModel>? twice)
    {
        if (sender is not FrameworkElement { DataContext: GroupViewModel frame } handle || Graph is not { } graph)
        {
            return;
        }

        e.Handled = true;
        Editor.Focus();
        graph.Select(frame);

        if (e.ClickCount == 2 && twice is not null)
        {
            twice(frame);
        }
        else if (handle.CaptureMouse())
        {
            _grip = (frame, Editor.GetLocationInsideEditor(e));
            graph.BeginCarry(frame);
        }
    }

    private void OnFrameMouseMove(object sender, MouseEventArgs e)
    {
        if (_grip is { } grip)
        {
            var way = Editor.GetLocationInsideEditor(e) - grip.From;
            Graph?.Carry(Editor.SnapToGrid(way.X), Editor.SnapToGrid(way.Y));
        }
    }

    private void OnFrameMouseUp(object sender, MouseButtonEventArgs e) => (sender as UIElement)?.ReleaseMouseCapture();

    /// <summary>The mouse may be taken away as well as let go. Where the frame is by then is where it stays.</summary>
    private void OnFrameLost(object sender, MouseEventArgs e)
    {
        if (_grip is not null)
        {
            _grip = null;
            Graph?.EndCarry();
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
