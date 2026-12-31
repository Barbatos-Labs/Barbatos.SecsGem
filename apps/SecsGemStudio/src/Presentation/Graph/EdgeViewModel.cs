// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Graph;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>A line between two ports.</summary>
public sealed partial class EdgeViewModel(Edge model, PortViewModel source, PortViewModel target) : ObservableObject, IAimedAt
{
    /// <summary>Gets what a file has of it.</summary>
    public Edge Model => model;

    /// <summary>Gets where it begins.</summary>
    public PortViewModel Source => source;

    /// <summary>Gets where it ends.</summary>
    public PortViewModel Target => target;

    /// <summary>Gets or sets a value indicating whether this run has gone this way.</summary>
    [ObservableProperty]
    public partial bool IsTaken { get; set; }

    /// <summary>Gets a value indicating whether it has just gone this way, so that somebody can follow it with their eyes.</summary>
    [ObservableProperty]
    public partial bool IsFlowing { get; internal set; }

    /// <summary>Gets a value indicating whether both of its ends are in the same frame, and that is folded up.</summary>
    [ObservableProperty]
    public partial bool IsHidden { get; internal set; }

    /// <summary>Gets a value indicating whether it is what somebody selected.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; internal set; }

    /// <inheritdoc/>
    [ObservableProperty]
    public partial bool IsAimedAt { get; set; }

    /// <summary>Gets or sets when it has gone this way, on the clock of the window.</summary>
    internal long FlowedAt { get; set; }
}
