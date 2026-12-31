// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace Barbatos.SecsGemStudio.App.Views;

/// <summary>Shows a text in which the words of the window stand out: what is between two asterisks and two others is bold.</summary>
public static class Marked
{
    /// <summary>The text.</summary>
    public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached(
        "Text",
        typeof(string),
        typeof(Marked),
        new PropertyMetadata(string.Empty, OnTextChanged));

    /// <summary>Gets the text.</summary>
    public static string GetText(TextBlock block) => (string)block.GetValue(TextProperty);

    /// <summary>Sets the text.</summary>
    public static void SetText(TextBlock block, string value) => block.SetValue(TextProperty, value);

    private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBlock block)
        {
            return;
        }

        block.Inlines.Clear();
        var isBold = false;

        foreach (var part in ((string?)e.NewValue ?? string.Empty).Split("**"))
        {
            block.Inlines.Add(new Run(part) { FontWeight = isBold ? FontWeights.SemiBold : FontWeights.Normal });
            isBold = !isBold;
        }
    }
}
