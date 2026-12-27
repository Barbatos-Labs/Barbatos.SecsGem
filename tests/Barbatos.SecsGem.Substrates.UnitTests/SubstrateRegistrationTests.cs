// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.Testing;

namespace Barbatos.SecsGem.Substrates.UnitTests;

/// <summary>A host that registers a wafer and has one forgotten - E90's two services beside its state model.</summary>
public class SubstrateRegistrationTests
{
    private const string Substrate = SubstrateObjectProvider.SubstrateType;
    private const string Slot = "SLOT-1";
    private const string Chuck = "CHUCK";
    private const string Name = "W01";

    private static readonly (string Name, SecsItem Value) AtTheSlot = ("SubstLocID", SecsItem.A(Slot));

    private static (SubstrateTracker Tracker, IObjectProvider Provider) Willing()
    {
        var tracker = new SubstrateTracker { AllowsHostRegistration = true };

        tracker.AddLocation(Slot);
        tracker.AddLocation(Chuck);

        return (tracker, new SubstrateObjectProvider(tracker));
    }

    [Fact]
    public async Task A_wafer_a_host_registers_begins_like_any_other_and_has_its_labels()
    {
        var (tracker, provider) = Willing();
        List<string> seen = [];

        tracker.SubstrateStateChanged += (_, args) => seen.Add($"{(int)args.Transition} {args.Substrate.LotId}");
        tracker.LocationChanged += (_, args) => seen.Add($"{args.Location.LocationId} {args.Transition}");

        var made = await provider.MakeAsync(
            Substrate,
            Name,
            ("SubstState", SecsItem.U1(0)),
            ("SubstProcState", SecsItem.U1(0)),
            ("SubstIDStatus", SecsItem.U1(0)),
            AtTheSlot,
            ("SubstSource", SecsItem.A(Slot)),
            ("SubstDestination", SecsItem.A(Chuck)),
            ("SubstHistory", SecsItem.L()),
            ("LotID", SecsItem.A("LOT-7")),
            ("SubstType", SecsItem.U1(1)),
            ("SubstUsage", SecsItem.U1(2)),
            ("AcquiredID", SecsItem.A("SCRIBE-1")));

        Assert.Empty(made.Errors);
        Assert.Equal(Name, made.ObjectId);
        Assert.Equal(["1 LOT-7", "10 LOT-7", "SLOT-1 1"], seen);

        var wafer = tracker.FindSubstrate(Name)!;

        Assert.Equal((Slot, Slot, Chuck), (wafer.LocationId, wafer.SourceLocationId, wafer.DestinationLocationId));
        Assert.Equal((SubstrateKind.FlatPanel, SubstrateUsage.Filler, "SCRIBE-1"), (wafer.Kind, wafer.Usage, wafer.AcquiredId));
        Assert.Equal(Slot, Assert.Single(wafer.History).LocationId);
        Assert.True(tracker.MoveTo(Name, Chuck).IsAccepted);
    }

    [Fact]
    public async Task What_a_host_leaves_out_or_empty_is_what_nobody_gave()
    {
        var (tracker, provider) = Willing();

        Assert.Empty((await provider.MakeAsync(
            Substrate,
            Name,
            AtTheSlot,
            ("SubstState", SecsItem.U1()),
            ("SubstSource", SecsItem.A(string.Empty)),
            ("SubstType", SecsItem.U1()),
            ("SubstUsage", SecsItem.U1()))).Errors);

        var wafer = tracker.FindSubstrate(Name)!;

        Assert.Equal((null, null, string.Empty), (wafer.Kind, wafer.Usage, wafer.LotId));
        Assert.Equal((Slot, string.Empty), (wafer.SourceLocationId, wafer.DestinationLocationId));
    }

    [Fact]
    public async Task What_a_wafer_cannot_begin_as_is_refused_and_leaves_nothing()
    {
        var (tracker, provider) = Willing();
        var raised = 0;

        tracker.SubstrateStateChanged += (_, _) => raised++;

        foreach (var (name, value) in ((string, SecsItem)[])
            [
                ("SubstState", SecsItem.U1(1)),
                ("SubstState", SecsItem.A("0")),
                ("SubstProcState", SecsItem.U1(2)),
                ("SubstIDStatus", SecsItem.U1(2)),
                ("SubstSource", SecsItem.A(Chuck)),
                ("SubstSource", SecsItem.U1(1)),
                ("SubstDestination", SecsItem.A("NOWHERE")),
                ("SubstDestination", SecsItem.U1(1)),
                ("SubstHistory", SecsItem.L(SecsItem.L(SecsItem.A(Slot), SecsItem.A(string.Empty), SecsItem.A(string.Empty)))),
                ("LotID", SecsItem.U4(7)),
                ("SubstType", SecsItem.U1(4)),
                ("SubstType", SecsItem.U1(0, 1)),
                ("SubstUsage", SecsItem.U1(0, 1)),
                ("AcquiredID", SecsItem.U4(7)),
            ])
        {
            var made = await provider.MakeAsync(Substrate, Name, AtTheSlot, (name, value));

            Assert.True(made.Errors.Codes() is [ServiceErrorCodes.InvalidAttributeValue], $"{name} was not refused");
        }

        Assert.Equal([ServiceErrorCodes.UnknownAttributeName], (await provider.MakeAsync(Substrate, Name, AtTheSlot, ("Colour", SecsItem.A("red")))).Errors.Codes());
        Assert.Empty(tracker.Substrates);
        Assert.Equal(0, raised);
        Assert.Null(tracker.Locations.Single(static one => one.LocationId == Slot).SubstrateId);
    }

    [Fact]
    public async Task A_wafer_has_a_name_and_a_place_and_both_are_free()
    {
        var (tracker, provider) = Willing();

        Assert.Equal([ServiceErrorCodes.InsufficientParameters], (await provider.MakeAsync(Substrate, null, AtTheSlot)).Errors.Codes());
        Assert.Equal([ServiceErrorCodes.InsufficientParameters], (await provider.MakeAsync(Substrate, Name)).Errors.Codes());
        Assert.Equal([ServiceErrorCodes.InsufficientParameters], (await provider.MakeAsync(Substrate, Name, ("SubstLocID", SecsItem.A(string.Empty)))).Errors.Codes());
        Assert.Equal([ServiceErrorCodes.InvalidAttributeValue], (await provider.MakeAsync(Substrate, Name, ("SubstLocID", SecsItem.U1(1)))).Errors.Codes());
        Assert.Equal([ServiceErrorCodes.InvalidAttributeValue], (await provider.MakeAsync(Substrate, Name, ("SubstLocID", SecsItem.A("NOWHERE")))).Errors.Codes());

        Assert.Empty((await provider.MakeAsync(Substrate, Name, AtTheSlot)).Errors);
        Assert.Equal([ServiceErrorCodes.ObjectIdentifierInUse], (await provider.MakeAsync(Substrate, Name, ("SubstLocID", SecsItem.A(Chuck)))).Errors.Codes());
        Assert.Equal([ServiceErrorCodes.InvalidAttributeValue], (await provider.MakeAsync(Substrate, "W02", AtTheSlot)).Errors.Codes());
        Assert.Single(tracker.Substrates);
    }

    [Fact]
    public async Task A_wafer_a_host_says_is_gone_is_gone_from_wherever_it_was()
    {
        var (tracker, provider) = Willing();

        tracker.Add(Name, Slot);
        tracker.MoveTo(Name, Chuck);
        tracker.BeginProcessing(Name);

        List<SubstrateTransition> seen = [];

        tracker.SubstrateStateChanged += (_, args) => seen.Add(args.Transition);

        Assert.Empty(await provider.DropAsync(Substrate, Name));
        Assert.Empty(tracker.Substrates);
        Assert.Null(tracker.Locations.Single(static one => one.LocationId == Chuck).SubstrateId);
        Assert.Equal([SubstrateTransition.Removed], seen);
        Assert.Equal([ServiceErrorCodes.UnknownObjectInstance], await provider.DropAsync(Substrate, Name));
    }

    [Fact]
    public async Task A_place_is_the_machines_whatever_a_host_may_do_with_wafers()
    {
        var (tracker, provider) = Willing();
        const string Location = SubstrateObjectProvider.SubstrateLocationType;

        Assert.Equal([ServiceErrorCodes.UnsupportedOption], (await provider.MakeAsync(Location, "SLOT-9")).Errors.Codes());
        Assert.Equal([ServiceErrorCodes.UnsupportedOption], await provider.DropAsync(Location, Slot));
        Assert.Equal(2, tracker.Locations.Count);
    }
}
