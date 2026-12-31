// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

namespace Barbatos.SecsGemStudio.Simulation;

/// <summary>What every node goes through before it begins, so that a run can stand still between two of them.</summary>
/// <param name="clock">The clock of the run.</param>
/// <param name="isPaused">Whether it stands still at first.</param>
/// <param name="holdsClock">Whether the clock stands still with it.</param>
internal sealed class RunGate(SimulationClock clock, bool isPaused, bool holdsClock)
{
    private readonly Lock _gate = new();
    private TaskCompletionSource? _opened;
    private bool _isPaused = isPaused;
    private bool _mayPass;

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

    public async ValueTask EnterAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            Task opened;

            lock (_gate)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!_isPaused)
                {
                    return;
                }

                if (_mayPass)
                {
                    // The clock goes on until the next node stands here: a wait has to be able to end.
                    _mayPass = false;
                    return;
                }

                clock.IsPaused = holdsClock;
                opened = (_opened ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
            }

            await opened.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public void Pause() => Set(isPaused: true, mayPass: false);

    public void Resume() => Set(isPaused: false, mayPass: false);

    public void Step() => Set(isPaused: true, mayPass: true);

    private void Set(bool isPaused, bool mayPass)
    {
        TaskCompletionSource? opened = null;

        lock (_gate)
        {
            (_isPaused, _mayPass) = (isPaused, mayPass);
            clock.IsPaused = holdsClock && isPaused && !mayPass;

            if (!isPaused || mayPass)
            {
                (opened, _opened) = (_opened, null);
            }
        }

        opened?.TrySetResult();
    }
}
