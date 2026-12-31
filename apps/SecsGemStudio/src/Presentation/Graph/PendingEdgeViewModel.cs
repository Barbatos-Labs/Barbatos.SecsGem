// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using CommunityToolkit.Mvvm.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>The line that somebody is drawing.</summary>
public sealed partial class PendingEdgeViewModel(Func<PortViewModel, object, string?> whyNot, Action<PortViewModel?, object?> aim) : ObservableObject
{
    /// <summary>Gets or sets where it begins. The view says so.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Refusal))]
    public partial object? Source { get; set; }

    /// <summary>Gets or sets what is under the pointer. The view says so.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Refusal))]
    public partial object? Over { get; set; }

    /// <summary>Gets why it cannot end there, or null.</summary>
    public string? Refusal => Source is PortViewModel source && Over is { } over && source != over ? whyNot(source, over) : null;

    partial void OnOverChanged(object? value) => aim(Source as PortViewModel, value);
}
