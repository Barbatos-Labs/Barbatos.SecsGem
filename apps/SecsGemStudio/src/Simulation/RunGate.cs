// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Immutable;

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>What every node goes through before it begins, so that a run can stand still between two of them.</summary>
/// <param name="clock">The clock of the run.</param>
/// <param name="request">Whether it stands still at first, and before which nodes.</param>
/// <param name="holdsClock">Whether the clock stands still with it.</param>
/// <param name="onStood">Called when <see cref="StandsAt"/> has got another node, on whatever thread that came.</param>
internal sealed class RunGate(SimulationClock clock, RunRequest request, bool holdsClock, Action onStood)
{
    private readonly Lock _gate = new();

    // In the order in which they came, which is the one in which a step lets them go. A node can be here twice.
    private readonly List<Standing> _standing = [];

    private TaskCompletionSource? _opened;
    private ImmutableHashSet<NodeRef> _breakpoints = request.Breakpoints;
    private NodeRef? _until = request.Until;
    private bool _isPaused = request.IsPaused;

    // Whether one may pass while the others stand, and whether the one that did is still at it.
    private bool _mayPass;
    private bool _isStepping;
    private int _step;

    public bool IsPaused
    {
        get
        {
            lock (_gate)
            {
                return _isPaused;
            }
        }
    }

    /// <summary>Gets the nodes that would begin now if it went on. There are none while a step is on its way.</summary>
    public IReadOnlyList<NodeRef> StandsAt
    {
        get
        {
            lock (_gate)
            {
                return _isPaused && !_mayPass && !_isStepping ? [.. _standing.Select(standing => standing.Node)] : [];
            }
        }
    }

    public ImmutableHashSet<NodeRef> Breakpoints
    {
        get => Volatile.Read(ref _breakpoints);
        set => Volatile.Write(ref _breakpoints, value);
    }

    /// <summary>Waits until a node may begin.</summary>
    /// <returns>What <see cref="Finish"/> takes when it is done.</returns>
    public async ValueTask<int> EnterAsync(NodeRef node, CancellationToken cancellationToken)
    {
        Standing? mine = null;

        while (true)
        {
            var isNew = mine is null;
            Task opened;

            lock (_gate)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    if (_standing.Remove(mine!) && _mayPass)
                    {
                        // It was its turn perhaps, and it does not take it.
                        Open();
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                }

                // Somebody has seen one that has stood here already. It goes on when the run does.
                _isPaused |= isNew && (_until == node || Breakpoints.Contains(node));

                if (!_isPaused)
                {
                    _standing.Remove(mine!);
                    return 0;
                }

                if (isNew)
                {
                    _standing.Add(mine = new Standing(node));
                }

                if (_mayPass && _standing[0] == mine)
                {
                    // The clock goes on until another stands here: a wait has to be able to end.
                    _standing.RemoveAt(0);
                    (_mayPass, _isStepping) = (false, true);
                    return ++_step;
                }

                isNew &= !_mayPass;

                if (isNew)
                {
                    StandStill();
                }

                opened = (_opened ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
            }

            if (isNew)
            {
                onStood();
            }

            await opened.WaitAsync(cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    /// <summary>Says that a node is done. If it was a step, those that have stood here all the time are next.</summary>
    public void Finish(int step)
    {
        lock (_gate)
        {
            if (!_isStepping || step != _step || _standing.Count == 0)
            {
                return;
            }

            StandStill();
        }

        onStood();
    }

    public void Pause() => Set(isPaused: true, mayPass: false, until: null);

    public void Resume(NodeRef? until) => Set(isPaused: false, mayPass: false, until);

    public void Step() => Set(isPaused: true, mayPass: true, until: null);

    private void Set(bool isPaused, bool mayPass, NodeRef? until)
    {
        lock (_gate)
        {
            (_isPaused, _mayPass, _isStepping, _until) = (isPaused, mayPass, false, until);
            clock.IsPaused = holdsClock && isPaused && !mayPass;

            if (!isPaused || mayPass)
            {
                Open();
            }
        }
    }

    private void StandStill()
    {
        _isStepping = false;
        clock.IsPaused = holdsClock;
    }

    /// <summary>Has all that stand here look again whether they may go.</summary>
    private void Open()
    {
        _opened?.TrySetResult();
        _opened = null;
    }

    /// <summary>A node that is here now. It is told from another by which object it is.</summary>
    private sealed class Standing(NodeRef node)
    {
        public NodeRef Node => node;
    }
}
