// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Immutable;
using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>A node that has to do, or waits. While one has to do, a fast clock is careful.</summary>
internal sealed class Busy(SimulationClock clock) : IDisposable
{
    private readonly Lock _gate = new();
    private IDisposable? _work = clock.Working();
    private bool _isOver;

    /// <summary>Has to do again.</summary>
    public void Begin()
    {
        lock (_gate)
        {
            if (!_isOver)
            {
                _work ??= clock.Working();
            }
        }
    }

    /// <summary>Waits.</summary>
    public void End()
    {
        lock (_gate)
        {
            _work?.Dispose();
            _work = null;
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_gate)
        {
            _isOver = true;
        }

        End();
    }
}

/// <summary>One of the ways that go through a scenario at the same time, and what it knows.</summary>
/// <remarks>
/// Two ways may go through the same nodes, as two firings of one trigger do, so what a node put at its ports
/// belongs to the way and not to the node.
/// </remarks>
internal sealed class Way
{
    private static readonly ImmutableHashSet<object> Nothing = ImmutableHashSet.Create<object>(ReferenceEqualityComparer.Instance);

    /// <summary>Gets the way it was a branch of, as that was then.</summary>
    private Way? _parent;

    /// <summary>Gets or sets the node it is at.</summary>
    public Id<Node> At { get; set; }

    /// <summary>Gets or sets a value indicating whether the join it is at has let it go on.</summary>
    public bool HasJoined { get; set; }

    /// <summary>Gets or sets where in the trace its last step that has to do with a machine began.</summary>
    public long Since { get; set; }

    /// <summary>Gets or sets what its waits have had.</summary>
    public ImmutableHashSet<object> Taken { get; set; } = Nothing;

    /// <summary>Gets or sets what the nodes it went through put at their ports.</summary>
    public ImmutableDictionary<PortRef, object> Outputs { get; set; } = ImmutableDictionary<PortRef, object>.Empty;

    /// <summary>Gets or sets what says that the node it is at has to do, and lets a fast clock go on when it is over.</summary>
    public Busy? Working { get; set; }

    /// <summary>Gets or sets the unit of the lot that it is about, by its place, or nothing.</summary>
    public int? Unit { get; set; }

    /// <summary>Gets or sets how many nodes it went through since it last had to wait.</summary>
    public int Steps { get; set; }

    /// <summary>Makes one that goes on from where this one is, on its own.</summary>
    public Way Branch(Id<Node> at) => new()
    {
        At = at,
        Since = Since,
        Taken = Taken,
        Outputs = Outputs,
        Steps = Steps,
        Unit = Unit,
        _parent = new Way { Since = Since, _parent = _parent },
    };

    /// <summary>Makes one of several that go on as one.</summary>
    public static Way Merge(IReadOnlyList<Way> ways)
    {
        // What answers any of the branches may have come since the first of them asked. One that asked
        // nothing still has the place from before, and would let in what is older than all of them.
        var asked = ways.Where(way => way.Since != way._parent?.Since).ToArray();

        return new Way
        {
            Since = asked.Length > 0 ? asked.Min(way => way.Since) : ways.Max(way => way.Since),
            Taken = ways.Skip(1).Aggregate(ways[0].Taken, (taken, way) => taken.Union(way.Taken)),
            Outputs = ways.Skip(1).Aggregate(ways[0].Outputs, (outputs, way) => outputs.SetItems(way.Outputs)),
            Steps = ways.Max(way => way.Steps),
            Unit = ways[0].Unit,
            _parent = ways[0]._parent?._parent,
        };
    }

    /// <summary>Goes on after others did a part of it.</summary>
    public void Absorb(Way part, bool sameScenario)
    {
        (Since, Taken, Steps) = (part.Since, part.Taken, part.Steps);

        if (sameScenario)
        {
            Outputs = part.Outputs;
        }
    }
}
