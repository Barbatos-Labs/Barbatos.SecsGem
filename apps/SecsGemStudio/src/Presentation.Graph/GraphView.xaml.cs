// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Barbatos.SecsGemStudio.Domain.Graph;
using Barbatos.SecsGemStudio.Presentation.Dragging;
using Barbatos.SecsGemStudio.Presentation.Menus;
using Barbatos.Wpf.Aquarius.Composition;
using CommunityToolkit.Mvvm.Input;
using Nodify;
using Nodify.Interactivity;
using Nodify.Events;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>The canvas.</summary>
public partial class GraphView : UserControl
{
    private const double ReadableZoom = 0.8;

    private Point _place;
    private bool _isToShowAll;

    // How near to a side the canvas begins to move, how far it goes each time, and how near a port and a line are meant.
    private const double Side = 30;
    private const double Pace = 9;
    private const double PortReach = 14;
    private const double PortSize = 24;
    private const double LineReach = 9;

    // How far an arrow moves something, and how many times as far with Shift.
    private const double Cell = 10;
    private const double Farther = 5;

    // Whoever comes in from a list goes over a side as well, and wants the canvas to stay as it is.
    private static readonly TimeSpan BeforePan = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan BetweenPans = TimeSpan.FromMilliseconds(20);

    private readonly DispatcherTimer _pan;

    // What somebody holds over the canvas, and where.
    private (Dragged What, Point At)? _held;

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
        NodifyEditor.EnableCuttingLinePreview = true;

        // One key each, and none that somebody has to look up. Ctrl adds to what is selected, so Shift and Alt are free.
        var gestures = EditorGestures.Mappings.Editor;
        gestures.Selection.Append.Unbind();
        gestures.Selection.Remove.Unbind();
        gestures.Cutting.Value = new Nodify.Interactivity.MouseGesture(MouseAction.LeftClick, ModifierKeys.Alt, true);
        gestures.PushItems.Value = new Nodify.Interactivity.MouseGesture(MouseAction.LeftClick, ModifierKeys.Shift, true);

        // The arrows move what is selected here, and with Ctrl they go to the step beside it.
        gestures.Keyboard.NavigateSelection.Unbind();
        gestures.Keyboard.DragSelection.Unbind();
    }

    /// <summary>Makes it.</summary>
    public GraphView()
    {
        InitializeComponent();
        _pan = new DispatcherTimer(BeforePan, DispatcherPriority.Input, OnPan, Dispatcher) { IsEnabled = false };
        Editor.ItemsDragCompletedCommand = new RelayCommand(OnItemsDropped);
        DataContextChanged += OnDataContextChanged;
        Take(DataContext);
    }

    private ScenarioGraphViewModel? Graph => DataContext as ScenarioGraphViewModel;

    /// <summary>Lets the keys do something here.</summary>
    public void TakeKeyboard() => Dispatcher.InvokeAsync(() => Editor.Focus(), DispatcherPriority.Input);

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

            if (DragSource.IsDragging)
            {
                // What somebody aims at is not to go away under the pointer.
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
        if (e.OriginalSource is TextBoxBase || Graph is not { HasScenario: true } graph)
        {
            return;
        }

        if (SideOf(e.Key) is { } side)
        {
            e.Handled = Keyboard.Modifiers switch
            {
                ModifierKeys.None => graph.Nudge(side.X * Cell, side.Y * Cell),
                ModifierKeys.Shift => graph.Nudge(side.X * Cell * Farther, side.Y * Cell * Farther),
                ModifierKeys.Control => Go(graph, side),
                _ => false,
            };

            return;
        }

        if (Keyboard.Modifiers != ModifierKeys.None)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Space:
                graph.Ask();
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

    /// <summary>With the key it ends, however long somebody has held it down.</summary>
    private void OnPreviewKeyUp(object sender, KeyEventArgs e)
    {
        if (SideOf(e.Key) is not null)
        {
            Graph?.EndNudge();
        }
    }

    /// <summary>Whoever goes elsewhere with the key still down lets go of it there.</summary>
    private void OnLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => Graph?.EndNudge();

    private static bool Go(ScenarioGraphViewModel graph, (int X, int Y) side)
    {
        graph.EndNudge();
        graph.Go(side.X, side.Y);
        return true;
    }

    private static (int X, int Y)? SideOf(Key key) => key switch
    {
        Key.Left => (-1, 0),
        Key.Right => (1, 0),
        Key.Up => (0, -1),
        Key.Down => (0, 1),
        _ => null,
    };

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
            Graph?.AimMove(null, IsCopying);
        }
    }

    private void OnFrameMouseUp(object sender, MouseButtonEventArgs e) => (sender as UIElement)?.ReleaseMouseCapture();

    /// <summary>The mouse may be taken away as well as let go. Where the frame is by then is where it stays.</summary>
    private void OnFrameLost(object sender, MouseEventArgs e)
    {
        if (_grip is not null)
        {
            _grip = null;
            Graph?.EndCarry(IsCopying);
        }
    }

    /// <summary>Shows what can be done with what was clicked on. With the key it is about what is selected.</summary>
    private void OnMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (Graph is not { HasScenario: true } graph || Setup.Resolve(typeof(CanvasMenu)) is not CanvasMenu menu)
        {
            return;
        }

        e.Handled = true;

        if (e.CursorLeft >= 0)
        {
            var about = Around.Of(e.OriginalSource).OfType<FrameworkElement>().Select(element => element.DataContext).FirstOrDefault(context => context is PortViewModel or CanvasItemViewModel or EdgeViewModel or GroupViewModel);

            // A line is thin, and nobody has to hit it to the point.
            about ??= LineAt(new EllipseGeometry(Mouse.GetPosition(Editor), LineReach, LineReach));
            Menu.Show(menu.MenuAt(about, Snapped(Editor.MouseLocation)), Editor);
            return;
        }

        var item = graph.Items.FirstOrDefault(item => item.IsSelected);
        var area = graph.SelectedFrame?.Area ?? (item is null ? null : graph.PlaceOf(item));
        var place = area is { } known ? new Point(known.X, known.Bottom) : Middle;
        Menu.Show(
            menu.MenuAt((object?)graph.SelectedFrame ?? (object?)graph.SelectedLine ?? item, Snapped(place)),
            Editor,
            (Point)((place - Editor.ViewportLocation) * Editor.ViewportZoom));
    }

    private void OnSearchWanted(object? sender, SearchWantedEventArgs e)
    {
        _place = e.At is { } at ? new Point(at.X, at.Y) : Editor.MouseLocation;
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
            graph.Answer(item.Type, Snapped(_place));
            Editor.Focus();
        }
    }

    /// <summary>Gets a value indicating whether what is dragged stays where it was, as in the Explorer.</summary>
    private static bool IsCopying => Keyboard.Modifiers == ModifierKeys.Control;

    private void OnEditorMouseMove(object sender, MouseEventArgs e)
    {
        if (Editor.IsDragging && !Editor.IsPushingItems)
        {
            Graph?.AimMove(LineUnderStep(), IsCopying);
        }
    }

    private void OnItemsDropped()
    {
        if (Editor.IsPushingItems)
        {
            Graph?.EndPush();
        }
        else
        {
            Graph?.EndMove(IsCopying ? null : LineUnderStep(), IsCopying);
        }
    }

    /// <summary>Finds the line that the one step which is dragged lies on: with its middle, or where the pointer has it.</summary>
    private EdgeViewModel? LineUnderStep()
    {
        if (Graph is not { } graph || graph.Items.Where(item => item.IsSelected).Take(2).ToList() is not [NodeViewModel step])
        {
            return null;
        }

        var (from, zoom) = (Editor.ViewportLocation, Editor.ViewportZoom);
        var card = new Rect((step.Location.X - from.X) * zoom, (step.Location.Y - from.Y) * zoom, step.Extent.X * zoom, step.Extent.Y * zoom);
        card.Inflate(-card.Width / 4, -card.Height / 4);
        return LineAt(new EllipseGeometry(Mouse.GetPosition(Editor), LineReach, LineReach)) ?? LineAt(new RectangleGeometry(card));
    }

    /// <summary>Finds a line that goes through a place of the editor.</summary>
    private EdgeViewModel? LineAt(Geometry place)
    {
        EdgeViewModel? found = null;

        VisualTreeHelper.HitTest(
            Editor,
            element => element is ItemContainer or DecoratorContainer ? HitTestFilterBehavior.ContinueSkipSelfAndChildren : HitTestFilterBehavior.Continue,
            hit =>
            {
                found = hit.VisualHit is BaseConnection { DataContext: EdgeViewModel { IsHidden: false } line } ? line : null;
                return found is null ? HitTestResultBehavior.Continue : HitTestResultBehavior.Stop;
            },
            new GeometryHitTestParameters(place));

        return found;
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (DragSource.Of(e) is not { } what)
        {
            return;
        }

        var at = e.GetPosition(Editor);
        _held = (what, at);
        DragSource.Say(Aim(what, at), e);

        if (PanWay(at) == default)
        {
            _pan.IsEnabled = false;
        }
        else if (!_pan.IsEnabled)
        {
            _pan.Interval = BeforePan;
            _pan.IsEnabled = true;
        }
    }

    /// <summary>This is said between two elements of the canvas as well. Only if nothing follows it has left.</summary>
    private void OnDragLeave(object sender, DragEventArgs e)
    {
        _held = null;
        Dispatcher.InvokeAsync(
            () =>
            {
                if (_held is null)
                {
                    EndAim();
                }
            },
            DispatcherPriority.Background);
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (DragSource.Of(e) is { } what)
        {
            var aim = Aim(what, e.GetPosition(Editor));
            EndAim();
            DragSource.Say(aim, e);
            Editor.Focus();
            Menu.Drop(aim, Editor);
        }
    }

    private DropAim Aim(Dragged what, Point at)
    {
        var place = Editor.ViewportLocation + ((Vector)at / Editor.ViewportZoom);
        return Graph!.Aim(
            what,
            Snapped(place),
            LineAt(new EllipseGeometry(at, LineReach, LineReach)),

            // From far away a step is hardly larger than that, and it is the step that somebody can still aim at.
            Math.Min(PortReach / Editor.ViewportZoom, PortSize));
    }

    private void EndAim()
    {
        _held = null;
        _pan.IsEnabled = false;
        Graph?.EndAim();
    }

    /// <summary>Whoever holds something at a side of the canvas wants to go on that way.</summary>
    private Vector PanWay(Point at) => new(
        at.X < Side ? -Pace : at.X > Editor.ActualWidth - Side ? Pace : 0,
        at.Y < Side ? -Pace : at.Y > Editor.ActualHeight - Side ? Pace : 0);

    private void OnPan(object? sender, EventArgs e)
    {
        if (_held is { } held)
        {
            _pan.Interval = BetweenPans;
            Editor.ViewportLocation += PanWay(held.At) / Editor.ViewportZoom;
            Aim(held.What, held.At);
        }
    }

    private CanvasPoint Snapped(Point place) => new(Editor.SnapToGrid(place.X), Editor.SnapToGrid(place.Y));
}
