// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Nodify;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>Makes a text box one that is there only while somebody writes in it: on a note, in the title of a frame, or in a list of names.</summary>
/// <remarks>
/// It takes the keyboard when it is shown. A click beside it keeps what is written. So does Escape on a note, because
/// what is there may be long, and in a title it does not, because that is what Escape means wherever a name is changed.
/// </remarks>
public static class InPlace
{
    /// <summary>Whether a text box is one of those.</summary>
    public static readonly DependencyProperty IsOnProperty = DependencyProperty.RegisterAttached(
        "IsOn", typeof(bool), typeof(InPlace), new PropertyMetadata(false, OnIsOnChanged));

    /// <summary>Gets whether it is.</summary>
    public static bool GetIsOn(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (bool)element.GetValue(IsOnProperty);
    }

    /// <summary>Sets whether it is.</summary>
    public static void SetIsOn(DependencyObject element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(IsOnProperty, value);
    }

    /// <summary>Takes over what is in it, for a key that is about the whole window.</summary>
    internal static bool End(DependencyObject element)
    {
        if (element is TextBox { DataContext: IWrittenInPlace written } && GetIsOn(element))
        {
            written.EndWriting(isKept: true);
            return true;
        }

        return false;
    }

    private static void OnIsOnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TextBox box && e.NewValue is true)
        {
            // One that is made for a note that is new is there from the start, and never comes to be.
            box.Loaded += (sender, _) => Begin((TextBox)sender);
            box.IsVisibleChanged += (sender, _) => Begin((TextBox)sender);
            box.PreviewKeyDown += OnKeyDown;

            // Not the keyboard: the menu of the text box takes that as well, and somebody who opens it goes on writing.
            box.LostFocus += (sender, _) => End((DependencyObject)sender);
        }
    }

    private static void Begin(TextBox box)
    {
        if (box is { IsVisible: true, IsLoaded: true, IsKeyboardFocused: false })
        {
            // It can take the keyboard only after it has its place.
            box.Dispatcher.InvokeAsync(
                () =>
                {
                    Keyboard.Focus(box);

                    if (box.AcceptsReturn)
                    {
                        box.CaretIndex = box.Text.Length;
                    }
                    else
                    {
                        box.SelectAll();
                    }
                },
                DispatcherPriority.Input);
        }
    }

    private static void OnKeyDown(object sender, KeyEventArgs e)
    {
        var box = (TextBox)sender;
        var isEnter = e.Key == Key.Enter && (!box.AcceptsReturn || Keyboard.Modifiers == ModifierKeys.Control);

        if ((isEnter || e.Key == Key.Escape) && box.DataContext is IWrittenInPlace written)
        {
            e.Handled = true;
            var around = Around.Of(box).Skip(1).ToList();
            written.EndWriting(isEnter || box.AcceptsReturn);

            // The keys of the canvas are to work again, but not this one: Escape would select nothing when it comes up.
            if (around.OfType<NodifyEditor>().FirstOrDefault() is { } editor)
            {
                editor.PreviewKeyUp += OnKeyUp;
                editor.Focus();

                void OnKeyUp(object where, KeyEventArgs up)
                {
                    editor.PreviewKeyUp -= OnKeyUp;
                    up.Handled = up.Key == e.Key;
                }
            }
            else
            {
                // In a list it is the row that has the keyboard then, so that the arrows go on from there.
                around.OfType<UIElement>().FirstOrDefault(element => element.Focusable)?.Focus();
            }
        }
    }
}
