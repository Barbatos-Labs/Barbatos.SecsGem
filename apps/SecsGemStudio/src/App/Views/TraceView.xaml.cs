// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Specialized;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Barbatos.SecsGemStudio.Presentation.Running;

namespace Barbatos.SecsGemStudio.App.Views;

/// <summary>What happened in the run.</summary>
public partial class TraceView : UserControl
{
    private bool _isScrolling;
    private bool _isTheirs;

    /// <summary>Makes it.</summary>
    public TraceView()
    {
        InitializeComponent();
        ((INotifyCollectionChanged)Lines.Items).CollectionChanged += OnLinesChanged;
    }

    private TraceViewModel? Trace => DataContext as TraceViewModel;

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

                    if (Trace is { IsFollowing: true } && Lines.Items.Count > 0)
                    {
                        Lines.ScrollIntoView(Lines.Items[^1]);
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
            trace.IsFollowing = e.VerticalOffset + e.ViewportHeight >= e.ExtentHeight - 1;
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
