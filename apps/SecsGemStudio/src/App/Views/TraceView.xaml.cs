// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Barbatos.SecsGemStudio.Presentation.Graph;
using Barbatos.SecsGemStudio.Presentation.Running;

namespace Barbatos.SecsGemStudio.App.Views;

/// <summary>What happened in the run.</summary>
public partial class TraceView : UserControl, IHasSearch
{
    /// <summary>Which column of the trace a column of the list is.</summary>
    public static readonly DependencyProperty ColumnProperty = DependencyProperty.RegisterAttached("Column", typeof(TraceColumn), typeof(TraceView), new PropertyMetadata(TraceColumn.Time));

    /// <summary>An arrow, if the lines are in the order of the column.</summary>
    public static readonly DependencyProperty WayProperty = DependencyProperty.RegisterAttached("Way", typeof(string), typeof(TraceView), new PropertyMetadata(string.Empty));

    /// <summary>How wide it has to be for what a line says to be beside the lines.</summary>
    private const double Wide = 640;

    /// <summary>How low it may be before that is better than below them after all.</summary>
    private const double Low = 260;

    private bool _isStacked;
    private bool _isScrolling;
    private bool _isTheirs;

    /// <summary>Makes it.</summary>
    public TraceView()
    {
        // The view gets what it shows while it is made.
        DataContextChanged += OnDataContextChanged;
        InitializeComponent();
        ((INotifyCollectionChanged)Lines.Items).CollectionChanged += OnLinesChanged;
        ShowWay();
    }

    private TraceViewModel? Trace => DataContext as TraceViewModel;

    /// <inheritdoc/>
    public void BeginSearch()
    {
        SearchBox.Focus();
        SearchBox.SelectAll();
    }

    /// <summary>Gets which column of the trace a column of the list is.</summary>
    public static TraceColumn GetColumn(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (TraceColumn)element.GetValue(ColumnProperty);
    }

    /// <summary>Sets which column of the trace a column of the list is.</summary>
    public static void SetColumn(DependencyObject element, TraceColumn value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(ColumnProperty, value);
    }

    /// <summary>Gets the arrow of a column.</summary>
    public static string GetWay(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (string)element.GetValue(WayProperty);
    }

    /// <summary>Sets the arrow of a column.</summary>
    public static void SetWay(DependencyObject element, string value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(WayProperty, value);
    }

    /// <inheritdoc/>
    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);

        if ((ActualWidth < Wide && ActualHeight > Low) != _isStacked)
        {
            _isStacked = !_isStacked;
            var (columns, rows) = (Whole.ColumnDefinitions, Whole.RowDefinitions);
            (columns[1].Width, columns[2].Width, columns[2].MinWidth) = _isStacked ? (new GridLength(0), new GridLength(0), 0) : (new GridLength(4), new GridLength(1, GridUnitType.Star), 160);
            (rows[0].Height, rows[1].Height, rows[2].Height) = _isStacked
                ? (new GridLength(3, GridUnitType.Star), new GridLength(4), new GridLength(2, GridUnitType.Star))
                : (new GridLength(1, GridUnitType.Star), new GridLength(0), new GridLength(0));
            columns[0].Width = new GridLength(3, GridUnitType.Star);
            Between.ResizeDirection = _isStacked ? GridResizeDirection.Rows : GridResizeDirection.Columns;

            foreach (var (part, place) in new[] { ((UIElement)Between, 1), (Body, 2) })
            {
                Grid.SetColumn(part, _isStacked ? 0 : place);
                Grid.SetRow(part, _isStacked ? place : 0);
            }
        }
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        (e.OldValue as INotifyPropertyChanged)?.PropertyChanged -= OnTraceChanged;
        (e.NewValue as INotifyPropertyChanged)?.PropertyChanged += OnTraceChanged;
        ShowWay();
    }

    private void OnTraceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TraceViewModel.SortedBy) or nameof(TraceViewModel.IsDescending))
        {
            ShowWay();
        }
    }

    private void ShowWay()
    {
        foreach (var column in (Lines?.View as GridView)?.Columns ?? [])
        {
            SetWay(column, Trace is { } trace && GetColumn(column) == trace.SortedBy ? (trace.IsDescending ? "▼" : "▲") : string.Empty);
        }
    }

    private void OnHeadClicked(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not GridViewColumnHeader { Column: { } column } || Trace is not { } trace)
        {
            return;
        }

        trace.SortCommand.Execute(GetColumn(column));

        // Who puts lines in order wants to see the first ones, unless the line that is selected is somewhere else.
        if (trace.Selected is null && !(trace.IsFollowing && trace.Newest == TraceEnd.Bottom) && Lines.Items.Count > 0)
        {
            Lines.ScrollIntoView(Lines.Items[0]);
        }
    }

    /// <summary>A line can be selected on the canvas and on the floor as well, and is then somewhere in a long list.</summary>
    private void OnLineSelected(object sender, SelectionChangedEventArgs e)
    {
        if (Lines.SelectedItem is { } line)
        {
            Dispatcher.InvokeAsync(
                () =>
                {
                    if (Lines.SelectedItem == line)
                    {
                        Lines.ScrollIntoView(line);
                    }
                },
                DispatcherPriority.Background);
        }
    }

    /// <summary>Shows the last line, once for all that came together.</summary>
    private void OnLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (Trace is { IsFollowing: true } && !_isScrolling)
        {
            _isScrolling = true;

            Dispatcher.InvokeAsync(
                () =>
                {
                    _isScrolling = false;

                    if (Trace is { IsFollowing: true, Newest: not TraceEnd.Anywhere and var newest } && Lines.Items.Count > 0)
                    {
                        Lines.ScrollIntoView(newest == TraceEnd.Top ? Lines.Items[0] : Lines.Items[^1]);
                    }
                },
                DispatcherPriority.Background);
        }
    }

    /// <summary>
    /// Somebody who scrolls up wants to read, and somebody who goes back to the end wants to follow again. The list
    /// scrolls by itself as well, when it is filled or filtered, and that says nothing.
    /// </summary>
    private void OnScrolled(object sender, ScrollChangedEventArgs e)
    {
        if (_isTheirs && Trace is { } trace)
        {
            _isTheirs = false;
            trace.IsFollowing = trace.Newest switch
            {
                TraceEnd.Top => e.VerticalOffset < 1,
                TraceEnd.Bottom => e.VerticalOffset + e.ViewportHeight >= e.ExtentHeight - 1,
                _ => trace.IsFollowing,
            };
        }
    }

    private void OnMouseWheel(object sender, MouseWheelEventArgs e) => _isTheirs = true;

    private void OnScrollBar(object sender, ScrollEventArgs e) => _isTheirs = true;

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Home or Key.End)
        {
            _isTheirs = true;
        }
    }
}
