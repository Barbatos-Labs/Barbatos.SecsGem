// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Simulation;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Floor;

/// <summary>What a link looks like on the floor.</summary>
public enum RouteLook
{
    /// <summary>Nobody has connected.</summary>
    Open,

    /// <summary>There is a connection without a session.</summary>
    Connected,

    /// <summary>Messages can go.</summary>
    Selected,

    /// <summary>It was there, and is gone.</summary>
    Broken,
}

/// <summary>A link on the floor.</summary>
public sealed partial class RouteViewModel(Link model, FloorRoute way) : ObservableObject
{
    /// <summary>Gets which link it is.</summary>
    public Id<Link> Id => Model.Id;

    /// <summary>Gets it as it is in the project.</summary>
    public Link Model { get; internal set; } = model;

    /// <summary>Gets its way over the floor.</summary>
    public FloorRoute Way { get; internal set; } = way;

    /// <summary>Gets what it looks like.</summary>
    [ObservableProperty]
    public partial RouteLook Look { get; internal set; }

    /// <summary>Gets a value indicating whether it is what somebody selected, or what that is about.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; internal set; }

    /// <summary>Gets a value indicating whether the pointer is over it.</summary>
    [ObservableProperty]
    public partial bool IsPointedAt { get; internal set; }

    internal static RouteLook After(RouteLook before, LinkState state) => state switch
    {
        LinkState.Selected => RouteLook.Selected,
        LinkState.Connected => RouteLook.Connected,
        _ => before is RouteLook.Open ? RouteLook.Open : RouteLook.Broken,
    };
}
