// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text.Json;
using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.Testing;

namespace Barbatos.SecsGem.Substrates.UnitTests;

/// <summary>Whether anybody is told when a place fills up or empties - E90's <c>DisableEvents</c>.</summary>
public class SubstrateLocationTests
{
    private const string Location = SubstrateObjectProvider.SubstrateLocationType;
    private const string Slot = "SLOT-1";
    private const string Aligner = "ALIGNER";
    private const string Chuck = "CHUCK";
    private const string Name = "W01";

    private static (SubstrateTracker Tracker, IObjectProvider Provider, List<string> Seen) Loaded()
    {
        var tracker = new SubstrateTracker();

        tracker.AddLocation(Slot);
        tracker.AddLocation(Aligner);
        tracker.AddLocation(Chuck);
        Assert.True(tracker.Add(Name, Slot).IsAccepted);

        List<string> seen = [];

        tracker.LocationChanged += (_, args) => seen.Add($"{args.Location.LocationId} {args.Transition}");
        tracker.SubstrateStateChanged += (_, args) => seen.Add($"{(int)args.Transition}");

        return (tracker, new SubstrateObjectProvider(tracker), seen);
    }

    [Fact]
    public void A_silent_place_fills_up_and_empties_and_says_nothing()
    {
        var (tracker, _, seen) = Loaded();

        Assert.True(tracker.SetEventsDisabled(Aligner, true).IsAccepted);
        Assert.True(tracker.MoveTo(Name, Aligner).IsAccepted);

        // It is occupied all the same, and the wafer's own event is not the place's to silence.
        Assert.Equal((SubstrateLocationState.Occupied, Name), (tracker.FindLocation(Aligner)!.State, tracker.FindLocation(Aligner)!.SubstrateId));
        Assert.True(tracker.MoveTo(Name, Chuck).IsAccepted);
        Assert.Equal(["SLOT-1 2", "2", "CHUCK 1", "4"], seen);
        Assert.Equal(SubstrateLocationState.Unoccupied, tracker.FindLocation(Aligner)!.State);

        seen.Clear();
        Assert.True(tracker.SetEventsDisabled(Aligner, false).IsAccepted);
        Assert.True(tracker.MoveTo(Name, Aligner).IsAccepted);
        Assert.Equal(["CHUCK 2", "ALIGNER 1", "4"], seen);
    }

    [Fact]
    public void A_place_there_is_none_of_is_refused()
    {
        var (tracker, _, _) = Loaded();

        Assert.False(tracker.SetEventsDisabled("NOWHERE", true).IsAccepted);
        Assert.Null(tracker.FindLocation("NOWHERE"));
        Assert.Throws<ArgumentNullException>(() => tracker.SetEventsDisabled(null!, true));
    }

    [Fact]
    public async Task A_host_silences_a_place_and_lets_it_speak_again()
    {
        var (tracker, provider, _) = Loaded();

        async Task<SecsItem> LookAsync() => (await provider.LookAsync(Location, Aligner, "DisableEvents"))!["DisableEvents"];

        Assert.Equal(SecsItem.Boolean(false), await LookAsync());
        Assert.Empty(await provider.TellAsync(Location, Aligner, ("DisableEvents", SecsItem.Boolean(true))));
        Assert.Equal(SecsItem.Boolean(true), await LookAsync());
        Assert.True(tracker.FindLocation(Aligner)!.AreEventsDisabled);
        Assert.False(tracker.FindLocation(Chuck)!.AreEventsDisabled);

        // What is not one yes or no changes nothing, and neither does a set with something else wrong in it.
        foreach (var value in (SecsItem[])[SecsItem.Boolean(), SecsItem.Boolean(false, false), SecsItem.U1(0), SecsItem.A("false")])
        {
            Assert.Equal([ServiceErrorCodes.InvalidAttributeValue], await provider.TellAsync(Location, Aligner, ("DisableEvents", value)));
        }

        Assert.Equal(
            [ServiceErrorCodes.ReadOnlyAttribute],
            await provider.TellAsync(Location, Aligner, ("DisableEvents", SecsItem.Boolean(false)), ("SubstID", SecsItem.A(Name))));
        Assert.True(tracker.FindLocation(Aligner)!.AreEventsDisabled);

        Assert.Empty(await provider.TellAsync(Location, Aligner, ("DisableEvents", SecsItem.Boolean(false))));
        Assert.False(tracker.FindLocation(Aligner)!.AreEventsDisabled);
        Assert.Equal([ServiceErrorCodes.UnknownObjectInstance], await provider.TellAsync(Location, "NOWHERE", ("DisableEvents", SecsItem.Boolean(true))));
    }

    [Fact]
    public void What_a_host_said_of_a_place_comes_back()
    {
        var (tracker, _, _) = Loaded();

        Assert.True(tracker.SetEventsDisabled(Aligner, true).IsAccepted);

        var written = JsonSerializer.Serialize(tracker.Capture());
        var restarted = new SubstrateTracker();

        // The machine starts as it always does, with other places silent than the host left so.
        foreach (var place in (string[])[Slot, Aligner, Chuck, "ADDED"])
        {
            restarted.AddLocation(place);
        }

        Assert.True(restarted.SetEventsDisabled(Chuck, true).IsAccepted);
        Assert.True(restarted.SetEventsDisabled("ADDED", true).IsAccepted);
        Assert.True(restarted.Restore(JsonSerializer.Deserialize<SubstrateTrackerSnapshot>(written)!).IsAccepted);

        Assert.True(restarted.FindLocation(Aligner)!.AreEventsDisabled);
        Assert.False(restarted.FindLocation(Chuck)!.AreEventsDisabled);

        // One the snapshot has never heard of is as the machine declared it.
        Assert.True(restarted.FindLocation("ADDED")!.AreEventsDisabled);
    }
}
