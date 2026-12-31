// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Barbatos.SecsGemStudio.Presentation.Dragging;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>What stands beside the pointer while somebody drags: what it is, and what happens if it is let go here.</summary>
public partial class DragLabel : Popup
{
    // The pointer is not to be over it: what is under it could take nothing then.
    private const double Away = 18;

    private readonly Window _window;
    private bool _isOver;

    /// <summary>Makes it.</summary>
    /// <param name="window">The window that somebody drags in.</param>
    /// <param name="title">What is dragged.</param>
    public DragLabel(Window window, string title)
    {
        ArgumentNullException.ThrowIfNull(window);
        InitializeComponent();
        _window = window;
        PlacementTarget = window;
        What.Text = title;
        window.PreviewDragOver += OnDragOver;
        window.PreviewDragLeave += OnDragLeave;
    }

    /// <summary>Takes it away.</summary>
    public void Close()
    {
        _window.PreviewDragOver -= OnDragOver;
        _window.PreviewDragLeave -= OnDragLeave;
        IsOpen = false;
    }

    /// <summary>Says what happens.</summary>
    /// <param name="aim">What happens, or null where there is nothing that would take anything.</param>
    public void Say(DropAim? aim)
    {
        Outcome.Text = aim?.Text ?? string.Empty;
        Outcome.Visibility = aim is null ? Visibility.Collapsed : Visibility.Visible;
        Outcome.Foreground = (Brush)FindResource(aim is { IsGood: false } ? "Look.Wait" : "Look.Accent");
        More.Visibility = aim is { Ways.Count: > 1 } ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>The window is told first, and then what is under the pointer. That says what it would do.</summary>
    private void OnDragOver(object sender, DragEventArgs e)
    {
        Say(null);
        Follow(e.GetPosition(_window));
        _isOver = true;
        IsOpen = true;
    }

    /// <summary>This is said between two elements of the window as well. Only if nothing follows the pointer has left it.</summary>
    private void OnDragLeave(object sender, DragEventArgs e)
    {
        _isOver = false;
        Dispatcher.InvokeAsync(() => IsOpen &= _isOver, DispatcherPriority.Background);
    }

    private void Follow(Point place)
    {
        var size = Child.RenderSize;
        HorizontalOffset = place.X + Away + size.Width > _window.ActualWidth ? place.X - Away - size.Width : place.X + Away;
        VerticalOffset = place.Y + Away + size.Height > _window.ActualHeight ? place.Y - Away - size.Height : place.Y + Away;
    }
}
