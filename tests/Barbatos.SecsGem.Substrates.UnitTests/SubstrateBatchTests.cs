// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Text.Json;
using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.Testing;

namespace Barbatos.SecsGem.Substrates.UnitTests;

/// <summary>A place that holds several substrates at once - E90's <c>BatchLoc</c>.</summary>
public class SubstrateBatchTests
{
    private const string Substrate = SubstrateObjectProvider.SubstrateType;
    private const string Location = SubstrateObjectProvider.SubstrateLocationType;
    private const string Batch = SubstrateObjectProvider.BatchLocationType;
    private const string Boat = "BOAT";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static (SubstrateTracker Tracker, IObjectProvider Provider, List<string> Seen) Furnace()
    {
        var tracker = new SubstrateTracker { AllowsHostRegistration = true };

        tracker.AddLocation("SLOT-1");
        tracker.AddLocation("SLOT-2");
        tracker.AddBatchLocation(Boat, 3);
        Assert.True(tracker.Add("W01", "SLOT-1").IsAccepted);
        Assert.True(tracker.Add("W02", "SLOT-2").IsAccepted);

        List<string> seen = [];

        tracker.LocationChanged += (_, args) => seen.Add($"{args.Location.LocationId} {args.Transition}");
        tracker.BatchLocationChanged += (_, args) => seen.Add($"{args.BatchLocation.BatchLocationId} {args.Transition} {args.Previous}-{args.Current} {args.BatchLocation.State}");

        return (tracker, new SubstrateObjectProvider(tracker), seen);
    }

    [Fact]
    public void The_first_wafer_fills_it_and_the_last_one_empties_it()
    {
        var (tracker, _, seen) = Furnace();
        var boat = tracker.FindBatchLocation(Boat)!;

        Assert.Equal(["BOAT.1", "BOAT.2", "BOAT.3"], boat.Positions.Select(static one => one.LocationId));
        Assert.Equal(["1", "2", "3"], boat.Positions.Select(static one => one.BatchPosition));
        Assert.All(boat.Positions, one => Assert.Same(boat, one.Batch));
        Assert.Same(boat, Assert.Single(tracker.BatchLocations));

        Assert.True(tracker.MoveTo("W01", "BOAT.1").IsAccepted);
        Assert.True(tracker.MoveTo("W02", "BOAT.3").IsAccepted);
        Assert.False(tracker.MoveTo("W02", "BOAT.1").IsAccepted);
        Assert.False(tracker.MoveTo("W02", "BOAT.4").IsAccepted);
        Assert.Equal(["SLOT-1 2", "BOAT 1 Unoccupied-Occupied Occupied", "SLOT-2 2"], seen);

        seen.Clear();
        Assert.True(tracker.MoveTo("W01", "SLOT-1").IsAccepted);
        Assert.Equal(SubstrateLocationState.Occupied, boat.State);
        Assert.True(tracker.MoveTo("W02", "SLOT-2").IsAccepted);
        Assert.Equal(["SLOT-1 1", "BOAT 2 Occupied-Unoccupied Unoccupied", "SLOT-2 1"], seen);
    }

    [Fact]
    public void A_wafer_that_moves_inside_it_has_not_left_it()
    {
        var (tracker, _, seen) = Furnace();

        tracker.AddBatchLocation("OTHER", 1);
        Assert.True(tracker.MoveTo("W01", "BOAT.1").IsAccepted);
        seen.Clear();

        Assert.True(tracker.MoveTo("W01", "BOAT.2").IsAccepted);
        Assert.Empty(seen);
        Assert.Equal([null, "W01", null], tracker.FindBatchLocation(Boat)!.Positions.Select(static one => one.SubstrateId));

        Assert.True(tracker.MoveTo("W01", "OTHER.1").IsAccepted);
        Assert.Equal(["BOAT 2 Occupied-Unoccupied Unoccupied", "OTHER 1 Unoccupied-Occupied Occupied"], seen);
    }

    [Fact]
    public async Task A_host_sees_who_is_where_in_it()
    {
        var (tracker, provider, _) = Furnace();

        Assert.True(tracker.MoveTo("W02", "BOAT.3").IsAccepted);
        Assert.True(tracker.MoveTo("W01", "BOAT.1").IsAccepted);

        Assert.Equal([Substrate, Location, Batch], await provider.GetObjectTypesAsync(Token));
        Assert.Equal(["SLOT-1", "SLOT-2"], (await provider.GetInstancesAsync(Location, Token)).Order(StringComparer.Ordinal));
        Assert.Equal([Boat], await provider.GetInstancesAsync(Batch, Token));

        var boat = (await provider.LookAsync(Batch, Boat, "BatchLocState", "BatchSubstIDMap", "DisableEvents"))!;

        Assert.Equal(["BatchLocState", "BatchSubstIDMap", "DisableEvents"], await provider.GetAttributeNamesAsync(Batch, Token));
        Assert.Equal(SecsItem.U1(1), boat["BatchLocState"]);
        Assert.Equal(SecsItem.L(SecsItem.A("W01"), SecsItem.A(string.Empty), SecsItem.A("W02")), boat["BatchSubstIDMap"]);
        Assert.Equal(SecsItem.Boolean(false), boat["DisableEvents"]);

        // A position is no substrate location, and a batch location is not one either.
        Assert.Null(await provider.LookAsync(Location, "BOAT.3", "SubstID"));
        Assert.Null(await provider.LookAsync(Location, Boat, "SubstID"));
        Assert.Null(await provider.LookAsync(Batch, "SLOT-1", "BatchLocState"));

        var wafer = (await provider.LookAsync(Substrate, "W02", "SubstLocID", "BatchLocID", "SubstPosInBatch", "SubstHistory"))!;

        Assert.Equal(
            [SecsItem.A(string.Empty), SecsItem.A(Boat), SecsItem.A("3")],
            [wafer["SubstLocID"], wafer["BatchLocID"], wafer["SubstPosInBatch"]]);
        Assert.Equal(SecsItem.A("BOAT.3"), wafer["SubstHistory"].Items[1].Items[0]);

        Assert.True(tracker.MoveTo("W02", "SLOT-2").IsAccepted);
        wafer = (await provider.LookAsync(Substrate, "W02", "SubstLocID", "BatchLocID", "SubstPosInBatch"))!;
        Assert.Equal(
            [SecsItem.A("SLOT-2"), SecsItem.A(string.Empty), SecsItem.A(string.Empty)],
            [wafer["SubstLocID"], wafer["BatchLocID"], wafer["SubstPosInBatch"]]);
    }

    [Fact]
    public async Task A_machine_with_none_has_no_such_type()
    {
        IObjectProvider provider = new SubstrateObjectProvider(new SubstrateTracker());

        Assert.Equal([Substrate, Location], await provider.GetObjectTypesAsync(Token));
    }

    [Fact]
    public async Task A_host_silences_it_and_not_a_position_in_it()
    {
        var (tracker, provider, seen) = Furnace();

        // The two kinds have names of their own, so a place may be called like the boat.
        tracker.AddLocation(Boat);

        Assert.Empty(await provider.TellAsync(Batch, Boat, ("DisableEvents", SecsItem.Boolean(true))));
        Assert.True(tracker.FindBatchLocation(Boat)!.AreEventsDisabled);
        Assert.False(tracker.FindLocation(Boat)!.AreEventsDisabled);
        Assert.Equal(SecsItem.Boolean(true), (await provider.LookAsync(Batch, Boat, "DisableEvents"))!["DisableEvents"]);

        Assert.True(tracker.MoveTo("W01", "BOAT.1").IsAccepted);
        Assert.Equal(SubstrateLocationState.Occupied, tracker.FindBatchLocation(Boat)!.State);
        Assert.Equal(["SLOT-1 2"], seen);

        Assert.Empty(await provider.TellAsync(Location, Boat, ("DisableEvents", SecsItem.Boolean(true))));
        Assert.True(tracker.FindLocation(Boat)!.AreEventsDisabled);

        Assert.False(tracker.SetEventsDisabled("BOAT.1", true).IsAccepted);
        Assert.False(tracker.SetBatchEventsDisabled("SLOT-1", true).IsAccepted);
        Assert.Equal([ServiceErrorCodes.UnknownObjectInstance], await provider.TellAsync(Location, "BOAT.1", ("DisableEvents", SecsItem.Boolean(true))));
        Assert.Equal([ServiceErrorCodes.UnknownObjectInstance], await provider.TellAsync(Batch, "SLOT-1", ("DisableEvents", SecsItem.Boolean(true))));
        Assert.Equal([ServiceErrorCodes.ReadOnlyAttribute], await provider.TellAsync(Batch, Boat, ("BatchLocState", SecsItem.U1(0))));
        Assert.Equal([ServiceErrorCodes.UnknownAttributeName], await provider.TellAsync(Batch, Boat, ("SubstLocState", SecsItem.U1(0))));
    }

    [Fact]
    public async Task A_host_registers_a_wafer_in_it_by_the_two_names()
    {
        var (tracker, provider, _) = Furnace();

        async Task<IReadOnlyList<uint>> MakeAsync(string location, string batch, string position)
            => (await provider.MakeAsync(
                Substrate,
                "W03",
                ("SubstLocID", SecsItem.A(location)),
                ("BatchLocID", SecsItem.A(batch)),
                ("SubstPosInBatch", SecsItem.A(position)))).Errors.Codes();

        tracker.AddLocation("SHELF.1");

        Assert.Equal([ServiceErrorCodes.InsufficientParameters], await MakeAsync(string.Empty, string.Empty, string.Empty));
        Assert.Equal([ServiceErrorCodes.InsufficientParameters], await MakeAsync(string.Empty, Boat, string.Empty));
        Assert.Equal([ServiceErrorCodes.InsufficientParameters], await MakeAsync(string.Empty, string.Empty, "2"));
        Assert.Equal([ServiceErrorCodes.ParametersImproperlySpecified], await MakeAsync("SHELF.1", Boat, "2"));
        Assert.Equal([ServiceErrorCodes.ParametersImproperlySpecified], await MakeAsync("SHELF.1", Boat, string.Empty));
        Assert.Equal([ServiceErrorCodes.ParametersImproperlySpecified], await MakeAsync("SHELF.1", string.Empty, "2"));
        Assert.Equal([ServiceErrorCodes.InvalidAttributeValue], await MakeAsync(string.Empty, Boat, "4"));
        Assert.Equal([ServiceErrorCodes.InvalidAttributeValue], await MakeAsync(string.Empty, "SHELF", "1"));
        Assert.Equal([ServiceErrorCodes.InvalidAttributeValue], await MakeAsync("BOAT.2", string.Empty, string.Empty));
        Assert.Equal(2, tracker.Substrates.Count);

        Assert.Empty(await MakeAsync(string.Empty, Boat, "2"));
        Assert.Equal(("BOAT.2", "BOAT.2"), (tracker.FindSubstrate("W03")!.LocationId, tracker.FindSubstrate("W03")!.SourceLocationId));
        Assert.Equal(SubstrateLocationState.Occupied, tracker.FindBatchLocation(Boat)!.State);
        Assert.Empty(await provider.DropAsync(Substrate, "W03"));
        Assert.Equal(SubstrateLocationState.Unoccupied, tracker.FindBatchLocation(Boat)!.State);
    }

    [Fact]
    public void One_is_declared_once_and_over_nothing()
    {
        var (tracker, _, _) = Furnace();
        var boat = tracker.FindBatchLocation(Boat);

        Assert.Same(boat, tracker.AddBatchLocation(Boat, 3));
        Assert.Throws<ArgumentException>(() => tracker.AddBatchLocation(Boat, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => tracker.AddBatchLocation("NONE", 0));

        tracker.AddLocation("RACK.2");
        Assert.Throws<ArgumentException>(() => tracker.AddBatchLocation("RACK", 2));
        Assert.Null(tracker.FindBatchLocation("RACK"));
        Assert.Null(tracker.FindLocation("RACK.1"));
        Assert.Null(tracker.FindLocation("RACK.2")!.Batch);
    }

    [Fact]
    public void It_comes_back_as_long_as_it_was_and_as_full()
    {
        var (tracker, _, _) = Furnace();

        Assert.True(tracker.MoveTo("W01", "BOAT.3").IsAccepted);
        Assert.True(tracker.SetBatchEventsDisabled(Boat, true).IsAccepted);

        var written = tracker.Capture();
        var one = Assert.Single(written.BatchLocations);

        Assert.Equal((Boat, 3, true), (one.BatchLocationId, one.Positions, one.AreEventsDisabled));
        Assert.Equal(["SLOT-1", "SLOT-2"], written.Locations);

        var snapshot = JsonSerializer.Deserialize<SubstrateTrackerSnapshot>(JsonSerializer.Serialize(written))!;
        var restarted = new SubstrateTracker();
        var report = restarted.Restore(snapshot);
        var boat = restarted.FindBatchLocation(Boat)!;

        Assert.Empty(report.Adjusted);
        Assert.Equal((SubstrateLocationState.Occupied, true, 3), (boat.State, boat.AreEventsDisabled, boat.Positions.Count));
        Assert.Equal("W01", boat.Positions[2].SubstrateId);
        Assert.Same(boat.Positions[2], restarted.FindLocation("BOAT.3"));

        // It goes on from there: the wafer that leaves is the last one.
        var emptied = 0;

        Assert.True(restarted.SetBatchEventsDisabled(Boat, false).IsAccepted);
        restarted.BatchLocationChanged += (_, args) => emptied += args.Transition;
        Assert.True(restarted.MoveTo("W01", "SLOT-1").IsAccepted);
        Assert.Equal(2, emptied);
    }

    [Fact]
    public void A_wafer_whose_position_is_gone_is_still_a_wafer_and_the_report_says_so()
    {
        var (tracker, _, _) = Furnace();

        Assert.True(tracker.MoveTo("W01", "BOAT.3").IsAccepted);

        var snapshot = tracker.Capture();

        // A shorter boat, and a machine that has the places and no boat.
        foreach (var isBoat in (bool[])[true, false])
        {
            var restarted = new SubstrateTracker();

            if (isBoat)
            {
                restarted.AddBatchLocation(Boat, 2);
            }
            else
            {
                restarted.AddLocation("BOAT.3");
            }

            var report = restarted.Restore(snapshot);

            Assert.Contains("BOAT.3", Assert.Single(report.Adjusted, static one => one.Key == "W01").Value, StringComparison.Ordinal);
            Assert.DoesNotContain("W02", report.Adjusted.Keys);
            Assert.Null(restarted.FindLocation("BOAT.3")!.Batch);
            Assert.Equal("W01", restarted.FindLocation("BOAT.3")!.SubstrateId);
            Assert.Equal(isBoat ? SubstrateLocationState.Unoccupied : null, restarted.FindBatchLocation(Boat)?.State);
        }
    }
}
