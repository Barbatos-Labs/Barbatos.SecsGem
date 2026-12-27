// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGem.ControlJobs;

/// <summary>The status variables that E94 names, read from a machine's queue.</summary>
/// <remarks>
/// Each method makes the value of one, and is what a status variable reads:
/// <code>
/// model.AddStatusVariable(5402, "QueuedCJobs", variables.QueuedCJobs);
/// </code>
/// The <c>VID</c>s are the machine's, and so is which of them it has.
/// </remarks>
public sealed class ControlJobVariables
{
    private readonly ControlJobManager _manager;

    /// <summary>Reads the variables of a machine.</summary>
    /// <param name="manager">The state machines.</param>
    /// <exception cref="ArgumentNullException"><paramref name="manager"/> is <see langword="null"/>.</exception>
    public ControlJobVariables(ControlJobManager manager)
        => _manager = manager ?? throw new ArgumentNullException(nameof(manager));

    /// <summary>Reads <c>QueuedCJobs</c>: the jobs that wait their turn, the next one first.</summary>
    /// <returns>A list of names.</returns>
    public SecsItem QueuedCJobs() => SecsItem.L([.. _manager.Queue.Select(static job => SecsItem.A(job))]);

    /// <summary>Reads <c>QueueAvailableSpace</c>: how many more jobs can be created now.</summary>
    /// <returns>A <c>U2</c>.</returns>
    /// <remarks>
    /// <see cref="ControlJobManager.AvailableQueueSpace"/>, so 65535 for a machine that has stated no limit. One
    /// vendor's manual has it as a <c>U1</c>, which a host that reads a number does not notice.
    /// </remarks>
    public SecsItem QueueAvailableSpace() => SecsItem.U2(_manager.AvailableQueueSpace);
}
