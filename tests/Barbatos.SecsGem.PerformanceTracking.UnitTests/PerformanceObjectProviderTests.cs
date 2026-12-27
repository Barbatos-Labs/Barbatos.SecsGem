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
/// E116 defines no messages, so there is nothing else a host can see. A host that could assign an EPT
/// state could record a chamber as productive while it stood empty, so the refusals here are the feature
/// and they have tests of their own.
/// </remarks>
public class PerformanceObjectProviderTests
{
    private const string Type = PerformanceObjectProvider.TrackerType;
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

        Assert.Equal("EPTTracker", Assert.Single(types));
    }

    [Fact]
    public async Task The_instances_are_the_modules_the_machine_declared()
    {
        var (provider, _, _) = Build();

        var instances = await provider.GetInstancesAsync(
            Type,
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
    public async Task Every_attribute_has_the_name_and_the_format_the_manual_prints()
    {
        var clock = new FakeTimeProvider(Start);
        var tracker = new PerformanceTracker(clock);
        var provider = new PerformanceObjectProvider(tracker);

        tracker.AddModule(Chamber, new PerformanceModuleOptions
        {
            ElementName = "ChamberA",
            EventId = 11601,
            DisabledTransitions = [PerformanceTransition.BusyToBusy, PerformanceTransition.PowerUp],
        });

        // Every field filled, because an empty item would have fitted any format.
        Assert.True(tracker.BeginTask(Chamber, "PURGE", PerformanceTaskType.Support).IsAccepted);
        Assert.True(tracker.BeginTask(Chamber, Recipe, PerformanceTaskType.Process).IsAccepted);
        clock.Advance(TimeSpan.FromSeconds(75.9));
        Assert.True(tracker.Block(Chamber, PerformanceBlockedReason.ErrorCondition, "the pump has stopped").IsAccepted);

        var names = await provider.GetAttributeNamesAsync(Type, Token);
        var read = await ReadAsync(provider, Chamber);

        Assert.Equal(names, read.Keys);
        Assert.Equal("BlockedReason", names[0]);
        Assert.Equal("TrackerEventID", names[^1]);
        Assert.Equal(
            new Dictionary<string, SecsItem>
            {
                ["BlockedReason"] = SecsItem.U1(3),
                ["BlockedReasonText"] = SecsItem.A("the pump has stopped"),
                ["DisableEventOnTransition"] = SecsItem.L(SecsItem.U1(1), SecsItem.U1(4)),
                ["EPTElementType"] = SecsItem.U1(1),
                ["EPTState"] = SecsItem.U1(2),
                ["EPTStateTime"] = SecsItem.U4(75),
                ["EPTElementName"] = SecsItem.A("ChamberA"),
                ["PreviousEPTState"] = SecsItem.U1(1),
                ["PreviousTaskName"] = SecsItem.A("PURGE"),
                ["PreviousTaskType"] = SecsItem.U1(3),
                ["TaskName"] = SecsItem.A(Recipe),
                ["TaskType"] = SecsItem.U1(2),
                ["EPTTransitionTimestamp"] = SecsItem.A("2026030106011590"),
                ["Transition"] = SecsItem.U1(5),
                ["TrackerEventID"] = SecsItem.I4(11601),
            },
            read);
    }

    [Theory]
    [InlineData(SecsTimeFormat.Characters12)]
    [InlineData(SecsTimeFormat.Characters16)]
    [InlineData(SecsTimeFormat.Extended)]
    public async Task The_timestamp_has_the_form_the_tracker_was_given(SecsTimeFormat format)
    {
        var tracker = new PerformanceTracker();
        Assert.Equal(SecsTimeFormat.Characters16, tracker.TimeFormat);
        tracker.TimeFormat = format;
        var module = tracker.AddModule(Chamber);

        var read = await ReadAsync(new PerformanceObjectProvider(tracker), Chamber);

        Assert.Equal(SecsItem.A(SecsTime.Format(module.StateSince, format)), read["EPTTransitionTimestamp"]);
    }

    [Fact]
    public void The_codes_are_the_ones_the_manual_prints()
    {
        Assert.Equal(["Idle", "Busy", "Blocked", "NoState"], Codes<PerformanceState>(0, 3));
        Assert.Equal(["Equipment", "ProductionModule", "LoadPortModule"], Codes<PerformanceElementType>(0, 2));
        Assert.Equal(
            ["NoTask", "Unspecified", "Process", "Support", "EquipmentMaintenance", "EquipmentDiagnostics", "Waiting"],
            Codes<PerformanceTaskType>(0, 6));
        Assert.Equal(
            [
                "NotBlocked", "Unknown", "SafetyThreshold", "ErrorCondition", "ParametricException",
                "Aborted", "Paused", "Spare7", "Spare8", "Spare9",
            ],
            Codes<PerformanceBlockedReason>(0, 9));

        static IEnumerable<string> Codes<T>(int first, int last)
            where T : struct, Enum
        {
            Assert.Equal(last - first + 1, Enum.GetValues<T>().Length);

            return Enumerable.Range(first, last - first + 1).Select(code => ((T)Enum.ToObject(typeof(T), code)).ToString());
        }
    }

    [Fact]
    public async Task A_module_that_has_just_come_up_says_so_and_nothing_it_does_not_have()
    {
        var (provider, _, _) = Build();

        var read = await ReadAsync(provider, Chamber);

        Assert.Equal(SecsItem.U1(0), read["EPTState"]);
        Assert.Equal(SecsItem.U1(3), read["PreviousEPTState"]);
        Assert.Equal(SecsItem.U1(1), read["Transition"]);
        Assert.Equal(SecsItem.U4(0), read["EPTStateTime"]);

        // The codes for "none" are codes, and the words beside them are zero-length.
        Assert.Equal(SecsItem.U1(0), read["BlockedReason"]);
        Assert.Equal(SecsItem.U1(0), read["TaskType"]);
        Assert.Equal(SecsItem.U1(0), read["PreviousTaskType"]);
        Assert.Equal(0, read["BlockedReasonText"].Count);
        Assert.Equal(0, read["TaskName"].Count);
        Assert.Equal(0, read["PreviousTaskName"].Count);
        Assert.Equal(0, read["DisableEventOnTransition"].Count);

        // And an event nobody named is empty rather than nought, which is an event a machine may have.
        Assert.Equal(SecsFormat.I4, read["TrackerEventID"].Format);
        Assert.Equal(0, read["TrackerEventID"].Count);
    }

    [Fact]
    public async Task A_module_that_came_unblocked_stops_saying_why_it_was()
    {
        var (provider, tracker, clock) = Build();

        Assert.True(tracker.BeginTask(Chamber, Recipe).IsAccepted);
        Assert.True(tracker.Block(Chamber, PerformanceBlockedReason.Paused, "by the operator").IsAccepted);

        // The task is still the module's, which is what a host needs to know to attribute the
        // delay to the lot that is waiting on it.
        Assert.Equal(Recipe, (await ReadAsync(provider, Chamber))["TaskName"].GetString());

        clock.Advance(TimeSpan.FromMinutes(2));
        Assert.True(tracker.Unblock(Chamber).IsAccepted);

        var read = await ReadAsync(provider, Chamber);

        Assert.Equal(SecsItem.U1(0), read["BlockedReason"]);
        Assert.Equal(0, read["BlockedReasonText"].Count);
        Assert.Equal(SecsItem.U4(120), read["EPTStateTime"]);
        Assert.Equal(SecsItem.U1(6), read["Transition"]);
    }

    [Fact]
    public async Task What_is_longer_than_an_attribute_is_cut_there_and_whole_in_the_model()
    {
        var (provider, tracker, _) = Build();
        var name = new string('R', 100);
        var text = new string('t', 81);

        Assert.True(tracker.BeginTask(Chamber, name).IsAccepted);
        Assert.True(tracker.Block(Chamber, PerformanceBlockedReason.Unknown, text).IsAccepted);

        var read = await ReadAsync(provider, Chamber);

        Assert.Equal(new string('R', 80), read["TaskName"].GetString());
        Assert.Equal(new string('t', 80), read["BlockedReasonText"].GetString());
        Assert.Equal(name, tracker.FindModule(Chamber)!.CurrentTask!.Name);
        Assert.Equal(text, tracker.FindModule(Chamber)!.BlockedReason!.Text);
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
    public async Task Nothing_here_can_be_set_but_the_name()
    {
        var (provider, tracker, _) = Build();

        foreach (var name in (await provider.GetAttributeNamesAsync(Type, Token)).Where(one => one != "EPTElementName"))
        {
            Assert.Equal([ServiceErrorCodes.ReadOnlyAttribute], await provider.TellAsync(Type, Chamber, (name, SecsItem.U1(1))));
        }

        Assert.Equal([ServiceErrorCodes.UnknownAttributeName], await provider.TellAsync(Type, Chamber, ("Temperature", SecsItem.U1(1))));
        Assert.Equal(PerformanceState.Idle, tracker.FindModule(Chamber)!.State);
    }

    [Fact]
    public async Task The_factory_names_a_module_and_no_two_the_same()
    {
        var (provider, tracker, _) = Build();
        var module = tracker.FindModule(Chamber)!;

        Assert.Empty(await provider.TellAsync(Type, Chamber, ("EPTElementName", SecsItem.A("ETCH-A  "))));
        Assert.Equal("ETCH-A", module.ElementName);

        Assert.Equal([ServiceErrorCodes.InvalidAttributeValue], await provider.TellAsync(Type, "PM2", ("EPTElementName", SecsItem.A("ETCH-A"))));
        Assert.Equal([ServiceErrorCodes.InvalidAttributeValue], await provider.TellAsync(Type, Chamber, ("EPTElementName", SecsItem.U1(1))));
        Assert.Equal([ServiceErrorCodes.InvalidAttributeValue], await provider.TellAsync(Type, Chamber, ("EPTElementName", SecsItem.A(new string('M', 81)))));

        // One thing wrong and nothing is written, the good half included.
        Assert.Equal(
            [ServiceErrorCodes.ReadOnlyAttribute],
            await provider.TellAsync(Type, Chamber, ("EPTElementName", SecsItem.A("ETCH-B")), ("EPTState", SecsItem.U1(1))));
        Assert.Equal("ETCH-A", module.ElementName);
        Assert.Equal("PM2", tracker.FindModule("PM2")!.ElementName);

        // Nothing to set is nothing wrong, and not a name taken away.
        Assert.Empty(await provider.TellAsync(Type, Chamber));
        Assert.Equal("ETCH-A", module.ElementName);

        Assert.Empty(await provider.TellAsync(Type, Chamber, ("EPTElementName", SecsItem.A(string.Empty))));
        Assert.Equal(string.Empty, module.ElementName);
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
