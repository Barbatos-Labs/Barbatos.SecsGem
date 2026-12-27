// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using Microsoft.Extensions.Logging;

namespace Barbatos.SecsGem.Objects.UnitTests;

/// <summary>What the end that has the objects answers, and what it did before it answered.</summary>
public class ObjectAnswerTests
{
    private const string Chamber = "Chamber";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static ObjectAttribute Text(string name, string value) => new() { Name = name, Value = SecsItem.A(value) };

    private static async Task<(ObjectPair Pair, Workshop Machine)> OpenAsync(ILogger<ObjectServices>? logger = null)
    {
        var machine = new Workshop();
        var pair = ObjectPair.Start(machine, answererLogger: logger);
        await pair.OpenAsync();

        return (pair, machine);
    }

    private static void AssertFailed(ObjectStatus status, params uint[] codes)
    {
        Assert.Equal(ObjectAcknowledgement.Error, status.Acknowledgement);
        Assert.Equal(codes.Select(static code => (ulong?)code), status.Errors.Select(static error => (ulong?)error.Code));
    }

    private static List<string> Describe(ObjectAttributeValues values)
        => [.. values.Attributes.Select(static one => $"{one.Name}={(one.Value.Format.IsText() ? one.Value.GetString() : one.Value.FirstValue<byte>())}")];

    // --------------------------------------------------------------- S14F1

    [Fact(Timeout = 15_000)]
    public async Task An_empty_list_of_objects_is_every_one_and_of_attributes_every_one()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, _) = await OpenAsync();
        await using var link = pair;
        List<string> read = [];

        var status = await pair.Asker.GetAttributesAsync(
            new ObjectAttributeRequest { ObjectType = Chamber },
            objects => read.AddRange(objects.Select(static one => $"{one.ObjectId}: {string.Join(' ', Describe(one))}")),
            token);

        Assert.True(status.IsSuccessful);
        Assert.Equal(
            [
                "PM1: ObjType=Chamber ObjID=PM1 Capacity=25 Recipe=ETCH",
                "PM2: ObjType=Chamber ObjID=PM2 Capacity=50 Recipe=ETCH",
                "PM3: ObjType=Chamber ObjID=PM3 Capacity=13 Recipe=ETCH",
            ],
            read);
    }

    [Fact(Timeout = 15_000)]
    public async Task What_there_is_none_of_is_an_error_and_the_rest_is_still_read()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, _) = await OpenAsync();
        await using var link = pair;
        List<string> read = [];

        var status = await pair.Asker.GetAttributesAsync(
            new ObjectAttributeRequest
            {
                ObjectType = Chamber,
                ObjectIds = ["PM1", "PM9", "PM2"],
                Attributes = ["Recipe", "Colour", "ObjID"],
            },
            objects => read.AddRange(objects.Select(static one => string.Join(' ', Describe(one)))),
            token);

        // The attribute is wrong for every object, and is said once.
        AssertFailed(status, ServiceErrorCodes.UnknownAttributeName, ServiceErrorCodes.UnknownObjectInstance);
        Assert.Equal(["Recipe=ETCH ObjID=PM1", "Recipe=ETCH ObjID=PM2"], read);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_name_that_means_nothing_is_an_error_with_no_object_there_to_lack_it()
    {
        var token = TestContext.Current.CancellationToken;
        var machine = new ObjectInMemoryProvider();
        machine.AddType("Lot");
        await using var pair = ObjectPair.Start(machine);
        await pair.OpenAsync();

        AssertFailed(
            await pair.Asker.GetAttributesAsync(
                new ObjectAttributeRequest { ObjectType = "Lot", Attributes = ["Colour"] }, static _ => { }, token),
            ServiceErrorCodes.UnknownAttributeName);

        AssertFailed(
            (await pair.Asker.GetObjectIdsAsync("Lot", [new ObjectQualifier { Name = "Colour", Value = SecsItem.A("red") }], token)).Status,
            ServiceErrorCodes.UnknownAttributeName);

        var error = Assert.Single(await pair.Asker.GetAttributeDataAsync("Lot", [], ["Colour"], static _ => { }, token));
        Assert.Equal(ServiceErrorCodes.UnknownAttributeName, error.Code);
    }

    [Fact(Timeout = 15_000)]
    public async Task An_attribute_that_one_object_of_the_type_lacks_is_an_error_when_asked_for_by_name()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, machine) = await OpenAsync();
        await using var link = pair;
        machine.Objects.Set(new ObjectName(Chamber, "PM1"), "Vacuum", SecsItem.U1(1));

        List<string> read = [];
        void Read(IReadOnlyList<ObjectAttributeValues> objects) => read.AddRange(objects.Select(static one => string.Join(' ', Describe(one))));

        AssertFailed(
            await pair.Asker.GetAttributesAsync(new ObjectAttributeRequest { ObjectType = Chamber, ObjectIds = ["PM2"], Attributes = ["Vacuum"] }, Read, token),
            ServiceErrorCodes.UnknownAttributeName);
        Assert.Equal([string.Empty], read);

        // For every attribute there is nothing missing: it has all of its own.
        Assert.True((await pair.Asker.GetAttributesAsync(new ObjectAttributeRequest { ObjectType = Chamber, ObjectIds = ["PM2"] }, Read, token)).IsSuccessful);
    }

    [Theory(Timeout = 15_000)]
    [InlineData(ObjectAttributeRelation.ValueEquals, "PM1")]
    [InlineData(ObjectAttributeRelation.ValueDiffers, "PM2 PM3")]
    [InlineData(ObjectAttributeRelation.ValueIsLess, "PM2")]
    [InlineData(ObjectAttributeRelation.ValueIsGreater, "PM3")]
    [InlineData(ObjectAttributeRelation.ValueIsGreaterOrEqual, "PM1 PM3")]
    public async Task Only_the_objects_that_meet_the_condition_come_back(ObjectAttributeRelation relation, string expected)
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, _) = await OpenAsync();
        await using var link = pair;

        // The relation is said of the value sent: 25 is less than the capacity of PM2, which is 50.
        var reply = await pair.Asker.GetObjectIdsAsync(
            Chamber,
            [new ObjectQualifier { Name = "Capacity", Relation = relation, Value = SecsItem.U4(25) }],
            token);

        Assert.True(reply.Status.IsSuccessful);
        Assert.Equal(expected.Split(' '), reply.Names);
    }

    [Fact(Timeout = 15_000)]
    public async Task Every_condition_has_to_be_met_and_one_may_be_on_the_name()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, machine) = await OpenAsync();
        await using var link = pair;
        machine.Objects.Set(new ObjectName(Chamber, "PM2"), "Recipe", SecsItem.A("CLEAN"));

        static ObjectQualifier Where(string name, ObjectAttributeRelation relation, SecsItem value)
            => new() { Name = name, Relation = relation, Value = value };

        Assert.Equal(
            ["PM1"],
            (await pair.Asker.GetObjectIdsAsync(
                Chamber,
                [
                    Where("Recipe", ObjectAttributeRelation.ValueEquals, SecsItem.A("ETCH")),
                    Where("Capacity", ObjectAttributeRelation.ValueIsLess, SecsItem.U1(20)),
                    Where("ObjID", ObjectAttributeRelation.ValueDiffers, SecsItem.A("PM3")),
                ],
                token)).Names);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_condition_that_cannot_be_judged_is_an_error_and_not_an_answer_of_none()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, machine) = await OpenAsync();
        await using var link = pair;

        async Task<ObjectListReply> AskAsync(string name, SecsItem value) => await pair.Asker.GetObjectIdsAsync(
            Chamber,
            [new ObjectQualifier { Name = name, Relation = ObjectAttributeRelation.ValueIsLess, Value = value }],
            token);

        var unknown = await AskAsync("Colour", SecsItem.U1(1));
        AssertFailed(unknown.Status, ServiceErrorCodes.UnknownAttributeName);
        Assert.Empty(unknown.Names);

        var incomparable = await AskAsync("Capacity", SecsItem.A("many"));
        AssertFailed(incomparable.Status, ServiceErrorCodes.InvalidAttributeValue);
        Assert.Empty(incomparable.Names);

        // One that lacks the attribute is not met, and that is an answer.
        machine.Objects.Set(new ObjectName(Chamber, "PM3"), "Vacuum", SecsItem.U1(9));
        var some = await AskAsync("Vacuum", SecsItem.U1(1));
        Assert.True(some.Status.IsSuccessful);
        Assert.Equal(["PM3"], some.Names);
    }

    // ----------------------------------------------------- what is inside

    [Fact(Timeout = 15_000)]
    public async Task An_object_specifier_asks_about_what_is_inside_that_object()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, _) = await OpenAsync();
        await using var link = pair;

        Assert.Equal(["Chamber", "Robot"], (await pair.Asker.GetObjectTypesAsync(cancellationToken: token)).Names);
        Assert.Equal(["Wafer"], (await pair.Asker.GetObjectTypesAsync("Chamber:PM1>", token)).Names);

        // Refused, where this end's own types would have been an answer to another question.
        var nowhere = await pair.Asker.GetObjectTypesAsync("Chamber:PM2>", token);
        AssertFailed(nowhere.Status, ServiceErrorCodes.UnknownObjectInSpecifier);
        Assert.Empty(nowhere.Names);

        AssertFailed((await pair.Asker.GetObjectTypesAsync("Chamber:>", token)).Status, ServiceErrorCodes.SyntaxError);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_names_of_a_type_come_with_the_two_that_every_object_has()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, _) = await OpenAsync();
        await using var link = pair;

        var every = await pair.Asker.GetAttributeNamesAsync(cancellationToken: token);
        Assert.True(every.Status.IsSuccessful);
        Assert.Equal(["Chamber", "Robot"], every.Lists.Select(static one => one.Owner));
        Assert.Equal(["ObjType", "ObjID", "Capacity", "Recipe"], every["Chamber"]);
        Assert.Equal(["ObjType", "ObjID"], every["Robot"]);

        var one = await pair.Asker.GetAttributeNamesAsync(["Gripper", "Robot"], cancellationToken: token);
        AssertFailed(one.Status, ServiceErrorCodes.UnknownObjectType);
        Assert.Equal(["Gripper", "Robot"], one.Lists.Select(static list => list.Owner));
        Assert.Empty(one["Gripper"]);
    }

    [Fact(Timeout = 15_000)]
    public async Task The_services_of_a_type_and_what_each_takes()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, _) = await OpenAsync();
        await using var link = pair;

        Assert.Equal(["PURGE", "VENT"], (await pair.Asker.GetServiceNamesAsync(cancellationToken: token))[Chamber]);

        var every = await pair.Asker.GetServiceParameterNamesAsync(Chamber, cancellationToken: token);
        Assert.True(every.Status.IsSuccessful);
        Assert.Equal(["GAS", "SECONDS"], every["PURGE"]);
        Assert.Empty(every["VENT"]);

        var unknown = await pair.Asker.GetServiceParameterNamesAsync(Chamber, ["POLISH", "PURGE"], cancellationToken: token);
        AssertFailed(unknown.Status, ServiceErrorCodes.UnsupportedOption);
        Assert.Equal(["POLISH", "PURGE"], unknown.Lists.Select(static list => list.Owner));

        AssertFailed((await pair.Asker.GetServiceParameterNamesAsync("Gripper", cancellationToken: token)).Status, ServiceErrorCodes.UnknownObjectType);
    }

    // --------------------------------------------------------------- S14F3

    [Fact(Timeout = 15_000)]
    public async Task A_set_says_what_the_attributes_are_now()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, _) = await OpenAsync();
        await using var link = pair;
        List<string> now = [];

        var status = await pair.Asker.SetAttributesAsync(
            new ObjectAttributeWrite { ObjectType = Chamber, ObjectIds = ["PM1", "PM9"], Attributes = [Text("Recipe", "CLEAN")] },
            objects => now.AddRange(objects.Select(static one => $"{one.ObjectId}: {string.Join(' ', Describe(one))}")),
            token);

        // The one there is none of keeps its place, with nothing to say of it.
        AssertFailed(status, ServiceErrorCodes.UnknownObjectInstance);
        Assert.Equal(["PM1: Recipe=CLEAN", "PM9: "], now);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_set_with_one_attribute_wrong_sets_none_of_them()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, machine) = await OpenAsync();
        await using var link = pair;
        List<string> now = [];

        async Task<ObjectStatus> SetAsync(params ObjectAttribute[] attributes) => await pair.Asker.SetAttributesAsync(
            new ObjectAttributeWrite { ObjectType = Chamber, ObjectIds = ["PM1"], Attributes = attributes },
            objects => now.Add(string.Join(' ', Describe(Assert.Single(objects)))),
            token);

        AssertFailed(await SetAsync(Text("Recipe", "CLEAN"), Text("Colour", "red")), ServiceErrorCodes.UnknownAttributeName);

        // An object that could be renamed by a set would be another object, so this does not reach it.
        machine.Reached.Clear();
        AssertFailed(await SetAsync(Text("Recipe", "CLEAN"), Text("ObjID", "PM7")), ServiceErrorCodes.ReadOnlyAttribute);
        AssertFailed(await SetAsync(Text("ObjType", "Robot")), ServiceErrorCodes.ReadOnlyAttribute);
        Assert.Empty(machine.Reached);

        Assert.Equal(["Recipe=ETCH", "Recipe=ETCH ObjID=PM1", "ObjType=Chamber"], now);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_set_of_nothing_is_refused_and_a_set_of_no_object_is_every_one()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, machine) = await OpenAsync();
        await using var link = pair;

        AssertFailed(await pair.Asker.SetAttributesAsync(Chamber, "PM1", [], token), ServiceErrorCodes.InsufficientParameters);
        Assert.Empty(machine.Reached);

        Assert.True((await pair.Asker.SetAttributesAsync(
            new ObjectAttributeWrite { ObjectType = Chamber, Attributes = [Text("Recipe", "CLEAN")] },
            cancellationToken: token)).IsSuccessful);
        Assert.Equal(["write Chamber:PM1>", "write Chamber:PM2>", "write Chamber:PM3>"], machine.Reached);

        AssertFailed(await pair.Asker.SetAttributesAsync("Gripper", "PM1", [Text("Recipe", "X")], token), ServiceErrorCodes.UnknownObjectType);
    }

    // ----------------------------------------------------- S14F9 and S14F11

    [Fact(Timeout = 15_000)]
    public async Task A_create_answers_with_the_name_and_everything_the_object_is()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, machine) = await OpenAsync();
        await using var link = pair;
        List<string> made = [];

        // The first robot there is, so its attributes are ones the type had none of until now.
        var named = await pair.Asker.CreateAsync(
            "Robot",
            [Text("ObjType", "Robot"), Text("ObjID", "R1"), Text("Arm", "left")],
            attributes => made.AddRange(attributes.Select(static one => $"{one.Name}={one.Value.GetString()}")),
            cancellationToken: token);

        Assert.True(named.Status.IsSuccessful);
        Assert.Equal("Robot:R1>", named.ObjectSpecification);
        Assert.Equal(["ObjType=Robot", "ObjID=R1", "Arm=left"], made);

        // The name is the library's to read, so a provider gets it once.
        Assert.Equal(["create Robot R1 [Arm]"], machine.Reached);

        var unnamed = await pair.Asker.CreateAsync("Robot", [], cancellationToken: token);
        Assert.Equal("Robot:Robot1>", unnamed.ObjectSpecification);

        var inside = await pair.Asker.CreateAsync("Wafer", [Text("ObjID", "W02")], objectSpecification: "Chamber:PM1>", cancellationToken: token);
        Assert.Equal("Chamber:PM1>Wafer:W02>", inside.ObjectSpecification);
        Assert.Equal(["W01", "W02"], await machine.Inside.GetInstancesAsync("Wafer", token));
    }

    [Fact(Timeout = 15_000)]
    public async Task A_create_that_is_refused_makes_nothing_and_names_nothing()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, machine) = await OpenAsync();
        await using var link = pair;

        async Task AssertRefusedAsync(uint code, string objectType, params ObjectAttribute[] attributes)
        {
            var reply = await pair.Asker.CreateAsync(objectType, attributes, static values => Assert.Empty(values), cancellationToken: token);

            AssertFailed(reply.Status, code);
            Assert.Equal(string.Empty, reply.ObjectSpecification);
        }

        var before = machine.Objects.Count;

        await AssertRefusedAsync(ServiceErrorCodes.UnknownObjectType, "Gripper", Text("ObjID", "G1"));
        await AssertRefusedAsync(ServiceErrorCodes.ParametersImproperlySpecified, "Robot", Text("ObjID", string.Empty));
        await AssertRefusedAsync(ServiceErrorCodes.ParametersImproperlySpecified, "Robot", new ObjectAttribute { Name = "ObjID", Value = SecsItem.L() });
        await AssertRefusedAsync(ServiceErrorCodes.ParametersImproperlySpecified, "Robot", Text("ObjType", "Chamber"));
        Assert.Empty(machine.Reached);

        await AssertRefusedAsync(ServiceErrorCodes.ObjectIdentifierInUse, Chamber, Text("ObjID", "PM1"));
        Assert.Equal(before, machine.Objects.Count);
    }

    [Theory(Timeout = 15_000)]
    [InlineData("Chamber:PM2>", "", "")]
    [InlineData("Chamber:PM2", "", "")]
    [InlineData("PM2", "", "")]
    [InlineData("", "", "PM2")]
    [InlineData("", "Chamber", "PM2")]
    [InlineData("Chamber:PM2>", "Chamber", "PM2")]
    public async Task An_object_to_delete_is_named_by_its_specifier_or_by_its_attributes(string specification, string type, string id)
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, machine) = await OpenAsync();
        await using var link = pair;
        List<ObjectAttribute> attributes = [Text("Recipe", "ETCH")];
        List<string> was = [];

        if (type.Length > 0)
        {
            attributes.Add(Text("ObjType", type));
        }

        if (id.Length > 0)
        {
            attributes.Add(Text("ObjID", id));
        }

        var status = await pair.Asker.DeleteAsync(
            specification,
            attributes,
            values => was.AddRange(values.Select(static one => one.Name)),
            token);

        Assert.True(status.IsSuccessful);
        Assert.Equal(["delete Chamber:PM2> [Recipe]"], machine.Reached);
        Assert.Equal(["ObjType", "ObjID", "Capacity", "Recipe"], was);
        Assert.Equal(["PM1", "PM3"], await machine.Objects.GetInstancesAsync(Chamber, token));
    }

    [Theory(Timeout = 15_000)]
    [InlineData("Chamber:PM2>", "ObjID", "PM1", ServiceErrorCodes.ParametersImproperlySpecified)]
    [InlineData("Chamber:PM2>", "ObjType", "Robot", ServiceErrorCodes.ParametersImproperlySpecified)]
    [InlineData("Chamber:PM9>", "", "", ServiceErrorCodes.UnknownObjectInstance)]
    [InlineData("Gripper:PM1>", "", "", ServiceErrorCodes.UnknownObjectType)]
    [InlineData("", "", "", ServiceErrorCodes.InsufficientParameters)]
    [InlineData("", "ObjType", "Chamber", ServiceErrorCodes.InsufficientParameters)]
    [InlineData(">", "", "", ServiceErrorCodes.SyntaxError)]
    [InlineData("Chamber:PM2>Wafer:W01>", "", "", ServiceErrorCodes.UnknownObjectInSpecifier)]
    public async Task A_delete_that_does_not_name_one_object_deletes_none(string specification, string name, string value, uint code)
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, machine) = await OpenAsync();
        await using var link = pair;

        AssertFailed(
            await pair.Asker.DeleteAsync(specification, name.Length > 0 ? [Text(name, value)] : [], cancellationToken: token),
            code);
        Assert.Empty(machine.Reached);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_delete_whose_attributes_are_not_the_objects_deletes_nothing()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, machine) = await OpenAsync();
        await using var link = pair;
        machine.Objects.Set(new ObjectName(Chamber, "PM1"), "Slot", SecsItem.U1(1));

        async Task<ObjectStatus> DeleteAsync(params ObjectAttribute[] attributes)
            => await pair.Asker.DeleteAsync("Chamber:PM2>", attributes, static values => Assert.Empty(values), token);

        static ObjectAttribute Capacity(SecsItem value) => new() { Name = "Capacity", Value = value };

        // It is another chamber than the host thinks, or the host asks about what no chamber has.
        AssertFailed(await DeleteAsync(Text("Recipe", "CLEAN")), ServiceErrorCodes.ParametersImproperlySpecified);
        AssertFailed(await DeleteAsync(Text("Recipe", "ETCH"), Capacity(SecsItem.U1(25))), ServiceErrorCodes.ParametersImproperlySpecified);
        AssertFailed(await DeleteAsync(Capacity(SecsItem.A("50"))), ServiceErrorCodes.ParametersImproperlySpecified);
        AssertFailed(await DeleteAsync(Text("Why", "worn")), ServiceErrorCodes.UnknownAttributeName);

        // One that chambers have and this one does not.
        AssertFailed(await DeleteAsync(new ObjectAttribute { Name = "Slot", Value = SecsItem.U1(1) }), ServiceErrorCodes.ParametersImproperlySpecified);

        // Everything that was wrong is said, and not only the first.
        Assert.Equal(2, (await DeleteAsync(Text("Recipe", "CLEAN"), Text("Why", "worn"))).Errors.Count);
        Assert.Empty(machine.Reached);
        Assert.Equal(3, machine.Objects.Count);

        // A number is the same number in another format.
        Assert.True((await pair.Asker.DeleteAsync("Chamber:PM2>", [Text("Recipe", "ETCH"), Capacity(SecsItem.U2(50))], cancellationToken: token)).IsSuccessful);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_delete_the_provider_refuses_says_nothing_of_the_object()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, machine) = await OpenAsync();
        await using var link = pair;

        AssertFailed(await pair.Asker.DeleteAsync("Chamber:PM3>", null, static values => Assert.Empty(values), token), ServiceErrorCodes.Busy);
        Assert.Equal(3, machine.Objects.Count);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_name_that_two_types_have_needs_its_type()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, machine) = await OpenAsync();
        await using var link = pair;
        machine.Objects.Add(new ObjectName("Robot", "PM1"));

        AssertFailed(await pair.Asker.DeleteAsync("PM1", cancellationToken: token), ServiceErrorCodes.UnknownTargetObjectType);
        Assert.True((await pair.Asker.DeleteAsync("Robot:PM1", cancellationToken: token)).IsSuccessful);
        Assert.Equal(["PM1", "PM2", "PM3"], await machine.Objects.GetInstancesAsync(Chamber, token));
    }

    // ---------------------------------------------------- S14F13 to S14F17

    [Fact(Timeout = 15_000)]
    public async Task An_end_attaches_and_acts_with_the_token_it_was_given()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, machine) = await OpenAsync();
        await using var link = pair;
        List<string> said = [];
        void Read(IReadOnlyList<ObjectAttribute> attributes) => said.AddRange(attributes.Select(static one => one.Value.GetString()));

        var attached = await pair.Asker.AttachAsync("Chamber:PM1>", [Text("Who", "host")], Read, token);
        Assert.True(attached.Status.IsSuccessful);
        Assert.Equal(Workshop.Token, attached.Token);

        Assert.True((await pair.Asker.ActOnAttachedAsync("Chamber:PM1>", ObjectCommand.SetAttributes, attached.Token!.Value, [Text("Recipe", "CLEAN")], Read, token)).IsSuccessful);
        AssertFailed(await pair.Asker.ActOnAttachedAsync("Chamber:PM1>", ObjectCommand.Detach, 1, null, Read, token), ServiceErrorCodes.InvalidToken);
        Assert.True((await pair.Asker.ActOnSupervisedAsync("Chamber:PM1>", ObjectCommand.Reattach, "Robot:R1>", null, Read, token)).IsSuccessful);

        Assert.Equal(["attached", "SetAttributes", "Reattach"], said);
        Assert.Equal(
            [
                "attach Chamber:PM1> [Who]",
                "SetAttributes Chamber:PM1> 4000000000 [Recipe]",
                "Detach Chamber:PM1> 1 []",
                "Reattach Robot:R1> by Chamber:PM1> []",
            ],
            machine.Reached);

        var refused = await pair.Asker.AttachAsync("Chamber:PM3>", cancellationToken: token);
        AssertFailed(refused.Status, ServiceErrorCodes.Busy);
        Assert.Null(refused.Token);
    }

    // -------------------------------------------------------------- S14F19

    [Fact(Timeout = 15_000)]
    public async Task A_service_begins_with_one_message_and_ends_with_another()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, machine) = await OpenAsync();
        await using var link = pair;
        List<string> ended = [];

        pair.Asker.ServiceCompleted += (_, e) =>
        {
            var completion = e.Completion;

            ended.Add($"{completion.OperationId} {completion.LinkId} {completion.DataId} {completion.Acknowledgement} "
                + $"{completion.Parameters[0].Name}={completion.Parameters[0].Text} {completion.Errors[0]}");
            e.Acknowledgement = ObjectDataAcknowledgement.Accepted;
        };

        var given = string.Empty;
        var begun = await pair.Asker.RequestServiceAsync(
            new ObjectServiceRequest
            {
                ObjectSpecification = "Chamber:PM1>",
                Service = "PURGE",
                Parameters = [ObjectParameter.Of("GAS", "N2")],
                OperationId = ulong.MaxValue,
                DataId = uint.MaxValue,
            },
            parameters => given = Assert.Single(parameters).Text,
            token);

        Assert.True(begun.IsAccepted);
        Assert.Equal(ObjectServiceAcknowledgement.CompletionLater, begun.Acknowledgement);
        Assert.Equal(Workshop.Link, begun.LinkId);
        Assert.Equal("30", given);
        Assert.Equal(["PURGE Chamber:PM1> 18446744073709551615 4294967295 GAS"], machine.Reached);

        Assert.Equal(
            ObjectDataAcknowledgement.Accepted,
            await pair.Answerer.CompleteServiceAsync(
                new ObjectServiceCompletion
                {
                    OperationId = ulong.MaxValue,
                    LinkId = Workshop.Link,
                    DataId = 7,
                    Acknowledgement = ObjectServiceAcknowledgement.NotCompleted,
                    Parameters = [ObjectParameter.Of("SECONDS", 12u)],
                    Errors = [new ServiceError(ServiceErrorCodes.FailedDueToErrors, "the gas ran out")],
                },
                token));

        Assert.Equal(["18446744073709551615 3000000000 7 NotCompleted SECONDS=12 32770 the gas ran out"], ended);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_service_that_makes_its_object_is_asked_for_by_the_name_it_is_to_have()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, machine) = await OpenAsync();
        await using var link = pair;

        machine.PurgeMakesChambers = true;

        async Task<ObjectServiceAcknowledgement> AskAsync(string specification, string service = "PURGE")
            => (await pair.Asker.RequestServiceAsync(
                new ObjectServiceRequest { Service = service, ObjectSpecification = specification },
                cancellationToken: token)).Acknowledgement;

        Assert.Equal(ObjectServiceAcknowledgement.CompletionLater, await AskAsync("Chamber:PM9>"));
        Assert.Equal(["PURGE Chamber:PM9> 0 0 "], machine.Reached);

        // Another service, another type, a name with no type, and one inside something that is not there.
        Assert.Equal(ObjectServiceAcknowledgement.NoSuchObject, await AskAsync("Chamber:PM9>", "VENT"));
        Assert.Equal(ObjectServiceAcknowledgement.NoSuchObject, await AskAsync("Robot:R9>"));
        Assert.Equal(ObjectServiceAcknowledgement.NoSuchObject, await AskAsync("PM9"));
        Assert.Equal(ObjectServiceAcknowledgement.NoSuchObject, await AskAsync("Chamber:PM8>Chamber:PM9>"));
        Assert.Single(machine.Reached);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_service_about_no_object_is_one_about_the_machine()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, machine) = await OpenAsync();
        await using var link = pair;

        var unknown = await pair.Asker.RequestServiceAsync(new ObjectServiceRequest { Service = "POLISH" }, cancellationToken: token);
        Assert.Equal(ObjectServiceAcknowledgement.UnknownService, unknown.Acknowledgement);
        Assert.Equal(["POLISH nothing 0 0 "], machine.Reached);

        var nowhere = await pair.Asker.RequestServiceAsync(
            new ObjectServiceRequest { Service = "PURGE", ObjectSpecification = "Chamber:PM9>" },
            cancellationToken: token);
        Assert.Equal(ObjectServiceAcknowledgement.NoSuchObject, nowhere.Acknowledgement);
        Assert.Equal(ServiceErrorCodes.UnknownObjectInstance, (uint)Assert.Single(nowhere.Errors).Code!);
        Assert.Single(machine.Reached);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_completion_nobody_listens_for_is_said_to_be_one_nobody_knows()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, _) = await OpenAsync();
        await using var link = pair;

        Assert.Equal(
            ObjectDataAcknowledgement.UnknownDataId,
            await pair.Answerer.CompleteServiceAsync(new ObjectServiceCompletion { OperationId = 1, LinkId = 2 }, token));
    }

    [Fact(Timeout = 15_000)]
    public async Task Room_for_a_long_message_is_granted_unless_the_application_says_otherwise()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, _) = await OpenAsync();
        await using var link = pair;

        Assert.Equal(ObjectServiceGrant.Granted, await pair.Asker.InquireAsync(1, 100, token));

        pair.Answerer.AnswerMultiBlockInquiry = static (dataId, length) =>
            dataId == 9 ? ObjectServiceGrant.DuplicateDataId : length > 1_000 ? ObjectServiceGrant.NoSpace : ObjectServiceGrant.Granted;

        Assert.Equal(ObjectServiceGrant.DuplicateDataId, await pair.Asker.InquireAsync(9, 100, token));
        Assert.Equal(ObjectServiceGrant.NoSpace, await pair.Asker.InquireAsync(1, 1_001, token));

        // A length past a U4 is not a length of nought, and not a small one either.
        using var reply = await pair.AskAsync(14, 23, SecsItem.L(SecsItem.U4(1), SecsItem.U8(ulong.MaxValue)), token);
        Assert.Equal((byte)ObjectServiceGrant.NoSpace, reply.Item!.FirstValue<byte>());
    }

    // --------------------------------------------------------------- S1F19

    [Fact(Timeout = 15_000)]
    public async Task The_message_of_stream_1_keeps_the_place_of_what_there_is_none_of()
    {
        var token = TestContext.Current.CancellationToken;
        var (pair, _) = await OpenAsync();
        await using var link = pair;
        List<string> rows = [];

        void Read(IReadOnlyList<IReadOnlyList<SecsItem>> read) => rows.AddRange(read.Select(static row
            => string.Join('|', row.Select(static value => value.Count == 0 ? "-" : value.Format.IsText() ? value.GetString() : $"{value.FirstValue<byte>()}"))));

        Assert.Empty(await pair.Asker.GetAttributeDataAsync(Chamber, ["PM2", "PM1"], ["Recipe", "ObjID", "Capacity"], Read, token));
        Assert.Equal(["ETCH|PM2|50", "ETCH|PM1|25"], rows);

        rows.Clear();
        var errors = await pair.Asker.GetAttributeDataAsync(Chamber, ["PM9", "PM1"], ["Colour", "Capacity"], Read, token);
        Assert.Equal([string.Empty, "-|25"], rows);
        Assert.Equal([4u, 3u], errors.Select(static error => (uint)error.Code!));

        rows.Clear();
        Assert.Empty(await pair.Asker.GetAttributeDataAsync(Chamber, [], [], Read, token));
        Assert.Equal(["Chamber|PM1|25|ETCH", "Chamber|PM2|50|ETCH", "Chamber|PM3|13|ETCH"], rows);

        rows.Clear();
        Assert.Equal(
            ServiceErrorCodes.UnknownObjectType,
            (uint)Assert.Single(await pair.Asker.GetAttributeDataAsync("Gripper", ["PM1"], ["Colour"], Read, token)).Code!);
        Assert.Empty(rows);
    }

    // ------------------------------------------------------------ either end

    [Fact(Timeout = 15_000)]
    public async Task Either_end_may_ask_and_an_end_without_objects_is_asked_nothing()
    {
        var token = TestContext.Current.CancellationToken;
        var host = new ObjectInMemoryProvider();
        host.Add(new ObjectName("Lot", "LOT-7"));

        await using var pair = ObjectPair.Start(new Workshop(), askerProvider: host);
        await pair.OpenAsync();

        Assert.Equal(["Lot"], (await pair.Answerer.GetObjectTypesAsync(cancellationToken: token)).Names);
        Assert.Equal(["Chamber", "Robot"], (await pair.Asker.GetObjectTypesAsync(cancellationToken: token)).Names);
    }

    [Fact(Timeout = 15_000)]
    public async Task A_provider_that_throws_is_an_error_the_host_is_told_of()
    {
        var token = TestContext.Current.CancellationToken;
        var log = new RecordingLogger<ObjectServices>();
        var (pair, machine) = await OpenAsync(log);
        await using var link = pair;
        machine.Throws = new InvalidOperationException("the database is down");

        AssertFailed((await pair.Asker.GetObjectTypesAsync(cancellationToken: token)).Status, ServiceErrorCodes.FailedDueToErrors);
        AssertFailed((await pair.Asker.CreateAsync(Chamber, [], cancellationToken: token)).Status, ServiceErrorCodes.FailedDueToErrors);

        var service = await pair.Asker.RequestServiceAsync(new ObjectServiceRequest { Service = "X", ObjectSpecification = "PM1" }, cancellationToken: token);
        Assert.Equal(ObjectServiceAcknowledgement.NotCompleted, service.Acknowledgement);
        Assert.Contains("S14F5", log.From(LogLevel.Error)[0], StringComparison.Ordinal);
    }
}
