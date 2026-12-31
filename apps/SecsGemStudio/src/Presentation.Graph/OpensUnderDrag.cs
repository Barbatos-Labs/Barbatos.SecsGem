// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>Turns to a page of tabs when somebody holds something over its head for a moment. Two pages are never seen at the same time, and something is to go from one to the other.</summary>
public static class OpensUnderDrag
{
    /// <summary>Whether the tabs do that.</summary>
    public static readonly DependencyProperty IsOnProperty = DependencyProperty.RegisterAttached(
        "IsOn", typeof(bool), typeof(OpensUnderDrag), new PropertyMetadata(false, OnIsOnChanged));

    private static readonly TimeSpan Moment = TimeSpan.FromMilliseconds(450);

    private static TabItem? _held;
    private static DispatcherTimer? _timer;

    /// <summary>Gets whether the tabs do that.</summary>
    public static bool GetIsOn(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (bool)element.GetValue(IsOnProperty);
    }

    /// <summary>Sets whether the tabs do that.</summary>
    public static void SetIsOn(DependencyObject element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(IsOnProperty, value);
    }

    private static void OnIsOnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TabControl tabs)
        {
            return;
        }

        tabs.PreviewDragOver -= OnDragOver;
        tabs.PreviewDragLeave -= OnDragLeave;

        if ((bool)e.NewValue)
        {
            tabs.PreviewDragOver += OnDragOver;
            tabs.PreviewDragLeave += OnDragLeave;
        }
    }

    private static void OnDragOver(object sender, DragEventArgs e)
    {
        // What is on a page is not in its head, and a page can have tabs of its own.
        if (Around.Of(e.OriginalSource).OfType<TabItem>().FirstOrDefault(tab => ItemsControl.ItemsControlFromItemContainer(tab) == sender) is { } over && over != _held)
        {
            _timer?.Stop();
            _held = over;

            if (!over.IsSelected)
            {
                _timer = new DispatcherTimer(Moment, DispatcherPriority.Input, OnHeld, over.Dispatcher);
            }
        }
    }

    private static void OnDragLeave(object sender, DragEventArgs e)
    {
        _timer?.Stop();
        _held = null;
    }

    private static void OnHeld(object? sender, EventArgs e)
    {
        (sender as DispatcherTimer)?.Stop();
        _held?.IsSelected = true;
    }
}
