// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Immutable;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Running;

/// <summary>The steps before which every run stands still, for somebody to look.</summary>
/// <remarks>
/// They are of whoever looks for something, and not of the project: they are not in its file, nobody else gets them, and
/// there is nothing to take back. They are there for as long as the project is open. One of a step that has been taken
/// away stays, because the step may come back.
/// </remarks>
public interface IBreakpoints
{
    /// <summary>Comes when <see cref="All"/> is another, on the thread of whoever changed it.</summary>
    event EventHandler? Changed;

    /// <summary>Gets them.</summary>
    ImmutableHashSet<NodeRef> All { get; }

    /// <summary>Puts one at each of these steps, or takes them away there. A run that goes on goes by that at once.</summary>
    void Set(IEnumerable<NodeRef> nodes, bool isSet);

    /// <summary>Takes all of them away.</summary>
    void Clear();
}
