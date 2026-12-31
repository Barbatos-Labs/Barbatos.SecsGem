// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Barbatos.SecsGemStudio.Presentation.Dragging;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>Lets somebody drag what is in a list, and says beside the pointer what happens where it is let go.</summary>
/// <remarks>All lists have the same way to do it. What a row is, the row says itself, and what becomes of it is said by whoever is under the pointer.</remarks>
public static class DragSource
{
    /// <summary>Whether the rows of a list can be dragged: those that are <see cref="IDraggable"/>.</summary>
    public static readonly DependencyProperty IsOnProperty = DependencyProperty.RegisterAttached(
        "IsOn", typeof(bool), typeof(DragSource), new PropertyMetadata(false, OnIsOnChanged));

    /// <summary>What somebody has in the hand who drags the element itself, or null if it cannot be dragged.</summary>
    public static readonly DependencyProperty WhatProperty = DependencyProperty.RegisterAttached(
        "What", typeof(Dragged), typeof(DragSource), new PropertyMetadata(null, OnWhatChanged));

    private static (FrameworkElement Source, Point From, IDraggable? Row)? _pressed;
    private static DragLabel? _label;

    /// <summary>Gets a value indicating whether somebody drags something just now.</summary>
    public static bool IsDragging { get; private set; }

    /// <summary>Gets whether the rows of a list can be dragged.</summary>
    public static bool GetIsOn(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (bool)element.GetValue(IsOnProperty);
    }

    /// <summary>Sets whether the rows of a list can be dragged.</summary>
    public static void SetIsOn(DependencyObject element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(IsOnProperty, value);
    }

    /// <summary>Gets what somebody has in the hand who drags the element itself.</summary>
    public static Dragged? GetWhat(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (Dragged?)element.GetValue(WhatProperty);
    }

    /// <summary>Sets what somebody has in the hand who drags the element itself.</summary>
    public static void SetWhat(DependencyObject element, Dragged? value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(WhatProperty, value);
    }

    /// <summary>Gives what is dragged, or null if it comes from somewhere else.</summary>
    public static Dragged? Of(DragEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        return e.Data.GetData(typeof(Dragged)) as Dragged;
    }

    /// <summary>Says beside the pointer what happens if it is let go here, and gives the pointer that goes with it.</summary>
    /// <param name="aim">What happens.</param>
    /// <param name="e">What the window has been told.</param>
    public static void Say(DropAim aim, DragEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(aim);
        ArgumentNullException.ThrowIfNull(e);
        e.Effects = aim.IsGood ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
        _label?.Say(aim);
    }

    private static void OnIsOnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => Listen(d, (bool)e.NewValue);

    private static void OnWhatChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => Listen(d, e.NewValue is not null);

    private static void Listen(DependencyObject d, bool isOn)
    {
        if (d is not FrameworkElement element)
        {
            return;
        }

        element.PreviewMouseLeftButtonDown -= OnMouseDown;
        element.PreviewMouseMove -= OnMouseMove;

        if (isOn)
        {
            element.PreviewMouseLeftButtonDown += OnMouseDown;
            element.PreviewMouseMove += OnMouseMove;
        }
    }

    private static void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        _pressed = null;

        if (sender is not FrameworkElement source)
        {
            return;
        }

        if (GetWhat(source) is not null)
        {
            _pressed = (source, e.GetPosition(source), null);
            return;
        }

        foreach (var at in Around.Of(e.OriginalSource))
        {
            // Whoever drags in these selects letters, or scrolls.
            if (at == source || at is TextBoxBase or ComboBox or ToggleButton or RangeBase or Thumb)
            {
                return;
            }

            if (at is FrameworkElement { DataContext: IDraggable row })
            {
                _pressed = (source, e.GetPosition(source), row);
                return;
            }
        }
    }

    private static void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (_pressed is not { } pressed || pressed.Source != sender)
        {
            return;
        }

        if (e.LeftButton != MouseButtonState.Pressed)
        {
            _pressed = null;
            return;
        }

        var way = e.GetPosition(pressed.Source) - pressed.From;

        if (Math.Abs(way.X) >= SystemParameters.MinimumHorizontalDragDistance || Math.Abs(way.Y) >= SystemParameters.MinimumVerticalDragDistance)
        {
            _pressed = null;

            if ((pressed.Row is { } row ? row.Dragged : GetWhat(pressed.Source)) is { } what)
            {
                // A list selects whatever the mouse comes over with its button down.
                if (pressed.Row is not null && pressed.Source is Selector list)
                {
                    list.SelectedItem = pressed.Row;
                }

                Drag(pressed.Source, what);
            }
        }
    }

    /// <summary>Lets the pointer have it until it is let go. This comes back only then.</summary>
    private static void Drag(FrameworkElement source, Dragged what)
    {
        // The page that it comes from may be turned over while it is dragged, and is in no window then.
        var window = Window.GetWindow(source);
        _label = window is null ? null : new DragLabel(window, what.Title);

        try
        {
            IsDragging = true;
            DragDrop.DoDragDrop(source, new DataObject(typeof(Dragged), what), DragDropEffects.Copy);
        }
        finally
        {
            IsDragging = false;
            _label?.Close();
            _label = null;
        }
    }
}
