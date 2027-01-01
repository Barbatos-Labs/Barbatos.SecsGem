// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Barbatos.SecsGemStudio.Presentation.Floor;

/// <summary>What the lamp of somebody on the floor says.</summary>
public enum LampState
{
    /// <summary>There is no link, or nothing has run yet.</summary>
    Off,

    /// <summary>There is a link, and nobody has agreed to communicate. Of a host: some of its links are selected.</summary>
    Waiting,

    /// <summary>The machine is off-line.</summary>
    Offline,

    /// <summary>The machine is on-line, and its operator has control.</summary>
    Local,

    /// <summary>The machine is on-line, and the host has control. Of a host: all of its links are selected.</summary>
    Ready,

    /// <summary>The machine has an alarm.</summary>
    Alarm,
}

/// <summary>A host or a machine on the floor.</summary>
public sealed partial class StationViewModel(Endpoint model) : ObservableObject
{
    /// <summary>Gets who it is.</summary>
    public Id<Endpoint> Id => Model.Id;

    /// <summary>Gets it as it is in the project.</summary>
    public Endpoint Model { get; internal set; } = model;

    /// <summary>Gets a value indicating whether it is a host.</summary>
    public bool IsHost => Model.Role == EndpointRole.Host;

    /// <summary>Gets a value indicating whether it is a real one, outside Studio.</summary>
    public bool IsOutside => Model.Drive == EndpointDrive.External;

    /// <summary>Gets where it stands, or where somebody is holding it.</summary>
    public Placement Placement { get; internal set; } = model.Placement;

    /// <summary>Gets the part of the floor that it is on.</summary>
    public FloorArea Area => FloorPlan.AreaOf(Model, Placement);

    /// <summary>Gets its name.</summary>
    [ObservableProperty]
    public partial string Name { get; internal set; } = model.Name;

    /// <summary>Gets what its lamp says.</summary>
    [ObservableProperty]
    public partial LampState Lamp { get; internal set; }

    /// <summary>Gets the same in words, for whoever does not see the colour.</summary>
    [ObservableProperty]
    public partial string LampText { get; internal set; } = string.Empty;

    /// <summary>Gets a value indicating whether it is what somebody selected, or what that is about.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; internal set; }

    /// <summary>Gets a value indicating whether the pointer is over it.</summary>
    [ObservableProperty]
    public partial bool IsPointedAt { get; internal set; }

    /// <summary>Gets how far it is with what it does, from 0 to 1, or null if it does nothing that takes time.</summary>
    [ObservableProperty]
    public partial double? WorkPart { get; internal set; }

    /// <summary>Gets how long that still takes, in words.</summary>
    [ObservableProperty]
    public partial string WorkText { get; internal set; } = string.Empty;

    /// <summary>Gets the lot that it has in a run of the line, or what else it does there.</summary>
    [ObservableProperty]
    public partial string LotText { get; internal set; } = string.Empty;

    /// <summary>Gets how many lots wait that it could do, and how many it is done with.</summary>
    [ObservableProperty]
    public partial string LineText { get; internal set; } = string.Empty;
}
