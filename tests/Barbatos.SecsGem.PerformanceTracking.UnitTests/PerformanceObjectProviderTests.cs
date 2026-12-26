// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.Testing;
using Microsoft.Extensions.Time.Testing;

namespace Barbatos.SecsGem.PerformanceTracking.UnitTests;

/// <summary>
/// E116 over stream 14, which is the whole of its wire presence.
/// </summary>
/// <remarks>
/// E116 defines no messages, so there is nothing else a host can see. What makes this provider
/// unlike every other one in the stack is that it is read-only: a host that
/// could assign an EPT state could record a chamber as productive while it stood empty, so the
/// refusals here are the feature and they have tests of their own.
/// </remarks>
public class PerformanceObjectProviderTests
{
    private const string Type = PerformanceObjectProvider.ModuleType;
    private const string Chamber = "PM1";
    private const string Recipe = "RECIPE-7";

    private static readonly DateTimeOffset Start = new(2026, 3, 1, 6, 0, 0, TimeSpan.Zero);

    private static (PerformanceObjectProvider Provider, PerformanceTracker Tracker, FakeTimeProvider Clock) Build()
    {
        var clock = new FakeTimeProvider(Start);
        var tracker = new PerformanceTracker(clock);

        tracker.AddModule(Chamber);
        tracker.AddModule("PM2");

        return (new PerformanceObjectProvider(tracker), tracker, clock);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static async Task<Dictionary<string, SecsItem>> ReadAsync(PerformanceObjectProvider provider, string module, params string[] attributes)
        => (await provider.LookAsync(Type, module, attributes))!;

    [Fact]
    public async Task There_is_one_object_type_whether_or_not_a_module_is_declared()
    {
        var provider = new PerformanceObjectProvider(new PerformanceTracker());

        var types = await provider.GetObjectTypesAsync(TestContext.Current.CancellationToken);

        Assert.Equal(PerformanceObjectProvider.ModuleType, Assert.Single(types));
    }

    [Fact]
    public async Task The_instances_are_the_modules_the_machine_declared()
    {
        var (provider, _, _) = Build();

        var instances = await provider.GetInstancesAsync(
            PerformanceObjectProvider.ModuleType,
            TestContext.Current.CancellationToken);

        Assert.Equal(2, instances.Count);
        Assert.Contains(Chamber, instances);
        Assert.Contains("PM2", instances);
    }

    [Fact]
    public async Task Another_standard_object_type_is_not_this_provider_business()
    {
        var (provider, _, _) = Build();

        Assert.Empty(await provider.GetInstancesAsync("Carrier", Token));
        Assert.Empty(await provider.GetAttributeNamesAsync("Carrier", Token));
        Assert.Null(await provider.LookAsync("Carrier", Chamber));
        Assert.Null(await provider.LookAsync(Type, "PM9"));
    }

    [Fact]
    public async Task Every_attribute_name_a_host_discovers_is_one_it_can_read()
    {
        var (provider, _, _) = Build();

        var names = await provider.GetAttributeNamesAsync(Type, Token);

        Assert.Contains("EPTState", names);
        Assert.Contains("TaskName", names);
        Assert.Contains("BlockedReasonCode", names);
        Assert.Contains("TimeExecuting", names);
        Assert.Equal(names, (await ReadAsync(provider, Chamber)).Keys);
    }

    [Fact]
    public async Task An_idle_module_reports_its_state_and_nothing_it_does_not_have()
    {
        var (provider, _, _) = Build();

        var read = await ReadAsync(provider, Chamber);

        Assert.Equal(nameof(PerformanceState.Idle), read["EPTState"].GetString());
        Assert.Equal(nameof(PerformanceState.Idle), read["PreviousEPTState"].GetString());

        // A zero-length item rather than a word a host would have to know not to believe.
        Assert.Equal(0, read["BlockedReasonCode"].Count);
        Assert.Equal(0, read["BlockedReasonText"].Count);
        Assert.Equal(0, read["TaskName"].Count);
        Assert.Equal(0, read["TaskType"].Count);
        Assert.Equal(0, read["TaskStartTime"].Count);
    }

    [Fact]
    public async Task An_executing_module_reports_the_task_and_when_it_started()
    {
        var (provider, tracker, clock) = Build();

        clock.Advance(TimeSpan.FromMinutes(5));

        Assert.True(tracker.BeginTask(Chamber, Recipe, PerformanceTaskTypes.Process).IsAccepted);

        clock.Advance(TimeSpan.FromMinutes(10));

        var read = await ReadAsync(provider, Chamber);

        Assert.Equal(nameof(PerformanceState.Executing), read["EPTState"].GetString());
        Assert.Equal(nameof(PerformanceState.Idle), read["PreviousEPTState"].GetString());
        Assert.Equal(Recipe, read["TaskName"].GetString());
        Assert.Equal(PerformanceTaskTypes.Process, read["TaskType"].GetString());
        Assert.Equal("20260301060500", read["TaskStartTime"].GetString()[..14]);
        Assert.Equal("20260301060500", read["EPTStateEntryTime"].GetString()[..14]);
    }

    [Fact]
    public async Task A_timestamp_is_the_sixteen_character_form_the_catalogue_gives()
    {
        var (provider, _, _) = Build();

        var read = await ReadAsync(provider, Chamber, "EPTStateEntryTime");

        // TIMESTAMP is A|16 in the catalogue, and that is the one item here with a format the
        // reference data actually pins down.
        Assert.Equal(16, read["EPTStateEntryTime"].Count);
        Assert.Equal("2026030106000000", read["EPTStateEntryTime"].GetString());
    }

    [Fact]
    public async Task A_blocked_module_reports_what_is_stopping_it()
    {
        var (provider, tracker, _) = Build();

        Assert.True(tracker.BeginTask(Chamber, Recipe).IsAccepted);
        Assert.True(tracker.Block(Chamber, "NO_MATERIAL", "the load port is empty").IsAccepted);

        var read = await ReadAsync(provider, Chamber);

        Assert.Equal(nameof(PerformanceState.Blocked), read["EPTState"].GetString());
        Assert.Equal("NO_MATERIAL", read["BlockedReasonCode"].GetString());
        Assert.Equal("the load port is empty", read["BlockedReasonText"].GetString());

        // The task is still the module's, which is what a host needs to know to attribute the
        // delay to the lot that is waiting on it.
        Assert.Equal(Recipe, read["TaskName"].GetString());
    }

    [Fact]
    public async Task The_times_come_back_as_whole_seconds()
    {
        var (provider, tracker, clock) = Build();

        Assert.True(tracker.BeginTask(Chamber, Recipe).IsAccepted);
        clock.Advance(TimeSpan.FromMinutes(10));
        Assert.True(tracker.Block(Chamber, "NO_MATERIAL").IsAccepted);
        clock.Advance(TimeSpan.FromMinutes(2));
        Assert.True(tracker.EndTask(Chamber).IsAccepted);

        var read = await ReadAsync(provider, Chamber);

        Assert.Equal(600u, read["TimeExecuting"].FirstValueOrDefault<uint>());
        Assert.Equal(120u, read["TimeBlocked"].FirstValueOrDefault<uint>());
        Assert.Equal(0u, read["TimeIdle"].FirstValueOrDefault<uint>());
        Assert.Equal(120u, read["TimeInState"].FirstValueOrDefault<uint>());
        Assert.Equal(1u, read["TasksCompleted"].FirstValueOrDefault<uint>());
        Assert.Equal(0u, read["TasksAbandoned"].FirstValueOrDefault<uint>());
    }

    [Fact]
    public async Task An_attribute_nobody_defined_is_left_out_rather_than_invented()
    {
        var (provider, _, _) = Build();

        var read = await ReadAsync(provider, Chamber, "EPTState", "Temperature");

        Assert.Single(read);
        Assert.Contains("EPTState", read.Keys);
    }

    [Fact]
    public async Task Nothing_here_can_be_set()
    {
        var (provider, tracker, _) = Build();

        foreach (var name in await provider.GetAttributeNamesAsync(Type, Token))
        {
            Assert.Equal([ServiceErrorCodes.ReadOnlyAttribute], await provider.TellAsync(Type, Chamber, (name, SecsItem.A("Executing"))));
        }

        Assert.Equal([ServiceErrorCodes.UnknownAttributeName], await provider.TellAsync(Type, Chamber, ("Temperature", SecsItem.U1(1))));
        Assert.Equal(PerformanceState.Idle, tracker.FindModule(Chamber)!.State);
    }

    [Fact]
    public async Task A_module_cannot_be_created_or_deleted_by_asking()
    {
        // The interface's own refusals, deliberately left alone: a module is hardware, and a host cannot
        // bring a chamber into existence by asking for one.
        IObjectProvider provider = Build().Provider;

        Assert.Equal([ServiceErrorCodes.UnsupportedOption], (await provider.MakeAsync(Type)).Errors.Codes());
        Assert.Equal([ServiceErrorCodes.UnsupportedOption], await provider.DropAsync(Type, Chamber));
        Assert.Equal(2, (await provider.GetInstancesAsync(Type, Token)).Count);
    }

    [Fact]
    public async Task Null_arguments_throw()
    {
        var (provider, _, _) = Build();

        Assert.Throws<ArgumentNullException>(static () => new PerformanceObjectProvider(null!));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await provider.GetInstancesAsync(null!, Token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await provider.GetAttributeNamesAsync(null!, Token));
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await provider.ReadAsync(new ObjectName(Type, Chamber), null!, Token));
    }
}
