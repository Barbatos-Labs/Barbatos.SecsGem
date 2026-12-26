// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.Testing;

namespace Barbatos.SecsGem.Substrates.UnitTests;

/// <summary>E90 over stream 14, which is the whole of its wire presence.</summary>
/// <remarks>
/// E90 defines no messages, so there is nothing else a host can see: a substrate is an object, and
/// everything about it arrives as an attribute. These tests are that surface.
/// </remarks>
public class SubstrateObjectProviderTests
{
    private const string Substrate = SubstrateObjectProvider.SubstrateType;
    private const string Location = SubstrateObjectProvider.SubstrateLocationType;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static (SubstrateTracker Tracker, SubstrateObjectProvider Provider) Loaded()
    {
        var tracker = new SubstrateTracker();

        tracker.AddLocation("SLOT-1");
        tracker.AddLocation("CHUCK");
        tracker.AddLocation("SLOT-OUT");

        tracker.Add("W01", "SLOT-1", slotId: 3);
        tracker.Describe("W01", lotId: "LOT-7", substrateType: "Wafer", destinationLocationId: "SLOT-OUT");
        tracker.MoveTo("W01", "CHUCK");
        tracker.BeginProcessing("W01");

        return (tracker, new SubstrateObjectProvider(tracker));
    }

    [Fact]
    public async Task Both_object_types_are_there_whether_or_not_a_substrate_is()
        => Assert.Equal([Substrate, Location], await new SubstrateObjectProvider(new SubstrateTracker()).GetObjectTypesAsync(Token));

    [Fact]
    public async Task The_instances_are_the_substrates_and_the_locations()
    {
        var (_, provider) = Loaded();

        Assert.Equal(["W01"], await provider.GetInstancesAsync(Substrate, Token));
        Assert.Equal(["CHUCK", "SLOT-1", "SLOT-OUT"], (await provider.GetInstancesAsync(Location, Token)).Order(StringComparer.Ordinal));
        Assert.Empty(await provider.GetInstancesAsync("Carrier", Token));
        Assert.Empty(await provider.GetAttributeNamesAsync("Carrier", Token));
    }

    [Fact]
    public async Task A_substrate_reports_its_states_and_its_labels()
    {
        var (_, provider) = Loaded();

        var read = (await provider.LookAsync(Substrate, "W01"))!;

        // Every name a host discovers is one it can read.
        Assert.Equal(await provider.GetAttributeNamesAsync(Substrate, Token), read.Keys);

        Assert.Equal("W01", read["SubstrateID"].GetString());

        // E90 calls the transport state the substrate state on the wire, and this is where that
        // naming is honoured.
        Assert.Equal(nameof(SubstrateTransportState.AtWork), read["SubstrateState"].GetString());
        Assert.Equal(nameof(SubstrateProcessingState.InProcess), read["SubstrateProcessingState"].GetString());
        Assert.Equal("CHUCK", read["SubstrateLocID"].GetString());
        Assert.Equal("SLOT-1", read["SubstrateSourceLocID"].GetString());
        Assert.Equal("SLOT-OUT", read["SubstrateDestinationLocID"].GetString());
        Assert.Equal(3, read["SlotID"].FirstValueOrDefault<byte>());
        Assert.Equal("LOT-7", read["LotID"].GetString());
        Assert.Equal("Wafer", read["SubstrateType"].GetString());
    }

    [Fact]
    public async Task A_location_reports_whether_something_is_in_it()
    {
        var (_, provider) = Loaded();

        var chuck = (await provider.LookAsync(Location, "CHUCK"))!;

        Assert.Equal(await provider.GetAttributeNamesAsync(Location, Token), chuck.Keys);
        Assert.Equal("CHUCK", chuck["SubstrateLocID"].GetString());
        Assert.Equal(nameof(SubstrateLocationState.Occupied), chuck["SubstrateLocState"].GetString());
        Assert.Equal("W01", chuck["SubstrateID"].GetString());

        var slot = (await provider.LookAsync(Location, "SLOT-1"))!;

        Assert.Equal(nameof(SubstrateLocationState.Unoccupied), slot["SubstrateLocState"].GetString());
        Assert.Equal(string.Empty, slot["SubstrateID"].GetString());
    }

    [Fact]
    public async Task What_the_machine_does_not_have_is_not_there()
    {
        var (_, provider) = Loaded();

        // A substrate and a location may have the same name, and are asked for by type.
        Assert.Null(await provider.LookAsync(Substrate, "CHUCK"));
        Assert.Null(await provider.LookAsync(Location, "W01"));
        Assert.Null(await provider.LookAsync("Carrier", "W01"));
        Assert.Equal(["LotID"], (await provider.LookAsync(Substrate, "W01", "LotID", "Colour"))!.Keys);
    }

    [Fact]
    public async Task Writing_a_label_is_allowed_and_reaches_the_tracker()
    {
        var (tracker, provider) = Loaded();

        Assert.Empty(await provider.TellAsync(
            Substrate,
            "W01",
            ("LotID", SecsItem.A("LOT-9")),
            ("AcquiredID", SecsItem.A("SCRIBE-123"))));

        var substrate = tracker.FindSubstrate("W01")!;

        Assert.Equal(("LOT-9", "SCRIBE-123"), (substrate.LotId, substrate.AcquiredId));
    }

    [Fact]
    public async Task What_the_machine_observes_is_not_a_hosts_to_write_and_stops_the_whole_set()
    {
        var (tracker, provider) = Loaded();

        // Marking a wafer processed without processing it would make the state machine decoration.
        foreach (var name in (string[])["SubstrateID", "SubstrateState", "SubstrateProcessingState", "SubstrateLocID", "SubstrateSourceLocID", "SlotID"])
        {
            Assert.Equal(
                [ServiceErrorCodes.ReadOnlyAttribute],
                await provider.TellAsync(Substrate, "W01", ("LotID", SecsItem.A("LOT-9")), (name, SecsItem.A("SLOT-OUT"))));
        }

        Assert.Equal([ServiceErrorCodes.UnknownAttributeName], await provider.TellAsync(Substrate, "W01", ("Colour", SecsItem.A("red"))));

        var substrate = tracker.FindSubstrate("W01")!;

        Assert.Equal(("LOT-7", SubstrateProcessingState.InProcess), (substrate.LotId, substrate.ProcessingState));

        // A location has nothing at all: its occupancy follows the substrates and its name is its name.
        foreach (var name in await provider.GetAttributeNamesAsync(Location, Token))
        {
            Assert.Equal([ServiceErrorCodes.ReadOnlyAttribute], await provider.TellAsync(Location, "CHUCK", (name, SecsItem.A("x"))));
        }
    }

    [Fact]
    public async Task Writing_a_destination_goes_through_the_tracker_and_is_refused_when_it_names_nowhere()
    {
        var (tracker, provider) = Loaded();

        Assert.Empty(await provider.TellAsync(Substrate, "W01", ("SubstrateDestinationLocID", SecsItem.A("SLOT-1"))));
        Assert.Equal("SLOT-1", tracker.FindSubstrate("W01")!.DestinationLocationId);

        // The rule lives in the tracker, so it holds whichever way the destination is set.
        Assert.Equal(
            [ServiceErrorCodes.InvalidAttributeValue],
            await provider.TellAsync(Substrate, "W01", ("SubstrateDestinationLocID", SecsItem.A("NOWHERE"))));
        Assert.Equal("SLOT-1", tracker.FindSubstrate("W01")!.DestinationLocationId);
    }

    [Fact]
    public async Task A_host_cannot_make_a_wafer_by_asking()
    {
        IObjectProvider provider = Loaded().Provider;

        Assert.Equal([ServiceErrorCodes.UnsupportedOption], (await provider.MakeAsync(Substrate, "W02")).Errors.Codes());
        Assert.Equal([ServiceErrorCodes.UnsupportedOption], await provider.DropAsync(Substrate, "W01"));
        Assert.Throws<ArgumentNullException>(static () => new SubstrateObjectProvider(null!));
    }
}
