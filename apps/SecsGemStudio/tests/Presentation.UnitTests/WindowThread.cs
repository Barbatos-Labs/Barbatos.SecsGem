// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;

namespace Barbatos.SecsGemStudio.Presentation.UnitTests;

/// <summary>A thread that does one thing after the other and comes back to a test after each wait, as that of a window does.</summary>
internal sealed class WindowThread : SynchronizationContext, IUiThread
{
    private readonly BlockingCollection<Action> _waiting = [];
    private readonly Thread _thread;

    private WindowThread(Func<IUiThread, Task> test, TaskCompletionSource done) => _thread = new Thread(() =>
    {
        SetSynchronizationContext(this);
        var running = test(this);
        running.ContinueWith(_ => _waiting.CompleteAdding(), TaskScheduler.Default);

        foreach (var action in _waiting.GetConsumingEnumerable())
        {
            action();
        }

        done.SetFromTask(running);
    })
    {
        IsBackground = true,
        Name = "Window",
    };

    /// <summary>Runs a test on a thread of its own.</summary>
    public static Task RunAsync(Func<IUiThread, Task> test)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        new WindowThread(test, done)._thread.Start();
        return done.Task;
    }

    public override void Post(SendOrPostCallback d, object? state) => Add(() => d(state));

    public Task InvokeAsync(Action action)
    {
        if (Thread.CurrentThread == _thread)
        {
            action();
            return Task.CompletedTask;
        }

        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        Add(() =>
        {
            try
            {
                action();
                done.SetResult();
            }
            catch (Exception exception)
            {
                done.SetException(exception);
            }
        });

        return done.Task;
    }

    private void Add(Action action)
    {
        // What comes after the test is over is nobody's.
        if (!_waiting.IsAddingCompleted)
        {
            _waiting.TryAdd(action);
        }
    }
}
