// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain.Graph;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Graph;

/// <summary>Something that somebody can select on the canvas and drag: a step, or a note.</summary>
public abstract partial class CanvasItemViewModel : ObservableObject, IAimedAt
{
    /// <summary>How large a step is taken to be before the view has said it.</summary>
    internal static readonly CanvasPoint NewStep = new(220, 120);

    /// <summary>Gets or sets where it is. While somebody drags it, it is not where the project has it.</summary>
    [ObservableProperty]
    public partial CanvasPoint Location { get; set; }

    /// <summary>Gets or sets how wide and high it is. The view says so.</summary>
    [ObservableProperty]
    public partial CanvasPoint Extent { get; set; } = NewStep;

    /// <summary>Gets or sets a value indicating whether it is selected.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Layer))]
    public partial bool IsSelected { get; set; }

    /// <summary>Gets or sets a value indicating whether an agent has just made or changed it.</summary>
    [ObservableProperty]
    public partial bool IsTouched { get; set; }

    /// <summary>Gets a value indicating whether it is in a frame of which only the title is shown.</summary>
    [ObservableProperty]
    public partial bool IsHidden { get; internal set; }

    /// <inheritdoc/>
    [ObservableProperty]
    public partial bool IsAimedAt { get; set; }

    /// <summary>Gets what it is above: what has a lower number is under it.</summary>
    public abstract int Layer { get; }

    /// <summary>Gets how much of the canvas it takes.</summary>
    public CanvasArea Area => new(Location.X, Location.Y, Extent.X, Extent.Y);

    /// <summary>Gets where the project has it.</summary>
    internal abstract CanvasPoint Kept { get; }
}
