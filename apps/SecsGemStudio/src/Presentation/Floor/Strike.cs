// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Presentation.Floor;

/// <summary>Something that went wrong on a link because the scenario wants that, for as long as the floor shows it.</summary>
/// <param name="happened">What it was.</param>
public sealed class Strike(FaultHappened happened)
{
    /// <summary>How long it is shown.</summary>
    public static readonly TimeSpan Shown = TimeSpan.FromSeconds(2);

    /// <summary>Gets what it was.</summary>
    public FaultHappened Happened => happened;

    /// <summary>Gets where on its link it is, from the host at 0 to the machine at 1: near whoever sent the message, or in the middle.</summary>
    public double Place => happened.From switch
    {
        EndpointRole.Host => 0.25,
        EndpointRole.Equipment => 0.75,
        _ => 0.5,
    };

    /// <summary>Gets how long it has been there.</summary>
    public TimeSpan Age { get; internal set; }
}
