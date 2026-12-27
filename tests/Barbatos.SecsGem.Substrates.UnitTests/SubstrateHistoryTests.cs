// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text.Json;
using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Barbatos.SecsGem.Substrates.UnitTests;

/// <summary>Where a wafer has been and when - E90's <c>SubstHistory</c>.</summary>
public class SubstrateHistoryTests
{
    private const string Slot = "SLOT-1";
    private const string Chuck = "CHUCK";
    private const string Aligner = "ALIGNER";
    private const string Name = "W01";

    private static readonly DateTimeOffset Start = new(2026, 12, 27, 6, 5, 4, 120, TimeSpan.Zero);

    private static (SubstrateTracker Tracker, FakeTimeProvider Clock) Loaded()
    {
        var clock = new FakeTimeProvider(Start);
        var tracker = new SubstrateTracker(clock);

        tracker.AddLocation(Slot);
        tracker.AddLocation(Chuck);
        tracker.AddLocation(Aligner);
        Accepted(tracker.Add(Name, Slot));

        return (tracker, clock);
    }

    private static void Accepted(SubstrateResult result) => Assert.True(result.IsAccepted, result.Reason);

    /// <summary>The history as seconds since it began, which is what the tests below move the clock by.</summary>
    private static string[] Places(Substrate substrate)
        => [.. substrate.History.Select(static visit => $"{visit.LocationId} {Seconds(visit.TimeIn)}-{Seconds(visit.TimeOut)}")];

    private static string Seconds(DateTimeOffset? time) => time is { } instant ? $"{(instant - Start).TotalSeconds}" : string.Empty;

    [Fact]
    public void A_history_is_the_places_in_order_and_the_last_has_no_end()
    {
        var (tracker, clock) = Loaded();
        var wafer = tracker.FindSubstrate(Name)!;
        Assert.Equal(["SLOT-1 0-"], Places(wafer));

        clock.Advance(TimeSpan.FromSeconds(10));
        Accepted(tracker.MoveTo(Name, Chuck));
        Assert.Equal(["SLOT-1 0-10", "CHUCK 10-"], Places(wafer));

        // What it is worked on, and a move that goes nowhere, are not places.
        clock.Advance(TimeSpan.FromSeconds(5));
        Accepted(tracker.BeginProcessing(Name));
        Assert.False(tracker.MoveTo(Name, Slot).IsAccepted);
        Accepted(tracker.EndProcessing(Name, SubstrateProcessingState.Processed));
        Accepted(tracker.MoveTo(Name, Chuck));
        Assert.Equal(["SLOT-1 0-10", "CHUCK 10-"], Places(wafer));

        clock.Advance(TimeSpan.FromSeconds(5));
        Accepted(tracker.MoveTo(Name, Slot));
        Assert.Equal(["SLOT-1 0-10", "CHUCK 10-20", "SLOT-1 20-"], Places(wafer));

        // It is at its destination, and that is where its history stops.
        clock.Advance(TimeSpan.FromSeconds(5));
        Accepted(tracker.Remove(Name));
        Assert.Equal(["SLOT-1 0-10", "CHUCK 10-20", "SLOT-1 20-"], Places(wafer));
    }

    [Fact]
    public void A_wafer_that_is_lost_has_left_the_last_place_it_was_seen_at()
    {
        var (tracker, clock) = Loaded();
        clock.Advance(TimeSpan.FromSeconds(3));

        Accepted(tracker.Lose(Name));

        Assert.Equal(["SLOT-1 0-3"], Places(tracker.FindSubstrate(Name)!));
    }

    [Fact]
    public void An_event_is_told_when_the_history_says_the_same()
    {
        var (tracker, clock) = Loaded();
        List<string> seen = [];

        void See(string what) => seen.Add($"{what}: {string.Join(" ", Places(tracker.FindSubstrate(Name)!))}");

        tracker.SubstrateStateChanged += (_, args) => See($"{(int)args.Transition}");
        tracker.LocationChanged += (_, args) => See(args.Location.LocationId);
        clock.Advance(TimeSpan.FromSeconds(1));

        Accepted(tracker.MoveTo(Name, Chuck));

        Assert.Equal(
            ["SLOT-1: SLOT-1 0-1", "2: SLOT-1 0-1", "CHUCK: SLOT-1 0-1 CHUCK 1-"],
            seen);
    }

    [Fact]
    public void A_list_somebody_has_does_not_change()
    {
        var (tracker, _) = Loaded();
        var before = tracker.FindSubstrate(Name)!.History;

        Accepted(tracker.MoveTo(Name, Chuck));

        Assert.Null(Assert.Single(before).TimeOut);
    }

    [Fact]
    public void A_history_that_is_full_keeps_where_the_wafer_came_from()
    {
        var (tracker, clock) = Loaded();
        var wafer = tracker.FindSubstrate(Name)!;
        Assert.Equal(256, tracker.HistoryCapacity);
        tracker.HistoryCapacity = 3;

        foreach (var place in (string[])[Chuck, Aligner, Chuck, Aligner])
        {
            clock.Advance(TimeSpan.FromSeconds(1));
            Accepted(tracker.MoveTo(Name, place));
        }

        Assert.Equal(["SLOT-1 0-1", "CHUCK 3-4", "ALIGNER 4-"], Places(wafer));

        // Two is where it came from and where it is, and less than that says neither.
        tracker.HistoryCapacity = 2;
        clock.Advance(TimeSpan.FromSeconds(1));
        Accepted(tracker.MoveTo(Name, Chuck));
        Assert.Equal(["SLOT-1 0-1", "CHUCK 5-"], Places(wafer));
        Assert.Throws<ArgumentOutOfRangeException>(() => tracker.HistoryCapacity = 1);
    }

    [Fact]
    public void A_history_comes_back_and_goes_on()
    {
        var (tracker, clock) = Loaded();
        clock.Advance(TimeSpan.FromSeconds(1));
        Accepted(tracker.MoveTo(Name, Chuck));

        // Through a file, which is where a snapshot goes.
        var written = JsonSerializer.Serialize(tracker.Capture());
        clock.Advance(TimeSpan.FromSeconds(60));
        var restarted = new SubstrateTracker(clock);
        Assert.True(restarted.Restore(JsonSerializer.Deserialize<SubstrateTrackerSnapshot>(written)!).IsAccepted);
        var wafer = restarted.FindSubstrate(Name)!;
        Assert.Equal(["SLOT-1 0-1", "CHUCK 1-"], Places(wafer));

        Accepted(restarted.MoveTo(Name, Slot));
        Assert.Equal(["SLOT-1 0-1", "CHUCK 1-61", "SLOT-1 61-"], Places(wafer));
    }

    [Fact]
    public void A_snapshot_without_a_history_begins_one_at_the_next_move()
    {
        var restarted = new SubstrateTracker(new FakeTimeProvider(Start));

        Assert.True(restarted.Restore(new SubstrateTrackerSnapshot
        {
            Locations = [Chuck, Slot],
            Substrates = [new SubstrateSnapshot { SubstrateId = Name, LocationId = Chuck, TransportState = SubstrateTransportState.AtWork }],
        }).IsAccepted);
        Accepted(restarted.MoveTo(Name, Slot));

        Assert.Equal(["SLOT-1 0-"], Places(restarted.FindSubstrate(Name)!));
    }

    [Fact]
    public async Task A_host_reads_a_list_of_three_for_each_place()
    {
        var (tracker, clock) = Loaded();
        var provider = new SubstrateObjectProvider(tracker);
        clock.Advance(TimeSpan.FromSeconds(1.5));
        Accepted(tracker.MoveTo(Name, Chuck));

        var read = (await provider.LookAsync(SubstrateObjectProvider.SubstrateType, Name))!;

        Assert.Equal(
            SecsItem.L(
                SecsItem.L(SecsItem.A(Slot), SecsItem.A("2026122706050412"), SecsItem.A("2026122706050562")),
                SecsItem.L(SecsItem.A(Chuck), SecsItem.A("2026122706050562"), SecsItem.A(string.Empty))),
            read["SubstHistory"]);

        // A machine whose clock a host has set, and whose times have another form.
        tracker.FormatTime = static time => SecsTime.Format(time + TimeSpan.FromHours(1), SecsTimeFormat.Characters12);
        read = (await provider.LookAsync(SubstrateObjectProvider.SubstrateType, Name))!;
        Assert.Equal(SecsItem.A("261227070504"), read["SubstHistory"][0][1]);
        Assert.Equal(SecsItem.A("261227070505"), read["SubstHistory"][0][2]);
        Assert.Throws<ArgumentNullException>(() => tracker.FormatTime = null!);
    }

    [Fact]
    public void A_registered_tracker_takes_the_containers_clock()
    {
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(new FakeTimeProvider(Start));
        services.AddSecsGem().UseInMemoryTransport().AddSubstrateTracking(static tracker => tracker.AddLocation(Slot));
        using var provider = services.BuildServiceProvider();
        var tracker = provider.GetRequiredService<SubstrateTracker>();

        Accepted(tracker.Add(Name, Slot));

        Assert.Equal(["SLOT-1 0-"], Places(tracker.FindSubstrate(Name)!));
    }
}
