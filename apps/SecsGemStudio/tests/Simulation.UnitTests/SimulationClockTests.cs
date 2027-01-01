// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Time.Testing;
using Barbatos.SecsGemStudio.Tests;

namespace Barbatos.SecsGemStudio.Simulation.UnitTests;

public sealed class SimulationClockTests
{
    private readonly FakeTimeProvider _real = new();

    [Theory]
    [InlineData(1)]
    [InlineData(20)]
    [InlineData(0.5)]
    public void GoesAsManyTimesFasterAsItIsTold(double speed)
    {
        using var clock = new SimulationClock(_real, speed);
        var began = clock.GetUtcNow();
        var stamp = clock.GetTimestamp();

        _real.Advance(TimeSpan.FromSeconds(3));

        Assert.Equal(TimeSpan.FromSeconds(3 * speed), clock.Elapsed);
        Assert.Equal(TimeSpan.FromSeconds(3 * speed), clock.GetUtcNow() - began);
        Assert.Equal(TimeSpan.FromSeconds(3 * speed), clock.GetElapsedTime(stamp));
    }

    [Fact]
    public void AnotherSpeedKeepsWhatHasGoneBy()
    {
        using var clock = new SimulationClock(_real, 10);

        _real.Advance(TimeSpan.FromSeconds(1));
        clock.Speed = 2;
        _real.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(TimeSpan.FromSeconds(12), clock.Elapsed);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1000.1)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    public void DoesNotGoAtJustAnySpeed(double speed)
    {
        using var clock = new SimulationClock(_real);

        Assert.Throws<ArgumentOutOfRangeException>(() => new SimulationClock(_real, speed));
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Speed = speed);
        Assert.Equal(1, clock.Speed);
    }

    [Fact(Timeout = 15_000)]
    public async Task ATimerThatHasBegunFollowsTheSpeed()
    {
        using var clock = new SimulationClock(_real);
        var over = Task.Delay(TimeSpan.FromSeconds(45), clock, TestContext.Current.CancellationToken);

        _real.Advance(TimeSpan.FromSeconds(5));
        clock.Speed = 20;
        _real.Advance(TimeSpan.FromSeconds(1.9));
        Assert.Equal(TimeSpan.FromSeconds(43), clock.Elapsed);
        Assert.False(over.IsCompleted);

        _real.Advance(TimeSpan.FromSeconds(0.1));
        await over;
    }

    [Fact(Timeout = 15_000)]
    public async Task NothingIsDueWhileItStandsStill()
    {
        using var clock = new SimulationClock(_real, isPaused: true);
        var rang = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var timer = clock.CreateTimer(_ => rang.TrySetResult(), null, TimeSpan.FromSeconds(1), Timeout.InfiniteTimeSpan);

        _real.Advance(TimeSpan.FromHours(1));
        Assert.Equal(TimeSpan.Zero, clock.Elapsed);

        clock.IsPaused = false;
        _real.Advance(TimeSpan.FromSeconds(0.9));
        clock.IsPaused = true;
        _real.Advance(TimeSpan.FromHours(1));
        Assert.Equal(TimeSpan.FromSeconds(0.9), clock.Elapsed);
        Assert.False(rang.Task.IsCompleted);

        clock.IsPaused = false;
        _real.Advance(TimeSpan.FromSeconds(0.1));
        await rang.Task.WaitAsync(TestContext.Current.CancellationToken);
    }

    [Fact(Timeout = 15_000)]
    public async Task ATimerComesAgainAfterItsPeriodUntilItIsPutAway()
    {
        using var clock = new SimulationClock(_real, 2);
        using var rang = new SemaphoreSlim(0);
        var timer = clock.CreateTimer(_ => rang.Release(), null, TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(2));

        _real.Advance(TimeSpan.FromSeconds(1.9));
        Assert.Equal(0, rang.CurrentCount);

        _real.Advance(TimeSpan.FromSeconds(0.1));
        await rang.WaitAsync(TestContext.Current.CancellationToken);
        _real.Advance(TimeSpan.FromSeconds(1));
        await rang.WaitAsync(TestContext.Current.CancellationToken);

        await timer.DisposeAsync();
        Assert.False(timer.Change(TimeSpan.Zero, Timeout.InfiniteTimeSpan));
        _real.Advance(TimeSpan.FromHours(1));
        Assert.Equal(0, rang.CurrentCount);
    }

    /// <summary>A real timer drops what is less than a millisecond, and must not come before its time for it.</summary>
    [Fact(Timeout = 15_000)]
    public async Task DoesNotRingBeforeTheTime()
    {
        using var clock = new SimulationClock(TimeProvider.System, 7);
        var began = clock.Elapsed;

        await Task.Delay(TimeSpan.FromMilliseconds(50.3), clock, TestContext.Current.CancellationToken);

        Assert.True(clock.Elapsed - began >= TimeSpan.FromMilliseconds(50.3));
    }

    /// <summary>
    /// A fast clock goes by steps, and sleeps in between. Once it was told to sleep for ever, which is what minus one
    /// millisecond means, when the next timer was that near.
    /// </summary>
    [Fact(Timeout = 30_000)]
    public async Task AFastClockNeverSleepsForEver()
    {
        using var clock = new SimulationClock(TimeProvider.System, RunRequest.FastestSpeed);

        // Each as far away as it takes for the next to be found at another part of a millisecond.
        for (var number = 0; number < 300; number++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(200 + (number * 17.3)), clock, TestContext.Current.CancellationToken);
        }

        Assert.True(clock.Elapsed >= TimeSpan.FromMilliseconds(Enumerable.Range(0, 300).Sum(number => 200 + (number * 17.3)) - 1), $"{clock.Elapsed}");
    }

    /// <summary>A run puts it away when it is over, and so does whoever has the run.</summary>
    [Fact(Timeout = 30_000)]
    public async Task AFastClockCanBePutAwayTwice()
    {
        var clock = new SimulationClock(TimeProvider.System, RunRequest.FastestSpeed);
        await Task.Delay(TimeSpan.FromSeconds(5), clock, TestContext.Current.CancellationToken);
        clock.Dispose();

        // What its thread slept on is gone when that has ended.
        await Task.Delay(50, TestContext.Current.CancellationToken);
        clock.Dispose();
    }

    [Fact(Timeout = 30_000)]
    public async Task AFastClockStopsAtEveryTimer()
    {
        using var clock = new SimulationClock(TimeProvider.System, RunRequest.FastestSpeed, isPaused: true);
        var rang = new ConcurrentQueue<(int Number, TimeSpan At)>();
        var all = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var timers = Enumerable.Range(1, 50).Select(number => clock.CreateTimer(
            _ =>
            {
                rang.Enqueue((number, clock.Elapsed));

                if (rang.Count == 50)
                {
                    all.TrySetResult();
                }
            },
            null,
            TimeSpan.FromSeconds(number * 10),
            Timeout.InfiniteTimeSpan)).ToArray();

        clock.IsPaused = false;
        await all.Task.WaitAsync(TestContext.Current.CancellationToken);

        // In their order, and none of them long after its time: whoever it wakes has all of it to do with what is next.
        Assert.Equal(Enumerable.Range(1, 50), rang.Select(one => one.Number));
        Assert.All(rang, one => Assert.InRange(one.At.TotalSeconds, one.Number * 10, (one.Number * 10) + 5));
        Assert.All(timers, timer => timer.Dispose());
    }

    /// <summary>What waits for an answer waits by this clock, and the answer comes by the one on the wall.</summary>
    [Theory(Timeout = 30_000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AFastClockIsCarefulWhileSomebodyHasToDo(bool isWork)
    {
        using var clock = new SimulationClock(TimeProvider.System, RunRequest.FastestSpeed);

        using (isWork ? clock.Working() : clock.Careful(TimeSpan.FromHours(1)))
        {
            var (real, began) = (Stopwatch.StartNew(), clock.Elapsed);
            await Task.Delay(60, TestContext.Current.CancellationToken);
            var went = clock.Elapsed - began;
            Assert.True(went <= (real.Elapsed * RunRequest.CarefulSpeed) + TimeSpan.FromMilliseconds(1), $"{went} in {real.Elapsed}");
            Assert.True(went >= TimeSpan.FromMilliseconds(60 * RunRequest.CarefulSpeed * 0.9), $"{went} in {real.Elapsed}");
        }

        // And then it goes on as it did: an hour is over in seconds.
        await Task.Delay(TimeSpan.FromHours(1), clock, TestContext.Current.CancellationToken);
    }

    /// <summary>An answer that never comes does not hold a shift up.</summary>
    [Fact(Timeout = 30_000)]
    public async Task NobodyIsCarefulForLongerThanItTakes()
    {
        using var clock = new SimulationClock(TimeProvider.System, RunRequest.FastestSpeed);
        _ = clock.Careful(TimeSpan.FromSeconds(2));

        await Task.Delay(TimeSpan.FromHours(2), clock, TestContext.Current.CancellationToken);
    }

    [Fact]
    public void AClockIsPutAwayTwiceAsWellAsOnce()
    {
        var clock = new SimulationClock(TimeProvider.System, RunRequest.FastestSpeed);

        clock.Dispose();
        clock.Dispose();
    }

    [Fact]
    public void ATimerIsNotSetForATimeBeforeNow()
    {
        using var clock = new SimulationClock(_real);

        Assert.Throws<ArgumentOutOfRangeException>(() => clock.CreateTimer(_ => { }, null, TimeSpan.FromSeconds(-2), Timeout.InfiniteTimeSpan));
    }
}
