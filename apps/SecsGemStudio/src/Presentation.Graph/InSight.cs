// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Threading;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>Scrolls to an element when it becomes the one that somebody looks for.</summary>
public static class InSight
{
    /// <summary>Whether it is to be seen. Only when that becomes true something is scrolled.</summary>
    public static readonly DependencyProperty WhenProperty = DependencyProperty.RegisterAttached(
        "When", typeof(bool), typeof(InSight), new PropertyMetadata(false, OnWhenChanged));

    /// <summary>Gets whether it is to be seen.</summary>
    public static bool GetWhen(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (bool)element.GetValue(WhenProperty);
    }

    /// <summary>Sets whether it is to be seen.</summary>
    public static void SetWhen(DependencyObject element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(WhenProperty, value);
    }

    private static void OnWhenChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if ((bool)e.NewValue && d is FrameworkElement element)
        {
            // It may just have been made, and has no place yet.
            element.Dispatcher.InvokeAsync(element.BringIntoView, DispatcherPriority.Background);
        }
    }
}
