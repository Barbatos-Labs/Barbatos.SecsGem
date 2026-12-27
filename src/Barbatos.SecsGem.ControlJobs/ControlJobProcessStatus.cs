// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ControlJobs;

/// <summary>What a control job says of one of its process jobs.</summary>
/// <param name="State">The state, as <c>PRJobState</c> counts it: 0 queued, 3 processing, 11 aborted.</param>
/// <param name="IsFinished">Whether the process job is over.</param>
/// <remarks>
/// A number and not a name, because this package has no process jobs. <c>ProcessJob.StateCode</c> in
/// <c>Barbatos.SecsGem.ProcessJobs</c> is that number.
/// </remarks>
public readonly record struct ControlJobProcessStatus(byte State, bool IsFinished)
{
    /// <summary>Gets a value indicating whether the machine has taken the process job up and not finished it.</summary>
    public bool IsActive => State is not 0 && !IsFinished;
}
