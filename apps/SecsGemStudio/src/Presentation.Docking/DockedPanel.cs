// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Windows;
using System.Windows.Controls;

namespace Barbatos.SecsGemStudio.Presentation.Docking;

/// <summary>A panel, with what it is called and what is in it. Where it is somebody else says.</summary>
public sealed class DockedPanel : ContentControl
{
    /// <summary>What it is called. It is said again when Studio speaks another language.</summary>
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(DockedPanel));

    /// <summary>What stands in its head, for one that says more there than what it is called.</summary>
    public static readonly DependencyProperty HeadProperty = DependencyProperty.Register(nameof(Head), typeof(DataTemplate), typeof(DockedPanel));

    static DockedPanel() => FocusableProperty.OverrideMetadata(typeof(DockedPanel), new FrameworkPropertyMetadata(false));

    /// <summary>Gets or sets which one it is.</summary>
    public StudioPage Page { get; set; }

    /// <summary>Gets or sets what it is called.</summary>
    public string? Title
    {
        get => (string?)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>Gets or sets what stands in its head, or null for what it is called.</summary>
    public DataTemplate? Head
    {
        get => (DataTemplate?)GetValue(HeadProperty);
        set => SetValue(HeadProperty, value);
    }
}
