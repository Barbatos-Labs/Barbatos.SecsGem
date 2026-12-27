// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Graph;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>A line between two ports.</summary>
public sealed partial class EdgeViewModel(Edge model, PortViewModel source, PortViewModel target) : ObservableObject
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
}
