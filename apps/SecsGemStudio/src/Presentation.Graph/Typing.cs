// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>When what somebody types becomes a change of the project: on Enter, and on leaving the field.</summary>
/// <remarks>Not at each key: every change is a step that can be taken back, and "LOT-001" is one and not seven.</remarks>
public static class Typing
{
    /// <summary>Whether Enter takes the text over.</summary>
    public static readonly DependencyProperty EndsOnEnterProperty = DependencyProperty.RegisterAttached(
        "EndsOnEnter",
        typeof(bool),
        typeof(Typing),
        new PropertyMetadata(false, OnEndsOnEnterChanged));

    /// <summary>Gets whether Enter takes the text over.</summary>
    public static bool GetEndsOnEnter(DependencyObject element) => (bool)element.GetValue(EndsOnEnterProperty);

    /// <summary>Sets whether Enter takes the text over.</summary>
    public static void SetEndsOnEnter(DependencyObject element, bool value) => element.SetValue(EndsOnEnterProperty, value);

    /// <summary>Takes over what is in the field that has the keyboard, for a key that is about the whole window.</summary>
    public static void End()
    {
        if (Keyboard.FocusedElement is DependencyObject focused)
        {
            End(focused);
        }
    }

    private static void End(DependencyObject element)
    {
        if (InPlace.End(element))
        {
            return;
        }

        // An editable list has a text box in it, and what is bound is the text of the list.
        var owner = element is TextBox { TemplatedParent: ComboBox list } ? list : element;
        var property = owner is ComboBox ? ComboBox.TextProperty : TextBox.TextProperty;
        (owner as FrameworkElement)?.GetBindingExpression(property)?.UpdateSource();
    }

    private static void OnEndsOnEnterChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is UIElement field)
        {
            field.PreviewKeyDown -= OnKeyDown;

            if (e.NewValue is true)
            {
                field.PreviewKeyDown += OnKeyDown;
            }
        }
    }

    private static void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && sender is not TextBox { AcceptsReturn: true })
        {
            End((DependencyObject)e.OriginalSource);
        }
    }
}
