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
        tracker.Describe("W01", lotId: "LOT-7", usage: SubstrateUsage.Test, kind: SubstrateKind.FlatPanel, destinationLocationId: "SLOT-OUT", acquiredId: "SCRIBE-1");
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

        // Names, order and formats as two manuals print them, and by number rather than by this library's
        // own enums: both ends of it would agree with each other whatever they said.
        Assert.Equal(
            ["SubstState", "SubstProcState", "SubstLocID", "SubstSource", "SubstDestination", "SubstHistory", "BatchLocID", "SubstPosInBatch", "LotID", "MaterialStatus", "SubstType", "SubstUsage", "SubstIDStatus", "AcquiredID"],
            await provider.GetAttributeNamesAsync(Substrate, Token));
        Assert.Equal(await provider.GetAttributeNamesAsync(Substrate, Token), read.Keys);

        // E90 calls the transport state the substrate state on the wire, and this is where that
        // naming is honoured.
        Assert.Equal(SecsItem.U1(1), read["SubstState"]);
        Assert.Equal(SecsItem.U1(1), read["SubstProcState"]);
        Assert.Equal(SecsItem.A("CHUCK"), read["SubstLocID"]);
        Assert.Equal(SecsItem.A("SLOT-1"), read["SubstSource"]);
        Assert.Equal(SecsItem.A("SLOT-OUT"), read["SubstDestination"]);
        Assert.Equal(SecsItem.A("LOT-7"), read["LotID"]);
        Assert.Equal(SecsItem.U1(1), read["SubstType"]);
        Assert.Equal(SecsItem.U1(1), read["SubstUsage"]);
        Assert.Equal(SecsItem.A("SCRIBE-1"), read["AcquiredID"]);
    }

    [Fact]
    public void The_codes_are_the_ones_the_manuals_print()
    {
        Assert.Equal(
            [
                (SubstrateTransportState.AtSource, 0), (SubstrateTransportState.AtWork, 1), (SubstrateTransportState.AtDestination, 2),
            ],
            Enum.GetValues<SubstrateTransportState>().Select(static one => (one, (int)one)));
        Assert.Equal(
            [
                (SubstrateProcessingState.NeedsProcessing, 0), (SubstrateProcessingState.InProcess, 1),
                (SubstrateProcessingState.Processed, 2), (SubstrateProcessingState.Aborted, 3),
                (SubstrateProcessingState.Stopped, 4), (SubstrateProcessingState.Rejected, 5),
                (SubstrateProcessingState.Lost, 6), (SubstrateProcessingState.Skipped, 7),
            ],
            Enum.GetValues<SubstrateProcessingState>().Select(static one => (one, (int)one)));
        Assert.Equal(
            [(SubstrateKind.Wafer, 0), (SubstrateKind.FlatPanel, 1), (SubstrateKind.CompactDisc, 2), (SubstrateKind.MaskOrReticle, 3)],
            Enum.GetValues<SubstrateKind>().Select(static one => (one, (int)one)));
        Assert.Equal(
            [(SubstrateUsage.Product, 0), (SubstrateUsage.Test, 1), (SubstrateUsage.Filler, 2), (SubstrateUsage.Cleaning, 3)],
            Enum.GetValues<SubstrateUsage>().Select(static one => (one, (int)one)));
        Assert.Equal(
            [(SubstrateLocationState.Unoccupied, 0), (SubstrateLocationState.Occupied, 1)],
            Enum.GetValues<SubstrateLocationState>().Select(static one => (one, (int)one)));
    }

    [Fact]
    public async Task A_kind_and_a_usage_nobody_gave_are_empty_and_not_nought()
    {
        var (tracker, provider) = Loaded();

        tracker.Add("W02", "SLOT-1");

        // Nought is a wafer, and nought is product: either would be a claim nobody made.
        var read = (await provider.LookAsync(Substrate, "W02"))!;

        Assert.Equal(SecsItem.U1(), read["SubstType"]);
        Assert.Equal(SecsItem.U1(), read["SubstUsage"]);
    }

    [Fact]
    public async Task A_location_reports_whether_something_is_in_it()
    {
        var (_, provider) = Loaded();

        var chuck = (await provider.LookAsync(Location, "CHUCK"))!;

        Assert.Equal(["SubstLocState", "SubstID", "DisableEvents"], await provider.GetAttributeNamesAsync(Location, Token));
        Assert.Equal(["SubstLocState", "SubstID", "DisableEvents"], chuck.Keys);
        Assert.Equal(SecsItem.U1(1), chuck["SubstLocState"]);
        Assert.Equal(SecsItem.A("W01"), chuck["SubstID"]);

        var slot = (await provider.LookAsync(Location, "SLOT-1"))!;

        Assert.Equal(SecsItem.U1(0), slot["SubstLocState"]);
        Assert.Equal(SecsItem.A(string.Empty), slot["SubstID"]);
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
            ("SubstType", SecsItem.U1(3)),
            ("SubstUsage", SecsItem.U1(9))));

        var substrate = tracker.FindSubstrate("W01")!;

        // Nine has no name here: a usage past the last one printed is the fab's own.
        Assert.Equal(
            ("LOT-9", SubstrateKind.MaskOrReticle, (SubstrateUsage)9),
            (substrate.LotId, substrate.Kind, substrate.Usage));
        Assert.Equal(SecsItem.U1(9), (await provider.LookAsync(Substrate, "W01", "SubstUsage"))!["SubstUsage"]);
    }

    [Fact]
    public async Task What_the_machine_observes_is_not_a_hosts_to_write_and_stops_the_whole_set()
    {
        var (tracker, provider) = Loaded();

        // Marking a wafer processed without processing it would make the state machine decoration.
        foreach (var name in (string[])["SubstState", "SubstProcState", "SubstLocID", "SubstSource", "SubstDestination", "SubstHistory", "SubstIDStatus", "AcquiredID"])
        {
            Assert.Equal(
                [ServiceErrorCodes.ReadOnlyAttribute],
                await provider.TellAsync(Substrate, "W01", ("LotID", SecsItem.A("LOT-9")), (name, SecsItem.A("SLOT-OUT"))));
        }

        Assert.Equal([ServiceErrorCodes.UnknownAttributeName], await provider.TellAsync(Substrate, "W01", ("Colour", SecsItem.A("red"))));

        var substrate = tracker.FindSubstrate("W01")!;

        Assert.Equal(("LOT-7", SubstrateProcessingState.InProcess), (substrate.LotId, substrate.ProcessingState));
        Assert.Equal(("SLOT-OUT", "SCRIBE-1"), (substrate.DestinationLocationId, substrate.AcquiredId));

        // Of a location a host may say whether it speaks, and SubstrateLocationTests has that. Its
        // occupancy follows the substrates and its name is its name.
        foreach (var name in (await provider.GetAttributeNamesAsync(Location, Token)).Where(static one => one != "DisableEvents"))
        {
            Assert.Equal([ServiceErrorCodes.ReadOnlyAttribute], await provider.TellAsync(Location, "CHUCK", (name, SecsItem.A("x"))));
        }
    }

    [Fact]
    public async Task A_host_cannot_make_a_wafer_by_asking_a_machine_that_does_not_let_it()
    {
        IObjectProvider provider = Loaded().Provider;

        Assert.Equal([ServiceErrorCodes.UnsupportedOption], (await provider.MakeAsync(Substrate, "W02")).Errors.Codes());
        Assert.Equal([ServiceErrorCodes.UnsupportedOption], await provider.DropAsync(Substrate, "W01"));
        Assert.Throws<ArgumentNullException>(static () => new SubstrateObjectProvider(null!));
    }
}
