// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGemStudio.Domain;
using Barbatos.SecsGemStudio.Domain.Graph;

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>Ways that belong together: a join waits for those of its own set, and the set is over when all are.</summary>
/// <remarks>
/// The main way of a scenario, the body of a loop and each firing of a trigger are sets of their own, so a
/// second firing does not make a join of the first one wait.
/// </remarks>
/// <param name="scenario">The scenario they go through.</param>
/// <param name="home">The loop this is the body of. A way that comes back to it is at its end.</param>
internal sealed class WaySet(ScenarioRun scenario, Id<Node>? home = null)
{
    private readonly Lock _gate = new();
    private readonly List<Way> _going = [];
    private readonly List<(Id<Node> Join, List<Way> Ways)> _joins = [];
    private readonly List<Way> _ended = [];
    private readonly TaskCompletionSource<Way> _over = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Goes, and completes with what is left when all have ended. It does not fail: the run is told.</summary>
    public Task<Way> GoAsync(params IReadOnlyList<Way> ways)
    {
        _going.AddRange(ways);

        foreach (var way in ways)
        {
            Start(way);
        }

        return _over.Task;
    }

    private void Start(Way way) => _ = Task.Run(() => FollowAsync(way));

    private async Task FollowAsync(Way first)
    {
        var going = first;

        while (going is { } way)
        {
            if (!way.HasJoined && scenario.IsJoin(way.At))
            {
                going = Arrange(() => Park(way));
                continue;
            }

            way.HasJoined = false;
            var next = await scenario.RunNodeAsync(way).ConfigureAwait(false);
            going = Arrange(() => Leave(way, next));
        }
    }

    /// <summary>Changes who is where, and sees who can go on because of it.</summary>
    /// <returns>The way for the caller to go on with. The others are started.</returns>
    private Way? Arrange(Func<IEnumerable<Way>> change)
    {
        List<Way> onward;
        Way? result = null;

        lock (_gate)
        {
            onward = [.. change(), .. Released()];

            if (_going.Count == 0 && _joins.Count == 0)
            {
                result = Way.Merge(_ended);
            }
        }

        if (result is not null)
        {
            _over.TrySetResult(result);
        }

        foreach (var other in onward.Skip(1))
        {
            Start(other);
        }

        return onward.FirstOrDefault();
    }

    private List<Way> Leave(Way way, IReadOnlyList<Id<Node>> next)
    {
        var targets = next.Where(target => target != home).ToArray();

        if (targets is [var only] && next.Count == 1)
        {
            way.At = only;
            return [way];
        }

        _going.Remove(way);

        if (targets.Length < next.Count || next.Count == 0)
        {
            _ended.Add(way);
        }

        var branches = targets.Select(way.Branch).ToList();
        _going.AddRange(branches);
        return branches;
    }

    private Way[] Park(Way way)
    {
        _going.Remove(way);

        if (_joins.Find(join => join.Join == way.At).Ways is { } ways)
        {
            ways.Add(way);
        }
        else
        {
            _joins.Add((way.At, [way]));
        }

        return [];
    }

    /// <summary>Finds the joins that nobody else can come to any more.</summary>
    private List<Way> Released()
    {
        var released = new List<Way>();

        while (_joins.Count > 0)
        {
            var index = _joins.FindIndex(join =>
                !_going.Exists(way => scenario.Map.Reaches(way.At, join.Join, home))
                && !_joins.Exists(other => other.Join != join.Join && scenario.Map.Reaches(other.Join, join.Join, home)));

            if (index < 0)
            {
                if (_going.Count > 0)
                {
                    break;
                }

                // Two joins that lead to each other would wait for ever. The one that was there first goes on.
                index = 0;
            }

            var (at, ways) = _joins[index];
            _joins.RemoveAt(index);

            var one = Way.Merge(ways);
            (one.At, one.HasJoined) = (at, true);
            _going.Add(one);
            released.Add(one);
        }

        return released;
    }
}
