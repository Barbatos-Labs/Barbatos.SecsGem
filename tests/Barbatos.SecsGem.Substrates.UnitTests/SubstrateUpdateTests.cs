// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Barbatos.SecsGem.Objects;
using Barbatos.SecsGem.Testing;

namespace Barbatos.SecsGem.Substrates.UnitTests;

/// <summary>A host that tells a machine about a wafer - E90's <c>UpdateSubstrateObject</c>, an S14F19.</summary>
public class SubstrateUpdateTests
{
    private const string Service = SubstrateObjectProvider.UpdateService;
    private const string Slot = "SLOT-1";
    private const string Chuck = "CHUCK";
    private const string Out = "SLOT-2";
    private const string Name = "W01";

    private static readonly (string Name, SecsItem Value) Wafer = ("SubstType", SecsItem.U1(0));
    private static readonly (string Name, SecsItem Value) ToDo = ("SubstProcState", SecsItem.U1(0));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static (SubstrateTracker Tracker, IObjectProvider Provider, List<string> Seen) Willing(bool withWafer = true)
    {
        var tracker = new SubstrateTracker { AllowsHostUpdates = true };
        List<string> seen = [];

        tracker.AddLocation(Slot);
        tracker.AddLocation(Chuck);
        tracker.AddLocation(Out);
        tracker.AddBatchLocation("BOAT", 3);

        if (withWafer)
        {
            Assert.True(tracker.Add(Name, Slot).IsAccepted);
            Assert.True(tracker.Describe(Name, lotId: "LOT-1", destinationLocationId: Out).IsAccepted);
        }

        tracker.SubstrateStateChanged += (_, args) => seen.Add($"{(int)args.Transition}");
        tracker.LocationChanged += (_, args) => seen.Add($"{args.Location.LocationId} {args.Transition}");

        return (tracker, new SubstrateObjectProvider(tracker), seen);
    }

    private static ObjectAttribute[] List(params (string Name, SecsItem Value)[] attributes)
        => [.. attributes.Select(static one => new ObjectAttribute { Name = one.Name, Value = one.Value })];

    private static ValueTask<ObjectServiceResult> UpdateAsync(IObjectProvider provider, params (string Name, SecsItem Value)[] attributes)
        => SendAsync(provider, SubstrateObjectProvider.UpdateRequest(Name, List(attributes)).Parameters);

    private static ValueTask<ObjectServiceResult> SendAsync(IObjectProvider provider, IReadOnlyList<ObjectParameter> parameters)
        => provider.RequestServiceAsync(
            new ObjectServiceRequest
            {
                Service = Service,
                Target = new ObjectName(SubstrateObjectProvider.SubstrateType, Name),
                Parameters = parameters,
            },
            Token);

    /// <summary>What is in <c>ObjectActionParameterResult</c>, by name.</summary>
    private static Dictionary<string, SecsItem> Told(ObjectServiceResult result)
    {
        Assert.Equal(["ObjectLinkID", "ObjectActionStatus", "ObjectActionParameterResult"], result.Parameters.Select(static one => one.Name));
        Assert.Equal(SecsItem.U4(0), result.Parameters[0].Value);
        Assert.Equal((byte)result.Acknowledgement, result.Parameters[1].Value.FirstValue<byte>());

        return result.Parameters[2].Value.Items.ToArray().ToDictionary(static one => one[0].GetString(), static one => one[1]);
    }

    private static void AssertRefused(
        ObjectServiceResult result,
        uint code,
        ObjectServiceAcknowledgement acknowledgement = ObjectServiceAcknowledgement.NotCompleted)
    {
        Assert.Equal(acknowledgement, result.Acknowledgement);
        Assert.Equal([code], result.Errors.Codes());
        Assert.Empty(Told(result));
    }

    [Fact]
    public async Task A_host_moves_a_wafer_and_labels_it()
    {
        var (tracker, provider, seen) = Willing();

        var result = await UpdateAsync(
            provider,
            Wafer,
            ToDo,
            ("SubstState", SecsItem.U1(1)),
            ("SubstLocID", SecsItem.A(Chuck)),
            ("SubstSource", SecsItem.A(Slot)),
            ("SubstDestination", SecsItem.A(Slot)),
            ("SubstHistory", SecsItem.L()),
            ("LotID", SecsItem.A("LOT-7")),
            ("MaterialStatus", SecsItem.U1(9)),
            ("SubstUsage", SecsItem.U1(1)));

        Assert.Empty(result.Errors);
        Assert.Equal(ObjectServiceAcknowledgement.Completed, result.Acknowledgement);
        Assert.Equal(["SLOT-1 2", "2", "CHUCK 1"], seen);

        var wafer = tracker.FindSubstrate(Name)!;

        Assert.Equal(
            (Chuck, Slot, "LOT-7", (byte?)9, SubstrateUsage.Test, SubstrateKind.Wafer, SubstrateTransportState.AtWork),
            (wafer.LocationId, wafer.DestinationLocationId, wafer.LotId, wafer.MaterialStatus, wafer.Usage, wafer.Kind, wafer.TransportState));

        // It answers with what it has, for what it was given.
        var told = Told(result);

        Assert.Equal(
            ["ObjID", "SubstType", "SubstProcState", "SubstState", "SubstLocID", "SubstSource", "SubstDestination", "SubstHistory", "LotID", "MaterialStatus", "SubstUsage"],
            told.Keys);
        Assert.Equal(SecsItem.A(Name), told["ObjID"]);
        Assert.Equal(SecsItem.U1(9), told["MaterialStatus"]);
        Assert.Equal(2, told["SubstHistory"].Count);
    }

    [Fact]
    public async Task What_a_host_leaves_out_stays()
    {
        var (tracker, provider, seen) = Willing();

        Assert.True(tracker.Describe(Name, usage: SubstrateUsage.Filler, materialStatus: 4).IsAccepted);
        Assert.Empty((await UpdateAsync(provider, Wafer, ToDo, ("MaterialStatus", SecsItem.U1()), ("SubstLocID", SecsItem.A("")))).Errors);

        var wafer = tracker.FindSubstrate(Name)!;

        Assert.Equal(
            (Slot, Out, "LOT-1", (byte?)4, SubstrateUsage.Filler),
            (wafer.LocationId, wafer.DestinationLocationId, wafer.LotId, wafer.MaterialStatus, wafer.Usage));
        Assert.Empty(seen);
    }

    [Fact]
    public async Task A_wafer_the_machine_does_not_have_begins_there()
    {
        var (tracker, provider, seen) = Willing(withWafer: false);

        AssertRefused(await UpdateAsync(provider, Wafer, ToDo), ServiceErrorCodes.InsufficientParameters);

        // It has been worked on, says the host. The machine has not seen it be.
        AssertRefused(
            await UpdateAsync(provider, Wafer, ("SubstProcState", SecsItem.U1(2)), ("SubstLocID", SecsItem.A(Chuck))),
            ServiceErrorCodes.InvalidAttributeValue);
        Assert.Empty(tracker.Substrates);

        var result = await UpdateAsync(
            provider,
            Wafer,
            ToDo,
            ("BatchLocID", SecsItem.A("BOAT")),
            ("SubstPosInBatch", SecsItem.A("2")),
            ("MaterialStatus", SecsItem.U1(3)));

        Assert.Empty(result.Errors);
        Assert.Equal("2", Told(result)["SubstPosInBatch"].GetString());
        Assert.Equal((byte?)3, tracker.FindSubstrate(Name)!.MaterialStatus);
        Assert.Equal(["1", "10"], seen);

        // Which is E90's other service with another name, and this one does not turn that one on.
        Assert.Equal(
            [ServiceErrorCodes.UnsupportedOption],
            (await provider.MakeAsync(SubstrateObjectProvider.SubstrateType, "W02", ("SubstLocID", SecsItem.A(Slot)))).Errors.Codes());
    }

    [Fact]
    public async Task A_host_says_that_a_wafer_is_to_be_skipped_and_no_more_than_that()
    {
        var (tracker, provider, seen) = Willing();

        for (byte state = 1; state < 7; state++)
        {
            AssertRefused(await UpdateAsync(provider, Wafer, ("SubstProcState", SecsItem.U1(state))), ServiceErrorCodes.InvalidAttributeValue);
        }

        AssertRefused(await UpdateAsync(provider, Wafer, ("SubstProcState", SecsItem.U1(8))), ServiceErrorCodes.InvalidAttributeValue);
        Assert.Empty(seen);

        var skipped = ("SubstProcState", SecsItem.U1((byte)SubstrateProcessingState.Skipped));

        // It is over, and so it is at its destination there and not on its way through.
        Assert.Empty((await UpdateAsync(provider, Wafer, skipped, ("SubstState", SecsItem.U1(2)), ("SubstLocID", SecsItem.A(Out)))).Errors);
        Assert.Equal(SubstrateProcessingState.Skipped, tracker.FindSubstrate(Name)!.ProcessingState);
        Assert.Equal("14", seen[0]);

        // Said again it changes nothing, and it is not undone.
        var before = seen.Count;

        Assert.Empty((await UpdateAsync(provider, Wafer, skipped)).Errors);
        AssertRefused(await UpdateAsync(provider, Wafer, ToDo), ServiceErrorCodes.InvalidAttributeValue);
        Assert.Equal(before, seen.Count);
    }

    [Fact]
    public async Task A_skipped_wafer_that_goes_back_to_where_it_came_from_is_at_its_destination()
    {
        var (tracker, provider, _) = Willing();

        Assert.True(tracker.MoveTo(Name, Chuck).IsAccepted);
        Assert.Empty((await UpdateAsync(
            provider,
            Wafer,
            ("SubstProcState", SecsItem.U1((byte)SubstrateProcessingState.Skipped)),
            ("SubstState", SecsItem.U1(2)),
            ("SubstDestination", SecsItem.A(Slot)),
            ("SubstLocID", SecsItem.A(Slot)))).Errors);
        Assert.Equal(SubstrateTransportState.AtDestination, tracker.FindSubstrate(Name)!.TransportState);
    }

    [Fact]
    public async Task A_wafer_that_is_being_worked_on_is_not_moved_or_skipped_by_a_host()
    {
        var (tracker, provider, seen) = Willing();
        var working = ("SubstProcState", SecsItem.U1((byte)SubstrateProcessingState.InProcess));

        Assert.True(tracker.MoveTo(Name, Chuck).IsAccepted);
        Assert.True(tracker.BeginProcessing(Name).IsAccepted);
        seen.Clear();

        AssertRefused(await UpdateAsync(provider, Wafer, working, ("SubstLocID", SecsItem.A(Out))), ServiceErrorCodes.InvalidAttributeValue);
        AssertRefused(await UpdateAsync(provider, Wafer, ("SubstProcState", SecsItem.U1(7))), ServiceErrorCodes.InvalidAttributeValue);
        Assert.Empty(seen);

        // Where it is and what it is are true, and it has a label by now.
        Assert.Empty((await UpdateAsync(provider, Wafer, working, ("SubstLocID", SecsItem.A(Chuck)), ("LotID", SecsItem.A("LOT-2")))).Errors);
        Assert.Equal("LOT-2", tracker.FindSubstrate(Name)!.LotId);
    }

    public static TheoryData<string, uint> Impossible => new()
    {
        { "at the chuck and at its source", ServiceErrorCodes.InvalidAttributeValue },
        { "at work where it is", ServiceErrorCodes.InvalidAttributeValue },
        { "nowhere there is", ServiceErrorCodes.InvalidAttributeValue },
        { "where another is", ServiceErrorCodes.InvalidAttributeValue },
        { "a position by its long name", ServiceErrorCodes.InvalidAttributeValue },
        { "no such position", ServiceErrorCodes.InvalidAttributeValue },
        { "half a position", ServiceErrorCodes.InsufficientParameters },
        { "at two places", ServiceErrorCodes.ParametersImproperlySpecified },
        { "from another source", ServiceErrorCodes.InvalidAttributeValue },
    };

    /// <summary>One that is refused has changed nothing, and that is why it is looked at whole first.</summary>
    [Theory]
    [MemberData(nameof(Impossible))]
    public async Task What_cannot_be_is_refused_whole(string what, uint code)
    {
        var (tracker, provider, _) = Willing();
        List<string> seen = [];

        Assert.True(tracker.Add("W02", "BOAT.1").IsAccepted);
        tracker.SubstrateStateChanged += (_, args) => seen.Add($"{args.Transition}");

        (string, SecsItem)[] given = what switch
        {
            "at the chuck and at its source" => [("SubstLocID", SecsItem.A(Chuck)), ("SubstState", SecsItem.U1(0))],
            "at work where it is" => [("SubstState", SecsItem.U1(1))],
            "nowhere there is" => [("SubstLocID", SecsItem.A("SLOT-9"))],
            "where another is" => [("BatchLocID", SecsItem.A("BOAT")), ("SubstPosInBatch", SecsItem.A("1"))],
            "a position by its long name" => [("SubstLocID", SecsItem.A("BOAT.2"))],
            "no such position" => [("BatchLocID", SecsItem.A("BOAT")), ("SubstPosInBatch", SecsItem.A("4"))],
            "half a position" => [("BatchLocID", SecsItem.A("BOAT"))],
            "at two places" => [("SubstLocID", SecsItem.A(Chuck)), ("BatchLocID", SecsItem.A("BOAT")), ("SubstPosInBatch", SecsItem.A("2"))],
            _ => [("SubstSource", SecsItem.A(Out))],
        };

        AssertRefused(
            await UpdateAsync(provider, [Wafer, ("SubstProcState", SecsItem.U1(7)), ("LotID", SecsItem.A("LOT-9")), .. given]),
            code);
        Assert.Empty(seen);
        Assert.Equal("LOT-1", tracker.FindSubstrate(Name)!.LotId);
        Assert.Null(tracker.FindSubstrate(Name)!.Kind);
        Assert.Equal(Slot, tracker.FindSubstrate(Name)!.LocationId);
    }

    public static TheoryData<string, uint> Unasked => new()
    {
        { "no type", ServiceErrorCodes.InsufficientParameters },
        { "no state", ServiceErrorCodes.InsufficientParameters },
        { "a type nobody has", ServiceErrorCodes.InvalidAttributeValue },
        { "a status that is a word", ServiceErrorCodes.InvalidAttributeValue },
        { "a history", ServiceErrorCodes.InvalidAttributeValue },
        { "its object type", ServiceErrorCodes.ReadOnlyAttribute },
        { "what was read off it", ServiceErrorCodes.ReadOnlyAttribute },
        { "a colour", ServiceErrorCodes.UnknownAttributeName },
        { "another wafer", ServiceErrorCodes.InvalidAttributeValue },
        { "two names", ServiceErrorCodes.InvalidAttributeValue },
        { "no name", ServiceErrorCodes.InvalidAttributeValue },
        { "an attribute that is no pair", ServiceErrorCodes.ParametersImproperlySpecified },
        { "attributes that are no list", ServiceErrorCodes.ParametersImproperlySpecified },
        { "another action", ServiceErrorCodes.ParametersImproperlySpecified },
        { "another specifier", ServiceErrorCodes.ParametersImproperlySpecified },
        { "another type's specifier", ServiceErrorCodes.ParametersImproperlySpecified },
        { "a parameter it does not have", ServiceErrorCodes.ParametersImproperlySpecified },
        { "no action", ServiceErrorCodes.InsufficientParameters },
        { "no specifier", ServiceErrorCodes.InsufficientParameters },
        { "no attributes", ServiceErrorCodes.InsufficientParameters },
    };

    [Theory]
    [MemberData(nameof(Unasked))]
    public async Task A_request_that_is_not_one_is_refused(string what, uint code)
    {
        var (tracker, provider, seen) = Willing();
        var name = ("ObjID", SecsItem.A(Name));
        var lot = ("LotID", SecsItem.A("LOT-9"));

        (string Name, SecsItem Value)[] attributes = what switch
        {
            "no type" => [name, ToDo, lot],
            "no state" => [name, Wafer, lot],
            "a type nobody has" => [name, ToDo, lot, ("SubstType", SecsItem.U1(200))],
            "a status that is a word" => [name, Wafer, ToDo, lot, ("MaterialStatus", SecsItem.A("good"))],
            "a history" => [name, Wafer, ToDo, lot, ("SubstHistory", SecsItem.L(SecsItem.L(SecsItem.A(Slot))))],
            "its object type" => [name, Wafer, ToDo, lot, ("ObjType", SecsItem.A("Substrate"))],
            "what was read off it" => [name, Wafer, ToDo, lot, ("AcquiredID", SecsItem.A("X"))],
            "a colour" => [name, Wafer, ToDo, lot, ("Colour", SecsItem.A("blue"))],
            "another wafer" => [("ObjID", SecsItem.A("W02")), Wafer, ToDo, lot],
            "two names" => [name, name, Wafer, ToDo, lot],
            "no name" => [Wafer, ToDo, lot],
            _ => [name, Wafer, ToDo, lot],
        };

        SecsItem[] pairs = [.. attributes.Select(static one => SecsItem.L(SecsItem.A(one.Name), one.Value))];
        var list = what switch
        {
            "an attribute that is no pair" => SecsItem.L([.. pairs, SecsItem.L(SecsItem.A("LotID"))]),
            "attributes that are no list" => SecsItem.A("LotID"),
            _ => SecsItem.L(pairs),
        };

        List<ObjectParameter> parameters =
        [
            ObjectParameter.Of("ObjectAction", what == "another action" ? "RemoveSubstrateObject" : Service),
            ObjectParameter.Of("ObjSpec", what switch
            {
                "another specifier" => "Substrate:W02",
                "another type's specifier" => "SubstLoc:W01",
                _ => "Substrate:W01",
            }),
            ObjectParameter.Of("OperationID", 7u),
            new ObjectParameter { Name = "SubstrateObjectAttributes", Value = list },
        ];

        if (what == "a parameter it does not have")
        {
            parameters.Add(ObjectParameter.Of("Speed", 7u));
        }

        parameters.RemoveAll(one => one.Name == what switch
        {
            "no action" => "ObjectAction",
            "no specifier" => "ObjSpec",
            "no attributes" => "SubstrateObjectAttributes",
            _ => string.Empty,
        });

        AssertRefused(await SendAsync(provider, parameters), code, ObjectServiceAcknowledgement.InvalidParameter);
        Assert.Empty(seen);
        Assert.Equal("LOT-1", tracker.FindSubstrate(Name)!.LotId);
    }

    [Theory]
    [InlineData("W01")]
    [InlineData("Substrate:W01>")]
    public async Task The_wafer_is_named_as_object_services_name_one(string specification)
    {
        var (_, provider, _) = Willing();
        var asked = SubstrateObjectProvider.UpdateRequest(Name, List(Wafer, ToDo));

        Assert.Equal("Substrate:W01", asked.ObjectSpecification);
        Assert.Equal(Service, asked.Service);
        Assert.Empty((await SendAsync(
            provider,
            [asked.Parameters[0], ObjectParameter.Of("ObjSpec", specification), asked.Parameters[2]])).Errors);
    }

    [Fact]
    public async Task There_is_no_such_service_until_the_machine_says_so()
    {
        const string Type = SubstrateObjectProvider.SubstrateType;
        var (tracker, provider, _) = Willing();

        Assert.Equal([Service], await provider.GetServiceNamesAsync(Type, Token));
        Assert.Empty(await provider.GetServiceNamesAsync(SubstrateObjectProvider.SubstrateLocationType, Token));
        Assert.Equal(
            ["ObjectAction", "ObjSpec", "OperationID", "SubstrateObjectAttributes"],
            await provider.GetServiceParameterNamesAsync(Type, Service, Token));
        Assert.Empty(await provider.GetServiceParameterNamesAsync(Type, "PURGE", Token));
        Assert.True(await provider.CreatesWithServiceAsync(Type, Service, Token));
        Assert.False(await provider.CreatesWithServiceAsync(Type, "PURGE", Token));
        Assert.False(await provider.CreatesWithServiceAsync(SubstrateObjectProvider.SubstrateLocationType, Service, Token));

        tracker.AllowsHostUpdates = false;

        Assert.Empty(await provider.GetServiceNamesAsync(Type, Token));
        Assert.Empty(await provider.GetServiceParameterNamesAsync(Type, Service, Token));
        Assert.False(await provider.CreatesWithServiceAsync(Type, Service, Token));
        Assert.Equal(ObjectServiceAcknowledgement.UnknownService, (await UpdateAsync(provider, Wafer, ToDo)).Acknowledgement);
        Assert.False(new SubstrateTracker().AllowsHostUpdates);
    }

    [Fact]
    public async Task The_status_is_read_by_a_host_and_outlives_a_restart()
    {
        var (tracker, provider, _) = Willing();

        Assert.Equal(SecsItem.U1(), (await provider.LookAsync(SubstrateObjectProvider.SubstrateType, Name, "MaterialStatus"))!["MaterialStatus"]);
        Assert.Equal(
            [ServiceErrorCodes.ReadOnlyAttribute],
            await provider.TellAsync(SubstrateObjectProvider.SubstrateType, Name, ("MaterialStatus", SecsItem.U1(1))));
        Assert.True(tracker.Describe(Name, materialStatus: 0).IsAccepted);
        Assert.Equal(SecsItem.U1(0), (await provider.LookAsync(SubstrateObjectProvider.SubstrateType, Name, "MaterialStatus"))!["MaterialStatus"]);

        var restarted = new SubstrateTracker();

        Assert.True(restarted.Restore(tracker.Capture()).IsAccepted);
        Assert.Equal((byte?)0, restarted.FindSubstrate(Name)!.MaterialStatus);
    }
}
