// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Immutable;
using Barbatos.SecsGemStudio.Editing;
using Barbatos.SecsGemStudio.Simulation;

namespace Barbatos.SecsGemStudio.Running;

/// <summary>The steps, for as long as the project is open.</summary>
internal sealed class Breakpoints : IBreakpoints
{
    private ImmutableHashSet<NodeRef> _all = [];

    public Breakpoints(IProjectSession session)
        => session.Changed += (_, change) =>
        {
            if (change.Kind is ProjectChangeKind.Opened or ProjectChangeKind.Closed)
            {
                Clear();
            }
        };

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public ImmutableHashSet<NodeRef> All => Volatile.Read(ref _all);

    /// <inheritdoc/>
    public void Set(IEnumerable<NodeRef> nodes, bool isSet)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        var meant = nodes.ToList();
        Change(all => isSet ? all.Union(meant) : all.Except(meant));
    }

    /// <inheritdoc/>
    public void Clear() => Change(all => []);

    private void Change(Func<ImmutableHashSet<NodeRef>, ImmutableHashSet<NodeRef>> change)
    {
        // A set to which nothing is added is still the same one.
        if (ImmutableInterlocked.Update(ref _all, change))
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
