// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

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
    [InlineData(20.1)]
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

    [Fact]
    public void ATimerIsNotSetForATimeBeforeNow()
    {
        using var clock = new SimulationClock(_real);

        Assert.Throws<ArgumentOutOfRangeException>(() => clock.CreateTimer(_ => { }, null, TimeSpan.FromSeconds(-2), Timeout.InfiniteTimeSpan));
    }
}
